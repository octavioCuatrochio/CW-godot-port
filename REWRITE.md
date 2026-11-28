# REWRITE: Unity shim → native Godot (complete)

The rewrite list below is done (2026-11-28). The game code (`src/Game`) still calls the `UnityEngine` API; that API is now a
surface (`src/UnityShim`) over native Godot code (`src/Port`): objects are nodes, scripts run as node callbacks, physics, audio,
animation, UI, network and HTTP are Godot's. The pre-rewrite shim is tag **`shim-checkpoint`** (`de38b39`).
Rules that applied (AGENTS.md / NATIVE_PLAN.md): invent nothing, same numbers and behaviour, regression gate after each item
(build, bay7+bay5 shots vs `_baseline/`, `mp_test.sh`, `mp_fight.sh`), one commit per item.
Markers: `[ ]` open, `[c]` compiles, `[x]` gate passed.

## Status by area (2026-11-28)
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

## Content / loading (NATIVE_PLAN phase 1)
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

## Engine bridges → native nodes (phase 2)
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

## Game code (phase 3)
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

## Math / coordinates (phase 4) — done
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

## Dev harness
- [x] `CWBoot.cs` split (2026-11-28): CWBoot is the game root (frame phases, network node, UI, bridges, quit, run modes
  --cw-scene/--cw-debug/--cw-dedicated/--cw-game-args/--cw-net, env login, console mirror); every test switch, trigger,
  scripted input, shot/dump/selftest/load profile and test aid lives in `Port/Dev/DevHarness.cs`, a child node added only when
  a test switch or CW_NETLOG=1 is given (same per-frame order: TickA, console mirror, TickB, login/dedicated, TickC).
  `SelfTest.cs`/`LoadTiming.cs` stay where they are (called only by the harness); `Bridge.cs` is the shim's component hooks,
  not harness. Gate: bay7 9.80, bay5 4.59, mp_fight, mp_test (the gate now starts rendering at MATCH START+5: at +3 the slow
  first frame raced the scripted join click; with +5 the second click fires a shot, hence bay7's bullet holes).
