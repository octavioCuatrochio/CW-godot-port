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

## Android (work in progress: not running yet)
A match server as an Android app, on the X96 X6 box (Android 11, 4x Cortex-A55, 8 GB) that also runs the master server
(`../MasterServer/README.md`, Android). State on 2026-12-02: it boots, loads the game data and the `build` level, and
stops before logging in (open items below). Nothing is started at boot.

**Build** (from `CW_Godot/`, Godot 4.7.2 .NET export templates in `~/.local/share/godot/export_templates/4.7.2.stable.mono`):
```sh
export GODOT_ANDROID_KEYSTORE_RELEASE_PATH=~/.local/share/godot/keystores/debug.keystore \
       GODOT_ANDROID_KEYSTORE_RELEASE_USER=androiddebugkey GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=android
godot-mono --headless --export-release "Match Server (Android app)" ../MatchServer/build/CWMatchServer.apk   # 105 MB
godot-mono --headless --export-pack    "Match Server (Android)"     ../MatchServer/build/CWMatchServer.pck   # 5.2 GB
```
- The APK holds the engine, the .NET runtime, the game's assemblies and only `main.tscn` + `CWBoot.cs`. Its built-in
  arguments (preset option `command_line/extra_args`) are `--headless -- --cw-resource-pack <folder>/CWMatchServer.pck
  --cw-args-file <folder>/server.args`. Code changes need only the APK; the pack only when resources change.
- Why the split: an APK can't hold 5 GB, and Godot's official templates (release and debug) refuse `--main-pack` from
  outside the app ("compiled without support for path overrides"), so CWBoot loads the pack itself
  (`ProjectSettings.LoadResourcePack`) before anything else.
- Why `server.args`: Android does not hand `am start --esa command_line_params` to Godot (the activity sees no extras),
  so the game reads its switches from that file (`CW.Port.CmdLine`), including `--cw-env KEY=VALUE` for the account and
  paths (Android prints the command line to its log; the file stays in the app folder).
- .NET 9 for this export only (`CWRecomp.csproj`): Godot's prebuilt Android template supports net9.0, not net10.0
  (the other route is a Gradle build). The game compiles on 9 unchanged. Godot's export also needs `CWRecomp.sln` and
  `import_etc2_astc=true` (no texture uses VRAM compression, so nothing is re-encoded).

**On the device** (`/storage/emulated/0/Android/data/org.cwremaster.matchserver/files`, the app's own folder):
`CWMatchServer.pck`, `game/converted` + `game/cdn` (the launcher's install), `game/cdn/Levels/build.unity3d` (the Wine
cache's `build.unity3d` without its 4-byte version prefix: the box has no original install), `server/archive.jsonl` +
`server/profile_local.json` (`CW_ARCHIVE_DIR`), `server.args` (written by `android_run.sh`). Copy files there with a
stream, not `adb push`, which fails in Android/data ("remote fchown failed") and can leave nothing behind:
`adb exec-in "cat > <path>" < file`, or `tar -cf - dir | adb shell "tar -xf - -C <folder>"`.
Reinstalling the APK (`adb install -r`) keeps the folder.

**Run:** `./android_run.sh [android.env]` (settings as in `match.env`; `android.env` is private, holds the server
account `matchserver@local`, listed in the box master's `matchServerAccounts`), `./android_run.sh --stop`. Log:
`adb logcat -s godot`. The app must stay in the foreground: the box's screensaver and sleep were turned off
(`settings put secure screensaver_enabled 0`, `svc power stayon true`).

**Measured so far:** archive load ~40 s, the `build` level ~100 s (one frame), then idle at 20 fps with ~1 GB heap.

**Open items** (in order):
1. Not tested: `LocalContent` listed the Wine cache folder without checking it exists (`/.wine/...` on Android, no
   HOME) and threw during the login; a `Directory.Exists` guard is in the source, not yet in the installed APK.
2. Then: login as `matchserver@local`, loading bay7, registering with the master (`/v1/servers`), a client joining
   over the LAN, frame time with players and bots on the A55 cores.
3. Rebuilding/deploying is by hand (commands above); a script like `../MasterServer/android_deploy.sh` would help.

