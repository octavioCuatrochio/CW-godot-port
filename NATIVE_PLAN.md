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
