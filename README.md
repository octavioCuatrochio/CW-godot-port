# Contract Wars: Godot port

This project moves Contract Wars from **Unity 4.1.5** to **Godot 4.7 .NET**. The goal is the whole game
playable in Godot and looking the same as the original.

## How it works

- **The game code is the original's.** `CW_Godot/src/Game/` holds the original game's decompiled C# (Assembly-CSharp).
  It is changed only where a change is documented (decompiler losses, the Unity API moved to `CW.Port`, ported UI).
- **The engine side is native Godot.** `CW_Godot/src/Port/` implements what the game calls (`CW.Port` / `CW.UI`:
  transforms, rendering, physics, audio, animation, UI, networking) on Godot nodes. The Unity shim is gone.
- **The assets are the original game's.** Levels, prefabs, materials and shaders come from the original data and are
  loaded as they are. Nothing is redesigned or invented.
- **A fresh install needs no dev tools.** The launcher downloads the original CDN files (levels, weapons, camos, and
  the original installer for the client's own data files) and converts them in game (`src/Port/Convert/`).

## Layout

| Path | Contents |
|---|---|
| `CW_Godot/` | The Godot project: the game code, the engine side (`src/Port`), shaders, UI |
| `LegacyBackend/` | The original game's backend, rebuilt: web API, accounts, profiles, clans, server list, CDN. Kept for compatibility with the original client and servers (see `LegacyBackend/README.md`) |
| `MatchServer/` | The match server people play on: config, run and build scripts (see `MatchServer/README.md`). Runs the Rust server from `MatchServerRs/`; `ENGINE=godot` runs the game headless in dedicated mode (the reference) |
| `MatchServerRs/` | The Rust port of the dedicated match server (ENet, Jolt, Recast, bots), checked against the Godot server (see `MatchServerRs/PLAN.md`, `PROGRESS.md`) |
| `MasterServer/` | The remaster's own backend: accounts and login, player profiles, match-server list (see `MasterServer/README.md`) |
| `Unity/` | The original client: decompiled assemblies, extracted assets, CDN mirror (not in the repo) |
| `_tools/` | Dev converters, run scripts and test harnesses |
| `_reference/` | Captures of the original client, for comparison |

## Docs

- [`AGENTS.md`](AGENTS.md): instructions for agents working here
- [`BOTS.md`](BOTS.md): the server-side bots (design, code, settings, open items)
- [`REMASTERED.md`](REMASTERED.md): the remaster's architecture (servers, accounts, profile import) in one place
- [`HOTSPOTS.md`](HOTSPOTS.md): static analysis of the remaining per-frame, GC, network, UI, GPU and backend
  hotspots, with file:line evidence
- [`HISTORY.md`](HISTORY.md): everything recorded so far: working guide (layout, paths, tools, build and test),
  progress logs, plans, and the converter, PhysX, RakNet, anti-cheat and executable records

## Build

```sh
cd CW_Godot && dotnet build
```
