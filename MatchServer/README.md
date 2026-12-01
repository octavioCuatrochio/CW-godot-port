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
