# LegacyBackend/: Contract Wars backend, offline (original-game compatibility)

The goal is to replace the live servers (gw-01 web API, cdn-01 files, the master server) so both the Godot port and the
original Unity client keep working after the live servers shut down.

## Parts
| part | what | status |
|---|---|---|
| web API (gw-01) | `/?action=`, `clans.php`, `adm.php?q=`, ... (~150 calls, see `ACTIONS.md`) | load/save/idload/idsave + state-free writes local; reads replayed from `CW_Godot/data/server/archive.jsonl`; the rest logged as misses |
| CDN (cdn-01) | static files, level/entity bundles | `Unity/_cdn` mirror + the original install's Cache |
| accounts | one account per email: login (`init`), session cookie, profile file per account | `src/Accounts.cs`; data/accounts.json + data/profiles/<uid>.json |
| world | shared state between accounts: clans, members, requests | data/world.json (`src/Clans.cs`) |
| master server | host list (`ms/?action=register`, `gethosts`, `ms/?action=list`) | `MasterServer` in `src/Accounts.cs` (in memory, 90 s expiry). Hosts of this port carry `"proto": "cw-enet/1"` (ENet + Jolt); no `proto` = original protocol (RakNet + PhysX) |
| match server | gameplay (Unity legacy networking) | the game's own server code, run by the port: `--cw-dedicated` (+ `--cw-game-args "--map=bay7 --port=27015"`); clients `--cw-game-args "--connect --ip=<host> --port=27015"` or the server browser. Transport: `CW_Godot/src/Port/Net/GameNet.cs` (Godot ENet, UDP) |

## Run
```sh
cd ~/Desktop/CW/LegacyBackend && dotnet build 2>&1 | grep -E ' error |Error\(s\)'
dotnet bin/Debug/net10.0/CWServer.dll --port 80 [--moder]      # loopback only; routes on the Host header (cdn* = CDN)
python3 -I tools/inventory.py                                  # regenerate ACTIONS.md
```
State (all in `data/`, private, `.gitignore`): `accounts.json` (email -> user id, SHA-256 of the password, current
sessionHash, auth hash), `profiles/<uid>.json` (each account's profile in the `load` format + its mastering/roulette
state), `world.json` (clans), `misses.jsonl` (unanswered requests). The recorded live account keeps its live user id;
a new account starts from a copy of that profile (the live new-player profile was never recorded) under its own name.
Point the port at it with `--cw-net server=127.0.0.1:<port>`; `--lan` makes the backend listen on all interfaces.
Test: `_tools/mp_test.sh [map]` (backend + dedicated server + a client, separate accounts).

## Rules
- This server never forwards anything to the live servers. Missing **reads** get recorded with the port's `--cw-net record` (reads only).
- **Writes** (buy, skills, contracts, clans...) only take effect on the live server, so they can't be fetched safely. Take their
  rules from the client code that sends them and reads the reply, plus recorded data (prices, tables). If nothing
  defines a rule, leave the action open in ACTIONS.md rather than guessing (AGENTS.md rule 2).
