# HOTSPOTS.md — static performance analysis of the CW port

Started 2026-12-01. This is a **static** analysis (no new profiling run): every `src/**/*.cs` file, the
shader set, and the two HTTP backends in the workspace were read or scanned for work whose cost grows with
frame rate, entity count, projectile count, network packet rate, or user interaction.

The port already has a measured profile history in [`REWRITE.md`](REWRITE.md): on the test machine a bay7
match with 6 bots spends ~10–17 ms of main-thread **game** work per frame (animation 5–7 ms, particles
1.2–1.8 ms, Update 0.27 ms, LateUpdate 1.2 ms, "end" 1.8 ms), on top of Godot's own frame. This document is
about the code sites that make up that time and the ones that will dominate at other settings (more players,
more lights, more UI, legacy PhysX sessions, dedicated servers).

## How this was produced (and how to reproduce it)

| Step | Command | Result |
|---|---|---|
| Inventory | `find src -name '*.cs'` | 1,224 files, 183,853 lines (Game 114,144 / Port 31,004 / Lib 38,705) + 435 shader files (305 generated) |
| Build the analysed snapshot | `dotnet build` | **0 errors**, 45 warnings (all in vendored `Ionic.Zip`/`zlib` code) |
| Method inventory | brace-matching extractor over all `.cs` | 6,784 methods; 118 named `Update`/`LateUpdate`/`FixedUpdate`/`_Process`/`Tick`/`Draw`…; 73 plain per-frame `void Update()/LateUpdate()/FixedUpdate()` definitions |
| IL allocation census | `ilspycmd -il .godot/mono/temp/bin/Debug/CWRecomp.dll` then per-method `newobj` (class types), `newarr`, `box`, and `ToArray`/`ToList`/`Where`/`OrderBy` call counting | 16,436 IL methods; per-method counts quoted below |
| Pattern counts | ripgrep, see the tables | `Camera.main` 29 sites, `GetComponent` 487, `FindObjectsOfType` 95, `foreach` 294 in Game, LINQ 29 in Game / 387 in Port |

Coverage of the scan:

| Area | What was examined | Result |
|---|---|---|
| `src/Game` (866 files) | all `.cs` scanned for per-frame methods, allocations, reflection, string/LINQ work, nested loops; hot gameplay files read in context | 73 plain per-frame definitions; findings H01, H05, H14–H29 |
| `src/Port` (148 files) | all per-frame entry points and their call graph; engine bridges, particles, animation, physics, net, UI, loading | findings H01–H13, H17–H24, H30–H38 |
| `src/Lib` (210 files) | references from `Game`/`Port`; vendored libraries classified as used/unused | JsonFx/zlib per request; Ionic.Zip launcher update; ImageEffects per frame; DecalSystem load-time |
| `shaders/` + `ui/shaders` (435 files) | loops, texture samples, per-light/per-shadow work, generated-shader count | H36 |
| `LegacyBackend` + `MasterServer` (24 `.cs`) | HTTP loop, request parsing, profile/clan/account stores | B1–B6 |

Verification of the analysis itself: the build above is the snapshot every IL count came from; a resolver
over every `file.cs:line` reference in this document reports **0 missing files and 0 out-of-range lines**;
the method scanner found 6,784 methods and 118 frame-shaped ones, and the IL pass 16,436 methods. No runtime
numbers are claimed except those quoted from `REWRITE.md`.

Hotspot classification used below:

* **P1** — every frame for most of a match, or once per network packet / per player tick; cost grows with
  scene, entity, or player count.
* **P2** — per gameplay event (shot, hit, spawn), per visible UI form, or per second; can spike.
* **P3** — startup/loading/menu-only, dev-only, or micro-optimisation.

GC context: `CWRecomp.csproj` sets `ServerGarbageCollection`, `ConcurrentGarbageCollection` and
`System.GC.HeapCount = 4`, and `play.sh` supplies the same for editor-binary runs (REWRITE.md). The
allocation findings below are therefore parallel-collected, but they still cost allocation rate, gen0
survivors and (for the large decal/particle arrays) LOH/gen2 pressure; `[cw-gc]` in `--cw-debug` reports the
allocated MB/s and pause totals to compare against.

The existing dev switches (`--cw-debug` → `[cw-phase]`, `[cw-gc]`, `[cw-jobs]`; `CW_JOBS_VERIFY=1`;
`CW_RENDER_SCALE`; `dotnet-counters`/`dotnet-trace`) are the way to confirm any item at runtime; each
finding lists what to look at.

### If only five things are fixed first

1. **H03 + H01 + H04** — the render bridge's per-frame work: walking every renderer for shadow bounds,
   sorting all cameras for `Camera.main`, and rebuilding the light/spot lists several times. All main-thread,
   all independent of the job system, all with straightforward caching fixes.
2. **H05** — decal/tracer mesh rebuilds: every bullet hole currently rebuilds the full 8,192-vertex mesh four
   times. This is the biggest periodic spike during a firefight after the animation work.
3. **H10 + H11** — UI style copies (13 objects per styled widget) and per-widget `_Process`/regex work. Pure
   GC/constant-factor wins in every menu.
4. **H06 + H07** — the movement tick's per-player `OverlapSphere` LINQ and the legacy PhysX linear
   broadphase; the first is a small local change, the second dominates RakNet-session servers.
5. **H09 + H08** — the per-Animation/per-system `ToArray`s around the already-parallel animation and
   particle stages; they are the remaining main-thread allocations in the phases REWRITE.md already
   measured.

## Verification (2026-12-01)

Every finding was checked against the code as of 2026-12-01: the cited code exists and does what is described, and
the claimed call frequency is real. ✅ = true as written. ⚠️ = the pattern is real but a specific claim is wrong (the
correction is in the index's "Verified" column). Nothing was found to be entirely false. IL allocation counts were not
re-run; each one was checked against the source instead.

Corrections:
- **H03**: the renderer walk only runs while a directional light casts shadows (`ShadowBridge.Sync` returns before it
  otherwise). On bay7 (night, no sun shadows) it never runs.
- **H04**: `UpdateSpotList` has one caller (`LightBridge.cs:95`), so once per frame, not twice. `PickLight` is the
  function called twice (LightBridge and ShadowBridge).
- **H05**: `DecalSystem.LateUpdate` sets vertices, normals and (if `_updateUv`) uv; there is no tangents setter. That's
  2–3 full uploads per frame in which decals changed (all of that frame's hits batched), not 4 per hit. Tracers: 3, as stated.
- **H06**: `UnityRuntime.SendMessage` resolves methods through the cached `UnityRuntime.Method`; no `GetMethod` per
  contact. It does allocate (`m_Components.ToArray()`, `GetParameters()`, the argument array) and `Invoke` per call.
- **H11b**: `FindObjectsOfType` caches per type and rescans only after a component of that type is created; creating
  unrelated objects does not force a scene scan. (The singular `FindObjectOfType` of H30 *is* invalidated by any
  creation, as H30 says.)
- **H12**: the `OnSerializeNetworkView` lookup is already cached (`UnityRuntime.Method`); the suggested cache exists.
- **H13**: citation only: `Write` is `RakReliability.cs:198-207`.
- **H28**: the `probes` array belongs to `SolveConvention`, which runs once; there is no `BotNav.NeedsLink` (the
  six-linecast check is `HopClear`), and jump-link building runs on the main thread (the bake callback), so it is a
  main-thread load spike.
- **H35** (✅, plus a bug the document missed): `Texture2D.GetPixels32(int miplevel)` ignores the mip level, so
  `Utility.cs:224-232` writes full-size pixels into a `width >> num` texture: the result is a cropped, skewed slice,
  not a downscale.
- **H36**: `ff_light` is called in `vertex()` of the generated `_ff` shaders (per vertex, not per fragment), and those
  shaders are used on Forward+ as well (e.g. `Transparent/VertexLit`); "the `ff` path only exists on Compatibility" in
  the measurement order is wrong. The legacy per-pixel loop stops at `cw_pixel_light_count`.
- Counts: files and lines match exactly (1,224 / 183,853; Game 866/114,144, Port 148/31,004, Lib 210/38,705).
  `Camera.main` has 21 direct uses plus 11 through the `Camera.mainCamera` alias (the document says 29).

**Measured weight.** The priority labels are a static reading. Profiles taken the same day put most P1 items far
below "largest cost" (share of main-thread samples that include the function):

| Finding | Client, bay7 + 6 bots (Vulkan, CPU-bound) | Match server, interchange + 10 bots (before the server work) |
|---|---|---|
| H01 `Camera.main` / `allCameras` | 0.11 % / 0.25 % | — |
| H02 `LODGroup.Update` | 0.28 % | 2.5 % (now skipped headless) |
| H03 `ShadowBridge.Sync` | 0.21 % (walk not active on bay7) | — |
| H04 light lists (`SyncLights` + `LightBridge.Sync`) | ~0.45 % | — |
| H05 `DecalSystem` / `TracerSystem` `LateUpdate` | 0.03 % / 0.00 % | — |
| H06 `OverlapSphere` / `MoveController` | 0.34 % / 1.26 % | 2.3 % / 5.9 % |
| H08 particle `DrawPrepare` + `DrawFinish` | ~1.4 % | — |
| H09 `Animation.CatchUp` / `Tick` | 0.79 % / 0.55 % | — |
| H17 `TerrainDetails.UpdateAll` | — | 2.2 % (now skipped headless) |

The all-camera render bridge (`CameraBridge.Sync`) is 2.65 % of the client's main thread in total; ~60 % of the
client's main thread is Godot's own frame. On the server, player movement (H06) is the largest of these items.

**The Rust match server** (`MatchServerRs/`, 2026-12-04) replaces the Godot dedicated server, so the server rows above
apply only to `ENGINE=godot` (the reference). Measured with `PERF=10` on interchange, TeamElimination, 12 bots, no
humans: ~4-6 ms of work per 50 ms frame on one thread (the Godot server's main thread was ~20 ms busy, `run.sh`), the
bots' own tick ~1 ms, RSS ~362 MiB and flat (the Godot server's heap ~2 GB).


## Fixes applied (2026-12-01)

Rule for every fix: **same results**. Only allocations, repeated work and redundant engine calls were removed; where a
finding's suggested fix would change what the game does (caching line-of-sight results across frames, a broadphase
that could reorder query results), it was left and the reason is given below. Every fixed site has a `HOTSPOTS Hnn`
comment.

| ID | Status | What changed |
|---|---|---|
| H01 | fixed | `Camera.main`: one pass, no LINQ (lowest depth, first of equals, as the stable `OrderBy`) |
| H02 | fixed | LOD groups: index loop, one reused set |
| H03 | **left** | Caching each renderer's bounds needs a key for every way a node's mesh/AABB changes (particles every frame, terrain `CustomAabb`, projectors, `DrawMesh`); only runs on sun-shadow maps at ~0.2 % |
| H04 | fixed | light/spot/directional lists: reused lists + `StableSort` (same selection and order as LINQ) |
| H05 | fixed | `Mesh.UploadGodot` returns the cached surfaces until a CPU-side edit (`Touch`), so `Graphics.DrawMesh` no longer rebuilds per draw; script-mesh edits are collected and each mesh is uploaded + rebound once per frame before the cameras render (`SceneVisuals.FlushChangedMeshes`, in `CWBoot.AfterFrame`); `colors32` without LINQ |
| H06 | fixed | `OverlapSphere`: per-thread reused query objects, results by `collider_id` (no wrapper per hit), dictionaries disposed, plain loop (same colliders, same order); `SendMessage`: pooled component snapshot, cached parameter count · 2026-12-01 server pass: move/ray allocations fixed (S09/S10) |
| H07 | **left** | A static grid must return shapes in the collider set's order and catch non-rigidbody colliders moved mid-frame (their shapes rebuild lazily on `WorldVersion`); no exact design without a global move signal. Legacy RakNet path only |
| H08 | fixed | particle upload as spans (no per-frame `ToArray`), `Camera.AllList`, renderer kept per system |
| H09 | fixed | animation catch-up / tick snapshots in reused (pooled, re-entrant) lists |
| H10 | fixed | each `UiStyleBox` keeps one owned style copy, refreshed in place (`UiStyle.CopyFrom`) instead of 13 new objects per widget per frame |
| H11 | fixed (partly) | stripped text and colour tag cached per widget until `Text` changes; no-`<` fast path in `UiText.Strip` / `FirstColorTag`; background/label/mouse-filter writes only on change. One driver for all widgets instead of a `_Process` each: not done |
| H11b | fixed | Pass-4 forms fill a reused list (`UnityRuntime.FindComponentsOfType`) instead of a new array per frame |
| H12 | fixed | net view lookups and state sends: pooled snapshot lists (re-entrant), no LINQ; RPC delivery: pooled component snapshot, cached `GetParameters()` · 2026-12-01 server pass: delegate (S03), `WireBuffer` (S02), one Variant per relayed packet (S04) |
| H13 | fixed | RakNet send: per-connection reused datagram lists, no 1-byte array per message, no payload copy for partial-length buffers (`RakBits.WriteBytes(v, count)`) |
| H14–H16 | **left** | the suggested fix caches line-of-sight results across frames, which changes when flares / thermal hot spots / flashes appear |
| H15b | left | once per highlight pulse, not per frame |
| H17 | fixed | terrain details: one reused set; patches switched visible only when newly shown |
| H18 | fixed | radar pruning in one `RemoveAll` pass each (was O(n²)); `Visible` reads a time curve, constant within the frame |
| H19 | fixed | kill-banner mod list parsed once per mods string (a parse that throws is not cached) |
| H20 | fixed | result screen: two reused lists (same contents, same sort) |
| H21 | left | menu-only, game-code string building |
| H22 | fixed | chat: height and BBCode cached per (nick text, colour, message) and font |
| H23 | fixed | UI view sort: `StableSort` by `OrderKey` (same order as the index tiebreak), no dictionary/closure per frame |
| H24 | fixed | audio filters: reused dictionary and snapshot list |
| H25 | fixed | `Invoker`: `GetMethod` cached per (type, name); the restart-after-invoke loop is kept (invoked methods can add/cancel keys) |
| H26–H28 | left | server/bot paths at once-per-second or per-shot rates (BOTS.md covers the server's own 4-core work) |
| H29 | fixed | input axis numbers parsed once per distinct string |
| H30 | fixed | `FindObjectOfType` for component types takes the first active entry of the per-type list (rebuilt only when a component of that type is created) instead of a full scene scan after any creation. Benefits every caller, not only `FrameDriver` |
| H31 | fixed | `RenderCache.Global`: typed, non-boxing value cache with a per-name type tag; indexed and light global names built once |
| H32 | fixed | `Texture2D.GetPixels` / `SetPixels` / `*32`: one `Image.GetData` / `SetData` with Godot 4.7.2's exact RGBA8 conversions (other formats keep the per-pixel path) |
| H33, H34 | left | launcher / load-time only |
| H35 | fixed (bug) | `GetPixels32(miplevel)` now returns that mip level (Godot's box-filtered chain, generated on a copy if needed); it returned level 0, so the screenshot "downscale" was a cropped slice |

Verification (bay7, 6 bots, 45 s, all modes together: `CW_HOST_CHECK=1 CW_JOBS_VERIFY=1 CW_FIND_CHECK=1 CW_PIXELS_CHECK=1`):
host order 22,202 checked / 0 mismatched; animation 991,112 channels / 0; particle vertices 1,822,736 / 0;
`FindObjectOfType` list vs full scan 140 / 0; game objects 43,014 (same as before the fixes); the log has the same
errors as the previous baseline (the pre-existing `bay7_add` level message). `CW_PIXELS_CHECK=1` also runs a boot
self-test (sizes 1x1 to 64x64, random colours with out-of-range values and NaN): bulk and per-pixel paths
byte-identical, mip-1 sizes as expected. Timing was not re-measured for this batch: the measured weight of these
items (table above) is mostly well under 1 % each, below this laptop's run-to-run drift.

New dev switches: `CW_FIND_CHECK=1` (counts in the `[cw-churn]` line), `CW_PIXELS_CHECK=1` (`[pixels-check]` lines).

---

## Index

| ID | P | Finding | Primary evidence | Verified |
|---|---|---|---|---|
| H01 | 1 | `Camera.main` is a LINQ sort over all cameras; called per billboard/particle/LOD/terrain | `src/Port/Engine/Components.cs:204` | ✅ |
| H02 | 1 | LOD groups: `ToArray` + `HashSet` + LINQ per group per frame | `src/Port/Engine/Components.cs:119,139-140` | ✅ headless servers skip it since 2026-12-01 |
| H03 | 1 | Shadow bridge walks **every renderer** and computes its 8-corner AABB every frame | `src/Port/Render/ShadowBridge.cs:87-92` | ⚠️ only runs while a directional light casts shadows (`Sync` returns before the walk otherwise); on bay7 it never runs |
| H04 | 1 | Light/shadow list rebuilt with `Where`/`OrderBy`/`ToList` several times per frame | `ShadowBridge.cs:210-219`, `LightBridge.cs:95`, `CameraBridge.cs:37-40` | ⚠️ `UpdateSpotList` runs once per frame (only caller `LightBridge.cs:95`), not twice; `PickLight` is the duplicated call |
| H05 | 1 | Decal/tracer meshes are fully rebuilt and uploaded 4×/3× per change (per shot) | `DecalSystem.cs:236-258`, `TracerSystem.cs:153-166`, `Mesh.cs:65-73` | ⚠️ decals: 2–3 uploads (vertices, normals, uv; no tangents setter) once per frame with changes, not 4 per hit; tracers: 3, as stated |
| H06 | 1 | Per-player tick: raycast + `OverlapSphere` (LINQ) + capsule sweep + `SendMessage` reflection | `BaseMoveController.cs:176-289`, `PhysicsBridge.cs:274-280,501-548` | ⚠️ `SendMessage` uses the cached `UnityRuntime.Method` (no `GetMethod` per contact); it still allocates (`ToArray`, `GetParameters`, args) and `Invoke`s |
| H07 | 1 | Legacy PhysX broadphase is a linear scan of every collider per query | `PhysX/PxWorld.cs:286-299` | ✅ |
| H08 | 1 | Particle systems: `Camera.allCameras` scan + 5 `ToArray`s per system per frame | `ParticleSystem.Draw.cs:17-27,167-176` | ✅ |
| H09 | 1 | Animation: `m_States.ToArray()` per Animation + `s_All.ToArray()` catch-up every frame | `Engine/Animation.cs:399,413` | ✅ |
| H10 | 1 | Every `UiStyle` label/box/button copies the style → **13 allocations** per widget per frame | `UiDraw.cs:425`, `GUI.cs:87-94` | ✅ |
| H11 | 1 | Each visible UI widget is its own C# `_Process`; styled labels run 2 regexes per frame | `UiStyleBox.cs:48,75-84`, `UiButton.cs:88` | ✅ |
| H11b | 1 | 11 HUD forms use the `Pass = 4` path, which runs `FindObjectsOfType` every frame | `FormView.cs:79-83`, `ui/*.tscn` | ⚠️ the `FindObjectsOfType` cache is per type: only creating a component of that type rescans; the result array is still allocated per call |
| H12 | 1 | Net: `Where(...).ToArray()` per packet/view + reflection + `new object[]` per state send | `GameNet.cs:134,145,154,177-189` | ⚠️ `OnSerializeNetworkView` is already cached via `UnityRuntime.Method`; remaining cost is `Invoke` + `new object[]` |
| H13 | 2 | RakNet reliability allocates lists/arrays per send and per message | `RakReliability.cs:135-190,303-312` | ✅ `Write` is at `RakReliability.cs:198-207`, not 303-312 |
| H14 | 2 | Lens flares do a line-of-sight raycast per flare per frame | `MultiFlare.cs:24-54,255-277` | ✅ |
| H15 | 2 | Thermal vision does a line-of-sight raycast per player per frame | `Thermal.cs:562-595` | ✅ |
| H15b | 2 | Binocular highlighting rescans all entities and their skinned renderers on each pulse | `BinocularHighLighting.cs:208-240` | ✅ |
| H16 | 2 | Muzzle-flash UI does a raycast per live flash per frame | `FlashManager.cs:79-109` | ✅ |
| H17 | 2 | Terrain detail renderer allocates a `HashSet` and scans patch×mode every frame | `TerrainDetails.cs:139-200` | ✅ |
| H18 | 2 | Radar HUD: 21 `ToString`s + boxes per frame; O(n²) list pruning | `RadarGUI.cs:802-930,1160-1220` | ✅ |
| H19 | 2 | Kill banner: `Split`, `int.Parse`, `new Dictionary`, `ToLower` per frame | `BannerGUI.cs:1554-1580` | ✅ |
| H20 | 2 | Match result screen allocates 2 lists and sorts them every frame | `MatchResultGUI.cs:664-685` | ✅ |
| H21 | 2 | Settings/clan/league draw methods rebuild counts/strings every frame | `CurrentClanInfo.cs:56,114`, `MasteringGUI.cs:355` | ✅ |
| H22 | 2 | Chat re-measures text and runs BBCode/rich-text regexes per message per frame | `ChatView.cs:96-125`, `UiText.cs:143-190` | ✅ |
| H23 | 2 | UI view sort allocates a `Dictionary` + comparison delegate every frame | `UiRoot.cs:190-200` | ✅ |
| H24 | 2 | Audio bridge allocates a dictionary and does `GetComponent` per filter every frame | `AudioBridge.cs:63-93` | ✅ |
| H25 | 2 | Weapon `Invoker` uses string reflection per fired invoke and O(n²) removal | `Invoker.cs:24-47` | ✅ |
| H26 | 2 | Tactical-point cleanup uses `List.Contains` per captured player (O(points×players)) | `TacticalPoint.cs:432-485` | ✅ |
| H27 | 2 | Server: nested all-player loops per shot/explosion; bubble sort; per-bullet all-player raycasts | `BaseServerGame.cs:934-980,910-922,1040-1100` | ✅ |
| H28 | 2 | Bots: per-tick arrays and all-player scans; nav link checks do 6 raycasts each | `BotBrain.Motor.cs:30,544-568`, `BotNav.cs:248-254` | ⚠️ the `probes` array is in `SolveConvention` (runs once, cached in `s_Conv`), not per `Motor` call; there is no `NeedsLink` (the six linecasts are `HopClear`); link building runs on the **main** thread (bake callback), not the nav thread · 2026-12-01 server pass: `SightRay` pooled (S11) |
| H29 | 2 | Input axes re-parse config strings; `CWInput` issues ~25 key queries per frame | `NativeInput.cs:120-135`, `CWInput.cs:16-52` | ✅ |
| H30 | 2 | `CWBoot.FrameDriver` calls `FindObjectOfType` every frame in debug/dedicated runs | `CWBoot.cs:115-155` | ✅ |
| H31 | 2 | Per-frame shader globals: string concatenation + boxing in the render bridge | `ShadowBridge.cs:131-139`, `RenderCache.cs:15-21,67-73` | ✅ |
| H32 | 2 | `Texture2D.SetPixels(Color[])` is a per-pixel `Image.SetPixel` loop; snow re-uploads detail textures | `Textures.cs:60-73`, `WinterScript.cs:205-206` | ✅ |
| H33 | 3 | Launcher weapon reel: 20 struct constructions/frame (no real GC), DOF/camera work | `WeaponReel.cs:568-660` | ✅ |
| H34 | 3 | Loading/conversion spikes: LZMA, BCn decode, `Parallel.ForEach` conversion, `UnloadUnusedAssets` | `ConvertRun.cs:110-149`, `Lzma.cs`, `TextureDecoder.cs` | ✅ |
| H35 | 3 | Screenshot downscale reads every pixel through the Godot API | `Utility.cs:224-232`, `Textures.cs:49-58` | ✅ also a correctness bug: `GetPixels32(miplevel)` ignores the mip level, so the "downscaled" image is a cropped/skewed slice of the full one |
| H36 | GPU | Shader loops: `ff` light pick O(8·L·8), deferred per-fragment light loop, 5-tap soft shadows, per-pixel lit particles, 4-splat terrain | `shaders/…` | ⚠️ `ff_light` runs in `vertex()` (per vertex, not per fragment), and the `_ff` shaders are used on Forward+ too, not only Compatibility; the legacy loop stops at `cw_pixel_light_count` |
| H37 | risk | Threading: every job waits for all workers; AboveNormal job threads; global lock | `Jobs.cs:76-118` | ✅ |
| H38 | risk | `RenderLayers` shares bit 11 after 12 Unity layers; unbounded-ish caches/boxing | `RenderLayers.cs:17-22` | ✅ |
| S01–S17 | 1–3 | Match server (dedicated) second pass: wire buffer, serialize delegate, server-only skips (culling, poses, particles, audio, footsteps), move/ray query reuse, bot ray pool, pacing poll | see “Match server (dedicated), second pass” | ✅ 14 fixed, S14 measured, S15/S17 open |
| B1–B6 | 2–3 | Backend HTTP/server/account/clan request paths (LegacyBackend, MasterServer) | see “Backend processes” | ✅ |

---

## P1 — per-frame, scaling with entities or packets

### H01. `Camera.main` is a LINQ query with a sort, and it is called from hot per-object code ✅

`src/Port/Engine/Components.cs:204`:

```csharp
public static Camera main => s_All.Where(c => c && c.isActiveAndEnabled && c.tag == "MainCamera")
    .OrderBy(c => c.depth).FirstOrDefault() ?? s_All.FirstOrDefault(c => c && c.isActiveAndEnabled);
```

IL: `Camera::get_main` has **3 direct reference allocations + 1 `OrderBy` per call** (enumerator,
comparer/closure), before LINQ's own iterators. `Camera.allCameras` (`Components.cs:210`) has the same
shape (`Where(...).ToArray()`).

Call sites that run per object or per frame (not exhaustive):

* `src/Game/Assembly-CSharp/NewBillboard.cs:207,209` — **per billboard, every LateUpdate** (muzzle flashes,
  tracer billboards, impact sprites).
* `src/Game/Assembly-CSharp/cwSprite.cs:50-66` — **six** calls per sprite per Update.
* `src/Game/Assembly-CSharp/Thermal.cs:581`, `MultiFlare.cs:259`, `FlashManager.cs:79` —
  per thermal frame / per flare set / per flash frame.
* `src/Port/Engine/Components.cs:124` (`LODGroup.Update`), `src/Port/Render/TerrainDetails.cs:142`
  (per terrain per frame), `src/Port/Particles/ParticleSystem.Draw.cs:27` (fallback for every particle
  system that has no matching camera).
* `src/Port/Engine/Animation.cs:436` (`Culled()` uses `Camera.allCameras` once per frame when the first
  culling test runs).

Why it matters: the LINQ query is cheap in isolation, but a combat scene can have dozens of billboards and
several particle systems, so the same sort runs dozens of times per frame. Cache the "main camera" once per
frame (the way `Display` caches its size) and have `main` return it; keep `allCameras` as a frame-stamped
array.

Check: `--cw-debug` and `[cw-phase]`/`dotnet-trace` around a muzzle-flash burst; count `Camera::get_main`
samples before/after caching.

### H02. LOD groups allocate per group per frame ✅

`src/Port/Engine/Components.cs:119` and `:139-140`:

```csharp
internal static void UpdateAll() { foreach (var g in s_All.ToArray()) if (g) g.Update(); }
...
var on = new HashSet<Renderer>(pick >= 0 ? m_Lods[pick].renderers.Where(r => r) : Enumerable.Empty<Renderer>());
foreach (var lv in m_Lods) foreach (var r in lv.renderers) if (r) { bool cull = !on.Contains(r); ... }
```

Called every rendered frame from `CameraBridge.Sync` (`src/Port/Render/CameraBridge.cs:195`). Per frame:
one array from `s_All.ToArray()`, one `HashSet<Renderer>` + one LINQ iterator per LOD group; `Update` also
does 8 transform corners through `transform.lossyScale`/`TransformPoint` and a `Tan` per group. For a scene
with hundreds of LOD groups (characters, weapons, props) that is hundreds of small allocations and a
non-trivial amount of math each frame.

Fix direction: iterate `s_All` with an index (retire dead groups lazily), and replace the `HashSet` with a
per-level "selected" marker on the renderer or a reusable list; the set is only used to test membership in
the same group's levels.

### H03. Shadow bridge scans every renderer and computes its 8-corner AABB every frame ⚠️

`src/Port/Render/ShadowBridge.cs:87-92`:

```csharp
foreach (var r in CW.Port.RenderCache.Renderers)   // every renderer in the scene
{
    if (!CW.Port.RenderCache.Live(r)) continue;
    if (!r.castShadows || !r.isVisible || (Light.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
    if (!HasCasterPass(r)) continue;               // loops mesh surfaces + shader code string
    AddCasterBounds(r.bounds);                     // 8 corners, matrix multiply, min/max dot
}
```

`AddCasterBounds` transforms 8 bounds corners and computes min/max dot with the light direction; `r.bounds`
(`Components.cs:42-78`) itself transforms 8 corners through `localToWorldMatrix`. `HasCasterPass` walks the
renderer's surface materials (cached per shader in `s_Caster`). This runs in `CameraBridge.Sync` **every
frame** (`ShadowBridge.Sync`), regardless of whether the camera moved. For a level with thousands of
renderers this is one of the largest per-frame CPU costs in the render bridge, and it is all main-thread
work that cannot be jobbed as written (it reads renderer state).

Fix direction: keep a running caster AABB and update it only when a caster's transform/visibility/material
changes (the `Transform` move epoch already exists for physics); alternatively compute the light-space
depth extent on the job threads from immutable per-renderer bounds. Also cache `HasCasterPass` per renderer
(not just per shader).

### H04. Light and shadow lists are rebuilt with LINQ several times per frame ⚠️

* `CameraBridge.SyncLights` (`CameraBridge.cs:37-40`): `RenderCache.Lights.Where(...).OrderByDescending(...)
  .Take(2).ToList()` per frame. IL: 2 delegate allocations + `OrderBy` per frame (the one-time
  `DirectionalLight3D` creation is separate).
* `ShadowBridge.PickLight` (`ShadowBridge.cs:41-42`) and `UpdateSpotList` (`:217-219`): `Where(...).ToList()`,
  two `OrderByDescending`, `Take`, `FirstOrDefault`. IL: `UpdateSpotList` has **5 direct reference
  allocations + 2 `OrderBy`**. `UpdateSpotList` runs from both `LightBridge.Sync` and `ShadowBridge.Sync`
  (`LightBridge.cs:97`, `ShadowBridge.cs:51`) → twice per frame.
* `ShadowBridge.SpotSlot` (`:250`) does `Spots.IndexOf(l)` for every light row per frame.
* `CameraBridge.SyncTargetCameras` (`CameraBridge.cs:161-190`) — per frame: `Camera.allCameras.Where(...)
  .OrderBy(...).ThenBy(...)` plus `s_LiveTargets.Where(...)`; IL 6 direct reference allocations + `OrderBy`.
  When there are no target textures (normal gameplay) this still allocates the camera array and iterators.
* `CameraBridge.CallWillRender` (`CameraBridge.cs:133-149`): per rendering camera per frame,
  `RefreshWillRender` clears and rebuilds `s_WillRender` (`RemoveAll` with a predicate), then does
  `GetComponent<Renderer>()` per behaviour and a reflection `Call("OnWillRenderObject")` with a cached
  `MethodInfo`. 2–3 cameras per frame (screen + hands overlay) make this small but avoidable: the list only
  changes when behaviours are added/destroyed.
* `LightBridge.Sync` (`LightBridge.cs:95`) also builds `lights` with `Where(...).Take(64).ToList()`; and when
  any light row changed it clones the 8 KB float buffer and re-uploads the whole light table
  (`LightBridge.cs:108-119`).

Why it matters: light counts are modest (up to 64), but this is per-frame garbage plus sorting, and the
spot list is rebuilt twice from the same inputs. Build the lists once per frame (or only when the light
set changes), and keep a `Dictionary<Light,int>` slot map instead of `IndexOf`.

### H05. Decals and tracers rebuild and re-upload the whole mesh for every property set ⚠️

`DecalSystem.LateUpdate` (`src/Game/Assembly-CSharp/DecalSystem.cs:236-258`) sets four mesh properties:

```csharp
foreach (Decal changedDecal in _changedDecals) changedDecal.Update(...);
_mesh.vertices = _vertices;
_mesh.normals  = _normals;
_mesh.tangents = _tangents;
if (_updateUv) _mesh.uv = _uv;
```

`TracerSystem.LateUpdate` (`TracerSystem.cs:153-166`) sets `vertices`, `uv1` and `colors32`.

Each setter in the port (`src/Port/Engine/Mesh.cs:65-73`) calls `Touch()`:

```csharp
public Vector3[] vertices { get => (Vector3[])m_Vertices.Clone(); set { m_Vertices = value; RecalculateBounds(); Touch(); } }
...
public Color32[] colors32 { get => colors.Select(c => (Color32)c).ToArray(); set { m_Colors = value?.Select(c => (Color)c).ToArray() ?? ...; Touch(); } }
```

`Touch()` fires `Changed`, and `SceneVisuals.Meshes.cs:101-119` subscribes with:

```csharp
mesh.Changed += () => { ... foreach (var f in l.ToArray()) BindRuntimeMesh(f); };
...
var gm = mesh.UploadGodot();   // converts every array and AddSurfaceFromArrays
```

So a single decal hit causes **4 full mesh rebuilds/upload** (vertices, normals, tangents, uv) of an
8,192-vertex buffer (`Count = 2048` decals × 4 verts, `DecalSystem.cs:105`), plus one full
`RecalculateBounds`; a tracer update causes 3 rebuilds of 1,024 vertices and one LINQ
`Color32[]→Color[]` conversion (`TracerSystem.cs:61`, `Count = 128`). Shooting automatically at 600 RPM
means this happens ~10 times/s per firing player. The `vertices` getter also clones the whole array
(`Mesh.cs:65`), so any read is an allocation too.

Fix direction: add a "bulk edit" / `MarkDynamic`-style path that sets all arrays and uploads once per
frame (or one dirty flag checked by the render bridge), and replace `colors32`'s LINQ with a loop into a
reused array.

### H06. Per-player tick physics: a raycast, an `OverlapSphere` with LINQ, a multi-sweep capsule move, and reflection on every hit ⚠️

`BaseMoveController.Move` (`src/Game/Assembly-CSharp/BaseMoveController.cs:176-289`) runs every movement
tick for every player (server and predicting clients):

```csharp
bool flag = RayCastGroundCheck();                 // Physics.Raycast, line 315-325
...
Collider[] array = Physics.OverlapSphere(DownCap, CVars.px_capsuleradius, 1 << LayerMask.NameToLayer("triggers"));
for (...) { if (array[i].transform.name == "wind") ... }
...
controller.Move(speed * dt);
```

`PhysicsBridge.OverlapSphere` (`src/Port/Physics/PhysicsBridge.cs:274-280`) is a LINQ chain:

```csharp
return space.IntersectShape(p, 256)
    .Select(r => s_ByBody.TryGetValue(((G.GodotObject)r["collider"]).GetInstanceId(), out var c) ? c : null)
    .Where(c => c != null).Distinct().ToArray();
```

IL: `PhysicsBridge::OverlapSphere` has **3 direct reference allocations + `Select`/`Where`/`Distinct`/
`ToArray` iterators** per call (plus the new `PhysicsShapeQueryParameters3D`/`SphereShape3D`). It is called
per player per tick, and again from `ServerMoveController.cs:170` with radius 1.

`PhysicsBridge.MoveController` (`:501-527`) allocates a `List<PhysicsBody3D>`, two `Godot.Collections.Array`
instances, and a shape-query object per call, then `MoveCharacter` can run a 10-iteration side sweep and an
8-iteration down sweep, each a Godot shape query. On every contact it calls
`UnityRuntime.SendMessage(cc.gameObject, "OnControllerColliderHit", h, false)` (`:548`), which does
`go.m_Components.ToArray()`, a reflection `GetMethod` per component, `new[] { value }` and `Invoke`
(`UnityRuntime.cs:383-401`).

At 20–30 ticks/s and 8–32 players this is a steady stream of allocations and engine queries. The LINQ in
`OverlapSphere` is the cheapest thing to remove (a reusable `List<Collider>` and a plain loop); then cache
the `OnControllerColliderHit` delegate per component/type instead of reflecting per contact.

### H07. Legacy PhysX broadphase is O(all colliders) per query ✅

`src/Port/Physics/PhysX/PxWorld.cs:286-299`:

```csharp
internal static void ShapesIn(V3 mn, V3 mx, uint groups, bool withTriggers, bool withControllers, Collider ignoreFor, List<PxShape> outList)
{
    for (int pass = 0; pass < 2; pass++)
        foreach (var c in PhysicsBridge.Colliders)   // every collider in the world
        {
            ...
            if (!Overlaps(s, mn, mx)) continue;
            outList.Add(s);
        }
}
```

This is the broadphase under every PhysX query (`PxQuery.Raycast/RaycastAll/CapsuleCast/OverlapSphere`)
used when a session speaks the original RakNet protocol (`PxEngine.Active`, `PxQuery.cs:32-55`), i.e. the
compatibility path for original servers. It is a linear scan ×2 over *all* static and dynamic colliders
per query, on top of the per-player queries above. A map with thousands of colliders turns each
movement raycast/sweep into thousands of AABB tests.

Fix direction: build a static BVH/grid over the static shapes once per level (the `Bvh` class already
exists for mesh triangles, `PxWorld.cs:60-123`) and only scan dynamic shapes linearly.

### H08. Particles: camera scan per system, five `ToArray`s per system per frame ✅

`src/Port/Particles/ParticleSystem.Draw.cs:17-27`:

```csharp
foreach (var c in Camera.allCameras) { ... }   // allocates an array per particle system
return best ?? Camera.main;                     // and possibly a LINQ sort
```

`Camera.allCameras` is `s_All.Where(...).ToArray()` (`Components.cs:210`). This runs in `DrawPrepare` for
**every particle system every frame** (`ParticleSystem.cs:134`); `DrawPrepare` also does
`GetComponent<ParticleSystemRenderer>()` per system per frame (`ParticleSystem.Draw.cs:54`), which linearly
scans the GameObject's components and type-tests each one.

Upload (`DrawFinish`, `:167-176`):

```csharp
rt.Upload(d.verts.ToArray(), d.norms.Count == d.verts.Count ? d.norms.ToArray() : null,
          d.cols.ToArray(), d.uvs.ToArray(), d.idx.ToArray());
```

IL: `ParticleSystem::DrawFinish` contains **9 `ToArray` calls**. The lists are reused (`DrawItem`), but each
frame copies every vertex/normal/colour/uv/index into fresh arrays, then `PsRuntime.Upload` wraps them in a
Godot `Array` and `AddSurfaceFromArrays`. Cost scales with total live particles; in a firefight with smoke
and tracers this is the 1.2–1.8 ms measured in REWRITE.md plus GC.

Fix direction: resolve the draw camera once per frame (H01) and keep per-system `G.Vector3[]` buffers sized
to the particle count, growing only when needed, instead of `List.ToArray()` every frame. (The job-side
build is already parallel; the allocation is on the main thread.)

### H09. Animation: a `ToArray` per Animation plus a whole-set catch-up scan every frame ✅

`src/Port/Engine/Animation.cs:399,413`:

```csharp
internal static void CatchUp() { foreach (var a in s_All.ToArray()) if (a) a.HostTick(...); AnimationBatch.Flush(); }
...
foreach (var s in m_States.ToArray())
```

Every Animation allocates an array of its states each frame; every frame the catch-up allocates an array
of **all** Animations and visits all of them, even though the hosts already ticked them (the per-frame
`m_TickedFrame` check returns quickly). `Culled()` (`Animation.cs:424-448`) also calls `Camera.allCameras`
on the first culling test of the frame and `GetComponentsInChildren<Renderer>(true)` every 60 frames per
Animation.

This is the largest measured share (5–7 ms/frame in REWRITE.md), so even small constant-factor wins here
matter. Iterate the lists with indices (or keep the arrays and swap-remove dead Animations), and skip the
catch-up scan entirely when no Animation was created during the frame (a dirty flag set on
`new Animation`/`Attach`). Animation events are a separate per-event cost: `FireEvents`
(`Animation.cs:473-477`) calls `AnimationBatch.Flush()` (all deferred poses first) and then
`UnityRuntime.SendMessage` with reflection and a fresh argument array for every event that fires (footsteps,
sounds). Cache the event target method per (clip, functionName) and keep the flush only when the event
actually reads the pose.

### H10. Every style-drawn UI widget copies its `UiStyle` — 13 allocations per widget per frame ✅

`src/Port/UI/UiDraw.cs:425`:

```csharp
b.Style = style == null ? null : new CW.UI.UiStyle(style);   // as drawn now
```

`UiStyle(UiStyle o)` (`src/Port/UI/GUI.cs:87-94`) clones 8 `UiStyleState`s and allocates 4 `RectOffset`s:

```csharp
name = o.name; normal = o.normal.Clone(); hover = o.hover.Clone(); active = o.active.Clone(); focused = o.focused.Clone();
onNormal = o.onNormal.Clone(); ... onFocused = o.onFocused.Clone();
border = new RectOffset(...); margin = new RectOffset(...); padding = new RectOffset(...); overflow = new RectOffset(...);
```

IL confirms **12 `newobj`s in the copy constructor** (8 states + 4 offsets), plus the `UiStyle` itself =
**13 objects per call**. `StyleBox` is the path behind `GuiLabel`/`GuiButton`/`GuiToggle` and the
generated `MainGUI.TextButton`/`CwGUI` helpers; every styled label, box and button in a visible form does
this once per frame. A settings/clan/league screen with 50–150 widgets allocates 650–2,000 objects per
frame just for style copies, plus the per-widget property writes.

Fix direction: the copy exists so callers can mutate a shared skin style locally. Give `UiStyle` a cheap
immutable/override representation (only copy when a field actually differs), or let `UiStyleBox` read the
shared style plus a small override record; the style object is not mutated after `StyleBox` returns.

### H11. Each visible UI widget is a C# script callback per frame; styled labels run two regexes ✅

`src/Port/UI/UiStyleBox.cs:48-84` and `UiButton.cs:88`:

```csharp
public override void _Process(double delta) { Step(); if (!IsVisibleInTree()) SetProcess(false); }
...
string text = s.richText ? UiText.Strip(Text) : Text;            // Regex.Replace per label per frame
...
if (s.richText && UiText.FirstColorTag(Text) is { } rc) ...       // Regex.Match per label per frame
```

`UiText.Strip` uses `s_Tags.Replace(...)`; `FirstColorTag` runs `Regex.Match(...)`. `UiStyle.richText`
defaults to `true`, so every style-drawn label runs both regexes every frame even when its text is
unchanged. Every widget's `Step` also calls `UiRoot.MouseIn(this)` (`UiRoot.cs:80`: `IsVisibleInTree()` +
`GetGlobalRect()` + `HasPoint`), i.e. two engine calls plus a rect test per visible widget per frame just for hover.
`UiDraw.Next<T>` already reuses nodes, so a menu with 100 visible widgets issues 100 Godot script calls
into C# per frame (the exact per-node overhead REWRITE.md removed for game behaviours, but UI nodes still
use scripts).

Fix direction: strip/convert text only when `Text` changes (cache the result in the node state, the way
`UiText.SetText` caches text), and consider one UI driver that steps the visible widgets from a list
instead of one `_Process` per node. `UiStyleBox.Step` already writes many properties unconditionally
(`m_Bg.Texture`, `m_Bg.Size`, margins, label style/place) — guard them like `UiDraw.State` does.

### H11b. The `Pass = 4` HUD forms run a scene query every frame ⚠️

`src/Port/UI/FormView.cs:78-83`:

```csharp
if (Pass == 4)
{
    var all = CW.Port.Object.FindObjectsOfType(m_Type);   // every frame
    ...
    foreach (var o in all) { if (o is not ... INativeDraw nd) continue; nd.Draw(m_Ui); }
```

11 scenes use `Pass = 4` (`ui/Main.tscn`, `CrossHair.tscn`, `ShowCross.tscn`, `Binocular.tscn`,
`Thermal.tscn`, `CWGUI.tscn`, `GuiManager.tscn`, `LoginGUI.tscn`, `SplashController.tscn`,
`DebugAnimations.tscn`, `DecalsAndTracersData.tscn`): these are the forms the game drives through plain
`OnGUI`-style instances. Every frame, each of those 11 views calls `FindObjectsOfType(m_Type)`, which
allocates the result array and filters the cached type list; a component creation in the frame invalidates
the type stamp and makes it a full scene scan (`UnityRuntime.cs:197-223`). In a match the HUD forms
(Thermal/Binocular/CrossHair) are usually inactive but still ask for their type every frame.

Fix direction: resolve the instances when the game creates/destroys them (the port already has
`OnComponentAdded`/`OnComponentDestroyed` hooks) and keep a per-type list that `FormView` reads; or cache the
array per frame and share it across the Pass 4 views.

### H12. Networking: per-packet LINQ, per-state `new object[]`, reflection ⚠️

`src/Port/Net/GameNet.cs`:

```csharp
internal static void DeliverRemote(...) {
    var views = s_All.Where(v => v && v.m_ID == id).ToArray();      // :145, per RPC packet
    ...
}
internal static void ReceiveState(...) {
    if (!s_All.Any(...)) ...
    foreach (var v in s_All.Where(v => v && v.m_ID == id && !v.IsMine).ToArray()) ...  // :154, per state packet
}
void Serialize(MonoBehaviour mb, NetStream st, NetMessageInfo info) {
    var m = UnityRuntime.Method(mb.GetType(), "OnSerializeNetworkView");
    m.Invoke(mb, new object[] { st, info });                        // :177, per view per send interval
}
internal static void SendAllStates() { foreach (var v in s_All.ToArray()) ... }  // :180
```

IL: `NetView::ReceiveState` = 2 delegate allocations + `Where`/`ToArray`; `NetView::Serialize` =
1 array + reflection `Invoke`; `GameNet::Poll` = a delegate/closure allocation per poll (plus 2 boxes) and
the connection `Append/Where(...).ToArray()` on join/leave (`:403,417`).

Per received state packet this scans and filters **all NetViews**; per send interval it does the same and
reflects into every observed script. With N players/entities the net path is O(views) per packet, plus
garbage. Fix direction: keep `Dictionary<NetViewId, List<NetView>>` (and `List<NetView>` for owners),
cache the `OnSerializeNetworkView` `MethodInfo` (or a delegate) per observed type, and reuse the argument
array.

---

## P2 — per event, per visible UI, or per second

### H13. RakNet reliability: lists and arrays per send ✅

`src/Port/Net/RakNet/RakReliability.cs:135-190`:

```csharp
var datagrams = new List<List<Msg>>();
...
current.Add(m); ...
var reliable = new List<uint>();
...
var bytes = w.ToArray();
```

and `Write` (`:303-312`):

```csharp
w.WriteBits(new[] { (byte)m.Reliability }, 3);            // 1-byte array per message
if (m.Data.Length == m.Bytes) w.WriteBytes(m.Data);
else { var d = new byte[m.Bytes]; Array.Copy(...); w.WriteBytes(d); }
```

IL: `RakReliability::Update` has at least 4 reference constructions per send (the outer `List<List<Msg>>`,
`RakBits`, `List<uint>`, and a `List<Msg>` per datagram; the local `Push` function is emitted separately)
plus `ToArray`; `Write` has 2 `newarr` sites per message (the 1-byte reliability array, and the copy when the message is
not byte-aligned; one executes per message). This runs per connection per send tick; the
`List<List<Msg>>` is rebuilt even when all messages fit in one datagram. Fix: reuse per-connection
datagram/message lists, write the reliability byte from a static 1-byte buffer, and avoid the copy when the
message is already byte-aligned. The peer's network thread (`RakPeer.Run`, `RakPeer.cs:142-164`) also copies
every received datagram (`m_Buffer.AsSpan(0, n).ToArray()`), allocates an `IPEndPoint` per packet and does
`m_ById.Values.ToArray()` per poll; `AveragePing` (`:113-121`) LINQs the ping ring per call.

### H14. Lens flares: a line-of-sight raycast per flare per frame ✅

`src/Game/Assembly-CSharp/MultiFlare.cs:24-31`:

```csharp
public bool ProcessOffScreen(Vector3 camPos, int rayCastMask, float delta, Color32[] colors)
{
    ...
    bool flag = !Physics.Linecast(camPos, _position, rayCastMask);
```

`MultiFlare.LateUpdate` calls this for every off-screen flare every frame (`:255-277`). Every `Linecast`
is a Godot ray query (`PhysicsBridge.RaycastJolt`, `PhysicsBridge.cs:247-258`) with a
`PhysicsRayQueryParameters3D` object, a `Dictionary` result, and a `RaycastHit` conversion. Street lamps and
map lights with off-screen flares therefore cost one raycast each per frame. Cache visibility per flare for
a few frames or raycast only when the camera moved significantly.

### H15. Thermal vision: a line-of-sight raycast per player per frame ✅

`src/Game/Assembly-CSharp/Thermal.cs:562-595`:

```csharp
foreach (KeyValuePair<EntityNetPlayer, Player> player in _players)
{
    ...
    if (!(vector2.z < 0f) && !Physics.Linecast(vector, position, 4458496)) { ... draw hotspot ... }
}
```

Runs only while thermal is on, but then it is one raycast + `WorldToScreenPoint` per player per frame. With
16 players that is 16 raycasts/frame just for the overlay. Use the existing visibility/LOS results from
the player logic (or stagger players across frames). Spectator mode has a similar issue:
`Spectactor3D.LateUpdate` (`Spectactor3D.cs:133-154`) fires **five** `Physics.Raycast` calls per frame while
the local player is dead/spectating (a centre ray plus four offset rays) to keep the camera out of walls.

### H15b. Binocular highlighting rescans every entity and its skinned renderers on each pulse ✅

`src/Game/Assembly-CSharp/BinocularHighLighting.cs:208-240`:

```csharp
var array = (EntityMoveController[])Object.FindObjectsOfType(typeof(EntityMoveController));
foreach (var e in array)
  foreach (var smr in e.GetComponentsInChildren<SkinnedMeshRenderer>(false))
      if (smr.enabled && CalculateAndGetRect(smr, out var rect) && _centerArea.Contains(rect)) ...
```

`Update` calls `MarkObjects()` once per highlight pulse (`_nextTime < time`, period `_duration`), not every frame, but each pulse does a full entity scan. `FindObjectsOfType` allocates the array and filters
the cached type list (invalidated by any component creation), and `GetComponentsInChildren<SkinnedMeshRenderer>`
allocates a fresh array per entity per pulse. With 16 players each carrying several skinned meshes this is a
full-entity scan just to draw the highlights, and it can stall the frame it lands on. Compute the entity list when it changes and reuse a
buffer for the renderer array; cache the projected rects unless the camera moved.

### H16. Muzzle flashes: a raycast per live flash per frame ✅

`src/Game/Assembly-CSharp/FlashManager.cs:79-109`: `Flash.Draw` does
`Physics.Linecast(_pos, _cameraPos, 4458496)` every frame until the flash expires. Each shot adds a flash
for ~50–100 ms, so a firefight has several raycasts/frame. Same fix as H14.

### H17. Terrain details allocate a `HashSet` and scan patch×mode every frame ✅

`src/Port/Render/TerrainDetails.cs:139-178`:

```csharp
var now = new HashSet<int>();
for (int pz = z0; pz <= z1; pz++)
  for (int px = x0; px <= x1; px++)
  {
      int p = pc * pz + px;
      ...
      foreach (var mode in s_Modes) { int key = p * 3 + (int)mode; ... now.Add(key); }
  }
foreach (int p in inst.shown) if (!now.Contains(p) ...) m.mi.Visible = false;
foreach (int p in now) inst.meshes[p].mi.Visible = true;
```

Called from `AfterLateUpdate` for every active terrain. `now` is a fresh `HashSet<int>` every frame; the
patch range is (2·radius+1)² patches × 3 modes; each iteration does dictionary lookups and an AABB
distance test. At a 30 m detail distance this is small, but at high settings/large terrains it grows
quadratically with distance. Reuse the `HashSet` (clear it), or mark shown patches in a per-instance array
and swap buffers.

### H18. Radar HUD: 21 `ToString`s and 7 boxes per frame, plus O(n²) pruning ✅

`src/Game/Assembly-CSharp/RadarGUI.cs:802-930` (HUD pass 0, runs every frame via
`ui/RadarGUI.tscn` → `FormView`): the draw builds ~21 strings per frame (`matchNeededPoints.ToString()`,
`NumberOfPoint.ToString()`, `tabGUI.cachedMatchPlace.ToString()`, `SecondsToStringMS`, …), and IL shows
**7 `box` + 21 `ToString` + 4 `String.Concat`** in `RadarGUI::Draw`. `RadarGUI.OnUpdate` (`:1202-1220`)
prunes invisible `hits`/`hotspots` with:

```csharp
for (int i = 0; i < hits.Count; i++) if (!hits[i].Visible) { hits.RemoveAt(i); i = -1; }
```

which restarts the scan after every removal: O(n²) when many entries expire together. Replace with a
backwards loop or `RemoveAll(predicate)`; cache the mode strings (they change only when the match mode/score
changes).

### H19. Kill banner: `Split`, `int.Parse`, `new Dictionary`, `ToLower` per frame ✅

`src/Game/Assembly-CSharp/BannerGUI.cs:1554-1585`:

```csharp
string[] array = (...).Mods.Split(' ');
Dictionary<ModType, int> dictionary = new Dictionary<ModType, int>();
foreach (string text in array) { ... int.Parse(text) ... dictionary.Add(...); }
...
string text2 = (string)RarityColors.Colors[modById2.Rarity.ToString().ToLower()];
```

`BannerGUI.Draw` is a 3,257-line IL method (492 source lines) that runs every frame while a kill banner is
up; IL shows **10 `ToString`, 6 `String.Concat`, 1 reference construction (the dictionary), 4 `newarr`,
3 boxes**. The mod list and rarity string do not change during the banner; compute them once when the
banner is created.

### H20. Match result screen: two lists and two sorts per frame ✅

`src/Game/Assembly-CSharp/MatchResultGUI.cs:664-685`:

```csharp
List<MatchResultPlayerData> list = new List<MatchResultPlayerData>();
List<MatchResultPlayerData> list2 = new List<MatchResultPlayerData>();
...
list.Sort(SortPlayers);
list2.Sort(SortPlayers);
```

Every frame the result screen is visible it allocates two lists, walks `results.players`, and sorts both
teams. IL: `MatchResultGUI::Draw` = 4 direct reference allocations + 2 boxes + 4 `ToString` + 3 `Concat`.
Cache the sorted lists until `results` changes (the screen is a static end-of-match view).

### H21. Settings/clan/league draw methods do per-frame LINQ and string work ✅

Examples (IL verified; `CW.Port.Rect`/`Vector2` constructions are structs and excluded):

* `CurrentClanInfo::Draw` (`ClanSystemGUI/CurrentClanInfo.cs:56`) — per frame it runs
  `selectedClanInfo.MemberList.Count(info => info.role == 2)` (LINQ + closure) and up to 14 `ToString`
  / 6 `String.Concat` / 5 boxes; the 8 `DatabaseEvent.SomeAction` delegates are built in button
  branches (event-only).
* `MasteringGUI::DrawCharacteristics` (`MasteringGUI.cs:355`) — up to 16 `ToString`, 13 `String.Concat`,
  10 string-argument arrays per frame (the stat labels are rebuilt every frame).
* `ClanManagment::DrawInformation` (`ClanManagment.cs:58`) — same `Count(predicate)` pattern plus 4 boxes,
  4 refs and 3 arrays (branch-dependent).
* `SettingsGUI::Draw` (`SettingsGUI.cs:324`) is mostly struct churn: 10 real objects (5 `Popup`, 2 `TextEditor`,
  2 `UiContent`, 1 `UserBinds`, mostly inside click branches), 4 arrays, 4 concat. Not a primary hotspot —
  listed so it is clear the scan separated structs from real allocations.

Menus are usually open while the game is idle, so these matter less than the HUD, but the `Count(predicate)`
and per-frame numeric strings are easy to cache: compute the counts when the clan/profile data changes, and
only rebuild the stat strings when a value changes.

### H22. Chat re-measures every message and runs two regexes per message per frame ✅

`src/Port/UI/ChatView.cs:96-125`:

```csharp
float num = UiText.CalcHeight(text + info.msg, 185f, tahoma, 10);       // Strip (regex) + TextServer measure
...
string bb = UiText.ToBBCode(Helpers.ColoredText(text, color) + " " + info.msg);  // regex Replace
if (row.text.Text != bb) row.text.Text = bb;
```

`UiText.CalcHeight` calls `Strip` → `s_Tags.Replace` and `Font.GetMultilineStringSize` (TextServer
shaping) for every visible message; `ToBBCode` runs `s_Rich.Replace` with a match evaluator. Up to ~10–15
messages are visible, 60 times/s. Cache the measured height and BBCode string per message (they depend only
on text/width/font) — the row objects already exist.

### H23. UI view sort allocates a `Dictionary` + comparison delegate every frame ✅

`src/Port/UI/UiRoot.cs:190-200`:

```csharp
s_Sorted.Clear(); s_Sorted.AddRange(views);
var idx = new System.Collections.Generic.Dictionary<UiView, int>(views.Count);
for (int i = 0; i < views.Count; i++) idx[views[i]] = i;
s_Sorted.Sort((a, b) => a.OrderKey != b.OrderKey ? a.OrderKey.CompareTo(b.OrderKey) : idx[a].CompareTo(idx[b]));
```

Runs every frame after late update, for ~40 views. IL: `UiRoot::Sort` = 2 reference allocations
(dictionary + `Comparison<UiView>`). Keep the index in a reusable array/list, or sort only when an
`OrderKey` changes (the method already checks `same` afterwards). A simpler stable sort over `OrderKey`
with an index tiebreak avoids the dictionary.

### H24. Audio: a dictionary and a `GetComponent` per filter per frame ✅

`src/Port/Audio/AudioBridge.cs:63-93`: `SyncFilters` allocates `new Dictionary<AudioSource,float>()`,
iterates all filters, calls `f.gameObject.GetComponent<AudioSource>()` (linear component scan) per filter,
and `s_SourceLP.ToArray()` per frame. `SyncRolloff` iterates every 3D player and recomputes dB. Called from
`AfterFrame` (`CWBoot.cs:243`) every frame. Reuse the dictionary, cache the filter→source link (a filter's
source does not change), and skip unchanged gain values.

### H25. Weapon `Invoker`: string reflection per fired invoke and O(n²) removal ✅

`src/Game/Assembly-CSharp/Invoker.cs:33-36`:

```csharp
string name = state.keys[j].name;
MethodInfo method = mono.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
method.Invoke(mono, null);
```

`BaseWeapon`/`ClientWeapon`/`BaseAmmunitions` call `G.Invoke("PostFire"/"PostReload"/"ReloadSound"/…)` on
shots/reloads; each fire does a `GetMethod` by string and a reflection invoke. `Tick` also removes expired
keys with `RemoveAt(j); j = -1;` (O(n²), though the list is tiny). Cache `MethodInfo` per (type, name) — the
port already has `UnityRuntime.Method` for exactly this — or switch these callbacks to delegates.

### H26. Tactical point cleanup: `List.Contains` per captured player ✅

`src/Game/Assembly-CSharp/TacticalPoint.cs:432-485` (once per second per point):

```csharp
if (_usecCaptureBoostList.Contains((ServerNetPlayer)dictionaryEnumerator.Value)) _usecCaptureBoostList.Remove(...);
...
usecs.Remove(collider);
dictionaryEnumerator = usecs.GetEnumerator();   // restart enumeration while mutating
```

Four linear `Contains`+`Remove` pairs per disabled collider, and the whole dictionary is re-enumerated after
each removal. With a handful of points and players this is small, but it is O(players²) per point and
allocates enumerators. Convert the four lists to `HashSet<ServerNetPlayer>` (or a count map), and collect
dead colliders then remove them after the loop.

### H27. Server: nested all-player loops, bubble sort, per-bullet raycasts ✅

* `BaseServerGame.AddAttacker` (`:934-980`): for each player in range, then again **all** players for the
  team callout → O(players²) per shot.
* `BaseServerGame.RaycastAll` (`:910-922`): loops every server player and asks each for hitboxes → O(players)
  per bullet for hit detection (necessary, but it is the server's hottest per-shot path).
* `ServerAmmunitions` knife (`:86-96`) removes from a list with `RemoveAt(k); k = -1;` then `list.Sort(...)`
  per attack.
* `ServerTacticalConquestGame.SortTP` (`:244-258`) is a hand-written O(n²) bubble sort (called once per
  round, points ~5 — harmless, listed for completeness).
* `ServerTacticalConquestGame.getSpawnPoint` (`:269-274`) runs LINQ `Where` over the tactical point array
  inside a loop (per spawn).

This is the dedicated-server path; bots multiply it (H28). Replace the callout double loop with a single
pass over nearby players, and keep a `HashSet<ServerNetPlayer>` for capture lists.

### H28. Bots: per-tick arrays and all-player scans; nav checks do six raycasts ⚠️

`src/Port/Bots/BotBrain.Motor.cs:30`:

```csharp
var probes = new[] { new Vector3(1f, 0.3f, 0.2f), ... };   // per Motor() call, per bot, per tick
```

`BotBrain.Motor` and `BotBrain.Decide` also walk every `ServerNetPlayer` (`BotBrain.Motor.cs:544-568`,
`BotBrain.Decide.cs:454`) and every bot for team counts (`BotBrain.Decide.cs:238,385`). `BotNav.NeedsLink`
(`BotNav.cs:248-254`) does **six** `Physics.Linecast` calls per candidate link (2 caps × both directions +
2 vertical checks); link building runs on the nav thread at map load, so it is a load spike rather than a
per-tick cost, but it is thousands of raycasts per map.

`BotManager.Tick` is reasonable (perceive at 10 Hz, decide at 5 Hz, motor every tick; pathfinding on a
dedicated thread), and its cost log (`BotManager.cs:47-100`) is the right instrument. Static `probes`
arrays can be `static readonly`; the all-player scans can use the distance-sorted list the game already
keeps.

### H29. Input: config strings re-parsed, ~25 key queries per frame ✅

`src/Port/Input/NativeInput.cs:120-135` re-parses `sensitivity`/`gravity` with `float.Parse` for each key
axis every frame (`UpdateAxes` over `ProjectSettingsData.InputAxes`); `GameInput.GetAxisRaw`
(`GameInput.cs:66-74`) re-parses `sensitivity`/`type`/`axis` per call (mouse axes). The project has only 8
axes / 3 key axes, so this is a small absolute cost, but it is per frame forever; parse the axis table once
at load into a struct.

`CWInput.Update` (`src/Game/Assembly-CSharp/CWInput.cs:16-52`) issues ~25 `GetKey` calls per input object
per frame (each `G.Input.IsActionPressed` on a cached `StringName`); `CWInput` is updated for the local
player (and for bots where `PlayerInput.Update` runs). This was already optimised once in REWRITE.md; the
remaining cost is mostly engine calls, not allocations.

### H30. `CWBoot.FrameDriver` calls `FindObjectOfType` every frame in debug/dedicated runs ✅

`src/Port/Runtime/CWBoot.cs:115-155`:

```csharp
if ((DebugMode || AnyConsole) && CW.Port.Object.FindObjectOfType(typeof(Console)) != null && ...)
...
var pg = CW.Port.Object.FindObjectOfType<PopupGUI>();
...
CW.Port.Object.FindObjectOfType<Peer>() ...
```

`AnyConsole` is set for dedicated servers, and `DebugMode` for `--cw-debug`. `FindObjectOfType` is cached
by `(s_CompStamp, GameObject.s_HierStamp)` (`UnityRuntime.cs:245-257`), but any component creation in the
frame invalidates the cache and forces a scan of **all** GameObjects. In a live match (bullets/entities
spawning) that can be every frame; on a dedicated server this adds an avoidable full scan per frame.
Resolve the forms once (they are singletons) and keep references.

### H31. Per-frame shader globals: string concatenation + boxing ✅

`src/Port/Render/ShadowBridge.cs:131-139` builds names like `"cw_shadow_v" + i` / `"cw_shadow_map" + i` per
cascade per frame, then `RenderCache.Global<T>(string, T)` (`RenderCache.cs:15-21`) stores `object` and calls
`Equals(old, value)`, boxing every struct (`Vector4`, `Projection`, `int`) and allocating a new string for
the name. IL: `ShadowBridge::Sync` has 5 `String.Concat` sites (4 per-cascade names per frame + the
one-time cascade viewport name) and 5 `ToString` sites, but those are inside the `CWBoot.DebugMode` log
branch; `CameraBridge::SyncLights` has 4 `Concat` sites (the two per-light global names, per frame). Use
precomputed `StringName` constants/lists for the four cascades and a non-boxing typed cache (or write
directly when the value is known to change).

### H32. `Texture2D.SetPixels` is per-pixel interop; snow re-uploads terrain detail textures ✅

`src/Port/Engine/Textures.cs:60-73`:

```csharp
public void SetPixels(Color[] colors) { for (y...) for (x...) SetPixel(x, y, colors[...]); }
...
public void SetPixels32(Color32[] colors) => SetPixels(colors.Select(c => (Color)c).ToArray());
```

Every pixel goes through `SetPixel` → `Color.ToGodot()` → `Godot.Image.SetPixel` (native call), with bounds
checks and a row flip. `WinterScript` calls this on a terrain detail texture from
`DetailColorLerper.Update` (`WinterScript.cs:191-207`) whenever the snow curve changes by >0.02, followed by
`Apply(updateMipmaps: true)` — a full image upload and mipmap rebuild. During snow transitions this is a
large CPU/GPU spike. Add a bulk `SetPixels` that writes a `byte[]`/`Image.SetData` once (and drop the
`Select(...).ToArray()` conversion). The same per-pixel path is used by `LocalDustParticlesParent`,
`TexUtils`, `SunOnGlass.GetTexFromCurve`, and `Utility.CaptureCustomScreenshot`.

### H33. Launcher weapon reel: 20 struct constructions/frame, no real GC ✅

`src/Port/Launcher/WeaponReel.cs:568-660` — the IL of `_Process` has **0 reference allocations** (the 20
`new` sites are `G.Vector3`/`Godot.Color` structs), but it drives `LookAtFromPosition`, DOF property
writes, light/material updates and per-shot particle resets every frame in the launcher background. Only
the launcher runs it, so this is P3; it is the largest single `_Process` body in the port (147 source
lines / 729 IL lines) and a candidate for "stop processing when the launcher is hidden".

### H34. Loading/conversion spikes ✅

These are one-time per install/level, but they are the largest CPU/memory spikes in the product:

* `Bundle conversion` (`src/Port/Convert/ConvertRun.cs:110-149`): `Parallel.ForEach` over all level/asset
  bundles with `MaxDegreeOfParallelism = ProcessorCount`, largest first; each job runs `LevelExporter`,
  mesh/texture decode, GLB/JSON writing. Expect all cores busy and a large managed/native heap.
* `LZMA` (`src/Port/Convert/Lzma.cs:44-207`) decodes byte-by-byte in a tight loop for the installer; on a
  fresh install this is unavoidable, but it is CPU-heavy.
* `TextureDecoder` (`src/Port/Convert/TextureDecoder.cs:55-130`) converts BC1/BC3 blocks in nested loops and
  allocates a new `byte[w*h*4]` per texture.
* `UnityLoader` / `SceneVisuals.BuildSkinned` / `BuildTerrainData` allocate per-vertex/per-bone arrays at
  level load (`UnityLoader.cs`, `SceneVisuals.cs:40-90`, `UnityLoader.BuildTerrainData` IL 9 refs + array).
* `Resources.UnloadUnusedAssets` (`Engine/Misc.cs:99-142`) walks every live object and cached asset; called
  at level transitions (`PrefabFactory.cs:347`). This is a full-heap pause unless it is amortised.
* `WebArchive` loads `data/server/archive.jsonl` into memory at startup and scans it linearly per unknown
  request (`WebArchive.cs:203-230`); `LocalContent.FromMemory` hashes cache files and can scan the cache
  directory (`LocalContent.cs:158-166`).
* `src/Lib/JsonFx.Json` is used for web/profile/league payloads (`HtmlLayer`, `Profile`, `LeagueData`,
  `JSONExtensions`): `JsonReader.Deserialize` builds object graphs and uses reflection per request;
  `JsonWriter.Serialize` walks dictionaries. This is per request/save, not per frame.
* `src/Lib/zlib.net` is used by `WebArchive` to decompress zlib web responses (one decompression per
  response); `src/Lib/Ionic.Zip` is used only by `Globals.cs:554-572` for the Windows launcher-update zip
  (not per frame); its CA2022 warnings are otherwise build-only. `src/Lib/DecalSystem.Runtime` is reached only through the `DS_*` wrappers for
  skinned decals, not per frame.

None of these run during a match except the launcher/converter; documented so the "startup is slow" case is
covered by the same hotspot list.

### H35. Screenshot downscale reads every pixel through the Godot API ✅

`src/Game/Assembly-CSharp/Utility.cs:224-232`:

```csharp
Texture2D texture2D2 = new Texture2D(width >> num, height >> num, ...);
texture2D2.SetPixels32(texture2D.GetPixels32(num));
```

`GetPixels32` → `GetPixels` → nested loops of `GetPixel` (`Textures.cs:49-58`), each a native
`Image.GetPixel`; at 1920×1080 that is ~2M native calls. Used by the anti-cheat screenshot path
(`MipmapCheck.cs:86`) and the custom screenshot; rare, but a multi-second freeze when it happens. Read the
image once (`Image.GetData`) and downscale in managed code.

---

## GPU / shader hotspots

These are in the 435-shader set; the port renders Unity 4's deferred/forward paths in Godot shaders.

* **`unity_ff_common.gdshaderinc` — `cw_pick_lights` is O(8·L·8)** (`:17-43`): for each of up to 8 slots it
  scans all `cw_light_count` lights (3 `texelFetch` each) and checks previously chosen lights. `ff_light`
  calls it again per fragment (`:60-90`), and vertex lighting calls it per vertex
  (`cw_vertex_lights`, `:45-58`). On the fixed-function/Compatibility path with many lights this is
  thousands of texture fetches per fragment. Cache the 8 chosen indices per draw (uniform/instance data) or
  keep the original `unity_LightColor[]` arrays instead of re-picking per fragment.
* **`unity_deferred_common.gdshaderinc` — per-light loop** (`:281+`): every fragment loops
  `cw_light_count` (up to 64) with 4–6 `texelFetch` and a spot cookie/shadow sample. The early-outs
  (`mask`, `type`, range) are good, but the loop's upper bound is the table size, not the quality
  setting; keep the per-object light list at least as tight as Unity's (the shipped quality levels use
  `pixelLightCount` 1–8).
* **Soft shadows are 5 taps** (`cw_dir_shadow`, `:240-250`): `cw_shadow_soft != 0` adds 4 extra
  `cw_shadow_mapN` samples per fragment (each a 24-bit unpack), on top of the directional light loop.
  `cw_shadow_soft` is set from `QualitySettings.shadows == 2`, which is quality level 5 in the shipped
  `project_settings.json`; the default level 0 is hard shadows (1 tap). Expose/limit it.
* **`unity_legacy.gdshaderinc` — per-pixel light loop** (`:123-150`): used by the particle/legacy shaders;
  alpha-blended smoke covers large screen areas and pays `cw_light_count` × (attenuation + spot cookie)
  per fragment. Consider forcing the legacy/particle path to a cheaper vertex-lit variant under load.
* **Terrain** (`shaders/unity_terrain.gdshader`): four splat samples with a manual mip selection
  (`cw_tex_lambda` + `textureLod`) plus a lightmap sample per fragment; `textureLod` per splat defeats the
  hardware's anisotropic filtering and adds `dFdx/dFdy` work. This is the full-screen ground plane.
* **Shadow casters / cascades**: 4 spot faces + 6 point faces + up to 4 cascades are separate viewports
  (`ShadowBridge.cs`, `ImageEffects`), i.e. up to 14 extra scene renders per frame. REWRITE.md already
  measured the shadow passes at roughly half the GPU frame; the direct-face change removed the atlas copies.
* **Depth pass** (`src/Port/Render/DepthBridge.cs:67-121`): when a camera requests `_CameraDepthTexture` /
  `DepthNormals` (SunShafts, DoF, GlobalFog, SSAO), a whole extra opaque scene render is submitted into a
  `SubViewport` every frame, plus a full-screen quad. That is another scene traversal on top of the screen
  and shadow passes; it is only active when an effect asks for it.
* **Image-effect chain** (`src/Port/Render/ImageEffects.cs:23,133-156`, effect bodies in
  `src/Lib/ImageEffects/` and `src/Lib/UnityScript/`): every `OnRenderImage` is a
  reflection `Invoke` with a freshly allocated `new object[] { src, dst }`, and every `Blit` is a
  `SubViewport` in a chain of up to 48 passes (the comment lists Bloom ~10, AA 1, CC 1, Vignetting 7).
  `Effects(cams)` also builds a new `List<(MonoBehaviour, MethodInfo)>` per frame and scans each camera's
  components. The effects are per camera/frame, so this is both GPU fill and per-frame CPU/GC. Cache the
  delegates and the argument array; only re-run the chain when the effect set changes.

The shader *count* (305 generated) is also a startup/compile cost: `GeneratedShaders` builds variants on
first use; a material not in the shared cache causes a shader compile hitch (`GeneratedShaders.SharedBuilt/
SharedReused/Unshared` in `[cw-fps]` is the counter to watch).

---

## Match server (dedicated), second pass (2026-12-01)

Scope: the remastered match server, i.e. the game run headless with `--cw-dedicated` (`MatchServer/run.sh`): ENet, Jolt,
paced to 20 fps by `GameNet.PaceFrame`, with server bots. The whole per-tick path was read end to end:
`UnityRuntime.FrameBegin` → FixedUpdate (`BaseServerGame.OnFixedUpdate`: `UpdateMatch`, `BotManager.Tick`,
`ServerNetPlayer.CallFixedUpdate` per player → commands → `ServerMoveController.Tick` → `CharacterController.Move`) →
`GameNet.Poll` → Update → animation/particles → LateUpdate (`hitBody.Add`, lag-compensation history) →
`GameNet.SendStates` → `PhysicsBridge.SyncAll` and the audio sync → `PaceFrame`. It was then profiled
(`dotnet-trace`, `dotnet-sampled-thread-time`, main thread minus the pacing sleep) before and after the fixes.

**Bench** (scratch `srvbench.sh`, same both times): LegacyBackend + dedicated server (release GodotSharp, `--cw-debug`,
bay7 Deathmatch, `--cw-bot-quota 7 --cw-bot-join-after-player 0`) + one client joined under Xvfb (never renders);
server CPU from `/proc` over a 60 s window that starts 10 s after the client spawns; profile over 30 s of that window.

| Measure | Before | After |
|---|---|---|
| Server process CPU (share of one core) | 28.8 % / 29.2 % (two runs) | **22.7 %** |
| Main thread busy, profiled 30 s | 5.27 s | **3.47 s** (−34 %) |
| `[cw-phase]` main thread total per frame | 7.0–8.7 ms | **3.8–4.1 ms** |
| `[cw-phase]` begin+fixed (game tick, bots, moves) | 3.4–6.0 ms | **2.0–2.2 ms** |
| `[cw-fps]` cpu process | 6.7–9.0 ms | 4.5–6.7 ms |
| `[cw-gc]` allocated | 2.1–2.8 MB/s | **0.9–1.0 MB/s** |
| GC pause total, growth per 5 s | ~50 ms (gen1 about every 5 s) | **~14–20 ms** |
| Bot tick peaks (`[bots] cost`, logged when a 10 s window peaks over 15 ms) | 15.7–22.0 ms in **every** window | none after warm-up (the only line is the join window, 26 ms) |
| Spawn lines in the log (deaths + joins; was mislabelled "kills") / exceptions | 56 / 0 new | 47 / 0 new (the `RpcId` MTU warning is in both). Bots-only A/B on 2026-12-02 (150 s, `--cw-bot-debug`): the same fire behaviour before and after this pass (fired on 49 % / 48 % of the ticks with a visible enemy, deaths 116 / 107) |

Checks: `--cw-selftest` on the dedicated server: new case **net wire** PASS (400 random sequences, 8,030 values,
byte-identical to `StreamPeerBuffer`, read back equal); physx 18/18 (incl. controller vs controller, ramps, steps);
animation PASS. The headless-only FAILs (CaptureScreenshot, ReadPixels, Render callbacks, audio listener) are expected
on a server that renders nothing and plays no sound.

| # | P | Finding | Where | Status |
|---|---|---|---|---|
| S01 | 1 (correctness) | Animation culling (`BasedOnRenderers`, added with the client culling fix) ran on the server: it found a camera and culled one Animation; a culled server player model freezes its hitbox bones (lag-compensation history) | `Animation.Culled()` | ✅ never culls on a dedicated server |
| S02 | 1 | Every `NetStream`/packet went through Godot `StreamPeerBuffer`: an engine call per value, a Godot object per message, a `DataArray` copy per read | `GameNet` NetStream, `Packet`, `Handle`, Read/WriteArgs, view ids | ✅ `WireBuffer` (pure C#, little-endian, `PutUtf8String` = u32 length + UTF-8), same bytes: old and new builds understand each other; RakNet path untouched |
| S03 | 1 | `OnSerializeNetworkView` by `MethodInfo.Invoke` + `new object[]` + a boxed info, per view per send and per received state | `NetView.Serialize` | ✅ open delegate cached per NetView (other signatures fall back to Invoke) |
| S04 | 1 | Relay of every state: `NetView.Find` LINQ, and `RpcId` per connection converting the `byte[]` to a `PackedByteArray` each time (players² conversions) | `GameNet.Handle` state relay, `SendState`, `NetNode.Send` | ✅ plain loop; one prepared Variant per packet, sent to every peer |
| S05 | 1 | Animation write-back on the server wrote Godot node poses (up to 3 engine calls each) and pushed bone poses to skeletons; nothing renders, and physics bodies are top-level and read the C# transform cache | `Transform.SetGodotLocal`, `MarkBoneDirty` | ✅ dedicated: animation-driven local poses update the C# cache only; bone flush skipped. Gameplay writes (`Changed()`) still write nodes, see S17 |
| S06 | 1 | Particles simulated, vertex-built on job threads and uploaded on the server | `ParticleSystem.TickAll` | ✅ dedicated: simulation kept (state, `isPlaying`), drawing skipped |
| S07 | 2 | Every sound created a player node; `Play` duplicated the stream resource | `AudioBridge.Play/OneShot` | ✅ dedicated: no playback (`IsPlaying` false; only client classes read it) |
| S08 | 2 | Footsteps: `RaycastAll` (up to 64 hits) + sort per step, for the server's empty `StepSound` | `BaseMoveController.PlayStep` | ✅ cast skipped on `ServerMoveController` (Invoke bookkeeping unchanged) |
| S09 | 1 | `CharacterController.Move`: per call a List, two Godot arrays, a query object, undisposed `IntersectShape` dictionaries, a wrapper per overlapping body; per sweep a string-key dictionary read and `InstanceFromId` | `PhysicsBridge.MoveController`, `SweepCapsule`, `DoSweep` | ✅ lists, exclude arrays, query reused (re-entrant: a move from inside a contact callback gets its own and restores the outer list); results disposed; colliders by `collider_id`; hit lists pooled |
| S10 | 1 | Every Jolt ray (bot sight, ground check, hits): `PhysicsRayQueryParameters3D.Create` + string-key reads + `GetWorld3D().DirectSpaceState` (two engine calls) per query; `ToHit` made a wrapper for the collider | `PhysicsBridge.Space`, `RaycastJolt`, `LinecastForJobs`, `ToHit` | ✅ space state cached per frame (refetched when the world root changes); `[ThreadStatic]` reused ray query; Variant keys built once; collider by id |
| S11 | 2 | Bot perception allocated a `SightRay` per ray per tick | `BotBrain.CollectSight` | ✅ per-bot pool, reset by `ClearSight` |
| S12 | 2 | `CWBoot.Event("rpc " + name)` per RPC (string + dictionary write) with no dev harness | `NetView.RPC`, `DeliverRemote` | ✅ only when the dev harness runs |
| S13 | 3 | Console mirror's `m_SeenLog` grew for the whole uptime; per-frame `new MonoBehaviour[]` for game args | `CWBoot.FrameDriver` | ✅ pruned to the console's live entries past 1,024; no array |
| S14 | 1 (measure) | Managed heap 1.07–1.6 GB makes gen1 collections slow | runtime | 📋 measured, not changed: `dotnet-gcdump` (lossy on .NET 10, 177 of 829 MB attributed): the largest is one 128 MB `char[]` of exactly 2^26 chars (a load-time pooled/growth buffer, not per tick), then 25 MB of `byte[]`. Nothing visual-only to drop. Pauses fell with the allocation rate instead (above) |
| S15 | 2 | `RayCastGroundCheck` spends ~2.3 % of the main thread in `PhysicsBridge.Bounds` (per player per tick) | `BaseMoveController.RayCastGroundCheck` → `PhysicsBridge.Bounds` | ⏳ open |
| S16 | 2 | `PaceFrame` fetched `Multiplayer` (engine call + wrapper) and the ENet host once per 1 ms poll of the wait: 3 % of the main thread | `GameNet.PaceFrame` | ✅ fetched once per wait |
| S17 | 2 | Gameplay transform writes still write Godot nodes (`Transform.WriteNode`): 6.5 % of the main thread after the fixes (`AnimationsThird.CallLateUpdate` 2 %, controller moves 2 %, `Changed()` 2 %) | `Transform.Changed/WriteNode` | ⏳ open: some server readers (navmesh bake, map nodes) need the nodes; needs an audit of who reads node poses on the server first |

Remaining profile, after (main thread, busy = 100 %): `CharacterController.Move` 19 % (sweeps 13 %, Jolt work), animation
batch 12 % (job threads, waited on), bots 13 %, GC poll 15 % (mostly pauses landing in `AnimationBatch.Defer`),
`MultiplayerApi.Poll` 11 % (now inside the pacing wait, ENet receive).

Status updates for earlier items: **H06** (per-player physics): the move and query allocations are gone (S09/S10); the
sweeps themselves remain. **H12** (networking): `Invoke` + `new object[]` replaced by a cached delegate (S03), the
engine buffer by `WireBuffer` (S02), per-peer conversions removed (S04). **H28** (bots): `SightRay` objects pooled (S11);
the `probes` array is in the one-time `SolveConvention`, not per tick.

---

## Client GPU: spot/point shadow maps re-rendered only when they can change (2026-12-02)

Real session on the user's AMD Vega 8 (Vulkan, `--cw-debug` viewports, bay7 with bots): GPU per frame ~47 ms, of which the
main view 19.9 ms, **4 spot shadow faces (1024^2) 12.6 ms and 6 point shadow faces (512^2) 8.6 ms**, 16 image-effect blits
~5.5 ms; main-thread game work ~16 ms, so the client is GPU-bound. Every shadow face rendered every frame (`UpdateMode.Always`).

`Port/Render/ShadowCache.cs` (lossless): a face renders only when its inputs (camera pose, fov, far, light, scale/bias)
changed, when a caster within its reach changed since the last snapshot (world matrix, visibility, mesh and its upload
version, materials and their property versions, Godot-side rebuilds: `Renderer.m_GodotVersion`), when a caster in reach is
animated with no C# trace (skinned, particle/line/trail, `TIME` shaders), or on a global change (`Shader.SetGlobal*`, a
render-layer mask change, a camera cull-distance change). Casters whose shaders have no ShadowCaster pass (`CW_SHADOW_SKIP`:
they discard in shadow cameras, e.g. tracer smoke) are ignored. The decision is the last step of the frame (`CWBoot.AfterFrame`).
Only Renderers carry the spot/point caster bits (terrain and `Graphics.DrawMesh` nodes cast only in the directional cascades).

Verification: `CW_SHADOW_VERIFY=1` renders every face anyway, reads it back and compares each face judged unchanged with
its previous render. The first version mismatched once at round start (a cull-distance change writes `VisibilityRangeEnd`
straight to Godot); with that and layer/material-rebuild hooks added: 0 mismatches over the Xvfb runs (software GL, ~2 fps,
small sample: ~150 checked faces). Faces kept: 0–100 % per 5 s window depending on whether the local player or a bot is in a
lamp's reach (12–29 % overall in the Xvfb runs, where the view was mostly away from lamps). `CW_SHADOW_CACHE=0` turns it off.
Still to do: a verify round on real hardware (`CW_SHADOW_VERIFY=1 ./play.sh --cw-debug`, look for `[shadow-cache] ... mismatched`).

---

## Backend processes (LegacyBackend/, MasterServer/)

The match server itself is the game headless, so it is covered by the game sections (H06/H27/H28). The two
HTTP backends are separate processes in this workspace and have their own hot paths:

| ID | P | Finding | Evidence |
|---|---|---|---|
| B1 | 2 | One `Task.Run` per TCP connection, unbounded; keep-alive loop per connection | `LegacyBackend/src/Http.cs:37-66` |
| B2 | 2 | HTTP request parsing is byte-at-a-time with a `StringBuilder` per header line; body allocated from `Content-Length` with no cap | `Http.cs:70-113` |
| B3 | 2 | Profile save/load holds one lock and rewrites the whole JSON file; the save merge deep-clones the old tree | `LegacyBackend/src/Profile.cs:32-120` |
| B4 | 2 | Account lookups (`Login`, `AuthHash`, `Exists`, `DefaultUid`) are O(all accounts) LINQ scans under a lock; new-id allocation takes a max over all accounts | `LegacyBackend/src/Accounts.cs:54-75,109,117` |
| B5 | 2 | Clan requests take one global lock; `ClanOf` scans all clans/members; `list_clans` does O(list×local) `Any` matching and rewrites `world.json` per mutation | `LegacyBackend/src/Clans.cs:23-70` |
| B6 | 3 | MasterServer keeps a lock around import rate-limit lists; `ServerList.List` rebuilds/sorts all entries per request and `Expire` LINQ-scans them | `MasterServer/src/Api.cs:88-98`, `ServerList.cs:45-62` |

Details:

* **B1/B2 — request handling.** `HttpServer.RunAsync` accepts and fires `Task.Run(() => Serve(c))`; there is no
  connection/request limit or timeout, and `Serve` loops keep-alive requests synchronously. `ReadLine` does
  `s.ReadByte()` per character and appends to a `StringBuilder`; `Read` does `line.Split(' ')`, parses headers
  into a dictionary, then allocates `new byte[n]` for the body from the client's `Content-Length` (no maximum).
  That is fine for the offline/LAN use this backend is for, but it is the first thing to harden if it is ever
  exposed (a large `Content-Length` allocates immediately; a slow client holds a thread-pool thread).
  `Program.cs:12` raises the thread-pool minimum to 64, which masks the wake-up cost but not the unbounded
  concurrency.
* **B3 — profile persistence.** `Profile.Load`/`Mutate`/`Save` serialize on a per-profile lock and write the
  full JSON file on every change (`File.WriteAllText(file, p.ToJsonString())`). `Save` merges the client's
  partial save into the stored profile with `Merge`, which deep-clones objects/arrays and calls `so.ToList()`
  per object. The game saves periodically, so this is a steady CPU/disk cost per player on the backend.
  Batch/decouple the write (write-behind, or only persist changed subtrees) if profile count grows.
* **B4 — accounts.** The account store is a dictionary, but the auth paths scan it: `AuthHash` does
  `All.Select(...).FirstOrDefault(...)`, `Exists` does `All.Any(...)`, `DefaultUid` scans, and `Login` builds a
  new id with a `Select(...).Append(...).Max()` over every account. All under one `_lock`, so logins
  serialize. Keep a `uid -> account` index and a `nextId` counter.
* **B5 — clans.** `Handle` takes `lock (s_Lock)` for every clan action and writes the whole `world.json` on
  each mutation. `ClanOf(uid)` is `LocalClans.Select(...).FirstOrDefault(c => c.members.Any(...))` — every
  clan × every member per request; `list_clans` repeats `requests.Any(...)` per clan and rebuilds every local
  clan row. Add `uid -> clanId` and `clanId -> members` indexes; persist per-clan files or a write-behind.
* **B6 — MasterServer.** `V1Api` rate-limits imports under `_lock`; `ServerList.List` copies/sorts all
  entries per request and `Expire` LINQ-filters the dictionary on every register/list; `MasterAccounts` caches
  profile objects and cookies under `_lock` (the profile cache is good — it avoids re-reading the file per
  request). Server counts are small (dozens), so this is P3 until the list grows.

These are intentionally separated from the game client: the original game's own `.php` API is replaced by
these services, so their per-request behaviour is not on the game's frame budget, only on login/profile
latency.

---

## Concurrency / robustness risks (not only speed)

* **H37 — the job system makes the frame wait for all workers.** `Jobs.Run` (`src/Port/Runtime/Jobs.cs:76-118`)
  takes a global lock, pulses workers, then `s_Done.Wait()` until every worker has decremented `s_Pending`.
  Workers spin briefly then sleep (`WorkerLoop`, `:120-135`); a descheduled worker adds tail latency to the
  whole phase, and `ThreadPriority.AboveNormal` on 4-core/15 W hardware competes with the render/main
  threads. REWRITE.md measured the gains, so this is a trade-off, not a bug — but it is why animation and
  particle phases can have occasional long frames. `InJob` serialises nested runs.
* **H38 — layer cap / shared render bit.** `RenderLayers.Bit` (`src/Port/Render/RenderLayers.cs:17-22`) maps
  Unity's 32 layers onto 12 Godot bits; once 12 bits are in use, the next new layer **shares bit 11** with a
  warning. A level using more than 12 render layers will cull incorrectly (visual bug, and the shared bit
  makes those renderers pay for each other's visibility).
* **Unbounded/long-lived caches.** `RenderCache.s_Props`/`s_Cams` (`RenderCache.cs:60-73`) never evict;
  keys are instance IDs, and instance IDs grow, so very long sessions with many transient materials can
  grow the dictionaries. `SN.s_Names`, `Transform.s_BadRot`, `PhysicsBridge.s_Ignored` and
  `SceneVisuals.s_RuntimeMeshes` are similar (bounded in practice, but worth a periodic sweep).
  `PhysicsBridge.s_BodyStamp`/`s_Frozen` are cleaned in `SyncRigidbodies`/`RemoveBody`, so they are fine.
* **`UiDraw.m_Pools` grows to the high-water mark of every group** (`UiDraw.cs:13,101-119`); nodes are never
  freed by design (to keep focus), so a form that once drew 500 rows keeps 500 nodes. Fine for fixed forms,
  a memory risk for lists that can be arbitrarily long.
* **`Transform.MarkMoved` recursion** (`Transform.cs:52-60`) walks the whole subtree on every pose change,
  but only once per physics epoch; it is correct and bounded by the frame, not a hotspot by itself.
  `UpdateCache` recursion (`:119-131`) is cached with version stamps.

---

## Checked and *not* a hotspot (to avoid re-litigating these)

* `new Rect(...)`, `new Vector2/Vector3/Color/...` in the codebase are **structs** (`src/Port/Math/MathRef.cs:122-601`);
  they are stack values, not GC allocations. The IL census excludes them.
* `Language.*` properties are plain static string fields (`Language.cs:89+`), not concatenations.
* `Display.width/height` are cached per frame via a `SizeChanged` hook (`Display.cs:18-40`).
* `UiDraw` pools Godot nodes per group; `Next<T>` reuses existing nodes and never allocates a `Control`
  after warm-up (`UiDraw.cs:96-119`).
* `FindObjectOfType` has a stamp-based cache for singletons (`UnityRuntime.cs:245-257`); only the
  invalidating cases above (H30) matter.
* `Transform` writes only changed node components (`Transform.cs:66-85`), `SetGodotLocal` skips identical
  poses (`:167-180`), and `RenderCache` writes engine state only on change (`RenderCache.cs`).
* `Mesh.UploadGodot` is skipped for glTF-imported meshes; runtime meshes are the ones that rebuild (H05).
* `DecalSystem.LateUpdate`/`TracerSystem.LateUpdate` return immediately with no changed decals; idle cost is
  zero, and `ParticleSystem` reuses per-system lists and array upload containers.
* `AnimationBlend` reuses per-thread scratch dictionaries/lists (`AnimationBlend.cs:56-66`) and already
  schedules the heaviest poses first (`:398-400`); the remaining issue is the per-frame `ToArray`s (H09),
  not the blend algorithm.
* `PhysicsBridge.SyncAll` already skips colliders whose transform did not move via `m_MovedEpoch`
  (`PhysicsBridge.cs:195-208`); the per-collider `GetComponent<Rigidbody>()` on moved colliders is the
  remaining cost (could be cached on the Collider).

---

## Suggested measurement order (cheapest first)

1. **UI**: while a settings/clan screen is open, look at `[cw-gc] allocated MB/s` and `[cw-phase]`; remove
   the `UiStyle` copy (H10) and re-measure. This is a pure constant-factor/GC win with no behaviour change.
2. **Render bridge**: wrap `ShadowBridge.Sync`/`LODGroup.UpdateAll`/`Camera.get_main` with `Stopwatch` in a
   dev build (or use `dotnet-trace` sampling) to size H01–H04; these are all main-thread and independent of
   the animation jobs.
3. **Combat**: fire a burst and watch `[cw-gc]` / gen0 counts while decals/tracers are hit (H05) and
   billboards/flares update (H01/H14/H16). A 4× reduction in mesh uploads should show in the "late" phase.
4. **Server**: run `MatchServer` with `--cw-bot-debug` and the existing `[bots]` cost log; add up
   `RaycastAll` + `AddAttacker` (H27/H28) per tick.
5. **GPU**: use the existing viewport timings in `[cw-fps]` to confirm the shadow/screen split before
   touching shaders; the `ff` path only exists on Compatibility.

## Appendix A — per-frame entry points found

All plain per-frame definitions (`void Update()/LateUpdate()/FixedUpdate()`) in `src/Game` + `src/Port`
(73; `Tick`/`Draw` are callbacks and listed after):

```
Game/Assembly-CSharp/CamouflageGUI.cs:134 Update
Game/Assembly-CSharp/TacticalPointNamespace/{PointState,Neutral,BearCaptured,UsecCaptured}.cs Update
Game/Assembly-CSharp/StartData.cs:309 Update
Game/Assembly-CSharp/ParticleLight.cs:37 Update
Game/Assembly-CSharp/TimeQueue.cs:16 Update
Game/Assembly-CSharp/CWInput.cs:16 Update / :71 FixedUpdate
Game/Assembly-CSharp/NetEmulation.cs:22 Update
Game/Assembly-CSharp/ActionCamera.cs:20 Update
Game/Assembly-CSharp/RainController.cs:95 Update
Game/Assembly-CSharp/LevelSettings.cs:125 Update
Game/Assembly-CSharp/Main.cs:658 Update / :663 FixedUpdate / :668 LateUpdate
Game/Assembly-CSharp/TracerSystem.cs:153 LateUpdate / :169 Update
Game/Assembly-CSharp/SunOnGlass.cs:195 Update
Game/Assembly-CSharp/CustomLight.cs:31 FixedUpdate
Game/Assembly-CSharp/CameraFakeDoll.cs:29 Update
Game/Assembly-CSharp/Flicker.cs:127 Update
Game/Assembly-CSharp/ParticleMover.cs:37 Update
Game/Assembly-CSharp/Animations.cs:342 Update
Game/Assembly-CSharp/ResourceCheck.cs:94 Update
Game/Assembly-CSharp/DebugAnimations.cs:23 FixedUpdate
Game/Assembly-CSharp/LightPool.cs:56 Update (static event)
Game/Assembly-CSharp/ClientLeagueSystem.cs:346 Update
Game/Assembly-CSharp/Thermal.cs:562,735 Update
Game/Assembly-CSharp/PlayerInput.cs:15 Update
Game/Assembly-CSharp/Systems.Effects/OpticSight.cs:61 Update
Game/Assembly-CSharp/ParticleLife.cs:81 Update
Game/Assembly-CSharp/NewBillboard.cs:207 LateUpdate
Game/Assembly-CSharp/AutoSound.cs:33 LateUpdate
Game/Assembly-CSharp/TimeScaler.cs:14 Update
Game/Assembly-CSharp/ClientMoveController.cs:214 Update
Game/Assembly-CSharp/cwSprite.cs:50 Update
Game/Assembly-CSharp/InjectionTest.cs:12 Update
Game/Assembly-CSharp/RainFollow.cs:20 Update
Game/Assembly-CSharp/Tracer.cs:27 Update (static event)
Game/Assembly-CSharp/BaseAmmunitions.cs:545 Update
Game/Assembly-CSharp/FreeMove.cs:23 Update
Game/Assembly-CSharp/DecalSystem.cs:236 LateUpdate
Game/Assembly-CSharp/WinterScript.cs:403 Update
Game/Assembly-CSharp/Spectactor3D.cs:77 Update / :133 LateUpdate
Game/Assembly-CSharp/LocalDustParticlesParent.cs:150 Update
Game/Assembly-CSharp/MultiFlare.cs:255 LateUpdate
Game/Assembly-CSharp/TacticalPoint.cs:432 Update
Game/Assembly-CSharp/FlashManager.cs:79 Update (static)
Game/Assembly-CSharp/AddSunToCamera.cs:161 Update
Game/Assembly-CSharp/TreeShake.cs:15 Update
Game/Assembly-CSharp/BinocularHighLighting.cs:208 Update
Game/Assembly-CSharp/ClanSystemGUI/ClanSystemWindow.cs:217 Update
Game/Assembly-CSharp/SceneCameraFollow.cs:6 Update
Game/Assembly-CSharp/FakeDoll.cs:28 Update
Game/Assembly-CSharp/ParticleAnimatorCW.cs:33 Update
Game/Assembly-CSharp/DecalsAndTracersData.cs:241 Update
Game/Assembly-CSharp/PerformanceMeter.cs:75 Update (static)
Game/Assembly-CSharp/Binocular.cs:99 Update
Game/Assembly-CSharp/SnowFlakes.cs:98 Update
Game/Assembly-CSharp/BotNetPlayer.cs:270 Update / :275 LateUpdate
Game/Assembly-CSharp/CameraShake.cs:36 Update
Game/firstpass/SpecularLighting.cs:17 Update
Game/firstpass/PlanarReflection.cs:90 LateUpdate
Game/firstpass/WaterBase.cs:51 Update
Game/firstpass/MeshContainer.cs:19 Update
Port/Runtime/WaitSelfTest.cs:19 Update (test)
Port/Engine/Components.cs:120 Update (LODGroup)
```

Per-frame port drivers / callbacks also scanned: `CWBoot._Process` (`CWBoot.cs:170`),
`FramePhase._Process` (`BehaviourNode.cs:161`), `HostScheduler.Run`/`BeginPass` (`BehaviourNode.cs:107-150`),
`AnimationHost`/`Animation.Tick`/`CatchUp`, `ParticleSystem.TickAll`, `CameraBridge.Sync`,
`ShadowBridge.Sync`, `LightBridge.Sync`, `DepthBridge.Sync`, `ImageEffects.BeginFrame/EndFrame/Run`,
`PhysicsBridge.SyncAll`, `AudioBridge.Sync*`, `UiRoot.Passes/Sort/GuiFrame`, `UiDraw.Begin/End`,
`UiButton.Step`, `UiStyleBox.Step`, `Launcher._Process`, `WeaponReel._Process`, `DevHarness` ticks.

Named `Tick`/`Draw`/`GameGUI` callbacks that are per entity/event rather than MonoBehaviour `Update`:
`BaseWeapon.Tick` (`BaseWeapon.cs:1694`), `BaseAmmunitions.Tick`, `BaseServerGame.UpdateMatch` (virtual,
every server tick), `ServerNetPlayer` update/Serialize, `BotManager.Tick`, `BotBrain.Tick`, `Invoker.Tick`,
`CameraAnimations.CallLateUpdate`, `ParticleSystem.TickAll`, and every `FormView` `Draw`/`GameGUI` pass
(`FormView.cs:107-128`).

## Appendix B — raw IL allocation census (selected methods)

From `ilspycmd -il CWRecomp.dll`, counting `newobj` of class types + `newarr` + `box` inside the method
(so `new Vector3` structs are excluded) and `ToArray`/`ToList`/`Where`/`OrderBy`/`String.Concat` calls:

| Method | new class objs | arrays | boxes | ToArray/ToList/Where/OrderBy | notes |
|---|---:|---:|---:|---|---|
| `CW.UI.UiStyle::.ctor(UiStyle)` | 12 | 0 | 0 | — | 8 state clones + 4 `RectOffset`; +1 for the style itself |
| `CW.UI.UiDraw::StyleBox` | 1 | 0 | 0 | — | one style copy per label/box/button |
| `CW.Port.Camera::get_main` | 3 | 0 | 0 | `OrderBy` 1 | per call |
| `CW.Port.LODGroup::Update` | 2 | 0 | 0 | — | `HashSet` + LINQ `Where`; `UpdateAll` adds `ToArray` |
| `CW.Port.ShadowBridge::UpdateSpotList` | 5 | 0 | 0 | `OrderBy` 2 | called twice/frame |
| `CW.Port.CameraBridge::Sync` | 20 total | 0 | 0 | `OrderBy` 1 | ~9 delegates + `List<Camera>` per frame; the rest are one-time camera/display setup |
| `CW.Port.ParticleSystem::DrawFinish` | 0 | 0 | 0 | `ToArray` 9 | per drawn system |
| `CW.Port.NetView::ReceiveState` | 2 | 0 | 0 | `Where`/`ToArray` | per state packet |
| `CW.Port.PhysicsBridge::OverlapSphere` | 3 | 0 | 0 | `Select`/`Where`/`Distinct`/`ToArray` | per player tick |
| `CW.Port.PhysicsBridge::MoveController` | 1 (+2 in `Inner`) | 0 | 0 | — | plus shape queries/sweeps |
| `CW.Port.UiRoot::Sort` | 2 | 0 | 0 | — | `Dictionary` + comparison delegate |
| `CW.Port.AudioBridge::SyncFilters` | 2 | 0 | 0 | `ToArray` | plus `GetComponent` per filter |
| `GameNet::Poll` | 1 | 0 | 2 | — | delegate/closure per poll + boxes; connection LINQ on join/leave |
| `MatchResultGUI::Draw` | 4 | 0 | 2 | `ToString` 4, `Concat` 3 | per frame while shown |
| `RadarGUI::Draw` | 0 | 0 | 7 | `ToString` 21, `Concat` 4 | HUD, per frame |
| `BannerGUI::Draw` | 1 | 4 | 3 | `ToString` 10, `Concat` 6 | per frame while banner |
| `SettingsGUI::Draw` | 10 (5 Popup, 2 TextEditor, 2 UiContent, UserBinds; mostly click branches) | 4 | 0 | ToString 1, Concat 4 | struct churn dominates; not a primary hotspot |
| `Animation::Tick` | 0 | 0 | 0 | `ToArray` 1 | per Animation |
| `Animation::CatchUp` | 0 | 0 | 0 | `ToArray` 1 | per frame, all Animations |
| `Routine::RunAll` | 1 | 0 | 0 | `ToArray` 1 | twice per frame |
| `UnityRuntime::FrameMid` | 1 | 0 | 0 | `ToArray` 1 | invokes + coroutines |

`GameNet::SendStates` itself allocates 0; the per-view `SendState`/`Serialize` do the work (and
`SendAllStates` uses `s_All.ToArray()`).

## Appendix C — quick counts behind the findings

```
src/Game  114,144 lines / 866 files   79 Update-family defs (73 plain void())   GetComponent 409   LINQ 29   Find* 40
src/Port   31,004 lines / 148 files   12 Update-family defs                   GetComponent  68   LINQ 387  Find* 54
src/Lib    38,705 lines / 210 files   (zip/zlib/JsonFx launcher/request libs; ImageEffects scripts run per frame via ImageEffects.Effects)
shaders      435 files (305 generated) 1,023 hand-written lines; loops at ff_common:17-90,
             deferred:236-290, legacy:123-150, terrain (4 splats)
Camera.main 29 sites; NewBillboard 2, cwSprite 6, Thermal/MultiFlare/Flash/LOD/Terrain/Particles each 1+
```

---

*This is a static reading; no runtime claim here should be treated as measured except where the quoted
number comes from `REWRITE.md`. The next step for any P1 item is a `dotnet-trace`/`Stopwatch` check on the
target machine and an A/B with the suggested change (same build, interleaved runs, as REWRITE.md does).*
