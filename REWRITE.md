# REWRITE.md: the game on 4 cores

How the game client (`CW_Godot/`, not the servers) was reworked to use 4 cores: what runs where, why each change keeps the
game's behaviour exactly, how it was measured and verified, and what is left. Started 2026-12-01.

## Approach

The game is the original Unity 4 code (decompiled), run by the port's engine layer (`src/Port`) on Godot. Unity ran all of
it on one thread, and so did the port: a profile of a bay7 match with 6 bots showed **97 % of all CPU time on the main
thread**, with Godot's 8 worker threads idle.

Rewriting the game logic itself to run concurrently would change its behaviour (Unity's frame order is part of the
game). So the rewrite follows three rules:

1. **Same results, bit for bit.** Work moves to other threads only where it is a pure computation whose inputs are fixed
   by the time it runs; results are written back on the main thread in the original order. Each parallel stage has a
   verify mode that recomputes everything serially and compares the bits.
2. **Measure first, on this machine.** Each stage was chosen from a `perf` profile and kept only if an interleaved A/B
   (1 vs 4 threads, same build) showed a gain.
3. **Less work beats more threads.** On the test machine (below) CPU and GPU share one 15 W budget, so busy cores cost GPU
   clocks. Removing main-thread overhead helps every core count; parallel stages are used only where they pay off.

### Test machine and method

- AMD Ryzen 5 3450U (4 cores / 8 threads, 15 W) with Vega 8 iGPU, Godot 4.7.2 editor binary (.NET), Vulkan (Forward+).
- bay7, host match, 6 bots (`--cw-bots`), real GPU through headless `cage`, user data isolated (`XDG_DATA_HOME`).
- At native resolution the frame is **GPU-bound**: the GPU is ~95 % busy at ~620 MHz of its 1200 MHz (power-limited).
  CPU-side numbers are therefore taken at quarter render scale (`CW_RENDER_SCALE=0.25`, dev switch), where the CPU limits
  the frame.
- The laptop drifts thermally (the same build varied 22–28 ms/frame between runs), so comparisons are **interleaved
  pairs** (1 thread, 4 threads, 1, 4, ...), never runs taken far apart.
- `--cw-debug` prints, every 5 s: `[cw-fps]` (frame time), `[cw-phase]` (main-thread ms per frame phase, and the animation
  stage's defer/eval/write split), `[cw-jobs]` (batch and verify counters), `[cw-churn]` (host-order refetches).

## What runs where now

| Thread | Work |
|---|---|
| Main | Godot's frame; the game's FixedUpdate / Update / LateUpdate / coroutines / events (original order); everything that calls Godot |
| CW Job 1–3 + main | animation pose evaluation, particle vertex building (`Jobs.Run`) |
| Godot workers | Jolt physics and Godot's own threaded work (unchanged) |

Thread count: `--cw-threads N` or `CW_THREADS=N`, **default 4** (main + 3 workers), clamped to the CPU count. `1` runs every
stage on the main thread (the pre-rewrite path, kept for A/B and as a fallback).

## The stages

### 1. Job system (`src/Port/Runtime/Jobs.cs`)

A fixed set of threads (main + 3 workers named `CW Job n`). `Jobs.Run(count, body)` hands items out in chunks by an atomic
counter; the main thread takes part, so a job never waits for a sleeping worker to start, and `Run` returns only when every
item is done. Workers spin briefly, then sleep (no busy-waiting between frames). Item bodies may not call Godot or game code
and may write only what the item owns. `Jobs.InJob` lets shared code skip non-thread-safe caches.

### 2. Animation (`src/Port/Animation/AnimationBlend.cs`, `src/Port/Engine/Animation.cs`)

Unity updated each `Animation` in turn: advance its states (events fire), then blend and write its pose. Now the states
still advance in that order, but the blend+write is deferred to `AnimationBatch`. A flush evaluates all deferred poses on
the job threads and writes them back in deferral order. The result is the serial one because nothing reads a deferred pose
before its write. Every possible reader flushes first:

- game code: animation events, `Animation.Sample`, everything after the animation phase (`CatchUp`, particles);
- a later `Animation` that drives a Transform an earlier deferred one drives (overlap check);
- a later `Animation` whose renderer-culling test reads node poses a deferred one moves;
- a `Once` state's final sample (applied at once, as before).

Made thread-safe on the way:

- Clip sampling no longer uses the curve-side lookup cache (shared between clips); each clip's `TransformCurve` carries its
  own track/key arrays, built with the clip. This is also faster on one thread.
- Bezier keys are frozen when the clip is built (they froze lazily on first use).
- The bezier "last sample" cache packs (time, value) as two floats in one 64-bit word, read and written atomically, so
  threads sampling a shared clip share it (a hit returns the same bits).
- Clips whose curves need Godot's `Curve` (stepped / looping keys) and the `CW_BEZIER_CHECK` mode are evaluated on the main
  thread inside the flush, still in order.

Verified: `CW_JOBS_VERIFY=1` re-evaluates every job-evaluated pose serially and compares bits: **983,808 channels, 0
mismatches** (bay7, 6 bots, 40 s).

### 3. Godot's `Curve.sample` in C# (`src/Port/Engine/AnimationCurve.cs`, `GodotCurve`) — superseded by "Baked clips" below

`AnimationCurve.Evaluate` used a Godot `Curve` (an engine call, built lazily), which can't run on a job thread. It is now
Godot 4.7.2's `Curve::_add_point` / `get_index` / `sample` / `sample_local_nocheck` in C# with the same float steps (including
`d /= 3.0` done in double, and the float `Math::bezier_interpolate`), held in an immutable snapshot keyed on the key array.
Verified: `CW_CURVE_CHECK=1` compares every main-thread sample with the engine: **841,291 samples, 0 not bit-identical**.

### 4. Particles (`src/Port/Particles/ParticleSystem*.cs`)

`TickAll` was step+draw per system. Now it runs three steps:

1. Main thread, original order: step the simulation and prepare the draw (visibility, node, and a snapshot of the camera
   vectors, the emitter's world transform and the particle count).
2. Job threads: build the vertex arrays from the snapshot (the arithmetic is unchanged).
3. Main thread, same order: upload.

Drawing the first *n* particles reproduces the serial frame, because later systems' sub-emitter events only append to
other systems' lists. Verified: `CW_JOBS_VERIFY=1` rebuilds every job-built buffer serially: **1,889,808 vertices, 0
mismatches**.

### 5. Behaviour hosts without per-node script calls (`src/Port/Runtime/BehaviourNode.cs`, `HostScheduler`)

Every Update/LateUpdate behaviour and every Animation had its own Godot node with a C# script, so Godot made one
script call per host per frame. This build's GodotSharp glue is the editor's unoptimised Debug assembly, so each call
walked the generated method-name comparisons in MinOpt code. `StringName` equality alone was ~16 % of the main thread, and
host dispatch cost more than the `Update`/`LateUpdate` work it ran.

Now a host is a plain Godot `Node` with no script, in a group per phase. One driver per phase runs the hosts in Godot's
own process order, with Godot 4.7.2's rules (`SceneTree::_process` / `_process_group`):

- **Order:** priority, then tree order. A group lists its nodes in tree order with the same comparator. Each driver is the
  first node of its priority in tree order. A tree probe (`CW_PROC_PROBE=1`) showed that the only other processing nodes
  at those priorities are `Skeleton3D`s without modifiers (their internal process does nothing) and UI after the world.
- **Snapshot:** taken when the pass starts (CWBoot runs first), so hosts added during the pass wait a frame. It is re-read
  only after `SceneTree.tree_changed`.
- **Removal:** a host that left the tree during the pass is skipped for the rest of it, even if it came back (Godot's
  `nodes_removed_on_group_call`).
- **`can_process`:** the tree is never paused and no `ProcessMode` is set.

Verified: `CW_HOST_CHECK=1` compares each refetched order with a depth-first walk of the whole tree: **20,684 entries,
0 mismatches**. Same game-object count over the run as before the change (43,014).

### 6. Render thread: tried, kept off

Godot can render on its own thread (`--render-thread separate`). Made safe for it:

- texture uploads of Images the port keeps changing are snapshotted (`RenderThread.Snap`);
- `GetImage()` results are copied before being changed in place: on the editor build `GetImage()` returns the server's
  own cached Image.

Measured slower on this machine, though: 31.5 vs 28.3 ms at native resolution, ~29.5 vs ~27.3 ms CPU-bound, and the main
thread's own work grows. Godot still logs about a dozen `_texture_2d_update` empty-image errors in that mode whose source
isn't found. **Off by default**; revisit on a machine with a discrete GPU.

### 7. Optimised GodotSharp for editor-binary runs (`CW_Godot/play.sh`, `CW_Godot/godot_release_api.sh`)

The Godot editor binary always loads `GodotSharp/Api/Debug` next to its own executable (no override), and that build is
compiled without optimisation: every Godot math type (`Vector3`, `Basis`, `Transform3D`, `Quaternion`), every engine call
and every `StringName` runs as MinOpt code. The same Godot package ships the matching `Api/Release` build, which exported
release builds use. `godot_release_api.sh` keeps a copy of the editor binary under `~/.cache/cw-godot/<size>-<mtime>/` whose
`Api/Debug` holds the Release assemblies, and `play.sh` runs that copy (`CW_GODOTSHARP=debug` runs the installed binary).
Same program (same Godot build, same game DLL); same errors in the log.

Measured (old build, interleaved): main-thread game work 14.9–15.1 → 12.1–12.3 ms, frame 21.2–22.1 → 19.8–20.5 ms. Every
phase got faster (begin+fixed 2.4 → 1.8, animation 5.8 → 5.0, end 2.8 → 2.1 ms). From here on all measurements use it.

### 8. Less main-thread work (same results)

From a fresh profile (main thread):

- **Input** (`src/Port/Input/NativeInput.cs`, `GameInput.cs`): Godot's `Input` calls take a `StringName`; the port passed C#
  strings, so every key query of every player's `CWInput.Update` allocated one and registered it with Godot's disposables
  tracker (2.8 % of the main thread). Actions are now held as `StringName`s; InputManager axes are found by name in a
  dictionary (the first axis of that name, as the linear search found).
- **Anti-cheat stack walks** (`BaseNetPlayer.IsAlive` / `Health` / `Nick`, `PlayerInfo.Health`,
  `EntityNetPlayer.IsClientPlayer`): each call ran `Assembly.GetCallingAssembly()` (a native stack walk, 2.2 %) to screenshot
  callers from other assemblies. In the port the game and engine are one assembly, so the check never fired; removed, with
  a comment at each site.
- **`GameObject.transform`** (`src/Port/Engine/Objects.cs`): held in a field instead of `(Transform)m_Components[0]` (only
  the constructor adds the Transform, always first; after its removal on destroy the getter falls back to the list as
  before). Used everywhere; `PhysicsBridge.SyncAll` spent 1.4 % in it.
- **Particle upload** (`src/Port/Particles/PsRuntime.cs`): one reused surface `Array` (same contents each call, unused slots
  nil) instead of a new Godot `Array` per system per frame.
- **Node pose writes** (`src/Port/Engine/Transform.cs`, `WriteNode`): only the components that differ from this
  Transform's last write to its node (each `Node3D` setter changes only its own part, and nothing else writes these nodes;
  the first write after a (re)bind sets all three). Animated bones usually change rotation only.

- **Animation flush scheduling** (`AnimationBatch.Flush`, `Jobs.Run(chunk:)`): the parallel flush hands out the heaviest
  poses first (by active curve count), one at a time, instead of chunks of ~5 in deferral order. Only which thread
  evaluates a pose changes; write-back stays in deferral order. Interleaved A/B: animation phase 5.0–5.6 → 4.5–4.6 ms,
  parallel eval wall time 3.3 → 2.4 ms (same CPU total). `CW_JOBS_VERIFY=1`: 1,053,954 channels, 0 mismatches.

Measured (Release GodotSharp, interleaved, before/after DLL swapped between runs; node pose writes not yet included):
main-thread game work 12.1–13.5 → 11.6–12.1 ms; Update 0.55–0.63 → 0.26–0.28, late 1.33–1.47 → 1.14–1.27, end
2.07–2.56 → 1.80–1.84 ms.

## Results (bay7, 6 bots, CPU-bound, interleaved pairs)

| | before (1 thread, pre-rewrite) | now, 1 thread | now, 4 threads |
|---|---|---|---|
| main-thread game work / frame | 21.4 ms | 15.3–18.0 ms | 15.8–17.1 ms |
| Update | 1.6 ms | 0.7 ms | 0.7 ms |
| LateUpdate | 4.2 ms | 1.5–1.9 ms | 1.9–2.0 ms |
| animation | 7.3 ms | 6.4–7.3 ms | 6.1 ms |
| particles | 2.1 ms | 1.3–1.8 ms | 1.5–1.8 ms |
| share of CPU on the main thread | 97 % | | 80 % (job threads ~17 %) |

With stages 7–8 (4 threads, Release GodotSharp): main-thread game work 11.6–12.1 ms (Update 0.27, late 1.2, animation
5.0–5.3, particles 1.2–1.4, end 1.8 ms). With the partial node writes too, at the default 1280x672 (not CPU-bound
scale): 10.3–10.7 ms of game work, 21.1–21.4 ms per frame.

Where the rest goes now: ~60 % of the main thread is Godot's own frame (no symbols for this build). On the GPU the
shadow passes are about half the frame at 1280x672: 4 spot faces 1.7–2.0 ms each, 6 point faces 0.6–0.8 each (screen:
4.9 ms).

### 9. Shadow maps without atlas passes (`ShadowBridge.DirectFaces`, `unity_deferred_common.gdshaderinc`)

The 4 spot and 6 point shadow faces were copied into two atlas textures by two 2D viewports every frame (1.3 + 0.5 ms
GPU), only so receivers needed 2 samplers. On Forward+/Mobile the receivers now sample each face texture directly
(`cw_spotmap0..3`, `cw_pointmap0..5`; nearest filtering, no mipmaps, so the same texels the 1:1 copy held), the faces render
straight under the screen viewport, and the atlas viewports are not created. The Compatibility renderer keeps the atlases
(16 texture units per fragment shader). Only difference: a sample exactly on a face's right/bottom edge (uv = 1) read the
neighbouring face's first texel in the atlas and now reads its own clamped last texel. Same-moment screenshots
(atlas vs direct, bay7): world pixels identical (differences only on the swaying weapon and a swinging wire). bay7 + 6 bots
at 1280x672: 21.1–21.4 → 19.3–21.9 ms per frame.

## Found on the way (not changed)

- Stretched-billboard particles: in the port's `Draw`, the `side` normalisation was inside a comment, so it never ran (Unity
  normalises it). Fixed separately (see "Visual fixes" below); the jobs stage still matches its serial path bit for bit.
- `script type not found: Sample` warning at match load (pre-existing).

## Visual fixes found while checking the muzzle flash

The first-person muzzle flash (`mzf_*` pool prefabs: the game's `NewBillboard` quads on layer `hands_render`, drawn by
the depth-only `Weapon Camera` overlay) showed only its light and smoke; the fire quad itself never appeared.

- **Soft particles were invisible on Vulkan** (`shaders/unity_deferred_common.gdshaderinc`, `UNITY_ZBUFFER_PARAMS`). The
  generated `SOFTPARTICLES_ON` programs decode `_CameraDepthTexture` with Unity's `_ZBufferParams`, which the port derived
  for GL depth. Forward+/Mobile use reverse Z ([0,1], 1 = near), so every scene depth decoded as <= 0 and the soft fade
  (`saturate(_InvFade * (sceneZ - partZ))`) was 0 everywhere: every soft-particle material was drawn fully transparent
  (muzzle fire `Particles/Additive`, alpha-blended smoke and dust, ...). Now Unity's own reversed-Z definition
  `(f/n - 1, 1, x/f, 1/f)` on Forward+/Mobile, the GL one on Compatibility. `tests/depth_check.gd` (previously run on
  Compatibility only) now passes on both: eye depth 7.21 / 8.52 / 10.08 / 12.33 / 16.7 measured 7.2 / 8.48 / 10.08 / 12.32 /
  16.64 on Vulkan (it also undoes Forward+'s sRGB output encoding before reading the result).
- **The image-effect depth copies** (`src/Port/Render/DepthBridge.cs`) stored Vulkan's raw reverse-Z depth for blit
  shaders that decode GL depth with GL `_ZBufferParams`; now `1 - d` (GL window depth for the same near/far), and the
  depth-normals view-position reconstruction uses Vulkan's NDC depth (`d`, not `2d - 1`).
- **Stretched billboards** (`src/Port/Particles/ParticleSystem.Draw.cs`): the side vector is normalised as in Unity (bullet
  tracers `Tracer Fire Side`).

Checked by firing on training (`--cw-key ...:MouseLeft`, `--cw-burst`): the flame quad now shows at the muzzle for its
55 ms (2x2 flipbook frame, `_TintColor` 0.5), then the smoke puff.

## Baked clips (2026-12-01, replaces the Godot bezier tracks and `GodotCurve`)

The animation profile showed curve sampling as the cost (one Godot-style bezier search per curve component per state).
User requirement: portable C#, the fastest design, within 1 % of Unity.

- `AnimationCurve.Evaluate` is Unity's Hermite (the frozen `MathRef` formula, binary-searched segment): selftest "math"
  0 difference. `AnimationCurve.Slopes` gives the slope before/after a time (a key within `snap` counts as at it).
- `ClipBake` (`src/Port/Animation/ClipBake.cs`), built per clip on first use (main thread): constant components kept as
  values; the others as frame-major rows at the clip's sample rate, each row = [values][out slope·h][in slope·h], padded to
  `Vector<float>.Count`. Sampling = Unity's Hermite basis between two contiguous rows with `System.Numerics.Vector`. Keys
  sit on the frame grid (a few µs off: slopes snap to the key), so this reproduces Unity's segments. A tolerance check at
  bake (3 points per interval, error ≤ 1 % of the component's range, range floor 0.01) doubles the rate up to 8x if needed;
  in a bay7 match no clip needed it (worst 0.05 %). First try was linear rows: 155 of 190 clips hit 8x and still failed
  on sharp end tangents.
- `AnimationState.SampleBuffer` holds the clip sampled at the state's time (and at 0 for additive); `AnimationRig` reads
  the components through `ClipBake.Slot`. `AnimationRig.Prepare` (main thread) bakes and resolves Transforms.
- Removed: `BezierKeys`, the clips' Godot `Animation` resources, `GodotCurve`, `CW_BEZIER_CHECK`, `CW_CURVE_CHECK`.

Verified (bay7, 6 bots): selftest "animation" 186 clips vs the exact curves max 0.104 %, mean 0.0001 % of range;
"animation blend" vs the frozen Unity-API blend max 1.5e-7; `CW_JOBS_VERIFY=1` 5.97 M channels, structure identical,
max 0.079° (float acos noise) / 0.000 mm. Memory ~28 MB for the ~200 clips a match uses.

Gain (same setup, `efa7825` vs baked, rendering off): animation job CPU 3.43 → 1.36 ms/frame (−60 %), evaluate wall
1.18 → 0.49 ms, main-thread animation phase 2.81 → 1.88 ms, main-thread total 6.70 → 5.57 ms (−17 %). The largest
animation piece is now the write-back (0.85 ms).

## Dev switches added

| Switch | What |
|---|---|
| `--cw-threads N`, `CW_THREADS` | job threads (default 4; 1 = serial) |
| `CW_JOBS_VERIFY=1` | recompute every parallel result serially and compare (`[cw-jobs]` line; animation poses: worst error vs the exact curves) |
| `CW_HOST_CHECK=1` | compare host order with a tree walk (`[cw-churn]` line) |
| `CW_PROC_PROBE=1` (+ `CW_PROC_PROBE_OUT`) | list every processing node by class / priority |
| `CW_RENDER_SCALE=x` | 3D render scale of the game view (CPU-bound measurements) |
| `CW_GODOTSHARP=debug` | `play.sh`: run the installed editor binary with its unoptimised GodotSharp |
| `--cw-burst <when>:<frames>:<dir>` | screenshots of N consecutive frames (kept in memory, written after) |
| `--cw-key <when>:MouseLeft+<s>` | hold a mouse button (also `MouseRight`) |

## Next

See the end of this file's log for what is in progress.

## Log

- 2026-12-01: stages 1–5 done and verified as above; render thread tried (stage 6), kept off.
- 2026-12-01: stage 7 (Release GodotSharp) and stage 8 (input StringNames, anti-cheat stack walks, cached transform,
  particle Array reuse, partial node writes). Godot's own frame (the other ~half of the main thread) can't be attributed:
  the package's binary is stripped and debuginfod has no symbols for it.
- 2026-12-01: muzzle flash: soft particles fixed on Vulkan (reverse-Z `_ZBufferParams`), image-effect depth copies,
  stretched-billboard side normalised ("Visual fixes"). The original client could not be brought into a match in the
  sandbox this time (stuck at 100 % loading twice), so there is no side-by-side capture of the original firing yet.
- 2026-12-01: match server on 4 cores (details in BOTS.md "Server on 4 cores"): optimised GodotSharp in `run.sh`, the
  original's 20 fps dedicated cap (the port had dropped it), render-only work skipped headless (`Display.Headless`), bot
  paths on their own thread, navmesh closest point in C#, bot sight rays on the job threads, workstation GC for the server
  (server GC paused it 0.8–2 s per young collection on the ~2 GB heap). The client still uses server GC (`play.sh`); it
  was measured over 45 s runs only, so long sessions should be checked for the same pauses.
- 2026-12-01: stage 9 (shadow faces sampled directly, no atlas passes on Forward+/Mobile); animation flush largest-first.
  Note for measuring: this laptop sometimes drops into a slower state for minutes (bay7 frames ~30–37 ms instead of
  ~20, screen GPU 15 ms instead of 5, on AC, performance profile, idle otherwise); only interleaved pairs are comparable.
