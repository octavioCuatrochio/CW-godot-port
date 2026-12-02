# MasterServer/: the remaster's own backend

What the remaster hosts centrally: **accounts and login, player profiles, the match-server list**. Match servers
(`../MatchServer/`) and players talk to it over HTTP + JSON. Independent of `../LegacyBackend/` (the original game's
API, kept for compatibility) and free to change: it is versioned under `/v1/`.

It serves the game directly: one port, two APIs.
- **The game's own web API** (everything outside `/v1/`): login (`init`), profile `load`/`save`, shop, clans... This is
  LegacyBackend's code compiled in (`MasterServer.csproj` includes `../LegacyBackend/src`), running on this server's
  account store (`MasterAccounts`) instead of LegacyBackend's. The launcher's "Remastered" server points here.
- **`/v1/`**: this server's own JSON API (below).

Differences from LegacyBackend's account handling: an unknown email does **not** create an account (the game's login
answers `result 2001`, and the launcher asks the player to import or start fresh); requests without a session get no
account (LegacyBackend falls back to the first account); only match-server accounts (`matchServerAccounts`) can load or
save another player's profile (`idload` / `idsave`); passwords are PBKDF2 hashes, not SHA-256.

## Run
```sh
cd ~/Desktop/CW/MasterServer && dotnet build 2>&1 | grep -E ' error |Error\(s\)'
dotnet bin/Debug/net10.0/CWMasterServer.dll --port 8080 [--data ./data] [--root ~/Desktop/CW] [--lan]   # loopback unless --lan
```
Plain .NET (no ASP.NET runtime needed). `--root` = the repo, for the game data recorded from the original servers
(`CW_Godot/data/server/archive.jsonl`: prices, maps, weapons...) and the seed profile. Game files come from the original CDN.
Point the launcher's "Remastered" server (`user://launcher.json`, `address`) at `host:port`. For the internet, put TLS in front (Caddy/nginx reverse proxy): passwords and
tokens travel in the request bodies/headers.

## On an Android device (ADB)
`./android_deploy.sh [adb serial]` builds this server for Android (arm64, NativeAOT with the Android NDK in
`~/Android/Sdk/ndk`) and installs it in `/data/local/tmp/cwmaster` over ADB (no root): the server binary, OpenSSL 3
(Termux's aarch64 build, hash-checked: Android's own libssl lacks what .NET's crypto needs), the game data
(`archive.jsonl`, `profile_local.json`, pushed only when changed) and `start.sh`/`stop.sh` (port 8080, all interfaces,
log `server.log`). `data/` (accounts) is kept across deploys. It is not started at boot: `adb shell
/data/local/tmp/cwmaster/start.sh`. The files it writes use System.Text.Json source generation (`MasterJson`), which
NativeAOT needs; keep new JSON code on `JsonNode` or add the type to `MasterJson`.

## Data (`data/`, private, not in git)
| file | what |
|---|---|
| `config.json` | created on first run: `protocols`, `serverTtlSeconds`, `officialServerKeys`, `matchServerAccounts`, `allowCommunityServers`, `maxServersPerIp`, `originalApi`, `originalVersion`, `importsPerIpPerHour` |
| `accounts.json` | id (from 1,000,000,000, above every original id), email, nick, PBKDF2-SHA256 password hash + salt, SHA-256 of the /v1 tokens and of the game's sessionHash, original user id if imported |
| `profiles/<id>.json` | each player's profile in the game's own `load` format (+ `server_mastering`, `imported_from`) |
| `fresh_profile.json` | what "start fresh" gives: made on first run from the seed profile with all progress reset. **Edit its money and unlocks** (`data.cr`, `gp`, `sp`, `weapons`...): the original servers' new-player values were never recorded, so they are the seed's |
| `world.json`, `misses.jsonl` | clans; game-API requests nothing answered (as in LegacyBackend) |
The server list and join tickets are in memory only (servers re-register every few seconds anyway).

## API (`/v1`)
| call | who | what |
|---|---|---|
| `GET /health` | anyone | `{ok, protocols}` |
| `POST /auth/register` `{email, password, nick?}` | anyone | start fresh: new account with `fresh_profile.json` (nick defaults to the email's name) |
| `POST /auth/import` `{email, password, consent: true}` | anyone | import from the original servers (below); the account gets the same email + password |
| `POST /auth/login` `{email, password}` | anyone | `{token, id, nick}`; token valid 30 days; unknown email: 404 `code 2001` |
| `POST /auth/logout` | player | ends that session |
| `GET /profile` | player | own full profile (game format) |
| `GET /profiles/<id>` | anyone / official server | public part (nick, level, stats) / everything |
| `PATCH /profiles/<id>` `{data: ..., stats: ...}` | official server | replaces those top-level parts (`user_id`, `imported_from` can't be set) |
| `GET /servers[?proto=cw-enet/1]` | anyone | listed match servers (official first) with `ip`, `port`, `official` |
| `POST /servers` `{proto, port, name, map, mode, players, maxPlayers, ...}` | match server | register / heartbeat (ip = as the master sees it) |
| `DELETE /servers/<port>` | match server | unlist (same ip) |
| `POST /tickets` `{server: "ip:port"}` | player | one-use join ticket for that server, 60 s |
| `POST /tickets/redeem` `{ticket, port}` | match server | `{id, nick}` of who joined, if the ticket was for this server |

Auth: players send `Authorization: Bearer <token>`; official match servers send `X-Server-Key: <key>` (a key from
`config.json`). A request with an unknown key is refused; with no key a server is listed as a community server.

## Importing a profile from the original servers
The launcher's login on "Remastered" answers 2001 for an email nobody registered. The launcher then shows a popup:
**Import my profile** (explains that the email + password are used once to copy the profile, and stored here only as a
salted hash) / **Start fresh** / Cancel. Import calls `/v1/auth/import` with `consent: true`; this server then:
1. signs in to the original servers with them (`?action=init`, the original client's signed request),
2. reads the profile (`?action=load`) and weapon mastery (`adm.php?q=customization/player/load`), read-only,
3. creates the account with the same email + password and the profile (ids remapped, clan membership dropped),
4. forgets the credentials (never stored or logged; the game-API error log prints paths only).
One import per original account (its user id is remembered), `importsPerIpPerHour` attempts per IP (so this server is
not a password-guessing proxy for the original one). Then the launcher sends the game's login again.

## Why it is shaped this way
- **Profiles are server-authoritative.** A player can read their profile but never write it; only official match
  servers (holding a key you issue) write match results. A modified client can't grant itself XP or items.
- **Anyone can host, only you rank.** Community servers are listed (unless `allowCommunityServers` is false) but can't
  touch profiles, so their matches are unranked.
- **Join tickets** prove to a match server who a player is, without the player handing their session token to a server
  someone else may run.
- **`proto`** is the same value the game writes for its own servers (`LegacyServers.Protocol`, `cw-enet/1`); bump it on
  an incompatible protocol change and list both while old clients are still around.
