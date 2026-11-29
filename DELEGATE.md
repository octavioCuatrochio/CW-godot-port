# DELEGATE.md: tasks for a helper agent

**No delegated tasks are open (2026-11-28).** The tasks below (REWRITE 4.1b-2, branch `native-space`) are done; their open finding
(weapon switch) is in PLAN.md §D. The Godot-space context below is still accurate; file paths: bridges moved from
`src/Port/Engine/` to `src/Port/<area>/` (AGENTS.md "Layout").

Read `AGENTS.md` first; its hard rules apply. This file adds the context and limits for these tasks.

## Context: the game now runs in Godot space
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

## Limits (strict)
- **Do not build while the lead agent runs tests** (they share the DLL). Task 1: write the file, don't build; the lead builds it.
  Tasks 2 and 3: read-only, no build, no edits.
- Never `dotnet build --no-incremental`/`clean`; never run the game, `run_match.sh`, `mp_*.sh`, or Godot.
- Don't edit: `src/Port/Engine/{ShadowBridge,UnityLoader,Vectors,Transform,Components,Assets,PhysicsBridge,Physics,LightBridge,
  ImageEffects,TerrainDetails,SelfTest}.cs`, `src/Port/Space/UnitySpace.cs`, any file under `src/Game/` or `src/Lib/`.
- Invent nothing (AGENTS.md rule 2). No network. Don't commit; leave changes in the working tree and list them in your report.
- Reports go into `_reference/delegate/<task>.md` (create the folder). Brief: file:line, finding, reason, proposed change.

## To-do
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
