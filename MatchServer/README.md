# MatchServer/: the server people play on

One match (a map, a mode, up to N players) per process. The server is **`../MatchServerRs`**: a Rust port of the
game's dedicated server (the Godot game in `--cw-dedicated` mode), headless, a single native binary that needs only
the game's `converted/` data (no .pck, no .NET, no Godot). It registers with `../MasterServer` (`/v1`) and verifies
joining players there. This folder holds how to build, configure and run it.

The Godot dedicated server (`ENGINE=godot`: the game itself, `../CW_Godot`, headless) stays as the reference the Rust
server is checked against (`../MatchServerRs/PLAN.md`, the oracle) and as the legacy RakNet server for original
clients. Any game change goes into both.

## Run
```sh
./build.sh                         # cargo build --release -p cw-server -> build/cw-match-server
cp match.env.example match.env     # then edit: map, port, backend, server key...
./run.sh                           # or ./run.sh other.env for a second server (different PORT)
```
Every `match.env` setting is listed in `match.env.example`. Several servers on one machine = several env files with
different `PORT`s. The server needs the game's converted data (`GAME_DIR` with `converted/`, as the launcher installs
it). Open the UDP `PORT` in the firewall. Protocol: ENet + Jolt, listed with `"proto": "cw-enet/1"`.

`PERF=10` logs a `[perf]` line every 10 s (frame work time and the slowest frame's CPU time, frames over 50 ms, RSS,
players). `../MatchServerRs/tools/soak/soak.sh <backend> [seconds] [map] [mode] [bots]` runs a server with bots and
checks those lines (no frame over 50 ms after the warm-up, no RSS growth, no exceptions).

Navmesh cache: the bots' navmesh is baked once per map and kept in `~/.cache/cw-match-server/navmesh` (one file per
map and settings, keyed by a hash of the bake's input; ~0.5 MB for interchange). The next boot of that map loads it
(interchange: ~6 s bake -> ~0.1 s). `NAV_CACHE=<dir>` puts it elsewhere, `NAV_CACHE=off` always bakes. A changed map or
bake setting gives a new key, so stale files are never used; deleting the folder is always safe.

Several matches in one process: `cw-match-server ... --cw-match "--map=bay7 --port=27015 --mode=Deathmatch
--gameName=A" --cw-match "--map=site --port=27016 --mode=TeamElimination --gameName=B"` runs one match per
`--cw-match` (each a thread with its own level, physics, ENet port and master registration; the other switches are
shared). Log lines start with `[m<port>]`; the `[perf]` RSS is the whole process. Measured: interchange (4 bots) +
bay7 (4 bots) in one process, 20 fps each, ~587 MiB together (one interchange match alone: ~330-360 MiB). `run.sh`
still starts one match per env file; use the binary directly for this.

`ENGINE=godot` runs the Godot server instead (`ACCOUNT_EMAIL`/`ACCOUNT_PASS`, `TRANSPORT=enet|raknet`,
`SERVER_THREADS`: see the end of `match.env.example`); it uses `build/CWMatchServer.x86_64` (`./build.sh godot`)
when there is one, else the project from source.

## Bots
How the bots work inside (perception, decisions, aim, navigation, open items): [`../BOTS.md`](../BOTS.md). Play against them on this machine: `./local_bots.sh [map] [mode] [bots] [difficulty]`.

`BOTS=N` in `match.env` keeps N server-side bots in the match (code: `../MatchServerRs/crates/cw-game/src/bots/` and
`crates/cw-bots`, ported from `CW_Godot/src/Port/Bots/`). They are ordinary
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
- **Navigation:** a navmesh baked when the map loads from the map's own collision (a worker thread; ~0.15 s on bay7,
  ~3 s on interchange). Where the mesh stops short of a goal (a curb, a step) they walk the last metres and jump.
- **No XP farming:** experience and tasks need `playersRequiredForExp/Tasks` *human* players; bots never save a profile.
- **Admin console** (Admin permission, from a client): `bot_add [difficulty]`, `bot_remove [all]`, `bot_quota N`,
  `bot_difficulty D`, `bot_mode fill|normal`, `bot_join_after_player 0|1`, `bot_status`.
- Command line (what `run.sh` passes): `--cw-bot-quota N --cw-bot-quota-mode fill|normal --cw-bot-difficulty D
  --cw-bot-join-after-player 0|1 --cw-bot-chatter 0|1 --cw-bot-debug 1` (debug: decisions + a status line per bot
  every 10 s in the log).

## Build
```sh
./build.sh           # Rust server -> build/cw-match-server (needs cargo; the C++ of Jolt/Recast/ENet builds with cc)
./build.sh android   # -> build/android/cw-match-server for aarch64-linux-android (cargo-ndk + an NDK; see Android)
./build.sh godot     # the Godot server -> build/CWMatchServer.x86_64 (+ .pck): "dedicated server" export
```
The Godot export uses the preset "Match Server (Linux)" in `CW_Godot/export_presets.cfg` and needs Godot's **.NET**
export templates for the exact engine version (`~/.local/share/godot/export_templates/<version>.mono`).

## Where it registers
`BACKEND` = the master server (`../MasterServer`, `/v1`) it registers with (heartbeat), verifies players with
(`/v1/players/verify`) and reads the game data from (`/v1/gamedata`). `SERVER_KEY` = an official key from the master's
`config.json` `officialServerKeys`: an official server loads full profiles and saves players' match results; without a
key it is a community server (listed, unranked, never saves). `local_bots.sh` starts a local MasterServer for you.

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

## Android: the Rust server (not tested on a device yet)
`./build.sh android` cross-compiles the server for `aarch64-linux-android` (needs `rustup target add
aarch64-linux-android`, `cargo install cargo-ndk` and an NDK in `~/Android/Sdk/ndk` or `ANDROID_NDK_HOME`).
`./android_run.sh [android.env] [serial]` pushes it to `/data/local/tmp/cwmatch` over ADB and starts it as a plain
binary (no app, no root, no foreground requirement); `./android_run.sh --stop`. The device needs only the converted
data (`adb push <GAME_DIR>/converted /data/local/tmp/cwmatch/`, or `DEVICE_CONVERTED`), so the Godot app's open items
below (the 5.2 GB pck, `server.args`, the .NET runtime) do not apply. Log: `/data/local/tmp/cwmatch/server.log`.
The navmesh cache is `/data/local/tmp/cwmatch/navcache` there (no `$HOME`).
Open: the build has not been run on this machine (no Android Rust target installed), nor the server on the box; then
frame time with bots on the A55 cores (`PERF=10`).

## Android: the Godot server app (work in progress: not running yet)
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
`server/profile_local.json` (`CW_ARCHIVE_DIR`), `server.args` (written by `android_run_godot.sh`). Copy files there with a
stream, not `adb push`, which fails in Android/data ("remote fchown failed") and can leave nothing behind:
`adb exec-in "cat > <path>" < file`, or `tar -cf - dir | adb shell "tar -xf - -C <folder>"`.
Reinstalling the APK (`adb install -r`) keeps the folder.

**Run:** `./android_run_godot.sh [android.env]` (settings as in `match.env`; `android.env` is private, holds the server
account `matchserver@local`, listed in the box master's `matchServerAccounts`). Log:
`adb logcat -s godot` (`./android_run_godot.sh --stop`). The app must stay in the foreground: the box's screensaver and sleep were turned off
(`settings put secure screensaver_enabled 0`, `svc power stayon true`).

**Measured so far:** archive load ~40 s, the `build` level ~100 s (one frame), then idle at 20 fps with ~1 GB heap.

**Open items** (in order):
1. Not tested: `LocalContent` listed the Wine cache folder without checking it exists (`/.wine/...` on Android, no
   HOME) and threw during the login; a `Directory.Exists` guard is in the source, not yet in the installed APK.
2. Then: login as `matchserver@local`, loading bay7, registering with the master (`/v1/servers`), a client joining
   over the LAN, frame time with players and bots on the A55 cores.
3. Rebuilding/deploying is by hand (commands above); a script like `../MasterServer/android_deploy.sh` would help.

