# CW → Godot asset migration: notes and instructions

Last updated: 2026-11-26 (skins + animations rebuilt)

## Where things are

| Path | What it is |
|---|---|
| `~/.wine/drive_c/Games/CWClient` | Original game install (Unity 3.5.3 / 4.1.5 era) |
| `~/.wine/drive_c/Games/CWClient/Cache/*.unity3d` | Content bundles (maps, weapons, hands). **Each has a 4-byte prefix before the `UnityWeb` header, so AssetRipper can't read them as-is.** |
| `AssetRipper_Export/CWClient_Full/` | Earlier Unity-project export. Its `Assets/StreamingAssets/*.unity3d` are **clean copies** of the bundles (prefix stripped). |
| `AssetRipper_Export/PrimaryContent/` | New primary-content export of the base game only (10 `.glb`: splash scene and primitives). |
| `AssetRipper_Export/PrimaryContent_Bundles/` | New primary-content export of the 12 bundles: **118 `.glb`**, 1826 png, 220 ogg. This is the main source for Godot. |
| `_tools/AssetRipper/AssetRipper.GUI.Free` | AssetRipper 2.0.0 (Linux x64) |
| `CW_Godot/` | Godot 4.7 project (`project.godot`) |

## Done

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

## Not done yet (Steps 1–3 done and kept for reference; Step 4 is partly done, see below)

### Step 1: Copy the `.glb` models and scenes into Godot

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

### Step 2: Add audio and textures that are only in the bundle export (220 vs 190 ogg)

```sh
find $SRC -name '*.ogg' -exec cp -n {} $DST/audio/ \;
find $SRC -name '*.png' -exec cp -n {} $DST/textures/ \;
```

`-n` skips files that already exist. Watch for different assets that share a filename.

### Step 3: Re-import and check

```sh
cd ~/Desktop/CW/CW_Godot && godot --headless --import . 2>&1 | grep -E 'ERROR|WARNING'
godot -e .   # open the editor, then open assets/scenes/buildplayer-bay7.glb
```

### Step 4: Known gaps to handle by hand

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

## Running AssetRipper again (headless web API)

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

### To export newer bundles from `Cache/` yourself, strip the 4-byte prefix first

```sh
mkdir -p ~/Desktop/CW/_bundles_clean
for f in ~/.wine/drive_c/Games/CWClient/Cache/*.unity3d; do
  tail -c +5 "$f" > ~/Desktop/CW/_bundles_clean/$(basename "$f")
done
```

Check that each output starts with `UnityWeb` (`head -c 8 file`). `bay7_add.unity3d` is only 4 bytes, so it's empty.


## FULL GAME PORT (goal: whole game playable in Godot, offline) — architecture & status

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
