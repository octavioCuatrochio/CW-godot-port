# Contract Wars: Godot port

This project moves Contract Wars from **Unity 4.1.5** to **Godot 4.7 .NET**. The goal is the whole game
playable offline in Godot and looking the same as the original.

## A port, not a rewrite

The project is a port at the moment, not a rewrite:

- **The game code hasn't been rewritten.** `CW_Godot/src/Game/` holds the original game's decompiled C#
  (Assembly-CSharp), unchanged.
- **A shim provides the Unity API.** `CW_Godot/src/UnityShim/` implements the parts of the `UnityEngine` API the game
  calls, on top of Godot. Game logic runs in Unity's coordinate space, and the bridges convert to Godot's.
- **The assets are the original game's.** Scenes, prefabs, materials and shaders are converted from the Unity data
  (AssetRipper export, compiled shaders) and loaded as they are. Nothing is redesigned or invented.

Replacing the shim with native Godot code, subsystem by subsystem, is planned in [`NATIVE_PLAN.md`](NATIVE_PLAN.md).
It hasn't started yet.

## What this repository does not include

This repository has only the port's own code. It doesn't redistribute anything from the original game, so a clone
won't build or run by itself. These paths are left out (see `.gitignore`):

| Path | What it is | How to recreate it |
|---|---|---|
| `CW_Godot/src/Game/` | The game's decompiled C# (Assembly-CSharp, firstpass) | Decompile your copy of the client |
| `CW_Godot/src/Lib/` (all but `cygwin_compat`) | Decompiled libraries: Ionic.Zip, JsonFx, zlib.net, DecalSystem, ImageEffects, UnityScript | Decompile your copy of the client |
| `CW_Godot/shaders/gen/` | Godot shaders generated from the game's compiled shaders | `_tools/arb2gd.py` |
| `_tools/runtime_shaders/` | ShaderLab strings the game builds at run time (SunOnGlass, Thermal) | Copy the strings from the decompiled `SunOnGlass.cs`/`Thermal.cs` |
| `CW_Godot/levels/bay7/`, `assets/`, `data/` | Maps, textures, sounds, scene data | AssetRipper export, then `_tools/unity_to_json.py` and `_tools/import_map.py` |

You need your own copy of the original Contract Wars client.

## Layout

| Path | Contents |
|---|---|
| `CW_Godot/` | The Godot project: the Unity shim, the port glue and the project files |
| `server/` | Offline backend for both the original client and the port (see `server/README.md`) |
| `Unity/` | The original client: decompiled assemblies and extracted assets (not included) |
| `_tools/` | Converters (Unity data to JSON, shaders to Godot), run scripts and test harnesses |
| `_reference/` | Captures of the original client, for comparison (not included) |

## Docs

- [`AGENTS.md`](AGENTS.md): working rules, how to build and how to test
- [`PLAN.md`](PLAN.md): to-do list for the port
- [`PROGRESS.md`](PROGRESS.md): change log
- [`NATIVE_PLAN.md`](NATIVE_PLAN.md): migration from the shim to native Godot

## Build

```sh
cd CW_Godot && dotnet build
```

Everything runs offline. Nothing is sent to the live servers.
