# AGENTS.md: porting Contract Wars to Godot

Goal: the whole game playable offline in Godot 4.7 .NET (`CW_Godot/`), visually matching the Unity 4.1.5 original.
Native-Godot migration: **`NATIVE_PLAN.md`** (phases 1-4, regression gate; phase 1 has step-by-step instructions).
Rewrite: **`REWRITE.md`** (status by area at the top; the rewrite list is complete; the pre-rewrite shim is tag `shim-checkpoint`).
Work list: **`PLAN.md`** (the complete to-do list; markers `[ ]` open, `[c]` compiles, `[x]` verified in a run). Log: **`PROGRESS.md`** (add a short entry per change).
Old asset notes: `ASSET_NOTES.md`.
Helper agents: **`DELEGATE.md`** (current delegated tasks, their context and strict limits; read it before starting).

**Be as brief as possible to save tokens.** No preambles, recaps or narration. Read only the lines you need (grep, `sed -n`),
not whole files. Show only error lines from builds. PROGRESS.md entries: 1-3 lines. Final reports: a few lines
(what changed, build result, what's left).

## Hard rules
1. **Never edit the game code** in `CW_Godot/src/Game/` (exception: NATIVE_PLAN.md phase 3, only the subsystem being ported) (decompiled Assembly-CSharp). Make Unity APIs work in
   `CW_Godot/src/Port/Engine/` (the API surface) and `CW_Godot/src/Port/` (the Godot side) instead. The only exception is a decompiler bug; document it in PROGRESS.md §2.
2. **Invent nothing.** Every number, formula and default comes from the decompiled C# (`src/Game`,
   `Unity/decomp/Assembly-UnityScript-firstpass/`), the Unity data (`CW_Godot/data/unity/*.json`, `Unity/AssetRipper_Export/`), the compiled
   shaders, or captures of the original (`_reference/traces/*.trace`, read with `apitrace dump`). If a value is unknown, say so; don't guess.
3. If AssetRipper output is wrong, fix the fork (`_tools/AssetRipper_src`), don't patch the result.
4. Offline only. Never send writes (saves, purchases) to the live servers. Keep `CW_Godot/data/server/archive.jsonl` private.
5. Never open windows on the user's desktop: always run under `xvfb-run` with `--rendering-driver opengl3`.
6. Don't smoke-test all maps unless asked; bay7 (local) and bay5 (CDN) are the test maps.

## Layout
- Top level: `CW_Godot/` (the Godot port), `Unity/` (original game: `decomp/` = decompiled assemblies, launcher, DecalSystem;
  `AssetRipper_Export/`, `_cdn/`, `_maps/`, `_entities/`, `_bundles_web/` = extracted/mirrored assets), `_tools/`, `_reference/`, `server/` (offline backend for both clients; see `server/README.md`, `server/ACTIONS.md`).
- `src/Port/Engine/*.cs` (namespace `CW.Port`, phase 5.10/5.11): the engine API the game calls (Objects, Components, Transform,
  math, Physics/Audio API, Animation, Assets/Material/Mesh/Textures, Misc); `src/Port/UI/GUI.cs` (namespace `CW.UI`, 5.12): GUI data
  types and state (UiState, UiStyle, UiContent, UiSkin). No `namespace UnityEngine` is left; src/Lib imports `CW.Port` too.
  Objects are Godot nodes, the game runs in Godot space;
  Unity space remains only at load (`Port/Space/UnitySpace.cs`, `Port/Loading`), at the shader edge (generated shaders are Unity
  programs) and inside the Shuriken simulation.
- `src/Port/`: the Godot side. `Runtime/` (CWBoot = game root and frame phases, UnityRuntime = lifecycle/messages/coroutines,
  BehaviourNode/AnimationHost hosts, component hooks), `Loading/` (UnityLoader: scenes/prefabs from baked data or JSON, JVal,
  Levels), `Render/` (SceneVisuals, Camera/Light/Shadow/Depth bridges, RenderLayers, ImageEffects, GeneratedShaders, TerrainDetails,
  RenderCache), `Physics/`, `Audio/` (AudioBridge), `Particles/` (Shuriken CPU simulation), `Animation/`, `Net/` (ENet/RPC,
  Godot HTTP), `Input/`, `UI/` (native forms), `Math/`, `Space/`, `Dev/` (DevHarness = every test switch, DevFlags = `CW_*`
  diagnostic env switches, SelfTest, LoadTiming).
- `_tools/arb2gd.py`: Unity compiled shaders (ARB/GLSL) → `CW_Godot/shaders/gen/**` + `index.json`/`blit_index.json`.
  Run it with `_tools/venv/bin/python -I _tools/arb2gd.py`. Never hand-edit `shaders/gen`.
- `_tools/unity_to_json.py`: Unity YAML → `data/unity` JSON + `guid_index.json`.

Version control: the repo is git (`main`). Commit each finished item; never commit ignored data (see `.gitignore`).

## Build and test
**Default mode: compile check only.** After a change, run only the incremental C# build and fix its errors:
```sh
cd ~/Desktop/CW/CW_Godot && dotnet build 2>&1 | grep -E ' error |Error\(s\)'     # must say 0 Error(s)
```
- No full compile: don't use `dotnet build --no-incremental`/`dotnet clean`/rebuild-all, don't re-import or export the Godot
  project, don't regenerate all shaders or re-export assets. (Running `arb2gd.py` is fine when your item changes the generator.)
- Don't run the game, matches, screenshots or `tests/*.gd` unless the user asks for a verification run.
- Mark the item `[c]` (not `[x]`) in PLAN.md and add a PROGRESS.md entry saying it is compile-checked only.
- On the "workpc" machine (Linux Mint) with this disk mounted, the toolchain only runs inside the disk's root:
  `sudo _tools/chroot_run.sh 'cd ~/Desktop/CW/CW_Godot && dotnet build'`, then `sudo _tools/chroot_run.sh --umount`.
  Compare `/proc/mounts` before and after: an earlier version of this script unmounted the host's /dev/pts and /dev/shm.

Regression gate (after each rewrite/refactor item): `_tools/gate.sh [quick] [outdir]` — bay7+bay5 shots vs `_baseline/` (MAE and
the distinct ERROR lines), then `mp_fight.sh` (kill, MatchEnd both, 3 profiles) and `mp_test.sh` (spawn, idsave). Never run two
test runs at once (they share ports and displays).

Verification runs (only when the user asks):
```sh
cd ~/Desktop/CW/CW_Godot && dotnet build 2>&1 | grep -E ' error |Error\(s\)'
CW_MAP=bay7 ~/Desktop/CW/_tools/run_match.sh --cw-render-from "@MATCH START+5" \
  --cw-shot "@MATCH START+9:/path/shot.png" --cw-dump "@MATCH START+9.5" --cw-quit "@MATCH START+10" > run.log 2>&1
grep -E 'ERROR|Exception' run.log | sort | uniq -c | sort -rn | head
```
Other switches: `--cw-http <when>:<relative url>` (game-signed request; record mode still blocks writes), `--cw-click @<event>+<s>:x,y`, `--cw-bots <when>:<n>`, `--cw-shaderdebug 1|2`, `--cw-httpdebug`.
Numeric shader checks live in `CW_Godot/tests/` (run: `xvfb-run -a godot-mono --display-driver x11 --rendering-driver opengl3 -s res://tests/<name>.gd` from CW_Godot).
Compare screenshots with `_reference/original_client/` and `_reference/original_*.png`. Look at the image; don't assume it worked.

## Reference captures of the ORIGINAL client (for parity checks)
`_tools/original_sandbox.sh --moder` runs the original under Wine in a network-less namespace with `_tools/replay_server.py`
standing in for the dead servers (nothing reaches the internet). Drive it with xdotool on display :77 (focus the "Contract Wars"
window; hold Return ~0.4 s). Console (backquote) `tutorial` hosts a match on the training map. Back up `~/.wine/user.reg` first.
Capture GL with `apitrace trace` around `wine CWClient.exe -force-opengl` (see PROGRESS_ARCHIVE.md "Reference harness").

## How to port each open PLAN.md item
**General recipe:** (1) `grep -rn` the API in `src/Game` to see how the game uses it. (2) Find the shim stub
(`grep -rn '{ }' src/Port`). (3) Implement Unity's documented behavior with the original's data. (4) Compile
check (`dotnet build`, 0 errors). (5) Mark `[c]` in PLAN.md and log it in PROGRESS.md. Screenshots and comparisons
only in a verification run the user asked for.

- **Shaders (unported/GLSL/blend modes):** extend `_tools/arb2gd.py` (`gen_deferred`/`gen_forward`/`gen_ff`/`gen_always`/
  `gen_blit`/`gen_blit_glsl`), regenerate, and route it in `GeneratedShaders.cs`. Map blend modes Godot can't express
  (e.g. Halo `OneMinusDstColor One`) by reading the destination (see `u_dst` in the blit include), or report it.
- **Image effects:** `ImageEffects.cs` (Blit chain, temporary RTs, OnRenderImage). Missing: `BlitMultiTap` (one sample offset per
  texcoord unit), `GL.*` immediate mode (`Misc.cs`; build an ImmediateMesh/canvas quad per Begin/End into the active RT),
  `GL.ClearWithSkybox`. The effect scripts are in `CW_Godot/src/Lib` / `Unity/decomp/Assembly-UnityScript-firstpass`: run them, never rewrite them.
- **Depth texture:** scene shaders already read Godot's depth texture as `_CameraDepthTexture` (bottom-up, no v flip). Image
  effects that need it (DoF, GlobalFog) need the Screen viewport's depth passed into the Blit chain.
- **Realtime shadows:** the Unity values are in the quality level (pixelLightCount 3, hard shadows, distance 40; PROGRESS_ARCHIVE.md §5c).
  Get shadow-map behavior from the `Internal-PrePassLighting` SHADOWS_* variants in `Unity/AssetRipper_Export/BuiltinShaders`.
- **Shuriken `ParticleSystem` (class 198/199, Components.cs stubs):** CPU simulation of the modules the CW prefabs enable
  (read them from the serialized JSON: InitialModule, ShapeModule, EmissionModule, ColorModule, SizeModule, VelocityModule,
  RotationModule, UVModule...), curves/gradients evaluated as Unity's MinMaxCurve/MinMaxGradient. Render camera-facing quads
  (ImmediateMesh/MultiMesh) with the material's generated shader and vertex color. Legacy emitters are unused; don't port them.
- **Projector, LensFlare/FlareLayer, Line/TrailRenderer, Graphics.DrawMesh:** Godot nodes created by `SceneVisuals` from the
  component's fields; the shaders come from the generator (`Projector/*`, `Hidden/Internal-Flare`).
- **Decals (`src/Lib/DecalSystem`):** that code builds meshes itself; check that its MeshFilter/MeshRenderer results get bound by `SceneVisuals`.
- **Animation gaps:** `Animation.cs`. Unity legacy semantics (layers high→low, weights, AnimationBlendMode.Additive).
- **Physics gaps:** `Physics.cs`/`PhysicsBridge.cs`. `PhysicMaterial` friction/bounce combine modes as in PhysX 2.8 (Unity 4).
- **GUI gaps:** `GUI.cs`/`GUIRoot.cs` (window focus order, DragWindow, text cursor). Check against the menu screenshots.
- **Game flow (full match, results, failing maps):** run the match, read the `[game]` console lines and exceptions, and fix the
  shim API that throws. Missing server responses: record them with `--cw-net record` (reads only; `WebArchive.IsWrite`).
- **QualitySettings / CaptureScreenshot / ReadPixels / Texture3D:** implement in `Misc.cs`/`Assets.cs`. `SetQualityLevel`
  must apply the level's values from `data/project_settings.json`.

## Reporting
State what you verified and how (compile check, or screenshot/log line/numbers in a verification run). If something is
unverified or approximated, say so in PROGRESS.md. Compile-checked work is `[c]`; only a verification run makes it `[x]`.
