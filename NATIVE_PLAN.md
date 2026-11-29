# Unity shim → native Godot: plan

> 2026-11-28: phases 1-4 are done (see REWRITE.md). Paths `src/UnityShim/<Bridge>.cs` below now live in `src/Port/<area>/` (AGENTS.md "Layout").

Today the decompiled game (`CW_Godot/src/Game`, 866 files / ~114k lines) runs unchanged on a Unity API emulation
(`CW_Godot/src/UnityShim`, 29 files / ~11.7k lines). This plan replaces the emulation with native Godot in four
phases. Each phase ships on its own and must pass the regression gate before the next one starts.

Game use of Unity APIs (grep of `src/Game`, 2026-11-27): IMGUI 204 files/3247 uses · Material/Shader/Renderer 71/847 ·
Transform 97/726 · Animation 73/556 · GetComponent 86/413 · coroutines 56/201 · WWW/AssetBundle 34/194 ·
networking 13/161 · physics 25/150 · Input 42/214 · PlayerPrefs 4/22.

Rules that still apply in every phase (AGENTS.md): **invent nothing** (every value comes from the decompile/Unity data),
offline only, keep `archive.jsonl` private, run only under `xvfb-run` with `--rendering-driver opengl3`.
A port changes APIs, never numbers or behaviour.

## Regression gate (run before and after every item; results go in PROGRESS.md)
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

## Phase 1: content to Godot assets (no game-code changes) — instructions for the agent doing it

**Goal:** stop rebuilding content at runtime. Today the loader parses Unity JSON, loads CDN textures with
`Image.LoadFromFile` and builds materials on every load. After phase 1 the content is pre-built Godot resources, and
the game sees exactly the same Unity objects, fields and pixels as before.

**Hard limits for phase 1:**
- Don't touch `src/Game/` (AGENTS.md rule 1 still applies in this phase).
- The game still receives `UnityEngine.GameObject`/`Component` instances with every serialized field set before any Awake
  (see the `UnityLoader` header comment). Phase 1 changes where the data comes from, not what the game gets.
- Generated output is produced by tools in `_tools/`. Never hand-edit it, and never hand-edit `shaders/gen`.
- If AssetRipper output is wrong, fix the fork (`_tools/AssetRipper_src`, its own git repo), not the result.
- Don't re-import the whole Godot project or re-export all assets unless the item needs it, and say so in PROGRESS.md.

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
      `LoadLevel loaded all content`. Add a PROGRESS.md entry with the numbers.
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

**Done when:** load time is measured lower than the 1.0 baseline, every gate check passes on bay7 and bay5, and PLAN.md/
PROGRESS.md are updated. Report: what changed, load time before/after, gate results.

---

## Phase 2: native nodes under the bridges (no game-code changes)
- 2.1 Physics: `Physics.cs`/`PhysicsBridge.cs` → plain Godot bodies/shapes with Unity layers mapped to Godot layers/masks
  (layer collision matrix from `data/project_settings.json`); raycasts through `PhysicsDirectSpaceState3D` only.
- 2.2 Audio: `InputAudio.cs` AudioSource → `AudioStreamPlayer3D`, with Unity's rolloff curves mapped (custom curves → `attenuation_model` + curve where possible; document the gaps).
- 2.3 Particles: `ShurikenParticles.cs` → `GPUParticles3D` + `ParticleProcessMaterial` for prefabs whose modules map
  one-to-one; the CPU simulation stays for the rest (list which in PROGRESS.md).
- 2.4 Lights/shadows/camera bridges: remove per-frame copying where a Godot node property can be set once and updated on change.

## Phase 3: port the game code, one subsystem at a time (rule 1 lifted for the subsystem being ported)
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

## Phase 4: coordinates (last; may be skipped)
Game logic is in Unity's left-handed space; the bridges mirror x. Only after phase 3: switch game math to Godot space
and delete the conversions (`Transform.ToGodot`, `PhysicsBridge`, `CameraBridge`, `SceneVisuals`, `LightBridge`,
`ImageEffects`). Highest risk, lowest payoff: decide when phase 3 is done.

## Phase 5: game code off the UnityEngine surface (2026-11-28)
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

### Remaining (2026-11-28, after 5.1-5.8 on branch `native-5`; surface then 3,829 lines in `src/UnityShim`; after 5.10-5.12 `src/UnityShim` is gone)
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

### Cleanups found in 5.1-5.8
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
