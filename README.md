# Contract Wars: Godot port

Contract Wars, the tactical online shooter, moved from **Unity 4.1.5** to **Godot 4.7 .NET**: the original game,
playable again on today's Windows and Linux, with its own servers and server-side bots.

<p align="center">
  <img src="docs/images/ingame.png" alt="In game on Interchange" width="900">
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/images/launcher.png" alt="Launcher: server and game files"></td>
    <td width="50%"><img src="docs/images/login.png" alt="Launcher: sign in"></td>
  </tr>
  <tr>
    <td align="center"><sub>The launcher checks and installs the game files</sub></td>
    <td align="center"><sub>Sign in, import an original profile or start fresh</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/menu.png" alt="Main menu: weapon sets, kits and profile"></td>
    <td><img src="docs/images/browser.png" alt="Gamelist Browser with a Remastered server"></td>
  </tr>
  <tr>
    <td align="center"><sub>Main menu: weapon sets, kits and progression</sub></td>
    <td align="center"><sub>The server browser lists Remastered match servers</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/welcome.png" alt="Launcher welcome screen"></td>
    <td><img src="docs/images/loading.png" alt="Loading Interchange"></td>
  </tr>
  <tr>
    <td align="center"><sub>Launcher</sub></td>
    <td align="center"><sub>Joining a match on Interchange</sub></td>
  </tr>
</table>

## Contents

- [Play](#play)
- [What is in this project](#what-is-in-this-project)
- [Host a server](#host-a-server)
- [Build from source](#build-from-source)
- [Repository layout](#repository-layout)
- [Documentation](#documentation)

## Play

### Download

Builds for **Windows** and **Linux** (64-bit) are on the [Releases](../../releases) page:

| Platform | File | Start with |
|---|---|---|
| Windows 10/11 | `CWRecomp-windows-x86_64.zip` | `CWRecomp.exe` |
| Linux | `CWRecomp-linux-x86_64.zip` | `CWRecomp.x86_64` |

Unzip anywhere and keep the files together. A graphics card with **Vulkan** support is required.

**Updates.** At start the launcher checks this repository's releases. When a newer one is out it offers to update: it
downloads the zip, checks it against `SHA256SUMS.txt`, replaces the game's files and restarts. Keep the game in a
folder you can write to (not `Program Files`) for this; otherwise the popup links to the download page. `--cw-no-update`
or the environment variable `CW_NO_UPDATE=1` turns the check off.

**Making a release** (what the updater expects): raise `config/version` in `CW_Godot/project.godot`, build both
platforms, zip each build folder as `CWRecomp-linux-x86_64.zip` / `CWRecomp-windows-x86_64.zip` (one folder inside,
the game in it), add `SHA256SUMS.txt` (`sha256sum *.zip`), and publish a GitHub release tagged `v<version>` with the
three files. The repository must be public: the launcher reads the releases without signing in.

### First start

1. **Server.** Pick where to play:
   - **Remastered**: this project's own servers (accounts, profiles and match servers run by the project).
   - **Official**: the original game's servers, as the original client used them.
   - **Offline**: no server; play locally against bots (below). Needs one Remastered sign-in first.
2. **Game files.** Choose a folder (about 1 GB). The launcher downloads the original game files from the original
   content servers and converts them once; later starts only check them.
3. **Sign in.** On Remastered, sign in with your email. An email the server does not know yet offers two choices:
   **Import my profile** (copies your progress from the original servers once, with your consent) or **Start fresh**.
4. Pick a match from **Quick Match** or the **Gamelist Browser**.

### Play offline against bots

Each time you sign in on Remastered, the game keeps a copy of the game data it was sent (settings, game data, your
profile; never your password) in `offline/` of its settings folder (table below). After that, pick **Offline** in the
launcher: it starts without a server or an account form, and the main menu shows **Play locally**. There you choose the
map, the mode, how many bots (0-29) and their difficulty (easy, normal, hard, expert or mixed; a click on the button picks
the next one), and **Start** hosts the match in the game itself. The bots are the same server-side bots as on the
Remastered servers ([`BOTS.md`](BOTS.md)). What you earn offline stays on this computer, apart from your online profile.

The Remastered entry points at the project's public server, `https://cwremastered.duckdns.org`. To play on another
one (your own, e.g. `127.0.0.1:8080`), set its `address` in the `servers` list of the launcher's settings file
(created at the first start) and restart:

| Platform | Settings file |
|---|---|
| Windows | `%APPDATA%\Godot\app_userdata\CW Recomp\launcher.json` |
| Linux | `~/.local/share/godot/app_userdata/CW Recomp/launcher.json` |

```json
{ "name": "Remastered", "mode": "server", "address": "https://your.server.address" }
```

## What is in this project

- **The original game code.** `CW_Godot/src/Game/` is the original game's C# (Assembly-CSharp), changed only where a
  change is documented (decompiler losses, the Unity API moved to `CW.Port`, the ported UI).
- **A native Godot engine layer.** `CW_Godot/src/Port/` implements what the game calls (transforms, rendering,
  physics, audio, animation, UI, networking) on Godot nodes. No Unity runtime or shim is involved.
- **The original assets.** Levels, prefabs, materials and shaders come from the original data and load as they are.
  Nothing is redesigned or invented.
- **Its own servers.** A master server for accounts, profiles and the server list, and a match server rewritten in
  Rust: a single native binary per match, with server-side bots that play by the same rules as people.

```
                          +----------------------+
  Game client  --HTTPS--->|  Master server       |<---- heartbeat, player checks,
  (Windows/Linux)         |  MasterServerRs      |      profile saves (/v1)
       |                  |  accounts, profiles, |             |
       |                  |  server list         |             |
       |                  +----------------------+             |
       |                                             +----------------------+
       +---------------------- UDP (ENet) ---------->|  Match servers       |
                                                     |  MatchServerRs       |
                                                     |  one per match, bots |
                                                     +----------------------+
```

## Host a server

A Remastered setup is one **master server** and any number of **match servers**. Both are native Linux binaries
with no runtime to install, and both write daily log files with timestamps.

**Master server** ([`MasterServerRs/`](MasterServerRs/README.md))

```sh
cd MasterServerRs && cargo build --release
target/release/cw-master-server --port 8080 --data ./data --root /path/to/repo
```

For a public server, put it behind a TLS reverse proxy and follow
[`HARDENING.md`](MasterServerRs/HARDENING.md); [`deploy/`](MasterServerRs/deploy) has a Caddy configuration, a
systemd unit, a backup script and a privacy note template. Routes and data files: [`API.md`](MasterServerRs/API.md).

**Match server** ([`MatchServerRs/`](MatchServerRs/README.md))

```sh
cd MatchServerRs
./build.sh                          # build/cw-match-server
cp match.env.example match.env      # map, mode, port, master server address, server key, bots
./run.sh
```

Several servers on one machine use several env files with different ports. A server holding a key from the master's
`officialServerKeys` is official (ranked, saves progress); without one it is a community server (listed, unranked).
Bots: `BOTS=8` in `match.env`; how they think and play is described in [`BOTS.md`](BOTS.md).

**Logs.** The master writes `data/logs/master-YYYY-MM-DD.log` (logins, listed and dropped servers, every request);
each match server writes `logs/match-<port>-YYYY-MM-DD.log` (connections with addresses, joins and leaves, matches,
chat, admin commands, master server status, a status line every 5 minutes). Files older than 30 days are removed.

## Build from source

The game's assets are not in the repository; the launcher downloads and converts them at first start.

| Platform | Command | Output |
|---|---|---|
| Linux | `CW_Godot/compile_linux.sh` | `CW_Godot/build/linux/` |
| Windows | `CW_Godot\compile_windows.bat` | `CW_Godot\build\windows\` |

Both scripts install what they need when it is missing (the .NET 10 SDK, the matching Godot .NET editor and its
export templates) and write a log next to themselves. For development, `CW_Godot/play.sh` runs the project from
source, and `cd CW_Godot && dotnet build` compiles the C# alone.

## Repository layout

| Path | Contents |
|---|---|
| `CW_Godot/` | The Godot project: game code, engine layer (`src/Port`), shaders, UI, build scripts |
| `MasterServerRs/` | Master server: accounts and login, profiles, server list, the game's web API |
| `MatchServerRs/` | Match server: the dedicated server in Rust (ENet, Jolt physics, Recast navigation, bots), with its run and build scripts |
| `LegacyBackend/` | The original game's backend, rebuilt, for compatibility with the original client and servers |
| `_tools/` | Development converters, run scripts and test harnesses |
| `docs/images/` | The pictures in this file |

## Documentation

| Document | About |
|---|---|
| [`MatchServerRs/README.md`](MatchServerRs/README.md) | Running match servers: settings, bots, logs, Android |
| [`MasterServerRs/README.md`](MasterServerRs/README.md) | Running the master server, logs, code map |
| [`MasterServerRs/API.md`](MasterServerRs/API.md) | Master server routes, data files, profile import |
| [`MasterServerRs/HARDENING.md`](MasterServerRs/HARDENING.md) | What a public master server protects against |
| [`BOTS.md`](BOTS.md) | The server-side bots: design, code, settings |
| [`LegacyBackend/README.md`](LegacyBackend/README.md) | The rebuilt original backend |
| [`HISTORY.md`](HISTORY.md) | The full working record: guide, progress logs, plans |
