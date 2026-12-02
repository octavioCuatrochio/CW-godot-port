# MatchServer/: the server people play on

One match (a map, a mode, up to N players) per process. It is the game itself in dedicated mode (`--cw-dedicated`):
the same game code as the client (`../CW_Godot`), run **headless** (no window, no GPU), logging in with its own
account and registering in the server list. Nothing here is a copy of game code; this folder holds how to build,
configure and run it.

## Run
```sh
cp match.env.example match.env     # then edit: map, port, backend, account...
./run.sh                           # or ./run.sh other.env for a second server (different PORT)
```
`run.sh` uses the exported build in `build/` when there is one, else runs the project from source with `godot-mono`.
Every `match.env` setting is listed in `match.env.example`. Several servers on one machine = several env files with
different `PORT`s. The server needs the game's converted data (`GAME_DIR` with `cdn/` and `converted/`, as the
launcher installs it).

Open the UDP `PORT` in the firewall. `TRANSPORT=enet` (default) is the remaster's protocol (ENet + Jolt, listed with
`"proto": "cw-enet/1"`); `TRANSPORT=raknet` serves original Unity clients (RakNet + PhysX, listed like an original
server).

## Bots
How the bots work inside (perception, decisions, aim, navigation, open items): [`../BOTS.md`](../BOTS.md). Play against them on this machine: `./local_bots.sh [map] [mode] [bots] [difficulty]`.

`BOTS=N` in `match.env` keeps N server-side bots in the match (code: `CW_Godot/src/Port/Bots/`). They are ordinary
players to the server and to clients (same movement, weapons, spread, damage, scoring, replication) whose input comes from
an AI instead of a network connection, so a modified client can't tell them apart or exploit them.

- **Quota:** `BOT_QUOTA_MODE=fill` (default): humans + bots = `BOTS`, a bot leaves when a human joins (also when a human
  joins a full server). `normal`: always `BOTS` bots. `BOT_JOIN_AFTER_PLAYER=1` (default): no bots on an empty server.
- **Difficulty:** `BOT_DIFFICULTY=easy|normal|hard|expert|mixed`. It sets reaction time, how fast and how precisely
  they aim, how well they control spread (bursts, waiting for the spread to settle), whether they stop before shooting,
  strafe in fights, pre-aim corners, and how much they work as a team. Every bot also gets its own personality
  (aggression, ±15 % on its skills).
- **Fair:** a bot only knows what a player could: enemies in its field of view with clear line of sight (noticed over
  time: faster when close, central, moving or shooting, slower at night), gunshots (silencers are quieter) and running
  footsteps within earshot, the direction it was shot from, and its teammates' callouts. It remembers where it last saw or
  heard each enemy, and forgets.
- **Behaviour:** chases or holds the angle on an enemy it lost (by personality), investigates shots, trades when a teammate
  dies nearby, takes cover (a spot the threat can't see) when hurt, outnumbered or reloading, reloads in quiet moments,
  switches to the pistol when dry up close, throws grenades at enemies hiding behind cover (and runs from grenades),
  doesn't shoot through teammates. Roams to where the match's fights have been happening, spreading over different
  routes. Objectives: Tactical Conquest (attack/defend points, spreading over them), Target Designation (plant/defuse,
  guard the site). Team radio callouts (`BOT_CHATTER`).
- **Navigation:** a navmesh baked when the map loads from the map's own collision (a worker thread; ~0.2 s on bay7,
  ~4 s on interchange). Where the mesh stops short of a goal (a curb, a step) they walk the last metres and jump.
- **No XP farming:** experience and tasks need `playersRequiredForExp/Tasks` *human* players; bots never save a profile.
- **Admin console** (Admin permission, from a client): `bot_add [difficulty]`, `bot_remove [all]`, `bot_quota N`,
  `bot_difficulty D`, `bot_mode fill|normal`, `bot_join_after_player 0|1`, `bot_status`.
- Command line (what `run.sh` passes): `--cw-bot-quota N --cw-bot-quota-mode fill|normal --cw-bot-difficulty D
  --cw-bot-join-after-player 0|1 --cw-bot-chatter 0|1 --cw-bot-debug 1` (debug: decisions + a status line per bot
  every 10 s in the log).

## Standalone build
```sh
./build.sh      # -> build/CWMatchServer.x86_64 (+ .pck): Godot "dedicated server" export, visuals stripped
```
Uses the preset "Match Server (Linux)" in `CW_Godot/export_presets.cfg`. Needs Godot's **.NET** export templates for the
exact engine version (`~/.local/share/godot/export_templates/<version>.mono`); `build.sh` says so when they're missing.

## Where it registers
`BACKEND` = the server it logs in to, loads/saves players with and lists itself on: `../MasterServer` for the remaster
(put the match server's account email in MasterServer's `config.json` `matchServerAccounts`, or it can't save players'
match results), or `../LegacyBackend` for offline tests. The `/v1` heartbeat, official key and join tickets are not used
by the game yet.

## As a service (systemd example)
```ini
[Unit]
Description=CW match server %i
After=network-online.target
[Service]
ExecStart=/opt/cw/MatchServer/run.sh /opt/cw/MatchServer/%i.env
Restart=always
User=cw
[Install]
WantedBy=multi-user.target
```
