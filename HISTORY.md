# HISTORY.md: Contract Wars -> Godot port

Everything the project recorded, in one file: the working guide, the progress logs, the plans and the
per-subsystem records (converter, PhysX, RakNet, anti-cheat, executable investigation). Each section is one of the
former docs, unchanged except for heading depth and links; `README.md`, `AGENTS.md` and `LegacyBackend/*.md` stay separate.

## Contents

- [Working guide: layout, paths, tools (was AGENTS_2.md)](#working-guide-layout-paths-tools-was-agents2md)
- [Progress log, 2026-11-28 onward (was PROGRESS.md)](#progress-log-2026-11-28-onward-was-progressmd)
- [Progress log, before 2026-11-28 (was PROGRESS_ARCHIVE.md)](#progress-log-before-2026-11-28-was-progressarchivemd)
- [Plan and open items (was PLAN.md)](#plan-and-open-items-was-planmd)
- [Native-Godot migration plan (was NATIVE_PLAN.md)](#native-godot-migration-plan-was-nativeplanmd)
- [Rewrite status by area (was REWRITE.md)](#rewrite-status-by-area-was-rewritemd)
- [In-game converter (was CONVERTER.md)](#in-game-converter-was-convertermd)
- [Asset notes (was ASSET_NOTES.md)](#asset-notes-was-assetnotesmd)
- [PhysX 2.8 port (was PHYSX.md)](#physx-28-port-was-physxmd)
- [RakNet transport (was RAKNET.md)](#raknet-transport-was-raknetmd)
- [Anti-cheat (was ANTICHEAT.md)](#anti-cheat-was-anticheatmd)
- [Executable and client investigation (was EXE_REPORT.md)](#executable-and-client-investigation-was-exereportmd)
- [Port gaps found in the executable (was EXE_ADDITIONS.md)](#port-gaps-found-in-the-executable-was-exeadditionsmd)
- [Delegation notes, retired (was DELEGATE.md)](#delegation-notes-retired-was-delegatemd)

---

## Working guide: layout, paths, tools (was AGENTS_2.md)


Goal: the whole game playable offline in Godot 4.7 .NET (`CW_Godot/`), visually matching the Unity 4.1.5 original.
Native-Godot migration: **[NATIVE_PLAN](#native-godot-migration-plan-was-nativeplanmd)** (phases 1-4, regression gate; phase 1 has step-by-step instructions).
Rewrite: **[REWRITE](#rewrite-status-by-area-was-rewritemd)** (status by area at the top; the rewrite list is complete; the pre-rewrite shim is tag `shim-checkpoint`).
Work list: **[PLAN](#plan-and-open-items-was-planmd)** (the complete to-do list; markers `[ ]` open, `[c]` compiles, `[x]` verified in a run). Log: **[PROGRESS](#progress-log-2026-11-28-onward-was-progressmd)** (add a short entry per change).
Old asset notes: [ASSET_NOTES](#asset-notes-was-assetnotesmd).
Helper agents: **[DELEGATE](#delegation-notes-retired-was-delegatemd)** (current delegated tasks, their context and strict limits; read it before starting).

**Be as brief as possible to save tokens.** No preambles, recaps or narration. Read only the lines you need (grep, `sed -n`),
not whole files. Show only error lines from builds. [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) entries: 1-3 lines. Final reports: a few lines
(what changed, build result, what's left).

### Hard rules
1. **Never edit the game code** in `CW_Godot/src/Game/` (exception: [NATIVE_PLAN](#native-godot-migration-plan-was-nativeplanmd) phase 3, only the subsystem being ported) (decompiled Assembly-CSharp). Make Unity APIs work in
   `CW_Godot/src/Port/Engine/` (the API surface) and `CW_Godot/src/Port/` (the Godot side) instead. The only exception is a decompiler bug; document it in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) §2.
2. **Invent nothing.** Every number, formula and default comes from the decompiled C# (`src/Game`,
   `Unity/decomp/Assembly-UnityScript-firstpass/`), the Unity data (`CW_Godot/data/unity/*.json`, `Unity/AssetRipper_Export/`), the compiled
   shaders, or captures of the original (`_reference/traces/*.trace`, read with `apitrace dump`). If a value is unknown, say so; don't guess.
3. If AssetRipper output is wrong, fix the fork (`_tools/AssetRipper_src`), don't patch the result.
4. Offline only. Never send writes (saves, purchases) to the live servers. Keep `CW_Godot/data/server/archive.jsonl` private.
5. Never open windows on the user's desktop: always run under `xvfb-run` with `--rendering-driver opengl3`.
6. Don't smoke-test all maps unless asked; bay7 (local) and bay5 (CDN) are the test maps.

### Layout
- Top level: `CW_Godot/` (the Godot port), `Unity/` (original game: `decomp/` = decompiled assemblies, launcher, DecalSystem;
  `AssetRipper_Export/`, `_cdn/`, `_maps/`, `_entities/`, `_bundles_web/` = extracted/mirrored assets), `_tools/`, `_reference/`, `LegacyBackend/` (offline backend for both clients; see `LegacyBackend/README.md`, `LegacyBackend/ACTIONS.md`).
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

### Build and test
**Default mode: compile check only.** After a change, run only the incremental C# build and fix its errors:
```sh
cd ~/Desktop/CW/CW_Godot && dotnet build 2>&1 | grep -E ' error |Error\(s\)'     # must say 0 Error(s)
```
- No full compile: don't use `dotnet build --no-incremental`/`dotnet clean`/rebuild-all, don't re-import or export the Godot
  project, don't regenerate all shaders or re-export assets. (Running `arb2gd.py` is fine when your item changes the generator.)
- Don't run the game, matches, screenshots or `tests/*.gd` unless the user asks for a verification run.
- Mark the item `[c]` (not `[x]`) in [PLAN](#plan-and-open-items-was-planmd) and add a [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) entry saying it is compile-checked only.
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

### Reference captures of the ORIGINAL client (for parity checks)
`_tools/original_sandbox.sh --moder` runs the original under Wine in a network-less namespace with `_tools/replay_server.py`
standing in for the dead servers (nothing reaches the internet). Drive it with xdotool on display :77 (focus the "Contract Wars"
window; hold Return ~0.4 s). Console (backquote) `tutorial` hosts a match on the training map. Back up `~/.wine/user.reg` first.
Capture GL with `apitrace trace` around `wine CWClient.exe -force-opengl` (see [PROGRESS_ARCHIVE](#progress-log-before-2026-11-28-was-progressarchivemd) "Reference harness").

### How to port each open [PLAN](#plan-and-open-items-was-planmd) item
**General recipe:** (1) `grep -rn` the API in `src/Game` to see how the game uses it. (2) Find the shim stub
(`grep -rn '{ }' src/Port`). (3) Implement Unity's documented behavior with the original's data. (4) Compile
check (`dotnet build`, 0 errors). (5) Mark `[c]` in [PLAN](#plan-and-open-items-was-planmd) and log it in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd). Screenshots and comparisons
only in a verification run the user asked for.

- **Shaders (unported/GLSL/blend modes):** extend `_tools/arb2gd.py` (`gen_deferred`/`gen_forward`/`gen_ff`/`gen_always`/
  `gen_blit`/`gen_blit_glsl`), regenerate, and route it in `GeneratedShaders.cs`. Map blend modes Godot can't express
  (e.g. Halo `OneMinusDstColor One`) by reading the destination (see `u_dst` in the blit include), or report it.
- **Image effects:** `ImageEffects.cs` (Blit chain, temporary RTs, OnRenderImage). Missing: `BlitMultiTap` (one sample offset per
  texcoord unit), `GL.*` immediate mode (`Misc.cs`; build an ImmediateMesh/canvas quad per Begin/End into the active RT),
  `GL.ClearWithSkybox`. The effect scripts are in `CW_Godot/src/Lib` / `Unity/decomp/Assembly-UnityScript-firstpass`: run them, never rewrite them.
- **Depth texture:** scene shaders already read Godot's depth texture as `_CameraDepthTexture` (bottom-up, no v flip). Image
  effects that need it (DoF, GlobalFog) need the Screen viewport's depth passed into the Blit chain.
- **Realtime shadows:** the Unity values are in the quality level (pixelLightCount 3, hard shadows, distance 40; [PROGRESS_ARCHIVE](#progress-log-before-2026-11-28-was-progressarchivemd) §5c).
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

### Reporting
State what you verified and how (compile check, or screenshot/log line/numbers in a verification run). If something is
unverified or approximated, say so in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd). Compile-checked work is `[c]`; only a verification run makes it `[x]`.

---

## Progress log, 2026-11-28 onward (was PROGRESS.md)


Last updated: 2026-11-27. Goal: the **whole game playable in Godot**, offline, using only original data.
Rule from the user: **don't guess; use Unity's own numbers and data.** When AssetRipper output is wrong, **fix AssetRipper**.
Also see `AGENTS.md` (paths, tools, and the earlier asset-migration notes).

---

### 1. Overall approach

The original decompiled C# runs **unchanged** in **Godot 4.7.2 .NET** (`godot-mono`, installed from the distro repos) on top
of a Unity-API compatibility layer. The game logic runs in Unity space. Conversion to Godot's axes (x mirrored) happens only
at the bridge.

```
CW_Godot/
  CWRecomp.csproj           Godot.NET.Sdk/4.7.2, net10.0. Build: `cd CW_Godot && dotnet build` (currently 0 errors)
  project.godot             autoload CWBoot, main scene main.tscn, assembly CWRecomp
  src/Game/                 decompiled Assembly-CSharp (853 files) + firstpass: the original game code
  src/Lib/                  JsonFx, DecalSystem, Ionic.Zip, zlib, UnityScript image effects, cygwin_compat
  src/UnityShim/            the UnityEngine namespace implemented on Godot (see §3)
  src/Port/LocalContent.cs  serves the game's content URLs from the local install (replaces the dead CDN)
  data/project_settings.json  Unity ProjectSettings (exported)
  data/unity/               every Unity scene/prefab/material/asset converted to JSON + clips + guid_index.json
  assets/                   textures, audio, fonts, glb models/scenes (AssetRipper)
  shaders/unity_lightmapped.gdshader   exact port of Unity 3.5's lightmapped fragment program
```

Run it: `cd CW_Godot && godot-mono` (the normal boot). `godot-mono --headless --quit-after N` is used for smoke tests.
Developer switch: `godot-mono -- --cw-scene bay7` loads one converted scene directly.

---

### 2. Changes to the game code (kept minimal, each documented)

| File | Change | Why |
|---|---|---|
| `src/Game/Assembly-CSharp/AdDownloader.cs` | `int num = 0` | decompiler lost the initializer (ad banners, unused offline) |
| `Request.cs`, `SocketHttp/Request.cs` | `leaveInnerStreamOpen:` | .NET renamed the `SslStream` argument |
| `src/Lib/JsonFx.Json/.../JsonWriter.cs` | `WriteDictionary` uses `IDictionary.GetEnumerator()` | .NET 9+ empty-Dictionary enumerator isn't an `IDictionaryEnumerator` (profile save threw) |
| `src/Lib/Ionic.Zip/*` | `Console.` → `System.Console.` | the game's global `Console` class shadows it when compiled together |
| `src/Lib/cygwin_x32r` | **replaced** by `src/Lib/cygwin_compat/Obscured.cs` | obfuscated anti-cheat library decompiles to invalid IL. `Obscured*` only hid values from memory editors; `CygWin32L` was the cheat check / connection emulator (no-op offline) |
| `VBuffer/VBuffer.cs` | `Init` returns at once | native Windows anti-cheat: decrypts `CW_Data_x86.dat` to a DLL in the drive root (deleting `*HO_*` files there) and calls its `Load(userID)`. Unportable; its exception also aborted the rest of `LoadProfile` |
| `Request.cs` | `Send()`: `if (CW.Port.WebArchive.Intercept(this)) return;` | live web API record/replay (`src/Port/WebArchive.cs`) |
| `MainGUI.cs` | QuickPlay: `if (CW.Port.WebArchive.Offline) EventFactory.Call("ShowCreateServer")` | no online servers offline |
| `ServerGUI.cs` | `ShowCreateServer` body (was empty in the release build): fresh HostInfo on an installed map, `Show()` | offline hosting UI |
| `CWRecomp.csproj` | NoWarn SYSLIB0011; System.CodeDom and System.Security.Permissions packages | `BinaryFormatter` helpers are dead code; Ionic needs CodeDom |

`Sample` (a component in the build scene) is AssetRipper's placeholder for a script that isn't in the DLLs. In the original
it was a "missing script", so the loader skips it.

---

### 3. Structure (2026-11-28)

The game code calls the `UnityEngine` API in `src/UnityShim/`; everything Godot-side lives in `src/Port/<area>/` (layout in
AGENTS.md, rewrite status in [REWRITE](#rewrite-status-by-area-was-rewritemd)). The history before 2026-11-28 (old sections 3-6, boot flow, assets pipeline, rendering
parity notes, and the dated log up to NATIVE_PLAN 1.2) is in **[PROGRESS_ARCHIVE](#progress-log-before-2026-11-28-was-progressarchivemd)**.

### Log (2026-11-28 onward)

- 2026-11-28 NATIVE_PLAN 1.3 CDN textures imported: `_tools/import_cdn_textures.py` copies the 150 recorded CDN textures
  (`data/webbundles/<sha1>/*.png`) to `assets/cdn/<sha1>/<file>` with import settings from the Unity TextureImporter that
  AssetRipper exported next to each one (mips = enableMipMap: 1 of 150 has mips; fix_alpha_border off). 150 files imported
  (two headless imports: create, patch, apply). `WebBundles.Load` (LocalContent.cs) loads the imported `res://` texture when
  present and keeps `Image.LoadFromFile` as the fallback. filterMode/wrapMode/linearTexture are Unity sampler state, not
  Godot import settings (the generated shaders carry filter/repeat on the uniform); all 150 are bilinear/repeat/sRGB, i.e.
  what the shader hints already do. Verified (`--cw-selftest`, bay5): PASS "CDN texture import ... imported 512x512 ==
  source pixels True" (byte-exact), and the load profile shows "CDN texture load (imported res://)" 150 calls. Load time did
  not improve: 1404 ms (9.36 ms/call, before) vs 1123/1526 ms (7.5/10.2 ms/call) — GD.Load of the .ctex reads and uploads
  the same bytes the PNG decode did. bay5 screenshot vs the 1.0 baseline MAE 21.78 (run noise 21.0), same view.
  Menu check (item's "weapon/camo icons"): ran to the main menu (login + profile, no host), clicked the profile screen's
  camo SELECT (1046,668 at 1366x768) and screenshotted the camo list (`_baseline/prof/menu_camo_a40.png`); template-matched
  the icon column against `_reference/original_camo_screen.png` (menu centred, +171 px): GSTORM 0.50, US4CESB 2.29, DPM
  0.28, BUGFDR 0.45, AORDES 0.09, KAMZEL 0.00, ZELPODL 0.32 mean abs error -> the same thumbnails, pixel-identical
  (STANDARD is the empty "no camo" cell in both). FLCTAR does not match (best 42.6; original icon mean 74 vs port 43) and
  the equipped row's own thumbnail is blank in this run; both are pre-existing (a run with `assets/cdn` moved aside, i.e.
  the old Image.LoadFromFile path, is identical to the imported one: whole menu frame MAE 0.09). The list order also
  differs (port sorts STANDARD first, the original capture lists the equipped camo first).
- 2026-11-28 NATIVE_PLAN 1.5 terrain alphamaps baked: `_tools/bake_terrain_textures.py` writes all 23 embedded alphamaps
  (class 28 in the 23 TerrainData assets, 128x128..1024x1024) to `assets/terrain/<data/unity path>_<name>.png`, decoded
  exactly like `UnityLoader.BuildRawTexture` and pre-flipped (rows reversed = the old load-time FlipY), mips per `m_MipMap`
  (all 1), fix_alpha_border off. `BuildRawTexture` loads the PNG when present (timed as "terrain alphamap load (imported
  res://)") and SceneVisuals uses it without the FlipY; the hex path stays as fallback. Verified: PNG == old runtime image
  (hex decode + FlipY) byte for byte on bay5 128x128, interchange 512x512 and old_sawmill 1024x1024; `--cw-selftest` bay5
  PASS "terrain alphamap import: bay5_terrain: from imported PNG=True 128x128"; bay5 alphamap 0.64 ms imported vs 11.6 ms
  hex decode+upload; bay5 screenshot vs the 1.0 baseline MAE 21.78 (noise 21.0; floor strip 30.95 vs noise 28.13) and
  imported-vs-hex same-build A/B MAE 19.1 — the same view, differences are the first-person pose phase.
- 2026-11-27 NATIVE_PLAN 3.1 networking (branch `native-3.1-net`, compile-checked only, gate not run): `src/Port/Net/GameNet.cs` = Godot ENetMultiplayerPeer polled on the main thread (RPC/state/welcome/kick packets in StreamPeerBuffer; reliable ch 0, Unreliable state on unreliable-ordered ch 1), `NetView`/`NetViewId`/`NetMessageInfo`/`NetStream`; peers are Godot ids (server 1 = Unity index 0; 0 normalised to server). 17 game files ported; shim `NetTransport.cs` deleted, `Network.cs` keeps only Ping. Removed: legacy MasterServer/NAT settings (Main, Globals), SetLevelPrefix, OnMasterServerEvent, `nat` console print (no Godot equivalent). Behaviour changes vs the shim: GetAveragePing = ENet RTT (shim 0, Unity real), local ipAddress = first non-loopback IPv4 (shim 127.0.0.1), duplicate-connection check compares peer ids (Unity: RakNet GUID; shim: index).
- 2026-11-27 NATIVE_PLAN 3.1 gate passed (worktree `~/Desktop/CW_net`, data linked from main, `.godot` copied): mp_test (UDP connect, join, spawn, idsave), mp_fight (alice kills bob, MatchEndFromServer on both, 3 profiles saved), bay7/bay5 at 1024 vs `_baseline/` *_2: MAE 5.1 / 5.4 (baseline noise 7.15 / 21.0); errors = baseline minus the TCP "Address already in use". Note `_baseline/` shots are 1366 wide: compare with `compare_frames.py port1024.png base1366.png`. Unchecked vs the old transport: bob's NRE in Forms.GameGUI after death (no old fight logs kept).
- 2026-11-27 REWRITE 3.7 native UI started (branch `native-3.1-net`): `_tools/ui_refs.py` (form fields → res:// via guid_index), `_tools/ui_scenes.py` (generates `ui/<Form>.tscn`), `src/Port/UI/` (UiRoot under the IMGUI canvas, UiText = MainGUI.TextLabel/TextField/CalcWidth/GetSettings + `Place` = GUIRoot text placement, UiButton = MainGUI.Button both draw states), `ui/cw_theme.tres` (GUIskin label). Ported: KillsGUI, MatchGUI, BattleScreenGUI (their OnGUI drawing deleted). Verified: bay7 1366 HUD crops vs `_baseline/bay7_1` (ammo MAE 14.1, killstreak 4.4; base1-vs-base2 24.2 / 8.5), kill feed vs an IMGUI capture in mp_fight (alice shot at `@rpc KillInfoFromServer+1.5`, render from the kill). MatchGUI blink/victory banner not seen in a run yet. Godot Labels never shrink below their text: use `UiText.Place`. Notes from the original kept: colours hex/256; additive aim mark draws white (MainGUI.color getter = accumColor) with Blend SrcAlpha One; shim Graphics.DrawTexture ignored colour+material. `@rpc <name>` triggers now also fire on local NetView delivery.
- 2026-11-27 REWRITE 3.7 ChatGUI native (ui/ChatGUI.tscn, ChatView): messages as RichTextLabel (Unity <color> → BBCode; the IMGUI path coloured the whole line with the first tag), input = TextEdit in the label style (GUIskin cursor/selection colours, max 100); PreGUI's key logic kept in ChatGUI.KeyDown/Prune, fed Godot key events in _Input (Return never reaches the edit box). UiText.CalcHeight: empty string = one line (Unity), Godot measured 0. Verified with new CWBoot switches `--cw-cvar g_chatEnabled=1 --cw-cvar g_chatRepaRequired=-1000 --cw-chat <when>:<text>` + `--cw-key Enter` (bay7 shot: prompt, caret, wrapped message). Note: chat is off in the recorded globals/CVars (g_chatEnabled=false, repa 100 needed).
- 2026-11-27 REWRITE 3.7 LoadingGUI native (ui/LoadingGUI.tscn in the new top layer `UiRoot.Top`, above the IMGUI canvas, because the game drew it in LateGUI after all forms). readyStyle/readyStyleBg via `ui_scenes.style_label` + `UiText.PlaceStyled` (GUIStyle → theme overrides + padding/anchor/wrap metadata). Click-to-continue and cancel kept as LoadingGUI.ReadyInput/CancelLoading. Verified: bay7 shots during load (splash, hint, 100 %, KB, spinner). READY state not reached in single-player runs (LoadingGUI.connected stays false there, as before).
- 2026-11-27 REWRITE 3.7 framework for the remaining forms: `UiDraw` (MainGUI helper API — Picture*, TextLabel, TextField, Button, Begin/EndGroup, CompositeText, RotateGUI, color/accumColor rules, disabled — plus GUI.Label/Box/Button/DrawTexture/BeginGroup with GUIStyles via `UiStyleBox`, on pooled Godot nodes in draw order), `FormView` (ui/<Form>.tscn root; runs form.Draw(ui) in the form's original pass: GameGUI/InterfaceGUI/LateGUI/MasterGUI), `_tools/ui_port.py` (renames the draw pass to Draw(UiDraw ui) and redirects only drawing calls). All views now run in `UiRoot.GuiFrame` = UnityRuntime.AfterLateUpdate (where Unity ran OnGUI): from _Process, Input.GetMouseButtonDown was already cleared (LoadingGUI READY click never registered). `CW_UIDEBUG=1` traces FormViews. Ported SpectactorGUI + SpectatorGUInamespace (21 files), SelectSpawnWindow, Samples. Verified: bay7 spectator (CW_NOJOIN + READY click at 832,616) vs `_reference/original_client/match/training_spectator_1.png`: same lines/colours/boxes at the same y (MMB line absent: g_allowDMSpectate false in our globals); loading READY state (readyStyle labels). Tool bug fixed: OnGUI overrides lost `override`.
- 2026-11-28 REWRITE 3.7 HUD batch via UiDraw/FormView: RadarGUI (+Radar, StandartRadar), BannerGUI (+BannerQueue* 8 files), TabGUI, RadioGUI, MatchResultGUI, TutorialGUI; MonoBehaviour OnGUI (FormView Pass 4): CrossHair, ShowCross, Thermal, Binocular. New in UiDraw: MainGUI's remaining helpers generated from MainGUI.cs (`_tools/ui_mainhelpers.py` → UiDraw.MainGUI.cs: ProgressBar*, CheckBox, toggles, sliders, VoteWidget, Dropdown, BeginScrollView ...), MainGUI upper/lastUpper, GUI.matrix (RotateAroundPivot/ScaleAroundPivot → node rotation/scale), native widgets (UiWidgets.cs: scrollbars/slider = GUIRoot maths, scroll view with 20×delta wheel, LineEdit/TextEdit fields in the GUIStyle, toggles), GUIStyle snapshot per call, GUI.enabled on buttons, `CW_UIDEBUG=2[:Form]` node dump. Verified bay7 1366 vs `_baseline/bay7_1` (IMGUI): radar MAE 0.3, contract/award panel 0.57; TabGUI (Tab held) full scoreboard. Not yet seen in a run: RadioGUI, MatchResultGUI, TutorialGUI, crosshair/thermal/binocular (weapon-specific).
- 2026-11-28 REWRITE 3.7 main menu native: MainGUI.InterfaceGUI → DrawInterface (FormView Pass 1, `Method`), converted with `ui_port.py --scoped` (35 methods reached from InterfaceGUI; bare helper calls / this.color → ui). UiDraw: GUI.SetNextControlName/FocusControl, pool slots never freed (type changes swap/insert: freed group nodes left disposed children). FormView passes fixed (LateGUI needs isRendering+Visible; PreGUI; standalone popup), views sorted by the game's pass and Forms.forms index. Verified: menu at LoadProfile+7 (1024) vs `_reference/original_client/main_menu_1024.png`: same layout (logo, buttons, profile/EXP, money, weapon tabs/grid/prices, kits, selected kit); original also shows a hover tooltip and the premium banner (other forms).
- 2026-11-28 REWRITE 3.7 menus/system batch native (UiDraw/FormView): Bank, Camouflage, Carrier (+CarrierGUINamespace), HallOfFame, Helpers, MainHelp, Mastering, Roulette, SearchGames, Server, Settings, WeaponViewer, ClanSystemGUI/*, LeagueGUI/*, namespaceMainGUI/*, ConsoleGUI/*, CWGUInamespace/*, UnityGUI.Forms/*, PopupGUI (DrawGame/DrawInterface + standalone login pass 6), PageManager + SplashGUI (LateGUI, top layer), CWGUI/DebugAnimations/DecalsAndTracersData/GuiManager/LoginGUI/SplashController (Pass 4). New: GUILayout = the shim's layout algorithm (UiLayout), DrawTextureWithTexCoords (AtlasTexture, UV flipped), Event.current.isMouse = per mouse event of the frame (RatingFrame), named-arg-compatible overloads. Widgets hover/click from the game's Input.mousePosition (Godot's GetGlobalMousePosition = the real cursor, not the scripted events). MainGUI's editable TextField = LineEdit (style alignment), no Godot background colour. Verified (1024 vs `_reference/original_client`): login popup MAE 0.0 (shot2.png), splash 0.6 (s3.png), main menu 3.1 (hover tooltip/banner differ); scripted Sign In and START clicks work through the native buttons. Other menus compile, not opened in a run yet.
- 2026-11-28 REWRITE 3.7 last IMGUI paths native: Console (LateGUI view `DrawLate`, slide textures via `UiDraw.GraphicsDrawTexture` + `ui/shaders/unlit_transparent`), Main's fps label (Pass 4), Main.OnGUI → `UiRoot.Passes` runs Forms.MasterGUI once per Godot key event (`UiInput`, MainGUI.GetKeyDown/GetKey/GetKeyUp) + once more; tutorial overlay moved from MainGUI.MasterGUI to `MainGUI.DrawMaster` (Pass 3, after menu forms); leaf helpers via UiDraw.Current: Tutor items, Thermal/Binocular textures, Page*, GUITextLabel, Helpers.Hint/HintList, Utility.DrawLine, HallOfFameUnit, KillsCounter, MainGUI.ShowHint. `SingletoneComponent.InstanceOrNull` (the per-frame Instance poll logged "not found": 54k lines). New CWBoot `--cw-render-until` (from/until repeatable). Verified bay7 1024: console opens/closes, MATCH START, HUD + menu shots, no new errors. Tutorial overlay, Thermal/Binocular, HallOfFame: compile-checked only. No game file calls IMGUI drawing now (only MainGUI's dead original helpers).
- 2026-11-28 REWRITE 3.7 IMGUI shim deleted: `GUIRoot.cs` (OnGUI dispatcher, GUICanvas, GUILayout), GUI drawing API (GUI.cs keeps GUIStyle/GUIContent/GUISkin/RectOffset, GUI state, GUILayoutOption factories), Input's GUI event queue, GUI-space `Graphics.DrawTexture`, 50 dead MainGUI draw helpers (`ui_mainhelpers.py` now reads them from tag shim-checkpoint). Style measuring → `Port/UI/UiMeasure.cs` (same code). Converter misses fixed: `mainGUI.` alias (PopupGUI, HelpersGUI, MainGUI.WeaponGUI), `Event.current.type.Equals(Repaint)` (FlashManager), VoteWidget mouse, ProcessingIndicator rotation. Muzzle flash `Particles/AdditiveSimple` → `ui/shaders/additive_simple` (vertex colour × tex × 2, SrcAlpha One, alpha test 0.01). Gate: build 0 errors; bay7 login/splash/console/match shots, MATCH START, match vs `_baseline/bay7_2` MAE 4.99; bay5 MAE 7.52 (noise 21.0); mp_test (spawn, idsave); mp_fight (kill + kill feed, MatchEnd both, 3 profiles). Errors = known `*_add`, dedicated NREs present in the reference run.
- 2026-11-28 REWRITE 3.7 menu checks (bay7 1024, clicks on the main menu): Settings, Career (summary + skills), Help, Gamelist ("not available" offline), Create-game popup render natively. Fixed: weapon hover used MainGUI.upper (IMGUI group offset, now always 0) → `ui.upper` (3 inRect calls; scoped converter maps bare `upper`); ShowWeaponInfo faded via MainGUI.color, not the builder → `ui.color` (converter: bare `color` without a local); GUI colours clamped to 0..1 like Unity's Color32 (a faded Alpha is negative; Godot drew it visible). Match HUD vs `_baseline/bay7_2` MAE 2.45.
- 2026-11-28 REWRITE 3.7 verification pass (bay7 menus, bay7/carpound/construction matches): Bank, Roulette (ShowRoulette), Packages, W-Tasks, Camouflage, Mastering, WeaponViewer (i_showWV=1), Clans, Career tabs, Repair popup, League notice, Hall of Fame frame, tutorial overlay (fresh-profile path), Radio wheel (TE carpound), MatchResult, Thermal, Binocular, ShowCross. Fixed: clicks routed in IMGUI order (first-drawn button under the mouse; Godot gave them to the top-most node: the weapon tile button stole the mastering icon's click) — `UiRoot.RouteClick`, `IImguiClick`; MainGUI.disabled → shared `UiDraw.Disabled` and `ui.disabled` in converted MainGUI code (tooltips through popups); DrawTextureWithTexCoords outside 0..1 sampled with the texture's wrap mode (`ui/shaders/texcoords.gdshader`; binocular mask, thermal grid). New dev switches: `--cw-event <when>:<EventFactory name>` (+ NewPlayerTutorial = LoadProfile's level-0 path), `--cw-vision <when>:thermal|binocular` (+ "@cw-vision on" trigger), `--cw-addcomp <when>:ShowCross|DebugAnimations`, `[cw-click]` press/release log. Blocked by data: League window (`ladder/info` live 500), rating tables. Unknown: Unity built-in skin label colour (fps debug label draws black). Gate: bay7 MAE 7.12, bay5 5.32 (noise 7.15/21.0), mp_fight 3 profiles + MatchEnd both.
- 2026-11-28 REWRITE 3.7 TacticalConquest (construction): team selection click → ChooseTeamFromClient, spectator hint, "Connection refused" popup after the dedicated exited; SelectSpawnWindow not reached (needs a running round; software GL too slow before the dedicated timeout). Test clicks are frame-based (press +3, release +6 frames): at a few s/frame they overlap, so tests need spaced clicks.
- 2026-11-28 REWRITE 3.7 CrossHair (admin `crosshair` tool) via `--cw-addcomp`: 1 px black lines at alpha 0.5 at row 384 / col 682 (pixel check). CWGUI: empty OnGUI in the original.
- 2026-11-28 REWRITE 3.7: Unity's built-in GameSkin read from the original `unity default resources` (`_tools/extract_builtin_gameskin.py`: GUIStyle records in GUISkin field order, 316/320-byte layout check; label text 0.9 grey, padding 0/0/3/3) → `GUI.skin` default (`Port/UI/BuiltinSkin.cs`); fps label verified light grey. SelectSpawnWindow verified (TC construction, round running; the shot is one rendered frame because software-GL frames outlast the network timeout). Career→Rating top-300 verified (earlier shot was before LoadRating finished). LoginGUI: no references in game code/scenes/prefabs (dead in the original). DebugAnimations: `<weapon>_reload` missing for modable weapons in the data (original bug); the scripted switch to the pistol did not happen. League window: `ladder/info` recorded as live 500, no body anywhere — blocked by data.
- 2026-11-28 REWRITE 3.7 DebugAnimations verified with the IZH-43 equipped from the menu (no exceptions; GUILayout text + Play/Stop). Built-in skin backgrounds (box/button) still missing: those built-in textures are not extracted.
- 2026-11-28 REWRITE 3.7 built-in GameSkin backgrounds: `_tools/extract_builtin_gameskin.py` also reads the serialized file's object table (v9, no type trees) and the 26 referenced Texture2D objects (ARGB4444/ARGB32, size check incl. 4-byte padding) -> data/unity/builtin_gameskin/<pathID>.png; BuiltinSkin loads them via Texture2D.LoadImage. Verified: DebugAnimations overlay box drawn (translucent dark rounded frame).
- 2026-11-28 REWRITE 4.1a native math: UnityEngine Vector2/3/4, Quaternion, Matrix4x4, Mathf and AnimationCurve compute with Godot math (Godot.Vector*, Quaternion, Basis, Projection, Mathf, Curve; `Port/Math/GodotMath.cs`), Unity space kept. `--cw-selftest` "math" vs a frozen copy of the Unity-reference implementation (`Port/Math/MathRef.cs`): 38 ops, 20k random cases each, all within float noise (max 4.8e-7; Matrix4x4.inverse 4.5e-6 relative: Godot inverts in float). Gate: bay7 MAE 7.95, bay5 4.17 (noise 7.15/21.0), mp_fight kill + MatchEnd both + 3 profiles.
- 2026-11-28 REWRITE 3.3 input on Godot InputMap actions (Port/Input/NativeInput.cs), 3.4 WaitForSeconds/Invoke on Godot SceneTreeTimers (resume frame still Unity's: timers are stepped after the scripts, measured one frame behind; selftest "waits" 35/35 on Unity's frame), 3.5a clips as Godot Animation bezier tracks (selftest "animation" 230 clips, 115,636 curves, max 6.5e-5). Fix to 4.1a: Godot Quaternion.Slerp / q*v need unit quaternions; non-unit inputs (the additive-animation delta) use Unity's formula — the first gate run caught it (dedicated threw in Animation.Apply 25k times, no MatchEnd); selftest now has non-unit cases. Gate: bay7 8.17 (pose phase; world identical), bay5 6.61, mp_fight kill + MatchEnd both + 3 profiles, mp_test spawn + idsave.
- 2026-11-28 REWRITE 4.1b-1/3.6 (branch native-space): Transform stores Godot-space TRS (g_LocalPosition/Rotation/Scale) and composes the hierarchy with Godot Transform3D; Unity API converts at the game edge; bridges (camera, light, shadow, collider, rigidbody, scene instances, physics write-back) use the Godot values directly. selftest "transform" (300 hierarchies, all queries vs Unity matrix chain, <1e-6). Gate: bay7 8.22 (pose phase), bay5 2.67, mp_fight kill + MatchEnd both + 3 profiles.
- 2026-11-28 REWRITE 4.1b-2 (branch native-space): the game runs in Godot space. Data converted at load (`Port/Space/UnitySpace.cs`); shim keeps Unity meaning (Euler/eulerAngles mirror angles, Cross swaps operands, AngleAxis negates, right = -x, worldToCameraMatrix Scale(-1,1,-1), Transform matrices Godot-space, rotations normalized like Unity, axial vectors/hinge limits flipped); shader edge mirrors world params; ~25 game sites marked `REWRITE 4.1b-2` (incl. SunOnGlass/OpticSight literal quads: the sun sprite shadowed bay5; decal/tracer/wire perpendiculars; mod Shift/AimDelta from server data). Verified: bay7 7.08, bay5 4.00, mp_fight (MatchEnd both, 3 profiles; ded errors = pre-existing 9 NRE + 1 cast), mp_test, selftest math/transform/space/animation PASS, strafe direction checked from camera dumps, bullet decals visible. Dev: `CW_NOSHADOW=1`, `dotnet build -p:CwSkip=<file>`.
- 2026-11-28 REWRITE 3.6a-c (branch native-space): every Transform owns a Node3D from creation (placeholder until a glb node is bound; BindNode moves its children over); node tree = Unity hierarchy (SetParent/clone/scene load reparent); pose written to the node on every change (bones still synced at frame end). Update/LateUpdate run from per-behaviour host nodes in Godot's process pass (BehaviourNode, priorities 0/1000; FramePhase Mid/End). Fixed: clone children's placeholders were matched by BindTree next to the duplicated nodes (shared/freed nodes, SpawnFromServer threw, camera off: bay5 MAE 104); template behaviour hosts no longer copied by Duplicate. Gate: bay7 7.02, bay5 8.65, mp_fight MatchEnd both + 3 profiles, mp_test spawn + idsave.
- 2026-11-28 REWRITE 3.6d/3.6e/3.5b (branch native-space): messages walk the node tree (sibling order = Unity order; bone children under the bone node; selftest 5503 objects 0 differ). Network on Godot SceneMultiplayer RPCs at a fixed CWBoot/Net node (Port/Net/NetNode.cs; deferred disconnect after the poll's packets, session-tagged events, live-peer set for ping/send). Animation: Unity blend in Godot types written to nodes, AnimationHost clock nodes at Unity's update point (AnimationTree rejected: not 1:1); selftest vs frozen blend max diff 0 over 73,342 channels. Fixed: Transform.Unit tolerance 1e-5 -> 1e-6 (Godot C# IsNormalized; Inverse threw in NewBillboard). Gate: bay7 7.01, bay5 17.88 (noise 21; frame-based test clicks race the first rendered frame, one run missed the join), mp_fight MatchEnd both + 3 profiles, mp_test spawn + idsave. Load ~10% slower (Join Finished 57 s vs 52 s), not profiled.
- 2026-11-28 REWRITE 2.4 rendering bridges write on change (Port/Render/RenderCache.cs: shader globals, cameras, viewports, lights, shadow/depth cams; shared per-frame Light scan; Renderer/Terrain registries for the shadow caster extent; light table upload on change). Gate quick: bay7 2.24, bay5 9.08. [REWRITE](#rewrite-status-by-area-was-rewritemd): status-by-area table.
- 2026-11-28 REWRITE 2.2 audio: 3D audio was silent (no audio-listener viewport held the camera); AudioListener3D in the Screen viewport posed like the Unity AudioListener; Unity 4 rolloff on every 3D player incl. one-shots, Godot attenuation off; writes on change. Selftest 'audio listener' 3D -200 -> -23.1 dB. 2.3 particles: CPU sim kept (no module maps 1:1 to GPUParticles3D; usage counts in [REWRITE](#rewrite-status-by-area-was-rewritemd)); PLAN C sub-emitters reopened (3 systems reference one). REWRITE phase-1 markers corrected (1.2/1.3/1.5 done earlier, 1.6 closed). Gate: bay7 7.01, bay5 3.26, mp_fight, mp_test.
- 2026-11-28 REWRITE 3.2: HTTP on Godot HTTPClient (Port/Net/GodotHttp.cs) for server/record modes and WWW; WWW async over the network; header filter case-insensitive. Gate: bay7 7.05, bay5 3.15, mp_fight, mp_test.
- 2026-11-28 REWRITE 1.4: generated materials shared per (Unity material, variant inputs, per-renderer uniforms); instance uniforms rejected (4096-slot global buffer). bay7 688 materials instead of 1393. Gate: bay7 2.23, bay5 8.77, mp_fight, mp_test.
- 2026-11-28 REWRITE 3.7 closed (League not verifiable offline), 3.8 Ping as ICMP (Unity semantics, offline rule), 3.9 reviewed (realtimeSinceStartup from Godot ticks; gaps: anisotropic filtering, display modes), phase 4 closed (Unity-space islands by design), dev harness split: CWBoot game root + Port/Dev/DevHarness. Gate: bay7 9.80, bay5 4.59, mp_fight, mp_test.
- 2026-11-28 Cleanup/refactor: bones-only pose flush, LookFlip, DevFlags (CW_* diagnostics in one place, CW_BATCH_OLDCAST removed), dead helpers; UnityShim/ = Unity API surface only, Godot side in Port/{Runtime,Loading,Render,Physics,Audio,Particles,Dev}; big files split by concern. Docs: AGENTS layout, REWRITE header, PROGRESS history -> [PROGRESS_ARCHIVE](#progress-log-before-2026-11-28-was-progressarchivemd), DELEGATE retired, PLAN weapon-switch item. Gate: bay7 9.72, bay5 6.25, mp_fight, mp_test.
- 2026-11-28 PLAN D weapon switch: no longer reproduces (key 1/2 both ways, bay7 shots + state probe); closed.
- 2026-11-28 Open-items pass: shadow caster set needs a ShadowCaster pass (sun sprite emptied cascade 0; extent now 294 = original); runtime ShaderLab strings generated (_tools/runtime_shaders); generator Blend One One exact (Godot blend_add is SRC_ALPHA,ONE; tests/blend_add_alpha.gd); particle collision in game space + sub-emitters; UnloadUnusedAssets reachability scan; Screen.resolutions from the OS; terrain Sobel 8->5 from CWClient.exe; anisotropic closed by data; visual bugs/decals/training shadow verified; _tools/gate.sh in repo; baselines refreshed (old kept *_before_shadowfix). Gate: bay7 9.76, bay5 49.65 vs old baseline (correct shadows, sun-ray check), mp_fight, mp_test.
- 2026-11-28 Team modes verified (TD bridge: match end -> result -> next round; side swap + win flags in MatchEnd); generator: GLSL _WorldSpaceCameraPos vec3 (bridge water compiles); depth-normals shader fixed; Vector3.Reflect any normal; LoadImage empty data. Gate: bay7 0.15, bay5 1.17 (new baselines), mp_fight, mp_test.
- 2026-11-28 Playtest fixes. bay5 sky band: arb2gd gen_ff took the SubShader-level LIGHTMODE tag (no Pass before it) and emitted an opaque white stub for Particles/VertexLit Blended (bay5 `distantfog` drawn fully fogged = cream polygon); now only a pass's own tag counts, and Vertex passes with programs fall through to gen_always, which supports LightMode Vertex (unity_LightColor/Position/Atten from cw_vertex_lights, same light pick as ff_light; state.lightmodel.ambient = cw_ambient_ff). Newly generated: Custom/Smoke1, Global Fog/Particle Alpha Blended Lighted (+soft), Reflective/VertexLit indexed. Verified: bay5 horizon shots (haze gradient, no band), gate quick bay7 3.04 / bay5 0.58, no new errors. Vertex-light atten for spots (x,y) follows Unity's documented layout, not traced. Blocky arm shadows: not a bug (hands receiveShadows=1; cascade 0 r 6.7 m / 1024 px = 1.3 cm texels ≈ 24 px at arm's length, same formulas as the original at this quality level).
- 2026-11-28 Phase 5 (branch native-5, game code edited with user OK): 5.1 editor-only Gizmos/Debug.Draw*/Break removed; 5.2 PlayerPrefs -> CW.Port.Prefs; 5.3 SystemInfo -> Godot OS/RenderingServer (surface kept 3 members for src/Lib); 5.4 Application isEditor/isWebPlayer/isPlaying folded, ExternalCall/Eval removed, OpenURL -> OS.ShellOpen; 5.5 Debug.Log* -> CW.Port.Log (Debug forwards for src/Lib). Checked: build, bay7 shots (scene + 25 [game] log-callback lines unchanged), mp_test (spawn, 2 idsave). Not run: full gate/mp_fight. Note: dedicated log has "NotSupportedException: network argument type Int32[]" (GameNet; not confirmed whether pre-existing).
- 2026-11-28 Phase 5.6-5.8: Input -> CW.Port.GameInput (UnityEngine.Input deleted); Time -> CW.Port.GameTime, Screen -> CW.Port.Display (Unity classes forward for src/Lib; game realtimeSinceStartup = Godot ticks); WWW/WWWForm/ContentResolver -> CW.Port.WebRequest/WebForm/ContentResolver. Checked: build, bay7 (strafe, key-1 switch to Secondary, HUD, 25 [game] lines), bay5 (CDN content loads, scene ok). Not run: full gate, mp_fight.
- 2026-11-29 Phase 5.4b Application part 2 -> CW.Port.App (targetFrameRate returns the stored value incl. -1; Quit/dataPath/runInBackground/LoadLevel*Async; RegisterLogCallback -> CW.Port.Log). 5.9 coroutines -> async CW.Port.Routine (Port/Runtime/Routine.cs), Invoke* -> CW.Port.Invokes; IEnumerator scheduler, StartCoroutine/Invoke members, Coroutine/WaitFor* deleted; two bare LoadAllAsync() no-op calls removed. Checked: build, selftest waits 35/35, full gate bay7 2.60 bay5 1.35, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2.
- 2026-11-29 GameNet: int[] RPC argument (SendAdditionalData no longer throws); DevHarness guards Peer.ServerGame/ClientGame before Peer exists. mp_fight: MatchEnd both, no Int32[]/harness NREs; open: BannerGUI.Draw NRE on the killed client (NATIVE_PLAN cleanups).
- 2026-11-29 Phase 5.10-5.12: src/UnityShim deleted; all UnityEngine types now `CW.Port` (src/Port/Engine, Port partials) / `CW.UI` (GUI data types+state, src/Port/UI/GUI.cs); game `using UnityEngine;` -> `using CW.Port; using CW.UI;`; namespace UnityEngine = src/Port/Compat (Lib forwarders + global using aliases; Lib unchanged). No math type matched a Godot type exactly (NATIVE_PLAN 5.11). Checked: build, selftest 88 PASS (same as before), full gate bay7 2.49 bay5 0.73, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2. Keepalive cast and killcam NRE traced to original behaviour.
- 2026-11-29 Phase 5.11-5.12 finished, Lib on CW.Port: 230 game Mathf calls that only forwarded to Godot now call Godot.Mathf; IMGUI names gone (OnGUI helpers -> DrawAt, GUI -> UiState, GUIStyle/GUIContent/GUISkin -> UiStyle/UiContent/UiSkin); src/Lib imports CW.Port (user OK), src/Port/Compat deleted, no namespace UnityEngine left. Bug fixes (user OK; original-game bugs): BannerGUI killcam Ammo null, keepalive Convert.ToBoolean, RadarGUI/SpectactorGUI/BannerGUI OnConnected without ClientGame (dedicated), Console log callback after destroy (quit). Port fix: GameObject.DestroyNow sends OnDisable/OnDestroy to all its scripts before freeing components (Unity order; NewBillboard.OnDestroy read a freed renderer). Checked: build, full gate bay7 2.85 bay5 1.10, mp_fight MatchEnd both + 3 profiles (ded and alice 0 errors), mp_test spawn 2 idsave 2.
- 2026-11-29 NRE sweep (user request): StartData.WeaponShaders.Replace.Init skips while the hands are not attached yet (ClientNetPlayer retries 1 s later); Downloader.DownloadMeta skips the empty <map>_add metas the CDN serves (200, 0 bytes); DevHarness match-points reads Main.GameModeInfo link by link. Full gate bay7 2.23 bay5 0.41, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2; no NullReferenceException (incl. first-chance) in any gate log.
- 2026-11-29 Perf pass (user request; profiled bay7 with dotnet-trace + perf under xvfb/llvmpipe). CPU: per-type cached FindObjectsOfType/FindObjectOfType (rebuilt on component creation, same filter/order), light registry (was a scene scan per bridge per frame), OnWillRenderObject/FixedUpdate registries with bound delegates, cached activeInHierarchy (global hierarchy stamp), per-Transform world-cache versions (was global invalidation), physics syncs only moved colliders and writes changed poses only (static colliders were re-posed every frame), Freeze flag kept C#-side, light table built in C#, interned StringNames (`Port/Runtime/SN.cs`), UI label overrides/measure written on change, sky/display/env writes on change (sky radiance Automatic), Screen size per frame, analytic collider AABBs, disposed per-frame Godot arrays/ray queries. Shaders (generator + include): CW_NO_TANGENT (Godot warned per particle draw: a managed stack trace each time, ~47% of the main thread), shadow/depth cameras skip the light loop and no-caster passes discard first (CW_HAS_SHADOW_SKIP), point/spot light loop culled outside the light range, shadowed spot/point lights outside every camera frustum get no shadow map. bay7 llvmpipe frame: ~1.2-1.8 s -> ~0.6 s (93% of CPU was llvmpipe, i.e. GPU-bound). `--cw-debug` prints `[cw-fps]` (frame ms, draws, viewports, material sharing). Gate: bay7 scene MAE 0.78 vs the pre-pass build (both ~31-37 vs the stale _baseline: hands/weapon differ), bay5 25.0, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2.
- 2026-11-29 Perf pass 2 (menus/UI + animation): Release-optimized JIT (`<Optimize>`), UiDraw node-property cache (UiDraw.State.cs; writes only on change), Label text/wrap/align cached C#-side, hidden UiButton/UiStyleBox stop processing, view sort without per-frame allocations, Texture2D size cached, realtimeSinceStartup without engine call, empty _Notification overrides on host nodes, blend without LINQ/allocations, Godot bezier evaluation in C# (bit-exact port of animation.cpp), cached Cache-bundle hashes. Checked: CW_BEZIER_CHECK 6.3M samples 0 differ, selftest animation blend max |d| 0 (88k channels), bay7 shot MAE 0.75 vs the 09:59 build, bay5 ok, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2.
- 2026-11-29 Perf pass 3 (perf + dotnet-trace, bay7 and main menu): bezier curves keep their last sample (same bits), frozen RigidBody3D poses written only on change (per-body stamp bumped by Teleport/Freeze/simulation), Display size re-read only after the viewport's size_changed (same per-frame latch), shadow light filter evaluated once per light, empty _Notification on UiBar/UiView/InputTracker/NetNode/DevHarness, Matrix4x4 == field-wise. Checked: CW_BEZIER_CHECK 10.5M samples 0 differ, selftest animation blend max |d| 0, 90 selftest PASS (CaptureScreenshot FAIL pre-existing: /tmp/v), gate bay7 5.18 / bay5 1.69 vs the pass-2 shots, mp_fight MatchEnd both + 3 profiles, mp_test spawn 2 idsave 2. Finding: under llvmpipe the menu/game main thread is mostly Mesa; managed code is now ~1 ms/frame (menu) and ~8 ms/frame (bay7).
- 2026-11-29 Tried: threaded texture prefetch at scene load (ResourceLoader.LoadThreadedRequest for the scene's and its materials' textures). No measurable load-time gain in 2+2 runs (noisy host, load avg 7-10) and one prefetch run missed MATCH START; reverted.
- 2026-11-29 Perf instrumentation: `[cw-fps] viewports` now shows per-viewport render time [CPU/GPU ms] (CWBoot, `--cw-debug`). bay7 llvmpipe: UnityScreen ~660 ms (430k prims, 603 draws) of ~1270 ms/frame; 10 shadow viewports ~300 ms total; root 56. Remaining cost is software GL raster, not managed code; no further change made (a real GPU is needed to judge shadow/scene cost).
- 2026-11-29 GPU run (Radeon Vega 8 iGPU/radeonsi via headless `cage`, WLR_BACKENDS=headless, Godot --display-driver wayland, window 1280x672; click coords shifted -43/-48): bay7 match 27-30 ms/frame (~35 fps), 466 draws, 515k prims. GPU ms: UnityScreen 12-17, UnityCameraDepth 4.5-6, spot/point shadows ~5 total, root/blits ~1.5. Main-scene fill/vertex cost dominates; llvmpipe numbers (1.3 s) were not representative.
- 2026-11-29 GPU breakdown (Vega 8, bay7): CW_FX_MAX=0 (no image effects) 21.5 ms vs 27-30 ms. Chain = AntialiasingAsPostEffect (FXAA2) + SunOnGlass (original behaviour); UnityScreen 7.8 ms without vs 12-17 with (HDR target + blit viewports), depth viewport 3.2-4.5 ms, shadows ~4 ms. LODGroup already implemented. No code change: lowering depth resolution or dropping FXAA would change the image, and the cost is spread over several passes, not one hotspot.
- 2026-11-29 Dev switch `--cw-event <when>:Quality=0..5` (UserGraphics.Level + OnProfileChanged; prints [cw-quality]). GPU bay7 at VeryLow (level 0, shadowDistance 5, QualitySettings 0, game postEffects off): 29-37 ms/frame, no faster than the default level; FXAA + SunOnGlass chain, shadow viewports and 515k prims unchanged. The port's cost does not follow the game's quality level (AntialiasingAsPostEffect is not gated by it; shadow viewports still rendered; lodBias/pixelLightCount not reducing draws).
- 2026-11-29 shadowDistance now also cuts spot/point light shadows (ShadowBridge.InAnyView: light range sphere wholly beyond QualitySettings.shadowDistance from every camera gets no shadow map; Unity applies the shadow distance to all light types). VeryLow (distance 5): shadow viewports 9 -> 1 (draws 466 -> 444). Timing not conclusive: GPU frame times drifted up during this session regardless of build (same default build 27-30 ms earlier, 44-48 ms later; external load/thermal), so A/B numbers are noise. Compile-checked + viewport count verified only.
- 2026-11-29 Live servers (user override of AGENTS rule 4, reads only): login + `?action=gethosts&type=with_friends&version=1.6797` recorded in record mode (writes blocked; 956 hosts, 11 with players, entries ip/port/mapIndex/gameMode/password/forceNAT/platform). The game servers answer RakNet UDP: unconnected ping `01 | u64 time | magic 00ffff00fefefefefdfdfdfd12345678` -> `1c | u64 time | u64 guid | magic | string` (RakNet 4 layout; the 4-byte-time variant gets no reply). Next: connection handshake (0x05/0x06/0x07/0x08/0x09...) and Unity's RPC/NetworkView layer on top, from CWClient.exe (Ghidra project ~/ghidra_cw).
- 2026-11-29 Session summary. (1) Perf: GPU (Vega 8 via headless cage) bay7 ~27-30 ms/frame; main pass is pixel-bound (half-res = 3.3x faster), not geometry (~170k tris), not pixel lights (CW_PIXLIGHTS=0) nor shadows (CW_NOSHADOW=1). Quality level 0 gives no speedup: the heavy cost is generated fragment shaders / overdraw, independent of the game's quality settings. Temporary experiment switches (committed by an earlier `commit -a`): CW_PIXLIGHTS (LightBridge), CW_XSCALE (ImageEffects.BeginFrame), CW_MATDUMP + CW_HIDESEQ (CWBoot.FpsTick); remove or promote to DevFlags. Next: find which generated fragment shaders dominate (per-material GPU timing) and compare with the original's shaders. (2) RakNet: see [RAKNET](#raknet-transport-was-raknetmd) (plan + status); decomp in _reference/unity_player_decomp/raknet/. (3) Dev: `--cw-event <when>:Quality=0..5`; shadowDistance culls spot/point shadows.
- 2026-11-29 [EXE_ADDITIONS](#port-gaps-found-in-the-executable-was-exeadditionsmd): review of the launcher, CWClient.exe strings and port gaps (code reading only; top item: OnTriggerEnter/Exit never dispatched).
- 2026-11-29 [RAKNET](#raknet-transport-was-raknetmd): offline handshake layout read from the decomp (0x09/0x0a/0x04, MTU 1492/1200/576), Unity-layer inventory, no NAT hosts in the recorded list. Not implemented or probed.
- 2026-11-29 Exe/client investigation: [EXE_REPORT](#executable-and-client-investigation-was-exereportmd) (exe, engine behaviour, assemblies, anti-cheat, security notes); [RAKNET](#raknet-transport-was-raknetmd) now has the protocol read from the exe. Static analysis only, no port changes.
- 2026-11-29 [c] RakNet + Unity 4 NetworkView transport (`--cw-transport raknet`, `src/Port/Net/RakNet/`), written from the exe; HTTP untouched. Compile-checked only: never run, no wire test against the original.
- 2026-11-29 RakNet verification run: mp_test.sh (new CW_EXTRA) over RakNet reached SpawnFromServer both ways; public servers from the earlier host list don't answer; live login not possible (port's saved login overwritten by the test account).
- 2026-11-29 RakNet on public servers: join accepted, then dropped 5.0 s later (likely the anti-cheat heartbeat; not emulated, see [RAKNET](#raknet-transport-was-raknetmd)). Added CW_NETLOG timestamps/args and connection-state traces.
- 2026-11-29 RakNet re-verify: mp_test.sh over --cw-transport raknet (bay7) reached SpawnFromServer in client and dedicated logs; only ERROR is 'Level bay7_add not in build settings'. No layer changes. Public servers still drop the port 5 s after join (anti-cheat heartbeat, not emulated).
- 2026-11-29 RakNet vs the real client: new `_tools/original_vs_port_test.sh` (run inside `original_sandbox.sh`, no live
  server) has our dedicated server (--cw-transport raknet, bay7) accept a join from the real unmodified CWClient.exe
  (console `connect 127.0.0.1 27015`). Handshake, view IDs, OpenConnectionSecure/Finished and bidirectional state sync
  all confirmed in our server's net log and the client's debug HUD. First-ever test against the real client; previously
  untested per [RAKNET](#raknet-transport-was-raknetmd). Fixed along the way: original_sandbox.sh documents a `$CW_SHOT` screenshot helper that was
  never defined (tool doc bug, not game code) — worked around with `import` directly in the new script.
- 2026-11-30 Anti-cheat decompiled and reimplemented ([ANTICHEAT](#anti-cheat-was-anticheatmd); recomposed source `_reference/unity_player_decomp/cygwin/CygWin32L.recomposed.cs`; `_tools/cygwin_deobf.py` decodes the ConfuserEx string layer and flattens the CFF bodies). The RakNet channel is the last int of every client state packet: `CygWin32L.GetEmuState()`, a counter starting at 2 that turns 0 when any of seven checks fires; the shipped client never called `Init`, so only the counter, the violation mask and the keepalive were live. Port: `Lib/cygwin_compat/CygWin32L.cs` (real counter + the five managed polls + keepalive/report through the signed `HtmlLayer`; `CW_AC`, `CW_AC_RENDER`, `CW_AC_LOG`), started from `NetEmulation`; dedicated server reads the trailer in `ServerNetPlayer.Recieve` and enforces the measured rule on the existing 5 s `_keepaliveTimer` (`CW_ACSERVER`, `Disconnected` with the keepalive reason); backend answers `?action=keepalive`. A/B live (record mode, account 10139740 level 0, `92.38.138.12:27424`): counter 0 -> disconnect 5.1 s after OpenConnectionFinished; real counter -> join, spawn, walk (cmd bit 0x4), turn, fire (clip 30 -> 23, muzzle flash/impacts), ~55 s until quit. Also fixed: the server check skipped the game's virtual-player `ListStream` transport, which dropped offline players 5 s after spawn (`RemainingInts` on both transports). Gate: bay7 single MATCH START ok; mp_fight MatchEnd both + 3 profiles; mp_test both transports spawn.
- 2026-11-30 Anti-cheat verification pass: kick path exercised port-to-port (client `CW_AC=0` -> dedicated drops it with `anti-cheat counter is 0`, never spawns, no exception beyond the known `bay7_add` level error); mp_test over RakNet and ENet still spawn; offline bay7 reaches MATCH START; gate bay7/bay5 MATCH START 1 with MAE 36.5/25.0 (the known stale-baseline range) and mp_fight MatchEnd on both. Server timer re-arms only on a non-zero counter (a 0-sending client is dropped while it keeps sending), and the kick goes through the game's own `PlayerDisconnected` leave path.
- 2026-11-30 Live rubberbanding / fall-through fixed: the port world is x-mirrored, the RakNet wire is Unity space, nothing converted ([RAKNET](#raknet-transport-was-raknetmd) "World space on the wire"). `WireSpace.Pos` + `eNetworkStream.SerializePos` (MoveState, EntityState) + `UnityNet.WireVector` (RPC Vector3s), RakNet only. Terrain collider winding flipped; controller no longer climbs faces steeper than slopeLimit. Also: null-material and null-BulletHolder/clip crashes (every shot threw), `UnityLoader` per-component try/catch around `ComponentReady`, `Camera.Render()` is one-shot (a 2048x2048 snow-depth viewport re-rendered every frame, 55 ms GPU). New debug aids: `[pred]` and `[CCT]` (client side too) and `[terrain-collider]` under `--cw-debug`, `--cw-ray <when>:x,y,z`. Live (record mode, lighthouse, `162.254.206.132`): open ground error < 0.1, wall contact 1 snap (was ~13). Local: bay7/lighthouse spawn, RakNet and ENet. `_tools/gate.sh` not run.
- 2026-11-30 PhysX 2.8 engine (user request: PhysX from the Unity build for retro-compatibility with the original servers, Jolt kept, switchable). Decompiled from CWClient.exe in Ghidra (PhysX is statically linked): Unity's CharacterController create/move, NxCharacter (Controller::move, moveCharacter incl. Unity/Ubi's slope and step-probe rules, doSweepTest, touched-geometry cache), NxUtilLib/SweepTests.cpp sweeps (sphere/capsule vs triangles with extrusion, sphere/capsule, capsule/capsule, box via extruded triangles), the PhysX heightfield triangulation and Unity's TerrainCollider samples (tessFlag 1). Record: [PHYSX](#physx-28-port-was-physxmd). Port: `src/Port/Physics/PhysX/` (Unity-space geometry world, double-position controller, scene queries). Switch `--cw-physics physx|jolt|auto` / `CW_PHYSICS` (auto = PhysX while GameNet.Raknet). Verified: `--cw-selftest` "physx" 17/17 (kernels, controller rest/wall/step/ramps/controller/terrain, 400 bay7 rays agree with Jolt), mp_test RakNet (auto -> PhysX, spawn), mp_fight with physx (kill + MatchEnd) and with jolt (kill + MatchEnd). Not verified against a live server.
- 2026-11-30 PhysX live (public 92.38.138.12:27450, interchange, record mode): Jolt 7 snaps / 11 bad seconds in 37 s vs PhysX 0-2 snaps; the remaining wall divergences were (1) skewed box/mesh construction (now Unity's: rotation + |lossyScale| extents / baked scale) and (2) the server's capsule radius 0.4 (`server_player` has no CharacterController; BaseMoveController.Init adds r 0.4) vs the client prefab's 0.3 -> RakNet clients on PhysX predict with 0.4. After both: 14 m walked at <= 0.002 m error. Details [PHYSX](#physx-28-port-was-physxmd) 5b.
- 2026-11-30 Mesh UVs: AssetRipper's glTF export reads old-format meshes (m_Streams only, UVs but no colour, mask 59) 8 bytes late: TEXCOORD_0 = lightmap UV, TEXCOORD_1 = tangent. Visible on every static-batch combined mesh (leaves as solid quads, flat trunks/containers). `_tools/fix_mesh_uvs.py [--write] [base|<map>...]` rewrites UV0/UV1 from the exported .asset (vertex match by position/normal/old UV, nearest fallback): 2,894 submeshes in bay7 ("base": AssetRipper_Export -> assets/models/meshes) and the maps. Audit of all 2,586 meshes (raw + compressed packed-bit-vector data) against source: all match (6 name-swapped exports, e.g. Box01 <-> Box01_0, are correct). Then `godot-mono --headless --import`. Originals backed up only in the session scratchpad.
- 2026-11-30 lossyScale = Unity's GetWorldScaleLossy (diagonal of inverse(world rotation) * world rotation-and-scale), was the product of local scales. Rotated children of non-uniformly scaled parents (bay5 fence boxes: 0.145 thick instead of 0.099) built PhysX boxes 2.3 cm off -> the steady 1-3 cm prediction offset along walls. Live bay5 (92.38.138.20:27370): seconds with >1 cm horizontal bias 22/30 -> 1/38, worst 0.088 -> 0.021 m, 0 snaps. Transform self-test reference updated to Unity's definition (max diff 5e-6).
- 2026-11-30 PhysX exactness ([PHYSX](#physx-28-port-was-physxmd) 5c): controller kinematic proxy 0.8 r / 0.8 h for scene queries, moved by moveGlobalPosition (applied at the next physics step, `PxController.Simulate` after FixedUpdate); extrusion order/diagonals and box triangle table as in the exe. physx self-test 18/18. `CW_PRED_DIV=<m>` lowers the `[pred-diverge]` log threshold (positions F4, euler).
- 2026-11-30 Animation.cullingType BasedOnRenderers implemented (was stored, ignored): skip the pose when no renderer bounds (+1 m) is in any enabled camera's frustum; time/events still advance; no camera -> animate (dedicated server), no renderers -> animate. bay7 GPU, 6 bots: 63.0 -> 57.7 ms/frame. Profile (perf, DOTNET_PerfMapEnabled=1 + DOTNET_EnableWriteXorExecute=0): the game is CPU-bound; frame time rises with players on screen (animation sampling), not with play time; GodotSharp glue runs MinOpt (editor binary, Debug) - a release export needs the Linux export templates (only Android installed).
- 2026-11-30 Gate after these: mp_fight MatchEnd both + 3 profiles, mp_test 2 spawn 2 idsave; shots bay7 MAE 37.2, bay5 26.1 vs baselines taken with the broken UVs (containers now textured) and brighter lighting (already noted before this work); A/B of the lossyScale change on the bay7 shot pending. Open: "Render callbacks" self-test failed in runs that overlapped other heavy runs (passed alone before the changes).
- 2026-11-30 Lossless perf (bay7 host, real GPU, 6 bots, mean frame after spawn): 63.0 ms -> 57.7 (animation culling) -> 32.6 (AnimationBlend's internal Transform-keyed dictionaries use reference equality instead of Object.Equals/CompareBaseObjects; each clip's curves resolved to Transforms once per Animation) -> 25.2 ms (AnimationClip.SampleCurve caches the clip's track index and bezier keys on the curve, no two dictionary lookups per sample). Verified: animation blend self-test max |d| pos/rot/scale 0 over 88,332 channels; CW_BEZIER_CHECK=1 10.9 M samples bit-identical to Godot's bezier_track_interpolate. Next in the profile: Godot->C# name dispatch per node (StringName compares ~9% self), particles (TickAll 5%, Draw 4%), Transform.UpdateCache 3%. Profiling recipe: DOTNET_PerfMapEnabled=1 DOTNET_EnableWriteXorExecute=0 + `perf record -g -p <pid>` on the real GPU (offscreen llvmpipe hides the managed cost). Test harness note: the multiplayer tests overwrite user://playerprefs.cfg Login/Password with alice@lan, which breaks offline replay login (InitUser Error); fix = delete Login, Password and __wine_imported (re-imported from the Wine registry on the next start). The window manager now opens a 1366x768 window at 1366x710: GPU-window click scripts need y - 29.
- 2026-12-01 The split, enforced: legacy session (original RakNet protocol) = PhysX 2.8 port, everything else (ENet, offline, menus) = Jolt. `PxEngine.Active` (auto) now needs a live RakNet session (`GameNet.Raknet && PeerType != Disconnected`; before, leaving a legacy server kept PhysX for the menu and the next offline match); `--cw-physics physx|jolt` stay as test overrides and log a warning when they break the pairing. `Physics.CheckCapsule` was the one query left on Jolt: now `PxQuery.CheckCapsule` (segment vs sphere/capsule/box/triangles) in a legacy session; `PhysicsBridge.CapsuleCastJolt` split out. `project.godot` pins `physics/3d/physics_engine="Jolt Physics"` (was DEFAULT). Still Jolt in both: rigidbody dynamics, joints, ragdolls (the PhysX port has none). Verified: `--cw-selftest` bay7, all physx cases PASS incl. new "physx vs jolt CheckCapsule" (62 capsules, 28 touching, 62 agree).
- 2026-12-01 Hosts identify their protocol: `HostInfo` writes `"proto": "cw-enet/1"` (`LegacyServers.Protocol`) when the server is not on RakNet; original servers (and a port server with `--cw-transport raknet`) have none = legacy. The client list (`Peer.OnUpdate`) keeps legacy hosts only with Options > Legacy servers, new hosts only with a matching proto (bump it on an incompatible protocol change), tags legacy rows "[Legacy]" (`SearchGamesGUI`), remembers ip:port -> legacy. `GameNet.Connect(ip, port, legacy?)`: the listed host's protocol, else the remembered one for a join by address, else the old rule (`--cw-transport raknet`, or Legacy servers on and not loopback). Replaces the all-or-nothing `LegacyServers.ListIsLegacy`. Backend unchanged (stores the registration JSON as sent).
- 2026-12-01 Repo split into three server parts. `server/` -> `LegacyBackend/` (git mv; paths fixed in Program.cs default data dir, tools/inventory.py, mp_test.sh, mp_fight.sh, record_missing.sh, .gitignore). New `MatchServer/`: `match.env.example`, `run.sh` (headless; exported build if present, else the project from source), `build.sh` + `CW_Godot/export_presets.cfg` preset "Match Server (Linux)" (dedicated_server export; needs the .NET export templates, not installed here, so never built). CWBoot: `--cw-dedicated` now sends the login itself (PopupGUI.SendStandaloneLogin, 1.5 s after the game's "Login" step), no `--cw-click` needed. Verified: `--headless` dedicated (no Xvfb) logs in, listens, loads bay7, only the known bay7_add error; `MatchServer/run.sh` against LegacyBackend: auto-login, listed as `CW_Server` with `proto` cw-enet/1. New `MasterServer/` (.NET 10 console, HttpListener, no ASP.NET): accounts (PBKDF2, hashed session tokens), profiles (players read, official match servers write via X-Server-Key), server list (proto-checked, TTL, official/community), join tickets. Every route smoke-tested with curl; the game is not wired to it yet. mp_test over ENet after the host-protocol change: spawn, `[net] connect ... new (ENet + Jolt)`, both sides Jolt.
- 2026-12-01 MasterServer serves the game + imports original profiles. MasterServer now compiles LegacyBackend's game API in (csproj Compile Include, Program.cs excluded) on its own store `MasterAccounts : CWServer.IAccounts` (new interface; LegacyBackend's `Accounts` implements it unchanged) and LegacyBackend's HttpServer (its HttpListener server is gone). Game-API changes (shared): `init` answers 2001 for an unregistered email (MasterServer only; LegacyBackend still creates), a typed wrong password answers 1001 (was 1007 for both; 1007 stays for an expired saved password), no-session requests get no account (MasterServer; global reads still replay), `idload`/`idsave`/wtask unlock of another player need `MayWriteOthers` (MasterServer: `matchServerAccounts`), the HTTP error log prints the path, not the query (init carries the password). New: `OriginalServers` (signed init + load + customization/player/load against gw-01), `/v1/auth/import` (consent flag, per-IP limit, one import per original id, ids from 1e9, mastering kept, clans dropped), fresh profile = seed with progress reset (`data/fresh_profile.json`; money/unlocks still the seed's). Launcher: 2001 on Remastered -> popup Import my profile / Start fresh / Cancel (`Launcher.Import.cs`), then logs in again; dev prefill `CW_FILL_EMAIL`/`CW_FILL_PASS` with `--cw-launcher`. Verified with the user's original account: import from the live servers (wrong password -> 1001 from the original), game login + `load` = the live profile (Player, 1133 XP, 4633 CR, 120 GP, mastery), start fresh (zeroed), unauthenticated and cross-account reads refused, the password in no log or file; and through the real launcher (--cw-launcher, Xvfb): popup shown, Import -> signed in -> main menu with the imported profile. Test data deleted, launcher.json/playerprefs restored.
- 2026-12-01 Import source stays the old `?action=load` (verified against the live server, user request). Checked whether a profile can be pulled without the password: no. Live gw-01 refuses every by-id read without a session (`idload` by user_id -> {"result":666,"msg":"FVCK U"}; `idload`+hash without a session -> same; `load`/`overview`/`awh`/`profileLink` -> "Session expired!"); a session only comes from `init` (email+password), and the per-player `hash` is not a standalone credential. There is also a newer JWT API (Symfony + Lexik, RS256, behind Cloudflare): `GET /api/account/profile_stats` with a Bearer token returns the token owner's profile (no user_id param; token carries the email, 3 h expiry; no token -> {"code":401,"message":"JWT Token not found"}) — cleaner auth but a reshaped subset of `load` and still password-gated. Kept `load`: it returns the exact game format plus mastery/suits. All probes read-only against the user's own account; no credentials stored or logged.
- 2026-12-01 Import popup wording + wrong-credential fallback + import-later (user request); whole remaster written up in `REMASTERED.md`. Launcher popup now states to enter the original email + password on the login screen. If the original servers reject them (code 1001), it no longer dead-ends: it says to re-check and retry, or Start fresh to create the account now, noting a fresh account can still import later. Import-later is real: `POST /v1/account/import` (Bearer, consent, original creds used once) copies an original profile into an existing account that never imported (one per account; codes 4090 already-imported-elsewhere, 4091 this-account-already-imported). The launcher records fresh accounts (`launcher.json importPending`) and re-offers the import on their next login here, before the game loads the profile (`Launcher.Import.cs`: ImportKind, MaybeOfferImportLater, ProceedLogin split out of OnLogin). Refactor: `/v1/auth/import` and `/v1/account/import` share `FetchOriginal`. Verified via curl: import-later into a fresh account (remaster password != original) copies xp/cr/mastery, keeps the account nick, consent enforced, wrong original password -> 1001, double import -> 4091, password in no log. Launcher: 2001 popup shows the new wording (screenshot).
- 2026-12-01 Server-side bots (`CW_Godot/src/Port/Bots/`, user request: realistic, CS-style but smarter). A bot is a `ServerNetPlayer` with no client (virtual network player, `IsBot`): `BotBrain` pushes the same `PlayerCmd`s (buttons + euler) a client sends into its `UC`, once per server tick (`BaseServerGame.OnFixedUpdate` -> `BotManager.Tick` before the players' tick), so movement, spread, recoil, reload times, damage, scoring and replication are the server's own. Perception is fair: FOV + level-layer line of sight to head/chest/legs with a noticing time (distance, centrality, motion, muzzle flash, night), gunshots (`ServerAmmunitions.SingleAttack` hook; weapon hearRadius, silencer /3), running footsteps, damage direction (`PlayerHit` hook), teammates' callouts; memory of last known positions. Decisions: engage (target scoring, reaction time, cover when hurt/outnumbered/reloading, pistol when dry up close, knife when both dry), hold angle vs chase by personality, investigate shots, trade teammates' deaths, grenade enemies hiding behind cover (ballistic lob, 20 m/s, 3 s fuse), dodge grenades, roam to the match's hot zones spreading over lanes, objectives (TC attack/defend with spreading, TD plant/defuse/guard). Aim: target position delayed by perception lag, critically damped spring with a turn-rate cap, drifting error that shrinks while tracking, simulated kick pulled back by skill; trigger waits for `CurrentAccuracy` to settle relative to the target's angular size (bursts/taps at range), counter-strafe stop, A-D strafe, no shooting through teammates. Difficulty easy/normal/hard/expert/mixed + per-bot personality. Navigation: Recast navmesh baked at run time from the level's StaticBody3D colliders on `physics_layers` (parse main thread, bake async: bay7 1591 polys 0.15 s, interchange 21332 polys 3.8 s), plus generated jump links between mesh islands (player step 0.35 + jump 0.8 m; interchange: 277 islands, 553 links, 0.5 s), last-metres direct approach with hop, stuck recovery. Quota: `--cw-bot-quota/-quota-mode/-difficulty/-join-after-player/-chatter/-debug` (match.env BOTS_*), fill mode, a bot leaves when a human joins a full server (`Peer.CheckConnectionAndSendReason`). Admin console `bot_add/remove/quota/difficulty/mode/join_after_player/status` via `AdminCommandFromClient`. Game-code changes (all for bots): ServerNetPlayer (IsBot/Bot, InitBot, SetBotLoadout, BotRemove; every kick/disconnect path routes bots to BotRemove because `eNetwork.CloseConnection(virtual)` shuts the server down; anti-cheat keepalive skipped; PlayerHit/Kill hooks), BaseServerGame (SpawnBotPlayer, HumanPlayerCount: isRated/tasksEnabled count humans only so bots can't be farmed, bots skipped by the kick checks and mastery save, ServerEntities getter, bot tick), eNetworkView (no loopback send/receive loops for bots), ServerAmmunitions (shot hook), ServerTacticalConquestGame (TacticalPoints getter), Peer (make room), BaseRpcNetPlayer (bot_* admin commands), CVars (bot_* console forwarders). Bugs found on the way: bots' `UserInfo.userStats.weaponKills` is empty without a profile (kill path IndexOutOfRange) -> InitBot fills it; `AmmoState.ServerReloadStart` stays set when ServerReload schedules nothing -> bots don't use it. Verified (LegacyBackend + dedicated, bots only, `--cw-bot-join-after-player 0`): bay7 DM 6 bots: kills, 0 exceptions; interchange TE 8 bots: 4v4 balance, fights; interchange TC: bots reach and hold the zone, but capture never progresses for anyone: Unity `OnTriggerEnter/Exit` is not dispatched by the port (known gap) and TacticalPoint counts players only through it. Dev: `CW_BOT_NAVDUMP=<json>` + `_tools/plot_botnav.py` (top-down mesh, links, trails). Later the same day: jump links a bot gets stuck at are switched off for every bot (`BotNav.DisableLinksNear`); `MatchServer/local_bots.sh [map] [mode] [bots] [difficulty]` starts LegacyBackend (127.0.0.1:18090, data in `MatchServer/local/`) + a match server with bots and adds a "Local (bots)" entry to the launcher (`launcher.json`; the user's was backed up to `launcher.json.before-bots` and "Local (bots)" left selected); `run.sh` gained `PUBLIC_IP` (`--ip`: the listed address was the first non-loopback IPv4 = Docker's 172.17.0.1, clients couldn't connect), `BOT_DEBUG`; `.gitignore` covers `MatchServer/*.env` and `MatchServer/local/`. A scripted client (`--connect`, LegacyBackend) joined a bot server: bots filled to quota-1, the client saw them and their kill feed (screenshot), no bot-caused client errors (a caught RadarGUI NRE fires while the local player isn't spawned). The user then played: the first join failed (Docker address, fixed), then rubberbanding + "high packet loss" (client shows it on server-update sequence gaps or a prediction drop). Measured with `DEBUG=1` (bay7, user + 6 bots): server frame 7 ms idle -> ~35 ms avg (spikes ~100 ms); bots 1.2 ms/tick avg (`[bots] N bots cost` line, every 10 s with debug or when expensive) with 20-30 ms spikes, traced to `SpawnPoints()` rescanning every object every 30 s per bot -> now once per map (built, not yet run). Most of the 35 ms is the game's own per-player server work (dedicated animates every player for hitboxes, full-state serialization), not the bots. The user's browser was using ~4 cores at the time. **Open:** (1) restart the local server + client with the spike fix and re-measure the rubberbanding; profile the server frame with players in (per-player animation) if it persists; (2) Target Designation with bots untested; (3) bots fighting a human not yet confirmed in a log (the scripted client was never found in its 16 s); (4) Tactical Conquest capture needs `OnTriggerEnter/Exit` dispatch in the port (engine gap); (5) nothing committed yet; (6) restore the user's launcher default (`launcher.json.before-bots`) when done; (7) the user also asked for more server cores: the game loop is single-threaded (original code), so that would mean a rewrite.
- 2026-12-01 Local ping / "high packet loss" on ENet servers (user report: ~60 ms ping on a local bot server, spikes, the loss icon). Three transport causes in `GameNet` (ENet only; RakNet untouched): (1) the dedicated server capped itself at 20 fps with Godot's MaxFps sleep and serviced ENet once per frame, so every incoming packet and ack waited up to 50 ms (the original ran RakNet on its own thread) -> `GameNet.PaceFrame` (dedicated, `App.NetPaced`) waits out the frame itself, polling `Multiplayer` + flushing every ~1 ms; messages are still only queued and reach the game at the next frame's Poll, as before; (2) outgoing states waited for the next poll -> flushed right after `SendStates`; (3) `SendStates` scheduled "now + 1/rate", which on 50 ms frames gave ~7.8 updates/s instead of the server's n_updaterate 10 -> fixed schedule. Plus ENet's packet throttle is held at full on every peer (`ConfigurePeer`: deceleration 0): it deliberately drops unreliable packets (the state updates, whose sequence gaps are what the loss icon reacts to; `Prediction.NeedMoveDrop`, the icon's other trigger, is never set) whenever the round trip spikes above its average. New `--cw-debug` client readout `[net-stat]` every 5 s (ENet rtt, updates received/missed/out-of-order, halfPing max); `[cw-fps]` "cpu process" on the server leaves out the pacing wait. Measured (bay7 DM, 7 bots, headless scripted client, loopback): rtt 42-48 ms -> 11-17 ms, updates 39-40 -> 50 per 5 s; with injected 150 ms server stalls every 2-4 s: rtt 43-67 -> 10-37 ms. No sequence gaps in any of these runs, before or after, so the throttle drop could not be reproduced here (the user's machine was under heavier load); it can only drop, so it is off. Seen on the way, not fixed: the user's last bot session logged 10x `Utility.StringToMods` NRE (`ModsStorage.GetModById` null) from `BaseAmmunitions.SetMoveDelta` in the server tick; it aborts the rest of that tick's player loop.
- 2026-12-01 Animation cost (user profile: bay7 vs 6 bots on the local server, ~40-57 ms frames, main thread 16-25 ms game work, 11-13 ms of it animation; GPU 90 % busy at 200-300 MHz, `power_dpm_force_performance_level` stuck on auto). (1) Curve sampling: `BezierKeys` segments whose x handles sit at 1/3 and 2/3 of the interval (all of AnimationClip's tracks) are evaluated in one cubic with s = t / duration (Unity's Hermite) instead of Godot's 10-step bisection; others keep it. Selftest "animation" (186 clips, 96200 curves vs AnimationCurve.Evaluate): max diff 6.5e-5 -> 2.9e-5; "animation blend" 0 difference. Offline host match, rendering off: animation job CPU 4.87-5.09 -> 4.30-4.70 ms/frame (~11 %; bots idle, 2-3 active states each). Note: the bezier-check (`CW_BEZIER_CHECK`) is no longer bit-exact against Godot on those segments. (2) `Animation.cullingType` BasedOnRenderers never culled anything: the test used each Unity Camera's own Godot Camera3D, which is not the one that renders (CameraBridge), so it saw no camera and kept everything animating. Now tested against the game Cameras (CameraBridge's pose, fov, aspect, clip planes, culling mask vs the renderer's layer; orthographic = no culling), widened by 20 deg per side and the bounds by 1 m so a character is posed before it enters the screen (user request: no stale/T-pose pop-in; a culled character keeps its last pose and its state times run on). Rendered host match: 0 -> 12 of 79 Animations culled per frame (spectator view). `--cw-debug` `[cw-phase]` animation line now lists posed/culled per frame by object and culling type. Largest group in a host match: `model` (AlwaysAnimate, 31/frame), not affected by culling.
- 2026-12-01 Baked clips (user: portable C#, fastest, within 1 % of Unity). Clips baked at load into Hermite rows (value + slopes per frame, `System.Numerics.Vector`), `AnimationCurve.Evaluate` = Unity's Hermite; Godot bezier tracks / `GodotCurve` removed. Max 0.104 % of range vs exact Unity curves, blend 1.5e-7 vs the frozen Unity blend. Animation job CPU 3.43 -> 1.36 ms/frame, main-thread total 6.70 -> 5.57 ms (bay7, 6 bots, rendering off). Details: REWRITE.md "Baked clips".
- 2026-12-01 Match server second pass (user: static analysis of the remastered server, HOTSPOTS.md, then fix). HOTSPOTS.md "Match server (dedicated), second pass" S01–S17. Fixed: server never culls animation (hitbox bones, S01); `WireBuffer` replaces `StreamPeerBuffer` with byte-identical wire format (new selftest "net wire", S02); cached `OnSerializeNetworkView` delegate (S03); one Variant per relayed state packet (S04); dedicated server skips node/bone pose writes from animation, particle drawing, audio playback, server footstep casts (S05–S08); `CharacterController.Move` and Jolt rays reuse queries/lists, dispose results, find colliders by id, cache the space state per frame (S09/S10); pooled bot sight rays (S11); rpc events only with the dev harness (S12); console seen-set pruned (S13); pacing poll fetches the multiplayer API once per wait (S16). Bench (7 bots + 1 client, 60 s): server CPU 28.8 % -> 22.7 % of a core, main thread 7-8.7 -> 3.8-4.1 ms/frame, allocations 2.3 -> 0.9 MB/s, bot tick peaks 16-22 ms every 10 s -> none over 15 ms. Heap dump (S14) recorded, nothing to drop; S15 (ground-check bounds) and S17 (gameplay node writes) open.
- 2026-12-02 Bots "sometimes don't shoot" (user report; asked whether visibility broke). Regression test: old build (8e56d9d) vs the server pass, bots only, 150 s, same new counters (`--cw-bot-debug`: `[bots] fire:` share of ticks with a visible enemy by the reason no shot went off): identical (fired 49 % / 48 %, reaction 28 % / 30 %, aim 10 % / 9 %), visibility fine. Causes, both older: (1) an enemy who ducked out of sight for more than 1.2 s cost the full spot + reaction again on the next peek (noticing drained in 0.7 s); now a 4 s re-acquire window, slower fade for acquired enemies; (2) a bot falling back to cover (hurt/outnumbered roll) or dodging a grenade never fired with the enemy in view; now it returns fire on the move with a loaded gun (counter-strafe hold only in Engage). After: fired 60 %, reaction 21 %, deaths in 150 s 107 -> 170.
- 2026-12-02 Client FPS, lossless (user request). Real-GPU log (Vega 8): GPU-bound, shadow faces ~21 ms of ~47 ms. `ShadowCache`: spot/point shadow faces render only when they can change (inputs, casters in reach changed or animated, globals); non-casting shaders ignored; decided at the end of the frame. `CW_SHADOW_VERIFY=1` read-back check: one mismatch found (cull-distance writes) and fixed, then 0. `CW_SHADOW_CACHE=0` off. HOTSPOTS.md "Client GPU: spot/point shadow maps".
- 2026-12-02 Spanish (user: "add the spanish language option, and translate the whole game into spanish"; "save it in a folder, so we dont need to fetch it"). `ELanguage.ES` + `ESLang.cs` (all 1,189 interface strings, generated from ENGLang, plus the 15 ENGLang literals still in Russian); third entry in the settings dropdown (background grows a row) and the login switcher (RUS/ENG/ESP). Game tables bundled in `data/lang/es/` (Weapons/Skills/ClanSkills/Achievements/Task/Hints/Boxes, = the English tables with texts in Spanish; names, calibres, enum codes unchanged), loaded by `SpanishTables` (never downloaded; English fallback if a file is missing). `data/lang/es/ui.json`: English→Spanish phrases for text drawn without `Language` (rank names from the scene, launcher, a few hardcoded labels): `UiText.SetText`/`UiDraw` buttons pass text through `SpanishText.Ui`; the launcher uses Godot's TranslationServer (locale es) plus `SpanishText.F/L` for formatted lines. `.gitignore` now tracks `CW_Godot/data/lang/`; export includes `data/lang/*`. Sources of the translation in `_tools/lang_es/`. Checked with screenshots (separate prefs + throwaway backend/account): launcher, login, splash, main menu, settings, career/skills, weapon tooltip; long labels shortened where they overflowed. Map loading pictures: the 19 CDN `img/levelsplash` JPGs have the map name and description baked in (Russian, some also English), so `_tools/lang_es/splash_es.py` erases that text (fill from the surroundings) and redraws it in Spanish with the game fonts (korataki title, DNC57 text; Hardcore's rule list and Terminal's objective labels too); bundled in `data/lang/es/levelsplash/`, served by `WebRequest` in Spanish mode instead of the CDN picture. Match test (dedicated server + Spanish client, bay7): loading screen, HUD, Tab scoreboard in Spanish; score column "Puntuación" overflowed, now "Puntos". Mode names (Deathmatch, TeamElimination...) kept as proper names, as the game's Spanish mode descriptions use them.

---

## Progress log, before 2026-11-28 (was PROGRESS_ARCHIVE.md)


Moved verbatim from [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) on 2026-11-28 (sections 3-6 and the dated log up to NATIVE_PLAN 1.2). Paths like
`src/UnityShim/<Bridge>.cs` refer to files that now live in `src/Port/<area>/` (see AGENTS.md "Layout").

### 3. Unity compatibility layer (`src/UnityShim/`)

| File | Contents |
|---|---|
| `Mathf.cs` | Unity Mathf (reference semantics). PerlinNoise = Ken Perlin improved noise (Unity's native one is unpublished; the user OK'd this approximation) |
| `Vectors.cs` | Vector2/3/4, Quaternion (Euler order ZXY = Y·X·Z), Color, Color32, Rect, Bounds, Ray, Plane |
| `Matrix.cs` | Matrix4x4 (Unity mRC column layout, TRS, Perspective, Inverse); Random = xorshift128 with Unity's seeding |
| `Core.cs` | Time, Debug, Application (dataPath = `user://CWClient_Data`), Screen, PlayerPrefs (`user://playerprefs.cfg`), SystemInfo, attributes, enums, KeyCode (exact Unity values) |
| `Objects.cs` | Object ("fake null" semantics), GameObject, Component, Behaviour, MonoBehaviour (Invoke, coroutines), yield instructions |
| `Transform.cs` | Unity-space TRS + hierarchy; lazy push to the bound Godot Node3D or Skeleton3D bone (x-mirror conversion) |
| `UnityRuntime.cs` | Player loop: Awake/OnEnable/Start → FixedUpdate (accumulator) → Update → Invoke/coroutines → Animation → LateUpdate → transforms → OnGUI → EndOfFrame → Destroy. Message methods found by reflection |
| `Assets.cs` | Texture/Texture2D/RenderTexture, Shader, Material (named props + ST), Mesh, AudioClip, Font, AnimationCurve (Unity Hermite + wrap) |
| `Components.cs` | Renderer family, Light, Camera (Unity projection and screen-space math), GUIElements, particles (API only), Terrain/TerrainData |
| `Physics.cs` + `PhysicsBridge.cs` | Colliders → one top-level Godot body each (layer bit = Unity layer, mask = NOT ignore row), scale baked into shapes, triggers = Area3D, raycasts hit triggers (Unity setting). CharacterController = PhysX-CCT-style up/side/down passes |
| `Animation.cs` | Legacy Animation/AnimationState/AnimationClip: Unity curves, CrossFade/Blend/layers (high→low, leftover weight keeps the pose), wrap modes, events |
| `InputAudio.cs` | Input from Godot events (frame-edge semantics, InputManager axes from ProjectSettings); AudioSource → AudioStreamPlayer3D/2D |
| `GUI.cs` + `GUIRoot.cs` | Unity IMGUI: GUI, GUIStyle(State), GUISkin, GUIContent, Event, GUIUtility, GUILayout (compact). OnGUI per event + Repaint, GUI.matrix, clip groups, 9-slice, rich text. **The whole CW UI is OnGUI** |
| `Network.cs` | Legacy networking API as an in-process loopback (RPCs delivered to NetworkViews with the same viewID) |
| `Misc.cs` | WWW (via ContentResolver), WWWForm, AssetBundle (Loader / MemoryLoader hooks), Resources, RenderSettings, QualitySettings, Graphics/GL/Gizmos (no-op), Animator stub |
| `Internals.cs` | ObjectCloner (Instantiate = deep clone + reference remap), SceneBridge, SceneManagerShim; Standard Assets post-effect class surface (render nothing; shaders were not exported) |
| `UnityLoader.cs` | **Scene/prefab/asset loader** from `data/unity/*.json`: GameObjects → components (built-in class-ID table) → all serialized fields (Unity rules: public or [SerializeField]) → then Awake. References by fileID (in-file) or GUID (`guid_index.json`). Builds Materials, GUISkins/GUIStyles, TerrainData, AnimationClips, PhysicMaterials, ScriptableObjects |
| `SceneVisuals.cs` | Binds a loaded scene to its glb (name paths; same-name siblings in order; bones → Skeleton3D). Renderer materials: lightmapped → `unity_lightmapped.gdshader`, others → StandardMaterial3D with Unity texture/color/tiling. Clones duplicate Godot subtrees. Meshes by GUID → content-matched glb |
| `Levels.cs` | RenderSettings (fog/ambient) → WorldEnvironment; LoadLevel (`splash`, `build`, `bay7`, `add`, …) |
| `Bridge.cs`, `CWBoot.cs` | component hooks; the Godot autoload that hosts the loop and the GUI canvas |

Data from the real Unity ProjectSettings (`_tools/export_project_settings.py`): **fixed timestep 0.009009009**, max dt 1,
gravity −9.81, layer names, tags, **layer collision matrix = COLLIDE bits** (an earlier reading as ignore bits was wrong, see
"Player physics" below), raycastsHitTriggers = 1, InputManager axes (mouse sensitivity 0.1).

---

### 4. Boot flow, as of now

Original flow, now running in Godot:
1. **Splash:** `splash.unity` (level 0, `SplashController`, command line `--standalone`).
2. **Realm/Globals:** realm settings and Globals requests (HTTP).
3. **DownloadBuild:** `build.meta` + `build.unity3d` from the CDN (`cdn-01.contractwarsgame.com`, dead) → **served by `src/Port/LocalContent.cs`**
   from `~/.wine/drive_c/Games/CWClient/Cache/` (real sizes and bytes; the installed files carry StandaloneCacher's 4-byte
   version prefix, which is why AssetRipper couldn't read them directly).
4. **Build scene:** `LoadLevel("build")` → `Scenes/buildplayer-build.unity.json` → `Main` → `Main.main()` coroutine.

**Last state (2026-11-26, evening): the real game runs offline from login to inside a bay7 match.**
Flow verified by screenshots (Xvfb, OpenGL): login popup (saved email + hash) → splash START → main menu with the real
profile, loadout, prices, weapon stats/descriptions → host bay7 → loading screen (real map text/splash) → READY →
spectator HUD in the match ("Press LMB to join game", DM counters). **Not yet:** 3D world renders grey (render bridge just
started: `CameraBridge.cs`), LMB spawn didn't happen in the automated run (being investigated with `--cw-dump`).

#### Server data: record/replay of the real web API (`src/Port/WebArchive.cs`)
- User chose: the port records the live API once with their saved login, replays offline afterwards.
- One hook line in `Request.Send()` (game socket client) + a `ContentResolver` handler (shim `WWW`).
- `godot-mono -- --cw-net record` records to `CW_Godot/data/server/archive.jsonl` (**private: contains the account's
  session data; keep local**). Default mode = replay, no network. Match key = method + path + params minus `expire`/`sig`.
- **Record mode only sends reads** (action `get*`, `load`, `*_load`, `idload`, `init`, `keepalive`, `recordfriends`); any
  other action is blocked so a local test match can never write to the real account.
- `WinePlayerPrefs` imports the original install's PlayerPrefs from `~/.wine/user.reg` once (login, settings).
- `LocalDataServer`: the live API refuses server-side calls from non-official servers (`idload` → `{"result":666}`), so
  the in-process host answers `idload` for the local player with the recorded `action=load` (same account, same
  `UserInfo.Read(data, WPAK:true)` reader). Bots / other players: not handled yet.
- Runtime CDN bundles (camouflage textures, **`server_add.unity3d`**, the server-side scene that only dedicated/host servers
  download): `_tools/extract_web_bundles.py [--fetch-missing <log>]` fetches public CDN files a replay run reported
  missing (no account data sent), exports bundles with the patched AssetRipper to `data/webbundles/<sha1>/` (textures) and
  `_bundles_web/<sha1>/export`; `unity_to_json.py` now also converts those exports into `data/unity/web/<sha1>/`
  (scripts resolve to the main index; a bundle never overrides a main-project GUID). `LevelLoader` finds `web/*/Scenes`.

#### Offline match = the game's own listen server
- `Peer.CreateServer()` with `IsHost` (non-dedicated) loads the map, `Network.InitializeServer` (shim loopback),
  `OnServerInitialized` spawns `ServerDeathMatchGame` etc., host joins via local `OpenConnectionSecure`.
- The release UI has no entry to it (`ServerGUI.ShowCreateServer` is empty; `CVars.hidden` names the server
  "Developer…", where `ServerLoad` drops non-moderators). Dev switch `--cw-host <frame>:<map>` does what ServerGUI's
  CREATE button does with its defaults. **TODO:** a real menu entry for offline play (to discuss with the user).

#### Fixes this session
- RenderTexture assets (class 84) converted/built → `MainGUI.MainInitialize` no longer throws (was: every popup NRE'd).
- `VBuffer.Init` (native anti-cheat DLL loader) disabled — see §2.
- shim `WWW`: handler errors were dropped; `assetBundle` of downloaded bytes identified by content.
- `ObjectCloner`: `Instantiate(Texture2D)` = independent copy.
- `LocalContent` only claims bundles that are installed; others go to the WebArchive.
- The `StandaloneKeepaliveRequest` InvalidCastException is **also in the original client's output_log** — left as is.

#### Map rendering (2026-11-26, later) — bay7 renders with its real materials, lightmaps, fog and sky
Checked against the in-engine bay7 shot in the CDN level splash (`levelsplash/bay7.jpg`). Fixes, in the order found:
- **Patched AssetRipper glbs installed** into `CW_Godot/assets/{scenes,models,prefabs}` (old ones in `_backup_glb_prepatch/`);
  `cwlib.AR` now points at `PrimaryContent_Bundles_patched`, so meshes are content-matched against what is installed.
- **Converter dropped most material data:** Unity 3.x/4.x writes maps (`m_TexEnvs/m_Floats/m_Colors`, ...) as one YAML mapping
  with a repeated `data:` key; PyYAML kept only the last one (materials lost `_MainTex`/`_BumpMap`). `unity_to_json.py` now
  keeps repeated keys as a list (972 recovered).
- **Scene binding:** Godot renames same-name glb siblings (`Cube`, `Cube2`...) -> bind children by position when the lists line
  up (`SceneVisuals.SameBase`). 650 visible surfaces bound (was ~54); the unbound rest are mesh-less disabled renderers.
- **Built-in shaders by fileID:** `data/unity/builtin_shaders.json` (72) = path ID -> name, read from the game's own
  `CWClient_Data/Resources/unity default resources` (m_Name followed by the m_Script text). Their full scripts, with compiled
  programs, are in `AssetRipper_Export/BuiltinShaders/`. `_tools/shader_variant.py <file> [KEYWORDS]` prints one variant's
  OpenGL ARB vertex+fragment program.
- **Shaders, ported from the compiled programs:** `shaders/unity_legacy.gdshaderinc` (+ `unity_legacy_lm` opaque,
  `unity_legacy_alpha` Transparent/*): Diffuse / Bumped / Specular / Reflective (cube) / CW `p0/*` with `_SpecVals`/`_DefVals`
  fresnel (non-bumped p0 really uses world-space V.z), LIGHTMAP_ON (`lm.rgb*lm.a*8`) and LIGHTMAP_OFF (SH = ambient: bay7 has
  no light probes and only baked lights, so `_LightColor0` = 0). `unity_particle_add` (Particles/Additive, fog to black),
  `unity_skybox6` (RenderFX/Skybox: `tex + _Tint - 0.5`). Cubemaps: importer type 5 -> 6 stacked faces -> Godot Cubemap.
  Unknown shaders fall back to StandardMaterial3D with a one-time warning.
- **Fog:** Godot resets `fog_density` when `fog_mode` is set (got 1 instead of 0.014). Fog is now computed in the ported
  shaders like Unity's fixed-function fog (gamma-space mix on eye depth); `RenderSettings` keeps Unity's raw values and pushes
  global shader uniforms `cw_ambient`, `cw_fog_color`, `cw_fog_params` (declared in project.godot `[shader_globals]`).
- **Gamma:** the Compatibility (OpenGL) renderer shows shader/sky/background output unencoded, while Forward+/Mobile sRGB-encode
  (measured on the Xvfb framebuffer: 0.5 written -> 54/255 shown). Shaders use `OUTPUT_IS_SRGB`; sky/background use
  `CameraBridge.OutputIsSrgb`. Unity's gamma values reach the screen unchanged on both.
- `CameraBridge`: one Godot Camera3D follows the highest-depth clearing Unity camera; Skybox/SolidColor clear -> environment.
- Not yet: image effects on the cameras (ColorCorrectionCurves = slight grade, Vignetting, FXAA, BloomAndLensFlares on the
  weapon camera; their scripts are Assembly-UnityScript-firstpass and not in the GUID index yet), the depth-only hands/weapon
  overlay camera, Self-Illumin, detail textures in non-lightmapped Detailed, realtime lights for dynamic objects, legacy
  particle systems, decals, characters/weapons look check.
Dev switches added: `--cw-scene bay7 --cw-cam <i>` (enable the i-th camera, view a map without a match), `--cw-nofog`.

#### In-match gameplay (2026-11-26, evening) — spawn, move, shoot work offline
Verified headless with the console-driven flow (`spawn.sh` below): LMB spawns (MATCH START), W moves (~6 m in 3 s), LMB fires
(KAC PDW clip 30 -> 18). Fixes:
- `Renderer.materials`: instanced-flags array was not resized when the loader/cloner set `m_Materials` (IndexOutOfRange in
  `EntityNetPlayer.SpawnPlayerObject`).
- `Collider.material`: Unity semantics (one slot; `material` = own instance, never null; default "Default (Instance)").
- **Skinned meshes were never bound:** Godot's glTF importer makes node names unique scene-wide (`LOD0` -> `LOD044`) and the
  AssetRipper fork's temporary unique names leave a `\x01` separator on skinned instances (`LOD0\x0144`).
  `SceneVisuals.SameBase` accepts name + optional `_`/`\x01` + digits; used for children (positional and fallback), bones
  and skinned instances. **TODO (fork):** restore the original names on skinned instances too, then re-export.
- `GameObject.SetActiveRecursively` set `m_ActiveSelf` without Godot visibility or activation callbacks (and the root's
  `SetActive` then returned early): rewritten; `PropagateActive` now stops at inactive subtrees.
- Cameras: Unity tie-break for equal depth = enable order (later on top) -> `Camera.m_EnableSeq`; the add-scene
  `ZAWH/FrameAWH/Camera` (depth 0, solid clear, AWH layer) had been covering the screen (the grey in-match screen).
- Render layers: `RenderLayers.cs` maps used Unity layers to Godot's 20 bits; camera culling masks translated. Depth-only
  cameras (Weapon Camera) render in transparent SubViewports over the base camera.
- `ColorCorrectionCurves` (now resolved: `unity_to_json.py` indexes `Plugins/**/*.cs` too, 474 scripts) -> environment LUT.
- Hands shader `p0/Reflective/Bumped Specular Mask W` has only deferred passes -> forward falls back to
  `p0/Bumped Specular Mask W sm2`, whose forward base uses GL `state.lightmodel.ambient` and `_LightColor0`; all bay7/add
  lights are BakedOnly, so at night the hands are lit only by the (dark) ambient. Not ported as its own shader yet.
- Headless runs: `Screen.HeadlessSize` from `--resolution` (the dummy window is 64x64).
Dev switches: `<when>` = frame, `Ns` (real seconds) or `@<game console line>+<s>`; `--cw-key <when>:<key>[+hold]`,
`--cw-quit`, `--cw-render-from <when>` (no rendering before; fast rendered runs), dump shows local player weapon/clip.
Test flow (scratchpad scripts, copy below): headless
`godot-mono --headless --resolution 1366x768 -- --cw-debug --cw-click "@Login+1.5:732,439" --cw-click "@LoadProfile Finished+4:698,503"
 --cw-host "@LoadProfile Finished+8:bay7" --cw-click "@Join Finished+5:1003,616" --cw-click "@Join Finished+10:683,300"
 --cw-click "@Join Finished+13:683,300"` (~50 s to MATCH START); add `--cw-dump "@MATCH START+6"` etc.

#### Offline play from the menu, bots, all maps and weapons (2026-11-26, night)
- **Menu:** offline (replay mode) QUICK MATCH opens the game's own "Create a game" window (`ServerGUI`; its stripped
  `ShowCreateServer` handler restored, defaulting to an installed map); CREATE hosts via the game's listen server. Verified
  headless through the UI only (Sign In, START, QUICK MATCH, CREATE, READY, LMB). Two documented game edits (see §2).
- **Bots:** `--cw-bots <when>:<n>` = body of the game's Admin-only `addbot` console command; bots join, choose a team, spawn.
- **Maps:** all 25 server maps. `_tools/fetch_cdn_levels.py` mirrors `Levels/<map>[_add].unity3d` (+ .meta, ~530 MB) into
  `_cdn/Levels/`; `_tools/import_map.py <map>...` exports each with the patched AssetRipper (Unity project + glb) into
  `_maps/<map>/` and installs `CW_Godot/assets/maps/<map>/` (scene glb, Mesh/, terrain glb, textures/, audio/);
  `unity_to_json.py` converts `_maps/*/project` as extra roots (`data/unity/maps/<map>/`, textures/audio/meshes indexed by
  GUID, meshes content-matched against that map's own glbs). Runtime: LocalContent serves `_cdn/`, LevelLoader finds
  `maps/*/Scenes`, SceneVisuals uses `assets/maps/<map>/`. bay5 verified rendered (daylight, splat terrain).
- **Terrain:** Unity 4 Terrain = MonoBehaviour with builtin script 12000. AssetRipper's baked terrain mesh + port of
  `Nature/Terrain/Diffuse` FirstPass (4 splats x control map, lightmap); splat alphamaps decoded from the embedded ARGB32
  `_typelessdata` (`UnityLoader.BuildRawTexture`). AddPass (>4 splats) not yet.
- Skyboxes: `RenderFX/Skybox Cubed` ported (`unity_skybox_cubed.gdshader`). Lightmaps on meshes without UV2 use UV1 (Unity).
- **Weapons and mods:** `--cw-list-content <when>:<file>` writes every weapon x {weapon, hands, lod} and every mastering mod x
  {mod, lod} CDN URL from the game's own builders (857); `_tools/fetch_cdn_urls.py <list>` mirrors them into `_cdn/`
  (list kept in `_cdn/entities_urls.txt`); `_tools/import_entities.py` exports each bundle into `_entities/<stem>/` ->
  `assets/entities/<stem>/` and `data/unity/entities/<stem>/`; LocalContent loads a bundle's prefab from there.

#### Offline progression: local profile store (2026-11-26, night)
`LocalDataServer` (src/Port/WebArchive.cs) keeps the player's profile in the game's own `?action=load` format in
`data/server/profile_local.json` (private, local). It starts as the recorded `load`; the game's own saves are merged in:
`?action=idsave` (server code after a match / on EXIT MATCH: `ServerNetPlayer.ProfileToJson` applies the match's XP, kills
and money, then `UserInfo.ToJSON(WPAK:true)`) and `?action=save` (client settings, WPAK:false). Merge is deep (objects key by
key, equal-length arrays element-wise) because the save omits load-only fields (weapon `id`, daily bonus `result`, ...).
`load`/`idload` then return the stored profile. Verified: EXIT MATCH -> idsave -> file written -> next boot loads it with no
errors. **Credits weapon purchases work offline:** `?action=weaponUnlock` is answered `result 0`; the game's own `UnlockWeapon`
then unlocks it and subtracts the price (incl. its skill discount), and `LocalDataServer.Tick` stores the client's
`UserInfo.ToJSON(WPAK:true)` (deep merge). Verified via the shop UI: Kedr bought, CR 4588 -> 2188, persists.
Not yet local: actions whose response carries server-decided values (`skillRent`, `reset_skills` new_cr/new_gp/new_sp,
GP `premiumWeaponUnlock` rentEnd/newGP, `spinRoulette` prize index) and the customization API state (mods, camos, suits in
`customization/player/main_load`).
- `unity_to_json.py`: CDN map/entity roots are converted in parallel (multiprocessing, results merged in root order).
- AssetRipper fork: skinned instance names now restored (`GlbLevelBuilder`: name captured before the temporary renaming);
  source fixed and rebuilt into `_tools/AssetRipper_patched` (previous build: `AssetRipper_patched_prev`); existing exports
  still carry the old names and are handled by `SceneVisuals.SameBase`, so a re-export is optional.
- Import speed: `project.godot` imports desktop texture formats only (no ETC2/ASTC); `unity_to_json.py` de-duplicates
  identical texture/audio files of the CDN roots (one canonical copy, about 60% of them were duplicates).

#### Animations in matches (2026-11-26, night)
- `ObjectCloner`: `Animation.m_States` is a readonly list, which the field copier skips, so every cloned weapon had 0 clips
  (`fire_start`/`fire` not found). Instantiate now copies clips + state settings (Unity semantics).
- Verified headless: firing plays the first-person hands clip (`kac_pdw_cs_fire3`) while the magazine counts down; the weapon
  models now carry their 4 clips. Missing clip names are logged with `--cw-debug` (`[Animation] ... no clip`).
- Audio: shots reach `AudioBridge` (12 Play calls per burst, no unresolved clips); one-shots free themselves when done.
- Dev: `--cw-mouse <when>:<dx>,<dy>`; the dump shows camera euler angles, player Animation states, audio players.

#### Player physics fix (2026-11-26, night): players drifted with no input, never grounded
- Root cause: `m_LayerCollisionMatrix` bits mean **collide**, not ignore. CW's matrix is hand-made: capsules (28/30) collide only
  with terrain(11)/triggers(12)/physics(18)/physics_move(22), ragdolls (29/31) also with outdoor(23). Read as ignore bits,
  players collided with the render-detail MeshColliders (layer 23: fences, trucks) and passed through the real ground/physics
  colliders -> wedged, never grounded, shoved around. Now `PhysicsBridge.CollideMatrix`; `data/project_settings.json` key
  renamed `layerCollisionMatrix` (exporter fixed). Verified: idle player stays put; W moves 11 m in 3 s; client == server.
- `GameObject.layer` setter now refreshes the colliders' Godot layer/mask (the game sets the controller layer at runtime).
- `MoveController`: other CharacterControllers already overlapping at the start of a move are excluded for that move
  (PhysX CCT sweeps, it does not depenetrate; Godot's MoveAndCollide does) - matters for the host's client+server capsules.
- Grounded flicker fixed: after the down pass the controller also probes `skinWidth` below (PhysX reports ground within its
  contact offset; Godot's safe margin made short sweeps miss). Idle = grounded every tick; Space jumps (0.7 -> 1.1 m) and lands.

#### Combat verified offline (2026-11-26, night): kill a bot
- Test bots load: server `idload&user_id=-999` (IDUtil.BotID) is answered with the recorded player profile (test-only; the
  data server's bot profile was never recorded). Bots get a server player, spawn, stand still (developer test bots).
- When a second player joins, the DM round restarts and the local player is a spectator again (press LMB) - game logic.
- Server hit test (`ServerGame.RaycastAll`, lag-compensated hitboxes) hits bots; bullets are blocked by `level_layers`.
- End to end: `[game] Player10139740 killed Player-999 with kac_pdw` (bot brought 5 m in front, aimed, two bursts).
- Dev: `--cw-aim <when>` (view -> nearest live server player in clear sight), `--cw-bring <when>` (a bot 5 m in front),
  `--cw-hittest <when>`; dump shows players' hp/armor, CCT state, server vs client positions, command buttons, input axes.

#### Match rendering on CDN maps (2026-11-26, night) — bay5 match: sky, lightmaps, lit characters
- **Realtime lights:** every CW light has `m_Lightmapping 1` = Auto (incl. runtime muzzle/explosion lights, so it cannot be
  BakedOnly): baked into lightmapped objects, realtime for dynamic ones. The two brightest directional lights go to shader
  globals `cw_light{0,1}_dir/_col`; LIGHTMAP_OFF = ambient + 2*_LightColor0*max(0,N.L) (specular not yet). Godot
  DirectionalLight3Ds are created for fallback materials. Point/spot lights not yet.
- **Additive levels:** the match loads the map (and add/server_add) additively. Unity keeps the active level's RenderSettings
  (CW's `LevelSettings` pushes the map's own fog/ambient/skybox) and *appends* the additive level's lightmaps, offsetting its
  renderers' lightmap indices (`Ctx.lightmapOffset`). Before, add/server_add wiped the map's sky and lightmaps.
- **Anti-cheat fake players:** the live globals set `ClientPlayersCount: 6`; the game spawns 6 fake players 3-10 m in front of
  the camera (wallhack/aimbot bait). Their material has `_IsFakePlayer = -1` and CW's "Bumped Specular Mask" shader discards
  every pixel when it is < 0 (`SLT`+`KIL`) -> ported (`fake_player_clip`). They are invisible again.
- Open: a large rust-coloured surface at the camera in some spawns (to identify), weapon sight parts floating detached from
  the gun, hands/gun specular, point lights, LODGroup (shim is a stub: a disabled LODGroup should not render its LODs).

#### Dev switches (CWBoot)
`--cw-debug` (game's d_showerror, first-chance exceptions, mirrors the in-game console as `[game] ...`),
`--cw-shot <frame>:<png>`, `--cw-click <frame>:<x>,<y>` (real mouse events), `--cw-host <frame>:<map>`,
`--cw-dump <frame>` (cameras, Godot camera, mesh/material census, unbound renderers, environment). Unattended run:
`xvfb-run -a -s '-screen 0 1366x768x24' godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768
 --quit-after 12500 -- --cw-click 2300:732,439 --cw-click 4500:698,503 --cw-host 5200:bay7 --cw-click 9600:1003,616`
(Sign In, START, host, READY at 1366×768).

---

### 5. Assets pipeline (done)

- Godot project assets: 1813 png, 220 ogg, fonts, cubemaps (merged by content hash; see AGENTS.md).
- **AssetRipper fork** (`_tools/AssetRipper_src`, tag 2.0.0 → `_tools/AssetRipper_patched`, self-contained):
  1. scene root transform was lost (`GlbModelExporter.Export` always passed isScene=false); bay7 root y=7.7 now kept;
  2. **SkinnedMeshRenderer meshes were never exported** → now exported with skins (m_Bones + bind poses, S·M·S conversion).
     Verified identical to the independent Python build (IBM diff 0.0);
  3. SharpGLTF fork rejects armatures whose tree has duplicate node names (glTF allows it) → temporary unique names during
     AddSkinnedMesh, restored after; skinned instances named after the renderer (`WithName`);
  4. `_BumpMap` not recognized as a normal map;
  5. terrain: grid transposed/mirrored, UVs all 0 (integer division), 32767 vs 32766.
  Re-export: `AssetRipper_Export/PrimaryContent_Bundles_patched/` (script: scratchpad `reexport.sh`; rebuild command in AGENTS.md).
  **TODO:** copy the patched glbs (scenes, models/weapons, models/meshes, prefabs) into `CW_Godot/assets/` and re-import
  (the last re-export with instance naming is task `b5ltrvzq4`).
- `_tools/unity_to_json.py` (run with `_tools/venv/bin/python`, PyYAML): 222 YAML files → JSON, 160 clips, guid_index
  (447 scripts, 1826 textures, 220 audio, 94 meshes content-matched to glbs, 184 materials, 19 prefabs, 5 scenes…).
  Open items: 6 textures not byte-identical in the project (cubemap variants, laser_0); 4 plane meshes without a unique glb match.
- `_tools/build_level.py`: earlier standalone level builder (collision glb + BoxShapes + spawns + render sidecar).
  It's superseded by the runtime loader for gameplay but kept as a reference. Findings: bay7 heightmap is flat; 1 sheared
  box collider (convex hull); all bay7 lights are BakedOnly → lighting = the 2 lightmaps.
- Earlier tools (still valid, used before the AssetRipper fix): `cwlib.py`, `unity_anim.py` (exact clip converter, verified
  in Godot ≤7.5e-6), `build_add_templates.py`, `animate_weapons.py`, `godot_import_settings.py`.

#### Verified facts (from Unity data/code, not guessed)
- Weapon attach: parent to `Arms_Weapons_Bone`, local pos 0, rot Euler(90,0,0) (`ClientAmmunitions.TakeWeapon`).
- Camera: child of `Head_Camera`, local (0,180,0) in Unity → identity in Godot; fov 60; near 0.03.
- First-person hands = add-scene `client_<faction>Hands`; weapon-hands bundles only contribute clips (`AddClip`).
- Lightmapped shading: `color = tex·_Color · lm.rgb·lm.a · 8` (gamma), from the compiled ARB program.
- Mesh names in AssetRipper's two exports are numbered differently (`LOD0` ≠ `LOD0`); always match meshes by content.

---

#### 5a. Map shaders and runtime lightmap switching (2026-11-26, evening)

- **Map shaders were never indexed.** The CDN map, entity and web exports write shaders as ShaderLab text (`.shader` + `.meta`),
  not class-48 `.asset`, so ~1,300 map materials (e.g. `p0/Reflective/Bumped Specular`) resolved to `builtin:4800000`
  and fell back to `StandardMaterial3D`. `_tools/unity_to_json.py` now has `index_shader_sources()` (name from the
  `Shader "…"` line, never overrides an existing GUID). The existing `guid_index.json` was patched with the same function
  (+1,964 entries; backup of the old index in session scratchpad). bay5 fallbacks went from 415 to 5.
- **Lightmap index 255 at runtime is the game's own behavior, not a bug.** `UserGraphics.SetLightingQuality`: the profile has
  `lighting = high` (1); on a map whose `LevelSettings.lightmapsMode` is Dual (1; bay5, base, carpound, …) that calls
  `LightingQualityMax()`, which sets every renderer/terrain `lightmapIndex = 255` and enables `Sun` + `sunSecond`
  (realtime lighting). Single-mode maps keep lightmaps at `high`. Don't force lightmaps back on.
- **Shim fix:** `Renderer.lightmapIndex`/`lightmapTilingOffset` setters now raise `MaterialsChanged` (bound materials are
  rebuilt, switching LIGHTMAP_ON/OFF variants); `Terrain.lightmapIndex` raises `LightmapChanged` (terrain material updated).
  Before this, materials kept the lightmap they were built with at load time.
- Remaining unported shaders seen on bay5: `AWH/AWHShader`, `Self-Illumin/VertexLit(W)`, `Particles/VertexLit Blended`,
  `Particles/Additive W`, `Diffuse W`, `Unlit/Texture`. LIGHTMAP_OFF path still lacks specular and realtime sun shadows.
- `LoadLevel: unknown level bay5_add` is logged on bay5 (additive scene not converted / not present). Not investigated yet.
- The user asked **not** to smoke-test all maps. Last partial all-maps run: match didn't start on terminal, interchange,
  old_sawmill, bridge (start=0); the others spawned grounded with no exceptions.

#### 5b. Main menu pass (2026-11-26, late evening)
Every main-menu screen opened via clicks and screenshotted (test script: login + START, then one click per run).
Opens and draws: Gamelist Browser ("GAMELIST IS NOT AVAILABLE": `gethosts` is the online list, expected offline),
Settings (Game tab), Career (Summary/Skills tabs), Help, Skills, GET GP/CR/SP (Premium Bank), Packages, W-Tasks,
weapon Repair dialog, box purchase dialog ("insufficient resources"), Camouflage selection.
Fixes:
- **IMGUI text used the wrong alignment/font/size everywhere.** Text commands render later (`_Draw`) but kept a *reference*
  to the game's shared skin style, which `MainGUI.Button/TextLabel` mutate before every call, so all text took the last
  call's settings. `GUIRoot.DrawText` now snapshots the text fields (and resolves the `GUI.skin.font` fallback) at call time.
- **Non-bundle CDN files** mirrored in `_cdn/` (images) are now served by `LocalContent`; fetched the 4 Help images
  (`_cdn/img/help/*.png`) with `fetch_cdn_urls.py`. That tool overwrites `_cdn/missing.txt` with only its own run's list.
- **Cameras with a `targetTexture`** (camo screen `characterViewer` -> `MainGUI.CharacterViewer`) now render:
  `CameraBridge.SyncTargetCameras` = one SubViewport per RenderTexture (shared World3D), `rt.m_Godot` = its ViewportTexture.
  Clear: Depth/Nothing transparent, SolidColor or Skybox-without-skybox = camera backgroundColor, else the world env.
- Camo icons download one by one through the game's own `ModIconsDownloader` (all recorded in the archive); they appear
  after ~1 minute, which is the game's own behavior.
Second pass (all OK): Settings Video/Audio, Controls, Bonuses; Career Rating, Achievements, Contracts, Statistics, Clans;
Bank History; SPEC weapon set; QUIT confirmation. Achievements' empty frames are correct (locked weapon-expert icon =
`ach_wexpert_none.png`, profile has 0 unlocked).
- **Permanent local CDN cache:** `_tools/archive_to_cdn.py` writes every recorded CDN file from `archive.jsonl` into `_cdn/`
  (683 files, 21 MB: camo/mod icons, camo texture bundles). Loading-screen images fetched for all maps
  (`_cdn/img/levelsplash/`, 21; develop/training/overpass/carpound/base are 404 on the real CDN too).
  `fetch_cdn_urls.py` now merges `missing.txt` instead of overwriting it.
- `LocalContent`: a mirrored bundle that has a content-hash web export (`data/webbundles/<sha1>`) is no longer claimed by
  name (that broke camo texture bundles: `Instantiate(null)` in `ModIconsDownloader.DownloadCamouflageTexture`).
- **Recorded the missing reads** (record mode, reads only): `getrating&type=1`, `clans.php?action=list_clans`,
  `get_transactions`. Record-mode read allowlist extended with `list*`, `*_list`, `clan_info` (all reads; clan writes such
  as create/kick/exit/upgrade stay blocked). Archive backup before this: session scratchpad `archive.before_rec.jsonl`.
  Other rating types (buttons in the Rating tab) are not recorded yet.
- `--cw-httpdebug` sets the game's own `CVars.n_httpDebug` (logs every web response).
- `cant parse awards data` no longer appears after the re-record (the parser handles the recorded data; verified in a
  standalone JsonFx+zlib test).
- Seen once: Godot segfault at exit after `--cw-quit` (shutdown only).

#### 5c. Rendering parity: Deferred Lighting from the original's own data (2026-11-26, night)
Goal set by the user: render parity with the Unity original; nothing invented, everything from the decomp/data/captures.
- **The original renders with Deferred Lighting** (`ProjectSettings m_RenderingPath: 2`; all in-game cameras use -1 = player
  setting). Light pre-pass: PrePassBase (normals+gloss) -> `Hidden/Internal-PrePassLighting` per realtime light into an
  RGBA8 light buffer (`exp2(-light)`, `Blend DstColor Zero`) -> each shader's PrePassFinal.
- **Captured from the original client** (Wine + `-force-opengl` + `apitrace trace --api egl`; one process per file, run from
  the game folder because VBuffer reads `CW_Data_x86.dat` from the cwd). Saved in `CW_Godot/data/unity/builtin_textures/`:
  `_LightTextureB0` attenuation (1024x1 uint16; NOT the documented 1/(1+25d^2): it fades to 0 from ~60% of range),
  `_LightTexture0` default spot cookie (64x64). From the camo-screen frame (the only deferred 3D scene reachable: no live
  servers, matchmaking says NO MATCHES FOUND; game list disabled server-side):
  `_LightColor = color*intensity*2` (w = intensity*2), `_LightPos.w = 1/range^2`, `unity_SHA{r,g,b} = (0,0,0,ambient)`
  and all other SH = 0, `unity_LightmapFade = (0, 33.3, 0, 0)` (z = w = 0 -> no fade), light passes are full-screen quads
  with stencil `EQUAL 1 mask 1`; the base pass writes ref 3 (mask 127) for non-lightmapped objects. Unity default textures
  (startup trace): white 255x4, black (0,0,0,0), gray 127x4, bump (127,127,255,127), red (255,0,0,0), cube 128x4/face.
  Reference screenshots of the original: `_reference/original_camo_screen.png`, `_reference/original_main_menu.png`.
- **`_tools/arb2gd.py`**: transpiles each Unity shader's compiled ARB programs (PrePassBase vp/fp + PrePassFinal vp/fp,
  LIGHTMAP_ON/OFF, DIRLIGHTMAP_OFF, HDR_OFF) 1:1 into one Godot shader -> `CW_Godot/shaders/gen/*.gdshader` + `index.json`
  (uniform map + Properties defaults). 66 Unity shaders / 120 variants, 0 failures. Programs run in Unity space (x-mirror
  undone; tangent w = -w_gltf per AssetRipper `TangentSpaceConversionScale (-1,1,1,-1)`; v = 1 - v_gltf).
  `shaders/unity_deferred_common.gdshaderinc` = engine inputs + the light buffer (exact Internal-PrePassLighting math,
  RGBA8 rounding per light). Rule kept from the stencil capture: Auto lights skip lightmapped surfaces (verified mechanism,
  lightmapped ref value not observed - the menu has no lightmapped objects).
- **`LightBridge`** (C#): every enabled Light -> `cw_lights` float texture each frame + `cw_atten`/`cw_spot_cookie`.
  **`GeneratedShaders`**: builds/fills the ShaderMaterial from the Unity material; empty slots get Unity's exact defaults.
- **Runtime material changes were dropped** (nothing subscribed `Material.Changed`): now refilled in place (generated) or
  rebuilt (others). Fixes e.g. camouflage `_DetailTex`.
- Lightmap import: Godot `fix_alpha_border` rewrote RGBM pixels; off for all 98 lightmaps (`godot_import_settings.py`).
- `Particles/VertexLit Blended` (bay7 `distantfog`, was the "beige sky"): ported (`unity_particle_vertexlit.gdshader`);
  exact when the emission saturates (it does there). Its fixed-function light sum is not captured yet.
- Verified: camo screen soldier vs the original's screenshot - forearm skin (196,142,117) vs (197,144,118); camo pattern,
  goggles, gear match. bay7: night scene, glove lit by the map lamps like the original's level splash.
- Dev: `--cw-shaderdebug 1|2` (decoded light buffer / PrePassBase output), `--cw-httpdebug`, dump lists lights,
  weapon renderers, character materials, surfaces without override.
Second round (same night):
- **Binding:** SkinnedMeshRenderers whose GameObject is a bone (bay7 crane `Bone01`, weapons' `Weapons_Root`) now bind
  (skinned instance found via the bones' Skeleton3D); children of bones (knives) bind through the BoneAttachment keyed by
  the bone's Godot name + SameBase. Only the terrain (MaterialOverride) shows as "no override" now (false positive).
- **Forward shaders:** `gen_forward` (ForwardBase, DIRECTIONAL, LIGHTMAP_ON/OFF; `_LightColor0` = brightest directional,
  `_WorldSpaceLightPos0`); render priority from the shader Queue / material `m_CustomRenderQueue` (now loaded).
- **Single unlit passes:** `gen_always` (AWH/AWHShader = constant black, etc.).
- **Fixed function** (`gen_ff` + `shaders/unity_ff_common.gdshaderinc`), from a 2nd apitrace of the original (weapon 3D
  viewer, `_reference/original_weapon_view_pm.png`): real GL fixed-function state - light diffuse/specular =
  color*intensity (not doubled), constant 1 / quadratic 25/range^2, LIGHT_MODEL_AMBIENT = ambientLight*0.5, local
  viewer, separate specular, shininess*128; combiners from the ShaderLab SetTexture blocks (`double` = x2). Spot formula
  from Unity's GLES emulation strings in CWClient.exe. Verified: weapon viewer glow plane matches the original within a
  few levels at 3 radii.
- **Unity default textures** bound for empty slots (was: Godot hint defaults -> white cube, alpha-1 normal = NaN/white).
- **Renderer.bounds** = real world AABB (was a fixed 1 m box) -> weapon viewer frames the gun like the original.
- **Texture filtering:** original uses anisotropy 1 and GL_LINEAR_MIPMAP_NEAREST (bilinear); profile has
  anisotropicFiltering 0. Generated samplers use filter_linear_mipmap (Godot has no LINEAR_MIPMAP_NEAREST).
- **Quality level in effect** (profile level 6 Custom + shadowQuality 1 -> `QualitySettings.SetQualityLevel(3)`):
  pixelLightCount 3, hard shadows, shadowDistance 40, softParticles on. Weapon Camera image effects (postEffects on):
  BloomAndLensFlares (intensity 2.58, threshold 0.621, 2 iterations), AntialiasingAsPostEffect mode 0,
  ColorCorrectionCurves; DepthOfField34 disabled. OnRenderImage of the last camera = whole screen.
Remaining for parity: image-effect pipeline (Graphics.Blit/RenderTexture/OnRenderImage), realtime shadows (bay7 spot/
point hard shadows on dynamic objects; bay5 sun soft shadows), soft particles (SOFTPARTICLES_ON needs the depth
texture), ForwardAdd pixel lights for non-lightmapped forward objects, Hidden/Internal-Halo blend mode.

#### 5d. Image-effect pipeline (2026-11-26, late night)
The original Standard Assets scripts (decompiled firstpass; Bloom, AntialiasingAsPostEffect, ColorCorrectionCurves,
Vignetting, SunOnGlass, ...) now run unchanged; the shim implements what they call.
- **`src/UnityShim/ImageEffects.cs`**: `Graphics.Blit(src, dst, mat, pass)` (pass -1 = every pass in order; no material =
  `Hidden/BlitCopy`), `RenderTexture.GetTemporary/ReleaseTemporary` (pool; temporaries' contents reset per frame),
  `OnRenderImage` chain over the screen camera stack (enabled + started behaviours, camera order then component order;
  last effect writes the screen = destination null).
- Each Blit = one pass of the shader's compiled program, drawn as a full-rect canvas item into its own SubViewport. A
  RenderTexture's contents = the viewport of the last Blit that wrote it (ping-pong works). Order: Godot renders child
  viewports before their parent, so the 48 Blit viewports are one nested chain (Blit i child of Blit i+1) and
  `UnityScreen` (the camera stack: base camera + depth-only overlays) is the deepest. The root viewport only shows the
  result (CanvasLayer -100) under IMGUI.
- Fixed-function `Blend` of a pass is applied in the shader against the destination's previous contents (`u_dst`), so
  every GL blend mode is exact. `ColorMask RGB` keeps the destination alpha.
- Unity RenderTextures are GL_CLAMP_TO_EDGE + GL_LINEAR (apitrace of the original, weapon viewer RT, calls 9424-9427):
  `RenderTexture` defaults to Clamp, blit samplers are repeat_disable/filter_linear.
- `_tools/arb2gd.py gen_blit`: ARB passes + **GLSL-only passes** (`Hidden/FXAA II`, `FXAA Preset 2/3`: Unity's
  hlsl2glsl output translated 1:1). `shaders/unity_blit_common.gdshaderinc` = GL.LoadOrtho quad inputs.
  Engine values: `*_TexelSize` = (1/w, 1/h, w, h) of the bound texture, `_ScreenParams` of the destination.
- The LUT approximation of ColorCorrectionCurves in CameraBridge is removed (the real script runs now).
- Seen on bay7 (spectator `specCam`): Vignetting + ColorCorrectionCurves + Bloom + FXAA Preset 2 run each frame.
  First person (Weapon Camera): Bloom → ColorCorrectionCurves → FXAA II, with the muzzle flash blooming.
- The root display shows the final image's RGB as opaque. The original FXAA II writes alpha 0, which alpha-blended to Godot's
  grey clear colour (found by bisecting with the dev variable `CW_FX_MAX=n`, which runs only the first n effects and logs the chain).
  Not yet compared with the original in a match (no in-match capture of the original exists).
- Reference material collected into `_reference/`: `original_client/` (full-res captures of the original under Wine),
  `traces/` (the apitrace GL captures: startup, camo screen, weapon viewer), `port_progress/` (port screenshots).
- [PLAN](#plan-and-open-items-was-planmd) = checklist of what is left to port.

#### Shuriken particles (haiku agent)

- New file `CW_Godot/src/UnityShim/ShurikenParticles.cs`: `ParticleSystem` (class 198) and `ParticleSystemRenderer` (199)
  as partial classes. The stub `ParticleSystem` class was removed from `Components.cs`. `UnityLoader` calls `LoadData` for both,
  and `UnityRuntime` calls `ParticleSystem.TickAll` after `Animation.TickAll`. `SceneVisuals.GodotMaterial` is now internal.
- Data: the serialized modules of the 117 systems in the scenes (Unity 5 field names, same layout as the map data).
  Enums confirmed from the data: MinMaxCurve states 0 Scalar, 1 Curve, 2 TwoCurves, 3 TwoConstants (value = scalar * curve);
  gradient states 0 Color, 1 Gradient, 2 TwoColors, 3 TwoGradients; shape types 0 Sphere, 4 Cone, 5 Box; render modes 0 Billboard,
  1 Stretch, 2 HorizontalBillboard, 3 VerticalBillboard, 4 Mesh.
- Simulated: looping/duration/startDelay/speed/prewarm/playOnAwake, emission rate (time mode) and bursts, shape (sphere, cone,
  box), start lifetime/speed/size/rotation/color, size, rotation (over lifetime and by speed), color (over lifetime and by speed),
  velocity/force over lifetime, velocity clamp, gravity modifier, inherit velocity, UV tiles (sheet and single row),
  Play/Stop/Clear/Emit/GetParticles/SetParticles/Simulate.
- Drawn: CPU billboards in Unity space, mirrored once with `Transform.ToGodot`, drawn with the material from
  `SceneVisuals.GodotMaterial`. Vertex colour = particle colour. Stretch and horizontal/vertical billboards use the same data.
- Approximated: stretch length (`size*lengthScale + speed*velocityScale`), clamp-velocity dampen, `moveWithTransform` read as
  local (Unity 4 "Move With Transform"), the Color mode of MinMaxGradient reads `maxColor`, and inheritVelocity is a plain multiplier.
- Not done: Mesh render mode (4 systems draw nothing), collision module, sub-emitters, distance emission.
- Verified: a bay7 match run (`CW_MAP=bay7 run_match.sh`, screenshot `/tmp/claude-1000/haiku_particles.png`) with no exceptions.
  The log shows the systems simulating and drawing (`[shuriken]` lines, e.g. 9 particles of an alpha-blended system inside the view).
  The screenshot does not clearly show any of these sprites, so [PLAN](#plan-and-open-items-was-planmd) item 3 stays open.
- The 5 `ERROR: surfaces.size() == MAX_MESH_SURFACES` lines during level load come from the existing `SceneVisuals.LoadMesh`, not from this code.

### 6. Not done yet

The open work list is [PLAN](#plan-and-open-items-was-planmd) (rewritten 2026-11-27 from this log). Summary as of 2026-11-27:
1. **Game flow:** no match played to the results screen yet (round end, map change, team switch); terminal, interchange,
   old_sawmill, bridge did not start; `<map>_add` levels; server-decided actions (skillRent, reset_skills, roulette,
   customization) unrecorded; bots use the player's profile; no MasterServer equivalent; offline menu entry to agree on.
2. **Rendering:** spot/point and soft shadows, ForwardAdd lights, remaining unported shaders, terrain AddPass,
   DrawMesh/Camera.Render/replacement shaders/MaterialPropertyBlock/keywords, GL immediate mode, BlitMultiTap,
   LensFlare/Projector/Line/TrailRenderer, depth texture in image effects, Unity's stored mips, visual bugs (iron sights).
3. **Particles:** Shuriken mesh mode, collision, sub-emitters, per-camera billboards, approximated formulas; decals unchecked.
4. **Animation/physics/audio/GUI gaps:** see [PLAN](#plan-and-open-items-was-planmd) §4-7.
5. **Verification:** a person playing in a window; all maps and weapons in a match.

#### Particle shaders (2026-11-27)
- `arb2gd.py gen_always`: picks the `SOFTPARTICLES_OFF` subprograms (until now the keyword-tagged particle shaders
  generated nothing and fell back to StandardMaterial3D), applies `AlphaTest` (discard) and the pass `Fog` block
  (`Mode Off`, or `Color (..)` -> `UNITY_OUTPUT_PASSFOG`). Vertex-program `result.color` -> Godot vertex `COLOR`.
- `Blend One OneMinusSrcColor` (Particles/Additive (Soft): map fires) = src + dst(1-src): pass 1 blend_mul writes 1-src,
  pass 2 (`<name>_pass2.gdshader`, `next_pass` in index.json, render priority +1) blend_add writes src. Exact per draw
  (overlapping quads of one draw are combined per pass, not per quad).
- `UNITY_OUTPUT_FOGCOLOR` in `unity_ff_common` was a duplicate; the one definition is `UNITY_OUTPUT_PASSFOG` in
  `unity_deferred_common.gdshaderinc`.
- Verified on bay7: fires and embers render (before: dark blue-tinted quads when pass 2 drew before pass 1).
- Open: the soft-particle (ON) variants need `_CameraDepthTexture`. The original's quality level has softParticles on.
- Dev: `CW_PS_NEAR=1` logs the particle systems within 40 m of the camera once per second.

#### Quality levels and soft particles (2026-11-27)
- **Quality levels from the original data:** `_tools/export_project_settings.py` now exports
  `ProjectSettings/QualitySettings.asset` (6 levels; the `m_PerPlatformDefaultQuality` map is left out because AssetRipper
  synthesized it: it lists platforms newer than Unity 4). `QualitySettings.SetQualityLevel` applies a level like Unity
  (pixelLightCount, shadows, shadowDistance/Cascades/Projection/Resolution, textureQuality, softParticles, lodBias, ...).
  Before, SetQualityLevel was a no-op and everything read hard-coded defaults.
- **Soft particles (SOFTPARTICLES_ON):** the generator now also emits the ON programs as variant `soft`; GeneratedShaders
  picks it when the quality level has softParticles (the game's level 3 does).
  `_CameraDepthTexture` = Godot depth texture (`hint_depth_texture`); `_ZBufferParams` = Unity's GL definition,
  recomputed per camera from PROJECTION_MATRIX (`UNITY_ZBUFFER_PARAMS`).
  **Verified numerically** (`CW_Godot/tests/depth_check.gd`, run with `godot-mono ... -s res://tests/depth_check.gd`):
  the decoded eye depth matches the analytic depth of a tilted wall at 5 rows to the readback precision.
  The Compatibility renderer's depth texture is addressed bottom-up (no v flip), unlike the viewport textures the blit
  chain samples (top-down).

#### Reference harness: the ORIGINAL client offline in a match (2026-11-27)
Goal: in-match reference captures of the original (none existed; needed for render parity).
- `_tools/original_sandbox.sh [--moder] [-- cmd]`: private user+mount+network namespace (`unshare -r -m -n`): loopback
  only, private `/etc/hosts` (gw-01/cdn-01.contractwarsgame.com -> 127.0.0.1) and a files-only `nsswitch.conf`
  (systemd-resolved otherwise answers first), a private Xvfb :77 (1024x768). **Nothing can reach the live servers.**
- `_tools/replay_server.py`: the dead servers, answered from the same data as the port (archive.jsonl with WebArchive's
  matching, profile store for load/idload, `_cdn/` mirror, Cache bundles without the 4-byte prefix).
  `--moder` serves `data.permission = 2` (test harness only: lets the console's `tutorial` run).
- Verified: the unmodified original boots, logs in with the saved hash, shows the main menu, and the console command
  `tutorial` (Moder) hosts a listen server on map 9 = **training** (downloads training/add/server_add/preweapon), up to
  READY. The `training_add` misses are 404 on the real CDN too.
- Driving it: xdotool needs `windowfocus` on the "Contract Wars" window for text input; Return must be held (~0.4 s) at
  the original's 5-15 FPS under llvmpipe. Back up `~/.wine/user.reg` first (the original writes PlayerPrefs there).
- `leakstart` (Player) does nothing visible: it writes `Peer.Info.GameMode` before creating `Peer.Info`.

#### First 1:1 comparison with the original (training spectator camera, 2026-11-27)
- Training has one spectator camera, so the original's frame (`_reference/original_client/match/training_spectator_1.png`,
  1024x768) and the port's (centre 1024x768 crop of 1366x768; same vertical FOV) show the same view. Differences found:
  realtime sun shadows (missing in the port), the restricted-zone volume (missing), ground texture much grainier in the port.
- **Built-in meshes:** MeshFilters that reference Unity's built-in meshes (guid 0000000000000000e000000000000000,
  Cube 10202 / Cylinder 10206 / Sphere 10207 / Capsule 10208 / Plane 10209) never bound, because those meshes aren't in the map glbs.
  They now load from the original's own primitives (`AssetRipper_Export/PrimaryContent/Assets/Mesh` ->
  `assets/builtin/`), and SceneVisuals builds the MeshInstance3D. Verified: the restricted zone (Transparent/VertexLit,
  green pattern and light shaft) now renders like the original.
- **Texture sampling:** fragment programs (generated + fixed function + terrain) sample through `cw_tex2d`:
  GL_LINEAR_MIPMAP_NEAREST (the original's state, apitrace) = level floor(lambda+0.5), lambda from the GL spec's reference
  rho, plus `QualitySettings.masterTextureLimit` (`cw_tex_limit`; the profile has textureQuality 0).
  Godot's Compatibility renderer has no textureQueryLod.
- **Mipmaps were off for every texture:** Godot turns mipmaps on only for textures it detects as 3D in the editor; the port
  binds them at runtime. `godot_import_settings.py` now sets `mipmaps/generate` from each texture's own Unity .meta
  `enableMipMap` (855 of 3605 textures have mipmaps in Unity). Godot generates the mip chain itself (Unity's own stored mips
  aren't exported yet: AssetRipper writes level 0 only).

#### Realtime directional shadows: what the original does (apitrace, training spectator frame, 2026-11-27)
Trace: `_reference/traces/original_training_match.trace` (10412 frames; last frame analysed; dump lines = apitrace dump).
Camera: specCam, FOV 80 (P11 = 1.191754), aspect 4/3, near 0.3, far 1000. Light `sun` (hard shadows, bias 0.05,
strength 1). QualitySettings at runtime: shadowCascades 2, shadowDistance 30 (UserGraphics, from the profile).
- **Shadow map:** one `GL_DEPTH_COMPONENT16` texture 512x256, GL_NEAREST, clamp; 2 cascades side by side (viewports
  256x256 at x=0 and x=256). Casters: Unity's ShadowCaster programs (vp applies `unity_LightShadowBias` =
  (0.0001618157, 1, 0, 0) to clip z, then clamps z to the near plane ("pancaking"); fp writes 0; the cutout variant
  alpha-tests `_MainTex`).
  bias.x = m_Bias * 2/(far-near) of the cascade ortho (0.05 * 2/618.0), i.e. a fixed 0.05 world units along the light.
- **Cascade ortho:** half-size = cascade sphere radius (P00 = 1/7.485, 1/21.615); depth range 618 (near 29.45, far 647.45 rel.
  to the shadow camera; rule not identified yet).
- **Collector** (`Hidden/Internal-PrePassCollectShadows`, variant SHADOWS_SPLIT_SPHERES + SHADOWS_NONATIVE) into a
  1024x768 screen texture: split spheres c21/c22 = (24.19895,-1.192999,-10.07208 | r^2 56.02049),
  (19.74568,-9.452115,-6.324593 | r^2 467.206); unused cascades -inf. `_LightShadowData` = 0 -> full shadow.
  Both spheres sit on the view axis at the slice's far distance f with r = f*k, k^2 = tanX^2 + tanY^2 = 1.95582 (exact to
  5 digits): the minimal enclosing sphere of the slice when (1+k^2)(n+f)/2 > f.
  Slice far distances 5.3519 and 15.4558; split = near + (F - near)/3 exactly (F = 15.4558). F vs shadowDistance 30: rule
  not identified yet (a second camera is being captured).
- **Light pass** (Internal-PrePassLighting DIRECTIONAL SHADOWS_SCREEN): shadow = saturate(collected + saturate(d * z + w)),
  `_LightShadowData` = (0, 33.333, 0.16667, -2.8889): fade range 6 = 0.2 * shadowDistance, fade end 23.33; d = distance
  to `unity_ShadowFadeCenterAndType` (23.61949,-2.267685,-9.584455, type 1) = a point on the view axis 6.67 m out
  (6.67 + 23.33 = 30 = shadowDistance).
Second capture, first person (`_reference/traces/original_training_firstperson.trace`; screenshot
`_reference/original_client/match/training_firstperson_pm.png`): FOV 60, near 0.03, k^2 = 0.92593.
- **Cascade sphere = minimal enclosing sphere of the slice:** c = min((1+k^2)(n+f)/2, f) on the view axis,
  r^2 = (f-c)^2 + f^2 k^2. Cascade 0 here is the unclamped case (f 6.5205: c 6.3079, r^2 39.412 vs traced 39.413);
  cascade 1 clamped (c = f = 19.5016, r^2 352.14).
- **Split** = n + (F - n)/3 again (0.03 + 19.4716/3 = 6.5205).
- **Fade sphere:** centre on the view axis (6.6667 spectator, 8.000 first person), radius = shadowDistance - centre
  (23.33, 22.0); _LightShadowData.z = 1/(0.2*shadowDistance), w = -(radius - 0.2*shadowDistance)/(0.2*shadowDistance).
- **F (last cascade far) = depth where the frustum corner ray meets the fade sphere:** sqrt((F-c)^2 + F^2 k^2) = radius
  (23.334 / 22.010).
- The fade-sphere centre doesn't depend on FOV (exactly 20/3 with an irrational k^2): rule taken from the player binary
  (Ghidra, `CWClient.exe`) - in progress.
- Bias with this camera: unity_LightShadowBias.x = 0.0005199582 (cascade ortho depth range differs: 2*0.05/x = 192.3).
- **Unity player decompiled (Ghidra) for the exact rules:** `_reference/unity_player_decomp/` (README lists the functions).
  Confirmed in code: split ratios {1/3} / {1/15, 0.2, 7/15}; shadowFar D = min(camera far, shadowDistance); fade factor
  t = 0.4*clamp01(1 - fov/180); fade sphere centre = cam + fwd*t*D, radius (1-t)*D; _LightShadowData from it;
  last cascade far F = s*D with the closed form in FUN_004bd460 (spectator 15.4556 vs traced 15.4558; first person
  19.4944 vs 19.5016: that camera's aspect, to check). Next: port FUN_004bd460 (cascade camera, texel snapping, caster depth
  range) and FUN_004bb530 (map size), then the caster/receiver passes.

#### Realtime directional shadows ported (2026-11-27)
- `src/UnityShim/ShadowBridge.cs`: Unity 4's shadow setup from the decompiled player (rules above): shadow distance, fade
  sphere, _LightShadowData, stable-fit F, cascade splits and spheres, texel snapping (fmod), eye/near/far from the casters'
  light-space extent, map size rule (512 at 1024x768, res 256 per cascade for 2 cascades). One SubViewport + ortho Camera3D
  per cascade, children of ImageEffects.Screen (rendered first), placed 1000 units behind Unity's eye for pancaking.
- Render-layer bits 16..19 are now reserved for cascades (RenderLayers: casters carry all four; cascade i's camera sees bit
  19-i), so shaders know their cascade via CAMERA_VISIBLE_LAYERS.
- Shaders (`unity_deferred_common.gdshaderinc`): `CW_SHADOW_CASTER` (opaque/cutout generated shaders: Unity depth =
  (dist + bias - near)/(far - near), clamped at 0, + glPolygonOffset(1,1), 16-bit, packed in RGB) / `CW_SHADOW_SKIP`
  (blended shaders), and `cw_dir_shadow` in `cw_light_buffer` for the shadow light (LightBridge texel 3.z): first split
  sphere, compare, `_LightShadowData.x`, distance fade.
- Light shadowStrength/shadowBias/m_Resolution and Terrain m_CastShadows are now loaded.
- **Terrain now uses Unity's own `Nature/Terrain/Diffuse` (generated deferred programs)** set up like Unity's
  TerrainRenderer (_Control = alphamap 0 flipped to top-down, _SplatN ST = size/tileSize, tileOffset/tileSize), so it gets
  realtime lights and shadows. The hand-written `unity_terrain.gdshader` is only the fallback (>4 splats).
- `cw_tex2d` is now a macro: Godot rejects one sampler parameter fed with samplers of different hints (bay7 rendered white).
- `_tools/run_match.sh`: `CW_RES=1024` renders at 1024x768 like the original captures; `CW_NOJOIN=1` stays in spectator.
- **Verified** against the original (training spectator, 1024x768, `_tools/compare_frames.py`):
  specCam F 15.4557 (traced 15.4558), cascade radii 7.4846 / 21.6148 (traced 7.4847 / 21.615), map 512/256.
  Mean absolute error 16.0 -> 5.47 (0-255); mean luminance 55.6 original vs 59.0 port (was 70.4).
  Remaining: shadow staircase edges slightly offset in places, a small camera offset (container edge), HUD differences;
  shadow camera depth extent h from my caster-bounds set (240 vs traced 294; only depth precision).

#### Brightness investigation with the original's own buffers (2026-11-27)
- `apitrace replay -S <call>` on `original_training_match.trace` snapshots the original's light buffer (call 9269133, after
  the light pass) and its pre-image-effects frame (call 9271420). Port equivalents: `CW_FX_MAX=0` (no effects) and
  `--cw-shaderdebug 1`. Saved: `_reference/original_client/match/training_spectator_prefx.png`, `..._lightbuffer.png`.
- **Normal maps were wrong everywhere:** AssetRipper's TextureConverter.UnpackNormal turns Unity's DXT5nm normal maps
  (x in alpha, y in green) into RGB normal maps by SWAPPING red and alpha. The compiled programs read `.wy`, so the port
  fed y as x. `_tools/restore_dxt5nm.py` swaps them back for all 446 textures with textureType 1 (idempotent, list in
  `data/unity/dxt5nm_restored.txt`); blue stays recomputed (DXT5nm programs don't read it).
- Terrain mesh normals: the exported terrain glb has none (importers make flat ones); `TerrainData.CalculateNormalSobel`
  now supplies heightmap normals (Unity's Sobel formula, as I recall it - not yet verified against the original: the
  training ground is a mesh, `Ground_phys`, not the terrain).
- Result (training spectator, 1024x768): final MAE 5.47 -> 4.82; pre-effects MAE 7.60 -> 6.51.
- Remaining before effects: unlit (ambient-only) surfaces 4.5% brighter, sunlit 8.5% brighter. Ambient value matches
  (SH = (154,162,166)/255 in both), one light in both (sunSecond disabled by the game's lighting quality), so suspects:
  texture mip chains (Godot-generated vs Unity's stored ones) for albedo, plus ~4% in the light term.
- **Unity's own mip chains:** the AssetRipper fork now writes each 2D texture's stored mip levels as
  `<name>.mip<N>.png` (TextureConverter.ConvertMipChain, Unity-project export; DXT1/DXT3/DXT5 and uncompressed formats;
  same flip and DXT5nm handling as level 0), and `UnityLoader.UnityMipChain` builds an RGBA8 texture from level 0 +
  those levels when they sit next to the texture. Rebuilt into `_tools/AssetRipper_patched`; verified on the training
  bundle (32 textures, full chains). Not rolled out to the installed assets yet (needs re-export + copying the mip files next
  to each canonical texture path).
  Checked: for the ground normal map, Unity's mip averages equal a box filter's (+-0.005), so mips do NOT explain the
  remaining training difference.
- **G-buffer normals compared** (original snapshot at call 9268334 vs port `--cw-shaderdebug 2`): the original's distant
  ground normal is (-0.048, 1.0, 0.017) (N.L 0.493), the port's (0, 1, -0.013) (N.L 0.447). That ~10% N.L gap is the
  remaining sunlit-surface brightness difference. Next: compare the Ground_phys mesh's vertex normals/tangents (Unity mesh
  data vs the glb) and the PrePassBase tangent-frame construction.
- **Static batching (on by default; `CW_STATIC_BATCH=0` or a GameObject-name list restricts it):** the training ground
  (`Ground_phys`) is statically batched in the original: its MeshFilter points at `Combined Mesh (root: scene)` and
  `m_SubsetIndices` (packed LE uint32 hex; the converter used to mangle it - now kept as a string, existing JSONs patched by
  `_tools/patch_subset_indices.py`) selects submesh 70. Unity baked those vertices/normals into world space (normals by the
  inverse transpose of a non-uniformly scaled transform), which turns the quantised source normal (0.0039,-0.0039,1) into the
  tilted (-0.058,0.998,0.017) the original's G-buffer shows. The port now draws the renderer's combined submeshes at identity
  (SceneVisuals, "StaticBatch_<name>" under WorldRoot; the scene glb's copy is hidden); G-buffer normals match the original
  (far ground -0.055,1,0.008 vs -0.048,1,0.017). Renderer.bounds of batched renderers doesn't re-transform. Multi-submesh glbs
  keep every submesh's arrays in `Mesh.m_AllSubMeshes` (Godot caps an ArrayMesh at 256 surfaces; bay7's combined meshes have
  more - that cap also produced the old "MAX_MESH_SURFACES" errors, now gone). My earlier note that batching broke wall
  shadows was wrong: the staircase only shifts slightly.
- **Texture brightness: Godot's `fix_alpha_border` was on for every texture.** It rewrites the RGB of low-alpha texels with
  neighbouring colours; Unity uploads texels untouched. Found by elimination on the training ground (apitrace of the original:
  same programs 1648/1649, same SH 0.604/0.635/0.651, same Exp fog 0.007 (fogcoord = clip z, patched `OPTION ARB_fog_exp`),
  same texture 2471 = asphalt_destroyed, decoded DXT5 mean RGB 63 = our PNG; but Godot's imported texture averaged 73 because
  its alpha is a gloss mask). `_tools/godot_import_settings.py` now turns it off for all 7843 texture imports.
- **Result (training spectator 1024x768): final MAE 4.82 -> 2.00, luminance 55.5 vs 55.6; pre-effects MAE 7.2 -> 3.2.**
  The biggest remaining block is HUD text: the original shows "Press MMB to change camera mode" because the reference was
  captured with a Moder profile (`UserInfo` forces `CVars.g_allowDMSpectate` for Moder) - a test-account difference, not
  rendering.
- Dev: `CW_HIDE=<names>` hides renderers by GameObject name (A/B tests); `--cw-shaderdebug 3` (no specular), `4` (fog factor);
  `CW_SHADOWDUMP=<prefix>` saves the cascade maps 20 s after shadows start (the readback currently comes back blank).

#### Match end / results screen (2026-11-27, started)
- How a match ends (decompile): `ServerDeathMatchGame.UpdateMatch` (round_going) calls `RoundEnd(); MatchEnd();` when the
  round timer (`GameModeInfo.matchRoundTime`) runs out or a player reaches `matchNeededPoints`. `BaseServerGame.MatchEnd`
  builds `MatchResultData`, sends it with `ServerNetPlayer.MatchEnd`, swaps teams in team modes, and sets state `match_result`.
  After `matchResultTime` (default 30 s) the state goes back to `stoped`, and the next match starts.
  When `n_maxMatches` runs out (or after `g_matchMaxTime`), it sets `Peer.IsClosing`.
- New dev switches in `CWBoot.cs`: `--cw-matchend <when>` runs the body of the game's Admin server command "match end"
  (`BaseRpcNetPlayer.AdminCommandFromClient`). `--cw-roundtime <when>:<s>` runs the body of "match time <s>"; set it before
  the round starts so the natural timer path ends the round.
- **Verified on bay7 (2026-11-27, Xvfb, screenshots in `_reference/port_progress/match_end/`):**
  - `--cw-matchend`: MATCH END (9) → the client gets `MatchEndFromServer` → `ShowMatchEndResult`. The MATCH RESULT window
    (best/worst player, game duration, kills/deaths, map EXP rate x5.0, players table) moves on by itself to
    BEST PLAYER'S RESULTS with the 30 s countdown. After `matchResultTime` the server goes back to `stoped`, and a new match
    opens ("Press LMB to join game").
  - **Natural timer end**: bay7 DM `matchRoundTime` from the server data is 600 s (`[cw-roundtime] 600 -> 60`). With 60 s
    and one bot, the round timer ends the match by itself (`OnNextTimeEvent`). Game duration shows 01:00, and both players
    are listed.
  - **With a kill**: `Player10139740 killed Player-999 with kac_pdw`. After the timer, YOUR RESULTS shows Match Exp +25,
    the earned-EXP counter, the kill tile and rank 2 → 3 (`me5_r2.png`).
  - The nick shows as "Player" because that is the recorded account's `username` (the bot borrows the same profile).
- Exceptions seen in these runs are the original's own behaviour, not shim bugs:
  - `StartData.WeaponShaders.Replace.Init` NRE: `ReplaceWeaponShaders` is `Invoke`d 1 s after a spawn. When the player is
    despawned within that second (match end, or the DM round restart when a bot joins), `GameObject.Find("Arms_root")` is
    null. Unity's Find also skips inactive objects.
  - `StandaloneKeepaliveRequest.OnResponse` InvalidCast: the recorded live response is `{"result":0,"data":1}`, and the
    game casts the boxed Int32 to bool.
- **Profile saves follow the decompile (no change needed):** the server writes a player's profile only when they
  disconnect (`ServerNetPlayer.DisconnectPlayer` / `SaveAndDisconnect` → `ActionSave`). The match-end `SaveProfile` is
  gated on `Main.UserInfo.Permission >= Admin`. On a dedicated server, `Main.UserInfo` is the empty
  `new UserInfo(forceInit: true)` from `Globals.Login` (permission 0), so the original servers never saved at match end
  either. Offline, the XP is saved on EXIT MATCH, as in the original. (Closing the window while hosting takes the server
  down with it, and no `OnQuit` form override saves anything, so the original listen host behaved the same.)
- **Unity quit sequence in the shim** (2026-11-27): `Application.Quit` now only sets a request; after the frame, CWBoot runs
  `UnityRuntime.ApplicationQuit` (`OnApplicationQuit` to every active behaviour, then every scene root object is unloaded
  with OnDisable/OnDestroy), then quits Godot. The window close button (`NotificationWMCloseRequest`) and `--cw-quit` use
  the same path. Before, `OnApplicationQuit` was never sent (Main, MainGUI, BaseServerGame and SunOnGlass handle it).
  Verified on bay7: `LeagueSystem --> Match end` (BaseServerGame's handler), `[quit] ... unloaded 8 root objects
  (3676 behaviours before, 5 after)`, no exceptions. Not verified: whether Unity 4 also sends OnApplicationQuit to
  disabled behaviours (we send it to active ones only).
- Scripted-run note: frames stall for several seconds around respawns under Xvfb/llvmpipe, so "@event+s" triggers bunch
  into one frame. Space aim/click triggers ≥5 s apart (see the command in this entry's runs).
- Build/run from the workpc machine: `sudo _tools/chroot_run.sh '<command>'` chroots into this disk's own root (CachyOS
  toolchain; the Mint host has glibc 2.39, and the disk's dotnet/godot-mono need 2.44). Outputs written to the chroot's
  /tmp (a tmpfs) are visible under `<mount>/tmp`. `sudo _tools/chroot_run.sh --umount` removes the bind mounts. **Careful:** the first version rbind-mounted /dev and /sys
  without `--make-rslave`. Its unmount spread to the HOST and removed /dev/pts, /dev/shm, /sys/fs/cgroup, ..., so new
  terminals, Slack and VS Code wouldn't start (restored by remounting them). The script now uses rslave binds and makes them
  rprivate before unmounting. Compare /proc/mounts before and after each use. Run logs go to the disk's `~/cw_runs/`
  (the chroot's /tmp is a tmpfs that disappears on unmount).

#### Missing `_add` levels, team maps, full to-do list (2026-11-27)
- **`<map>_add` levels:** the original's own `CWClient_Data/output_log.txt` shows a 404 for `training_add.unity3d` and
  Unity's `Level 'training_add' (-1) couldn't be loaded because it has not been added to the build settings.`, after which
  the game carries on (`PrefabFactory.GetAsyncOperationLoadLevel` wraps the load in try/catch). bay7_add in the original's
  cache is 4 bytes (empty). So this is not a bug. `Levels.cs` now logs Unity's exact text instead of `LoadLevel: unknown level`.
  The same log also shows the keepalive `InvalidCastException` in the original.
- **terminal works:** it "did not start" only because `run_match.sh` never picks a team. After READY!, team maps open
  SELECT YOUR TEAM. Clicking AUTOSELECT (584,550 at 1366x768) → MATCH START, spawn, a bot joins and spawns, no exceptions;
  team HUD (BEAR/USEC, round timer) and first person render (`~/cw_runs/maps/ta95.png` on the battlestation disk).
  interchange, old_sawmill and bridge are probably the same; not re-tested.
- **[PLAN](#plan-and-open-items-was-planmd) rewritten as the complete to-do list** for agents: shim stubs cross-checked against their callers in
  `src/Game`/`src/Lib`, component types counted in `data/unity` (e.g. 220 CharacterJoints for ragdolls, 13 terrains with
  detail prototypes, 14 AudioReverbZones that never load because the loader maps class 164 instead of 167, 508 Animators
  to check). New marker `[c]` = compile-checked only.
- **AGENTS.md:** agents now work in compile-check-only mode (incremental `dotnet build`, no full rebuild, no game runs
  unless the user asks).

#### This session (2026-11-27): `Application.RegisterLogCallback(Threaded)` implemented + compile-checked (PLAN §A)

Implemented `src/UnityShim/Core.cs`:
- `Application.RegisterLogCallback` / `RegisterLogCallbackThreaded` now subscribe the handler to the existing
  `logMessageReceived` event (were no-op stubs).
- `Debug.Log/LogWarning/LogError/LogException` now capture a stack trace (`StackTrace(1, true)` so the trace points at
  the game call site, mirroring Unity) and route `(condition, stackTrace, LogType)` through `Application.InvokeLogCallback`
  (events are only +=/-= outside their declaring type, so `Debug` calls this helper) before the usual Godot
  GD.Print/PushWarning/PushError output. `Debug.LogException` uses the exception's own stack trace.
- Added `using System.Diagnostics;`.

Caller: `Console.cs` (Awake, `Main.UseLogCallback == true`) registers `LogCallback`, which mirrors Error/Exception/Assert
(and Warning when `CVars.n_httpDebug`) into the in-game console via `printI_base`. `printI` does not call back into
`Debug.Log`, so there is no recursion.

Status: **compile-checked only**. `dotnet build` reports `0 Error(s)` (ran inside `_tools/chroot_run.sh` with the workpc
sudo password). [PLAN](#plan-and-open-items-was-planmd) marker flipped to `[c]`. Not yet `[x]`: only a verification run the user requests turns `[c]` into
`[x]` (the in-game console should now show Unity `Debug.Log*`/exception lines).

#### Camera matrix/aspect setters (PLAN §B3)

`Camera.aspect`/`projectionMatrix`/`worldToCameraMatrix` setters now store custom values; getters return them when set
else compute from FOV/aspect/near/far or the transform. `ResetAspect`/`ResetProjectionMatrix`/`ResetWorldToCameraMatrix`
clear the custom value. Callers: `CameraListener.ResetAspect()`, `PlanarReflection` (sets both matrices), `WinterScript.aspect=1f`.
`dotnet build`: 0 Error(s). Marker `[c]`.

#### Screenshot path: `Texture2D.ReadPixels` + `Application.CaptureScreenshot` (PLAN §A)

`Texture2D.ReadPixels` now reads `RenderTexture.active`'s viewport texture (or the back buffer via ImageEffects.ScreenImage) into m_Image with Unity bottom-left origin, so `Utility.CaptureScreenshot()` (Main screenshot key) → ReadPixels → EncodeToPNG → file works. `Application.CaptureScreenshot(filename)` writes the back-buffer PNG to the path relative to the working dir.
`dotnet build`: 0 Error(s). Markers `[c]`.

#### `Texture3D` (PLAN §A)

Replaced the no-op stub in `Assets.cs` with a working implementation: constructor allocates a layer-major flat `Color[]` (width*height*depth), `SetPixels`/`GetPixels` copy that buffer, `depth` returns the depth, `Apply` is a no-op, and `width`/`height` override the base. The only game callers (`LocalDustParticlesParent.Built`/`GetTextures`) are dead code, and no generated shader uses sampler3D, so no ImageTexture3D binding is needed yet.
`dotnet build`: 0 Error(s). Marker `[c]`.

#### `Shader`/`Material` keywords (PLAN §A)

`Shader.EnableKeyword`/`DisableKeyword` now toggle a global keyword set; `Material.EnableKeyword`/`DisableKeyword` toggle a per-material set (shaderKeywords backed by a HashSet, copy ctor copies keywords, Changed raised on toggle). Callers: WaterBase, PlanarReflection, Displace. Variant generalisation deferred to water-shader porting (§B2).
`dotnet build`: 0 Error(s). Marker `[c]`.

#### Decals: script-built meshes bound to the scene (PLAN §C)

`Mesh` now mirrors Unity's immediate vertex/triangle edits: any geometry setter (or `Clear`/`SetTriangles`/`CombineMeshes`/
`RecalculateNormals`) raises `Mesh.Changed`, and `Mesh.UploadGodot()` rebuilds the Godot `ArrayMesh` from the CPU arrays with
the export's conversion (x mirrored, winding reversed, tangent w negated — a reflection flips the handedness). Meshes that
came from the AssetRipper glb keep `m_FromGlb` and are never rebuilt. `MeshFilter.sharedMesh` calls
`SceneVisuals.OnMeshAssigned`, which watches the mesh, uploads it and binds the renderer (creating the `MeshInstance3D`
under the object's node, as for the built-in-mesh case) — so the game's `DecalSystem` (bullet holes/blood: "Decal Blood",
"Decal Concrete", ... in `buildplayer-add`) and Edelweiss `Decals`/`DS_DecalsMeshRenderer` (14 serialized "Decals Mesh
Renderer" objects, meshes built in `ApplyToDecalsMeshRenderer`) now draw. `GameObject.AddComponent` also honours
`[RequireComponent]` (Unity adds the required components first), which the Edelweiss mesh renderers rely on.
`DS_SkinnedDecals`/`SkinnedDecals` is unused (0 in data), `DS_DecalProjector` (285) still needs the projector logic.
`dotnet build`: 0 Error(s). Marker `[c]` — bullet holes/blood not yet seen in a run.

#### `Camera.layerCullDistances` (PLAN §A)

`CameraListener` writes `graphics.SmallDistance` into two layers of each camera's array (21 `indoor_culling`, 24
`outdoor_culling`); `RenderLayers` now keeps renderers per Unity layer and applies a non-zero distance as Godot's
`GeometryInstance3D.VisibilityRangeEnd` (re-applied only when a camera or a distance changes; new renderers inherit the
current value). Unity measures the renderer's bounds, Godot the instance position — the only difference. 0 keeps Unity's
"far clip plane" meaning. `dotnet build`: 0 Error(s). Marker `[c]`.

#### `Caching.IsVersionCached` (PLAN §A)

`LocalContent.IsCached(url, version)` answers from the installed Cache: the bundle file starts with the 4-byte version the
game's own `StandaloneCacher` wrote, and Unity's "version 0 matches any cached copy" rule applies. Bundles only present as
a CDN mirror / converted map / prefab bundle are treated as the cache entry (that is what `WWW.LoadFromCacheOrDownload`
serves here). `Caching.spaceOccupied` = size of the Cache dir. Callers: Downloader (cache debug line), SplashController
(version banner), NetworkSettingsController (already-downloaded byte count). `dotnet build`: 0 Error(s). Marker `[c]`.

#### Legacy additive animation layers (PLAN §D)

`Animation.Apply` now separates `AnimationBlendMode.Additive` states: the normal weighted "which layer wins" pass ignores
them, and afterwards each additive state adds its sampled pose relative to its own first frame (`v(t) - v(0)`, rotations as
`inv(q0) * q(t)` slerped by the weight, applied after the blended local rotation). Callers: `AnimationsThird.SetOnceAdditive`
(`Pistol/AsRifle_*_Attack_Shot`, `*_Hit_Body` on layer 1). Evidence for the first-frame reference: in `data/unity/clips`,
`AsRifle_Stand_Hit_Body` frame 0 equals `AsRifle_Stand_Wait` frame 0 for the same bones (so raw addition would double the
pose). `Animation.SyncLayer` closed: 0 callers. `dotnet build`: 0 Error(s). Marker `[c]` — bot recoil not yet seen running.

#### `AudioReverbZone` (PLAN §F)

The loader mapped Unity class **164** (that is `AudioReverbFilter`) to `AudioReverbZone`, so the 14 zones in
`station`/`lighthouse`/`carpound`/`interchange` (class **167**) never loaded. `AudioReverbZone` now has Unity 4's fields
(preset, min/max distance, room/roomHF/roomLF, decayTime/decayHFRatio, reflections(+Delay), reverb(+Delay), hf/lfReference,
diffusion, density, roomRolloff) read from the JSON (the serialized values already are the preset's values), `AudioReverbFilter`
takes class 164, and `AudioBridge` keeps the zone list (ComponentHooks) with all players routed through a "Reverb" bus whose
`AudioEffectReverb` follows the strongest zone around the AudioListener (full inside minDistance, linear fade to maxDistance).
Mapping, **approximate** (Godot's reverb is not Unity's): wet = Unity `reverb` dB as a linear gain × zone mix, dry = 1,
predelay = `reverbDelay`, room_size = `decayTime`/4 s, damping = 1 - `decayHFRatio`; room/roomHF/reflections/diffusion/
density/hf/lf reference have no counterpart and are dropped. `dotnet build`: 0 Error(s). Marker `[c]` — not heard in a run.

#### Audio rolloff: Linear + Custom (PLAN §F)

273 AudioSources in the data use rolloffMode 0 (Logarithmic, 270), 2 (Custom, 2) and 1 (Linear, 1); only Logarithmic was
modelled before (Godot inverse distance with unit_size = minDistance), and Linear was mapped to "no attenuation" (wrong).
Now Linear (1 at minDistance → 0 at maxDistance) and Custom (`rolloffCustomCurve`, read by the loader with the existing
`Curve()` helper, evaluated at `distance/maxDistance`) are computed in `AudioBridge.SyncRolloff` each frame (these sources get
Godot attenuation disabled so it is not applied twice). Doppler parity still open. `dotnet build`: 0 Error(s). Marker `[~]`.

#### `AudioLowPassFilter` (PLAN §F)

The one game caller is `ClientNetPlayer.Contusion` (flashbang): it adds the filter to the camera that carries the
AudioListener and animates `cutoffFrequency` from 1000 Hz up past 22000 Hz, then disables it. Implemented as a single
`AudioEffectLowPassFilter` on the Master bus (its `CutoffHz` = the lowest enabled filter, effect enabled only while one is
enabled, so every source is muffled like Unity's listener filter). `lowpassResonaceQ` has no Godot counterpart; filters on
individual AudioSources are not modelled (no such caller). `dotnet build`: 0 Error(s). Marker `[c]`.

#### Shuriken `RenderMode.Mesh` (PLAN §C)

The 4 mesh-mode particle systems (falling leaves: `pPlane1` + `Leafs1`, on `construction` and `old_sawmill2`) were explicitly
skipped by `Draw`. They now bake the renderer's `m_Mesh` (read from the renderer JSON in the loader) per particle: position =
particle position, rotation = the particle's Z rotation (negated in Godot space, the x mirror flips it), scale = particle
size, per-vertex colour = particle colour; surface 0's verts/normals/uvs/indices, non-indexed meshes get a sequential index
buffer. Assumptions to check in a run: rotation axis Z, uniform scaling, surface 0 only, and that the leaf material is
double-sided (the mesh is a plane). `dotnet build`: 0 Error(s). Marker `[c]`.

#### `Network.SetSendingEnabled` / `SetReceivingEnabled` (PLAN §H)

Group flags (global per group, and per player+group) stored by `Network` and consulted by `NetworkView.RPC` before the
in-process loopback delivers; defaults are "enabled" like Unity. The loopback delivers each RPC once, so the local player is
both sender and receiver and both flags are checked (Unity checks sending on the sender's connection and receiving on the
receiver's). Callers: `eNetwork.SetSendingEnabled/SetReceivingEnabled` (level-load gating, called from `BaseRpcNetPlayer`).
`RPCMode` targeting and buffered RPCs are still not modelled. `dotnet build`: 0 Error(s). Marker `[c]`.

#### Shim stubs implemented + unused ones closed with evidence (PLAN §A/§B/§C/§D/§G)

Implemented: `RenderTexture.Release` (frees the backing SubViewport, `IsCreated()` false), `DiscardContents` (no-op: an RT
is rewritten every frame here), `SetGlobalShaderProperty` (Godot global shader parameter), `Cursor.SetCursor` (Godot custom
mouse cursor + hotspot), and `MonoBehaviour.useGUILayout` (GUIRoot skips the Layout event for that behaviour; `Main` sets it
false at startup).
Closed as unused, with the check: `Material.Lerp` (the 4 call sites are Mathf/Vector3/Quaternion lerps), `MaterialPropertyBlock`
(0 refs), `Mesh.Optimize`/`MarkDynamic` (hints only), `SkinnedMeshRenderer.BakeMesh` (0 callers), `AnimationCurve.SmoothTangents`
/`EnsureQuaternionContinuity` (0 callers), `Graphics.BlitMultiTap` (0), `LineRenderer`/`TrailRenderer` (0 components),
`LensFlare`/`FlareLayer` (0 flares), `GUITexture`/`GUIText` (0 components), `WheelCollider` (0), `ConstantForce` (0),
`Hidden/Internal-Halo` (0 halos), IMGUI window APIs `FocusWindow`/`BringWindowToFront/Back`/`UnfocusWindow`/`DragWindow`
(0 `GUI.Window` callers) plus `DrawCursor`/`ScrollTo`/`FlexibleSpace`/`QueryStateObject` (0), light probes (every scene's
`m_LightProbes` is null), Mecanim `Animator` (508 components, all `m_Controller` null), `Debug.DrawLine`/`Gizmos`/`Profiler`/
`Debug.Break` and `Application.ExternalCall/ExternalEval` (player-build no-ops), and the property batch (`hideFlags`,
`captureFramerate`, `haloStrength/flareStrength`, `maxQueuedFrames`, `sendRate`, `runInBackground`, `lightmapsMode`).
Still open from that batch: `Camera.renderingPath` (14 cameras Forward, 1 Deferred), `Camera.hdr` (16 on),
`Shader.maximumLOD`, `Terrain.materialTemplate`. `dotnet build`: 0 Error(s). Markers `[c]`/`[~]`.

#### `SendMessage` options (PLAN §A)

`GameObject.SendMessage/Upwards/BroadcastMessage` ignored the `SendMessageOptions` argument (always silent, `false`). Now the
option is passed through: 4 call sites exist (`Main.OnFocus/OnBlur` with DontRequireReceiver, `CameraAnimation` and
`ActivateTrigger.DoActivateTrigger` with RequireReceiver). `UnityRuntime.SendMessage` counts receivers, calls every
MonoBehaviour on the object (disabled ones included, as Unity does), starts coroutines returned by handlers, and logs
`SendMessage: object <name> doesn't have receiver for message "<method>"` when a RequireReceiver message has none; Upwards and
Broadcast walk ancestors/descendants and log once. The error wording is Unity's documented text — it is not present in the
installed client's binaries, so it could not be matched byte for byte. Inactive objects: still delivered to (docs' plain
reading); the client offers no evidence either way. `dotnet build`: 0 Error(s). Marker `[c]`.

#### `Network.CloseConnection` / `NetworkView.SetScope` (PLAN §H)

`CloseConnection` removes the target from `Network.connections` and fires Unity's callbacks: `OnPlayerDisconnected(target)` on
the server, `OnDisconnectedFromServer(Disconnected)` plus `peerType = Disconnected` when the target is the local player.
`SetScope(player, relevancy)` now stores the local player's relevance and `NetworkView.RPC` drops RPCs of a view scoped away
from the local player. Caveat recorded in PLAN: every caller iterates `Network.connections`, which the offline loopback never
populates, so both paths are usually not reached. Closed with reasoning: `SetLevelPrefix`, `RemoveRPCs`/`RemoveRPCsInGroup`/
`DestroyPlayerObjects` (no buffered RPC queue, live-view lookup), ping values (`[c]`). `dotnet build`: 0 Error(s).

#### `AudioClip.GetData` / `SetData` (PLAN §F)

`WinterScript.SoundInit` reads the PCM of the snow-step clips and of every surface's walk clips, lerps between them and writes
the result back into the walk clip (`AudioLerper`). Implemented: `GetData` decodes the clip once (Godot has no decode API, so
the samples are mixed out of `AudioStream.InstantiatePlayback()` + `MixAudio(1, 4096)`; an `AudioStreamWav` clip is read from
its `Data`) and caches interleaved floats with the clip's channel count/rate; `samples`/`channels`/`frequency` report the
decoded values. `SetData` writes into that buffer and rebuilds the clip as an `AudioStreamWav` (PCM16) so the next `Play()`
uses the edited samples; `AudioBridge.Play` sets its loop mode. If decoding yields nothing, `GetData` returns false and
`SetData` is a no-op, so the original walk sounds keep playing instead of going silent. `dotnet build`: 0 Error(s). Marker
`[c]` — whether Godot's playback mixing works outside an AudioServer player has to be confirmed by a run (snow map).

#### §B2 shader sweep (PLAN §B2)

`_tools/arb2gd.py`'s `shader_sources()` only scanned `AssetRipper_Export/{OriginalShaders,BuiltinShaders}`, `_maps/*` and
`_entities/*`, so the main export's `CWClient_Full/ExportedProject/Assets/Shader/` directory was never read (190 shader files,
2 of them not already covered): `Unlit/Texture` (1 material) and `p0/Unlit/Transparent` (1 material — the console/text shader,
`combine primary, texture alpha * primary alpha`). That root is added and both are generated as fixed-function passes
(`gen_ff`); `index.json` went from 155 to 157 Unity shaders and no other entry changed. Also recorded while checking: the 27
"no generated shader" custom shaders have **no compiled programs** anywhere in the export (their per-map copies are
`DummyShaderTextExporter` placeholders with only a Properties block), so that item is blocked on a re-rip; `Particles/Multiply
(Double)` has 0 materials (closed); terrain details are blocked (no detail layers/prototypes in the terrain JSON).
`dotnet build`: 0 Error(s). Marker `[c]`.

#### Shuriken billboards per rendering camera (PLAN §C)

Billboards were always oriented to `Camera.main`, so particles rendered by CW's overlay cameras (hands/weapon/optic layers)
were skewed. `Draw` now asks `CameraFor`: the first active camera without a `targetTexture` whose `cullingMask` contains the
particle system's layer, highest `depth` winning (i.e. the overlay camera when both see the layer), falling back to
`Camera.main`. Limitation: Unity draws a system once per camera and we keep one orientation per system. `dotnet build`:
0 Error(s). Marker `[c]`.

#### `Terrain.materialTemplate` (PLAN §A)

`Terrain.materialTemplate` was stored only. `AdditiveReplacer.ReplaceShaders` (one instance, `Snow.prefab`, TerrainMaterial =
`terrain_bump Snow.mat`) sets it at startup, so the snow terrain variant never used its material. The property now raises
`MaterialTemplateChanged` and `SceneVisuals.SetupTerrain` renders the terrain mesh with that material instead of the splat
shaders (re-binding on change and on lightmap changes); `GodotMaterial` is null-renderer-safe for that path. The terrain
heightmap Sobel normals are now a shared helper (`FixTerrainNormals`) applied to both paths, since the exported terrain mesh
has no normals. `dotnet build`: 0 Error(s). Marker `[c]`.

#### Shuriken collision module + sub-emitter check (PLAN §C)

2 of the 117 ParticleSystems enable `CollisionModule` (both `type: 1` = World; bounce 0, dampen 0, energyLossOnCollision 1,
particleRadius 0.01, `collidesWith` = everything). `PsConfig` reads the module and `StepSim` sweeps each particle's step as a
sphere against the physics world (`PhysicsBridge.CapsuleCast` with equal endpoints), places it at the contact point + normal ×
radius, applies `reflect(v,n)*(1-energyLoss)*(1-dampen)*(1+bounce)` and kills it below `minKillSpeed`; the tests are limited by
`QualitySettings.particleRaycastBudget` per frame (`s_RaycastsLeft`, reset in `TickAll`). Planes mode is not implemented (all
`plane0..5` references in the data are null). Unity's exact bounce/dampen/energy combination is not documented — this is the
plain physical reading, and with the data's values (0/0/1) the visible result is "particle stops at the surface".
Sub-emitters: 0 systems serialize one → closed. `dotnet build`: 0 Error(s). Markers `[c]`.

#### Unused-stub closures: `Graphics.SetRenderTarget`, `Font.RequestCharactersInTexture` (PLAN §B3/§G)

Both have 0 callers in `src/Game`+`src/Lib` (grep) → closed in PLAN. Recorded while checking: `Graphics.DrawMesh` (16 optic
prefabs, `OpticSight`) draws with `OpticCameraMask.mat` whose shader `Hidden/ScreenMask` has no compiled program in the export,
so the scope mask stays blocked on §B2; `Graphics.DrawMeshNow` needs `GL` immediate mode. Marker `[c]`.

#### `GL.Clear` / `GL.ClearWithSkybox` (PLAN §B3)

`GL.Clear(clearDepth, clearColor, color)` now clears the *active* render target: every RT in this port is one node of the
Blit chain, so `ImageEffects.ClearActive` consumes a chain node, paints it with a tiny solid-colour spatial shader and assigns
it as the target's texture — a later `Graphics.Blit` from that RenderTexture samples the cleared image (DoF34 clears its
bokeh temp targets this way). `clearDepth` is not modelled (the chain has no depth attachment; only GL immediate-mode draws
would need it) and `backgroundColor` is written as linear-independent RGBA (unshaded). `GL.ClearWithSkybox` stays a no-op with a
comment: the chain already contains the drawn skybox and no map uses SunShafts. `dotnet build`: 0 Error(s). Marker `[c]`.

#### `Camera.Render()` (PLAN §B3)

`Camera.Render()` was a no-op; the three callers (`PlanarReflection`, `WinterScript`'s snow-depth pass, `MipmapCheck`) expect
the target RenderTexture to be up to date immediately. `CameraBridge.RenderNow` now creates the camera's SubViewport (the
creation code was factored out of `SyncTargetCameras` into `EnsureTargetViewport`) and keeps it updating, so subsequent Blits
have a real texture. Limitation (documented in PLAN): Godot renders viewports during its frame pass, so the contents are one
frame behind Unity's synchronous render — a caller that Blits the texture in the same call sees the previous frame (the first
call sees it empty). Rendering to the screen out of band stays a no-op. `SetReplacementShader`/`RenderWithShader`/
`ResetReplacementShader` closed: 0 callers. `dotnet build`: 0 Error(s). Marker `[c]`.

#### Audio doppler (PLAN §F)

272 of the 273 AudioSources use `DopplerLevel` 1 (Unity's doppler on), one uses 0. `AudioBridge.Ensure`/`OneShot` created 3D
players with `DopplerTracking = Disabled`; they now use Godot's `IdleStep` (node-motion based) when `dopplerLevel > 0` and stay
disabled at 0. Limitation: Godot has no per-source doppler scale, so fractional `dopplerLevel` values are not applied (the game
only uses 0 and 1). `dotnet build`: 0 Error(s). Marker `[c]` — pitch shift not heard in a run.

#### Shuriken colour channels + `ParticleEmitter` closure (PLAN §C)

`PsColorRange.Eval` now spells out Unity 4's `minMaxState`: 0 = Color (the value lives in `maxColor`, `minColor` is white and
unused — checked against the packed `rgba` values of 115 systems), 1 = Gradient, 2 = TwoColors, 3 = TwoGradients, 4 =
RandomColor (was falling through to the flat colour, i.e. ignoring the per-particle random). `inheritVelocity` and
`moveWithTransform` turned out to be implemented already; stretched-billboard length and ClampVelocity dampen remain listed as
guesses (their serialized `m_LengthScale`/`m_VelocityScale` values look like misparsed floats, e.g. 127.67). `ParticleEmitter`
closed: 0 legacy emitters in the data, 0 references in the game code (adapters use Shuriken). `dotnet build`: 0 Error(s).
Markers `[c]`.

#### Asset unloading (PLAN §A)

`AssetBundle.Unload(bool)` was a no-op. `AssetBundle.Unload(true)` now releases the bundle's own assets (`m_Assets` +
`m_MainAsset`) whose Godot resources no live scene object references: `AssetLifetime.CollectLive()` walks renderers (materials
and every texture in their property block, `MeshFilter`/`SkinnedMeshRenderer` meshes), terrains (TerrainData, splat textures,
`materialTemplate`), AudioSources' clips and the lightmap list; released objects get their Godot resource dropped (mesh arrays
cleared, `Texture.m_Godot`/`Material.m_Godot` nulled, clip stream/PCM freed, `RenderTexture.Release`) and prefab GameObjects are
destroyed. `Resources.UnloadAsset(o)` releases one object. `Resources.UnloadUnusedAssets()` returns a completed AsyncOperation
and logs the live-asset count: Unity's criterion is a managed-heap reachability scan, which a shim cannot do, so nothing else is
freed (documented in PLAN as `[~]`). Called from `Downloader.Unload`/`Loader.Unload` on level change. `dotnet build`:
0 Error(s). Marker `[~]`.

#### `Projector` (PLAN §B3)

The loader had no `case Projector`, so all 19 projectors (all orthographic, all using the map's `square_shadow` material with
`Projector/Multiply`) were dead data. Now read (near/far clip, FOV, aspect, orthographic size, `ignoreLayers`, material) and
`SceneVisuals.SetupProjector` draws them: the frustum's 4 corner rays are cast from the near plane along the projector's
forward axis and the quad is fitted to the hits (retried each frame for up to 60 frames because physics is only ready after
the scene loads, then the far plane is used), UVs 0..1 like the projected cookie, the quad's layer = the projector's Unity
layer and the material is the generated `Projector/Multiply` pass (outputs black with the cookie's alpha, so `blend_mix`
darkens the ground like Unity's `Blend DstColor Zero`). Approximations: one flat quad per projector instead of projecting onto
the scene geometry, and `ignoreLayers` doubles as the raycast mask. `dotnet build`: 0 Error(s). Marker `[c]` — not seen in a run.

#### §B2 leftovers closed with data checks (PLAN §B2)

`Particles/VertexLit Blended` (0 materials — the particle shaders actually used are `Particles/Alpha Blended Grass Snow`,
`Particles/SuperAdditive`, `Particles/AdditiveSimple`), `Reflect-BumpSpecMask` (no material uses such a shader: every `_Cube`
material is a generated `p0/Reflective/...` variant — including the two spec-mask shaders — or one of the two built-in
`Reflective/...` shaders handled by the legacy cube branch), and Terrain `AddPass` (no terrain has more than 4 splats, so the
first pass covers them). Markers `[c]`.

#### `Rigidbody` on Godot physics (PLAN §E)

`Rigidbody` was a plain data holder (`velocity`/`angularVelocity` were C# properties, `AddForce` just added to them), so nothing
a rigidbody did reached the physics world. Now `PhysicsBridge` creates one `Godot.RigidBody3D` per Unity `Rigidbody`
(`EnsureBody`, top-level, at the GameObject's transform), every collider of that GameObject attaches its `CollisionShape3D` to
it (instead of making a `StaticBody3D`), and Unity's fields drive the body: `mass`, `drag`→`LinearDamp`, `angularDrag`→
`AngularDamp`, `useGravity`→`GravityScale`, `isKinematic`→`Freeze`+`FreezeMode.Kinematic`, `constraints`/`freezeRotation`→
`AxisLock*`, `collisionDetectionMode`→`ContinuousCd`, `centerOfMass`→`CenterOfMass` (custom mode), layer/mask from the
GameObject. `velocity`/`angularVelocity` get/set the body, `AddForce`/`AddForceAtPosition`/`AddTorque`/`AddExplosionForce` use
`ApplyCentralForce`/`ApplyImpulse`/`ApplyForce`/`ApplyTorque` with Unity's `ForceMode` mapping (Acceleration = force × mass),
`Sleep`/`WakeUp`/`IsSleeping` use `Sleeping`, `GetPointVelocity` now includes `ω × r`. After each frame `SyncAll` pushes
kinematic/frozen bodies from the transform and `SyncRigidbodies` reads simulated transforms back (colliders owned by a
simulated body are skipped by `SyncTransform`). Joints and `PhysicMaterial` are still open. `dotnet build`: 0 Error(s).
Marker `[c]` — ragdolls need a run.

#### Joints (PLAN §E)

`CharacterJoint`/`HingeJoint`/`FixedJoint`/`SpringJoint` were empty classes. The loader now reads the joint fields
(`m_ConnectedBody` → Rigidbody, `m_Anchor`, `m_Axis`, `m_EnableCollision`, break force/torque — the latter two are not
modelled) and `CharacterJoint`'s `m_SwingAxis`, `m_LowTwistLimit`/`m_HighTwistLimit`, `m_Swing1Limit`/`m_Swing2Limit` (220
joints in the data). `PhysicsBridge.SyncJoints` (called from `SyncAll`) creates the Godot joint once both rigid bodies exist,
at this joint's anchor with its rotation, and connects `NodeA` = connected body (empty = world), `NodeB` = own body:
`CharacterJoint` → `ConeTwistJoint3D` with `SwingSpan` = the tighter swing limit and `TwistSpan` = high − low (Godot's cone has
one swing axis where Unity has two — approximation), `HingeJoint` → `HingeJoint3D` with limits and motor, `FixedJoint` → a
zero-span `ConeTwistJoint3D`; `SpringJoint` is skipped (no Godot 3D spring joint). `ExcludeNodesFromCollision =
!enableCollision`. `dotnet build`: 0 Error(s). Marker `[c]` — ragdolls (AnimationsThird.Ragdoll) need a run.

#### `PhysicMaterial` (PLAN §E)

The assets were loaded (`dynamicFriction`, `staticFriction`, `bounciness`) but never reached the physics world. `PhysicMaterial`
now also reads `frictionCombine`/`bounceCombine` (the 4-value Unity enum), and `PhysicsBridge.ApplyPhysicMaterial` sets a shared
Godot `PhysicsMaterial` (`Friction` = dynamic friction, `Bounce` = bounciness) on every collider's body (static bodies and
rigidbodies). Limits documented in PLAN: Godot has a single friction value (no static/dynamic split) and no per-material combine
rule, so Unity's `Maximum`/`Average`/`Multiply`/`Minimum` modes are left to Godot's own combining. `dotnet build`:
0 Error(s). Marker `[c]`.

#### Team maps in the test harness (PLAN §I)

`_tools/run_match.sh` never picked a team, so team maps stopped at the team-select window (the "terminal did not start" report).
It now appends a click on AUTOSELECT when `CW_TEAM=1` or `CW_MAP` is in `CW_TEAMAPS` (default: interchange, old_sawmill, bridge,
interchange_dm, old_sawmill2). Position: `SpectactorGUI.TeamChooseWindow` draws it with `gui.Button(new Vector2(158, 370))` and
the 64 px button texture, so the centre is (190, 402) at the 1366x768 reference (the script's `CW_RES=1024` shift applies).
Checked with `bash -n` and by inspecting the expanded command line; not run (no xyvfb/godot outside the chroot).

#### Substance `ProceduralMaterial` (PLAN §B2)

The loader had no mapping for Unity class 185/186, so the two `crackle_paint2_*` materials on map `base` never loaded. Class 185
now loads as a normal `Material` (it has `m_Shader` — builtin `Bumped Specular`, fileID 4 — and the usual saved properties) and
class 186 (`ProceduralTexture`) as an empty `Texture2D` with its texture settings, with a one-time warning. The Substance output
itself is not reconstructable: both exported `ProceduralTexture` assets have an empty `m_BakedData` (width/height 0), and there
is no runtime Substance engine, so the crackle pattern is missing from the material (documented in PLAN). `dotnet build`:
0 Error(s). Marker `[c]`.

#### `Animation.playAutomatically` / bay7 crane (PLAN §D)

The bay7 crane (`cran_anim` → `Bone01/Bone02/Bone03/Bone04`) has an `Animation` with one clip (`AnimationClip/Take 001.anim`,
`m_PlayAutomatically: 1`, clip wrapMode Loop) and no game script drives it, so the clip must start by itself. The shim read
`playAutomatically` but never used it. `Animation.TickAll` now calls `Play()` (default clip) once per Animation when
`playAutomatically` is set and nothing is playing. `dotnet build`: 0 Error(s). Marker `[c]` — the crane's motion needs a run.

#### Soft shadows (PLAN §B1)

QualitySettings: levels 0-4 are `shadows: 1` (hard only), level 5 is `shadows: 2` (hard and soft), so soft shadows matter only
when the user picks the top quality level. Unity blurs the directional shadow map with `Hidden/Shadow-ScreenBlur` (4
neighbours) and the light pass samples the blurred map; here `cw_dir_shadow` in `unity_deferred_common.gdshaderinc` gained
`cw_shadow_tap()` and, when the new global `cw_shadow_soft` is 1, averages the centre tap with the 4 neighbour taps at
`cw_shadow_texel` (1/map size). `ShadowBridge.Sync` sets both globals from `QualitySettings.shadows == 2` and the cascade
resolution. Same kernel, applied at sampling time instead of in a separate pass (documented in PLAN). `dotnet build`:
0 Error(s). Marker `[c]` — the softer edge needs a run at the top quality level.

#### Batch of 20 PLAN items (2026-11-27) — 1: `Camera.hdr`

`Camera.hdr` (16 cameras in the data) is now applied: the camera stack's `Screen` viewport, an hdr camera's `targetTexture`
viewport and the overlay viewports use Godot's HDR viewport (`UseHdr2D`), and the Blit chain keeps HDR while reading an HDR
source or writing a RenderTexture with an HDR format (`ARGBHalf`/`DefaultHDR`/`RFloat`/`RHalf`), dropping to LDR at the first
LDR target — Unity's camera target is ARGBHalf with hdr on. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 2: `Time.captureFramerate`

`Time.Advance` now uses `deltaTime = 1 / captureFramerate` when `captureFramerate > 0` (Unity's rule) instead of the real
frame delta; the game sets it to 0, so normal play is unchanged. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 3: `GL` immediate mode + `Graphics.DrawMeshNow`

`GL` keeps Unity's projection/modelview pair (Push/Pop for both, LoadOrtho = glOrtho(0,1,0,1,-1,100), LoadIdentity,
LoadPixelMatrix, LoadProjectionMatrix, MultMatrix), a primitive list (QUADS/TRIANGLES/TRIANGLE_STRIP with per-vertex texcoord
unit 0/1 and colour) and `Material.SetPass` now records the material/pass. `GL.End` hands the primitives to
`ImageEffects.GLDraw`, which adds one node to the Blit chain: a 2D mesh whose vertices are the primitives at their pixel
positions (projection + modelview applied), with the corner id in its UV so the generated Blit pass reads that corner's Unity
position/texcoords/colour from the new `cw_gl_*` uniforms in `unity_blit_common.gdshaderinc`. `Graphics.DrawMeshNow` feeds the
mesh's triangles through the same path (DoF34 bokeh quads: clip-space vertices after `GL.LoadIdentity`).
Limits: LINES are ignored; a pass without a generated Blit program logs once and is skipped (the fog/highlight shaders are
still in that state, PLAN §B2). `Graphics.DrawMesh` is closed as blocked by `Hidden/ScreenMask` having no compiled program.
`dotnet build`: 0 Error(s). Markers `[c]`; no run.

#### 4: `StaticBatchingUtility.Combine`

Runtime static batching: the meshes of the given objects are combined per material with `Mesh.CombineMeshes` (root-local
space, world transforms applied), one `MeshRenderer` per material is created under the root (material, shadows, lightmap
index/tiling copied) and the originals are disabled. The combined mesh is a script-built mesh, so `SceneVisuals.OnMeshAssigned`
uploads it and binds the renderer. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 5: Specular on the LIGHTMAP_OFF path

`unity_legacy.gdshaderinc` now adds the forward specular of the compiled LIGHTMAP_OFF ARBfp programs: built-in
`Normal-BumpSpec` gives `tex.a * pow(max(0,N·H), 128*_Shininess)`; CW's p0 `*Specular` multiplies by `_SpecPower`
(exponent `_SpecPower*_Shininess*128`) and by its fresnel `f*_SpecVals.y+_SpecVals.x`; the highlight is
`_SpecColor * lightColor * spec * 2` (H = normalize(L + V) in tangent space, one term per realtime directional light).
`SceneVisuals` passes `_SpecColor`/`_Shininess`/`_SpecPower` for non-lightmapped `*Specular` materials. `dotnet build`:
0 Error(s). Marker `[c]` — highlight parity needs a run.

#### 6: `_CameraDepthNormalsTexture`

`DepthBridge` gained a second pass (only when `Camera.depthTextureMode` has `DepthNormals`) that writes Unity's encoding, from
the compiled `Hidden/Camera-DepthNormalTexture` fragment program: RG = `n.xy/(1+n.z)*0.28126231+0.5` (view-space normal;
Godot exposes no normal buffer, so it is reconstructed from the depth texture's position derivatives, oriented to the camera),
BA = `EncodeFloatRG(-z_eye / far)` (Unity's fragment stores the linear01 depth, not the raw window depth; `_ProjectionParams.w =
1/far`). `ImageEffects.DepthTexFor` picks this texture for any property whose name contains "Normals", the 24-bit depth
otherwise. The effects that ask for it (CustomGlobalFog, SSAOEffect) still have no compiled shader (PLAN §B2), so this is
API completeness. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 7: `Shader.maximumLOD` / SubShader LOD

`_tools/arb2gd.py` now records the LOD of the SubShader each generated shader comes from (`lod_of`, written as `"lod"` in
`index.json`; regenerated: 327 shaders, the 3 known blend failures unchanged). `GeneratedShaders.LodExceeded` combines
`Shader.maximumLOD`, `Shader.globalMaximumLOD` and `QualitySettings.maximumLODLevel` (0 = no limit) and `SceneVisuals`
hides a renderer whose only generated SubShader is above the limit. All quality levels are 0 today and the only game caller
(`WaterBase` 201/301/501) targets the water shader, which has no generated program, so nothing changes yet; selecting a
lower-LOD SubShader (none of the shaders in use has one) is not generated. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 8: `Camera.renderingPath`

`Camera.actualRenderingPath` resolves `UsePlayerSettings` to `PlayerRenderingPath` (Deferred Lighting, the Player Setting in
PROGRESS §3). From the converted scenes only water helper cameras are explicitly Forward (depth 0, overpass/lake/bridge/add,
plus one Deferred camera in `add`); every camera that draws the visible scene serializes `-1`, so the deferred emulation is
already what the original uses. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 9: ForwardAdd pixel lights

`unity_legacy.gdshaderinc` (non-lightmapped objects: weapons, hands, props) now adds every non-directional light of the
shim's light table — point/spot with `_LightTextureB0` attenuation and the spot cookie, culling mask vs the renderer's layer,
`color*intensity*2 * max(0,N.L)` and the same Blinn-Phong highlight as the directional path — limited to
`QualitySettings.pixelLightCount` (`cw_pixel_light_count`, set by `LightBridge`). Light importance ordering is the table's
(not Unity's), documented in PLAN. `dotnet build`: 0 Error(s). Marker `[c]` — muzzle/explosion lighting needs a run.

#### 10: per-source `AudioLowPassFilter`

A filter on a GameObject that also has an `AudioSource` now filters only that source: `AudioBridge` creates a bus per source
(`cw_lpN`, sent to Reverb/Master) with one `AudioEffectLowPassFilter`, keeps its cutoff at the minimum of the object's
filters, moves the source's player onto it (also when the filter is added after the player exists) and opens it to 22 kHz when
the filter is removed/disabled. Filters elsewhere (the camera with the AudioListener) keep the Master-bus path.
`dotnet build`: 0 Error(s). Marker `[c]`.

#### 11: `Application.runInBackground`

`CWBoot._Process` now returns while the window is unfocused and `Application.runInBackground` is false (Unity stops updating
and rendering then); focus notifications 1004/1005 track the state. `QualitySettings.maxQueuedFrames` stays a stored value
(Godot has no frames-in-flight setting; latency only) and is documented as closed. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 12: MSAA and LOD quality settings

`QualitySettings.antiAliasing` (2/4/8) is applied as the MSAA of the camera stack, target-texture and overlay viewports;
`lodBias` multiplies the LODGroup's screen-relative height and `maximumLODLevel` starts the LOD scan at that level (0 = no
limit, so no change with the current quality levels). `dotnet build`: 0 Error(s). Marker `[c]`.

#### 13: MasterServer / HttpMasterServer offline

The game's `HttpMasterServer` host-list requests (`?action=gethosts`, `ms/?action=list`) are answered from the local data
server with `{"updated":true,"hosts":[]}` (the version check for the standalone realm needs `updated`), so
`Peer.GamesListLoaded` becomes true instead of the browser waiting for an unreachable master server. Unity's own
`MasterServer` API stays empty (no caller in the game). `dotnet build`: 0 Error(s). Marker `[c]`.

#### 14/15: spot and point realtime shadows

`ShadowBridge` now renders Unity's `SHADOWS_DEPTH`/`SHADOWS_CUBE` data: up to four shadow-casting spot lights get one
perspective map each (camera at the light, fov = spotAngle, far = the largest spot range) packed in a 2x2 atlas, and the
brightest shadow-casting point light gets six 90-degree faces packed in a 3x2 atlas, so each family needs one sampler.
Casters carry render bits 12/13 (`RenderLayers`; dynamic Unity layer bits are now 0..11) and write linear light-space
depth / scale 24-bit packed (`CW_SHADOW_CASTER`); transparent shaders discard in those passes. The light pre-pass samples the
spot map in the same light space as the cookie (`cw_spot_shadow`, atlas cell from the light row's new `t3.w` slot) and the
point map through per-face Unity-world->clip matrices (`cw_point_shadow`), with `shadowBias / scale`. Limits: 4 spots, 1 point
light, map sizes 1024/512 (Unity's own resolution rule not modelled). `dotnet build`: 0 Error(s). Markers `[c]` — needs a run
(bay7 spotlights) to judge.

#### 16-20: shadow caster set, GL, batching, specular (already logged above)

(The earlier entries 3-5 cover `GL` immediate mode + `DrawMeshNow`, `StaticBatchingUtility.Combine` and the specular path.)
The shadow-caster depth extent now also includes every enabled `castShadows` renderer the light reaches, whether or not the
camera sees it, plus the terrain's world AABB (Unity's collector, FUN_004bd460); the traced 240 vs 294 difference is not
re-measured. `dotnet build`: 0 Error(s). Marker `[c]`.

#### Batch 2 of PLAN items (2026-11-27) — 1-5: offline server-decided actions

`WebArchive.LocalDataServer` now answers the write actions that were never recorded: `skillUnlock`/`skillRent`
(`{"result":0,"new_cr","new_sp","new_gp"}` from the live profile, then the profile is stored after the client's next save
tick), `reset_skills`/`reset_skillscr` (clears the client's `skillsInfos[*].Unlocked`/`rentEnd`, answers user_id + currencies,
stores), `premiumWeaponUnlock` (`{"result":0}` → the game's normal CR unlock branch, since the GP rent end/newGP are server
decisions), `spinRoulette` (`{"index":"cr0"}` — the game's own first CR prize slot, `amountCR[0] * level`) and
`adm.php?q=customization/player/main_load` (empty `mod_info`/`weapon_info` with `data:{}`, `load`, `load_suits`,
`rarity_colors` containers of the exact shape the handlers read; the mod storages then hold no entries). `dotnet build`:
0 Error(s). Markers `[c]`.

#### 6: the "27 missing" shader programs were in the raw bundles

`arb2gd.py:shader_sources()` now also reads the AssetBundle dumps (`*.bytes` under `_maps/*/glb/Assets`,
`_entities/*/glb/Assets`, `AssetRipper_Export/PrimaryContent_Bundles/Assets`) and prefers a copy with `SubProgram` over the
per-map/per-entity `DummyShaderTextExporter` placeholder. Regenerated: **190 Unity shaders / 388 generated** (was 157), the
24 available of the 27: optics (`Custom/OpticGlass`, `... sm2`, `CW FX/Collimator`, `CW FX/OpticSightW`, `p0/Optic`,
`Hidden/ScreenMask`), map `p0/*` detailed/cutout/fresnel/mask, tree/foliage, `EFT/Glass`, `EFT/BumpedGlass`,
`Terrain/Bumped Specular`, `Nature/Terrain/Bumped Specular` and the `Global Fog/*` object shaders. `Blend Zero Zero` now maps
to `blend_disabled` with a forced zero output (the mask passes). Only `FX/SimpleWater4` (WATER keyword variants only) and
`Nature/Tree Creator Bark` (only Bark Optimized exists) remain. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 7: ARB address register (GlobalFog)

The transpiler now handles `ADDRESS A0; ARL A0.x, src;` and relative constant access `c[A0.x + N]`: the address is an int
(`a_A0 = int(floor(src.x))`), `c[A0.x + N]` into a matrix uniform becomes `row(mat, a_A0)` (GlobalFog's
`_FrustumCornersWS` row lookup), otherwise a 4-way `cw_csel`. `Hidden/GlobalFog` and the fog object shaders generate now.
`dotnet build` is unaffected (Python); the generated shaders are not runtime-verified. Marker `[c]`.

#### 8: `Graphics.DrawMesh` (world-space) + `SetRenderTarget`

`Graphics.DrawMesh` keeps one `MeshInstance3D` per (mesh, material, camera, submesh), rebuilt from the generated translation
of the material's Unity shader, positioned from the Unity matrix, on the mapped render layer, inside the camera's own
SubViewport when it has a targetTexture, and hidden when the call is not repeated in the current frame. `SetRenderTarget`
sets `RenderTexture.active`. Limitation: the optic scope mask uses a clip-space pass-through vertex program
(`MOV result.position, vertex.position`), which the generator does not write into Godot's `POSITION` — the mask quad is
not placed correctly yet. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 9: global shader properties

`Shader.SetGlobal*` values were stored and never read. `GeneratedShaders` now falls back to the global for any property the
material does not set (texture/cube, float, vector, matrix). Used by the game for `_Snow`/`_SnowFalling`, the terrain
`_BumpMap0..3`/`_Tile*`/`_Terrain` and `_WeaponScale`. `dotnet build`: 0 Error(s). Marker `[c]`.

#### 10: shaders with ForwardBase but no PrePassBase

These are forward-rendered even in deferred (transparent objects). `arb2gd.py` routes them to `gen_forward`; `Global
Fog/Transparent Diffuse` now generates (the other two fog object shaders already did). `dotnet build`: 0 Error(s). Marker `[c]`.

#### 11: `Time.captureFramerate` pacing, `Screen.sleepTimeout`

`captureFramerate` now also sets `Engine.MaxFps` (Unity paces rendering at that rate); `Screen.sleepTimeout` maps
`SleepTimeout.NeverSleep` to Godot's keep-screen-on. `dotnet build`: 0 Error(s). Markers `[c]`.

#### 12: terrain detail database — evidence corrected

Some terrains *do* have 1-3 `m_DetailPrototypes` (old_sawmill, training, swamp, evac, lighthouse, interchange, crossroad,
terminal, terminal2, New Terrain*), so the earlier "empty prototypes" note was wrong. Every `m_Patches` entry in the YAML has
denormal float bounds (`2.29e-39`) and empty `layerIndices`/`numberOfObjects`: AssetRipper's YAML export mangles Unity 4's
packed DetailPatch, so the layer/density data a renderer needs is gone. Blocked on an AssetRipper fix/re-rip; documented in
PLAN.

#### Batch 3 (40-item goal) — render callbacks, Camera.current

`OnPreCull`, `OnPreRender`, `OnWillRenderObject` and `OnPostRender` were never sent (the player loop had no render callbacks).
`CameraBridge` now calls them for the camera stack: the camera GameObject's scripts get PreCull/PreRender before the camera
setup and PostRender after the stack is submitted; `OnWillRenderObject` goes to every enabled script whose GameObject has an
enabled renderer in the camera's culling mask (list refreshed every 30 frames). `Camera.current` is set only during those
calls (Unity semantics, null elsewhere). `Camera.Render()` also poses the helper camera's target viewport now, so
`PlanarReflection` gets a correctly oriented reflection for the next frame. `dotnet build`: 0 Error(s). Marker `[c]`.

#### Batch 3 — water: spatial GLSL path, LODs, keyword variants, GrabPass

The water shader only exists with `!!GLSL` subprograms. `arb2gd.py` gained `gen_glsl_spatial`: uniforms become Godot uniforms
(defaults from the Properties block), engine names map to the include's locals (`u_vpos`, `U_O2W`, `U_MVP`, `U_CAMPOS`,
`U_TIME`, `U_SCALE`, `U_ZBUF`, new `cw_screen_params`), `gl_Position` becomes `POSITION` (Unity clip space, correct for the
opengl3 renderer), `texture2D`/`texture2DProj` become `cw_tex2d`/`texture` (depth and screen textures use their hints, no
uuv flip), and GrabPass `_RefractionTex`/`_GrabTexture` are bound as Godot's screen texture. `gen_water` emits every
SubShader LOD (500/300) x the 8 WATER_REFLECTIVE|SIMPLE / WATER_EDGEBLEND / WATER_VERTEX_DISPLACEMENT variants (16 shaders);
`GeneratedShaders` picks one from `Shader.maximumLOD` (501/301/201 -> 500/300) and the global WATER_* keywords. Regenerated:
404 shaders, 191 Unity shaders, 3 known failures. Not seen running; LOD 200 (ARB-only) is not generated. Marker `[c]`.

#### Batch 3 — clip-space vertex programs (scope mask)

The generator now detects a vertex program that writes `result.position` straight from `vertex.position` (screen masks) and
emits `POSITION = a_pos;`, so Godot uses the clip-space position instead of its own MVP. `Hidden/ScreenMask` gets it;
`Graphics.DrawMesh` no longer places a per-camera draw in the world before that camera's target viewport exists (it would
have covered the screen once). The scope mask is expected to render now (not seen running). `dotnet build`: 0 Error(s).
Marker `[c]`.

#### Batch 3 — unrecorded rating tables

`getrating`/`getSeasonRating`/`getClanRating` requests with no recorded response are answered locally as
`{"result":0,"data":[]}` (recorded ones still win), so the rating tab finishes instead of showing the data error dialog.
`dotnet build`: 0 Error(s). Marker `[c]`.

#### Batch 4 (40-item goal) — light cookies, pause, misc shim

- **Light cookies**: 34 spot lights carry one of 9 cookies; `LightBridge` packs them into a 4x4 128 px atlas (default Unity
  cookie in cell 0) and stores each light's atlas rect in a new light-row texel 4; the spot cookie lookup in
  `unity_deferred_common.gdshaderinc` maps the cookie uv through it.
- **`AudioListener.pause`**: was a stored no-op (the game pauses audio from the menu/loading). The audio bridge tracks its
  players and pauses/resumes them; user-paused sources stay paused; new players start paused while the listener is paused.
- **`SkinnedMeshRenderer.bounds`** now comes from `localBounds` through the transform (Godot's AABB of a skinned mesh does not
  follow the bones).
- **`Time.unscaledTime` / `fixedUnscaledTime` / `fixedUnscaledDeltaTime`** added and advanced by the loop.
- **`Shader.Find`** returns one cached shader per name (Unity asset identity: reference comparisons and maximumLOD see one
  object).
- **Local answers for state-free server writes**: `customization/player/save`, `save_suits/*`, `set_*`, `camo/*`,
  `mod/buy/*`, `suspecter/report`, `ladder/skill/*` -> `{"result":0}`; `vote` -> result 0 + votes+1/current repa;
  `wl_list` -> empty list; `wl_add`/`wl_remove`/`ban` -> result 0. `dotnet build`: 0 Error(s). Markers `[c]`.

#### Batch 5 (40-item goal) — loader fields, light types, per-light shadow bias

- **Camera fields**: `m_HDR` and `m_RenderingPath` were never read by the loader's Camera case (the earlier hdr/renderingPath
  work had nothing to act on). Both are loaded now; the 16 hdr cameras and the explicit paths reach the camera bridge.
- **Light fields**: `m_Cookie` (34 spot lights, 9 distinct textures), `m_RenderMode`, `m_Flare`, `m_AreaSize`,
  `m_CookieSize` are loaded. The cookie atlas from the previous batch now has data.
- **Light types**: area lights (6 in the data) fell through to the point-light math in the light pre-pass and ForwardAdd;
  Unity 4 area lights are baked-only, so they are skipped. Baked lights (`m_Lightmapping == 2`) no longer light
  non-lightmapped dynamic objects (only lightmapped surfaces, where the shader already skipped them).
- **SkinnedMeshRenderer**: `m_AABB` -> `localBounds` (used by the new bounds path) and `m_Quality` -> `quality`.
  **Rigidbody**: `m_CollisionDetection` -> `collisionDetectionMode`.
- **WindZone** (6 components) was an unmapped built-in class and was dropped by the loader; the component is implemented
  (fields read) and mapped. Tree sway still comes from the game's `TreeShake` global `_Wind`, which the new
  `Shader.SetGlobal*` fallback feeds into the generated Tree Creator shaders (`v_Wind`).
- **Spot/point shadows**: per-light `shadowBias` and `shadowStrength` from the light table's texel 5 replace the single
  global bias, so each spot/point shadow attenuates with its own strength. `dotnet build`: 0 Error(s). Markers `[c]`.

#### Last 10 items — water LOD 200, mips tool, detail prototypes, test switches

- **Water LOD 200**: its SubShader has one unkeyworded ARB program pair; `gen_water` falls back to the ARB path for the eight
  keyword combinations, so water now generates at all three LODs (24 variants, 412 generated shaders).
- **`GL.SetRevertBackfacing`**: closed by analysis. `PlanarReflection` flips winding in Unity because it sets a mirrored
  `worldToCameraMatrix`; our `CameraBridge.Pose` poses the camera from `transform` only (the script also sets the mirrored
  position/rotation), so winding stays correct — recorded no-op. Oblique near-plane projection is not modelled.
- **Stored mip levels**: `_tools/export_mips.py` extracts them from a Texture2D's `_typelessdata` (ARGB32/BGRA bottom-up,
  order verified against the canonical PNG) and writes `<stem>.mip<N>.png` for `UnityLoader.UnityMipChain`. The 23 textures
  exported in `data/unity` are the embedded TerrainData control maps (no `res://` file), so the tool reports 0 exported until
  the texture assets are re-exported; then it applies automatically.
- **Terrain details**: `m_DetailPrototypes` are parsed now (`TerrainData.detailPrototypes`: texture, sizes, colours, noise,
  bend, render mode) — only the packed patch arrays remain unusable (AssetRipper YAML).
- **Team modes / n_maxMatches / map retests**: no code gap found in the server path (`RoundEnd`/`MatchEnd`/`ChooseTeamFromServer`
  all use the loopback RPCs); added `--cw-maxmatches N` and `--cw-matchtime S` dev switches (plus `CW_MAXMATCHES`/`CW_MATCHTIME`
  in `run_match.sh`) so a run can reach the match-run-out quit path and force round ends on team maps (`CW_TEAM`).
- **Bots**: documented — `BotNetPlayer.LateUpdate` feeds `PlayerInput.Current.Save()`, i.e. the dev bots mirror the local
  player's input; standing still with no input is the original behaviour.
- **Terrain Sobel**: development self-check in `SceneVisuals` compares the Sobel normal with central differences of the
  heightmap (sign/scale) and logs the max angle once; parity with the original still needs a capture.
- **Grenades/launchers**: no shim gap (`ServerEntity` uses `rigidbody.velocity` + a timer).
- Remaining run-only: person playing, all 25 maps/weapons, visual bugs, pixel comparison, team-map retest. `dotnet build`:
  0 Error(s). Markers `[c]`/`[~]` as above.

#### Verification run 2026-11-27 (bay7, via chroot_run.sh)
First run of the `[c]` batch: bay7 never started (stuck after host) and rendered white. Fixed, re-run reaches MATCH START, joins, renders (screenshot checked), 0 game exceptions:
- `project.godot`: 18 global uniforms used by shaders were never registered (`cw_pixel_light_count`, spot/point shadow, `cw_shadow_soft/texel`, `cw_screen_params`) → 637k errors/run and broken materials. Registered.
- `unity_blit_common.gdshaderinc`: `cw_gl_sel` read `UV` outside `fragment()` (compile error → every blit white); UV now passed in.
- `WebArchive`: local `main_load` stub overrode the 11 recorded answers (empty `load_suits` → `LoadProfile` KeyNotFound); recording now wins, stub only as fallback.
- `ShurikenParticles`: `collidesWith.m_Bits` is unsigned (4294967295) → GetInt32 FormatException; read as uint. `Mesh.UploadGodot`: tangents now a flat float[] (Godot rejected Vector4[]; DecalSystem meshes failed).
- Left as original behaviour: `StandaloneKeepaliveRequest` casts recorded `"data":1` to bool (InvalidCast; same in Unity Mono).
- Blit shaders: a compile test of all 115 `shaders/gen/blit` (`tmp/v/t/allblit.gd` style: load + uniform list) found 30 failing.
  `arb2gd.py` gen_blit: varyings are now written through locals and copied once (Godot rejects `a_tc0.y = (vec4(dot(..))).y`
  in vertex()); gen_blit_glsl: varyings keep their GLSL type (FXAA 2/3, DoF34 declared `vec2`). Blit include: `U_TIME`
  and `U_CAMPOS` (= `cw_blit_campos`, the OnRenderImage camera's Unity position, set per pass in `ImageEffects.Draw`) in the
  fragment stage too. Now 107/115 compile; the 8 left (Camera-DepthTexture/DepthNormalTexture p2/p3, Tree *Rendertex*) are
  object-space replacement shaders with no Blit caller (need U_O2W/U_W2O; not used).
- Static batching (interchange + 11 maps with `CustomStaticBatching`): glb meshes only had Unity-space vertices/triangles, so
  `CombineMeshes` built batches with no normals/uv (large white untextured surfaces on interchange). `Mesh.LoadGlbAttributes`
  reads normals/tangents/uv/uv2/colours back from the Godot surfaces on first use (inverse of UploadGodot); `CombineMeshes`
  now carries tangents and colours and pads attributes a source lacks (Unity keeps the attribute if any source has it).
- `run_match.sh`: AUTOSELECT is inside a screen-centred group: on-screen centre (585,551) at 1366x768, not (190,402);
  clicked at Join+16/30/45/60 (interchange shows the team window ~40 s after Join). `CWBoot.Dump` no longer calls the
  editor-only `GlobalShaderParameterGet`.
- `StaticBatchingUtility.Combine`: batches were per material only and took the first source's lightmap → interchange's
  static batches all rendered unlightmapped (dump: lmIdx=255 everywhere; the scene has 600+ renderers on lightmaps 0-3).
  Now split per (material, lightmapIndex), each source's `lightmapTilingOffset` baked into its uv2 (uv when no uv2), batch
  tiling (1,1,0,0).
- Mesh UV convention: `Mesh.uv/uv2` are Unity's (v up); Godot surfaces hold (u, 1-v) like the glb export (shaders do
  `1.0 - UV.y`). `UploadGodot` uploaded runtime-mesh UVs unflipped (decals, batches were v-flipped); now converts both ways.
- Team maps re-tested (PLAN I): interchange, old_sawmill and bridge all reach MATCH START after AUTOSELECT. bridge renders
  correctly (screenshot). old_sawmill: local player ends at y=-54.6 under the terrain (under investigation). `arb2gd.py`
  gen_glsl: declares `varying vec3 u_wpos` (FX/SimpleWater4 GLSL variants failed to compile on bridge).
- Port launched in a window on the user's desktop at the user's request (DISPLAY=:0 via the abstract X socket + copied
  Xauthority, GPU radeonsi); no audio (the chroot has no ALSA/Pulse access).
- Terrain transform: Unity terrains use only the GameObject position (rotation/scale ignored, render and TerrainCollider).
  old_sawmill's Terrain object is rotated 5.35 deg about x; the port rotated both mesh (child of the node) and collider.
  Mesh now TopLevel at the position only; `PhysicsBridge.SyncTransform` gives TerrainCollider an identity basis.
- `Transform.PushToGodot`: zero/NaN quaternions (870 Godot warnings in a played session) are drawn unrotated; the object
  name is logged once (`[transform]`) to find the source.
- User's windowed session (play.log): played to "Match end", quit; at shutdown `LogEntry.OnScreeenResolutionChanged` NREs
  because the Console singleton is already destroyed during unload (teardown only; not fixed).
- New dev switch `--cw-selftest <when>` (`src/UnityShim/SelfTest.cs`): exercises PLAN `[c]` shim APIs inside a running
  match and prints `[selftest] PASS|FAIL|INFO` with measured values (SendMessage options, log callback, keywords,
  Texture3D, camera resets, layerCullDistances, WindZone, quality, Caching, CombineMeshes, glb attributes, static batches,
  render callbacks, Rigidbody fall, CaptureScreenshot, ReadPixels, AudioListener.pause, AudioClip.GetData).
  `StaticBatchingUtility.Combine` logs `[batch]` with the sources' lightmap indices.
- **Terrain heightmap was transposed** (`UnityLoader.BuildTerrainData`): Unity 4 serializes `m_Heights` x-major
  (index = x*height + z); the loader read it z-major. TerrainCollider/SampleHeight used the transposed field (the
  rendered mesh is AssetRipper's and was right). Evidence: old_sawmill's 68 SpawnPoints are 0.93-1.0 m above the
  x-major heightmap vs 2.5-5 m under the z-major one; after the fix the player/bots stay at y=-27.6 at +9.5 s and +15 s
  (before: sank to -75). bay maps were unaffected only because their terrains are near-symmetric/flat.
- Self-test on interchange and old_sawmill: PASS SendMessage options, RegisterLogCallback, keywords, Texture3D,
  Camera resets, CombineMeshes, glb attributes, ReadPixels, AudioListener.pause, AudioClip.GetData. INFO: layerCull 45 m on
  layers 21/24, quality level 3 values = project_settings level 3 (shadowDistance 30 is the game's UserGraphics value).
  Phase-2 checks (render callbacks, Rigidbody, CaptureScreenshot) now wait 6 s wall clock (llvmpipe ~1-2 fps).
  PLAN items marked [x] with this evidence.

#### Terrain DetailPatch data (tool fix)
Raw old_sawmill2 bundle: 16384 patches = 24-byte AABB (identical garbage bytes `9d000000 40f7ed0c...` in every patch, in the
original data) + aligned `vector<UInt8>` x2; AssetRipper's export is correct. `unity_to_json.py` now keeps `layerIndices`/
`numberOfObjects` as raw hex strings (YAML 1.1 parsed them as octal ints/null). old_sawmill2: 4150 patches with layers, 0
inconsistent with 2 prototypes x 8x8 samples. Full JSON re-run not done yet.
- bay7 self-test phase 2: PASS render callbacks (4/4/4 over 5 frames), Rigidbody fall (v=-6.2), CaptureScreenshot (831 KB).
  INFO 220 joints all bridged; 1090/1589 colliders with PhysicMaterial.
- `n_maxMatches` run-out verified (bay7, `CW_MAXMATCHES=1`, admin match end): "Game session is finished. Server will
  reboot" → profile saved → `Main.DelayedQuit` → `Peer.Disconnect(unloadAll)` → "Resources unloaded" (menu). A listen-server
  host does not exit the process (only `Peer.Dedicated` calls Application.Quit), so the harness timeout is expected.
  At match end `StartData.WeaponShaders.Replace.Init` NREs on `GameObject.Find("Arms_root")` (player despawned; Unity's
  Find also skips inactive objects) — game behaviour, not a shim gap.
- Static batches + lightmaps: interchange sources are on lightmaps 0-2 and the batches keep them, then the game's own
  `UserGraphics.LightingQualityMax` (profile lighting = max: realtime only) sets every level renderer to 255 — same for the
  originals, so lmIdx=255 is correct. Removed the trace.
- `Shader.SetGlobal*` now pushes new values to every generated material uniform that fell back to the global
  (`GeneratedShaders.WatchGlobal/OnGlobalChanged`); before, materials filled earlier kept stale values (self-test: 18/34
  weapon materials had the current `_WeaponScale`).
- Terrain details: the subagent found AssetRipper's YAML correct and the bug in `unity_to_json.py` (PyYAML read the hex
  byte strings as numbers); fixed there. Only the 23 TerrainData JSONs were regenerated (scratch script reusing the
  converter's parser; backup in the session scratchpad): e.g. interchange 2420 patches with layers, old_sawmill2 4150.

#### Terrain details ported (2026-11-27, compile-checked only)
- `src/UnityShim/TerrainDetails.cs` (+ loader: patches, waving grass, Terrain m_DetailObjectDistance/Density/DrawTreesAndFoliage; one call in SetupTerrain): Unity 4 DetailRenderer/DetailDatabase from CWClient.exe (Ghidra: Render FUN_0065aca0, BuildMesh FUN_00654f50, quad FUN_006588a0, height FUN_00576000, normal FUN_00576100, Perlin FUN_0065c1f0; Rand seed (pc*px+py)*1013+sample, 8x8 dither count, t=(perlin+0.69)/1.483, colour lerp(dry,healthy,t), size lerp(min,max,t), random y rotation, 50000-vertex cap, bounds distance cull, _WaveAndDistance/_CameraPosition values). Approximations: no texture atlas (one surface per layer), Cull Off via doubled triangles (arb2gd gen_deferred hardcodes cull_back), lightmap = terrain's whole lightmap (binding not traced), quaternion half-angle factor 0.5 read off the x87 stack (likely), camera = Camera.main, colour byte rounding floor(x*255+0.5). Not rendered: GrassBillboard (construction layer 0: needs non-unit tangents, Godot octahedral-compresses them) and VertexLit/prototype meshes (unused).
- **Terrain mesh built from the heightmap** (`SceneVisuals.BuildTerrainMesh`): AssetRipper's terrain glb is transposed —
  it matches the z-major reading exactly (0.000 m) while the x-major heightmap is the true one: spawn points sit 0.9-3.1 m
  above it on interchange (102) and old_sawmill (68) vs up to 10.8 m underground with z-major (`tmp/v/regen/sp_check.py`).
  Unity builds terrain meshes from the heightmap at runtime, so the shim does the same in the glb's layout (z-fastest grid,
  UV=(x/size.x, z/size.z), Godot x=-Unity x); the glb is only a fallback. Debug line `[terrain] ... mesh vs heightmap`.
  (AssetRipper fork not patched: its terrain mesh is no longer used.)
- `arb2gd.py` gen_deferred honours `Cull` (PrePassBase pass, else SubShader level) instead of hardcoded cull_back; only the
  4 TerrainEngine/Details shaders changed (Cull Off). Detail meshes now one winding; detail uv2 = terrain UV convention.
- `run_match.sh`: `CW_READY=<s>` delays the loading-screen READY click (training needs >5 s; spectator runs can't repeat it
  because a click in spectator joins).
- GrassBillboard ported (compile-checked only): vertex layout from FUN_00654f50 (4 verts at the instance position, tangent.xy = (-w,0)(-w,h)(w,h)(w,0), w = half width, terrain normal, no rotation draw; bounds grown by FUN_00654350), _CameraUp/_CameraRight from FUN_0065aca0. The raw tangent goes in CUSTOM0 (RGBA float; Godot normalizes TANGENT): arb2gd emits `CW_TANGENT_FROM_CUSTOM0` for BillboardWavingDoublePass only, the include reads `vec4(-CUSTOM0.x, CUSTOM0.y, CUSTOM0.z, CUSTOM0.w)`; regenerated, only its 2 gdshaders changed. Unity leaves tangent z/w unwritten (0 here, unused by the program).
- Terrain details first run (interchange): `[terrain] details interchange_terrain: 2420/16384 patches, 1 prototypes,
  distance 50, density 0.188`; terrain mesh vs heightmap 0.000 m. But `TerrainDetails.ApplyMaterials` NRE'd on lazily
  built patches when the game set `Terrain.lightmapIndex` (UserGraphics.LightingQualityMax) — the exception aborted
  `PrefabFactory.LoadLevel` → no server_add → `AddPlayer` NRE → no match. Guarded, and the LightmapChanged hook now
  catches/logs (shim rendering must not throw into game code). `GeneratedShaders.FillOne` tolerates a null renderer.
- Training spectator vs original (compare_frames): MAE 2.67, luminance 55.6/56.3; regression: the large shadow in the
  lower right (present in the earlier port frame `_reference/port_progress/training_spectator_port_shadows_1024.png`) is
  missing; `--cw-selftest` now lists castShadows renderers without caster layers to find it.
- Final runs of the session (all on the fixed build): **interchange** MATCH START 59.2 s, grass patches loaded (2420),
  scene textured (screenshot), self-test PASS `_WeaponScale` 53/53 incl. a change, 0 castShadows renderers without caster
  layers; **construction** MATCH START 63.7 s, both detail modes load (6306 patches, no "not rendered"), terrain mesh vs
  heightmap 0.000 m, no exceptions (spectator view: grass not visually checked); **training** spectator vs original
  MAE 2.67. Still open: the training lower-right shadow regression (not caster flags: 106/106 casters have the layers;
  next suspects are today's shadow-global registration and the cascade depth extent h 240 vs traced 294), runtime
  bullet-hole decals (needs a firing run), GrassBillboard visual check.

#### Session summary 2026-11-27 (verification runs)
Fixed: unregistered shader globals; blit shader compile failures (30 -> 8 unused); main_load replay; particle collision
mask; tangent upload; terrain heightmap transposition + terrain mesh from heightmap + terrain rotation ignored; static
batching attributes/lightmaps; mesh UV convention; Shader.SetGlobal propagation; deferred Cull; team-map harness
(AUTOSELECT position, CW_READY); water GLSL u_wpos; zero-quaternion guard; terrain-detail data (unity_to_json hex bytes)
and Unity 4 grass/billboard rendering (subagent, from the player decompile); terrain-detail crash that blocked joining.
New: `--cw-selftest`. PLAN: 16 items [x] with run evidence.

- 2026-11-27 Reorg: Unity side moved to `Unity/` (`decomp/` = Assembly-*, DecalSystem.Runtime, CWClientLauncher, cygwin_x32r; plus AssetRipper_Export, _cdn, _maps, _entities, _bundles_web, _backup_glb_prepatch). Path literals updated in _tools/*.py and LocalContent.cs CdnRoot. Older entries use the old top-level paths. Build: 0 errors; tools not re-run.
- 2026-11-27 New `server/` (C# console, CWServer.csproj): offline gw-01 API + cdn-01 on one loopback port (replay_server.py parity + LocalDataServer profile load/save merge, gethosts, state-free adm writes), misses -> data/misses.jsonl. `tools/inventory.py` -> ACTIONS.md (local 17, recorded 43, read missing 13, read-like outside record allowlist 14, writes unknown 68). Build 0 errors; curl smoke test on 127.0.0.1:18080 (load/init/CDN/miss OK). Not yet wired into the port or original_sandbox.sh.
- 2026-11-27 Record allowlist (`WebArchive.IsWrite`): +13 reads checked in client code (overview, hall_of_fame_unit, clans check, customization/client/*, load_suits, server/load/, ladder/info|profileinfo|rating|rating/prev|selfrating); GetDailyBonus (claims the bonus) and payments_pending now always blocked (GetDailyBonus matched get* before). New `--cw-http <when>:<url>` (CWBoot). Recording run: live `init` refused (`wrong hash`, saved session token expired), nothing recorded; archive restored from backup. Needs a fresh password login. Build 0 errors.
- 2026-11-27 Recording run OK (`_tools/record_missing.sh`, fresh login via env `CW_LOGIN_PASS`, filled into PopupGUI._pass; WebArchive.Save redacts `password` when passHashed=False; verified absent from archive/log/prefs). 25 reads recorded (+50 lines); GetDailyBonus blocked as expected. ladder/info = live 500, getrandomhint/newsfeed = live 404. ACTIONS.md: local 17, recorded 70, writes unknown 70, reads missing 0. Note: the session token rotates per login and expires within ~1 day; offline replay of `init` also overwrites PlayerPrefs Password with an old recorded sessionHash, so live record runs need a fresh login.
- 2026-11-27 server/: write rules (`src/Rules.cs`, `GameData.cs`; see `server/RULES.md`) for 30 actions from client code + recorded tables; init answered with current time; mastering store. curl-tested on a throwaway profile (buysp, weaponUnlock, repair, skip/perform contracts, roulette attempts, reset_skills, vote, wl_*, mp/buy: values match the client formulas by hand). ACTIONS.md: local 47, recorded 66, open 44 (clans 22, ladder 5, mastering 3, money/promo/roulette/transfer). Note: the port's LocalDataServer vote returns votes+1, but votes counts votes left (MainGUI: votes > 0).
- 2026-11-27 server/: clans (`src/Clans.cs`, 22 clans.php actions + resetClanRequests; own clan in profile store, recorded clans patched). curl-tested create/transfer/buySkill/rentSkill/upgrade/transactions/clan_info/exit + checks. Unknown: base slots per clan type, new clan id, leader exit with members.
- 2026-11-27 CDN mirror complete: `--cw-list-content` now lists every CDN path the client builds (WWWUtil callers: levels+_add+.meta, weapons/hands/lods, mods+lods, mod/camo icons + camo textures, levelsplash, help, splash, Events/Winter/Snow) = 1705 URLs; 1329 mirrored (+30 downloaded, 83 MB; Snow copied from the Wine Cache, prefix stripped), 376 = 404 on the live CDN (missing.txt; some are enum names that never existed). Unity/_cdn = 1331 files, 997 MB. `_tools/mirror_cdn.sh` repeats it.
- 2026-11-27 Multiplayer: `UnityShim/NetTransport.cs` = real UnityEngine.Network transport (TCP, server relays; RPC by view id+owner, OnSerializeNetworkView state sync at sendRate, scope/group gating, time offset); Network.cs/UnityRuntime wired (pump before Update, send after LateUpdate). Busy listen port -> in-process server as before. CWBoot: `--cw-dedicated` (Peer.Dedicated after "Login Finished"; GUI forms off), `--cw-game-args` (game switches: --map/--port/--connect ...), `CW_LOGIN_EMAIL`. WebArchive `--cw-net server=<host:port>` (web API to server/, cookies). server/: accounts + sessions + per-account profiles (`Accounts.cs`), shared clans world, master server (register/gethosts/list), customization/server/load from the account store, idload/idsave per user_id. Test: `_tools/mp_test.sh`. First 2-instance run: client connected (GetHostData RPC round trip) before the backend existed.
- 2026-11-27 server/: mastering writes (mod/meta buy, wtask unlocks, set_weapon_info, camo buy/set/unset, save/load_suits; the old {"result":0} for mod/buy made BuyMasteringMod throw), spinRoulette (recorded chances) + daily attempts, contracts period on load (fixes a second LoadProfile -> second JoinGame with --connect), match-server wtask/server_unlock per uid. Port: scene NetworkViews get their own id space (m_Type 1 was read as owner 1 and collided with the first client-allocated id). mp_test: client joins the dedicated server, loads bay7, picks a team; RPCs and state sync both ways (CW_NETLOG=1 trace).
- 2026-11-27 server/: clan skills belong to the clan (world `clans.<id>.skills`); buy/rent copies them to every member profile, leaving/kick resets the profile to all locked. curl-tested (leader buys → member unlocked; member exits → locked).
- 2026-11-27 Multiplayer verified (`_tools/mp_test.sh`, ~2.5 min): dedicated + client accounts on server/, client connects, READY, team, spawns (SpawnFromServer), server saves the player's own profile (idsave → profiles/<uid>.json). Fixes: NetTransport drops unsupported RPC arg types with an error like Unity (SendAdditionalData int[] threw mid-serialize); `@rpc <name>` triggers (CWBoot.Event); CW_NETLOG heartbeat. Software GL renders bay7 at <1 fps, so the test renders the client only from spawn and the dedicated never.
- 2026-11-27 Fix: hosted match stuck at 100% loading. The recorded live answer to `customization/server/load/<uid>` is empty (live server refuses unofficial servers) -> MasteringInfo.Initialize threw, no Join Finished. LocalDataServer now replays the recorded `customization/player/load` (same format, server/src/Api.cs). Verified: bay7 desktop run, Join Finished + MATCH START.
- 2026-11-27 NATIVE_PLAN 1.0 baseline (build 0 errors, 4 runs via `_tools/run_match.sh`, shots in `_baseline/` gitignored):
  load times `LoadLevel Finished` / `loaded all content` / `MATCH START` — bay7 37.8 / 54.2 / 65.0 s and 27.8 / 39.0 / 49.5 s;
  bay5 44.5 / 67.4 / 78.7 s and 43.5 / 58.8 / 69.3 s. Run-to-run noise on the same view (compare_frames crop/mask):
  bay7 MAE 7.15 (max 157), bay5 MAE 21.00 (max 252); the difference is the first-person idle pose phase (arms/weapon) at
  shot time, the world is the same. Logs carry the known `*_add` 404 and the Debug.LogInternal stack-trace lines.
- 2026-11-27 Fight test passes (`_tools/mp_fight.sh`, 89 s, was ~5 min): kill, MatchEnd on both clients, both profiles saved. Aim skips decoys by `_fakeUserId` (every entity has `_prototype`). Dedicated `--cw-bring-to <nick>` keeps other live players at a clear spot (8 directions, raycast vs level_layers) near <nick> (they spawned out of sight: shots hit cover). Clients do not exit after --cw-quit: the script ends them via their `timeout`. `[cw-srv]` heartbeat line (CW_NETLOG): server view + centred-shot hit test per player.
- 2026-11-27 NATIVE_PLAN 1.1 `--cw-loadprofile` (CWBoot + `src/UnityShim/LoadTiming.cs`): times JSON parsing, LoadFile
  (scene/prefab), Asset() incl. nested loads and cache hits, SceneVisuals.Bind, texture/mesh/audio loads, generated
  material build and CDN web-bundle texture loads; prints per-category calls/ms/ms-per-call at "LoadLevel loaded all
  content" and at quit. Cumulative from process start (includes the menu loads, 5 scene + 11 prefab files).
  bay7: LoadFile scene 16.2 s (Bind 2.9 s), Asset 11.5 s over 13.3k calls (10.1k cache hits), json parse 4.6 s (439
  files), texture load 2.6 s (1804), material/SO build 1.5 s (185), generated materials 0.85 s (1393), CDN textures
  1.0 s (150); bay5: 21.0 s / 3.5 s, 15.7 s (12.6k, 9.5k hits), 6.1 s (412), 3.6 s (1778), 2.1 s (156), 0.84 s (1599),
  1.4 s (150). Dominant: JSON parse + per-file object build, then texture decode; generated materials and binding are small.
- 2026-11-27 Tried EFT-SDK/CW.Server (ASP.NET, cloned to `_external/`, gitignored; built self-contained net10). `mp_test.sh` with it as backend: login, profile, join, spawn OK on bay7 (fresh account, PM only). Its 21 datasets = our recorded ones except getGlobals race_ends, getLeague ranks, roulette blackDivision chance (older capture); extra: getWeaponMods, fresh_load template (origin unknown). Our open writes are stubs there (promo fails, own/ladder none, buyGP returns live xsolla URL, unknown actions -> {result:ok}).
- 2026-11-27 CW.Server: nothing adopted (client never requests getWeaponMods; fresh_load origin unknown, rule 2; our datasets are the newer capture). Clone deleted.
- 2026-11-27 NATIVE_PLAN 1.2 pre-parsed Unity data: `_tools/bake_unity_data.py` bakes every `data/unity/**/*.json`
  (7125 files, 975 MB) into a compact binary tree under `data/unity_bin/` (CWB2: string table + tag/offset nodes; number
  arrays as i32/f64 arrays; 1082 MB, 170 s). `UnityLoader.Parse` reads the baked copy when it exists, JSON otherwise;
  `JVal` (`src/UnityShim/JVal.cs`) is the node type and keeps the System.Text.Json names the loader used. guid/fileID
  references stay as written (resolving them would change what the loader sees; the parse was the cost). `--cw-selftest`
  case "baked data" compares the baked tree of the loaded scene with the JSON tree node by node (key names and order,
  kinds, numbers, strings): PASS 172,816 nodes, 0 mismatches on bay7 and bay5. Timings: json parse 439 files 4580 ms ->
  baked read 439 files 80 ms (bay5 412: 6091 -> 67 ms); LoadFile scene bay7 16.2 -> 11.1 s, bay5 21.0 -> 8.5 s;
  LoadLevel Finished/loaded all content/MATCH START bay7 37.8/54.2/65.0 -> 26.4/34.2/44.7 s (second baseline run
  27.8/39.0/49.5), bay5 43.5/58.8/69.3 -> 26.4/34.0/44.4 s (44.5/67.4/78.7). Screenshots vs the 1.0 baseline: bay7
  MAE 8.91 (run noise 7.15), bay5 21.91 (noise 21.0), same view, only the first-person idle pose phase differs; no new
  error lines.

---

## Plan and open items (was PLAN.md)


The decompiled `Assembly-CSharp` runs unmodified on the Unity shim (`CW_Godot/src/UnityShim/`). "Porting" = implementing
the Unity engine features that game code and data rely on, from original data only (decompile, Unity assets, compiled
shaders, captures of the original). Evidence and history: [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd). Rules: `AGENTS.md`.

**Markers:** `[ ]` open · `[c]` implemented, **compiles** (`dotnet build` 0 errors), not yet seen running · `[x]` done and
verified in a run (screenshot/log/numbers) · `[~]` partly done · `[?]` verify first: data/usage suggests it may be unused.
Agents work in compile-check-only mode (see AGENTS.md): implement → `dotnet build` → mark `[c]` → log in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd).
Only a verification run (when the user asks for one) turns `[c]` into `[x]`.

Each item: **what** — where the game/data uses it — source of truth. Usage counts come from a grep of `src/Game` + `src/Lib`
and of `data/unity/**/*.json` (2026-11-27).

---

### A. Engine core (shim API gaps)
- [x] **`SendMessage`/`BroadcastMessage`/`SendMessageUpwards` options** — options are passed through now: `RequireReceiver` logs **Verified 2026-11-27** (`--cw-selftest`, interchange): self/parent/child delivery counts exact, disabled component called, DontRequireReceiver silent.
      `SendMessage: object <name> doesn't have receiver for message "<method>"` (wording is Unity's documented one; the string
      is not in the client binaries), `DontRequireReceiver` stays silent, every MonoBehaviour of the object is called (including
      disabled components) and Upwards/Broadcast walk ancestors/descendants. Whether Unity skips inactive objects could not be
      established from the binaries; ours delivers to them (as the scripting reference reads).
- [x] **`Application.CaptureScreenshot`** (Core.cs:116) — writes a PNG of the back buffer; path relative to the player's working dir. **Verified 2026-11-27** (`--cw-selftest`, bay7): PNG written (830964 bytes) a few frames after the call.
- [x] **`Texture2D.ReadPixels`** (Assets.cs:76) — reads the active RenderTexture (or back buffer) into the texture; needs `RenderTexture.active` from the Blit chain. **Verified 2026-11-27** (`--cw-selftest`, interchange): 64x64 back-buffer read: mean 0.475, 2759 distinct colours.
- [x] **`Texture3D`** (Assets.cs:85-88: SetPixels/Apply no-ops) — `TexUtils.cs`, `LocalDustParticlesParent.cs`, **Verified 2026-11-27** (`--cw-selftest`, interchange): 4x2x3 SetPixels/GetPixels round trip exact.
      `WinterScript.cs`, `SunOnGlass.cs`. Constructor, SetPixels/GetPixels (layer-major flat buffer), depth, Apply now work.
      No generated shader uses sampler3D, so no ImageTexture3D binding is needed yet.
- [c] **`RenderTexture.Release` / `DiscardContents` / `SetGlobalShaderProperty`** — no callers in `src/Game`/`src/Lib`;
      implemented anyway: Release frees the SubViewport (IsCreated false), DiscardContents is a no-op (an RT is rewritten
      every frame here), SetGlobalShaderProperty sets the Godot global shader parameter.
- [x] **`Shader.EnableKeyword`/`DisableKeyword`, `Material.EnableKeyword`/`DisableKeyword`** (Assets.cs:143/193) — **Verified 2026-11-27** (`--cw-selftest`, interchange): global on/off, per-material set and copy ctor as specified.
      `WaterBase.cs`, `PlanarReflection.cs`, `Displace.cs` (firstpass water). Shader keeps a global keyword set; Material keeps
      a per-material set (shaderKeywords backed by it, copy ctor copies keywords, Changed raised on toggle). Variant
      generalisation deferred until water shaders are ported (§B2).
- [c] **`Shader.SetGlobalColor/Float/Texture/Vector/Matrix`** — the values were stored but nothing read them. Generated
      materials now fall back to the global for any property the material itself does not set (texture/cube, float, vector
      and matrix), which is what the game relies on for `_Snow`/`_SnowFalling` (StartData), the terrain
      `_BumpMap0..3`/`_Tile01`/`_Tile23`/`_Terrain` (CustomTerrainScript) and `_WeaponScale`.
- [c] **`Material.Lerp`** — closed: the grep hits in `RainController`/`CameraFakeDoll`/`ClientEntity`/`HitBody` are
      `Mathf`/`Vector3`/`Quaternion` lerps; no material lerp exists in `src/Game`+`src/Lib`.
- [c] **`MaterialPropertyBlock`** / `Renderer.SetPropertyBlock` — closed: 0 references in `src/Game`+`src/Lib`.
- [c] **`Mesh.Optimize` / `MarkDynamic`** — closed as no-ops (Unity: hints only; no visible effect for us).
- [c] **`SkinnedMeshRenderer.BakeMesh`** — closed: 0 callers in `src/Game`+`src/Lib`.
- [c] **`AnimationCurve.SmoothTangents`**, **`TransformCurve.EnsureQuaternionContinuity`** — closed: 0 callers.
- [x] **`Resources.UnloadUnusedAssets` / `UnloadAsset`, `AssetBundle.Unload(bool)`** — 2026-11-28: Unity's criterion approximated by
      a reachability walk (live scene, every field of every live component, static fields of the game's types; fields, arrays,
      collections, delegate targets); unreachable cached textures/meshes/materials/clips are released and evicted from the loader
      cache. Verified (bay7, max matches 1 + match end -> menu): "450 unused cached assets released", then 123; menu renders, no errors.
- [x] **`Caching.IsVersionCached`** (Misc.cs:292) — `Downloader.cs`, `SplashController.cs`, `NetworkSettingsController.cs`. **Verified 2026-11-27** (`--cw-selftest`, interchange): bay7 bundle cached=True, unknown URL=False, spaceOccupied 66.9 MB.
      Answered from `LocalContent`: the installed Cache file's 4-byte version prefix (the game's own `StandaloneCacher`
      format, version 0 = any cached copy), else the CDN mirror / converted map counts as the cache entry. `spaceOccupied`
      is the Cache dir size.
- [x] **`Application.RegisterLogCallback(Threaded)`** (Core.cs:79/80) — `Console.cs` uses it to mirror Unity logs into the **Verified 2026-11-27** (`--cw-selftest`, interchange): Log and Warning both reach the callback with their LogType.
      in-game console. Call the callback from `Debug.Log*` and from exceptions.
- [c] **`Cursor.SetCursor`** (no caller) and **`Screen.showCursor`/`lockCursor`** (used by `MainGUI`/`FreeMove`): SetCursor
      now sets a Godot custom mouse cursor with the hotspot (null restores the default); showCursor/lockCursor already map to
      Godot's mouse mode. The menu cursor is the game's own IMGUI drawing, unaffected.
- [x] **`Camera.ResetAspect` / `ResetProjectionMatrix` / `ResetWorldToCameraMatrix`** (Components.cs:218-220), and the **Verified 2026-11-27** (`--cw-selftest`, interchange): aspect 3 -> reset 1.7786 (=1366/768), projection restored.
      setters of `aspect`/`projectionMatrix`/`worldToCameraMatrix` — `CameraListener.cs`, PostEffectsHelper.
- [c] **Loader fields for cameras/lights** — `Camera.m_HDR`/`m_RenderingPath` were not read (the hdr/path bridges had nothing to
      act on); `Light.m_Cookie`/`m_RenderMode`/`m_Flare`/`m_AreaSize`/`m_CookieSize`,
      `SkinnedMeshRenderer.m_AABB`/`m_Quality` and `Rigidbody.m_CollisionDetection` are loaded now.
- [c] **`WindZone`** (6 components) was an unmapped built-in class and was dropped; it is implemented and mapped. Tree sway
      uses the game's `TreeShake` global `_Wind`, which the `Shader.SetGlobal*` fallback feeds into the generated Tree
      Creator shaders.
- [x] **Render callbacks** — `OnPreCull`/`OnPreRender`/`OnWillRenderObject`/`OnPostRender` now run each frame for the camera **Verified 2026-11-27** (`--cw-selftest`, bay7): a probe on the main camera got OnPreCull/OnPreRender/OnPostRender once per rendered frame (4/4/4 over 5 frames).
      stack, with `Camera.current` set exactly during the callbacks (null elsewhere). `OnWillRenderObject` goes to every enabled
      script whose GameObject has a renderer the camera can see (once per main camera). `OnPostRender` runs after the camera
      stack is submitted, so a frame late for effects that mutate the screen. Used by `WaterTile`/`PlanarReflection`,
      `MultiFlare`, `OpticSight`.
- [c] **`Debug.DrawLine/DrawRay`, `Gizmos.*`, `Debug.Break`, `Profiler.*`** — closed: editor/development-build only, no-ops
      are what the original standalone player does (`DecalSystem` draws debug rays, `Profiler` is not sampled in a player).
- [c] **`Application.ExternalCall/ExternalEval`** — closed: web-player only, no-ops correct for standalone.

- [c] **`Terrain.materialTemplate`** — `AdditiveReplacer.ReplaceShaders` (one instance, in `Snow.prefab`) sets the
      "terrain_bump Snow" material on the terrain; `SceneVisuals.SetupTerrain` now renders the terrain with it (instead of the
      splat shader), re-binding on change, with the heightmap Sobel normals applied either way.
- [c] **`Camera.layerCullDistances`** (profile settings → `CameraListener` sets layers 21/24 `indoor_culling`/`outdoor_culling`
      to `graphics.SmallDistance`) — Godot per-instance `VisibilityRangeEnd` per layer; 0 = camera far plane as in Unity.
- [x] **Properties the game sets that nothing reads** — all closed: `Camera.hdr`, `Time.captureFramerate`, `Camera.renderingPath`,
      `Shader.maximumLOD` implemented (see the earlier notes); the last open point, generating a lower-LOD SubShader for the
      fallback, has no case in the data (no shader in use has a lower-LOD SubShader that differs). Closed as no effect:
      `useGUILayout`, `hideFlags`, halo/flare strength, `maxQueuedFrames`, `Network.sendRate`, `lightmapsMode`;
      `Application.runInBackground` stops the frame loop while unfocused (Unity's behaviour).

      still open: generating the lower-LOD SubShader Unity would fall back to (none in use differs today, water has no
      program). Closed: `MonoBehaviour.useGUILayout` now skips the Layout event (GUIRoot; `Main` sets it false),
      `Object.hideFlags` (`SunOnGlass`/`ScreenWater` DontSave only), `RenderSettings.
      haloStrength/flareStrength` (no halos/flares in the data), `QualitySettings.maxQueuedFrames` (no Godot API; affects
      latency only), `Network.sendRate` (no packet queue in the loopback), `LightmapSettings.lightmapsMode` (runtime
      single/dual switching already works). `Application.runInBackground` — `[c]` the frame loop stops while the window is
      unfocused when false (Unity's behaviour); the engine still shows the last frame.
- [c] **`QualitySettings.antiAliasing` / `lodBias` / `maximumLODLevel`** — AA sets the MSAA of the camera-target viewports
      (2/4/8 -> Godot 2x/4x/8x), `lodBias` scales the LODGroup screen-relative height and `maximumLODLevel` removes the most
      detailed LOD levels (0 = no limit), both as Unity documents.

### B. Rendering
#### B1. Lights and shadows
- [c] Realtime shadows: directional `[x]` (caster set and extent fixed 2026-11-28); spot/point, soft and caster culling below are implemented, compile-checked.
- [c] **Spot/point realtime shadows** — bay7 spotlights; `Internal-PrePassLighting` SHADOWS_DEPTH / SHADOWS_CUBE variants
      (`AssetRipper_Export/BuiltinShaders`). `ShadowBridge` gives up to 4 shadow-casting spot lights one perspective map each
      (camera at the light, fov = spotAngle) in a 2x2 atlas, and the brightest point light 6 faces in a 3x2 atlas (one sampler
      each). Casters write linear light-space depth / scale (bits 12/13, `RenderLayers`); the light pre-pass projects the point
      into the cookie's light space (spot) or through per-face world->clip matrices (point) and compares. Bias = shadowBias /
      scale, map sizes 1024 (spot) / 512 (point face) — Unity's own sizes in the same quality resolution are not modelled.
- [c] **Soft shadows** — quality level 5 is `shadows: 2` ("hard and soft"); the others are hard only. Unity blurs the
      directional shadow map (`Hidden/Shadow-ScreenBlur`, 4 neighbours) before the light pass; `cw_dir_shadow` now does a 5-tap
      PCF over the same neighbour offsets (`cw_shadow_soft`, tap distance `cw_shadow_texel` = 1/map size, both set by
      `ShadowBridge`) when `QualitySettings.shadows == 2` — same filter kernel, different place (sampling instead of a
      screen-space pass).
- [c] **Unity's exact shadow-caster culling set** (shadow camera depth range h: ours 240 vs traced 294) — FUN_004bd460 in
      `_reference/unity_player_decomp/`. The depth extent now uses every enabled castShadows renderer the light reaches
      (whether or not the camera sees it) plus the terrain's world AABB, as Unity's collector does; the 240 vs 294 trace
      difference was not re-measured (`[c]`, needs the shadow debug line in a run).
- [c] **ForwardAdd pixel lights** for non-lightmapped forward objects (pixelLightCount 3 from the quality level):
      `unity_legacy.gdshaderinc`'s LIGHTMAP_OFF branch adds every non-directional light of the shim's light table (culling mask
      of the renderer's layer, point/spot attenuation and spot cookie as in `Internal-PrePassLighting`), up to
      `QualitySettings.pixelLightCount` (`cw_pixel_light_count`), diffuse *2 and the matching Blinn-Phong highlight. Unity's
      light *ordering* by importance is not modelled (table order).
- [c] **Specular on the LIGHTMAP_OFF path** — `unity_legacy.gdshaderinc`: Blinn-Phong highlight added from the compiled
      LIGHTMAP_OFF ARBfp of BuiltinShaders/Normal-BumpSpec (pow(N·H, 128*_Shininess) * tex.a) and of CW's p0 `*Specular`
      (× _SpecPower, exponent × _SpecPower, × fresnel `f*_SpecVals.y+_SpecVals.x`), `_SpecColor * lightColor * 2`.
- [c] **Light probes** — closed: every scene's `LightmapSettings.m_LightProbes` is `{fileID: 0}` (no probe asset in any map),
      so the 9 renderers with `m_UseLightProbes: 1` get Unity's ambient SH, which the deferred/forward shaders already use.
#### B2. Shaders not yet ported (generator `_tools/arb2gd.py` → `shaders/gen`, route in `GeneratedShaders.cs`)
- [c] **The 27 custom shaders used by materials** — the compiled programs were in the raw AssetBundle dumps all along:
      `shader_sources()` now reads `*.bytes` under `_maps/*/glb/Assets`, `_entities/*/glb/Assets` and
      `AssetRipper_Export/PrimaryContent_Bundles/Assets` and prefers a copy that has `SubProgram` over the per-project
      `DummyShaderTextExporter` placeholder. 24 of the 27 now generate (190 Unity shaders in `index.json`): the optics
      (`Custom/OpticGlass`, `... sm2`, `CW FX/Collimator`, `CW FX/OpticSightW`, `p0/Optic`, `Hidden/ScreenMask`), the map
      `p0/*` detailed/cutout/fresnel/mask variants, the tree/foliage shaders, `EFT/Glass`/`EFT/BumpedGlass`,
      `Terrain/Bumped Specular`, `Nature/Terrain/Bumped Specular` and the three `Global Fog/*` object shaders. `Blend Zero Zero`
      (screen-mask passes) maps to `blend_disabled` with a forced zero output; the ARB address register (`ADDRESS A0; ARL`
      + `c[A0.x + N]`, GlobalFog's `_FrustumCornersWS` row lookup) is transpiled, so `Hidden/GlobalFog` generates too.
      Still missing: `FX/SimpleWater4` (only WATER_* keyword variants, no LIGHTMODE; needs keyword variant selection, §B2 water)
      and `Nature/Tree Creator Bark` (only the Optimized variant exists in the export; 1 material).
- [c] `Self-Illumin/VertexLit`, `Self-Illumin/VertexLitW`, `Diffuse W`, `Particles/Additive W` were already generated;
      `Unlit/Texture` (1 material) and `p0/Unlit/Transparent` (1 material, the game's text/console shader) are generated now:
      the generator did not scan `AssetRipper_Export/CWClient_Full/ExportedProject/Assets/Shader` (`arb2gd.py`
      `shader_sources()`), so their fixed-function passes were skipped. 157 Unity shaders in `index.json` now.
- [c] `Particles/VertexLit Blended` — closed: 0 materials use it in the converted data (the particle shaders in use are
      `Particles/Alpha Blended Grass Snow`, `Particles/SuperAdditive`, `Particles/AdditiveSimple`). The hand-written
      `unity_particle_vertexlit.gdshader` stays for the case it appears.
- [c] Reflect-BumpSpecMask (hands) — closed: no material in the data uses a shader with that name. Every `_Cube` material uses
      either a generated `p0/Reflective/...` variant (incl. the two `... Mask`/`... Mask W` spec-mask shaders) or the built-in
      `Reflective/Bumped Specular` / `Reflective/Specular` (23 fileIDs, handled by the legacy path's cube branch).
- [c] `Particles/Multiply (Double)` — closed: 0 materials use it in the converted data (its blend `DstColor SrcColor` is still
      rejected by `arb2gd.py`'s blend mapping, so it would need `blend_mul` + a 2x source colour if it ever appears).
- [c] Terrain **AddPass** — closed: every terrain in the data has at most 4 splats (`m_SplatDatabase.m_Splats`: 2..4), so the
      first-pass shader with 4 splats covers all of them; AddPass would never run.
- [c] **Water** (firstpass `WaterBase`, `PlanarReflection`, `GerstnerDisplace`, `WaterTile`, `SpecularLighting`) — the shader
      source was in the raw bundles and only has `!!GLSL` programs: `arb2gd.py` now has a spatial GLSL path (engine uniforms,
      `gl_Vertex`/`gl_Position` -> `u_vpos`/`POSITION`, `texture2DProj`, GrabPass -> Godot's screen texture), water SubShader
      LODs (500/300) and the 8 WATER_REFLECTIVE|SIMPLE x EDGEBLEND x VERTEX_DISPLACEMENT variants are generated, and
      `GeneratedShaders` picks one by `Shader.maximumLOD` and the global WATER_* keywords (`Shader.EnableKeyword`).
      `Camera.Render()` poses the helper camera's RT viewport; OnPreCull/OnPreRender/OnWillRenderObject/OnPostRender now run,
      so `PlanarReflection` fills `_ReflectionTex` per tile. Limits: LOD 200 (Low quality) has ARB-only programs and is not
      generated (LOD 200's single unkeyworded ARB program pair is used for all 8 combinations, as Unity's low-quality
      SubShader has it); `GL.SetRevertBackfacing` needs no action: our reflection camera is posed from the mirrored
      transform and *not* from `worldToCameraMatrix`, so there is no winding inversion to compensate (the oblique near-plane
      projection is not modelled); `_ScreenParams` is the main camera's. Not seen running.
- [c] **Substance `ProceduralMaterial`** (2 materials on map `base`: `crackle_paint2_*`) — the loader now maps class **185**
      to a normal `Material` (it carries a shader and properties) and class **186** (`ProceduralTexture`) to an empty texture;
      both exported `ProceduralTexture` assets have an empty `m_BakedData`, so the generated crackle pattern cannot be
      reconstructed (no Substance runtime, no baked output) and the materials render with their other properties plus a
      one-time warning.
- [c] `Hidden/Internal-Halo` — closed: all 399 lights have `m_DrawHalo: 0` and there are 0 `Halo` components in the data.
#### B3. Engine rendering APIs
- [c] **`GL.SetRevertBackfacing`** — closed by analysis: `PlanarReflection` sets a mirrored `worldToCameraMatrix`, which
      inverts winding in Unity (hence the flip); our `CameraBridge.Pose` poses the camera from `transform` only (the mirrored
      position/rotation the script also sets), so winding stays correct and the call is a recorded no-op.
- [c] **`GL` immediate mode** (Misc.cs: Begin/End/Vertex3/TexCoord/MultiTexCoord2/Color/PushMatrix/PopMatrix/LoadOrtho/
      LoadIdentity/LoadPixelMatrix/LoadProjectionMatrix/MultMatrix/Viewport) — `GlobalFog`, `CustomGlobalFog`,
      `NoiseAndGrain`, `PostEffectsHelper`, `HighLightMesh`, `GUIMaskTex`, `CustomLensFlare`. Every Begin/End becomes one node
      of the Blit chain: a 2D mesh at the vertices' pixel positions, the material pass chosen by `Material.SetPass`, and the
      four corners' Unity positions/texcoords/colours passed as uniforms (`unity_blit_common.gdshaderinc`, `cw_gl_*`).
      Limitation: only quads/triangles (no LINES) and the pass must have a generated Blit program; the fog/highlight shaders
      still have none (PLAN B2), so those draws log and skip.
- [c] **`GL.Clear`** (`DepthOfField34`, `Tonemapping`): writes a solid-colour node into the Blit chain and makes it the active
      render target's texture, so a later `Graphics.Blit` from that RenderTexture samples the cleared image (depth clearing is
      not modelled — only GL immediate-mode draws need it). **`GL.ClearWithSkybox`** (`SunShafts`, no map uses it): the chain
      already holds the drawn skybox, so there is nothing to clear — documented no-op.
- [c] **`Graphics.BlitMultiTap`** — closed: 0 callers in `src/Game`+`src/Lib`.
- [c] **`Graphics.SetRenderTarget`** (Misc.cs) — sets `RenderTexture.active` (Unity's meaning); 0 callers in
      `src/Game`+`src/Lib` but part of the GL/Blit surface.
- [c] **`Graphics.DrawMesh`** (Misc.cs) — now implemented: a persistent `MeshInstance3D` per (mesh, material, camera,
      submesh) drawn once per frame the call is made; the generated translation of the material's shader; a camera with a
      targetTexture gets the node inside its own SubViewport, otherwise the Unity layer maps to the Godot render layer.
      Limitation: the one caller (`Systems.Effects/OpticSight.cs`, **scopes**) uses `Hidden/ScreenMask`, whose vertex program
      passes raw clip-space positions (`MOV result.position, vertex.position`); the generator emits the ARB math but Godot
      still positions meshes with its own MVP, so that mask quad is not placed correctly yet. **`Graphics.DrawMeshNow`** — `[c]` `HighLightMesh.cs`, `DepthOfField34.cs`
      (bokeh quads): the mesh's triangles go through the GL immediate-mode path with the current `Material.SetPass` pass;
      `Matrix4x4.identity` after `GL.LoadIdentity` means the vertices are clip space, as `Quads` builds them.
- [c] **`Camera.Render()`** — `PlanarReflection`, `WinterScript` (snow map), `MipmapCheck`: creates/keeps the camera's target
      RenderTexture viewport alive and updating. Godot renders viewports in its own frame pass, so the contents are one frame
      behind Unity's synchronous render (documented). `SetReplacementShader`/`RenderWithShader`/`ResetReplacementShader` —
      closed: 0 callers in `src/Game`+`src/Lib`.
- [c] **Depth texture in image effects** (`depthTextureMode`): `DepthOfField34`, `GlobalFog`/`CustomGlobalFog` (overpass),
      `SunShafts`, `SSAOEffect`, `ColorCorrectionCurves` (depth variant), `SunOnGlass`. `_CameraDepthTexture` was already
      bound by `ImageEffects`; **`_CameraDepthNormalsTexture`** is new: a second `DepthBridge` pass writes Unity's encoding
      from the compiled `Hidden/Camera-DepthNormalTexture` program — RG = view normal.xy/(1+n.z)*0.28126231+0.5 (normals
      reconstructed from the depth derivatives, Godot exposes no normal buffer), BA = EncodeFloatRG(-z_eye / far).
- [c] **`Projector`** (19 in the data, all orthographic "square_shadow" blob decals) — the component data is read now and
      `SceneVisuals.SetupProjector` draws the cookie on a ground quad fitted with the frustum's 4 corner raycasts (retried for
      up to 60 frames until physics is ready, far-plane fallback), with the generated `Projector/Multiply` pass (black + cookie
      alpha, `blend_mix` → darkening). Approximations: a flat quad per projector (no projection onto walls/slopes beyond the
      corner fit), `ignoreLayers` used as the raycast mask.
- [c] **`LineRenderer`** / **`TrailRenderer`** — closed: 0 components of either type in any scene/prefab data (the no-op API
      stays for compatibility).
- [c] **`LensFlare`/`FlareLayer`** — closed: 0 LensFlare components and 0 light flares in the data (12 FlareLayer components
      on cameras do nothing without flares). The game's own `CustomLensFlare`/`MultiFlare` still need GL immediate mode.
- [x] **Terrain details (grass/detail meshes)** — verified 2026-11-28 on map base: "[terrain] details swamp_terrain: 79/1024 patches,
      1 prototypes, distance 63, density 1, draw True"; the grass on the mound is visible in the match shot. (No terrain trees in
      any data: 0 non-empty `m_TreeInstances`.) VertexLit prototype meshes: no prototype in the data uses them.
- [x] **`StaticBatchingUtility.Combine`** (Additions.cs) — `CustomStaticBatching.cs`, `CombineChildren.cs`, **Verified 2026-11-27** (interchange): 152 batches, per (material, lightmap) with uv2 tiling baked; glb attributes read back (white surfaces gone, screenshot); lightmaps then follow the game's LightingQualityMax (255) like the originals.
      `BaseServerGame.cs`. Combines the objects' meshes per material into root-local space (`Mesh.CombineMeshes`), adds one
      MeshRenderer per material under the root and disables the originals; build-time batches (m_SubsetIndices) unchanged.
- [c] **`GUITexture`/`GUIText` components** — closed: 0 components in the data (12 GUILayer components are camera-only).
      `GUILayer.HitTest` has no caller.
#### B4. Asset fidelity
- [c] **Unity's stored mip levels** — the loader already rebuilds the chain from `<name>.mip<N>.png`; `_tools/export_mips.py`
      now extracts the stored levels from a Texture2D's serialized `_typelessdata` (ARGB32, bottom-up rows, order verified
      against the canonical PNG) and writes them next to it. The 23 Texture2D assets exported into `data/unity` are the
      embedded TerrainData control maps (no `res://` file, uploaded from memory), so the tool writes nothing until the
      texture assets themselves are re-exported; then it applies automatically.
- [x] **Terrain Sobel normals** — from the original: CWClient.exe FUN_00575930 (`_reference/unity_player_decomp/terrain_details_helpers.c`)
      with constants read from the executable: weights -1/2, heights raw/32766, normal = normalize(-dX, **5**, -dZ) (the port had 8;
      fixed). Self-check vs the expectation (geometric slope x 8/5): max 0.34 deg over 1369 samples (bay5).
- [x] **Training shadow regression** — verified 2026-11-28: training spectator lower-right region mean 48.3 (original 46.6,
      port 11-27 with shadows 50.0). First person showed a real cause: the SunOnGlass sprite (a runtime shader drawn as the
      "Custom" fallback) counted as a shadow caster 815 m toward the sun and emptied cascade 0 (extent h 713). Fixed: casters
      need a ShadowCaster pass (generated shaders mark the missing pass with CW_SHADOW_SKIP) and runtime ShaderLab strings are
      generated (`_tools/runtime_shaders`). Extent now h 293.86 on bay5 = the 294 traced from the original; training first-person
      floor MAE 25.3 -> 12.7 vs `training_firstperson_pm.png` (wall and barrier shadows as in the original).
- [x] **Runtime decals check** — bay7 gate shots: the second join click fires; bullet holes on the wall (2026-11-28).
- [x] **Visual bugs** (floating iron-sight parts, rust surface, stray soldier) — not reproducing 2026-11-28: `--cw-dump` weapon parts
      all at d=0.00 (hip and ADS via the new `--cw-rhold`), ADS shot aligned; near-camera list only hands/gun/level; the visible
      soldier models are the anti-cheat fakes, discarded by their shader (`_IsFakePlayer` -1).
- [x] Pixel comparison with an in-match capture of the original — `training_firstperson_pm.png` (same spawn/view): sky MAE 0.7
      (identical brightness), walls equal brightness, floor 12.7 after the shadow fix; arms differ (side's hands model).

- [x] `QualitySettings.anisotropicFiltering` — closed by data: every quality level has `anisotropicTextures: 0` (Disable, which
      turns anisotropy off for all textures) and the game never writes QualitySettings.anisotropicFiltering (UserGraphics keeps
      its own profile copy only), so no texture is anisotropic in the original either.
- [x] `Screen.resolutions` — the OS mode list like Unity (`Port/Runtime/DisplayModes.cs`: EnumDisplaySettings on Windows, the
      primary output's XRandR modes on Linux), sorted by width.

### C. Particles and effects
- [c] Shuriken `ParticleSystem`/`ParticleSystemRenderer` (`Port/Particles`): every module in the data is implemented; sub-emitters verified, the rest compile-checked:
- [c] Mesh render mode (4 systems: falling-leaf planes on `construction`/`old_sawmill2`) — the renderer's `m_Mesh` is baked per
      particle at its position/rotation/size with the particle colour (`ShurikenParticles.Draw`).
  - [c] Collision module (2 of 117 systems enable it; both type World): the step's motion is a swept sphere against the physics
        world (radius `particleRadius`, mask `collidesWith`, limited by `QualitySettings.particleRaycastBudget`), with
        `reflect(v,n)*(1-energyLoss)*(1-dampen)*(1+bounce)` and Min Kill Speed. With the game's values (0/0/1) a hit stops the
        particle. Unity's exact combination is undocumented, so this is the plain physical reading. Planes mode is not
        implemented (the data's `plane0..5` references are all null).
  - [x] Sub-emitters (2026-11-28) — SubModule references loaded (birth/collision/death, 2 slots each); collision/death emit the
        sub-system's time-0 bursts at the event point, birth emits along each particle's path (by distance or time) plus its
        time-0 bursts; sub-emitters don't play on their own (Unity drives them from events). Collision casts fixed (simulation is
        Unity space, physics game space; casts were x-mirrored since REWRITE 4.1b). Verified on base (rain): 1145 of 8001 casts
        hit the `physics`/`physics_move` layers and emitted RainSplash; the 0.05 s splashes need a real frame rate to be seen
        (headless frames last 0.1-0.3 s of game time). Found on the way: Unity's Vector3.Reflect takes any normal (shim fixed).
  - [c] MinMaxGradient colour channel: `minMaxState` 0 = Color (the colour is in `maxColor`; 115 of 117 systems, verified
        against the packed `rgba` values), 1 = Gradient, 2 = TwoColors, 3 = TwoGradients, 4 = RandomColor (random channel of
        TwoColors) — 4 was falling through to the single colour. `inheritVelocity` and `moveWithTransform` were already
        implemented; the remaining guesses (stretched-billboard length, ClampVelocity dampen) stay open below.
  - [c] Billboards per rendering camera: the billboard basis now comes from the first active non-RT camera whose culling mask
        contains the system's layer (`CameraFor`, highest depth wins), so hands/weapon/optic-camera particles face their own
        camera. A system visible to two cameras at once is still oriented to one of them.
- [c] **Decals** (game `DecalSystem` + `src/Lib/DecalSystem` `Decals.cs`; `SkinnedDecals.cs` is unused — 0 `DS_SkinnedDecals`
      in the data): script-built meshes are now uploaded and their renderers bound (`Mesh.UploadGodot`, `Mesh.Changed`,
      `SceneVisuals.OnMeshAssigned`), and `[RequireComponent]` is honoured by `AddComponent` (Edelweiss adds its
      MeshFilter/MeshRenderer at runtime). Bullet holes / blood need a run to confirm.
- [c] **`ParticleEmitter.Emit`** — closed: 0 `ParticleEmitter` components in the data and 0 references in `src/Game`+`src/Lib`
      (`ParticleSystemAdapter` already emits through Shuriken `ParticleSystem.Emit(Particle)`, which is implemented).

### D. Animation
- [c] **`AnimationState.blendMode`** (Animation.cs:70): `AnimationBlendMode.Additive` layers now add their pose relative to
      the clip's first frame on top of the blended result (callers: `AnimationsThird.SetOnceAdditive` — `*_Attack_Shot`,
      `*_Hit_Body`; their frame 0 equals the Wait pose).
- [c] **`Animation.SyncLayer`** (Animation.cs:153): closed — 0 callers in `src/Game` + `src/Lib` (grep `SyncLayer`). Other
      `AnimationState` edge cases stay open below.
- [c] **Mecanim `Animator`** — closed: all 508 Animator components in the data have `m_Controller: {fileID: 0}` (and no game
      script touches `Animator`), so there is no state machine to run.
- [c] bay7 crane `cran_anim` (`Take 001`) — `Animation.playAutomatically` was read but never acted on, so the crane's default
      clip (clip asset `AnimationClip/Take 001.anim`, wrapMode Loop, `m_PlayAutomatically: 1`) never started. `Animation.TickAll`
      now plays the default clip once when `playAutomatically` is set and nothing is playing.

- [x] Weapon switch (key 1/2, primary/secondary) — verified 2026-11-28, no longer reproduces: bay7, `--cw-key` 1 then 2 —
      KAC PDW -> PM (HUD 8/40) -> KAC PDW (30/150), no exceptions; state Primary -> none -> Secondary -> none -> Primary within
      5 frames (probe on binds Alpha1/Alpha2 and `Input.GetKeyDown`). The earlier symptom predates the native animation/transform
      rewrite (3.5b/3.6); the old analysis is `_reference/delegate/weapon_switch.md`. Note for tests: with rendering on, frames
      take seconds while game time advances at most maximumDeltaTime per frame, so shots need a few real seconds after a toggle.

### E. Physics
- [c] **Joints** — the loader now reads all joint fields (`connectedBody`, `anchor`, `axis`, `enableCollision`, break Run evidence (bay7 self-test): 220 joints loaded, all 220 bridged to Godot joints; limits/behaviour not measured.
      force/torque) and `CharacterJoint`'s swing/twist limits (220 in the data). `PhysicsBridge.SyncJoints` creates the Godot
      joint once both bodies exist: `CharacterJoint` → `ConeTwistJoint3D` (cone = the tighter of swing1/swing2, twist =
      high−low), `HingeJoint` → `HingeJoint3D` (limits + motor), `FixedJoint` → a locked `ConeTwistJoint3D`, with
      `ExcludeNodesFromCollision = !enableCollision`. `SpringJoint` has no Godot 3D equivalent (skipped); break force/torque are
      not modelled (Godot exposes no joint impulses). Ragdolls need a run.
- [x] **`Rigidbody`** — a Godot `RigidBody3D` per Unity Rigidbody owns the GameObject's collider shapes: mass/drag/ **Verified 2026-11-27** (`--cw-selftest`, bay7): a dropped cube with a Rigidbody falls (y 7.24 -> 5.16, velocity (0,-6.2,0)); 242 bodies in bay7.
      angularDrag/useGravity/isKinematic/constraints (axis locks)/collisionDetectionMode/centerOfMass drive it, `velocity`/
      `angularVelocity` read and write it, `AddForce`/`AddTorque`/`AddForceAtPosition`/`AddExplosionForce` apply real impulses
      (per `ForceMode`), `Sleep`/`WakeUp`/`IsSleeping` map to `Sleeping`, and simulated bodies write their transform back
      (`SyncRigidbodies`). Unity's PhysX 2.8 sleep thresholds are Godot's own.
- [c] **`PhysicMaterial`** (156 in data) — `frictionCombine`/`bounceCombine` are read too, and every collider now sets a Godot Run evidence (bay7): 1090 of 1589 colliders carry a PhysicMaterial (e.g. 'concrete' dynamic 1, bounce 0.1); combine modes not measured.
      `PhysicsMaterial` on its body (`Friction` = dynamic friction, `Bounce` = bounciness). Unity's static friction and the
      PhysX combine modes cannot be expressed: Godot has one friction value and its own combine rules.
- [c] Grenade/launcher projectiles — closed as no shim gap: `ServerEntity` sets `rigidbody.velocity` and explodes from a
      3 s timer (`GrenadeExplosion`), which the Rigidbody bridge (velocity, gravity, transform sync) fully supports; no
      collision callbacks are used. Needs a run to see the throw/explosion.
- [c] `WheelCollider` — closed: 0 components in the data and 0 references in `src/Game`+`src/Lib`.

### F. Audio
- [c] **`AudioReverbZone`**: the loader mapped class **164** (AudioReverbFilter) instead of **167** (14 zones in the data);
      fixed, fields read, and the zone is applied as `AudioEffectReverb` on a "Reverb" bus by AudioListener distance
      (full inside `minDistance`, faded at `maxDistance`). The Unity→Godot parameter mapping is an approximation (documented
      in PROGRESS §Audio).
- [c] **`AudioLowPassFilter`** (InputAudio.cs:200) — 1 game caller (`ClientNetPlayer.Contusion`: flashbang muffle, added to the
      camera with the AudioListener, cutoff 1000 → 22000 Hz). A filter on a GameObject that has an AudioSource now filters only
      that source: the source's player is routed through its own bus with one `AudioEffectLowPassFilter`, cutoff following the
      filter each frame (also when the filter is added after the player exists). A filter anywhere else (the camera/listener)
      keeps the Master-bus low-pass (enabled while any such filter exists; `lowpassResonaceQ` not mapped).
- [c] **Unity rolloff curves**: Logarithmic (engine inverse distance, `minDistance/d`) and Linear/Custom (per-frame volume in
      `AudioBridge.SyncRolloff`, Custom from the serialized `rolloffCustomCurve`). Doppler: 3D players now use Godot's
      `IdleStep` doppler tracking when `dopplerLevel > 0` (272 of 273 sources; the one with 0 stays off). Godot has no
      per-source doppler scale, so `dopplerLevel` values other than 0/1 are not scaled.
- [x] `AudioClip.GetData`/`SetData` — `WinterScript` builds the snow-footstep variants from the normal ones (reads the PCM of **Verified 2026-11-27** (`--cw-selftest`, interchange): GetData on citywind_loop_stereo (318214 samples, 2 ch, 44.1 kHz) returns data, peak 0.126 (SetData not exercised).
      both clips and writes the mix back into the walk clip). PCM is mixed out of a Godot `AudioStreamPlayback` once and
      cached (`AudioStreamWav` data is read directly); `SetData` rebuilds the clip as an `AudioStreamWav` used by the next
      `Play()`. Clips whose PCM cannot be decoded keep returning false, so `SetData` is ignored for them (no silent audio).
      `AudioSource.GetOutputData/GetSpectrumData` closed: 0 callers in `src/Game`+`src/Lib`.
- [x] **`AudioListener.pause`** (used by the pause menu and loading) — pauses every AudioStreamPlayer created by the audio **Verified 2026-11-27** (`--cw-selftest`, interchange): toggle round trip.
      bridge (playback position kept); `AudioSource.Pause(true)` sources stay paused on resume, and players created while
      paused start paused. `AudioListener.volume` already drives the Master bus.

### G. GUI (IMGUI)
- [c] **IMGUI window APIs** — closed: `GUI.Window`/`GUILayout.Window` have 0 callers (the game draws its forms itself), so
      `FocusWindow`/`BringWindowToFront/Back`/`UnfocusWindow`/`DragWindow` have nothing to act on (`Form.Show/Hide` call them).
      Also closed: `GUIStyle.DrawCursor`, `GUI.ScrollTo`, `GUILayout.FlexibleSpace`, `GUIUtility.QueryStateObject` — 0 callers.
- [c] `Font.RequestCharactersInTexture` — closed: 0 callers in `src/Game`+`src/Lib` (fonts are drawn by `GUIRoot` through Godot).
- [c] Rating tab: unrecorded rating types (`getrating`, `getSeasonRating`, `getClanRating`) now load as a valid empty table
      from the local data server (recorded responses, where present, are still used), so the tab finishes loading instead of
      showing the error popup.

### H. Networking (legacy Network API on the in-process loopback)
- [c] **`Network.CloseConnection`** — drops the target from `connections` and fires `OnPlayerDisconnected` (server) /
      `OnDisconnectedFromServer` (that client). Note: every caller filters by `Network.connections`, which the offline loopback
      never fills, so the path is normally unreachable.
- [c] **`NetworkView.SetScope`** — per-player relevance; the loopback has one receiver, so its flag suppresses that view's
      RPC delivery. Callers (`BaseServerGame`, `eNetworkView`) also loop over `Network.connections` (empty offline).
- [c] **`Network.SetSendingEnabled` / `SetReceivingEnabled`** (141-143) — `eNetwork.cs`, `BaseRpcNetPlayer.cs` (level-load gating):
      per-group (and per-player/group) flags consulted by `NetworkView.RPC` before the loopback delivers, default all enabled
      like Unity (the loopback delivers once, so the local player is both sender and receiver).
- [c] **`Network.SetLevelPrefix`**, **`RemoveRPCs`/`RemoveRPCsInGroup`/`DestroyPlayerObjects`**, **`GetAveragePing`/
      `GetLastPing`/`HavePublicAddress`/`Ping`** — closed: the loopback buffers no RPCs (nothing to remove), view IDs come from
      a monotonic process-wide counter and `Find` only matches live views (a level prefix cannot collide), and the ping
      values are the documented loopback constants (0 / false, `Ping` completes at once).
- [c] **`MasterServer`** (RequestHostList/RegisterHost/UnregisterHost/ClearHostList; `Peer.cs`, `HttpMasterServer.cs`) —
      the Unity API stays empty; the game uses `HttpMasterServer`, so the offline data server now answers its host-list
      requests (`?action=gethosts`, `ms/?action=list`) with `{"updated":true,"hosts":[]}`, which sets
      `Peer.GamesListLoaded` instead of leaving the browser waiting for a server that cannot answer. Hosting yourself is the
      offline `ShowCreateServer` flow (PLAN I).

### I. Game flow and server data (offline)
- [x] **Team modes** — verified 2026-11-28. Target Designation on bridge (team-select AUTOSELECT, solo): MATCH START, admin match end
      -> `match_result` (server probe) -> next round 30 s later (`matchResultTime`, state `alone`); MatchEnd runs the side swap
      (`ChooseTeamFromServer` to every player) and the win/loss flags (`Stats.IsWinner`) before printing "MATCH END". Results
      screen on base: duration, kills/deaths, map EXP rate, players table, countdown to the next match. A second "MATCH START"
      line is not printed again because the game's console folds repeated messages into a counter. Two real teams (a non-trivial
      win/loss) need two clients on a team map (mp_fight is deathmatch). Found on the way: bridge's water (GLSL FX/SimpleWater4
      w300/w500) never compiled (`_WorldSpaceCameraPos` is vec3 in Unity's GLSL; generator fixed).
- [x] `n_maxMatches` run-out → `Peer.IsClosing` → `Main.Quit`/disconnect path: no code gap found (`StopOnQuit` calls **Verified 2026-11-27** (bay7, maxmatches 1 + admin match end): ServerRestarting notice → profile save → disconnect + unload to the menu (listen host; only a dedicated server exits).
      `Main.Quit` once `OnMatchesEnded`); new test switches `--cw-maxmatches` / `--cw-matchtime` (passed through by
      `run_match.sh` as `CW_MAXMATCHES`/`CW_MATCHTIME`) shorten a run to a few matches or force a round end by time so the
      path can be verified.
- [x] **interchange, old_sawmill, bridge**: re-test with team selection (terminal's "did not start" was the test harness: **Done 2026-11-27**: all three reach MATCH START (interchange 57.6 s, old_sawmill 62.3 s, bridge 58.6 s) after the AUTOSELECT fix; bridge renders correctly; old_sawmill exposed the transposed-heightmap bug (fixed, see PROGRESS).
      `run_match.sh` never picks a team on team maps).
- [x] `_tools/run_match.sh`: on team maps (`CW_TEAM=1` or a name in `CW_TEAMAPS`, default interchange/old_sawmill/bridge/ **Verified 2026-11-27** (`--cw-selftest`, interchange): AUTOSELECT position corrected to (585,551) and repeated clicks; all three team maps reach MATCH START.
      interchange_dm/old_sawmill2) it now also clicks AUTOSELECT — `SpectactorGUI.TeamChooseWindow`'s `gui.Button(new
      Vector2(158,370))` with a 64 px texture, i.e. the screen centre (190,402) at the 1366x768 reference (shifted for
      `CW_RES=1024`). Harness only.
- [c] Server-decided actions: `skillRent`/`skillUnlock`, `reset_skills`/`reset_skillscr`, GP `premiumWeaponUnlock`,
      `spinRoulette` and `customization/player/main_load` are answered locally (`WebArchive.LocalDataServer`) in the shapes
      the handlers read: skill unlock with the current currencies (then the profile is stored), reset clears the client's
      skill flags, premium unlock answers as a normal CR unlock (`UnlockWeapon` then deducts client-side), roulette returns
      the first CR prize (`"index":"cr0"`), customization returns empty `mod_info`/`weapon_info`/`load`/`load_suits`/
      `rarity_colors` containers. Also answered locally: the state-free writes (`customization/player/save`, `save_suits/*`,
      `set_*`, `camo/*`, `mod/buy/*`, `suspecter/report`, `ladder/skill/*`) as `{"result":0}`, `vote` (result + votes+1 and the
      current repa), `wl_list` (empty), `wl_add`/`wl_remove`/`ban` (result 0). Approximations (no recorded server choices)
      documented in PROGRESS.
- [x] Bot profiles — closed by data: bots load `idload&user_id=-999`, which no recording contains (the live server's bot profile
      is unknown, AGENTS.md rule 2), so the local data server answers with the recorded player profile. Their standing still is the
      original's design: `BotNetPlayer.LateUpdate` feeds `PlayerInput.Current.Save()` into the bot (dev bots mirror local input).
- [c] Offline play entry: the main menu's **QuickPlay** in offline mode already opens the game's own "Create a game" window
      (`MainGUI`, documented in PROGRESS §2) — that is the offline entry (no online server list exists offline).

### J. Verification owed (only when the user asks for runs)
- [ ] A person playing in a window (all tests so far are scripted Xvfb runs).
- [ ] All 25 maps and all downloaded weapons in a match.

---

### Done (verified)
- Math types (UnityCsReference semantics); player loop (Awake…Destroy, Invoke, coroutines); scene/prefab loader (YAML→JSON,
  GUID refs, additive levels); ProjectSettings (layers, tags, timestep, collision matrix, input axes); asset bundles/WWW
  from the local CDN mirror; QualitySettings levels + SetQualityLevel.
- Unity quit sequence: OnApplicationQuit + unload on Application.Quit / window close / --cw-quit (2026-11-27).
- Missing `<map>_add` level: same as the original (404 on the CDN; Unity's "couldn't be loaded" message, game continues).
- Rendering: glb binding (MeshRenderer/SkinnedMeshRenderer); Deferred Lighting from the compiled ARB programs; forward
  base/unlit/fixed-function; lightmaps (single/dual, runtime switching); terrain first pass + Nature/Terrain/Diffuse;
  skyboxes; fog; cameras (depth order, overlays, target textures); image-effect pipeline (Blit, temp RTs, OnRenderImage;
  FXAA GLSL); camera depth texture for scene shaders (soft particles); built-in meshes; texture sampling and mip settings;
  DXT5nm normal maps; fix_alpha_border off + static batching (training MAE 2.00); realtime directional shadows.
- Particle shaders (Additive, Alpha Blended, Additive W, Additive (Soft) 2-pass, AlphaTest, pass fog); legacy particles not needed.
- Legacy Animation (Hermite curves, layers, blending, CrossFade; 1st/3rd person and weapon clips).
- Colliders → Godot bodies, raycasts incl. triggers, CharacterController; grounded movement; bullets hit bots.
- AudioSource 2D/3D, volumes, listener.
- IMGUI (styles, skins, layout, 9-slice, rich text, clip groups); every main-menu screen opens.
- Legacy Network loopback + listen server; host from the menu; bots; recorded API + local profile store; DM match to the
  results screen and into the next match (timer and admin end, with a kill); profile save points as in the decompile.

---

## Native-Godot migration plan (was NATIVE_PLAN.md)


> 2026-11-28: phases 1-4 are done (see [REWRITE](#rewrite-status-by-area-was-rewritemd)). Paths `src/UnityShim/<Bridge>.cs` below now live in `src/Port/<area>/` (AGENTS.md "Layout").

Today the decompiled game (`CW_Godot/src/Game`, 866 files / ~114k lines) runs unchanged on a Unity API emulation
(`CW_Godot/src/UnityShim`, 29 files / ~11.7k lines). This plan replaces the emulation with native Godot in four
phases. Each phase ships on its own and must pass the regression gate before the next one starts.

Game use of Unity APIs (grep of `src/Game`, 2026-11-27): IMGUI 204 files/3247 uses · Material/Shader/Renderer 71/847 ·
Transform 97/726 · Animation 73/556 · GetComponent 86/413 · coroutines 56/201 · WWW/AssetBundle 34/194 ·
networking 13/161 · physics 25/150 · Input 42/214 · PlayerPrefs 4/22.

Rules that still apply in every phase (AGENTS.md): **invent nothing** (every value comes from the decompile/Unity data),
offline only, keep `archive.jsonl` private, run only under `xvfb-run` with `--rendering-driver opengl3`.
A port changes APIs, never numbers or behaviour.

### Regression gate (run before and after every item; results go in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd))
1. Build: `cd ~/Desktop/CW/CW_Godot && dotnet build 2>&1 | grep -E ' error |Error\(s\)'` → `0 Error(s)`.
2. Single player, both test maps (bay7 local, bay5 CDN):
   `CW_MAP=bay7 ~/Desktop/CW/_tools/run_match.sh --cw-render-from "@MATCH START+3" --cw-shot "@MATCH START+9:$OUT/bay7.png" --cw-quit "@MATCH START+10" > $OUT/bay7.log 2>&1`
   - Compare with the baseline shot: `python3 -I ~/Desktop/CW/_tools/compare_frames.py base/bay7.png $OUT/bay7.png --diff $OUT/bay7_diff.png`.
     Mean error must not rise above the baseline-vs-baseline noise (take two baseline shots to measure it). Look at the image.
   - `grep -E 'ERROR|Exception' $OUT/bay7.log | sort | uniq -c | sort -rn | head`: no new lines vs the baseline log.
3. Multiplayer: `~/Desktop/CW/_tools/mp_test.sh bay7 $OUT` (client spawns, `idsave` in `$OUT/backend.log`) and
   `~/Desktop/CW/_tools/mp_fight.sh bay7 $OUT` (kill + `MatchEndFromServer` in the client logs, both profiles saved).
4. Commit each item separately (`git add -A && git commit`), message = item id + one line.

---

### Phase 1: content to Godot assets (no game-code changes) — instructions for the agent doing it

**Goal:** stop rebuilding content at runtime. Today the loader parses Unity JSON, loads CDN textures with
`Image.LoadFromFile` and builds materials on every load. After phase 1 the content is pre-built Godot resources, and
the game sees exactly the same Unity objects, fields and pixels as before.

**Hard limits for phase 1:**
- Don't touch `src/Game/` (AGENTS.md rule 1 still applies in this phase).
- The game still receives `UnityEngine.GameObject`/`Component` instances with every serialized field set before any Awake
  (see the `UnityLoader` header comment). Phase 1 changes where the data comes from, not what the game gets.
- Generated output is produced by tools in `_tools/`. Never hand-edit it, and never hand-edit `shaders/gen`.
- If AssetRipper output is wrong, fix the fork (`_tools/AssetRipper_src`, its own git repo), not the result.
- Don't re-import the whole Godot project or re-export all assets unless the item needs it, and say so in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd).

**Where things are now (read these first, only the parts you need):**
- `src/UnityShim/UnityLoader.cs`: `LoadFile(jsonRel, asPrefab)` and `Asset(guid, fileID, type)`. It parses
  `CW_Godot/data/unity/**/*.json` (made by `_tools/unity_to_json.py`), cached per file as `JsonElement`s, plus `guid_index.json`.
- `src/UnityShim/SceneVisuals.cs`: binds meshes from `res://assets/scenes|maps/**.glb` (already Godot-imported) and builds
  the terrain splat/alphamap textures at load (around line 140-185).
- `src/UnityShim/Assets.cs`: Texture2D/Material/Mesh. `Mesh.LoadGlbAttributes` reads normals/uv back from glb surfaces
  (UV convention notes at line ~307).
- `src/UnityShim/GeneratedShaders.cs` + `shaders/gen/**` (from `_tools/arb2gd.py`): how a Unity material maps to a Godot
  ShaderMaterial.
- `src/Port/LocalContent.cs`: CDN content from `Unity/_cdn` (mirror) and the original install's Cache. Textures go through
  `Image.LoadFromFile` (line ~187), so they are never Godot-imported (no VRAM compression, no mip import settings).

**Items (do them in order; each is a commit):**
- [x] **1.0 Baseline.** Before any change, take the gate's screenshots and logs (two shots per map for the noise level) into
      `~/Desktop/CW/_baseline/` (gitignored). Record load times from the logs: `[game Xs] LoadLevel Finished` and
      `LoadLevel loaded all content`. Add a [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) entry with the numbers.
- [x] **1.1 Profile the load.** Add a `--cw-loadprofile` dev switch (CWBoot) that times `UnityLoader.LoadFile`, `Asset()`,
      `SceneVisuals` binding, material creation and LocalContent texture loads, and prints a summary per category.
      Pick the next items by what dominates; the order below is a guess.
- [x] **1.2 Pre-parsed scene data.** A tool (`_tools/bake_unity_data.py` or a C# editor-less tool) converts each
      `data/unity/**/*.json` to a compact pre-resolved form (e.g. MessagePack or Godot binary `Resource`), with guid/fileID
      references already resolved to indices. `UnityLoader` reads that form when it exists and the JSON otherwise.
      Check: the same objects, components and field values as the JSON path. Add a `--cw-selftest` case that loads one scene
      both ways and compares every serialized field.
- [x] **1.3 CDN textures as imported Godot textures.** A tool copies the PNG/texture content LocalContent uses into
      `res://assets/cdn/**` with import settings taken from the Unity texture importer data (filter, wrap, mips, sRGB; source
      `_tools/godot_import_settings.py` already does this for the other assets). LocalContent loads `res://` textures when present.
      Check: screenshot diff on bay5 (CDN map) and the weapon/camo icons in the menu.
- [ ] **1.4 Materials as resources.** Bake each Unity `.mat.json` to a ShaderMaterial `.tres` (shader from
      GeneratedShaders' mapping, every property from the .mat). The shim's `Material` loads the `.tres` and keeps its
      Unity-side property table (game code reads and writes properties by name; that must keep working, including
      `Shader.SetGlobal*` fallbacks, Assets.cs:225).
- [x] **1.5 Terrain textures baked.** The splat/alphamap textures SceneVisuals builds at load are written by a tool as
      imported textures and loaded instead. Check: terrain screenshot diff on bay5.
- [ ] **1.6 CDN bundles as Godot packs (optional, only if 1.1 shows bundle reads matter).** Pack each CDN level/weapon
      bundle's converted content into a `.pck` that LocalContent mounts with `ProjectSettings.LoadResourcePack`.

**Done when:** load time is measured lower than the 1.0 baseline, every gate check passes on bay7 and bay5, and [PLAN](#plan-and-open-items-was-planmd)/
[PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) are updated. Report: what changed, load time before/after, gate results.

---

### Phase 2: native nodes under the bridges (no game-code changes)
- 2.1 Physics: `Physics.cs`/`PhysicsBridge.cs` → plain Godot bodies/shapes with Unity layers mapped to Godot layers/masks
  (layer collision matrix from `data/project_settings.json`); raycasts through `PhysicsDirectSpaceState3D` only.
- 2.2 Audio: `InputAudio.cs` AudioSource → `AudioStreamPlayer3D`, with Unity's rolloff curves mapped (custom curves → `attenuation_model` + curve where possible; document the gaps).
- 2.3 Particles: `ShurikenParticles.cs` → `GPUParticles3D` + `ParticleProcessMaterial` for prefabs whose modules map
  one-to-one; the CPU simulation stays for the rest (list which in [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd)).
- 2.4 Lights/shadows/camera bridges: remove per-frame copying where a Godot node property can be set once and updated on change.

### Phase 3: port the game code, one subsystem at a time (rule 1 lifted for the subsystem being ported)
Order, smallest and most isolated first. Each step: rewrite the callers in `src/Game` to Godot APIs, delete the shim
part they used, run the gate.
1. Networking (13 files): `NetworkView`/`[RPC]`/`OnSerializeNetworkView` → Godot `MultiplayerAPI` + ENet (`@rpc` methods,
   `MultiplayerSynchronizer` or explicit state packets). Keep the message set and rates the game defines.
   **[x] gate passed** (branch `native-3.1-net`): `src/Port/Net/GameNet.cs` = ENetMultiplayerPeer with explicit packets
   (per-node `@rpc` needs game objects as nodes, step 6).
2. HTTP/storage: `WWW` → `HttpRequest`, AssetBundle → `ResourceLoader` (phase 1 packs), `PlayerPrefs` → `ConfigFile`.
3. Input: `Input.GetAxis/GetKey` → `InputMap` actions from `data/project_settings.json` InputManager axes.
4. Coroutines → `async`/`await` with `SceneTreeTimer`/`ToSignal`, same timings.
5. Animation: legacy `Animation` → `AnimationPlayer`/`AnimationTree` (layer and additive blending as Unity legacy).
6. Component model: `MonoBehaviour` → Node scripts, `GetComponent` → node references; Unity message order
   (Awake/OnEnable/Start/Update/LateUpdate/FixedUpdate) → `_EnterTree`/`_Ready`/`_Process`/`_PhysicsProcess` with the
   same ordering guarantees the game relies on.
7. GUI: IMGUI (`OnGUI`, 204 files) → `Control` scenes, one form at a time; the IMGUI emulation stays until the last form is ported.

### Phase 4: coordinates (last; may be skipped)
Game logic is in Unity's left-handed space; the bridges mirror x. Only after phase 3: switch game math to Godot space
and delete the conversions (`Transform.ToGodot`, `PhysicsBridge`, `CameraBridge`, `SceneVisuals`, `LightBridge`,
`ImageEffects`). Highest risk, lowest payoff: decide when phase 3 is done.

### Phase 5: game code off the UnityEngine surface (2026-11-28)
Phases 1-4 left the game (`src/Game`) calling a `UnityEngine` API surface (`src/UnityShim`, ~4.1k lines) over native code
(`src/Port`). Phase 5 rewrites the game's call sites to Godot (or a Port service when Unity semantics need code, e.g. the
console log callback) and deletes each surface part once nothing uses it. Rule 1 is lifted only for the call sites of the
item in hand; behaviour and numbers stay identical. Order: smallest and most mechanical first, IMGUI and math types last.
Each item: compile, gate (quick gate per item, full gate per batch), commit `5.N: ...`.
- [c] **5.1 Editor-only calls out.** `OnDrawGizmos*`/`Gizmos.*`, `Debug.DrawLine/DrawRay/Break` never run in a Unity player;
      delete them from the game and the surface (`Gizmos`, `Debug.Draw*`).
- [c] **5.2 PlayerPrefs → `CW.Port.Prefs`** (Godot ConfigFile, same file and keys); delete `UnityEngine.PlayerPrefs`.
- [c] **5.3 SystemInfo → Godot** (`OS`, `RenderingServer`) at the call sites; the fixed capability values the surface
      returned move to the call sites as constants with their source comment; delete `SystemInfo`.
- [c] **5.4 Application, part 1:** isEditor/isWebPlayer/isPlaying folded to their standalone values, ExternalCall/ExternalEval (web player only, no-ops) removed, OpenURL → `OS.ShellOpen`. Left for 5.7: targetFrameRate (Unity -1 semantics), Quit, paths, level loading, RegisterLogCallback.
- [c] 5.5 Debug.Log* → `CW.Port.Log` (game + Port; same callback/stack/Godot output). `UnityEngine.Debug` stays as a forwarder for src/Lib.
- [c] 5.6 Input → `CW.Port.GameInput` (the Unity Input logic moved to Port unchanged: NativeInput key state, InputManager axes, mouse); `UnityEngine.Input` deleted (only IMECompositionMode enum left).
- [c] 5.7 Time → `CW.Port.GameTime` (realtimeSinceStartup in the game = Godot ticks), Screen → `CW.Port.Display`; `UnityEngine.Time`/`Screen` are forwarders for src/Lib. Left: targetFrameRate, Quit, paths, level loading (Application part 2).
- [c] 5.8 WWW → `CW.Port.WebRequest`, WWWForm → `CW.Port.WebForm`, ContentResolver → `CW.Port` (moved unchanged; coroutines still wait on isDone). Left: AssetBundle/Resources (Unity Object types the loader builds; with 5.10).

#### Remaining (2026-11-28, after 5.1-5.8 on branch `native-5`; surface then 3,829 lines in `src/UnityShim`; after 5.10-5.12 `src/UnityShim` is gone)
Status of 5.1-5.8: built and smoke-tested (bay7/bay5 runs, mp_test, mp_fight passed); the full screenshot gate at 1024x768
was not re-run, and nothing is merged to `main` or pushed yet. Counts are game call sites (`src/Game`).
- [c] **5.4b Application, part 2** → `CW.Port.App` (targetFrameRate now returns the stored value incl. -1 as Unity does; Quit,
      dataPath, runInBackground, backgroundLoadingPriority, LoadLevel*Async); RegisterLogCallback → `CW.Port.Log`. No game
      `Application.*` left; `UnityEngine.Application` forwards for src/Lib.
- [c] **5.9 Coroutines/Invoke → async.** `async CW.Port.Routine` (`Port/Runtime/Routine.cs`, custom AsyncMethodBuilder) replaces
      the 82 game IEnumerator coroutines; `await CW.Port.Wait.Frame/Seconds/EndOfFrame/FixedUpdate`, `await routine/WebRequest/
      AsyncOperation`; resumes in the same UnityRuntime slots with the old scheduler's readiness rules; stopped on StopAll/
      OnDisable/destroy. Invoke/CancelInvoke/IsInvoking → `CW.Port.Invokes` (string names kept: some are data). The IEnumerator
      scheduler, MonoBehaviour.StartCoroutine/Invoke* and Coroutine/WaitFor* are deleted. Two bare `LoadAllAsync();` calls
      (IEnumerator never started = no-op in Unity) were removed so they stay no-ops. selftest "waits" 35/35 on Unity's frame.
- [c] **5.10 Component model → `CW.Port`.** Object/GameObject/Component/Behaviour/MonoBehaviour/Transform, the engine
      components (Physics, Animation, Audio, Camera, Light, Renderers, ParticleSystem), Material/Shader/Mesh/Texture*/
      AssetBundle/Resources/LayerMask: every type of the former `src/UnityShim` moved to `src/Port/Engine/` and every Port
      partial out of `namespace UnityEngine`, all into `namespace CW.Port`. Their behaviour needs Port code (fake null, message
      dispatch, component lists over nodes, Unity physics/audio/animation semantics), so no game call site maps 1:1 to a Godot
      API; the game imports `CW.Port` (562 files: `using UnityEngine;` → `using CW.Port; using CW.UI;`, 97 `UnityEngine.Object`
      etc. → `CW.Port.*`). Type-name lookups follow: `UnityRuntime.ResolveType` maps `UnityEngine.X`, Utility.PrintHierarchy
      still names engine components `UnityEngine.<type>` as Unity did.
- [c] **5.11 Math types.** Every Mathf member whose Port implementation is a pure forward to Godot (Sin/Cos/Tan/Atan,
      Sqrt, Abs, Pow, Ceil/Floor/Round, Ceil/Floor/RoundToInt, Clamp: 230 game call sites) is now called as `Godot.Mathf`
      directly (identical by construction; selftest "math" checks the Port side against Unity's formulas). The rest stay
      Port types/members in `CW.Port` because Godot differs: Mathf.Min/Max (NaN/-0 order), Lerp (Unity clamps t), Clamp01,
      Sign (Unity: 0 → 1), Log(f, p), PerlinNoise, SmoothDamp; Vector2/3/4 and Quaternion (normalize epsilon 1e-5,
      approximate `==`, clamped Lerp, Euler order, Unity space at the game edge), Color (approximate `==`, clamped Lerp,
      Unity constants such as grey 0.5), Rect (xMin/xMax setters), Matrix4x4, Bounds, Ray, Plane, AnimationCurve, Random
      (Unity's xorshift sequence).
- [c] **5.12 IMGUI → Control forms.** The drawing was already native (REWRITE 3.7: every form draws through `CW.UI.UiDraw`
      onto Godot Controls; no `OnGUI()` callback, `GUI.Label/Button/...` or `GUILayout` call was left). The IMGUI vocabulary
      that remained is now the native UI's own: the game's 33 `OnGUI(x, y, ...)` sub-widget draw helpers are `DrawAt(...)`;
      `GUI.enabled/skin/color/depth/matrix` → `CW.UI.UiState` (read by UiDraw when it builds the Controls); GUIStyle/
      GUIStyleState/GUIContent/GUISkin → `UiStyle/UiStyleState/UiContent/UiSkin`; GUILayout/GUILayoutOption/GUIUtility →
      `UiLayoutOptions/UiLayoutOption/UiUtility` (src/Port/UI/GUI.cs, namespace CW.UI).
- src/Lib (user OK 2026-11-29): its files import `CW.Port` instead of `UnityEngine`; Debug.Log* → `CW.Port.Log`
      (with the ignored-context overloads), `Application.isPlaying` and the SystemInfo capability checks → `true` (the
      standalone values, as 5.3/5.4 did in the game), `UnityEngine.Random/Object` → `CW.Port`. Nothing else changed in Lib.
      `namespace UnityEngine` no longer exists in the source (no forwarders, no aliases).

#### Cleanups found in 5.1-5.8
- [x] Dead `if (false)`/`if (true)` branches from 5.4: removed (none left; the two `|| true` left are decompiler/REWRITE 3.7 code).
- [x] `network argument type Int32[]`: GameNet had no int[] argument (ClientNetPlayer SendAdditionalData); added (type 15).
  DevHarness NREs (Peer.ServerGame/ClientGame read before the Peer singleton exists) guarded. mp_fight: both gone.
- [x] `BannerGUI.Draw` NRE on the killed client in mp_fight (an original-game bug; fixed with the user's OK: the mods line is skipped while `KillerEntity.Ammo` is null). The killing blow ends the match (test
  frag limit 1), MatchEndFromServer despawns the killer's player object in that frame (probe: KillerEntity alice, Ammo null,
  PlayerObject null) and the killcam banner still dereferences `KillerEntity.Ammo`; the decompiled code is unchanged there.
- [x] Keepalive `InvalidCastException` (Int32 → Boolean, every 5 min; an original-game bug, fixed with the user's OK: `Convert.ToBoolean`). The live server's recorded reply is
  `{"result":0,"data":1}` and StandaloneKeepaliveRequest does `(bool)dictionary["data"]` (unboxing an int as bool throws on
  Mono too).
- [x] Dedicated server (fixed with the user's OK: the ClientGame fields are skipped while it is null): `RadarGUI.OnConnected` threw at `Peer.ClientGame.AllPlayers` (ClientGame is null there; pre-phase-5,
  decompiled code unchanged; no original dedicated binary to compare). No effect: what it skips is client GUI (the later forms'
  OnConnected, `Loader.IsGameLoaded`, read only by LoadingGUI) and the rest of InitializeGame is `!Peer.Dedicated`-only.
- Merge `native-5` → `main` after a full gate; sync the public repo (`~/Desktop/CW-godot-port`, see memory note) if wanted.

---

## Rewrite status by area (was REWRITE.md)


The rewrite list below is done (2026-11-28). The game code (`src/Game`) still calls the `UnityEngine` API; that API is now a
surface (`src/UnityShim`) over native Godot code (`src/Port`): objects are nodes, scripts run as node callbacks, physics, audio,
animation, UI, network and HTTP are Godot's. The pre-rewrite shim is tag **`shim-checkpoint`** (`de38b39`).
Rules that applied (AGENTS.md / [NATIVE_PLAN](#native-godot-migration-plan-was-nativeplanmd)): invent nothing, same numbers and behaviour, regression gate after each item
(build, bay7+bay5 shots vs `_baseline/`, `mp_test.sh`, `mp_fight.sh`), one commit per item.
Markers: `[ ]` open, `[c]` compiles, `[x]` gate passed.

### Status by area (2026-11-28)
| Area | Status |
|---|---|
| Network | Done. Godot ENet + multiplayer RPCs on a fixed `Net` node (3.1, 3.6e); Ping as ICMP with Unity semantics (3.8). |
| Gameplay runtime | Done. Objects are Godot nodes, scripts run on node callbacks, Invoke/coroutines on Godot timers, input on the InputMap, math is Godot math in Godot space (3.3-3.6, 4.1). |
| Animation | Done. 1:1 with Unity: clips sampled from Godot Animations, Unity's blend in Godot types on AnimationHost nodes (3.5). |
| Physics | Done. Godot bodies and queries (2.1). |
| UI | Done (3.7). League window not verifiable offline (live `ladder/info` answered 500, no recorded body). |
| Rendering | Done (2.4). Bridges write Godot state only on change (shader globals, cameras, viewports, lights, shadow/depth cameras), shared light scan, renderer/terrain registries; per-frame image effects stay per frame by nature. |
| Audio | Done (2.2). Fixed silent 3D audio (no listener); Unity 4 rolloff exact on every 3D player; writes on change. |
| Particles | Done (2.3) by decision: CPU simulation kept for every module (none maps 1:1 to GPUParticles3D). Open in PLAN C: sub-emitters (3 systems). |
| Content/loading | Mostly done. 1.2 baked scene data, 1.3 imported CDN textures, 1.5 baked terrain (done earlier, markers were stale); 1.6 closed (not needed). 1.4 done as shared materials (-51% materials). |
| HTTP/storage | Done (3.2). Godot HTTPClient for all HTTP, async WWW over the network, PlayerPrefs on ConfigFile. |
| Leftovers | Done (3.9 reviewed; dev harness split into Port/Dev). Known gaps: anisotropic filtering, display mode list. |

### Content / loading (NATIVE_PLAN phase 1)
- [x] 1.2 Pre-parsed scene data (commit 2f2d714; selftest "baked data" 172,816 nodes 0 mismatches): `UnityLoader.cs`, `JVal.cs`, `Levels.cs`
- [x] 1.3 CDN textures as imported Godot textures (def7a1f, 36cd008): `Assets.cs`, `Port/LocalContent.cs`
- [x] 1.4 Materials as `.tres` ShaderMaterials: `Assets.cs`, `GeneratedShaders.cs` — done as shared materials instead (user choice 2026-11-28):
  renderers share one generated ShaderMaterial when everything Fill writes for them is equal (Unity material = Unity's
  sharedMaterial; variant; lightmap texture; UV1-lightmap flag; u_layer; u_lightmap_st). Godot instance uniforms were tried
  first (tests/instance_uniform.gd: they work in Compatibility) but the global instance buffer holds 4096 vec4 slots on this
  hardware (64 KB UBO) and a level has more renderers ("Too many instances using shader instance variables"). Shaders with
  u_radius (fixed-function lights, refilled from the renderer's bounds) stay per renderer. bay7: 1393 builds -> 480 shared
  materials reused 705 times + 208 unshared (688 materials, -51%). A `.tres` bake was not done: most uniforms come from
  runtime state (Shader.SetGlobal fallbacks, CDN textures, quality), the static part would save < 0.85 s.
- [x] 1.5 Terrain splat/alphamaps baked (03cd423): `SceneVisuals.cs`, `TerrainDetails.cs`
- [x] 1.6 closed, not needed: the 1.1 profile shows bundle reads do not matter (CDN textures ~1.0-1.4 s of a 26 s load; scene object build dominates). CDN bundles as Godot packs (only if 1.1 timings show bundle reads matter): `Assets.cs` (AssetBundle/WWW)

### Engine bridges → native nodes (phase 2)
- [x] 2.1 Physics: `Physics.cs`, `PhysicsBridge.cs` → Godot bodies/shapes, layers/masks from the layer matrix, `PhysicsDirectSpaceState3D`
  Done: colliders/rigidbodies/CharacterController are Godot StaticBody3D/Area3D/RigidBody3D/CharacterBody3D with layers/masks from the layer matrix; Raycast/SphereCast/Overlap* are PhysicsDirectSpaceState3D queries; Godot space since 4.1b-2 (axial vectors and hinge limits mirrored). `Physics.cs` stays as the Unity API the game calls (game code unchanged, AGENTS.md rule 1). Gate: mp_fight (hits, kill, MatchEnd).
- [x] 2.2 Audio: `InputAudio.cs` (AudioSource part) → `AudioStreamPlayer3D`, Unity rolloff mapped
  Done 2026-11-28: found 3D audio silent (no listener: Godot hears 3D players only through a camera in an audio-listener
  viewport; the camera renders in the Screen SubViewport). Now an AudioListener3D in ImageEffects.Screen posed like the Unity
  AudioListener component (AudioBridge.SyncListener). Unity 4 rolloff (Logarithmic min/d held beyond maxDistance, Linear,
  Custom curve) is every 3D player's volume, one-shots included (they ignored rolloffMode); Godot attenuation off (its inverse
  model caps at +3 dB, cuts to silence past max_distance and adds a distance low-pass). Volumes and reverb written on change.
  Selftest "audio listener": the same clip 3D -200 dB (silent) -> -23.1 dB, 2D -24.5 dB. Panning is Godot's (FMOD's is not
  reproducible). Gate: bay7 7.01, bay5 3.26, mp_fight MatchEnd both + 3 profiles, mp_test spawn + idsave.
- [x] 2.3 Particles: `ShurikenParticles.cs` → `GPUParticles3D` where modules map 1:1; CPU sim stays for the rest (list them)
  Done 2026-11-28 (decision, user rule 2026-11-28: 1:1 with the original): no module the game uses maps 1:1 to GPUParticles3D, so
  the CPU simulation (Unity's rules) stays for all of them. Usage over the 117 systems in the local data: Initial 117, Shape 94,
  Emission 94 (9 with bursts, 4 with a rate curve), Color 93, Size 52, UV 45, Rotation 38, Velocity 34, Force 22, SubModule 12
  (3 with a real reference), ClampVelocity 11, RotationBySpeed 9, Collision 2; manual `Emit()` from game code (tracers).
  Why not GPU: Godot's ParticleProcessMaterial samples curves/gradients from 256-texel textures (Unity evaluates the curve);
  emission is a fixed slot pool cycling per lifetime (no constant rate with random lifetimes, rate curves or timed bursts);
  no Unity cone shape semantics, ClampVelocity dampen or RotationBySpeed. Drawing stays one ArrayMesh per system (a MultiMesh
  would need per-instance UV rects in every generated particle shader).
- [x] 2.4 Rendering bridges set once/on change: `SceneVisuals.cs`, `LightBridge.cs`, `ShadowBridge.cs`, `CameraBridge.cs`, `DepthBridge.cs`, `RenderLayers.cs`, `ImageEffects.cs`
  Done: `Port/Render/RenderCache.cs`. Every global shader parameter goes through one cache (written on change); Camera3D
  pose/projection/near/far/mask, viewport hdr/msaa/update mode/transparency, fallback DirectionalLight3D, shadow cascade and
  spot/point face cameras, depth quads written on change; one Light scan per frame shared by the light/shadow bridges
  (same FindObjectsOfType order; invalidated after OnPreCull/OnPreRender); the light table uploaded only when a row changed;
  shadow caster extent from Renderer/Terrain registries (min/max, order-free) instead of two scene scans per frame.
  Per frame by nature: image-effect Blit chain, LOD selection, camera callbacks. Gate: bay7 2.24, bay5 9.08.

### Game code (phase 3)
- [x] 3.1 Networking: `Network.cs` (except Ping), `NetTransport.cs` → `Port/Net/GameNet.cs` (ENet). Branch `native-3.1-net`, gate passed 2026-11-27
- [x] 3.2 HTTP/storage: `WWW` → `HttpRequest`, AssetBundle → `ResourceLoader`, `PlayerPrefs` → `ConfigFile` (`Assets.cs`, `Misc.cs`, `Port/WebArchive.cs`)
  Done 2026-11-28: HTTP on Godot's HTTPClient (`Port/Net/GodotHttp.cs`, blocking on worker threads, TLS for https; reason
  phrase = RFC 9110 text for the code, Godot does not expose the status line) for the web API in server mode, record mode
  and WWW; System.Net.Http is gone from the shim. WWW completes asynchronously when it goes over the network (Unity
  semantics; coroutines wait on isDone), immediately for local content and the replay archive. PlayerPrefs was already
  on ConfigFile (user://playerprefs.cfg). AssetBundle stays the shim's object over converted content: there are no Godot
  packs to load through ResourceLoader (1.6 closed). Gate: bay7 7.05, bay5 3.15, mp_fight, mp_test (login/save via server/).
- [x] 3.3 Input: `InputAudio.cs` (Input part) → `InputMap` actions from the InputManager axes. `Port/Input/NativeInput.cs`: each Unity KeyCode the game queries is a Godot InputMap action (physical keycode, Shift/Ctrl/Alt side by location, mouse buttons); held = IsActionPressed, edges = IsActionJustPressed/JustReleased + same-frame taps; InputManager key axes are actions read with Input.GetAxis, GetAxis adds Unity's sensitivity/gravity/snap smoothing (was raw). Mouse motion/scroll/typed text from Godot events.
- [x] 3.4 Coroutines: WaitForSeconds and Invoke/InvokeRepeating on Godot SceneTreeTimers; Godot steps timers after the scripts (measured: one frame's delta behind Time.time), so a timer finishes up to maximumDeltaTime early and Unity's clock picks the resume frame. yield null / nested / WWW / AsyncOperation keep Unity's per-frame order (after Update), which Godot has no construct for. `--cw-selftest` "waits": 30 WaitForSeconds + 5 InvokeRepeating, every resume on Unity's frame.
- [x] 3.5 Animation: `Animation.cs` → `AnimationPlayer`/`AnimationTree` (legacy layers, additive)
  - [x] 3.5a clips sampled by Godot: each AnimationClip is a Godot Animation with one bezier track per curve component (Hermite keys as bezier handles at 1/3 of the interval), sampled with BezierTrackInterpolate; AnimationCurve itself evaluates on Godot.Curve. `--cw-selftest` "animation": 230 clips / 115,636 curves of a bay7 match, max 6.5e-5 vs Unity's curves. Blending (legacy layers, weights, additive) stays the Unity algorithm until transforms are Godot nodes (3.6/4.1b).
- [x] 3.6 Component model: `Objects.cs`, `Components.cs`, `Transform.cs`, `UnityRuntime.cs` (messages, Invoke, Broadcast) → Node scripts; then per-node `@rpc` for networking
  Plan (user choice 2026-11-28: full Node scripts; gate after each):
  - [x] 3.6a every GameObject owns a Node3D from creation; the node tree is the Unity hierarchy (SetParent/sibling order reparent
    nodes; glb nodes adopted by BindTree replace the placeholder); activeSelf -> Visible + ProcessMode; Destroy frees the node.
  - [x] 3.6b the node owns the pose: Transform local TRS read/written on the node (no shadow copy, no PushToGodot); world pose from
    the node chain; bone Transforms are nodes too, each Skeleton3D takes its bone poses from them once per frame.
  - [x] 3.6c MonoBehaviours run as Node scripts: one host node per behaviour under its GameObject's node; Awake/OnEnable/Start/
    Update/LateUpdate/FixedUpdate/OnDisable/OnDestroy from Godot callbacks (_EnterTree/_Ready/_Process/_PhysicsProcess with
    process priorities for Unity's script order and a late pass); UnityRuntime's own loop removed.
    Done: Update/LateUpdate hosts (Port/Runtime/BehaviourNode.cs, priorities 0/1000; FramePhase Mid 500 / End 2000). Still in
    UnityRuntime: Start, FixedUpdate, OnEnable/Awake (called at AddComponent/activation).
  - [x] 3.6d SendMessage/BroadcastMessage/SendMessageUpwards over the node tree; Invoke/coroutines already on Godot timers (3.4).
  - [x] 3.6e networking per node (`@rpc` on the NetView nodes) replacing the RPC dispatcher.
  - [x] 3.5b legacy animation blending (layers, weights, additive) on AnimationPlayer/AnimationTree writing the bone/transform nodes.
    Done (user choice 2026-11-28: 1:1 with the original, Unity timings): AnimationTree/AnimationMixer was rejected (it slerps
    deltas from track init values, no per-layer leftover weight). Unity's blend computed in Godot types (Port/Animation/
    AnimationBlend.cs), written to the Transform nodes; each Animation's clock is an AnimationHost node (priority 550, after
    FrameMid, before FramePhase Particles 600; catch-up at 551 for hosts added this frame). Selftest "animation blend" vs the
    frozen pre-3.5b blend (AnimationRef.cs): 4477 updates, 73,342 channels, max difference 0.
  3.6d: SendMessageUpwards/BroadcastMessage walk the node tree (Transform.OfNode); node sibling order = Unity child order
    (reparent places by index, SortChildNodes after binds); non-bone children of bones live under the bone Transform's node
    (not the BoneAttachment3D). Selftest "message traversal": 5503 objects, 0 differ.
  3.6e: per-view @rpc nodes cannot carry Unity's routing (view ids, server relay to views the server lacks, different
    node paths per peer): one NetNode at CWBoot/Net with [Rpc] methods (reliable ch0 / unreliable-ordered ch1) on
    SceneMultiplayer carries the messages; peer events from MultiplayerAPI signals; view-id dispatch stays in GameNet.
- [x] 3.7 GUI: `GUI.cs`, `GUIRoot.cs` (IMGUI) → `.tscn` scenes, one form at a time (`ui/<Form>.tscn` + `src/Port/UI/<Form>View.cs`;
  scenes generated by `_tools/ui_scenes.py` from `_tools/ui_refs.py`; the form keeps state/logic, its OnGUI drawing is deleted).
  Delete `GUI.cs`/`GUIRoot.cs`/`GUILayout` and the `MainGUI` draw helpers after the last form.
  - [x] IMGUI deleted: `GUIRoot.cs` (dispatcher, canvas, GUILayout), GUI drawing API, Input GUI event queue, GUI-space `Graphics.DrawTexture`, MainGUI's original draw helpers (UiDraw.MainGUI.cs is generated from tag shim-checkpoint). Kept as data: GUIStyle/GUIContent/GUISkin/RectOffset, GUI state (skin, color, enabled, matrix ...), GUILayoutOption factories; text measuring → `Port/UI/UiMeasure.cs`.
  - HUD (in match): [x] KillsGUI · [x] MatchGUI · [x] BattleScreenGUI · [x] RadarGUI (+ GUIComponent.Radar) · [x] BannerGUI (+ BannerQueue*) ·
    [x] TabGUI · [x] ChatGUI · [x] RadioGUI · [x] SpectactorGUI (+ SpectatorGUInamespace hints/states) · [x] SelectSpawnWindow (+ Samples) (TacticalConquest on construction, round running: "SELECT SPAWN POINT" map + BASE + SPAWN) ·
    [x] MatchResultGUI · [x] LoadingGUI · [x] CrossHair (admin `crosshair` tool; checked via --cw-addcomp) · [x] ShowCross · [x] Thermal · [x] Binocular · [x] TutorialGUI (its draw pass is empty in the original too; nothing raises ShowTutorialGUI)
  - Menus: [x] MainGUI (main menu frame `DrawInterface`; tutorial overlay `DrawMaster` [x]; MasterGUI = logic only, run by UiRoot per key event) · [x] CarrierGUI (+ CarrierGUINamespace) · [x] MasteringGUI · [x] CamouflageGUI ·
    [x] WeaponViewerGUI · [x] SettingsGUI · [x] SearchGamesGUI · [x] ServerGUI · [x] BankGUI (+ PremiumPackage/Package) · [x] RouletteGUI ·
    [x] HallOfFameGUI (frame + the game's "Rating load failed": `hall_of_fame_unit` is recorded with an empty body) · [x] MainHelpGUI · [x] HelpersGUI · [x] ClanSystemGUI/* (clan list, career tabs incl. Rating top-300 from the recorded getrating) · [c] LeagueGUI/* (notification popup [x]; the league window needs `ladder/info`, which the live server answers 500: blocked by data)
  - System: [x] PopupGUI (login) · [x] LoginGUI (dead in the original: no game code, scene or prefab references its script guid) · [x] SplashGUI/SplashController · [x] Console (+ ConsoleGUI) · [x] CWGUI/UnityGUI.Forms/Samples (CWGUI.OnGUI is empty in the original too) ·
    [x] DebugAnimations (admin `DEBUGA` tool; with a non-modable weapon (IZH-43) it shows the hands state, Local Time, Time Scale, Play/Stop. With modable weapons it asks for `<weapon>_reload`, which they lack (`kac_pdw_cs_reload`), and throws in the original too. Built-in skin backgrounds: the 26 built-in textures are extracted too (data/unity/builtin_gameskin/<pathID>.png) and drawn) — throws in the original too; works only with a non-modable weapon in hand, and the scripted weapon switch did not happen in the test runs) · [x] Main.OnGUI (fps label in Unity's built-in GameSkin label colour 0.9 grey: `_tools/extract_builtin_gameskin.py` → data/unity/builtin_gameskin.json, `Port/UI/BuiltinSkin.cs` = GUI.skin when the game sets none)
- [x] 3.8 Ping (ICMP `UnityEngine.Ping`, no Godot equivalent): kept as ICMP via .NET `System.Net.NetworkInformation.Ping`
  (Unity semantics: async, isDone on reply, time = RTT ms; an unreachable host never completes, time -1). The old stub answered
  0 ms at once (HostInfo's inverted `while (p.isDone)` looped forever on it). Offline rule: only loopback/private addresses, or
  any in record mode. Selftest "Ping": 127.0.0.1 done time 0; 8.8.8.8 not sent, not done, -1.
- [x] 3.9 Leftovers: `Misc.cs` (QualitySettings, Screen, Time…), `Internals.cs`, `Additions.cs`, `Core.cs` (Debug/Object) — reviewed:
  they are the Unity API surface over Godot calls (Screen/vsync/cursor -> DisplayServer/Input, PlayerPrefs -> ConfigFile, Debug ->
  GD, captureFramerate -> Engine.MaxFps; timeScale stays on Unity's clock with Engine.TimeScale 1, the 3.4 timers divide by it).
  Changed: Time.realtimeSinceStartup = Godot.Time.GetTicksUsec (since engine start, like Unity). No-ops kept as correct for a
  standalone player: Gizmos (editor only), Caching, Security.PrefetchSocketPolicy (web player). Known gaps, not rewrite items:
  QualitySettings.anisotropicFiltering is not applied (Godot sets anisotropy per uniform at compile time; PLAN B), and
  Screen.resolutions lists only the current mode (Godot cannot enumerate display modes; settings menu list differs).

### Math / coordinates (phase 4) — done
- [x] 4.1 `Vectors.cs`, `Matrix.cs`, `Mathf.cs` → Godot math types; game math in Godot space; delete the x-mirror in all bridges
  - [x] 4.1a the math computes with Godot: Vector2/3/4, Quaternion, Matrix4x4, Mathf and AnimationCurve delegate to Godot.Vector*/Quaternion/Basis/Projection/Mathf/Curve (`Port/Math/GodotMath.cs`); Unity semantics kept explicit (epsilons, clamped Lerp, Reflect = Bounce, +Z LookRotation, Sign(0)=1, wrap modes, stepped keys). `--cw-selftest` "math": 38 operations vs the frozen Unity reference (`Port/Math/MathRef.cs`), 20k random cases each, max diff 4.8e-7 (inverse 4.5e-6 relative). Gate: bay7 7.95, bay5 4.17 (noise 7.15/21.0), mp_fight.
  - [x] 4.1b-1 (with 3.6) Transform stores Godot-space TRS and Godot computes the hierarchy (Transform3D products); scene data converted once at load; cameras, lights, shadow cameras, colliders, rigidbodies, scene instances placed with the Godot values (no conversion); physics writes back in Godot space. The Unity-space API the game uses converts at its edge. `--cw-selftest` "transform": 300 random 3-level hierarchies, every query vs Unity's matrix chain within 1e-6. Gate: bay7 8.22 (pose), bay5 2.67, mp_fight. Branch `native-space`.
  - [x] 4.1b-2 the game itself in Godot space: data converted at load (curves, mesh arrays, collider centres, terrain), the handedness-dependent game code (Euler/eulerAngles/AngleAxis/Cross/right/left and literal x offsets: ~25 3D files, ~40 literals; 2D GUI rotations must keep Unity's sense), boundary conversions removed
    Done: the game runs in Godot space. Load-time conversion (`Port/Space/UnitySpace.cs`: transforms, clips, collider/joint data, serialized
    point/Euler fields); shim keeps Unity meaning for the game (`Quaternion.Euler`/`eulerAngles` mirror the angles, `Vector3.Cross` swaps
    operands, `AngleAxis` negates the angle, `transform.right` = -x, `worldToCameraMatrix` = Scale(-1,1,-1)*worldToLocal, axial vectors
    negated in PhysicsBridge, hinge limits flipped, Transform matrices Godot-space, rotations normalized); shader edge
    (`UnitySpace.ShaderVector/ShaderMatrix`, LightBridge, ShadowBridge, TerrainDetails, ImageEffects campos); game sites with literal/local
    x marked `REWRITE 4.1b-2` (movement, bob, shake, curves, sprite/optic quads, decal/tracer/wire perpendiculars, mod offsets, radar, snow).
    Self-test `--cw-selftest` case "space" (Port/Space/SpaceSelfTest.cs).

  Remaining Unity space, by design (user decision 2026-11-28): load-time conversion (UnityLoader/UnitySpace), the shader edge
  (generated shaders are Unity's compiled programs), and the Shuriken CPU simulation (simulates in Unity space, mirrors once
  when drawing; output already correct).

### Dev harness
- [x] `CWBoot.cs` split (2026-11-28): CWBoot is the game root (frame phases, network node, UI, bridges, quit, run modes
  --cw-scene/--cw-debug/--cw-dedicated/--cw-game-args/--cw-net, env login, console mirror); every test switch, trigger,
  scripted input, shot/dump/selftest/load profile and test aid lives in `Port/Dev/DevHarness.cs`, a child node added only when
  a test switch or CW_NETLOG=1 is given (same per-frame order: TickA, console mirror, TickB, login/dedicated, TickC).
  `SelfTest.cs`/`LoadTiming.cs` stay where they are (called only by the harness); `Bridge.cs` is the shim's component hooks,
  not harness. Gate: bay7 9.80, bay5 4.59, mp_fight, mp_test (the gate now starts rendering at MATCH START+5: at +3 the slow
  first frame raced the scripted join click; with +5 the second click fires a shot, hence bay7's bullet holes).

---

## In-game converter (was CONVERTER.md)


Goal: a fresh install plays without the dev tools. Today the playable files (`CW_Godot/assets/`, 4.3 GB of glb/png/ogg,
and `CW_Godot/data/unity/`, 951 MB of JSON) exist only on the dev machine; they are made by AssetRipper (GPLv3) +
`_tools/import_map.py`, `unity_to_json.py`, `fix_mesh_uvs.py`, `extract_web_bundles.py` + the Godot editor import, and
they cannot go in the public repo (original game content). The launcher already downloads the raw CDN bundles
(`CdnFiles`, `LocalContent.CdnRoot`). The converter turns those bundles into the same data at the player's machine.

Rules: only the code needed for this game's bundles (Unity 4.1.5f1 `UnityWeb` format 3, SerializedFile format 9); our
own readers written from the file formats, no AssetRipper code (license); every stage checked against the files the
dev pipeline produced (they stay the reference until the converter matches them).

Code: `CW_Godot/src/Port/Convert/`. Dev switch: `--cw-convert-test <what>` (headless) runs a stage over every bundle in
the CDN folder and prints a report.

### Phases
| phase | what | check |
|---|---|---|
| A | `Lzma.cs` (LZMA decoder), `UnityWebBundle.cs` (UnityWeb: header, LZMA block, file directory), `SerializedFile.cs` (format 9: header, type trees, object table, externals), `TypeTreeReader.cs` (object data -> generic tree via its type tree) | every CDN bundle opens; object count per class; every object parses to exactly its byteSize |
| B | Mesh -> glb (vertex streams by channel mask incl. the no-colour layout, compressed meshes, triangle strips, submeshes, x mirror and v flip as the port expects) | per submesh vertices/UVs/indices vs today's fixed glbs |
| C | Texture2D -> png (DXT1/DXT5/RGB24/RGBA32/ARGB32/Alpha8, mips dropped), AudioClip -> ogg | pixels vs today's pngs; audio bytes |
| D | scenes, prefabs, materials, terrain -> the JSON `UnityLoader` reads (today's `unity_to_json.py` output), guid index | JSON vs `data/unity` |
| E | runtime loading from `user://converted/` (GLTFDocument, Image.Load*, AudioStreamOggVorbis) beside `res://`; launcher stage "Converting" after the download; one progress bar over check, download and convert | fresh user dir: launcher -> convert -> play bay7 |

### Log
- 2026-11-30 plan written; phase A started.
- 2026-11-30 Download verified: all 1,330 files of the launcher's CDN manifest present with the manifest size (993 MB);
  12 entries are 0 bytes on the CDN itself (base_add, bay5_add, bay7_add, construction_add, old_sawmill_dm_add,
  overpass_add, parkside_add, ...): the original client gets nothing for them either.
- 2026-11-30 Phase A done (`src/Port/Convert/`: Lzma.cs, UnityWebBundle.cs (+ BinReader, SerializedFile, TypeNode),
  TypeTreeReader.cs, ConvertTest.cs; namespace CW.Port.Bundles, since `CW.Port.Convert` hid System.Convert):
  `godot-mono --headless -- --cw-convert-test [dir|file]` -> 712 bundles open (Unity 3.5.3f3 levels, 4.1.5f1 entities;
  `_newWWW_add` is XOR 71, as the game's Downloader.DecryptionMethod), 319,546 objects, every one parsed to exactly its
  byteSize, 0 failures, 157 s. Format notes: SerializedFile 9 has `bigIDEnabled` (int) before the object table
  (formats 7-13); a string's inner Array carries the 4-byte alignment flag; LevelGameManager has an empty 'GameManager'
  base node. `CW_CONVERT_DUMP=<classId>` prints that class's type tree.
- 2026-11-30 Phase B (decode) started: `MeshReader.cs` reads Mesh for Unity 3.5 (4 fixed streams + channel mask) and
  4.1 (channel table, half/byte formats), compressed meshes (PackedBitVector positions/UV/normals+signs/tangents+signs/
  colours/triangles/weights), 16-bit index buffers, strips -> lists (degenerates dropped, odd triangles swapped), skin,
  bind poses. Check (`CW_CONVERT_MESHDUMP=<dir>` + a numpy comparison by name against assets/models/meshes): bay7 47
  meshes, 45 identical (every glb vertex's position (x mirrored) and UV0 (v flipped) found within 1e-4, same triangle
  counts), including the 4 static-batch combined meshes (so the decoder reads the no-colour vertex layout right, where
  AssetRipper did not); 2 (con, Combined Mesh 3) differ only in triangle count: Unity's own submesh header says
  triangleCount 509 for con's strip, the decoder gives 509, AssetRipper's glb 507.
  Next: glb writer in the port's conventions (SubMesh_i nodes, x mirror, v flip, winding), then compare across all maps.
- 2026-11-30 Phase B (write): `GlbWriter.cs` writes the loader's layout (root + `SubMesh_i` node/mesh per submesh,
  compacted first-use vertices, x mirrored on positions/normals/tangent xyz and tangent w negated, v flipped on both
  UV sets, winding reversed, COLOR_0 u8, WEIGHTS_0/JOINTS_0). Check (`CW_CONVERT_GLB=<dir>`): bay7 47 glbs, 43 equal
  (every triangle with its winding; every reference vertex has a twin within 1e-4 position/UV, 0.01 normal, 0.02
  tangent); the rest differ only in zero-area triangles (both sides keep some, different ones; invisible, and PhysX
  cooking drops them) or, for `con`, AssetRipper dropped 2 strip triangles that Unity's triangleCount includes.
  All maps: 2,481 meshes compared, 2,178 equal; the rest being classified (`classify.py`: zero-area-only vs real).
  Found on the way: AssetRipper's shifted read also broke TEXCOORD_1 (lightmap UV) where a submesh's uv0 == uv1 (the
  shifted UV0 looked right, so `fix_mesh_uvs.py` skipped it): 1,941 more submeshes fixed in the current assets.
- 2026-11-30 Phase C (textures) started: `TextureDecoder.cs` (Alpha8, ARGB4444, RGB24, RGBA32, ARGB32, RGB565, DXT1
  incl. 1-bit alpha, DXT5, RGBA4444; top mip; rows flipped top-first). bay7 uses DXT5 72, DXT1 16, ARGB32 1. Check
  (`CW_CONVERT_PNG=<dir>`) vs the AssetRipper export: 73/73 colour textures MAE < 0.5 per channel, same orientation;
  13 normal maps: R, G, A identical (MAE 0.0) to the port's restored DXT5nm PNGs (restore_dxt5nm.py), B differs
  (AssetRipper's recomputed z; the DXT5nm programs read only .wy). So the decoder's raw output is what the port uses.
- 2026-11-30 Mesh mismatches classified (all maps, `classify.py`): what remains is (1) zero-area triangles (both
  sides keep some, different ones); (2) vertices the reference keeps from the submesh's vertex range that no triangle
  uses (lake Combined Mesh sub 67: the source has two vertices at one position, the triangles use one; the converter
  writes only used vertices); (3) name collisions in the comparison (many `base` meshes share a name: Box01, LOD0,
  Object01, unnamed `Mesh`, so the checker pairs different meshes); (4) AssetRipper dropping strip triangles (con).
  Still to look at individually: `decals Mesh` normals (carpound/station), `zabor2`, `sleeper1_lod1_3`, terminal's
  `packgaus2`/`packg_concrete` (likely name collisions too).
- 2026-11-30 Phase C checked on every map bundle: textures 805 with a same-named reference, 767 equal at once (MAE
  < 0.5 per channel; normal maps on R, G, A); the other 38 are all Tree Creator atlases (`diffuse`, `normal_specular`,
  `shadow`, `translucency_gloss`, one set per tree, so names repeat): each of the 124 such textures has an identical
  file somewhere in assets (deduplicated copies). Audio (`AudioReader.cs`): 365 clips in the level bundles, all Ogg
  Vorbis (FMOD type 14) stored whole in m_AudioData; the 199 distinct names decode (ffmpeg -> s16le) to exactly the
  samples of an existing asset; the bytes differ only in Ogg page header fields (stream serial, CRC).
- 2026-11-30 Phase D (levels) + E (runtime) first pass, bay5 end to end:
  `JsonExporter.cs` (objects keyed by path ID; PPtr -> {fileID} in-file / {fileID, guid, type} else, guid =
  md5(file name + path ID), Unity's built-in files -> the built-in guids; m_Component as [{classId: ref}]; maps as
  {"data": one | [..]} and {} when empty; integer arrays as LE hex, float arrays as lists; bools 0/1; "" as null;
  class names by class ID (AssetRipper's: 23 MeshRenderer, 127 HaloManager); GameObject m_Tag -> m_TagString via
  Unity's built-in tags + the project's custom tags from data/project_settings.json), `LevelExporter.cs` (scene file ->
  maps/<map>/Scenes/buildplayer-<map>.unity.json; sharedAssets: Mesh -> glb, Texture2D -> png with import settings,
  AudioClip -> ogg, MonoScript -> script entry, Shader -> name entry, the rest -> one JSON each; merged guid_index).
  `CW_CONVERT_LEVELS=<out>` with --cw-convert-test. bay5: 4.4 s.
  Checks: scene 5,788 objects equal to the dev JSON with references blanked, once tags are resolved (see below) and the
  fields AssetRipper adds that the build does not hold are ignored (m_ScaleInLightmap, Light area/shadow-sample
  fields, AnimationCurve tangentMode, lightmap/navmesh/occlusion bake settings, PVS data); reference targets: 1,932
  (GameObject, mesh / material list) pairs, all the same (22 differ only because the dev index cut material file names
  at '#': "ship-Material #91" vs "ship-Material"); shared assets 43/46 equal, the 3 others only in the
  float-array/empty-map form (fixed: float arrays as lists, empty maps as {}).
  Runtime (`UnityLoader`: `ConvertedRoot` = CW_CONVERTED_ROOT or user://converted, its guid_index merged over the
  shipped one with "converted://" paths; Levels prefer a converted scene; textures/audio/glbs under converted:// load
  from plain files (Image.LoadFromFile + mipmaps, AudioStreamOggVorbis.LoadFromFile, GltfDocument); SceneVisuals
  builds a converted scene's renderers from the MeshFilters (no whole-scene glb)): bay5 played from the converted
  output, screenshot at MATCH START+9 vs the shipped data: MAE 0.0017 (normalized).
  Bug found in the shipped data: AssetRipper wrote the project's custom tags as "unknown_200NN" (11,731 objects in the
  map scenes), so bullet penetration (transform.tag contains piercesAll/Heavy/Medium/Light) never matched; the loader
  now maps unknown_<n> to the project tag (UnityLoader.TagFromJson).
  Left for D/E: AnimationClips (exported as plain asset JSON; the loader wants its clip format), Cubemaps, the other
  levels and the entity/mod/web bundles, the built-in files a fresh install lacks (builtin_gameskin, builtin_shaders,
  built-in light textures, project_settings), the launcher's Converting stage with one progress bar.
- 2026-12-01 Check of every converter step on all maps (`CW_CONVERT_LEVELS` over all 46 bundles: 44 scenes, 2,588 meshes,
  4,528 textures, 222 audio, 2,573 json assets, 208 clips; 268,698 objects, 0 unparsed):
  Scenes vs the shipped data (scenecmp.py, references blanked), the 24 shipped maps: 237k objects, all identical except
  17 of them: 15 Transform rotations that differ by 1e-6 (float text), 1 empty `m_SourcePositions` list, 1 uvRectangles
  `name` ("1" string here, the integer 1 in the shipped data: AssetRipper's YAML read it as a number). training's tutorial
  `events` keys/values: the shipped data holds the hex strings read as numbers ("05000000" -> 1310720, octal); the
  converter keeps the hex, which is what the loader decodes (shipped data is the broken one).
  Reference targets (mesh and material names per GameObject, 37,665 pairs): all equal once AssetRipper's `_N` de-dup
  suffixes are ignored; the only real gap was the Mesh / PhysicMaterial objects stored INSIDE the scene file (decals,
  unnamed): they stayed raw objects in the scene json, while the shipped data has them as glb / asset files. Fixed:
  LevelExporter now writes them as assets (guid_index entries) and the scene references them by guid.
  Animations: 208 clips; 193 identical to the shipped clips (floats within 1e-4; the shipped files hold some floats as
  strings like '8E-08'); 8 helicopter clips differ only in an empty path ('' here, null there); 7 (fire, grenade, knife,
  marker_*) have no equivalent in the shipped data (same names as other weapons' clips, different curves).
  Cubemaps (reflections): 62; the 47 with a shipped counterpart had every face upside down (the decoder flipped rows,
  AssetRipper's PNGs do not: per-face flipud gave MAE 0.0). Fixed in TextureDecoder.ReadCubemap; now 46 of 47 identical.
  `site/site_cubemapa` is 256 px here and 128 px in the shipped data (name collision in the old export, to be confirmed).
  Launcher: Converting stage (ConvertRun) + `converted.json` marker + CdnFiles.RemoveConverted: the downloaded bundles are
  deleted only when EVERY manifest bundle is converted and verified on disk; entity/event/mod bundles have no converter
  yet, so today nothing is deleted. Not yet tested through the launcher UI.
  The 4 skipped textures are "Font Texture" 0x0 (dynamic font atlases, empty in the bundle): nothing is lost.
- 2026-12-01 Checked more (all against the shipped data):
  Cubemaps: all 62 converted cubemaps are pixel-identical to a shipped cubemap; the "256 px site_cubemapa" is the shipped
  `site_cubemapa_0` (the old export de-duplicates same-named textures with `_0`, my name match collided).
  Clips: all 208 match a shipped clip (the 7 "no equivalent" ones are the shipped `<name>_0` variants; the 8 helicopter
  clips differ only in ""/null path). Scenes: the 20 scenes outside maps/<m>/ (add, bay7, build, preweapon, server_add and
  the *_add of each map) also compared: all identical but float noise, empty arrays ("" vs null) and the shipped data's
  lost hex (`GridPosition` "0000000000000000" read as 0 by YAML). Scene class 29 is named "Scene" like AssetRipper's.
  Runtime (construction played from the converted output vs shipped, `CW_CONVERTED_ROOT`): found + fixed converted
  cubemaps never loading (UnityLoader called GD.Load on converted://). The world is identical, but
  SkinnedMeshRenderers are NOT built from a converted scene (no whole-scene glb to take the Skeleton3D from): 66
  skinned renderers (first-person arms / weapons, tree LODs) are missing, MAE 0.008 vs 0.0017 on bay5. So converted
  levels are used only with CW_CONVERTED_ROOT or once ConvertedMarker.Complete (Levels.cs); needed before the
  launcher can drop the downloads: build skinned meshes from the converted scene (bones from the Transforms, skin from
  the mesh's bind poses/weights; GlbWriter writes JOINTS/WEIGHTS but no `skins`).
- 2026-12-01 Converted bay7 fixed (runtime loader, not the exporter). Black sky / no arms / unanimated weapon were all skinning:
  (1) BuildSkinned hung each Skeleton3D off the world root with the hierarchy's top Transform as root bone; rigs the game
  moves (the player's hands are MOVED out of the `add` scene into client_dm_game, weapons are cloned then parented) kept
  a skeleton posed in the old space -> stretched meshes (an AWH doll covered the sky black, another one grey). Now the
  skeleton is a child of the node of the bones' lowest common ancestor's parent (the anchor), so it follows the rig.
  (2) Same-named instances on one skeleton got Godot's @...@ names and FindSkinnedInstance's name lookup failed: the
  renderer -> instance link is now by reference. (3) A MeshInstance3D made in code has an EMPTY skeleton path: the Skin
  was never applied (arms drawn unskinned out of view); set to "..". (4) Clones of live converted objects inherited the
  source's renderer instances (ObjectCloner copies every field): cleared in OnCloned. Check (`--cw-dump`, new
  `[cw-skincheck]`): bay7 match 36 skinned renderers, 1,902 bones, all instanced, max bone offset 0.08 mm.
  Arms: the converted arms (camo sleeve to the glove) match the original client's capture; the shipped data's bare
  forearm is AssetRipper's broken skinned-mesh UV0 (range -1..1.6 in assets/models/meshes/Arms.glb).
  All 25 maps (`--cw-scene`, converted vs shipped): skinned renderers and Animation components identical (same clips,
  lengths, playing states). Dev aids: `CW_PICK=x,y` (renderers on a pixel's ray), `[cw-anim]`, skinned lines in `--cw-dump`.
- 2026-12-01 Entity/event bundles converted (`LevelExporter.ExportBundle`; `CW_CONVERT_ENTITIES=<out>` with
  --cw-convert-test; launcher ConvertRun does Entities/** and Events/**): data/unity/entities/<bundle>/ + bundle.json
  (the bundle's own m_MainAsset and m_Container). Runtime: LocalContent.LoadBundle serves a converted bundle (mainAsset,
  Load(name) = root prefabs), Resolve answers an empty body when the download is gone (-> AssetBundle.FromUrl), scene
  bundles recognised from converted maps. References into another prefab's members are written {prefab guid, member
  fileID} (the shipped form; they had no index entry before). DXT decoder: a stackalloc inside the block loop overflowed
  the stack on a 2048x2048 DXT5 entity texture (hoisted). 0-byte manifest entries and the encrypted _newWWW_/_cache_ add
  copies count as converted. Result: 516 bundles in 168 s, 0 failed; vs the shipped entities all 515 have the same
  prefab hierarchies and the same main asset; meshes 1281 / clips 1750 equal; Events/Winter `Snow` == shipped, plus a
  `Breath` prefab the old export lacked. bay7 match fully from converted data: levels + weapon/hands/lod bundles, no new
  warnings; the shipped run's missing cubemapa/cubemapa_128/cubemapa_2/laser_0 textures resolve. Quick gate on shipped
  data unchanged (bay7 37.6 / bay5 26.7, stale-baseline range). Not converted yet: files/customization camo textures
  (150 web bundles) -> the run stays "not complete", nothing is deleted. Launcher UI run still untested.
- 2026-12-01 Camo web bundles converted (`LevelExporter.ExportWebBundle`; same `CW_CONVERT_ENTITIES` switch over files/**;
  launcher ConvertRun too): <converted root>/data/webbundles/<sha1 of the bundle file>/index.json + png (the dev data's
  layout, plus a per-texture "mipmaps" flag) and data/webbundles/names.json {bundle name: sha1}. Runtime: WebBundles.Load
  reads the converted copy first; a missing download resolves by name (Resolve empty body -> LoadBundle -> names.json).
  Check: 150/150 textures pixel-identical to the shipped webbundles (MAE 0.0), same names and main flags, 1 with mips
  (as Unity's importer). Menu with converted data: 150 "[converted] web bundle" loads, 0 warnings; main menu vs shipped
  MAE 0.41, camo list 1.5 (same list and thumbnails; character idle pose / spinner differ). The 151st shipped webbundle
  is server_add (a level, converted as such). With this every .unity3d of the CDN manifest has a converter.
  NOT covered by any converter yet (read from the installed client, not the CDN): Levels/splash.unity.json (mainData
  level 0), data/project_settings.json (tags/layers/quality), builtin_gameskin / builtin_shaders / builtin_textures
  (unity default resources), and whatever the generated ui/*.tscn and loose data/unity/*.json still load from res://.
- 2026-12-01 Client data files from the original installer. The CDN still serves the game's installer,
  standalone/CWClient_Install.exe (Inno Setup, setup data 6.1.0 unicode, 10,798,643 bytes, 2021-09-15). Its mainData,
  sharedassets0.assets and Resources/unity default resources are byte-identical to an installed client's. Reader:
  `src/Port/Convert/InnoSetup.cs`, written from the format as innoextract 1.9 documents it (reference only, no code
  taken): loader table by magic + CRC32 -> header/data offsets; two CRC-checked blocks (LZMA1, new `Lzma.DecodeUnsized`
  for streams without a stored size); setup header (6.0/6.1 unicode: 34 strings, 16 counts, 103 fixed bytes), the entry
  lists up to the files (fixed string/byte counts per entry type), data entries (74 bytes each; block length checked
  against the count); chunks "zlb\x1a" + LZMA1, decoded only as far as needed; every file SHA-1-checked against the
  installer. Refuses other versions, encryption, multi-slice setups, the x86 call filter. Result: 48 file entries,
  47 data entries (same list as innoextract), the 3 files out in ~1 s, identical to the installed ones.
  Dev: `CW_INNO_EXE=<exe> godot-mono --headless -- --cw-convert-test <outdir>`. Launcher: CWClient_Install.exe is in
  the CDN manifest (make_launcher_manifest.py over the mirror; 1,331 files), downloaded like any CDN file; ConvertRun
  extracts the client files to <converted root>/client/CWClient_Data/ and CdnFiles.RemoveConverted drops the installer
  once they are on disk. Next: convert those three files to what the port loads (splash scene, project settings,
  builtin gameskin/shaders/textures) instead of the shipped data/ copies.

---

## Asset notes (was ASSET_NOTES.md)


Last updated: 2026-11-26 (skins + animations rebuilt)

### Where things are

| Path | What it is |
|---|---|
| `~/.wine/drive_c/Games/CWClient` | Original game install (Unity 3.5.3 / 4.1.5 era) |
| `~/.wine/drive_c/Games/CWClient/Cache/*.unity3d` | Content bundles (maps, weapons, hands). **Each has a 4-byte prefix before the `UnityWeb` header, so AssetRipper can't read them as-is.** |
| `AssetRipper_Export/CWClient_Full/` | Earlier Unity-project export. Its `Assets/StreamingAssets/*.unity3d` are **clean copies** of the bundles (prefix stripped). |
| `AssetRipper_Export/PrimaryContent/` | New primary-content export of the base game only (10 `.glb`: splash scene and primitives). |
| `AssetRipper_Export/PrimaryContent_Bundles/` | New primary-content export of the 12 bundles: **118 `.glb`**, 1826 png, 220 ogg. This is the main source for Godot. |
| `_tools/AssetRipper/AssetRipper.GUI.Free` | AssetRipper 2.0.0 (Linux x64) |
| `CW_Godot/` | Godot 4.7 project (`project.godot`) |

### Done

1. Created the Godot project `CW_Godot/`.
2. Copied these into it (from `CWClient_Full`; Unity `.meta` files removed):
   - `assets/textures/`: 1782 png
   - `assets/audio/`: 190 ogg
   - `assets/fonts/`: 3 ttf, 2 otf
   - `assets/cubemaps/`: 4 png
3. Ran a headless import (`godot --headless --import .`). All 1981 files imported with no errors.
4. Re-exported the bundles with AssetRipper in Primary Content mode (glTF) into `PrimaryContent_Bundles/`.
5. **(2026-11-26) Did Steps 1–3 below.** Copied 38 weapon `.glb` (not 40), 74 meshes, 6 scenes and 1 prefab.
   Merged bundle audio and textures **by content hash** instead of `cp -n`. Added 30 ogg (220 total) and 31 png.
   `smoke.png` and `smoke_0.png` only had their names swapped, so nothing was lost. The second
   `NoiseEffectGrain` variant went in as `NoiseEffectGrain_bundle.png`.
   The headless re-import had 0 errors. All 45 scene/model `.glb` files load. bay7 has 654 meshes and add has 529.
   Godot extracted the embedded scene textures to `assets/scenes/*_N.png`.

### Not done yet (Steps 1–3 done and kept for reference; Step 4 is partly done, see below)

#### Step 1: Copy the `.glb` models and scenes into Godot

```sh
SRC=~/Desktop/CW/AssetRipper_Export/PrimaryContent_Bundles/Assets
DST=~/Desktop/CW/CW_Godot/assets
mkdir -p $DST/{models/weapons,models/meshes,scenes,prefabs}
cp $SRC/*.glb                          $DST/models/weapons/   # 40 weapon/hand/LOD objects
cp $SRC/Mesh/*.glb                     $DST/models/meshes/    # 74 meshes
cp $SRC/SceneHierarchyObject/*.glb     $DST/scenes/           # bay7 (42 MB), add, build, preweapon
cp $SRC/TerrainData/*.glb              $DST/scenes/           # bay7_terrain
cp $SRC/PrefabHierarchyObject/*.glb    $DST/prefabs/
# Optional: base-game splash scene
cp ~/Desktop/CW/AssetRipper_Export/PrimaryContent/Assets/SceneHierarchyObject/*.glb $DST/scenes/ 2>/dev/null
```

#### Step 2: Add audio and textures that are only in the bundle export (220 vs 190 ogg)

```sh
find $SRC -name '*.ogg' -exec cp -n {} $DST/audio/ \;
find $SRC -name '*.png' -exec cp -n {} $DST/textures/ \;
```

`-n` skips files that already exist. Watch for different assets that share a filename.

#### Step 3: Re-import and check

```sh
cd ~/Desktop/CW/CW_Godot && godot --headless --import . 2>&1 | grep -E 'ERROR|WARNING'
godot -e .   # open the editor, then open assets/scenes/buildplayer-bay7.glb
```

#### Step 4: Known gaps to handle by hand

- **Skins and animations: DONE (2026-11-26).** AssetRipper's glTF export drops every skin (scene SMR nodes
  have no mesh) and every animation clip. Both are rebuilt from original data by the tools below.

  **Rebuild order** (from `~/Desktop/CW`):
  ```sh
  python3 -I _tools/build_add_templates.py      # -> CW_Godot/assets/models/add/*.glb
  python3 -I _tools/animate_weapons.py          # -> CW_Godot/assets/models/animated/*.glb
  cd CW_Godot && godot --headless --import . && python3 -I ../_tools/godot_import_settings.py && godot --headless --import .
  ```
  `godot_import_settings.py` turns off Godot's lossy animation optimizer and `remove_immutable_tracks`. Without that,
  keys drift by up to 0.06 and constant tracks disappear. **Re-run it whenever `.import` files get regenerated.**

  **Tools:** `_tools/cwlib.py` (library), `_tools/unity_anim.py` (clip converter), plus the two build scripts above.
  - Unity objects map to glb nodes by walking both trees in parallel. Any name or child-count mismatch aborts.
    Every mapped node's TRS is checked against Unity, and the deviation was 0.
  - Skins: `m_Mesh` + `m_Bones` + `m_BindPose` + `m_Materials` (`_MainTex`/`_BumpMap` only) from the Unity SMR.
  - **Meshes are matched to AssetRipper glbs by content (Unity `m_LocalAABB` == glb bounds), never by file name.**
    The `_0/_1` suffixes are numbered differently in the two exports. Example: Unity `Mesh/LOD0.asset` = glb `Mesh/LOD0_0.glb`.
  - Clips are resolved by GUID from each `Animation` component's `m_Animations`. Several clips share names, and
    40 of the 160 clips live in `Assets/*.anim`, not `AnimationClip/`. Curves are copied 1:1 as glTF CUBICSPLINE
    (same Hermite value/in/out slope form). 24 clips are empty in the original (`*_45`, `*_135`, `*_275`, `*_315`) and are skipped.
  - Verified in Godot against original keys: the first-person, weapon, beacon and AWH clips match to ≤ 7.5e-6. For the
    NPC clips, Unity's Hermite evaluated at the frame times deviates by ≤ 1.6e-4 (≈0.02°). That is only on the fastest
    key pair (`AsRifle_Stand_Smena`, NPC_R Hand), and it comes from Godot's cubic quaternion evaluation.

  **Outputs:**
  - `models/add/hands_usec.glb`, `hands_bear.glb`: the real first-person player (`add/client_<f>Hands`). It has
    the `proxy/hands` rig + `Arms` skin + `proxy/knife`, and 37 clips: its own 6 (grenade, knife, marker_*) plus pm (13)
    and kac_pdw_cs (18), added the way `PrefabFactory.GenerateHandsAnimationWithoutCreating` does it. The game never uses the rig
    or mesh of the `*-hands` weapon bundles; it only copies their clips (`ClientNetPlayer.cs:376-380`, `Animations.Init()`).
  - `models/add/client_usec|bear[_fake].glb`: third-person soldiers (LOD0 + LOD1 skins, knife, 78 clips).
    BEAR LOD0 is authored at 100× scale and its bind poses bring it to 1.82 m, so Godot's mesh AABB looks huge but that is correct.
  - `models/add/client_beacon|client_marker.glb` (`fire`), `models/add/AWH_prefab.glb` (dolls + `kedr_weapons`).
  - `models/animated/pm_weapons.glb`, `kac_pdw_cs_weapons(_0).glb`: weapon parts with fire/fire_start/fire_end/reload.

  **Runtime rules from the game code (for porting, not baked into assets):**
  - Weapon: parent to `Arms_Weapons_Bone` with localPosition 0 and localRotation Euler(90,0,0). This is +90° about X in Godot too
    (`ClientAmmunitions.TakeWeapon`). In Godot, `Arms_Weapons_Bone` is a Node3D under the `Arms_RightHand` BoneAttachment3D.
  - Knife: `ChangeParent(knife, gunHolderBone)` keeps its local transform, and its renderer is disabled except while knifing.
  - Camera: parented to `Head_Camera`, localPosition 0, localEulerAngles (0,180,0), fov 60, near 0.03 (`ClientNetPlayer.cs:329-331`).
    Unity cameras look +Z and Godot cameras look −Z, so in Godot the camera's local transform under `Head_Camera` is **identity**.
  - Weapon mod devices (`targetPointer`, `soundSuppressor`, …) are active in the prefabs. `ClientWeapon.InstallMods`
    toggles them from the player's loadout. Loop/wrap modes are all Default in the data, so game code decides them.
  - The `*-hands.prefab` / top-level `Arms*.asset` in CWClient_Full are tiny 3–4 vertex placeholders. Ignore them.

  **Still open here:** `buildplayer-bay7` crane (`cran_anim`, clip `Take 001`) and its 1 SMR. Run them through the same
  cwlib path. The scene copies in `assets/scenes/` are still AssetRipper's unrigged ones, so use `models/add/*` for characters.
- **Shaders/materials.** Only `_MainTex`/`_BumpMap` are mapped on rebuilt skins. Not reproduced: `Reflect-BumpSpecMask W`
  (hands: reflection cube, spec in diffuse alpha, mask), `AWHShader` (AWH dolls: no textures, black `_Color` + `_transparency`,
  so they render white until ported).
  Other shaders: The originals are Unity legacy (Snow, Bumped Specular, Reflective, and so on). They come through as basic glTF PBR materials. Snow, reflection and specular-mask looks need Godot shaders written by hand. The `.bytes` files in the export are the compiled shader blobs; they're for reference only.
- **Terrain.** `bay7_terrain.glb` is a baked mesh. For a real Godot terrain, use the heightmap from `TerrainData` with a terrain plugin such as Terrain3D.
- **Scripts.** Game logic is the decompiled C# in `Assembly-CSharp/`. It has to be ported by hand to GDScript or Godot C#. It is not an asset conversion.

### Running AssetRipper again (headless web API)

```sh
cd ~/Desktop/CW/_tools/AssetRipper
./AssetRipper.GUI.Free --headless --port 7777 &     # 2.0 flags: --headless, --port (NOT --launch-browser)

# Form field is "Path", URL-encoded (not multipart, which returns 415):
curl -X POST http://localhost:7777/Reset
curl -X POST --data-urlencode "Path=/abs/path/to/folder" http://localhost:7777/LoadFolder
curl -X POST --data-urlencode "Path=/abs/output/dir"    http://localhost:7777/Export/PrimaryContent   # glb
# or /Export/UnityProject for a Unity-project export
```

Or run it without `--headless` and use the browser UI.

#### To export newer bundles from `Cache/` yourself, strip the 4-byte prefix first

```sh
mkdir -p ~/Desktop/CW/_bundles_clean
for f in ~/.wine/drive_c/Games/CWClient/Cache/*.unity3d; do
  tail -c +5 "$f" > ~/Desktop/CW/_bundles_clean/$(basename "$f")
done
```

Check that each output starts with `UnityWeb` (`head -c 8 file`). `bay7_add.unity3d` is only 4 bytes, so it's empty.


### FULL GAME PORT (goal: whole game playable in Godot, offline) — architecture & status

Engine: **Godot 4.7.2 .NET** (`godot-mono`, installed from the distro repos). Project `CW_Godot/` builds with `dotnet build` (`CWRecomp.csproj`).

**Approach: run the original decompiled C# on a Unity-API compatibility layer.**
- `CW_Godot/src/Game/` = decompiled `Assembly-CSharp` (+ firstpass) **unchanged** except documented decompiler fixes
  (AdDownloader `num` init; `SslStream` arg name). `src/Lib/` = JsonFx, DecalSystem, Ionic.Zip (System.Console qualified),
  zlib, UnityScript image effects. `cygwin_x32` (obfuscated anti-cheat: Obscured* + CygWin32L) replaced by transparent
  equivalents in `src/Lib/cygwin_compat` (it only hid values from memory editors).
- `CW_Godot/src/UnityShim/` = `UnityEngine` namespace implemented on Godot. Game logic runs in **Unity space**; conversion
  to Godot (x mirrored) happens only at the bridge (`Transform.ToGodot/FromGodot`, PhysicsBridge, audio, GUI).
  - Math types follow UnityCsReference semantics (Euler ZXY, epsilons, Rect, Matrix4x4 column layout, Random = xorshift128
    with Unity seeding). Mathf.PerlinNoise = Ken Perlin noise (Unity's native one is unpublished; user OK'd).
  - Player loop `UnityRuntime` (autoload `CW.CWBoot`): Awake/OnEnable/Start/FixedUpdate(accumulator)/Update/Invoke/
    coroutines/Animation/LateUpdate/transform flush/OnGUI/EndOfFrame/Destroy.
  - Project settings come from the real Unity ProjectSettings: `_tools/export_project_settings.py` -> `data/project_settings.json`
    (layers, tags, **fixed timestep 0.009009009**, max dt 1, gravity, **layer collision matrix = IGNORE bits** in this Unity
    version, raycastsHitTriggers=1, InputManager axes; mouse sensitivity 0.1).
  - Legacy `Animation` evaluates Unity Hermite curves with Unity blending (layers high->low, leftover weight keeps pose).
    AnimationCurve infinity enum: 0 PingPong, 1 Repeat, 2 Clamp (all CW clips: 2).
  - IMGUI (`GUI`, `GUIStyle`, `GUISkin`, `Event`, GUIRoot engine): OnGUI per event + Repaint, GUI.matrix, clip groups,
    9-slice styles, rich text. The whole CW UI is OnGUI.
  - Physics: one top-level Godot body per Unity collider (layer bit = Unity layer, mask = ~ignore row), scale baked into
    shapes; CharacterController = PhysX-CCT-style up/side/down passes.
  - Networking: Unity legacy Network API as an in-process loopback (game already has "virtual"/bot players with local
    RPC). Offline flow still to be wired (see Peer/NetEmulation/BotNetPlayer).
  - Not ported (render nothing): Standard Assets post effects (SunShafts, Bloom, DoF, AA, Vignetting...) — shaders not exported.

**Status (2026-11-26):** whole game compiles (0 errors). NEXT: Unity scene/prefab loader (YAML->JSON at build time,
components + serialized fields + GUID asset refs), boot `buildplayer-build` scene, offline match flow, rendering bridge
(MeshRenderer/SkinnedMeshRenderer/Light/Camera -> Godot), materials (lightmap shader already ported:
`shaders/unity_lightmapped.gdshader`, exact from compiled ARB program).

**AssetRipper fork** (`_tools/AssetRipper_src`, tag 2.0.0, built self-contained into `_tools/AssetRipper_patched`):
fixes — scene root transform lost (`GlbModelExporter.Export` always passed isScene=false); SkinnedMeshRenderer meshes never
exported (now exported with skins from m_Bones + bind poses); `_BumpMap` not recognised as normal map; terrain transposed /
UVs zero (integer division) / 32767 vs 32766; SharpGLTF fork rejects armatures with duplicate node names (temporary unique
names during AddSkinnedMesh). Build: `dotnet publish -c Release -r linux-x64 --self-contained true -p:AllowMissingPrunePackageData=true`.
Re-export: `AssetRipper_Export/PrimaryContent_Bundles_patched/`.

---

## PhysX 2.8 port (was PHYSX.md)


Goal (user, 2026-11-30): a second physics engine in the Godot port, ported from the PhysX inside the original Unity build,
so the client's movement matches the original servers 1:1 (retro-compatibility). **Jolt stays**; PhysX is switchable / can be
turned off. Sections 1-4: the decompilation record. Section 5: the implementation (`CW_Godot/src/Port/Physics/PhysX/`).

Source: `~/.wine/drive_c/Games/CWClient/CWClient.exe` (Unity 4 player). PhysX 2.8 is **statically linked** (the SDK's own
error strings, `NxCreateCoreSDK`; no PhysXCore.dll is shipped, the `PhysXCore.dll` strings belong to the loader stub).
Ghidra project `~/ghidra_cw` (Ghidra 12.2, `JAVA_HOME=/usr/lib/jvm/java-21-openjdk`):
`analyzeHeadless ~/ghidra_cw cw -process CWClient.exe -noanalysis -readOnly -scriptPath ghidra_scripts -postScript <S>.java <args>`.
All outputs are in `_reference/unity_player_decomp/physx/` (earlier CCT notes: `../cct/NOTES.md`).

New scripts (`_reference/unity_player_decomp/ghidra_scripts/`): `DisasmFuncs.java` (whole-function disassembly with every
memory constant printed as f32/f64/i32, call targets named), `CallersOf.java`, `FindValueRefs.java` (functions using a given
32/64-bit constant).

| file | content |
|---|---|
| `cct_region_0084b000-00856000.c` / `cct_region_disasm.txt` | NxCharacter (the CCT): all 144 functions, decompiled + annotated disassembly |
| `cct_tree.c` | call tree from Unity `CharacterController::Move` |
| `utillib_sweeps_tree.c` / `utillib_disasm.txt` | NxUtilLib sweep entry points and everything they call (Core/Common SweepTests.cpp) |
| `leaf_disasm.txt` | sign test, sqrt, ray-capsule, sphere impact data, 2D helpers |
| `hf_*`, `hfgeom_region_00a8b000-00a90000.c`, `heightmap_region_00574000-0057a000.c` | PhysX heightfield + Unity Heightmap/TerrainCollider |
| `sweep_dispatch_00cb6d40.txt`, `nputillib_vftable.txt`, `syms_vftables.txt` | tables |

Numeric note: the code is MSVC x87 + SSE mixed. x87 runs at 53-bit precision (Windows default), results are rounded to
float on every store; SSE ops are float. A C# port computes dot products in double and rounds to float where the original
stores (`FST float`), and uses float for SSE ops. Controller positions are **double** (`NxExtendedVec3`, Unity built
NxCharacter with `NX_USE_EXTENDED_COORDINATES`); touched geometry is float relative to a double offset.

---

### 1. Unity side

#### CharacterController::Create `FUN_004c9b60` (fills NxCapsuleControllerDesc)
- position (double) = `transform.TransformPoint(m_Center)`; `upDirection = 1` (Y).
- `slopeLimit = max(0, (float)cos((float)((float)(m_SlopeLimit / 360.0) * 2) * (float)3.1415927))` (CRT double cos, `0x007d6130`).
- `skinWidth = m_SkinWidth` (+0x30), `stepOffset = m_StepOffset` (+0x38), `interactionFlag = 2` (USE_FILTER),
  `climbingMode = 1` (constrained), userData = the component.
- radius/height `FUN_004c9450`: `r = max(1e-5, m_Radius * max(|sx|,|sz|))`, `h = max(1e-5, max(1e-5, |m_Height*sy|) - 2r)`
  (PhysX height = cylinder part).
- the controller's shape group = GameObject layer; `setCollision(detectCollisions)`.
- Serialized fields: m_Height +0x3c, m_Radius +0x40, m_SlopeLimit +0x34, m_StepOffset +0x38, m_SkinWidth +0x30,
  m_MinMoveDistance +0x2c, m_Center +0x44.

#### CharacterController::Move `FUN_004c9860`
1. `old = controller.getFilteredPosition()` (float).
2. `controller.move(motion, activeGroups = layerCollisionMatrix[layer], minDist = m_MinMoveDistance, &flags, sharpness = 1.0, groupsMask = 0)`.
3. `OnControllerColliderHit` for each recorded shape hit (point, normal, moveDirection, moveLength, collider).
4. `collisionFlags = flags` (Sides 1, Above 2, Below 4); if Below and the stored vertical speed (+0x54) < 0 it is zeroed.
5. `velocity = (newPos - old) * TimeManager.invDeltaTime`.
6. `transform.SetPositionWithLocalOffset(newPos, m_Center)` with the transform-changed message disabled, so the controller
   **keeps its own double position**; it is only re-synced when something else moves the Transform.

#### TerrainCollider / Heightmap
- `FUN_00576ca0` builds `NxHeightFieldDesc`: `nbRows = resolution x`, `nbColumns = resolution z`, sample `[x*nbColumns + z]`
  (Unity stores heights x-major internally) = int16 height, byte2 = material | **0x80 (tessFlag = 1 on every sample)**,
  byte3 = material.
- heights are quantized `clamp((int)(f*32766 + 0.5), 0, 32766)` (`FUN_00577110`); height(x,z) = short * (size.y / (float)32766).
- `FUN_005782c0` shape desc: `heightScale = size.y / (float)32766`, `rowScale = heightmapScale.x`, `columnScale = heightmapScale.z`
  → local vertex = (x*rowScale, h*heightScale, z*columnScale), shape at the terrain position, no rotation.

### 2. PhysX heightfield triangulation `FUN_00a8c370` (getTriangleVertexIndices)
`v = tri >> 1`, `C = nbColumns`, first triangle = `(tri & 1) == 0`, `tessFlag = sample[v].byte2 >> 7` (`FUN_00a64210`):

| tessFlag | first | second |
|---|---|---|
| 0 | (v, v+1, v+C) | (v+C+1, v+C, v+1) |
| 1 (Unity) | (v+C, v, v+C+1) | (v+1, v+C+1, v) |

`HeightField::load` = `FUN_00a645e0` (+8 nbRows, +0xc nbColumns, +0x18 samples).

### 3. NxCharacter (CCT)

#### Controller (fields of the controller object)
+0x10 up axis, +0x14 slopeLimit (cosine), +0x18 contactOffset (= skinWidth), +0x1c stepOffset, +0xc interaction flag,
+0xf8 mPosition (double x3), +0x110/+0x128 filtered position, +0x150 handleSlope (= slopeLimit != 0),
capsule: +0x158 radius, +0x15c height (controller+8 offsets in CapsuleController). Ctor `FUN_0084e040`.

#### SweepTest (the `mCctModule`, at controller+0x28)
Ctor `FUN_008501c0`: `mMaxIter = 10` (+0xbc), `mVolumeGrowth = 1.5` (+0xb0), cached box = empty.
Per move `Controller::move` copies: contactOffset +0xa8, stepOffset +0xac, up +0xb8, handleSlope +0xc2, slopeLimit +0xa4,
+0xc6 = 1 (refresh dynamic geometry). Other flags: +0xc0 mHitNonWalkable, +0xc1 constrained mode, +0xc3 "last hit was a
shape", +0xc4 report hits (callbacks), +0xc5 normalize slide, +0x78 pass (0 up, 1 side, 2 down), +0x98 contact normal,
+0xb4 contact point height.

#### CapsuleController::move `FUN_008523a0`
SweptCapsule: center = mPosition, radius, height; half-height of the swept volume = height*0.5 + radius. Calls Controller::move.

#### Controller::move `FUN_00851d80`
1. Obstacles = every **other** controller: interaction 1 (EXCLUDE) skipped; 2 (USE_FILTER) kept if `activeGroups & (1 << otherShape.group)`.
   Capsule controllers become user capsules `p0/p1 = mPosition ± height*0.5` (up axis), radius; box controllers user boxes.
2. `+0xc1 = 0`, save position, `moveCharacter`. If `+0xc0` (hit non-walkable): restore position, `+0xc1 = 1`,
   `moveCharacter` again, `+0xc1 = 0`.
3. sharpness < 0 → restore position (no move). `mPosition = volume center`; kinematic actor moved if the position changed.
   Filtered position: with |sharpness| < 1 the up coordinate is low-pass filtered; Unity passes 1.0 (no filter).

#### SweepTest::moveCharacter `FUN_00851330` (read from the disassembly; the decompile drops blocks)
```
hitNonWalkable = false; flags = 0; originalHeight = center[up]
step = stepOffset; if dir[up] > 0 or constrained: step = 0
up = (dir[up] >= 0 ? dir[up] : 0) on the up axis; down = (dir[up] < 0 ? dir[up] : 0); side = dir with up zeroed
probe = 0
if side != 0 and step > 0:
    up[up] += step
    if volume is a capsule: probe = normalize(side) * radius
temporal box from max(up, side, down); updateTouchedGeoms
pass 0 (UP):   callbacks = !constrained; if !constrained:
                 if doSweep(up, maxIter 1) and nbCollisions: flags = Above
                     delta = center[up] - originalHeight (double); if step > delta: step = (float)delta
pass 1 (SIDE): callbacks = !constrained; save P0 = center; shapeHit = false
               if doSweep(side, maxIter = mMaxIter 10) and nbCollisions:
                 flags |= Sides
                 if handleSlope and shapeHit and dir[up] <= 0:
                   N = contact normal; if N[up] >= -1e-6 and N[up] < slopeLimit and dot(N, upAxis) != 0:
                       center[up] = P0[up]; hitNonWalkable = true
               if probe != 0 and !hitNonWalkable:            (Unity/Ubi step probe)
                   save callbacks, callbacks = false; save P1 = center
                   if doSweep(probe, 1) and nbCollisions == 0:
                       v = 0; v[up] = -step
                       if doSweep(v, 1): if nbCollisions == 0 or N[up] >= slopeLimit: canStep = true
                   center = P1; restore callbacks
pass 2 (DOWN): save P2 = center; nbCollisions = 0
               if side != 0: down[up] -= step
               shapeHit = false
               if doSweep(down, maxIter 1, minDist, extraIterations = 1) and nbCollisions:
                   flags |= Below
                   if handleSlope and shapeHit and dir[up] <= 0 and !canStep:
                       N = contact normal; if N[up] >= -1e-6 and N[up] < slopeLimit and dot(N, upAxis) != 0:
                           hitNonWalkable = true
                           if !constrained: return            (flags not written; Controller::move re-runs constrained)
                           center[up] = P2[up]
               if handleSlope and shapeHit and dir[up] <= 0:
                   N = contact normal; if N[up] >= 0 and N[up] < slopeLimit and !canStep:
                       hitNonWalkable = true
                       if !constrained: return
                       normalizeSlide (+0xc5) = true
                       X = |dir[up]| + max(0, center[up] - originalHeight)       (double)
                       md = minDist <= X ? minDist : X * (1 / mMaxIter)
                       v = 0; v[up] = -(float)X
                       doSweep(v, maxIter = mMaxIter, minDist = (float)md)
                       normalizeSlide = false
*flagsOut = flags
```

#### SweepTest::doSweepTest `FUN_00850c90`
```
if direction == 0: return false
currentPos = volume.center; target = currentPos + direction (double); +0xc3 = 0
while maxIter--:
    dir = (float)(target - currentPos); updateTouchedGeoms(swept volume box)
    len = |dir|; if len < minDist: break (does not move)
    dir /= len; if dot(direction, dir) <= 0: break
    dist = contactOffset + len; hasMoved = true
    if !collideGeoms(dir, dist → C): currentPos = target; break
    if C.geom is a user obstacle (type 0/1): obstacle callback
    else: +0xc3 = 1, contact normal (+0x98) = C.normal, shape-hit callback (OnControllerColliderHit) if +0xc4
    if extraIterations and first collision and C.geom is a user obstacle: maxIter += 8   (00850f69..f76: only on the
                                                     obstacle branch; shapes get no extra iterations, so a walkable slope
                                                     or a step edge does not make the down pass slide)
    nbCollisions++
    contactPointHeight (+0xb4) = (float)C.worldPos[up]
    if C.distance > contactOffset: currentPos += dir * (C.distance - contactOffset)
    n = C.normal; if constrained: n[up] = 0, normalize (if non-zero)
    r = dir - n * (2 * dot(dir, n)), normalize; t = r - n * dot(r, n); if +0xc5: normalize t
    remaining = |target - currentPos| (float); target = currentPos + t * remaining
*nbCollisions out; volume.center = currentPos; return hasMoved
```

#### Touched geometry: `updateTouchedGeoms` `FUN_008508b0`, `findTouchedGeometry` `FUN_008549b0`
- Cache: when the query box is not inside the cached box, the cached box = query box scaled 1.5x about its centre; static
  shapes are gathered, then dynamic, then user obstacles (`FUN_00850340`). Dynamic shapes are re-gathered once per move (+0xc6).
- `scene.overlapAABBShapes(box, static|dynamic, activeGroups, groupsMask)`, then each shape is skipped when: it belongs to a
  controller (tag `'CCTS'`), has `NX_SF_DISABLE_COLLISION`, is the controller's own shape, the pair is ignored
  (`IgnoreCollision`), or it is a trigger. Types: 1 sphere `FUN_008525b0`, 2 box `FUN_008529c0`, 3 capsule `FUN_00852780`,
  5 convex `FUN_00853e00`, 6 mesh `FUN_00852c10`, 7 heightfield `FUN_00853590`; plane and wheel ignored.
- Mesh/heightfield: `overlapAABBTriangles(worldBox)` → triangle indices; `getTriangle(idx)` (+ edge triangle, flags) stored
  float relative to the touched-geom offset (the box centre, double); a mirrored mesh swaps vertices 1 and 2.
- Since every sweep stays inside its query box, any superset of the touching geometry gives the same hits (only the order of
  exact ties can differ).

#### Sweep dispatch `FUN_0084fed0`, table `0x00cb6d40` = `gSweepMap[volume][geom]`
Keeps the closest hit (strictly smaller distance). Capsule row (geom order UserBox, UserCapsule, Mesh, Box, Sphere, Capsule):
`0084fa10 0084f740 0084fd30 0084f030 0084f2c0 0084f500`. The adapters build our capsule as `center ± height*0.5` on the up axis
(relative to the geom offset, float) and call NxUtilLib (global `DAT_00d232d4`, `NpUtilLib::vftable 0x00c56a54`):
- Mesh `0084fd30`: `NxSweepCapsuleTriangles(up, nbTris, tris, edgeFlags, center, radius, height, dir, length, …, cachedIndex)`;
  the cached triangle index per pass is kept at +0x7c[pass].
- Box `0084f030`: `NxSweepBoxCapsule(box, capsule, dir, …)`; impact point = closest point on the box from
  `NxSegmentOBBSqrDist`; d == 0 → point and normal zeroed.
- Sphere `0084f2c0`: `NxSweepSphereCapsule(sphere, capsule, -dir, …)`; d == 0 → point and normal zeroed.
- Capsule `0084f500` / user capsule `0084f740`: `NxSweepCapsuleCapsule(ours, theirs, -dir, …)`.

NxUtilLib slots used: 0x108 SweepBoxCapsule (`a22a40`→`a21260`), 0x10c SweepBoxSphere, 0x110 SweepCapsuleCapsule
(`a22b00`→`a202c0`), 0x114 SweepSphereCapsule (`a22b60`→`a200b0`), 0x118 SweepBoxBox, 0x11c SweepBoxTriangles (`a208a0`),
0x120 SweepCapsuleTriangles (`a22eb0`→`a226e0`), 0x124 PointOBBSqrDist (`a18010`), 0x128 SegmentOBBSqrDist (`a19230`).

### 4. Sweep math (Core/Common/src/SweepTests.cpp)

#### SweepCapsuleTriangles `FUN_00a226e0`
- `dir` with the up component zeroed is zero (`FUN_00a165a0`, sign ignored) → vertical move: sweep only the leading
  sphere: `center[up] += ±height*0.5` (sign of dir[up]) and `SweepSphereTriangles` (cached-index variant `FUN_00a21000`).
- else: extrude each triangle by the capsule segment (`FUN_00a1ee80` OBB of the sweep for culling, `FUN_00a1db80`):
  per triangle with `dot(normal, dir) <= 0` (back faces skipped) and overlapping the sweep OBB, emit 7 triangles from the
  triangle shifted by ±half-segment: one cap (chosen by the sign test), then the 6 side triangles of the 3 edge quads,
  each flipped (`FUN_00ad7650`) if it faces along dir; an index map points back to the source triangle. Then the indexed
  `SweepSphereTriangles` `FUN_00a20dc0` with the sphere at `center`, the capsule radius. Edge flags are not used.

#### SweepSphereTriangles `FUN_00a20dc0` (indexed) / `FUN_00a21000` (cached index first)
```
d = length; best = -1; dirExt = dir*length; dpc0 = dot(center, dir)
for each tri:
    if !CoarseCull(center, dir, d, radius, tri): continue          FUN_00a1cce0
    if !CullTriangle(tri, dir, radius, length, dpc0): continue     FUN_00a1cd90
    n = (p0-p1)x(p0-p2), mag = |n|; if mag == 0: continue          FUN_00a16b40 (also area = mag*0.5)
    if dot(n, dir) > 0: continue; n *= 1/mag
    if !SweepSphereTriangle(tri, n, center, radius, dir, &t): continue   FUN_00a1c8b0
    t' = t + dot(n, dir) * 0.01; if t' < d: d = t', best = i       (bias: prefer faces opposing the motion)
if best < 0: return false
ComputeImpactData(tri[best], center, dirExt, radius, &hit)       FUN_00a1f780 (indexed variant: failure → no hit)
normal = normalize(center + dir*d - hit)
d -= dot(normalize(triNormal), dir) * 0.01                        (normal recomputed FUN_00832e50)
```
- CoarseCull: `e = sqrt(distPointSegSq(center, dir, d, triCentre)) - radius - 1e-4`; keep if e < 0, else keep if any
  vertex has `|v - triCentre|² >= e²` (`FUN_00a1cc30`: clamped projection, dir unit).
- CullTriangle: `dp_i = dot(p_i, dir)`; reject if `min(dp) > radius + length + dpc0`; reject if all `dp_i < dpc0`.

#### SweepSphereTriangle `FUN_00a1c8b0`
```
R = n * radius; if dot(dir, R) >= 0: R = -R
r = RayTriSpecial(center - R, dir, p0, p1, p2, &t, &u, &v)        FUN_00a1c5c0
if r == 0: false
if r == 2: return t >= 0 ? t : false                              (face hit)
w = 1 - u - v; P = (p1*u + p2*v) + p0*w                           (point in the plane)
regions (u, v): u<0,v<0 → vertex test (0,1,2)
                u<0,v>=0: u+v>1 → vertex test (2,0,1) else edge (0,2)
                u>=0,v<0: u+v>1 → vertex test (1,0,2) else edge (0,1)
                u>=0,v>=0 → edge (1,2)
vertex test(i0,i1,i2) FUN_00a1c7b0: if dot(P-p[i1], p[i0]-p[i1]) < |p[i0]-p[i1]|² → edge (i0,i1)
                                    elif dot(P-p[i2], p[i0]-p[i2]) < |p[i0]-p[i2]|² → edge (i0,i2)
                                    else vertex i0: RaySphere(center, dir, maxT 100, p[i0], radius)  FUN_00a1c6f0
edge (a,b): RayCapsule(center, dir, capsule(p[a], p[b], radius)) FUN_00a173e0; t = 1 hit ? t0 : min(t0,t1); t >= 0
```
- RayTriSpecial (Moller-Trumbore): `e1 = p1-p0, e2 = p2-p0, pv = dir x e2, det = e1·pv`; `|det| < 1e-6` (strict both
  sides) → 0; `inv = 1/det; tv = orig - p0; u = (tv·pv)*inv; qv = tv x e1; v = (dir·qv)*inv`;
  `u<0 || u>1 || v<0 || u+v>1` → 1 (u, v valid, t not written); else `t = (e2·qv)*inv` → 2.
- RaySphere: `m = sphereCentre - origin; b = dir·m; c = m·m`; `r² >= c` → t = 0, true; `b <= 0` → false;
  `b - maxT > r` → false; `disc = r² - (c - b²)`; disc < 0 → false; `t = b - sqrt(disc)`; true if `t <= maxT`.

#### RayCapsule `FUN_00a173e0` (Ice version of Eberly's line/capsule; segment on [0, L] from p0)
```
W = p1 - p0; L = |W|; W /= L; basis: if |W.x| >= |W.y|: inv = 1/sqrt(W.z²+W.x²), U = (-W.z*inv, 0, W.x*inv)
                                       else: inv = 1/sqrt(W.z²+W.y²), U = (0, W.z*inv, -W.y*inv)
V = normalize(W x U); D = (U·dir, V·dir, W·dir); s = 1/|D|; D *= s; P = (U·(o-p0), V·(o-p0), W·(o-p0)); r² = radius²
if |D.z| >= 0.9999999 or |D| < 1.1920929e-7:        (parallel)
    disc = r² - P.x² - P.y²; if disc < 0: 0
    D.z < 0: t = {(P.z + root)*s, -s*((L - P.z) + root)}; D.z > 0: t = {-(root + P.z)*s, s*((L - P.z) + root)}; 2
a2 = Dx²+Dy²; a1 = Dx Px + Dy Py; a0 = Px²+Py² - r²; disc = a1² - a0 a2; disc < 0 → 0
disc <= 0: t = -(a1/a2); keep if 0 <= P.z + t D.z <= L (returns 1 at once)
else: root; t = (-a1 - root)/a2, (root - a1)/a2, each kept if z in [0, L]; 2 kept → return
hemisphere p0: a1 += P.z D.z; a0 += P.z²; disc = a1² - a0: tangent (==0) or the two roots, kept if z <= 0
hemisphere p1: a1 -= D.z L; a0 += (L - 2 P.z) L; roots kept if z >= L
every kept t is multiplied by s; return the count (max 2)
```

#### ComputeImpactData `FUN_00a1f780` (hit point of a sphere swept onto a triangle)
Triangle plane normal (`FUN_00a168a0`), 2D basis on the plane (`FUN_00a17110`/`FUN_00a16fd0`), triangle projected to 2D.
`FUN_00a1f5b0`: plane interval `FUN_00a1f160`: `NV = n·V, dist = n·C + d`; NV == 0 → |dist| > r ? miss : [0,1];
else `t0 = (r - dist)/NV, t1 = (-r - dist)/NV`, sorted, miss if t0 > 1 or t1 < 0, clamped to [0,1]. Circle radius² over
time `r² - (dist + t NV)²` = `c0 + c1 t + c2 t²`. At t0: circle centre K = C2 + t0 V2; if the circle meets the triangle
(`FUN_00a17290`) the hit is K lifted to 3D (`FUN_00a17160`); else the moving circle vs the polygon edges (`FUN_00a1f380`).
**Not finished:** `FUN_00a17290`, `FUN_00a1f380` and their helpers still to be read.

#### Other pairs
- SweepSphereCapsule `FUN_00a200b0`: non-degenerate capsule → RayCapsule(sphere.centre, dir, capsule with radius
  rA+rB), `t` (1 hit: t0, else min) kept if `0 <= t < length`; impact: closest point on the segment (`FUN_00ae0660`
  + `FUN_00a16ad0`), normal = normalize(sphere centre at impact - that point), point = that point + normal * capsule radius.
  Degenerate capsule → sphere/sphere (`FUN_00a1fff0`).
- SweepCapsuleCapsule `FUN_00a202c0`: Minkowski parallelogram of the two segments (4 corners), ray vs its two triangles
  (`FUN_00a1b540`, culled) → t in [0, length); else 4 edge capsules (RayCapsule, radius rA+rB), min t in [0, length);
  impact from the closest points of the two segments at t (`FUN_00a1b370`), normal normalized, point weighted by the radii.
- SweepBoxCapsule `FUN_00a21260`: the box's 12 triangles (`FUN_00a1fd90`, corners `FUN_0084ae60`, index table `0x00ccb208`)
  extruded by the capsule segment (`FUN_00a1ce30`, asserts `NbTris<=12*7`), then the indexed SweepSphereTriangles from the
  capsule centre with the capsule radius.
- SweepBoxTriangles `FUN_00a208a0` (only for box controllers; Unity uses capsules): 8 box corners vs the triangle, 3
  triangle vertices vs the box (face normals `0x00ccb190`), 12 edge pairs (`FUN_00a2fd80`).

### 5. Implementation (2026-11-30)
`CW_Godot/src/Port/Physics/PhysX/`:
| file | content |
|---|---|
| `PxMath.cs` | `V3` (NxVec3: SSE float ops, x87-style double dot rounded to float), `D3` (NxExtendedVec3), `Tri`; RayTriSpecial, RaySphere, RayCapsule, point/segment, segment/segment, closest point on a triangle |
| `PxSweeps.cs` | CoarseCull, CullTriangle, SweepSphereVsTri, SweepSphereTriangles (indexed + cached), Extrude, SweepCapsuleTriangles (vertical case + extrusion), SweepSphereCapsule, SweepCapsuleCapsule, box triangles |
| `PxWorld.cs` | the colliders as PhysX shapes in **Unity space** (port x negated, exact): sphere, capsule, box (12 triangles), mesh (world triangles + BVH, Unity index order = front faces, negative scale flips), terrain as the PhysX heightfield (rows = x, columns = z, int16 samples recovered from `m_Heights * 32766`, `heightScale = scale.y / 32766`, tessFlag 1 triangulation), CharacterController capsules for queries. Cached per collider, rebuilt when its Transform moves (`Transform.WorldVersion`) or `PhysicsBridge.Refresh` |
| `PxController.cs` | CharacterController::Move / Controller::move / moveCharacter / doSweepTest / updateTouchedGeoms / sweep dispatch as in section 3; double position kept between moves, re-synced only when the Transform was moved by someone else; other controllers as user capsules (layer filter = interaction USE_FILTER) |
| `PxQuery.cs` | `PxEngine` (the switch) and the scene queries: Raycast / RaycastAll / Linecast (front faces only, origin inside a primitive = no hit), SphereCast / CapsuleCast (the controller's sweep kernels; overlaps at the start are not reported), OverlapSphere |
| `PxSelfTest.cs` | `--cw-selftest` case "physx" |

**Switch**: `--cw-physics physx|jolt|auto` or `CW_PHYSICS=...`. `auto` (default) = PhysX while the session uses the original
RakNet protocol (`GameNet.Raknet`: original servers, Options > Legacy servers, or `--cw-transport raknet`), Jolt otherwise;
`jolt` turns PhysX off entirely. The log says which (`[physics] ...`). `PhysicsBridge.MoveController/Raycast/RaycastAll/
OverlapSphere/CapsuleCast` dispatch on `PxEngine.Active`; `CheckCapsule`, rigidbodies, joints and ragdolls stay on Jolt (on
the original servers dynamics are server-simulated and streamed). Diagnostics: `--cw-debug` prints `[px]` lines,
`CW_PX_TRACE=1` traces every sweep iteration (`[px-trace]`).

**Substitutions (do not affect the controller's motion):** ComputeImpactData `FUN_00a1f780` (the reported hit point) is the
closest point on the triangle to the sphere centre at impact (the same point up to rounding); the box/capsule/sphere hit
points are closest points too. The hit point only feeds `OnControllerColliderHit.point` and the contact height (+0xb4),
which moveCharacter never reads. Normals and distances come from the decoded kernels. The OBB pre-cull of the extrusion
(`FUN_00a1d380`) is omitted (it only skips triangles that cannot be hit). Convex MeshColliders use the mesh triangles, not a
cooked hull. Triangle order inside a mesh follows our BVH, not Opcode's (only exact ties can differ).

**Layer matrix**: CW's own matrix (data/project_settings.json) makes Default collide with nothing; players (28/30) collide
with terrain 11, triggers 12, physics 18, physics_move 22 only, so players never block each other (as in the original).

**Verified** (2026-11-30):
- `--cw-selftest`, bay7, case "physx": 17/17 PASS. Kernels against analytic answers (face, edge region, capsule/triangle,
  ray/capsule, capsule/capsule incl. a vertical offset, sphere/capsule). Controller in a test area: rests exactly skinWidth
  above a box (0.08000), stops radius+skin from a wall (0.4800), climbs a 0.2 m step (feet 0.2800), blocked by a 0.5 m step
  (stops at 4.5200 = face - radius - skin), walks up 30 degrees (+4.3 m), not 60 degrees (+0.08 m), stops radius+radius+skin
  from another controller (0.8799), rests on a terrain heightfield; heightfield raycast exact. 400 vertical rays over bay7
  with the player mask: 83 hits, all within 1 cm of Jolt's (worst 0.000), none on one side only (checks the mirror, the
  mesh winding and the heightfield layout against the level as Jolt has it).
- `CW_EXTRA="--cw-transport raknet" _tools/mp_test.sh` (auto mode): server and client report "PhysX 2.8 port", join,
  spawn, client screenshot standing in bay7.
- `CW_PHYSICS=physx _tools/mp_fight.sh`: players grounded, alice's hit-scan kill on bob (raycasts through PhysX), MatchEnd on
  both clients. `CW_PHYSICS=jolt` same run: Jolt everywhere, kill + MatchEnd.
- Found while testing: the DOWN pass's 8 extra iterations apply to user obstacles only (section 3 corrected); with them on
  every hit the controller slid back off step edges and down walkable ramps.

**Not verified**: against the live servers (prediction error with `--cw-debug` `[pred]`, as in [RAKNET](#raknet-transport-was-raknetmd)), and bit-level
equality with the original (x87 rounding is approximated: double dot products rounded to float at the stores).

### 5b. Live results (2026-11-30, public server 92.38.138.12:27450, interchange DM, record mode, account level 0)
Per-second client prediction error vs the server (the ground truth; `[pred]` = client - server), scripted 38 s walk
(`W`/`A`/`S`/`D` + turns), no rendering (rendering made software GL stall 83 s and the key holds expired):
| run | controller | s | snaps > 1.2 m | seconds > 0.1 m | median | notes |
|---|---|---|---|---|---|---|
| jo1 | Jolt (old) | 37 | 7 | 11 | 0.031 | |
| px2 | PhysX | 38 | 2 | 2 | 0.002 | stuck at `Fence/Cube` boxes the server passed |
| px3 | PhysX | 37 | 0 | 4 | 0.021 | `Restricted` boundary box: server stops ~0.2 m further from it |
| px4/px5 | PhysX + Unity-way boxes | 7/9 | 0 | 2/4 | 0.000 | same wall cases (0.44-0.59), killed early |
| px6/px7 | PhysX + Unity-way boxes + server capsule | 14/7 | 0 | 7/0 | 0.143/0.000 | px7 14 m at <= 0.002; px6's error is a respawn fall, see below |
Fixes from these runs:
- **Boxes and meshes the Unity way**: NxBox = TransformPoint(center), transform.rotation, size/2*|lossyScale| (no skew from
  rotated non-uniformly scaled parents); MeshCollider = position + rotation * Scale(v, lossyScale). The skewed construction
  moved interchange's `Fence/Cube` corners by up to 0.2 m.
- **The server's capsule**: `server_player` (buildplayer-server_add) has no CharacterController; `BaseMoveController.Init`
  adds one with radius 0.4 (height 1.74, step 0.35, slope 50, skin 0.08, minMove 0, centre 0: Unity's `Reset`
  `FUN_004c9700` only fits radius/height, overwritten by Init). The client predicts with the `client_*` prefab's radius
  0.3, i.e. 0.1 m closer to every wall than the server (presumably the original client as well). As a RakNet client on
  PhysX, predicting controllers (layer 28) now use radius 0.4 (`PxEngine.ControllerRadius`; `CW_PX_CLIENT_CAPSULE=1` keeps 0.3).
- `--cw-debug` dumps the PhysX controller's touched geometry on every `[pred-diverge]` (`[px-geoms]`, at most 6 per run);
  `CW_PX_PROBE=x,y,z,r` / `CW_PX_REPLAY=...` with `--cw-selftest` list shapes near a point / replay a move offline.
- The scene-ray self-test now scores terrain separately: the port's Jolt terrain splits cells along the other diagonal
  than the PhysX heightfield (tessFlag 1, the original's); non-terrain hits agree exactly on bay7 and interchange.
Open: px6 diverged (0.27 m decaying over ~7 s) right after a respawn while both sides were still falling: the client
started moving before the server accepted input (server falling faster, -2.68 vs -0.36 m/s); spawn/landing timing, not
collision. The server was busy (we were killed every few seconds), so sessions after px3 are short.

### 5c. Exactness pass (2026-11-30, offline)
- **Controller proxy for scene queries**: NxCharacter's `CapsuleController` gives every controller a kinematic proxy actor
  (userData `'CCTS'`) of **0.8 x radius and 0.8 x height**: created at `0084d68b`, resized by setRadius `0084d2e9` /
  setHeight `0084d339`. That proxy is what Physics.Raycast/OverlapSphere/... see of a player; other controllers skip it
  (they use user capsules of the full size). `PxWorld.Build` now uses it (was the full capsule).
  `CharacterController.bounds` is **not** the proxy: `FUN_004c9ce0` (vtable `0x00b79d0c`, slot of 0x00b79d8c) builds the
  AABB from `FUN_004c9450`'s full radius/height, which the port already did. So `BaseMoveController.RayCastGroundCheck`
  (ray down from the bounds' bottom) starts below the proxy and cannot hit the player itself (self-test case added).
- **Extrusion order** (`FUN_00a1db80` mesh, `FUN_00a1ce30` box; identical layout): A = p - e, B = p + e (SSE);
  cap = B if `FUN_00a96880` (SSE dot `(z z' + y y') + x x' >= 0`) else A; then `(A1,B1,B2) (A1,B2,A2) (A0,A2,B2)
  (A0,B2,B0) (B0,B1,A1) (B0,A1,A0)`, each with vertices 1/2 swapped (`FUN_00ad7650`) when its normal faces along dir.
  The port used another quad order and the other diagonals: same surface, but the closest hit is kept with a strict `<`,
  so which triangle (and which region normal) wins a tie differed. Now ported as decoded.
- **Box triangles** (`FUN_00a1fd90`): corners of the local AABB in Ice order (`FUN_0084ae60`: 0 = -x-y-z, 1 = +x-y-z,
  2 = +x+y-z, 3 = -x+y-z, 4..7 the same at +z), index table `0x00ccb208` = `0,2,1 0,3,2 1,6,5 1,2,6 5,7,4 5,6,7 4,3,0
  4,7,3 3,6,2 3,7,6 5,0,1 5,4,0`, each vertex through the box matrix `FUN_00839c90` (SSE:
  `x' = ((R3 y + R6 z) + R0 x) + cx` etc., column-major NxMat33), no re-orientation. The port keeps world corners (bit0 of
  its corner index = Godot +x = Unity local -x) and maps Ice indices onto them; it does not reproduce the per-vertex SSE
  transform order (last-ulp corner positions).
- Checked, nothing to port: the contact height `+0xb4` is written once (`00850fa8`) and never read, so ComputeImpactData
  only feeds `OnControllerColliderHit.point`, which no game script implements. No level has a convex MeshCollider
  (all `m_Convex: 0`), so hull cooking is not used. The mesh OBB pre-cull `FUN_00a1d380` only drops triangles the sweep
  cannot hit.
- Verified: `--cw-selftest` case physx 18/18 (new: proxy ray distance 2 - 0.8 r exact, no self-hit from the bounds'
  bottom); `CW_PHYSICS=physx _tools/mp_fight.sh` kill + MatchEnd on both clients + 3 profiles; `CW_EXTRA="--cw-transport
  raknet" _tools/mp_test.sh` both sides on the PhysX port, spawn. (Both scripts finished their runs but hung in their own
  cleanup until the outer timeout.)

### 5d. Live after the lossyScale fix (2026-11-30, 92.38.138.20:27370 bay5, record mode)
`CW_PRED_DIV=0.003` logged every correction: the server's `speedReducer` in the log is a default (not serialized; the
client's 1.0056 = weapon mobility 70 + skill 3 is right); the steady 1-3 cm offset was the player standing 2.3 cm
further from bay5's `port123/Fence/Cube` boxes than the server. Cause: `Transform.lossyScale` was the product of local
scales; the Cube is rotated (0.5,0.5,0.5,0.5) under a non-uniformly scaled Fence, so its box was 0.145 thick instead of
0.099. Now Unity's GetWorldScaleLossy. After: 0 snaps, worst 0.021 m, 1 of 38 seconds with > 1 cm mean horizontal bias
(was 22 of 30). Still seen: the server's feet 0 to 9.9 mm lower than the client's on bay5's flat terrain (the
TerrainCollider at its minimum, y -7.900; client always exactly skin above it: -6.95 - 0.87 = -7.82). The value changes
only after a move and never exceeds 0.01. Checked and ruled out: the cached-triangle sweep `FUN_00a21000` (same order,
the +-0.01 bias added per candidate and removed at the end, as ported), the controller sizes (server r 0.4 / h 1.74 /
skin 0.08 default, `0x00b79db4` = 0.08), the missing `bay5_add` (the CDN serves 0 bytes for it, so the original client
lacks it too). Not reproducible from the decoded code on a flat heightfield; needs the server's own level data (e.g. a
different terrain version in the server build) to trace further.

### 6. Left
- Bit-level: x87 rounding is approximated (double then float at stores); box corners and mesh triangles are computed in
  world space and made relative to the touched-geometry offset, where the original transforms them in float from the
  shape pose (last-ulp differences); triangle order inside a mesh follows our BVH, not Opcode's.
- Not decoded (no effect on motion): ComputeImpactData's 2D parts, SegmentOBBSqrDist `FUN_00a19230` (box hit point),
  ray/tri culled `FUN_00a1b540` and sphere/sphere `FUN_00a1fff0` (degenerate capsules only), PhysX's own raycast kernels
  (the port's are the analytic tests; distance differences are rounding only).
- Kinematic proxy: Controller::move ends with `moveGlobalPosition` (vtable slot 0x38 = `NpActor::moveGlobalPosition`
  `FUN_00a490e0`), so queries see the new pose after the next simulate; ported (`PxController.Simulate`). Unity's exact
  simulate slot relative to FixedUpdate is assumed (after it).
- A live A/B: `[pred]` error on a public server with `--cw-physics jolt` vs `physx` (needs a login for the test account).

---

## RakNet transport (was RAKNET.md)


Goal: `CW.Port.GameNet` talks the original protocol (RakNet 3.7x, protocol 0x0B + Unity 4's NetworkView layer) so the port can
join the live game servers (host list: `?action=gethosts`, entries ip/port) and the original client can join ours.
Reference: `_reference/unity_player_decomp/raknet/` (NOTES.md, decompiled RakPeer region); Ghidra project ~/ghidra_cw.
`GameNet` (575 lines) already isolates the Unity `Network` API, so only it changes; game code stays untouched.
Rule 4 override (user, 2026-11-29): live servers may be contacted; never send writes (purchases/saves); connect as spectator first.

### Status (2026-11-30): plays on a public server (join, spawn, move, shoot)
Run with `--cw-transport raknet` (both sides; default stays ENet; `--cw-net` is the web switch and is unchanged).
Code: `CW_Godot/src/Port/Net/RakNet/` (`RakBits`, `RakHuffman`, `RakReliability`, `RakPeer`, `UnityNet`).
- Tested live (earlier, by probe): login + `gethosts` and the unconnected ping/pong. `05 ...` (RakNet 4) is ignored.
- Port to port (`CW_EXTRA="--cw-transport raknet" _tools/mp_test.sh`, bay7): join, RPCs both ways, state sync, spawn.
  This proves self-consistency only.
- **Public servers** (fresh list, port in record mode): ping, handshake, Unity join, `GetHostDataFromClient`,
  `OpenConnectionSecure` -> `OpenConnectionFinished` (view IDs, level load). A level below the server's minimum gets
  `OpenConnectionFailed` with the reason. Lists go stale within hours (game servers change ports).
- **Live play, 2026-11-30** (record mode, account `user_id 10139740`, level 0): joined `92.38.138.12:27424`
  (`A|MSK-03-ZKFRT7`, deathmatch, min level 0, empty), `OpenConnectionFinished`, level load, `FinishedLoadingFromClient`,
  spawned (`SpawnFromServer`, hp 100, KAC PDW), walked (`W` held: -18.3,-2.4,51.0 -> -22.4,-2.4,48.7, the forward
  bit `0x4` in the outgoing command), turned, and fired (muzzle flash and impact sparks on screen, clip 30 -> 23). Held
  the session ~55 s until the test quit; no disconnect, no `ShowConnectionProblem`, no resends.
- **What the 5 s drop was**: the anti-cheat heartbeat. The state stream ends with `CygWin32L.GetEmuState()`, a
  per-packet counter that is 0 once the client is flagged; the port's stub sent 0. Same server, counter forced to 0
  (`CW_AC=0`): disconnect **5.1 s after `OpenConnectionFinished`**; with the real counter the session holds. See
  [ANTICHEAT](#anti-cheat-was-anticheatmd) for the decompilation and the server-side rule.
- Not reachable with this account: the populated servers in the list (`162.254.206.132:27602` 9 players,
  `192.155.106.198:27358` 2) require level 40; the join is refused at `OpenConnectionSecure` with the server's
  level message, before the anti-cheat matters.
- **Against the original client: tested, passes** (2026-11-29, `_tools/original_vs_port_test.sh`, inside
  `original_sandbox.sh`'s private namespace — no live server involved). Our dedicated server (`--cw-transport raknet`,
  bay7) hosted on 127.0.0.1:27015; the real unmodified `CWClient.exe` ran the console command `connect 127.0.0.1 27015`
  (the obsoleted `CVars.connect`, still live) while still at the Login popup (anonymous join, userID -1). Our server's
  log shows: protocol version handshake, `GetHostDataFromClient`/`GetHostDataFromServer`, `OpenConnectionSecure` ->
  `OpenConnectionFinished` (view ID batch), then `state in`/`state out` both directions at the client's send rate. The
  client's own debug HUD confirmed it (`UserID: -1`, live FPS counter). The client never logged in through
  replay_server (no recorded credentials for the test account), so it didn't send `StartLoadingFromClient` /
  `FinishedLoadingFromClient` / spawn — this verifies the RakNet+Unity-layer handshake and state sync, not a full match.
  `ServerManagerCommunicator instance not found` is the game's own `SingletoneForm.Instance` log line (every call site
  already null-checks it; harmless, not a RakNet layer issue).

### Conventions
`magic` = `00ffff00 fefefefe fdfdfdfd 12345678`. `guid` = 8 opaque bytes. `addr` = 4 bytes bitwise-inverted IPv4 + u16 port
big-endian. Integers and floats are big-endian unless marked **LE**. Bit fields use RakNet's BitStream (MSB first); "align" =
skip to the next byte.

### 1. Offline handshake
| step | datagram | source |
|---|---|---|
| ping | `01 \| u64 time \| magic` (`02` = answer only if slots are free) | tested |
| pong | `1c \| time \| guid \| magic \| string` | tested |
| open request | `09 \| 0b \| guid \| magic \| addr(server) \| zeros` | `FUN_0098d50c` |
| open reply | `0a \| magic \| guid \| addr(client as seen)`, zero-padded to the request's length | `FUN_0098c267` |

- `09` length = MTU - 28, MTU from `0xc3b83c`: 1492, 1200, 576. 12 attempts, 500 ms apart, four per size; don't-fragment,
  `WSAEMSGSIZE` skips ahead.
- Rejections (`id \| magic \| guid`): `18 \| 0b \| magic \| guid` wrong version; `12` full; `10` address or guid in use;
  `19` refused by slot assignment (reason not confirmed).

### 2. Reliability layer (`FUN_00990def`, `FUN_009911ed`, `FUN_00992ca3`, `FUN_0099275f`)
Datagram header bits: `isValid`, `isACK`.
- ACK: `hasBAndAS`, align, u64 time, [u32 AS], range list.
- else `isNAK`; NAK: range list.
- data: `isPacketPair`, `isContinuousSend`, `needsBAndAS` (names follow RakNet), align, u64 time, u24 **LE** datagram
  number, then messages.

Range list: align, u16 count, each `u8 minEqualsMax | u24 LE min | [u24 LE max if the byte is 0]`.

Message: align, 3 bits reliability, 1 bit split, align, u16 length **in bits**, [u24 LE message number if reliability
2/3/4], align, [u24 LE ordering index + u8 channel (< 32) if 1/3/4], [u32 split count, u16 split id, u32 index if split],
data. Reliability: 0 unreliable, 1 unreliable sequenced, 2 reliable, 3 reliable ordered, 4 reliable sequenced, 5-7 (not used by
the paths read; presumably the ack-receipt variants). A message too big for one datagram is split and its reliability
upgraded (0 to 2, 1 to 4, 5 to 6).
Receive limits: gap over 1,000,000 message numbers is rejected.
Behaviour (CCRakNetUDT):
- ACKs are sent every update (the RTT estimate is never set); the ACK time is the last datagram's time, echoed.
- Resend after 1 s (same reason), at once on NAK. Resend window 512 reliable messages. Dead after 10 s with unacked data.
- Slow start: window `totalAckedBytes / (MTU-28)` datagrams, 2..512; ends on loss or at 512 once the peer reported AS.
  Then `SND` us/byte: x0.99-(SND+1)^2*0.01/251001 or x1.04-(SND+1)^2*0.02/251001 (max 500), decided from 33 RTTs.
- AS (in ACKs when asked): mean of the last 64 arrival rates within [median/8, median*8).
- Datagram payload at most MTU-28-17 bytes; split chunk 20 less. Keep-alive: reliable ping after 5 s without reliable data.

### 3. Connected messages (first byte of a message)
| id | content |
|---|---|
| `00` ping | u64 time (9 bytes) -> `03` pong: u64 echoed time, u64 own time (17 bytes); 5-sample ping and clock offset |
| `04` connection request | `magic \| client guid \| password`; reliability 2 |
| `0e` accepted | addr (client as seen), u16 system index, 10 addr (server's own); reliability 3 |
| `11` new incoming connection | addr (server), 10 addr (client's own); reliability 3 |
| `13` disconnect | |
| `17` | wrong password |
| `1b` | prefix: u64 timestamp, then the real id |
| `05` `06` `08` | secured connection (RSA); the game never enables it |

### 4. RakNet RPC (`FUN_0098a75c`)
`0b`, (optionally after the `1b` prefix): bit nameIsEncoded; name = Huffman string, else compressed u8 index; bit blocking;
compressed u32 payload length in bits; bit hasNetworkID [NetworkID]; payload. A receiver that got a name answers
`07 | encoded name | u8 index` so later calls use the index. `0c` = blocking reply. Strings use RakNet's StringCompressor
(table at `0xcc6bb8`, tree `FUN_00985b86`). Script RPCs may always send the name; `07` replies are optional. Unity sends RPCs with priority 1, reliability 3, channel 0, timestamped.

### 5. Unity layer (`FUN_00627b50` dispatches)
Settings: peers = maxConnections + 2, incoming = maxConnections. Send rate: project 45/s, game sets `n_updaterate` 10
(server), `n_cmdrate` 20 (client).

| id | direction | content |
|---|---|---|
| `83` | client -> server after `0e` | u32 1 (Unity network protocol version); reliability 3 |
| `81` | server -> client | u32 1, u32 server player (0), u32 your player (1, 2, ...), u32 batch size (50), u32 batch count, u32 index of each batch (IDs index*50..+49; batch 0 is the server's, 1..49). Batch count = (minimum IDs - 1) / 50 + 1; the game sets minimum 10 |
| `7f` / `80` | state update / initial full state | sent as `1b \| u64 time \| id \| viewID \| values`. A player's first state of a view is `80`, reliability 3; then `7f`, reliability 1 (unreliable sync). Reliable delta (prefixes "changed" bits) is not implemented: the game does not use it |
| `82` | client -> server | remove buffered RPCs: u32 player, viewID, u32 group |
| `84`-`88` | proxy server | not needed |

- Clients ignore state updates not from the server; both sides drop disabled groups.
- **View ID** (16 or 32 bits; values **LE**, written with `WriteBits`):
  allocated, id < 0x4000: bits `0 1`, id(14). Allocated, larger: `1 0 1`, id(29).
  Scene, prefix < 16 and id < 0x400: `0 0`, prefix(4), id(10). Scene, larger: `1 0 0`, prefix(15), id(14).
- **RPC payload**: viewID, 3 bits mode (0 server, 1 others, 2 all, 3 one player; +4 buffered), [if one player: bit, u32
  player], arguments. The server relays modes 1/2.
- **Argument types**: int, float 32 bits; (state also: char 8, short 16 bits); bool 1 bit; string Huffman, under 4096 UTF-8 bytes; Vector3 3 floats;
  Quaternion 4 floats; NetworkPlayer int; NetworkViewID as above; byte[] int length + bytes; `NetworkMessageInfo` is not
  sent. `int[]` sends the element count and that many bytes (original quirk).
- Internal RPCs: `__RPCRequestViewIDBatch` / `__RPCReceiveViewIDBatch` (u32 batch index);
  `__RPCNetworkInstantiate` (mode 6: int, 16-byte asset GUID, u8 component index or FF, position, rotation, int count, view
  IDs) and `__RPCNetworkDestroy`. The game calls neither Instantiate nor Destroy.

### 6. Game join sequence
Connect, `83`/`81`, then the game's RPC `OpenConnectionSecure(permission, version, password, userID, hash, viewID)` on the
Peer's scene view; the server answers `OpenConnectionFinished` or `OpenConnectionFailed`.

### World space on the wire (2026-11-30)
The wire is the original game's world (Unity space, x as in the map files); the port's own world is x-mirrored (`UnitySpace.Point`
negates x on scene load). Without a conversion a real server's positions land in empty space: live `lighthouse` spawns the player at
x=+171.6 on terrain the port has at x=-171.6, the capsule falls through, the server snaps it back twice a second.
- `Port/Net/WireSpace.cs` `Pos()` negates x, and only when `GameNet.Raknet` (ENet and the in-process `ListStream` stay in the port's
  space; port-to-port RakNet is consistent because both ends convert). Applied to `MoveState` (pos, velocity, moveDir), `EntityState`
  (pos) through `eNetworkStream.SerializePos`, and to the RPC Vector3 arguments in `UnityNet.WireVector` (positions and force
  directions; the only RPCs with Vector3: SpawnFromServer, KillInfoFromServer, ExplosionFromServer, KillFromServer,
  TacticalExplosionFromServer).
- Euler angles and the strafe bits are NOT converted: `BaseMoveController.Move` already produces the mirror image (measured: the same
  yaw gives forward (-sin,0,cos) and right (-cos,0,-sin), the x-mirror of Unity's (sin,0,cos), (cos,0,-sin)). Reversing yaw and
  swapping left/right was tried first and made the client walk the wrong way in x (live error 0.9 along x).
- Found with `--cw-debug` `[pred]` (per-second client-vs-server prediction error from `Prediction.AddServer`) on a public level-0 DM
  server, record mode: before, 4-6 units of Y error and ~2 snaps/s; after, open ground < 0.1 and one snap at first wall contact.
- Also fixed on the way: `TerrainCollider` triangles were wound facing down (rays with HitBackFaces=false missed the ground), and the
  controller climbed faces steeper than `slopeLimit` (step-offset up pass + down pass), 1.2 m above the server at lighthouse's debris
  cubes (53 degrees vs 50). `PhysicsBridge.MoveControllerInner` now cancels a horizontal move that ends higher on such a face, as
  PhysX's controller does.
- Not verified: kills/hit registration, aim direction in shots, grenades and mortars over the wire (their coordinates go through the
  same conversion but were not exercised), maps other than lighthouse/bay7, strafing live.

### Left
- Verification (below). Not implemented: buffered RPCs, `Network.Instantiate`/`Destroy`, reliable delta sync (unused by the
  game), NAT punchthrough, Unity master server, proxy, RSA security; the server browser's live host list is not wired in.
- Not tested live: a match with other players (level gate above), kills, and anything that writes to the account
  (`idsave`/purchases stay blocked by record mode).

### Testing
- Live host list without the game: `_tools/live_hosts.py <email> <password>` (the game's signed `init` + `gethosts`
  queries; prints the servers with players and writes `/tmp/cw_live_hosts.json`).
- Ground truth without live servers (idea, not tried): in `_tools/original_sandbox.sh`, let the original host (console
  `tutorial`, or two clients) and capture loopback UDP with tcpdump. That gives real packets for steps 2-4.
- Then: probe `09` against that local host, then a live server; join live read-only (spectate) last.
- Unknown: whether live servers kick a client without the anti-cheat (`VBuffer`) or check the client version on join.

---

## Anti-cheat (was ANTICHEAT.md)


Source: `CWClient_Data/Managed/cygwin_x32r.dll` (`CygWin32L`, managed, ConfuserEx-protected) plus the traps in
`Assembly-CSharp.dll`. Recomposed source: `_reference/unity_player_decomp/cygwin/CygWin32L.recomposed.cs`.
Status: decompiled, reimplemented in the port (client) and enforced by the port's dedicated server. Verified live on
2026-11-30: a public server (min level 0, deathmatch) accepts the port, which spawns, walks and fires; the same server
drops the port 5.1 s after `OpenConnectionFinished` when the counter is forced to 0.

### 1. What goes over RakNet

Every client state packet (`ClientNetPlayer.Serialize`, `0x7f`/`0x80` state updates) is, in order:

| field | type | written by | read by the shipped server |
|---|---|---|---|
| flags | `short` | `1` always, `\|2` when commands follow, `\|4` when the client is loading | yes |
| loading progress | `int` | only when flags `&4` | yes |
| commands | `UC.Serialize` | only when flags `&2` | yes |
| `PlayerState` | `int` | `equiped << 5 \| isSeat << 2 \| isAim << 1` | yes |
| violation mask | `int` | `Main.UserInfo.Violation.Value` | **no — ignored** |
| emu state | `int` | `CygWin32L.GetEmuState()` | **no — ignored** |

`ServerNetPlayer.Recieve` stops after `PlayerState`; the last 8 bytes are never read in this build. Every 30 s the
client also sends the violation mask as the RPC `SendAdditionalData(int[])`, whose handler in this build is empty.

The two unread ints are the anti-cheat channel, and the server-side rule for them lives in the server build only
(section 5).

### 2. `GetEmuState()` — the heartbeat

```csharp
public int GetEmuState()
{
    if (m__E001 != 0) return 0;          // m__E001 = detected-anything bitmask
    unchecked { m__E002++; }             // ships as an obfuscated x+1; field starts at 1
    return m__E002;
}
```

- The first packet of a session carries **2**, then 3, 4, … — one step per state packet (`n_cmdrate` = 20/s, so it
  climbs ~20/s; it wraps after 2^31 packets, ~3.4 years of streaming).
- It becomes **0** and stays 0 as soon as any check in section 3 fires.
- 0 is also what any client without this code sends — that is the value an emulator or a replayer produces.

That is the whole wire contract: *a flagged or foreign client is indistinguishable from one that never ran the
anti-cheat, and the counter is what the server watches.* No MAC, no challenge, no per-session key: it is an
anti-emulation speed bump, not a cryptographic proof.

### 3. What sets the flag (the checks)

`m__E001` bits. Cadence and reason strings are exact; reason strings also go to the report endpoint (section 4).

| bit | reason | cadence | check |
|---|---|---|---|
| 1 | `EventDllCount` | `AppDomain.AssemblyLoad` | an assembly not in the baseline snapshot and not already seen from a component |
| 2 | `SystemDllCount` | 15 s (`m__E00C`) | `GetAssemblies().Length` changed, or is 0; logs `SysDll: N` |
| 4 | `UnityDllCount` | 15 s | assemblies of every live `MonoBehaviour` ∪ all loaded assemblies changed; logs `UnityDll: N` |
| 8 | `ControlSum_<n>` | 15 s | total type count over all assemblies changed; logs `Control Sum: N`; yields every 300 types |
| 0x10 | `UidChange_realUid_<old>` | every frame | `UserId` changed after being set to non-zero |
| 0x20 | `ScreenBlock` | start +10 s, then `Random(30,45)` s | screen probe: paint a random flat colour, copy the screen beside it, the untouched strip must still be that colour (four corners in rotation) |
| 0x40 | `HackUi` | with the probe camera (`_E00A`) | bottom third of a flat-colour frame must match that colour — an injected overlay shows through |

`HackUi` is a read-only bit in this build: the check logs and never sets `0x40` (its `_E009` result is discarded).

The camera half (`Alloc(camera, texture, renderer, dollsParent)` → `_E001`) poses three scaled "dolls" showing the
previous frame and renders the probe camera; it exists but nothing calls it (section 6).

### 4. Reporting

`_E00D(reason)` deduplicates per reason and then:

1. `awh/?reporter_id=<uid>&user_id=<uid>&type=screen&reporter_nick=<reason>` (relative to `EmuHost`), body `mf=` +
   base64 of a 4-byte little-endian width/height header and RGB triples (`_E009`; not a real BMP);
2. raises `OnEmuFailure(reason)`.

The DLL carries its own HTTP client (`_E012`/`_E019`: raw socket, `SslStream`, certificate validation disabled, cookie
jar, chunked/gzip parsing) and its own control sums (`_E01B`: MD5 over every method body of every loaded type,
XOR-folded, used to sign `mf=`). None of that runs in this build (section 6).

The keepalive is separate and *does* run: `NetEmulation` calls `EmulateUniCon()` when a match is joined and when it is
left, which sends `?action=keepalive[&hostData=<HostInfo.OnlineInfo()>]` and treats a reply whose `data` field is false
as a dead session (`OnJsonDataFalse` → clear cookies, `InitUser(true)`). Recorded live traffic:

```
POST /?action=keepalive&expire=1795709416&sig=c295f49b…   -> {"result":0,"data":1}
```

The `expire`/`sig` pair means the live client sends it through the game's own signed `HtmlLayer`, not through the DLL's
socket code — the live build is newer than this DLL. The port uses `HtmlLayer` (same wire format, same record-mode
gating).

### 5. What the server does with it

Not in this build, which is why this needs stating as inference:

- `ServerNetPlayer` carries `KeepaliveTimerValue = 5f` and `_keepaliveTimer`, decremented in the per-player update.
  When it expires the body does `autoBallanceTimer = 60f;` — a stripped no-op where the disconnect used to be.
- `_keepaliveDisconnected` exists and only ever reads; when set, `Disconnect()` closes with
  `Language.ServerDisconnetKeepAliveError`. Nothing sets it.
- `SendAdditionalData` on the server is empty.

So the 5 s timer, the "keepalive error" reason and the code path are all present and dead. Against public servers the
port was dropped **5.0 s after the join** ([RAKNET](#raknet-transport-was-raknetmd)), which is exactly this timer in the live server build — armed or
re-armed by the client's state packets and fired when the counter they carry is 0.

The live rule, measured 2026-11-30: **a client whose counter is 0 is disconnected ~5 s after the join; a client whose
counter is non-zero stays** — including through a 7 s level load, so the timer is not "counter must advance per packet"
(the earlier guess). The port's dedicated server implements the measured rule on the existing timer: a packet carrying a
non-zero counter re-arms it, packets carrying 0 do not, and it fires only while the last counter seen is 0.

### 6. What is dead in the shipped client (verified against the game assembly)

`grep CygWin32L` over `Assembly-CSharp` reaches only: `GetEmuState` (ClientNetPlayer), `EmulateUniCon` and
`OnJsonDataFalse` (NetEmulation), `GayCheck` (SpectactorGUI, which is `return true`), and the `Obscured*` wrappers.

Nothing calls `Init`, `Alloc`, `Free`, or starts the control-sum coroutine `_E01D`. Consequences:

- the checks of section 3 never ran: `m__E001` stays 0 and the counter never turns to 0 on a real client;
- the camera/doll machinery and the UDP beacon (`_E010`, ASCII `"1"` to `<ip>:11000` every second) never ran;
- `_E00C` (the debug log) is an empty stub;
- so the *only* live anti-cheat on the wire in this build is the counter, the violation mask, and the keepalive request.

The managed traps in `Assembly-CSharp` do run and feed the violation mask directly (section 7).

### 7. The violation mask (the other half, in the game assembly)

`UserInfo.Violation` is an `Int` (obfuscated int with a tamper check); default `1` = `ViolationType.None`.

| value | kind | set by |
|---|---|---|
| 1 | None | default |
| 2 | CeArtmoney | `Int`/`Float` tamper check, `MipmapCheck` |
| 4 | WpeJoiler | `HoneyPot.OnFail` |
| 8 | ProbablyWh | `UserGraphics`, honey pot |
| 0x10 | Wh | honey pot |
| 0x20 | MsilExpert | honey pot |
| 0x40 | Inj | `Main` (injection report), honey pot |

`HoneyPot` ORs the kind in, POSTs `?action=honeypot&user_id=` with the mask, and on the reply shows the banned popup
and sets `banned = 1`. `Peer.JoinGame` refuses to send the join RPC while `Violation != 1`, so a flagged client cannot
join through its own UI. The mask also rides in every state packet (section 1).

### 8. What the port does now

Client — `CW_Godot/src/Lib/cygwin_compat/CygWin32L.cs` (replaces the stub that returned 0):

- `GetEmuState` is exact: starts at 1, first packet 2, increments, 0 when flagged.
- `Init` is called from `NetEmulation` (the shipped build never called it), so the checks run. Cadence, bit values and
  reason strings are the original's.
- `EmulateUniCon` / keepalive go through `HtmlLayer` (signed, blocked in record mode like every other write);
  `OnJsonDataFalse` keeps the original behaviour.
- Reports go to the `awh/` path with the original body shape, also through `HtmlLayer`.

Switches:

| switch | effect |
|---|---|
| `CW_AC` unset / `1` | counter + polls (default) |
| `CW_AC=heartbeat` | counter only, polls off |
| `CW_AC=0` | counter is 0: the client looks like one without the anti-cheat (test/emulator path) |
| `CW_AC_RENDER=1` | also run the screen-block probe (needs a rendered frame; off by default) |
| `CW_AC_LOG=1` | print what the polls see and flag |
| `CW_ACSERVER` unset / `1` | server: drop a client whose state packets carry the counter 0 (5 s timer) |
| `CW_ACSERVER=strict` | also drop on a non-`None` violation mask (our rule; the original's is unknown) |
| `CW_ACSERVER=0` | server accepts everyone (private/dev servers) |

Server — `ServerNetPlayer.Recieve` reads the two trailing ints; a non-zero counter re-arms the existing 5 s
`_keepaliveTimer` (a 0 does not, which is what makes a 0-sending client get dropped while it keeps sending). On expiry
the kick goes through `_keepaliveDisconnected` and `PlayerDisconnected(Language.ServerDisconnetKeepAliveError)` — the
game's own leave path, so the teardown runs outside `BaseServerGame`'s player loop. `_disconnecting` keeps that from
racing a normal leave. Both transports are covered: bytes report the trailer as remaining bits/32, and the game's
virtual-player `ListStream` (single-player and any in-process server) as remaining values — it was the `ListStream` gap
that first dropped offline players.

Backend — `server/src/Api.cs` answers `?action=keepalive` with the live body `{"result":0,"data":1}`.

#### Deviations, and why

- **Assembly counts are foreign-only.** The original compared raw `GetAssemblies().Length` and the total type count.
  On .NET 10 the BCL loads assemblies on first use (`System.Net.Security` at the first HTTPS call, `System.Formats.Asn1`
  with the first certificate chain), which flagged every port client within seconds — measured, see the check's comment.
  The port counts assemblies outside the Init snapshot and outside Microsoft's signing keys; an injected assembly or
  DLL still shows up, lazy framework loading does not.
- **Keepalive and reports use `HtmlLayer`** instead of the DLL's private socket client, because the live traffic is
  signed this way and record mode must gate the writes.
- **`GetTypes()` failures are tolerated** (`ReflectionTypeLoadException` → its resolved types) so one bad dependency
  cannot kill the poll; the original let it throw.
- **The render probes are off by default.** `Alloc`/`HackUi`/`ScreenBlock` need a rendered framebuffer and a probe
  camera that the shipped client never created; offline/headless runs have no stable frame. `CW_AC_RENDER=1` enables
  the screen probe.
- **No `awh` upload in record mode** — the report URL has no `?action=` (it is `awh/?reporter_id=…`), so it is now
  listed as a write explicitly in `WebArchive.IsWrite` and blocked like `idsave`/`buykit`; the flag still fires and
  `OnEmuFailure` still runs.
- **The server rule is the measured one, not "must advance".** An honest client's counter pauses whenever its state
  stream pauses (loading, hitches), so requiring an advance kicked a port client mid-load at emu=15. What the live
  server demonstrably rejects is the value 0.

### 9. Open questions

- ~~The live server's exact rule~~: measured on 2026-11-30 — 0 is rejected after ~5 s, non-zero is accepted (see §5).
  Whether the live build also rate-checks the value is unknown; nothing observed suggests it.
- Whether the live build's `HackUi`/`ScreenBlock`/report code still exists: this build's is detector-only.
- The native layer is untouched and separate: `CW_Data_x86.dat` (`Ivar_Thread.dll`, packed) is not part of the RakNet
  channel ([EXE_REPORT](#executable-and-client-investigation-was-exereportmd) §7).

### 10. Verified

| check | how | result |
|---|---|---|
| live join, spawn, walk, fire | `--cw-net record --cw-transport raknet`, `92.38.138.12:27424` (min level 0, DM, empty), account level 0 | `OpenConnectionFinished` -> level load -> `SpawnFromServer` (hp 100, KAC PDW) -> `W` moves us (-18.3,-2.4,51.0 -> -22.4,-2.4,48.7, command bit `0x4`) -> fire (clip 30 -> 23, muzzle flash + impacts); ~55 s until the test quit, no disconnect, no connection-problem event |
| the 5 s drop is the counter | same server, `CW_AC=0` | disconnect **5.1 s** after `OpenConnectionFinished`; with the counter, the session holds through a 7 s level load |
| server kick path | port-to-port, client `CW_AC=0`, dedicated `CW_ACSERVER=1` | `[ac] dropping alice: anti-cheat counter is 0`; the client never spawns; only the known `bay7_add` level error |
| server accepts the real counter | `mp_test` over RakNet and over ENet | spawn both ways, no drops |
| offline single-player | `_tools/run_match.sh bay7` | reaches MATCH START (before the `ListStream` fix the local player was dropped 5 s after spawn) |
| two-player match | `_tools/mp_fight.sh` | `MatchEnd` on both clients, 3 profiles saved, no anti-cheat drops |
| rendered match | gate shots | bay7 MATCH START 1, bay5 MATCH START 1, MAE in the known stale-baseline range (36.5 / 25.0), no new errors |

### 11. Reproducing the decompilation

```sh
# ILSpy export of the managed assembly
ilspycmd -p -o /tmp/cyg Unity/AssetRipper_Export/PrimaryContent/Assemblies/cygwin_x32r.dll
# strings -> plain text, and the flattened reading copy
_tools/cygwin_deobf.py strings  /tmp/cyg/cygwin_x32/CygWin32L.cs
_tools/cygwin_deobf.py annotate /tmp/cyg/cygwin_x32/CygWin32L.cs /tmp/cyg/ac.cs
_tools/cygwin_deobf.py condense /tmp/cyg/ac.cs | less
```

The string table is the 16-byte embedded resource `uzYB`; the decoder is
`out[i] = (char)(in[i] ^ (res[key & 15] | key))`. Each flattened body's block order is the order the state machine
runs, so the assignments read in sequence once the `num`/`goto` bookkeeping is dropped.

---

## Executable and client investigation (was EXE_REPORT.md)


Static analysis only: Ghidra on `CWClient.exe`, .NET metadata and decompiled C#, `strings`, PE parsing. Neither the client
nor any of its DLLs was run. "Inferred" marks conclusions the code was not fully read for.
Material: `_reference/unity_player_decomp/exe_review/` (local, gitignored). Network protocol: [RAKNET](#raknet-transport-was-raknetmd).

### 1. Main findings
1. `CWClient.exe` is the **Unity engine player** (4.1.5f1). No Contract Wars string or logic was found in it; the game is in
   `CWClient_Data/Managed/Assembly-CSharp.dll`, plain unencrypted .NET.
2. The whole **network protocol** the original uses can be read from the exe; most of it now has been ([RAKNET](#raknet-transport-was-raknetmd)).
3. The engine's web requests **do not verify TLS certificates**.
4. There are **two anti-cheat layers**: a managed one (`cygwin_x32r.dll` + traps in the game code) and a packed native DLL
   (`CW_Data_x86.dat`) whose payload cannot be read statically.

### 2. Files
| file | what it is |
|---|---|
| `CWClient.exe` (9.8 MB) | Unity player, PE time 2013-06-06, MSVC 10, PDB name `UnityPlayer_Symbols.pdb`, 1488 named exports, unsigned, no overlay or TLS callbacks. Looks stock (inferred: no stock copy to compare) |
| `CWClient_Data/Mono/mono.dll` | Unity's Mono, 2013-05-27, standard build path (not compared with stock) |
| `CWClientLauncher.exe` | .NET/WPF updater and start button ([EXE_ADDITIONS](#port-gaps-found-in-the-executable-was-exeadditionsmd) section 4) |
| `CW_Data_x86.dat` | XOR-encoded native DLL, built 2017-07-10 (section 7) |
| `CWClient_Data/Managed/*.dll` | game code and libraries (section 6) |
| `CWClient_Data/Managed/BabelOut/Assembly-CSharp.dll` | obfuscated copy of the game DLL left in the build (names replaced by private-use characters); the player loads the readable one |

### 3. Libraries compiled into the exe
PhysX (with Opcode and mesh cooking), RakNet 3.7x (protocol byte `0x0B`, UDT-style congestion control, RPC map, Huffman
string compressor, RSA/BigInt, NAT punchthrough client), FMOD (WinMM and DirectSound output), OpenSSL **1.0.0g** (Jan 2012),
libcurl, zlib 1.2.3, Substance, Theora/Vorbis, FreeType, navigation module. OpenSSL 1.0.0g has publicly known
vulnerabilities.

### 4. Engine behaviour read from the exe
#### Command line
| switch | effect |
|---|---|
| `-screen-width N` / `-screen-height N` | used only if N >= 300 / >= 200 |
| `-screen-quality N` | used if N > 0 |
| `-adapter N` | display adapter |
| `-popupwindow` | borderless window |
| `-batchmode` | no graphics window; refused with a message without a Pro licence |
| `-single-instance` | exits if another instance is running |
| `-nolog`, `-logfile`, `-cleanedLogFile` | log control |
| `-silent-crashes`, `-no-dialogs` | suppress dialogs |
| `-force-d3d9`, `-d3d11`, `-opengl`, `-gles11`, `-gles20`, `-d3d9-ref` | graphics device |
| `-force-gfx-direct` / `-st` / `-mt` | render threading |
| `-connectserver` | present; effect not read |

#### Startup, files, registry
- Needs SSE2, then `<exe>_Data/`, then `Mono/mono.dll` and `Managed/`. Log: `_Data/output_log.txt`.
- PlayerPrefs: `HKCU\Software\Absolutsoft\Contract Wars`, value name `<key>_h<hash>`, hash = 5381, then `h*33 ^ char`
  (matches the installed values). Resolution and fullscreen are kept as `Screenmanager *`.
- The game stores `Login`, `SavePass`, `FirstStart` and `Password` there; `Password` holds the server's `sessionHash`.
- Crashes write a `Crash_` folder (`crash.dmp`, `error.log`, `report.ini`). No upload code or address was found.

#### Web requests (`WWW`)
- libcurl, user agent `UnityPlayer/4.1.5f1 (http://unity3d.com)`, follows redirects.
- **`CURLOPT_SSL_VERIFYPEER` = 0.**
- Proxy from `UNITY_PROXYSERVER` or the Internet Explorer settings.

#### Internet addresses built in
`masterserver`, `facilitator`, `connectiontester`, `proxy` `.unity3d.com` (and `*beta`). Used only by the matching Unity
network features. No analytics or telemetry address was found.

#### Script API
2669 engine functions are registered by name; 2635 were mapped to addresses (`icalls_map.txt`), so any engine behaviour
can now be looked up directly.

- `Mathf.PerlinNoise(x, y)` = `(noise(|x|, |y|) + 0.69) / 1.483`; `noise` is `FUN_0065c1f0`, the same function the terrain
  details use: Ken Perlin's improved noise (standard permutation table at `0xcac770`, quintic fade, z = 0, fade input
  clamped to 1). This replaces the port's "approximation" with the real formula.

### 5. Networking (summary; details in [RAKNET](#raknet-transport-was-raknetmd))
- Read: offline handshake, datagram and message headers, ACK ranges, connection accept, ping/clock, RPC encoding, Unity's
  join, state sync, view IDs, instantiate, and the type encodings.
- Not read: congestion control and resend timing, the Huffman table, NAT/proxy, encryption (the game never enables it).
- The game uses a small part: server/connect, RPC, `AllocateViewID`, **unreliable** state sync, groups and scope.
  No `Network.Instantiate`/`Destroy` calls.
- Original-game quirk: the engine only supports `byte[]` arrays in RPCs; the game's `int[]` call (`SendAdditionalData`)
  sends the element count and then that many *bytes*. The receiving method is empty in this build.

### 6. Game assemblies
| assembly | types | methods | notes |
|---|---|---|---|
| Assembly-CSharp | 1070 | 8322 | the game, client and server code; only native calls are the three in `VBuffer` |
| BabelOut copy | 1090 | 8393 | obfuscated |
| cygwin_x32r | 37 | 354 | anti-cheat helper (obfuscated, strings encoded) |
| DecalSystem.Runtime | 47 | 326 | decals library |
| firstpass / UnityScript | | | water and image effects |

- Other realms in the same build: VK, Odnoklassniki, Facebook, Friendster, Kongregate, KG, Mail.ru; `--dev`, `--dev2` and
  `--vanilla` select `dev`, `dev2` and `cw-revival.contractwarsgame.com`.
- `StaticInfoHelper.GetUserDeviceIdMd5` (device identifier) has no caller.

### 7. Anti-cheat
#### Managed (readable)
- `Obscured*` types and the game's own `Int`/`Float` wrappers detect memory edits; an impossible texture limit is a trap.
  `HoneyPot` then reports `?action=honeypot` and shows the banned popup. Violation kinds: CeArtmoney, WpeJoiler,
  ProbablyWh, Wh, MsilExpert, Inj.
- `MipmapCheck` (not on Unix): renders a test texture to detect altered mipmaps, reports `?action=awh`, may upload a
  screenshot.
- `cygwin_x32r` (`CygWin32L`), from its decoded strings (logic inferred): periodic checks of loaded-DLL counts, newly
  loaded assemblies, checksums of `Assembly-CSharp` and itself, user-ID changes, injected UI, blocked screenshots and decoy
  "dolls"; sends `?action=keepalive` and `awh/` reports with screenshots through its own socket HTTP client. Parts are
  skipped on Unix.
- The violation flags also travel to the game server in the player's state stream.

#### Native (`CW_Data_x86.dat`)
- Once per session after the profile loads: deletes `*HO_*` files in the drive root, writes the decoded DLL there as
  `HO_<random>.dll`, loads it, calls `Load(userID)`, unloads and deletes it.
- One export (`Load`), internal name `Ivar_Thread.dll`; code is packed (`IVAR0` empty on disk, `IVAR1` entropy 7.9).
- Visible imports: process, thread and CPU-affinity calls, Windows **service enumeration**, one Winsock call (`connect`).
  They may belong to the packer rather than the payload. **What it does is unknown**; it was not unpacked or executed.

### 8. Security and privacy notes (original client)
- Login sends email and password (or session hash) in the query of a GET request (`InitUser.cs`), over plain HTTP unless
  started with `--uselayer` (HTTPS). Later requests carry an MD5 signature made with a shared secret from the login reply.
- TLS certificates are not checked, so HTTPS would not protect against interception either.
- Joining a game server sends it your user ID and the login reply's `hash` (`OpenConnectionSecure`), so whoever runs a
  server receives them.
- The native DLL runs unreadable code on the user's machine, and deletes files matching `*HO_*` in the drive root.

### 9. Not examined
Rendering, physics, audio and animation internals beyond the earlier shadow and terrain work; the RakNet congestion
control; `mono.dll` internals; the installer; the unpacked anti-cheat payload.

---

## Port gaps found in the executable (was EXE_ADDITIONS.md)


Sources: `Unity/decomp/CWClientLauncher` (read in full), the original `CWClient.exe` (imports, switch and internal-call
strings, the existing notes in `_reference/unity_player_decomp/`; function bodies not re-decompiled), `ProjectSettings.asset`,
and greps of the game and port code. Found by reading code unless marked **tested**. Nothing was run in the game.

### 1. Missing behaviour that affects the game (do first)
- [ ] **`OnTriggerEnter` / `OnTriggerExit` are never sent.** `src/Port` has no dispatch and connects no Area3D signals
      (`PhysicsBridge.cs` only creates the areas; the only collision message sent is `OnControllerColliderHit`).
  - `TacticalPoint` (site, construction, lighthouse, interchange, overpass): the capture lists (`bears`/`usecs`) and the
    client's `InPoint` are filled only there, so points should be impossible to capture.
  - `CollisionDetector` (added by `ServerMoveController`): `IsCollides` stays false, so no `bruno_helix` damage.
  - `RainCollider` (base): `OnEnter`/`OnExit` never fire.
  - `ActivateTrigger`: no instance in the data.
  - Needs Unity's rules: which pairs raise it (collider/rigidbody/trigger), the layer collision matrix, both sides notified.
- [ ] **Exit game does nothing on Linux.** `Main.ExitGame` (`Main.cs:728`, used by popups, `Login`, `MipmapCheck`) calls
      `Process.CloseMainWindow()`, which returns `False` on Linux (**tested**, .NET). Should reach `CW.Port.App.Quit()`
      (game-code edit: needs your OK). Windows behaviour under Godot untested.
- [ ] **Fullscreen ignores the chosen resolution.** `Display.SetResolution` resizes the window, then switches mode; no content
      scale exists, so fullscreen renders at desktop size. Unity renders at the chosen mode. The game assumes at most 1920 wide.
- [ ] **Renderer not set in `project.godot`.** Shaders are only tested with `--rendering-driver opengl3`; a plain launch uses
      Forward+. Set `renderer/rendering_method="gl_compatibility"`.

### 2. Player settings (the original's values)
| Setting | Original | Port now |
|---|---|---|
| Window title / company | "Contract Wars" / "Absolutsoft" | "CW Recomp" / none |
| Default size / fullscreen | 1024x768, fullscreen on | Godot default (1152x648, windowed) |
| Resizable window | no | yes (Godot default) |
| Icon | in the exe resources; `CWClientLauncher/cw_icon.ico` | none |
| Last size and mode | saved by the player (`Screenmanager Resolution Width/Height`, `Is Fullscreen mode`) | not saved |

### 3. `CWClient.exe` command-line switches
- [ ] Worth adding: `-screen-width`, `-screen-height`, `-popupwindow`, `-batchmode` (map to the `--cw-dedicated` path),
      `-single-instance`, `-screen-quality`.
- Also present, little or no use here: `-nolog`, `-silent-crashes`, `-no-dialogs`, `-adapter`, `-force-d3d9/d3d11/opengl/gles*`,
  `-force-gfx-st/mt/direct`.
- The game's own `--` arguments already pass through `--cw-game-args`.

### 4. Launcher (`CWClientLauncher.exe`)
It does only this: compare the `Version` file (1.67973) with `gw-01/adm.php?q=setting/getVersion`; if different, download
`cdn-01/standalone/Build.zip` and unzip it over the folder; then Start button + "Single threaded rendering" checkbox
(`-force-gfx-st`). English and Russian texts.
- [ ] Optional: a start screen or updater for the port. Not needed offline; the live URLs would have to be replaced.
- [ ] **Guard the in-game self-update** (`Globals.cs:515-575`): if server globals carry `LauncherVersion`, the game downloads
      `Launcher.zip` and unzips it over the working directory (the local file is read with a `\` path, so on Linux it is never
      found). Not seen in a plain/base64 search of `archive.jsonl`; relevant for live or record mode.

### 5. Smaller engine gaps
- [ ] `OnApplicationFocus` not sent: `CWSABuyRequest` (balance refresh after a web purchase). `Main`'s focus forward targets
      `FocusController`, which is attached nowhere in the data.
- [ ] `OnBecameVisible` / `OnBecameInvisible` not sent: `AnimationsThird` never pauses off-screen soldier animation (speed).
- [ ] `OnFailedToConnectToMasterServer` (`Peer.cs:364`) not sent: matters only once online.
- [ ] Gamepad: no joypad input, `GetJoystickNames()` is empty, joystick entries of the `Horizontal`/`Vertical` axes are
      ignored, joystick keys cannot be bound.
- [ ] `Mathf.PerlinNoise` is an approximation (`Flicker`, `LocalDustParticlesParent`, `Noise`). The exact formula is now
      read from the exe ([EXE_REPORT](#executable-and-client-investigation-was-exereportmd) section 4).
- [ ] Physics settings not reaching Godot (code reading + printed Godot defaults): `Physics.gravity` is never applied
      to Godot rigid bodies (they get 9.8, Unity -9.81); Godot adds its default 0.1 linear/angular damping to each body's drag; solver
      iterations, sleep thresholds, bounce threshold and max angular velocity are stored only.
- [ ] Other documented approximations: reverb zones (`AudioBridge.cs`), `CharacterJoint` limits (`Physics.cs`), IMGUI layout
      (`UiLayout.cs`).

### 6. Large features
- [c] **RakNet + Unity 4 NetworkView layer** (`--cw-transport raknet`; join live servers, original client joins ours):
      implemented from the exe, compile-checked only. Details and what's left: [RAKNET](#raknet-transport-was-raknetmd).
- [ ] **Distributable build:** no `export_presets.cfg`; the CDN mirror path is hardcoded to `~/Desktop/CW/Unity/_cdn`, and data is
      opened through `GlobalizePath("res://data/...")`, which does not work from an exported pack.
- [ ] Server rules and missing recordings: `server/ACTIONS.md`; ladder and rating data ([PLAN](#plan-and-open-items-was-planmd)).
- [ ] Performance (fragment shaders / overdraw, [PROGRESS](#progress-log-2026-11-28-onward-was-progressmd) 2026-11-29).
- [ ] Verification owed: a person playing in a window; all maps and weapons ([PLAN](#plan-and-open-items-was-planmd) J).

### 7. Not worth adding
- Anti-cheat (`CW_Data_x86.dat`, XOR-decrypted to a DLL by `VBuffer`, which also deletes `*HO_*` files in the drive root):
  stays disabled. Whether live servers expect it is unknown.
- Unity splash, screen-selector dialog (disabled in the original), crash-dump handler.
- Stubs with no effect: `ParticleEmitter`, `LineRenderer`, `BlitMultiTap`, replacement shaders, audio spectrum/output data,
  `GL.Viewport`, `GL.ClearWithSkybox` (only `SunShafts`, whose fields appear in no data file).
- Engine systems in the exe that the game code never names: NavMesh, Cloth, WheelCollider, Microphone, WebCam/Movie
  textures, compute shaders, location services.

---

## Delegation notes, retired (was DELEGATE.md)


**No delegated tasks are open (2026-11-28).** The tasks below (REWRITE 4.1b-2, branch `native-space`) are done; their open finding
(weapon switch) is in [PLAN](#plan-and-open-items-was-planmd) §D. The Godot-space context below is still accurate; file paths: bridges moved from
`src/Port/Engine/` to `src/Port/<area>/` (AGENTS.md "Layout").

Read `AGENTS.md` first; its hard rules apply. This file adds the context and limits for these tasks.

### Context: the game now runs in Godot space
Unity is left-handed; the port now keeps every position and rotation in **Godot space**: a Unity point (x,y,z) is (-x,y,z), S = diag(-1,1,1).
- point/direction: (x,y,z) -> (-x,y,z). Quaternion: (x,y,z,w) -> (x,-y,-z,w). Unity Euler angles (x,y,z) -> (x,-y,-z). Scale: unchanged.
- Matrices: S·M·S. Axial vectors (angular velocity, torque): -S·v. Rotation axis + angle: axis -> S·axis, angle -> -angle.
- Converters: `CW.Port.UnitySpace` (`src/Port/Space/UnitySpace.cs`): `Point`, `Rotation`, `Euler`, `Point4`, `Matrix`.
- The shim keeps Unity's *meaning* for the game code (`src/Port/Engine/Vectors.cs`, `Transform.cs`):
  - `Quaternion.Euler(x,y,z)` takes Unity angles and returns the Godot-space rotation (`EulerRad(x,-y,-z)`); `eulerAngles` returns Unity angles.
    `Quaternion.EulerGui` = Unity's convention unmirrored (2D GUI matrices only).
  - `Vector3.Cross(a,b)` = `CrossRaw(b,a)` (Unity's result for mirrored inputs). `CrossRaw` = geometric cross.
  - `Quaternion.AngleAxis(angle, axis)` = `AngleAxisRaw(-angle, axis)`; `ToAngleAxis` returns the negated axis.
  - `transform.right` = rotation * (-1,0,0).
  - `Camera.worldToCameraMatrix` = Scale(-1,1,-1) * worldToLocalMatrix (Unity camera space from Godot world).
- Equivariant (no change needed): +,-,*, Dot, Lerp, Slerp, q*q, q*v, LookRotation, FromToRotation, TRS, distances, AABB tests.
- NOT equivariant (needs care): literal x components of local offsets, world `.x` used directionally, Unity-data curves for local x,
  axial vectors, anything handed to the Unity-space generated shaders (`shaders/gen`, see `UnitySpace.ShaderVector/ShaderMatrix`).
- Already fixed (don't redo): BaseMoveController strafe, Bober, CameraShaker, AnimatedTransform, OpticSight, Thermal `_vec`,
  WireSplineGenerator, DecalsAndTracersData smoke, ServerAmmunitions offset, WinterScript snow start, RadarGUI map/hit, Spectactor3D,
  EntityNetPlayer right, shader edge (`_YVec0/1`, `_WorldLightDir`, `_GFogCamToWorld`, `_FrustumCornersWS`), LightBridge, ShadowBridge,
  TerrainDetails, Renderer.bounds, mesh tangents, Rigidbody angular velocity/torque, hinge limits.

### Limits (strict)
- **Do not build while the lead agent runs tests** (they share the DLL). Task 1: write the file, don't build; the lead builds it.
  Tasks 2 and 3: read-only, no build, no edits.
- Never `dotnet build --no-incremental`/`clean`; never run the game, `run_match.sh`, `mp_*.sh`, or Godot.
- Don't edit: `src/Port/Engine/{ShadowBridge,UnityLoader,Vectors,Transform,Components,Assets,PhysicsBridge,Physics,LightBridge,
  ImageEffects,TerrainDetails,SelfTest}.cs`, `src/Port/Space/UnitySpace.cs`, any file under `src/Game/` or `src/Lib/`.
- Invent nothing (AGENTS.md rule 2). No network. Don't commit; leave changes in the working tree and list them in your report.
- Reports go into `_reference/delegate/<task>.md` (create the folder). Brief: file:line, finding, reason, proposed change.

### To-do
- [x] **1. Mirror-convention self-test** — new file `CW_Godot/src/Port/Space/SpaceSelfTest.cs`, `namespace CW.Port`,
  `internal static class SpaceSelfTest { internal static void Run(Action<bool, string, string> report) }`, same style as
  `src/Port/Runtime/TransformSelfTest.cs` (seeded `System.Random`, 2000 random cases, tolerance 2e-4, one report line per check plus
  a summary). Reference = the frozen Unity math in `CW.MathRef` (`src/Port/Math/MathRef.cs`). For random Unity-space inputs u
  (vectors, unit quaternions, Euler angles in [0,360)), with g = the mirrored input (via `UnitySpace`), check:
  - `U.Quaternion.Euler(e)` == `UnitySpace.Rotation(R.Quaternion.Euler(e))` (compare with 1-|dot|).
  - `UnitySpace.Rotation(qg).eulerAngles` equals the reference eulerAngles of qu, compared as rotations (Euler(result) vs qu), not raw angles.
  - `U.Vector3.Cross(Point(a), Point(b))` == `Point(R.Vector3.Cross(a, b))`.
  - `U.Quaternion.AngleAxis(ang, Point(axis))` == `Rotation(R.Quaternion.AngleAxis(ang, axis))`; `ToAngleAxis` round-trips through `AngleAxis`.
  - `U.Quaternion.LookRotation(Point(f), Point(up))` == `Rotation(R.Quaternion.LookRotation(f, up))`.
  - a GameObject's `transform.rotation = Rotation(qu)`: `transform.right/up/forward` == `Point(qu * R right/up/forward)`.
  - `transform.Rotate(e)` and `RotateAround(Point(p), Point(axis), ang)` vs the same on a reference built from MathRef (Unity:
    Rotate(e, Self) = rotation * Euler(e); RotateAround rotates position about p and rotation by AngleAxis(ang, axis) on the left).
  - Destroy every GameObject created (`U.Object.DestroyImmediate`).
  Then tell the lead the line to add to `src/Port/Engine/SelfTest.cs` (next to `Try("transform", ...)`); don't edit it yourself.
- [x] **2. Audit report** (`_reference/delegate/audit.md`, read-only) of the handedness sites not yet fixed, in `CW_Godot/src/Game/**`
  and `CW_Godot/src/Lib/**` (skip pure 2D GUI code: OnGUI/`ui.`/Rect math, screen-space values). Look for:
  literal `new Vector3(a, b, c)` with non-zero a used as a *local* offset/direction (localPosition, TransformPoint, TransformDirection,
  `rotation * v`); `.x` of world positions used directionally (left/right decisions, signed offsets; symmetric uses like bounds,
  distances, abs are fine); `localPosition`/`localEulerAngles` built from AnimationCurves or serialized Unity data; angular velocity /
  torque; values passed to `material.SetVector/SetMatrix` or `Shader.SetGlobal*` that are world-space (check them against
  `UnitySpace.ShaderVector/ShaderMatrix`); `Mathf.Atan2` / `Vector2.Angle` on world x/z. For each: file:line, the code, why it
  breaks under the mirror, the proposed fix (e.g. negate x), confidence (sure / likely / check).
- [x] **3. Weapon-switch bug** (`_reference/delegate/weapon_switch.md`, read-only). Symptom: in a match, key 1 (primary/secondary
  toggle) shows no visible switch, although `ToggleTo(Secondary)` runs on client and server. Trace from the key
  (`CWInput`/`UKeyCode`) through `ClientAmmunitions`/`BaseAmmunitions` toggle, the weapon models' activation and the arms
  animations (`src/Port/Engine/Animation.cs` legacy semantics: CrossFade, layers, `AnimationState.enabled/weight/time`). Report the
  call chain, the suspected cause with file:line, and a proposed shim fix (game code must not change, AGENTS.md rule 1).
- 2026-12-02 Spanish, coverage sweep (Stop hook: whole game not shown). Static: every quoted text passed to a UI draw call in the game code, every scene text and every ESLang value checked against the Spanish tables; Russian literals hard-coded in the original (bank services, Hall of Fame title/months/mock entry, "ТОР 300") now Spanish; mode names translated (Todos contra todos, Eliminación por equipos, Designación de objetivo, Conquista táctica) incl. their descriptions; "[Legacy]" server prefix -> "[Heredado]"; mouse buttons "clic izq./der." (was BIR/BDR). Help screen: its 4 CDN screenshots (img/help) show the Russian UI, now Spanish versions made by `_tools/lang_es/help_es.py` (labels erased and redrawn with the interface wording) in `data/lang/es/help/`, served like the map pictures. Port bug found there: a label whose wrap mode changed was sized before Godot updated its minimum size and kept the one-line width for good (help callouts ran across the picture, in every language); `UiText.Place` now re-applies the size for 2 frames after a wrap change. Screenshot checks (throwaway backend, separate prefs): bank, Hall of Fame, roulette, server list, every Career tab incl. clans, all 4 help tabs, match HUD/scoreboard/spectator; overflowing labels shortened (clan tabs/headers, server list columns, help callouts). Not reached in the test: match results (the short-match switch did not end the round).
- 2026-12-02 Spanish, last checks. Match results screen: new dev switch `--cw-match-results <when>:x` shows it with sample data (4 players, rewards) as MatchEndFromServer would; both pages checked in Spanish, the reward list's skill lines overflowed ("Habilidad \"Impuestos recaudados a los jugadores\"") -> "Hab." + short skill names. Clan apply button ("APLICAR"/"SOLICITAR" two lines touching) compared with English: the same in English ("APPLY"/"REQUEST", also "WITHDRAW"/"ALL REQSTS"), original layout. Backend switch label "Vanilla" -> "Original" ("Actual" is already Spanish). Kept on purpose: BEAR/USEC (faction names), EXP (the game's abbreviation, used by the Spanish text too), key names (F12).
- 2026-12-02 Spanish, more screens checked (login, bank history/services, all 4 settings tabs, weapon tooltip, 3D weapon view, repair dialog, camo card). Fixed: bank history comments (server writes them in English: "Progress bonus (2) level", "WEAPON BUY (...)") formatted in Spanish (`SpanishText.BankComment`); control key names (Space, LeftShift, Mouse0...) in ui.json; weapon names/ammo/variant labels (`_tools/lang_es/weapons_names_es.py`); weapon mod and camo names/descriptions, sent by the server in Russian/English to every language, now from `data/lang/es/ModsEs.json` (`_tools/lang_es/mods_es.py`, applied in MasteringMod/CamouflageInfo); repair dialog "PRECIO" overlapped the price -> "COSTE". Not reached by screenshot: the weapon customization screen (locked until the weapon's w-task is done on the test account).
- 2026-12-02 Spanish, real match end checked: dedicated server with `--cw-matchend 100s` (the game's own admin "match end") ends a real match; the client got MatchEndFromServer and all three result pages (match, your results, best player) are Spanish. Weapon customization screen checked (opened from the orange mastering badge, no w-task needed): slot labels and attachment names/descriptions from ModsEs.json. Not reachable here: the league (menu button only when the server sends a league level; this backend does not) and the "Actual"/"Vanilla" realm button (PopupGUI.RealmSwitcher is never called). Server-to-client messages carry no fixed text (the client builds them from Language); chat is player text. "premio por victoria/derrota" capitalized.
- 2026-12-02 Spanish league window checked: no ladder/info reply was ever recorded, so the dev switch `--cw-league <when>:x` fills LeagueInfo with sample season/user data through the game's own parsers, shows the CW LEAGUE menu button and opens the window. Compared with English: fixed the Spanish-only overlaps (search button "BUSCAR PARTIDA" over its arrow -> "EMPAREJAR", "POTENCIADORES" cut -> "MEJORAS", "abandonos"/"Victorias"/"Abandonos" colliding -> "aband."/"Vict."/"Aband."), prize labels in Spanish order ("Puesto 1", "Puesto 101-300"), and the logo picture's Cyrillic "ЛИГА" (Russian in English too) is "LIGA" in Spanish (`_tools/lang_es/league_logo_es.py`). The matchmaking/result league views need the live league service.
- 2026-12-02 Spanish league matchmaking/result views checked: `--cw-league-step <when>:<search|ready|waiting|end>` drives them through the game's own ClientLeagueSystem entry points (OnSendRequest, SetMatchData+OnReadyGame/OnWaitingPlayers, MatchEnd) with sample match data; all Spanish. Found and fixed: ClientLeagueSystem set the mode name as hard-coded English ("TEAM ELIMINATION"...) -> Language headers, short in Spanish to fit the label ("ELIM. POR EQUIPOS", "DESIG. DE OBJETIVO"); the round-start mode banners (DMHeader/TDSHeader/TEHeader/TCHeader) and their ui.json entries had been left English -> "TODOS CONTRA TODOS", "DESIGNACIÓN DE OBJETIVO", "ELIMINACIÓN POR EQUIPOS", "CONQUISTA TÁCTICA" (Micra has the accented capitals); checked in a real match with bots.
- 2026-12-02 Spanish: the unused "Actual"/"Vanilla" backend switch (PopupGUI.RealmSwitcher, never called by the game) can be drawn in the login dialog with `CW_SHOW_REALM=1` (dev check only); checked both states in Spanish: "Actual" and "Original" (the Vanilla label via ui.json).
- 2026-12-02 Launcher language picker (user: "add a language selector to the launcher too"; "ask for a reload when they change it"): dropdown at the top right of every launcher stage (English / Español / Русский). A pick saves the Language preference and opens a dialog in the picked language: "Restart now" restarts the game with the same arguments (OS.SetRestartOnExit, Godot args + the game's args after `--`), "Later" applies it at the next start; picking the language the run started with asks nothing. Clicks on the picker do not leave the welcome screen. Checked with screenshots (separate prefs): picker and list, Spanish and Russian dialogs, Later, restart into the Spanish launcher. The launcher's own texts have no Russian table: in Russian they stay English (the game is Russian).
- 2026-12-02 Launcher in Russian (user: "translate the launcher into russian too"; "weapon type caption? add them in spanish too"): `data/lang/ru/launcher.json` (89 phrases, made by `_tools/lang_ru/launcher_ru.py`): every launcher text (sections, buttons, files/convert/download status, login, errors, import dialog, the weapon type caption). `SpanishText.ApplyLocale(RU)` loads it as Godot locale "ru" and `SpanishText.L/F` use it in Russian (the game itself stays on RUSLang; game code only checks `SpanishText.Active`, still Spanish-only). Welcome caption's weapon type (ASSAULT RIFLE...) was English in every language: now passed through L, Spanish entries added to ui.json (FUSIL DE ASALTO, FUSIL DE FRANCOTIRADOR, FUSIL DE TIRADOR SELECTO, CARABINA, SUBFUSIL). Checked with screenshots (separate prefs): Russian welcome + caption, install-folder prompt, files check result, login page; all fit.
- 2026-12-02 MasterServer on an Android box over ADB (user: "can you install the remastered server to the device via ADB?"): X96 X6 (Android 11, arm64) at 192.168.1.44, `/data/local/tmp/cwmaster`, port 8080 (LAN). `MasterServer/android_deploy.sh` builds and installs it. The plain linux-bionic self-contained build (Mono runtime) crashes in monovm_initialize outside an Android app -> NativeAOT with the NDK (r27c). Two NativeAOT fixes: reflection JSON is off (config.json was written as `{}`) -> `MasterJson` source-generated context for Config and accounts (same camelCase file format, checked on the PC build: register, restart, login), and every `JsonArray.Add<T>` / `JsonSerializer` on Dictionary in LegacyBackend replaced by JsonNode (0 AOT warnings); .NET crypto needs OpenSSL and Android's libssl lacks its symbols -> Termux's OpenSSL 3 (aarch64, SHA-256 checked, user approved) in app/lib via LD_LIBRARY_PATH. Checked: /v1 register + login over the LAN, and the real game (launcher, Remastered = 192.168.1.44:8080) logged in, loaded a fresh profile and reached the main menu. Test account removed afterwards. Not started at boot.
- 2026-12-02 Match server as an Android app on the X96 box (user: "can you install the master server and a match server in it?"; chose the Android app build over a Debian chroot; then "document it for now"). NOT running yet: boots, loads the pack, converted data, archive and the `build` level, stops before login. Details and open items: MatchServer/README.md (Android). Changes: export presets "Match Server (Android)" (the 5.2 GB pack) and "Match Server (Android app)" (105 MB APK, main.tscn + CWBoot.cs, built-in args); CWRecomp.csproj targets net9.0 for GodotTargetPlatform=android (Godot's prebuilt Android template); CWRecomp.sln (Godot export needs it); project.godot import_etc2_astc=true (required for Android, nothing re-encoded); CWBoot: `--cw-resource-pack` (official templates refuse --main-pack from outside the app), `--cw-env`/`--cw-env-file`, invariant culture (Android .NET used the device locale: "0,01"), CW_LOGIN_EMAIL/PASS read lazily (static fields read them before --cw-env applied), GC LatencyMode setter guarded (PlatformNotSupported on Mono, it aborted InitUser); `CW.Port.CmdLine` (+ `--cw-args-file`, used by the 9 command-line readers: Android drops `am start` extras); WebArchive `CW_ARCHIVE_DIR` (data/server via GlobalizePath only exists in the project folder, also true of the Linux export); LocalContent: no Wine cache folder -> no listing (untested). MatchServer/android_run.sh, android.env (private). Godot 4.7.2 .NET export templates installed from the official release (SHA-512 checked). Found on the way, not fixed: a machine without the original game in Wine has no `build.unity3d` (the launcher deletes downloaded bundles after converting), so the splash's DownloadBuild fails and stops there.
- 2026-12-04 Rust match server, phases 12-14 (goal: "implement all the phases of the matchServer"; user: "do not use agents", then "document everything for now"). Bots + navmesh ported to `MatchServerRs` (cw-bots, cw-game/src/bots; bay7 test: bake, spawn, walk). Phase 13 tooling: `--cw-perf` lines (work time, thread CPU of the slowest frame and its sections, RSS) and `tools/soak/soak.sh`; interchange + 12 bots: 20 fps, 4-7 ms average work, RSS ~362 MiB flat. The soak gate fails: 520-740 ms CPU spikes inside the bots' tick before its cost timer, most likely the full nav map rebuild after jump links are turned off (not confirmed). Phase 14: MatchServer run/build/local_bots/android scripts run the Rust server (`ENGINE=godot` keeps the Godot one, Godot Android script renamed android_run_godot.sh), docs updated (MatchServer/README, README, REMASTERED, HOTSPOTS, BOTS). Godot server: `--cw-bot-seed`. Not done: the spike fix, the 6 h soak with clients, the Android build (no rustup target/cargo-ndk here), the oracle gates. Details: MatchServerRs/PROGRESS.md.
- 2026-12-04 Rust match server: bot-nav spikes fixed (user: "fix the spikes"). Cause: each jump link a stuck bot turned off made `cw_nav::NavMap::sync` rebuild the whole map iteration, whose link connection step scans every polygon for every link (interchange: 553 x 21332, ~550 ms). Now a link on/off only refreshes the iteration's link snapshot (connections don't depend on it), and the full link build picks candidate polygons from an XZ grid (same picks as the full scan, ties included; unit tests compare both). Soaks (interchange TE, 12 bots, 4-5 min, warm-up 30 s): PASS, 0 frames over 50 ms, worst 30-39 ms; boot frame 558 -> 65 ms. Still open: 6 h soak with clients, Android build, oracle gates.
- 2026-12-09 Offline-with-bots fixes from a Windows tester's report (scopes gray, attachments reset offline, no bot death animation, corpses at the player's feet, blood in the player's face, bots not fighting). Verified on Linux (Vulkan Forward+, headless cage on the GPU, offline bay7 with server bots), screenshots + log lines; Windows/D3D12 not run. **(1) Cloned physics bodies** `[x]`: `ObjectCloner.CloneHierarchy` copied `Collider.m_Body/m_Shape/m_Synced*`, `Rigidbody.m_Godot` and `Joint.m_Joint` with the other fields, so a pooled soldier's clones shared the source's RigidBody3D/StaticBody3D: hitboxes sat where another instance was, ragdolls started from there (bot vanished on death, corpse at the player's feet), and shots hit the misplaced boxes (blood puffs at the camera). The clone now drops them and `PhysicsBridge.Attach` builds its own (`Runtime/Internals.cs`). 19 kills: 0 body/bone mismatches at unfreeze, no body shared by two colliders; blood puffs 24-30 m away at the bots. **(2) Offline attachments** `[x]`: `Downloader.DownloadMeta` asks `<bundle>.meta` before each bundle; offline had no answer (the replay keeps no CDN files), so every weapon/attachment loaded on demand failed. `LocalContent.Resolve` answers a converted bundle's `.meta` with an empty body (= no size; the CDN does the same for `<map>_add`). **(3) Scopes** `[x]`: `CW FX/OpticSightW` (16 magnified optics) was generated from its first pass only (a `Blend Zero Zero` alpha clear: black/gray lens). The original masks with the screen alpha: a `ColorMask A` pass marks the lens, a GrabPass copies the screen, later passes draw ×100 enlarged/shifted copies of the lens (camera image, vignette, reticle) with ZTest Always and KIL where the grabbed alpha < 0.5. `arb2gd.py gen_alpha_mask_chain` keeps the passes 1:1 and moves the mask to Godot's stencil (mask pass: stencil write, no color, `Offset 0,-100000` as +0.0059605·w on clip z; later passes: stencil test, their own clip position, depth test off, `next_passes` chain). `CW FX/Collimator` (26 red-dot/holo sights) is the same scheme with an additive color pass that scales by the grabbed alpha: 4 stacked stencil levels (alpha > 0.01/0.25/0.5/0.75, refs 38-41, the additive pass once per level with `compare_less_or_equal`, weights summing to each band's midpoint) — approximated, the original uses the exact alpha (1 level drew the glow halo as a solid blob). `Blend Zero Zero` mapped to `blend_disabled`, which Godot spatial shaders don't have: `Hidden/ScreenMask` and `CW FX/Collimator` never compiled; it is now opaque black (ScreenMask is a depth mask in the optic camera). `GeneratedShaders`: `next_passes` chains (any length, all filled), and a material whose texture is a camera RenderTexture without its viewport yet is bound when `CameraBridge.EnsureTargetViewport` creates it (the lens was built before the optic camera's first render and kept the placeholder). New `arb2gd.py --source FILE.shader` regenerates one shader from an extracted ShaderLab text (here from the CDN's optic_acog/optic_kobra bundles) and merges it into index.json. Seen: ACOG lens shows the optic camera's magnified view with the vignette; Kobra shows its chevron with glow. Not seen: the ACOG reticle (dim scene; it fades with `_NormalHideness` off-axis), full-ADS framing against the original. **(4) Bots fighting**: not reproduced — normal frame rate, bots kill each other (13 kills in 30 s with 6 bots; "BOT Granite killed BOT Flint"); the earlier 0 came from a 1 fps software renderer; (1) also misplaced their hitboxes. **(5)** Offline `?action=keepalive` (the host's minute ping, never matches a recording) answered `{"result":0,"data":1}`; it threw KeyNotFound "data" every minute. Dev: `--cw-aimfire` targets server bots too. `compile_linux.sh` 0 errors.
