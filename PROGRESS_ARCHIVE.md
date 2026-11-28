# Progress log archive (up to 2026-11-28, before the rewrite was finished)

Moved verbatim from PROGRESS.md on 2026-11-28 (sections 3-6 and the dated log up to NATIVE_PLAN 1.2). Paths like
`src/UnityShim/<Bridge>.cs` refer to files that now live in `src/Port/<area>/` (see AGENTS.md "Layout").

## 3. Unity compatibility layer (`src/UnityShim/`)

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

## 4. Boot flow, as of now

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

### Server data: record/replay of the real web API (`src/Port/WebArchive.cs`)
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

### Offline match = the game's own listen server
- `Peer.CreateServer()` with `IsHost` (non-dedicated) loads the map, `Network.InitializeServer` (shim loopback),
  `OnServerInitialized` spawns `ServerDeathMatchGame` etc., host joins via local `OpenConnectionSecure`.
- The release UI has no entry to it (`ServerGUI.ShowCreateServer` is empty; `CVars.hidden` names the server
  "Developer…", where `ServerLoad` drops non-moderators). Dev switch `--cw-host <frame>:<map>` does what ServerGUI's
  CREATE button does with its defaults. **TODO:** a real menu entry for offline play (to discuss with the user).

### Fixes this session
- RenderTexture assets (class 84) converted/built → `MainGUI.MainInitialize` no longer throws (was: every popup NRE'd).
- `VBuffer.Init` (native anti-cheat DLL loader) disabled — see §2.
- shim `WWW`: handler errors were dropped; `assetBundle` of downloaded bytes identified by content.
- `ObjectCloner`: `Instantiate(Texture2D)` = independent copy.
- `LocalContent` only claims bundles that are installed; others go to the WebArchive.
- The `StandaloneKeepaliveRequest` InvalidCastException is **also in the original client's output_log** — left as is.

### Map rendering (2026-11-26, later) — bay7 renders with its real materials, lightmaps, fog and sky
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

### In-match gameplay (2026-11-26, evening) — spawn, move, shoot work offline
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

### Offline play from the menu, bots, all maps and weapons (2026-11-26, night)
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

### Offline progression: local profile store (2026-11-26, night)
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

### Animations in matches (2026-11-26, night)
- `ObjectCloner`: `Animation.m_States` is a readonly list, which the field copier skips, so every cloned weapon had 0 clips
  (`fire_start`/`fire` not found). Instantiate now copies clips + state settings (Unity semantics).
- Verified headless: firing plays the first-person hands clip (`kac_pdw_cs_fire3`) while the magazine counts down; the weapon
  models now carry their 4 clips. Missing clip names are logged with `--cw-debug` (`[Animation] ... no clip`).
- Audio: shots reach `AudioBridge` (12 Play calls per burst, no unresolved clips); one-shots free themselves when done.
- Dev: `--cw-mouse <when>:<dx>,<dy>`; the dump shows camera euler angles, player Animation states, audio players.

### Player physics fix (2026-11-26, night): players drifted with no input, never grounded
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

### Combat verified offline (2026-11-26, night): kill a bot
- Test bots load: server `idload&user_id=-999` (IDUtil.BotID) is answered with the recorded player profile (test-only; the
  data server's bot profile was never recorded). Bots get a server player, spawn, stand still (developer test bots).
- When a second player joins, the DM round restarts and the local player is a spectator again (press LMB) - game logic.
- Server hit test (`ServerGame.RaycastAll`, lag-compensated hitboxes) hits bots; bullets are blocked by `level_layers`.
- End to end: `[game] Player10139740 killed Player-999 with kac_pdw` (bot brought 5 m in front, aimed, two bursts).
- Dev: `--cw-aim <when>` (view -> nearest live server player in clear sight), `--cw-bring <when>` (a bot 5 m in front),
  `--cw-hittest <when>`; dump shows players' hp/armor, CCT state, server vs client positions, command buttons, input axes.

### Match rendering on CDN maps (2026-11-26, night) — bay5 match: sky, lightmaps, lit characters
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

### Dev switches (CWBoot)
`--cw-debug` (game's d_showerror, first-chance exceptions, mirrors the in-game console as `[game] ...`),
`--cw-shot <frame>:<png>`, `--cw-click <frame>:<x>,<y>` (real mouse events), `--cw-host <frame>:<map>`,
`--cw-dump <frame>` (cameras, Godot camera, mesh/material census, unbound renderers, environment). Unattended run:
`xvfb-run -a -s '-screen 0 1366x768x24' godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768
 --quit-after 12500 -- --cw-click 2300:732,439 --cw-click 4500:698,503 --cw-host 5200:bay7 --cw-click 9600:1003,616`
(Sign In, START, host, READY at 1366×768).

---

## 5. Assets pipeline (done)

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

### Verified facts (from Unity data/code, not guessed)
- Weapon attach: parent to `Arms_Weapons_Bone`, local pos 0, rot Euler(90,0,0) (`ClientAmmunitions.TakeWeapon`).
- Camera: child of `Head_Camera`, local (0,180,0) in Unity → identity in Godot; fov 60; near 0.03.
- First-person hands = add-scene `client_<faction>Hands`; weapon-hands bundles only contribute clips (`AddClip`).
- Lightmapped shading: `color = tex·_Color · lm.rgb·lm.a · 8` (gamma), from the compiled ARB program.
- Mesh names in AssetRipper's two exports are numbered differently (`LOD0` ≠ `LOD0`); always match meshes by content.

---

### 5a. Map shaders and runtime lightmap switching (2026-11-26, evening)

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

### 5b. Main menu pass (2026-11-26, late evening)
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

### 5c. Rendering parity: Deferred Lighting from the original's own data (2026-11-26, night)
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

### 5d. Image-effect pipeline (2026-11-26, late night)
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
- `PLAN.md` = checklist of what is left to port.

### Shuriken particles (haiku agent)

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
  The screenshot does not clearly show any of these sprites, so PLAN.md item 3 stays open.
- The 5 `ERROR: surfaces.size() == MAX_MESH_SURFACES` lines during level load come from the existing `SceneVisuals.LoadMesh`, not from this code.

## 6. Not done yet

The open work list is `PLAN.md` (rewritten 2026-11-27 from this log). Summary as of 2026-11-27:
1. **Game flow:** no match played to the results screen yet (round end, map change, team switch); terminal, interchange,
   old_sawmill, bridge did not start; `<map>_add` levels; server-decided actions (skillRent, reset_skills, roulette,
   customization) unrecorded; bots use the player's profile; no MasterServer equivalent; offline menu entry to agree on.
2. **Rendering:** spot/point and soft shadows, ForwardAdd lights, remaining unported shaders, terrain AddPass,
   DrawMesh/Camera.Render/replacement shaders/MaterialPropertyBlock/keywords, GL immediate mode, BlitMultiTap,
   LensFlare/Projector/Line/TrailRenderer, depth texture in image effects, Unity's stored mips, visual bugs (iron sights).
3. **Particles:** Shuriken mesh mode, collision, sub-emitters, per-camera billboards, approximated formulas; decals unchecked.
4. **Animation/physics/audio/GUI gaps:** see PLAN.md §4-7.
5. **Verification:** a person playing in a window; all maps and weapons in a match.

### Particle shaders (2026-11-27)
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

### Quality levels and soft particles (2026-11-27)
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

### Reference harness: the ORIGINAL client offline in a match (2026-11-27)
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

### First 1:1 comparison with the original (training spectator camera, 2026-11-27)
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

### Realtime directional shadows: what the original does (apitrace, training spectator frame, 2026-11-27)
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

### Realtime directional shadows ported (2026-11-27)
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

### Brightness investigation with the original's own buffers (2026-11-27)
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

### Match end / results screen (2026-11-27, started)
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

### Missing `_add` levels, team maps, full to-do list (2026-11-27)
- **`<map>_add` levels:** the original's own `CWClient_Data/output_log.txt` shows a 404 for `training_add.unity3d` and
  Unity's `Level 'training_add' (-1) couldn't be loaded because it has not been added to the build settings.`, after which
  the game carries on (`PrefabFactory.GetAsyncOperationLoadLevel` wraps the load in try/catch). bay7_add in the original's
  cache is 4 bytes (empty). So this is not a bug. `Levels.cs` now logs Unity's exact text instead of `LoadLevel: unknown level`.
  The same log also shows the keepalive `InvalidCastException` in the original.
- **terminal works:** it "did not start" only because `run_match.sh` never picks a team. After READY!, team maps open
  SELECT YOUR TEAM. Clicking AUTOSELECT (584,550 at 1366x768) → MATCH START, spawn, a bot joins and spawns, no exceptions;
  team HUD (BEAR/USEC, round timer) and first person render (`~/cw_runs/maps/ta95.png` on the battlestation disk).
  interchange, old_sawmill and bridge are probably the same; not re-tested.
- **PLAN.md rewritten as the complete to-do list** for agents: shim stubs cross-checked against their callers in
  `src/Game`/`src/Lib`, component types counted in `data/unity` (e.g. 220 CharacterJoints for ragdolls, 13 terrains with
  detail prototypes, 14 AudioReverbZones that never load because the loader maps class 164 instead of 167, 508 Animators
  to check). New marker `[c]` = compile-checked only.
- **AGENTS.md:** agents now work in compile-check-only mode (incremental `dotnet build`, no full rebuild, no game runs
  unless the user asks).

### This session (2026-11-27): `Application.RegisterLogCallback(Threaded)` implemented + compile-checked (PLAN §A)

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
sudo password). PLAN.md marker flipped to `[c]`. Not yet `[x]`: only a verification run the user requests turns `[c]` into
`[x]` (the in-game console should now show Unity `Debug.Log*`/exception lines).

### Camera matrix/aspect setters (PLAN §B3)

`Camera.aspect`/`projectionMatrix`/`worldToCameraMatrix` setters now store custom values; getters return them when set
else compute from FOV/aspect/near/far or the transform. `ResetAspect`/`ResetProjectionMatrix`/`ResetWorldToCameraMatrix`
clear the custom value. Callers: `CameraListener.ResetAspect()`, `PlanarReflection` (sets both matrices), `WinterScript.aspect=1f`.
`dotnet build`: 0 Error(s). Marker `[c]`.

### Screenshot path: `Texture2D.ReadPixels` + `Application.CaptureScreenshot` (PLAN §A)

`Texture2D.ReadPixels` now reads `RenderTexture.active`'s viewport texture (or the back buffer via ImageEffects.ScreenImage) into m_Image with Unity bottom-left origin, so `Utility.CaptureScreenshot()` (Main screenshot key) → ReadPixels → EncodeToPNG → file works. `Application.CaptureScreenshot(filename)` writes the back-buffer PNG to the path relative to the working dir.
`dotnet build`: 0 Error(s). Markers `[c]`.

### `Texture3D` (PLAN §A)

Replaced the no-op stub in `Assets.cs` with a working implementation: constructor allocates a layer-major flat `Color[]` (width*height*depth), `SetPixels`/`GetPixels` copy that buffer, `depth` returns the depth, `Apply` is a no-op, and `width`/`height` override the base. The only game callers (`LocalDustParticlesParent.Built`/`GetTextures`) are dead code, and no generated shader uses sampler3D, so no ImageTexture3D binding is needed yet.
`dotnet build`: 0 Error(s). Marker `[c]`.

### `Shader`/`Material` keywords (PLAN §A)

`Shader.EnableKeyword`/`DisableKeyword` now toggle a global keyword set; `Material.EnableKeyword`/`DisableKeyword` toggle a per-material set (shaderKeywords backed by a HashSet, copy ctor copies keywords, Changed raised on toggle). Callers: WaterBase, PlanarReflection, Displace. Variant generalisation deferred to water-shader porting (§B2).
`dotnet build`: 0 Error(s). Marker `[c]`.

### Decals: script-built meshes bound to the scene (PLAN §C)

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

### `Camera.layerCullDistances` (PLAN §A)

`CameraListener` writes `graphics.SmallDistance` into two layers of each camera's array (21 `indoor_culling`, 24
`outdoor_culling`); `RenderLayers` now keeps renderers per Unity layer and applies a non-zero distance as Godot's
`GeometryInstance3D.VisibilityRangeEnd` (re-applied only when a camera or a distance changes; new renderers inherit the
current value). Unity measures the renderer's bounds, Godot the instance position — the only difference. 0 keeps Unity's
"far clip plane" meaning. `dotnet build`: 0 Error(s). Marker `[c]`.

### `Caching.IsVersionCached` (PLAN §A)

`LocalContent.IsCached(url, version)` answers from the installed Cache: the bundle file starts with the 4-byte version the
game's own `StandaloneCacher` wrote, and Unity's "version 0 matches any cached copy" rule applies. Bundles only present as
a CDN mirror / converted map / prefab bundle are treated as the cache entry (that is what `WWW.LoadFromCacheOrDownload`
serves here). `Caching.spaceOccupied` = size of the Cache dir. Callers: Downloader (cache debug line), SplashController
(version banner), NetworkSettingsController (already-downloaded byte count). `dotnet build`: 0 Error(s). Marker `[c]`.

### Legacy additive animation layers (PLAN §D)

`Animation.Apply` now separates `AnimationBlendMode.Additive` states: the normal weighted "which layer wins" pass ignores
them, and afterwards each additive state adds its sampled pose relative to its own first frame (`v(t) - v(0)`, rotations as
`inv(q0) * q(t)` slerped by the weight, applied after the blended local rotation). Callers: `AnimationsThird.SetOnceAdditive`
(`Pistol/AsRifle_*_Attack_Shot`, `*_Hit_Body` on layer 1). Evidence for the first-frame reference: in `data/unity/clips`,
`AsRifle_Stand_Hit_Body` frame 0 equals `AsRifle_Stand_Wait` frame 0 for the same bones (so raw addition would double the
pose). `Animation.SyncLayer` closed: 0 callers. `dotnet build`: 0 Error(s). Marker `[c]` — bot recoil not yet seen running.

### `AudioReverbZone` (PLAN §F)

The loader mapped Unity class **164** (that is `AudioReverbFilter`) to `AudioReverbZone`, so the 14 zones in
`station`/`lighthouse`/`carpound`/`interchange` (class **167**) never loaded. `AudioReverbZone` now has Unity 4's fields
(preset, min/max distance, room/roomHF/roomLF, decayTime/decayHFRatio, reflections(+Delay), reverb(+Delay), hf/lfReference,
diffusion, density, roomRolloff) read from the JSON (the serialized values already are the preset's values), `AudioReverbFilter`
takes class 164, and `AudioBridge` keeps the zone list (ComponentHooks) with all players routed through a "Reverb" bus whose
`AudioEffectReverb` follows the strongest zone around the AudioListener (full inside minDistance, linear fade to maxDistance).
Mapping, **approximate** (Godot's reverb is not Unity's): wet = Unity `reverb` dB as a linear gain × zone mix, dry = 1,
predelay = `reverbDelay`, room_size = `decayTime`/4 s, damping = 1 - `decayHFRatio`; room/roomHF/reflections/diffusion/
density/hf/lf reference have no counterpart and are dropped. `dotnet build`: 0 Error(s). Marker `[c]` — not heard in a run.

### Audio rolloff: Linear + Custom (PLAN §F)

273 AudioSources in the data use rolloffMode 0 (Logarithmic, 270), 2 (Custom, 2) and 1 (Linear, 1); only Logarithmic was
modelled before (Godot inverse distance with unit_size = minDistance), and Linear was mapped to "no attenuation" (wrong).
Now Linear (1 at minDistance → 0 at maxDistance) and Custom (`rolloffCustomCurve`, read by the loader with the existing
`Curve()` helper, evaluated at `distance/maxDistance`) are computed in `AudioBridge.SyncRolloff` each frame (these sources get
Godot attenuation disabled so it is not applied twice). Doppler parity still open. `dotnet build`: 0 Error(s). Marker `[~]`.

### `AudioLowPassFilter` (PLAN §F)

The one game caller is `ClientNetPlayer.Contusion` (flashbang): it adds the filter to the camera that carries the
AudioListener and animates `cutoffFrequency` from 1000 Hz up past 22000 Hz, then disables it. Implemented as a single
`AudioEffectLowPassFilter` on the Master bus (its `CutoffHz` = the lowest enabled filter, effect enabled only while one is
enabled, so every source is muffled like Unity's listener filter). `lowpassResonaceQ` has no Godot counterpart; filters on
individual AudioSources are not modelled (no such caller). `dotnet build`: 0 Error(s). Marker `[c]`.

### Shuriken `RenderMode.Mesh` (PLAN §C)

The 4 mesh-mode particle systems (falling leaves: `pPlane1` + `Leafs1`, on `construction` and `old_sawmill2`) were explicitly
skipped by `Draw`. They now bake the renderer's `m_Mesh` (read from the renderer JSON in the loader) per particle: position =
particle position, rotation = the particle's Z rotation (negated in Godot space, the x mirror flips it), scale = particle
size, per-vertex colour = particle colour; surface 0's verts/normals/uvs/indices, non-indexed meshes get a sequential index
buffer. Assumptions to check in a run: rotation axis Z, uniform scaling, surface 0 only, and that the leaf material is
double-sided (the mesh is a plane). `dotnet build`: 0 Error(s). Marker `[c]`.

### `Network.SetSendingEnabled` / `SetReceivingEnabled` (PLAN §H)

Group flags (global per group, and per player+group) stored by `Network` and consulted by `NetworkView.RPC` before the
in-process loopback delivers; defaults are "enabled" like Unity. The loopback delivers each RPC once, so the local player is
both sender and receiver and both flags are checked (Unity checks sending on the sender's connection and receiving on the
receiver's). Callers: `eNetwork.SetSendingEnabled/SetReceivingEnabled` (level-load gating, called from `BaseRpcNetPlayer`).
`RPCMode` targeting and buffered RPCs are still not modelled. `dotnet build`: 0 Error(s). Marker `[c]`.

### Shim stubs implemented + unused ones closed with evidence (PLAN §A/§B/§C/§D/§G)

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

### `SendMessage` options (PLAN §A)

`GameObject.SendMessage/Upwards/BroadcastMessage` ignored the `SendMessageOptions` argument (always silent, `false`). Now the
option is passed through: 4 call sites exist (`Main.OnFocus/OnBlur` with DontRequireReceiver, `CameraAnimation` and
`ActivateTrigger.DoActivateTrigger` with RequireReceiver). `UnityRuntime.SendMessage` counts receivers, calls every
MonoBehaviour on the object (disabled ones included, as Unity does), starts coroutines returned by handlers, and logs
`SendMessage: object <name> doesn't have receiver for message "<method>"` when a RequireReceiver message has none; Upwards and
Broadcast walk ancestors/descendants and log once. The error wording is Unity's documented text — it is not present in the
installed client's binaries, so it could not be matched byte for byte. Inactive objects: still delivered to (docs' plain
reading); the client offers no evidence either way. `dotnet build`: 0 Error(s). Marker `[c]`.

### `Network.CloseConnection` / `NetworkView.SetScope` (PLAN §H)

`CloseConnection` removes the target from `Network.connections` and fires Unity's callbacks: `OnPlayerDisconnected(target)` on
the server, `OnDisconnectedFromServer(Disconnected)` plus `peerType = Disconnected` when the target is the local player.
`SetScope(player, relevancy)` now stores the local player's relevance and `NetworkView.RPC` drops RPCs of a view scoped away
from the local player. Caveat recorded in PLAN: every caller iterates `Network.connections`, which the offline loopback never
populates, so both paths are usually not reached. Closed with reasoning: `SetLevelPrefix`, `RemoveRPCs`/`RemoveRPCsInGroup`/
`DestroyPlayerObjects` (no buffered RPC queue, live-view lookup), ping values (`[c]`). `dotnet build`: 0 Error(s).

### `AudioClip.GetData` / `SetData` (PLAN §F)

`WinterScript.SoundInit` reads the PCM of the snow-step clips and of every surface's walk clips, lerps between them and writes
the result back into the walk clip (`AudioLerper`). Implemented: `GetData` decodes the clip once (Godot has no decode API, so
the samples are mixed out of `AudioStream.InstantiatePlayback()` + `MixAudio(1, 4096)`; an `AudioStreamWav` clip is read from
its `Data`) and caches interleaved floats with the clip's channel count/rate; `samples`/`channels`/`frequency` report the
decoded values. `SetData` writes into that buffer and rebuilds the clip as an `AudioStreamWav` (PCM16) so the next `Play()`
uses the edited samples; `AudioBridge.Play` sets its loop mode. If decoding yields nothing, `GetData` returns false and
`SetData` is a no-op, so the original walk sounds keep playing instead of going silent. `dotnet build`: 0 Error(s). Marker
`[c]` — whether Godot's playback mixing works outside an AudioServer player has to be confirmed by a run (snow map).

### §B2 shader sweep (PLAN §B2)

`_tools/arb2gd.py`'s `shader_sources()` only scanned `AssetRipper_Export/{OriginalShaders,BuiltinShaders}`, `_maps/*` and
`_entities/*`, so the main export's `CWClient_Full/ExportedProject/Assets/Shader/` directory was never read (190 shader files,
2 of them not already covered): `Unlit/Texture` (1 material) and `p0/Unlit/Transparent` (1 material — the console/text shader,
`combine primary, texture alpha * primary alpha`). That root is added and both are generated as fixed-function passes
(`gen_ff`); `index.json` went from 155 to 157 Unity shaders and no other entry changed. Also recorded while checking: the 27
"no generated shader" custom shaders have **no compiled programs** anywhere in the export (their per-map copies are
`DummyShaderTextExporter` placeholders with only a Properties block), so that item is blocked on a re-rip; `Particles/Multiply
(Double)` has 0 materials (closed); terrain details are blocked (no detail layers/prototypes in the terrain JSON).
`dotnet build`: 0 Error(s). Marker `[c]`.

### Shuriken billboards per rendering camera (PLAN §C)

Billboards were always oriented to `Camera.main`, so particles rendered by CW's overlay cameras (hands/weapon/optic layers)
were skewed. `Draw` now asks `CameraFor`: the first active camera without a `targetTexture` whose `cullingMask` contains the
particle system's layer, highest `depth` winning (i.e. the overlay camera when both see the layer), falling back to
`Camera.main`. Limitation: Unity draws a system once per camera and we keep one orientation per system. `dotnet build`:
0 Error(s). Marker `[c]`.

### `Terrain.materialTemplate` (PLAN §A)

`Terrain.materialTemplate` was stored only. `AdditiveReplacer.ReplaceShaders` (one instance, `Snow.prefab`, TerrainMaterial =
`terrain_bump Snow.mat`) sets it at startup, so the snow terrain variant never used its material. The property now raises
`MaterialTemplateChanged` and `SceneVisuals.SetupTerrain` renders the terrain mesh with that material instead of the splat
shaders (re-binding on change and on lightmap changes); `GodotMaterial` is null-renderer-safe for that path. The terrain
heightmap Sobel normals are now a shared helper (`FixTerrainNormals`) applied to both paths, since the exported terrain mesh
has no normals. `dotnet build`: 0 Error(s). Marker `[c]`.

### Shuriken collision module + sub-emitter check (PLAN §C)

2 of the 117 ParticleSystems enable `CollisionModule` (both `type: 1` = World; bounce 0, dampen 0, energyLossOnCollision 1,
particleRadius 0.01, `collidesWith` = everything). `PsConfig` reads the module and `StepSim` sweeps each particle's step as a
sphere against the physics world (`PhysicsBridge.CapsuleCast` with equal endpoints), places it at the contact point + normal ×
radius, applies `reflect(v,n)*(1-energyLoss)*(1-dampen)*(1+bounce)` and kills it below `minKillSpeed`; the tests are limited by
`QualitySettings.particleRaycastBudget` per frame (`s_RaycastsLeft`, reset in `TickAll`). Planes mode is not implemented (all
`plane0..5` references in the data are null). Unity's exact bounce/dampen/energy combination is not documented — this is the
plain physical reading, and with the data's values (0/0/1) the visible result is "particle stops at the surface".
Sub-emitters: 0 systems serialize one → closed. `dotnet build`: 0 Error(s). Markers `[c]`.

### Unused-stub closures: `Graphics.SetRenderTarget`, `Font.RequestCharactersInTexture` (PLAN §B3/§G)

Both have 0 callers in `src/Game`+`src/Lib` (grep) → closed in PLAN. Recorded while checking: `Graphics.DrawMesh` (16 optic
prefabs, `OpticSight`) draws with `OpticCameraMask.mat` whose shader `Hidden/ScreenMask` has no compiled program in the export,
so the scope mask stays blocked on §B2; `Graphics.DrawMeshNow` needs `GL` immediate mode. Marker `[c]`.

### `GL.Clear` / `GL.ClearWithSkybox` (PLAN §B3)

`GL.Clear(clearDepth, clearColor, color)` now clears the *active* render target: every RT in this port is one node of the
Blit chain, so `ImageEffects.ClearActive` consumes a chain node, paints it with a tiny solid-colour spatial shader and assigns
it as the target's texture — a later `Graphics.Blit` from that RenderTexture samples the cleared image (DoF34 clears its
bokeh temp targets this way). `clearDepth` is not modelled (the chain has no depth attachment; only GL immediate-mode draws
would need it) and `backgroundColor` is written as linear-independent RGBA (unshaded). `GL.ClearWithSkybox` stays a no-op with a
comment: the chain already contains the drawn skybox and no map uses SunShafts. `dotnet build`: 0 Error(s). Marker `[c]`.

### `Camera.Render()` (PLAN §B3)

`Camera.Render()` was a no-op; the three callers (`PlanarReflection`, `WinterScript`'s snow-depth pass, `MipmapCheck`) expect
the target RenderTexture to be up to date immediately. `CameraBridge.RenderNow` now creates the camera's SubViewport (the
creation code was factored out of `SyncTargetCameras` into `EnsureTargetViewport`) and keeps it updating, so subsequent Blits
have a real texture. Limitation (documented in PLAN): Godot renders viewports during its frame pass, so the contents are one
frame behind Unity's synchronous render — a caller that Blits the texture in the same call sees the previous frame (the first
call sees it empty). Rendering to the screen out of band stays a no-op. `SetReplacementShader`/`RenderWithShader`/
`ResetReplacementShader` closed: 0 callers. `dotnet build`: 0 Error(s). Marker `[c]`.

### Audio doppler (PLAN §F)

272 of the 273 AudioSources use `DopplerLevel` 1 (Unity's doppler on), one uses 0. `AudioBridge.Ensure`/`OneShot` created 3D
players with `DopplerTracking = Disabled`; they now use Godot's `IdleStep` (node-motion based) when `dopplerLevel > 0` and stay
disabled at 0. Limitation: Godot has no per-source doppler scale, so fractional `dopplerLevel` values are not applied (the game
only uses 0 and 1). `dotnet build`: 0 Error(s). Marker `[c]` — pitch shift not heard in a run.

### Shuriken colour channels + `ParticleEmitter` closure (PLAN §C)

`PsColorRange.Eval` now spells out Unity 4's `minMaxState`: 0 = Color (the value lives in `maxColor`, `minColor` is white and
unused — checked against the packed `rgba` values of 115 systems), 1 = Gradient, 2 = TwoColors, 3 = TwoGradients, 4 =
RandomColor (was falling through to the flat colour, i.e. ignoring the per-particle random). `inheritVelocity` and
`moveWithTransform` turned out to be implemented already; stretched-billboard length and ClampVelocity dampen remain listed as
guesses (their serialized `m_LengthScale`/`m_VelocityScale` values look like misparsed floats, e.g. 127.67). `ParticleEmitter`
closed: 0 legacy emitters in the data, 0 references in the game code (adapters use Shuriken). `dotnet build`: 0 Error(s).
Markers `[c]`.

### Asset unloading (PLAN §A)

`AssetBundle.Unload(bool)` was a no-op. `AssetBundle.Unload(true)` now releases the bundle's own assets (`m_Assets` +
`m_MainAsset`) whose Godot resources no live scene object references: `AssetLifetime.CollectLive()` walks renderers (materials
and every texture in their property block, `MeshFilter`/`SkinnedMeshRenderer` meshes), terrains (TerrainData, splat textures,
`materialTemplate`), AudioSources' clips and the lightmap list; released objects get their Godot resource dropped (mesh arrays
cleared, `Texture.m_Godot`/`Material.m_Godot` nulled, clip stream/PCM freed, `RenderTexture.Release`) and prefab GameObjects are
destroyed. `Resources.UnloadAsset(o)` releases one object. `Resources.UnloadUnusedAssets()` returns a completed AsyncOperation
and logs the live-asset count: Unity's criterion is a managed-heap reachability scan, which a shim cannot do, so nothing else is
freed (documented in PLAN as `[~]`). Called from `Downloader.Unload`/`Loader.Unload` on level change. `dotnet build`:
0 Error(s). Marker `[~]`.

### `Projector` (PLAN §B3)

The loader had no `case Projector`, so all 19 projectors (all orthographic, all using the map's `square_shadow` material with
`Projector/Multiply`) were dead data. Now read (near/far clip, FOV, aspect, orthographic size, `ignoreLayers`, material) and
`SceneVisuals.SetupProjector` draws them: the frustum's 4 corner rays are cast from the near plane along the projector's
forward axis and the quad is fitted to the hits (retried each frame for up to 60 frames because physics is only ready after
the scene loads, then the far plane is used), UVs 0..1 like the projected cookie, the quad's layer = the projector's Unity
layer and the material is the generated `Projector/Multiply` pass (outputs black with the cookie's alpha, so `blend_mix`
darkens the ground like Unity's `Blend DstColor Zero`). Approximations: one flat quad per projector instead of projecting onto
the scene geometry, and `ignoreLayers` doubles as the raycast mask. `dotnet build`: 0 Error(s). Marker `[c]` — not seen in a run.

### §B2 leftovers closed with data checks (PLAN §B2)

`Particles/VertexLit Blended` (0 materials — the particle shaders actually used are `Particles/Alpha Blended Grass Snow`,
`Particles/SuperAdditive`, `Particles/AdditiveSimple`), `Reflect-BumpSpecMask` (no material uses such a shader: every `_Cube`
material is a generated `p0/Reflective/...` variant — including the two spec-mask shaders — or one of the two built-in
`Reflective/...` shaders handled by the legacy cube branch), and Terrain `AddPass` (no terrain has more than 4 splats, so the
first pass covers them). Markers `[c]`.

### `Rigidbody` on Godot physics (PLAN §E)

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

### Joints (PLAN §E)

`CharacterJoint`/`HingeJoint`/`FixedJoint`/`SpringJoint` were empty classes. The loader now reads the joint fields
(`m_ConnectedBody` → Rigidbody, `m_Anchor`, `m_Axis`, `m_EnableCollision`, break force/torque — the latter two are not
modelled) and `CharacterJoint`'s `m_SwingAxis`, `m_LowTwistLimit`/`m_HighTwistLimit`, `m_Swing1Limit`/`m_Swing2Limit` (220
joints in the data). `PhysicsBridge.SyncJoints` (called from `SyncAll`) creates the Godot joint once both rigid bodies exist,
at this joint's anchor with its rotation, and connects `NodeA` = connected body (empty = world), `NodeB` = own body:
`CharacterJoint` → `ConeTwistJoint3D` with `SwingSpan` = the tighter swing limit and `TwistSpan` = high − low (Godot's cone has
one swing axis where Unity has two — approximation), `HingeJoint` → `HingeJoint3D` with limits and motor, `FixedJoint` → a
zero-span `ConeTwistJoint3D`; `SpringJoint` is skipped (no Godot 3D spring joint). `ExcludeNodesFromCollision =
!enableCollision`. `dotnet build`: 0 Error(s). Marker `[c]` — ragdolls (AnimationsThird.Ragdoll) need a run.

### `PhysicMaterial` (PLAN §E)

The assets were loaded (`dynamicFriction`, `staticFriction`, `bounciness`) but never reached the physics world. `PhysicMaterial`
now also reads `frictionCombine`/`bounceCombine` (the 4-value Unity enum), and `PhysicsBridge.ApplyPhysicMaterial` sets a shared
Godot `PhysicsMaterial` (`Friction` = dynamic friction, `Bounce` = bounciness) on every collider's body (static bodies and
rigidbodies). Limits documented in PLAN: Godot has a single friction value (no static/dynamic split) and no per-material combine
rule, so Unity's `Maximum`/`Average`/`Multiply`/`Minimum` modes are left to Godot's own combining. `dotnet build`:
0 Error(s). Marker `[c]`.

### Team maps in the test harness (PLAN §I)

`_tools/run_match.sh` never picked a team, so team maps stopped at the team-select window (the "terminal did not start" report).
It now appends a click on AUTOSELECT when `CW_TEAM=1` or `CW_MAP` is in `CW_TEAMAPS` (default: interchange, old_sawmill, bridge,
interchange_dm, old_sawmill2). Position: `SpectactorGUI.TeamChooseWindow` draws it with `gui.Button(new Vector2(158, 370))` and
the 64 px button texture, so the centre is (190, 402) at the 1366x768 reference (the script's `CW_RES=1024` shift applies).
Checked with `bash -n` and by inspecting the expanded command line; not run (no xyvfb/godot outside the chroot).

### Substance `ProceduralMaterial` (PLAN §B2)

The loader had no mapping for Unity class 185/186, so the two `crackle_paint2_*` materials on map `base` never loaded. Class 185
now loads as a normal `Material` (it has `m_Shader` — builtin `Bumped Specular`, fileID 4 — and the usual saved properties) and
class 186 (`ProceduralTexture`) as an empty `Texture2D` with its texture settings, with a one-time warning. The Substance output
itself is not reconstructable: both exported `ProceduralTexture` assets have an empty `m_BakedData` (width/height 0), and there
is no runtime Substance engine, so the crackle pattern is missing from the material (documented in PLAN). `dotnet build`:
0 Error(s). Marker `[c]`.

### `Animation.playAutomatically` / bay7 crane (PLAN §D)

The bay7 crane (`cran_anim` → `Bone01/Bone02/Bone03/Bone04`) has an `Animation` with one clip (`AnimationClip/Take 001.anim`,
`m_PlayAutomatically: 1`, clip wrapMode Loop) and no game script drives it, so the clip must start by itself. The shim read
`playAutomatically` but never used it. `Animation.TickAll` now calls `Play()` (default clip) once per Animation when
`playAutomatically` is set and nothing is playing. `dotnet build`: 0 Error(s). Marker `[c]` — the crane's motion needs a run.

### Soft shadows (PLAN §B1)

QualitySettings: levels 0-4 are `shadows: 1` (hard only), level 5 is `shadows: 2` (hard and soft), so soft shadows matter only
when the user picks the top quality level. Unity blurs the directional shadow map with `Hidden/Shadow-ScreenBlur` (4
neighbours) and the light pass samples the blurred map; here `cw_dir_shadow` in `unity_deferred_common.gdshaderinc` gained
`cw_shadow_tap()` and, when the new global `cw_shadow_soft` is 1, averages the centre tap with the 4 neighbour taps at
`cw_shadow_texel` (1/map size). `ShadowBridge.Sync` sets both globals from `QualitySettings.shadows == 2` and the cascade
resolution. Same kernel, applied at sampling time instead of in a separate pass (documented in PLAN). `dotnet build`:
0 Error(s). Marker `[c]` — the softer edge needs a run at the top quality level.

### Batch of 20 PLAN items (2026-11-27) — 1: `Camera.hdr`

`Camera.hdr` (16 cameras in the data) is now applied: the camera stack's `Screen` viewport, an hdr camera's `targetTexture`
viewport and the overlay viewports use Godot's HDR viewport (`UseHdr2D`), and the Blit chain keeps HDR while reading an HDR
source or writing a RenderTexture with an HDR format (`ARGBHalf`/`DefaultHDR`/`RFloat`/`RHalf`), dropping to LDR at the first
LDR target — Unity's camera target is ARGBHalf with hdr on. `dotnet build`: 0 Error(s). Marker `[c]`.

### 2: `Time.captureFramerate`

`Time.Advance` now uses `deltaTime = 1 / captureFramerate` when `captureFramerate > 0` (Unity's rule) instead of the real
frame delta; the game sets it to 0, so normal play is unchanged. `dotnet build`: 0 Error(s). Marker `[c]`.

### 3: `GL` immediate mode + `Graphics.DrawMeshNow`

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

### 4: `StaticBatchingUtility.Combine`

Runtime static batching: the meshes of the given objects are combined per material with `Mesh.CombineMeshes` (root-local
space, world transforms applied), one `MeshRenderer` per material is created under the root (material, shadows, lightmap
index/tiling copied) and the originals are disabled. The combined mesh is a script-built mesh, so `SceneVisuals.OnMeshAssigned`
uploads it and binds the renderer. `dotnet build`: 0 Error(s). Marker `[c]`.

### 5: Specular on the LIGHTMAP_OFF path

`unity_legacy.gdshaderinc` now adds the forward specular of the compiled LIGHTMAP_OFF ARBfp programs: built-in
`Normal-BumpSpec` gives `tex.a * pow(max(0,N·H), 128*_Shininess)`; CW's p0 `*Specular` multiplies by `_SpecPower`
(exponent `_SpecPower*_Shininess*128`) and by its fresnel `f*_SpecVals.y+_SpecVals.x`; the highlight is
`_SpecColor * lightColor * spec * 2` (H = normalize(L + V) in tangent space, one term per realtime directional light).
`SceneVisuals` passes `_SpecColor`/`_Shininess`/`_SpecPower` for non-lightmapped `*Specular` materials. `dotnet build`:
0 Error(s). Marker `[c]` — highlight parity needs a run.

### 6: `_CameraDepthNormalsTexture`

`DepthBridge` gained a second pass (only when `Camera.depthTextureMode` has `DepthNormals`) that writes Unity's encoding, from
the compiled `Hidden/Camera-DepthNormalTexture` fragment program: RG = `n.xy/(1+n.z)*0.28126231+0.5` (view-space normal;
Godot exposes no normal buffer, so it is reconstructed from the depth texture's position derivatives, oriented to the camera),
BA = `EncodeFloatRG(-z_eye / far)` (Unity's fragment stores the linear01 depth, not the raw window depth; `_ProjectionParams.w =
1/far`). `ImageEffects.DepthTexFor` picks this texture for any property whose name contains "Normals", the 24-bit depth
otherwise. The effects that ask for it (CustomGlobalFog, SSAOEffect) still have no compiled shader (PLAN §B2), so this is
API completeness. `dotnet build`: 0 Error(s). Marker `[c]`.

### 7: `Shader.maximumLOD` / SubShader LOD

`_tools/arb2gd.py` now records the LOD of the SubShader each generated shader comes from (`lod_of`, written as `"lod"` in
`index.json`; regenerated: 327 shaders, the 3 known blend failures unchanged). `GeneratedShaders.LodExceeded` combines
`Shader.maximumLOD`, `Shader.globalMaximumLOD` and `QualitySettings.maximumLODLevel` (0 = no limit) and `SceneVisuals`
hides a renderer whose only generated SubShader is above the limit. All quality levels are 0 today and the only game caller
(`WaterBase` 201/301/501) targets the water shader, which has no generated program, so nothing changes yet; selecting a
lower-LOD SubShader (none of the shaders in use has one) is not generated. `dotnet build`: 0 Error(s). Marker `[c]`.

### 8: `Camera.renderingPath`

`Camera.actualRenderingPath` resolves `UsePlayerSettings` to `PlayerRenderingPath` (Deferred Lighting, the Player Setting in
PROGRESS §3). From the converted scenes only water helper cameras are explicitly Forward (depth 0, overpass/lake/bridge/add,
plus one Deferred camera in `add`); every camera that draws the visible scene serializes `-1`, so the deferred emulation is
already what the original uses. `dotnet build`: 0 Error(s). Marker `[c]`.

### 9: ForwardAdd pixel lights

`unity_legacy.gdshaderinc` (non-lightmapped objects: weapons, hands, props) now adds every non-directional light of the
shim's light table — point/spot with `_LightTextureB0` attenuation and the spot cookie, culling mask vs the renderer's layer,
`color*intensity*2 * max(0,N.L)` and the same Blinn-Phong highlight as the directional path — limited to
`QualitySettings.pixelLightCount` (`cw_pixel_light_count`, set by `LightBridge`). Light importance ordering is the table's
(not Unity's), documented in PLAN. `dotnet build`: 0 Error(s). Marker `[c]` — muzzle/explosion lighting needs a run.

### 10: per-source `AudioLowPassFilter`

A filter on a GameObject that also has an `AudioSource` now filters only that source: `AudioBridge` creates a bus per source
(`cw_lpN`, sent to Reverb/Master) with one `AudioEffectLowPassFilter`, keeps its cutoff at the minimum of the object's
filters, moves the source's player onto it (also when the filter is added after the player exists) and opens it to 22 kHz when
the filter is removed/disabled. Filters elsewhere (the camera with the AudioListener) keep the Master-bus path.
`dotnet build`: 0 Error(s). Marker `[c]`.

### 11: `Application.runInBackground`

`CWBoot._Process` now returns while the window is unfocused and `Application.runInBackground` is false (Unity stops updating
and rendering then); focus notifications 1004/1005 track the state. `QualitySettings.maxQueuedFrames` stays a stored value
(Godot has no frames-in-flight setting; latency only) and is documented as closed. `dotnet build`: 0 Error(s). Marker `[c]`.

### 12: MSAA and LOD quality settings

`QualitySettings.antiAliasing` (2/4/8) is applied as the MSAA of the camera stack, target-texture and overlay viewports;
`lodBias` multiplies the LODGroup's screen-relative height and `maximumLODLevel` starts the LOD scan at that level (0 = no
limit, so no change with the current quality levels). `dotnet build`: 0 Error(s). Marker `[c]`.

### 13: MasterServer / HttpMasterServer offline

The game's `HttpMasterServer` host-list requests (`?action=gethosts`, `ms/?action=list`) are answered from the local data
server with `{"updated":true,"hosts":[]}` (the version check for the standalone realm needs `updated`), so
`Peer.GamesListLoaded` becomes true instead of the browser waiting for an unreachable master server. Unity's own
`MasterServer` API stays empty (no caller in the game). `dotnet build`: 0 Error(s). Marker `[c]`.

### 14/15: spot and point realtime shadows

`ShadowBridge` now renders Unity's `SHADOWS_DEPTH`/`SHADOWS_CUBE` data: up to four shadow-casting spot lights get one
perspective map each (camera at the light, fov = spotAngle, far = the largest spot range) packed in a 2x2 atlas, and the
brightest shadow-casting point light gets six 90-degree faces packed in a 3x2 atlas, so each family needs one sampler.
Casters carry render bits 12/13 (`RenderLayers`; dynamic Unity layer bits are now 0..11) and write linear light-space
depth / scale 24-bit packed (`CW_SHADOW_CASTER`); transparent shaders discard in those passes. The light pre-pass samples the
spot map in the same light space as the cookie (`cw_spot_shadow`, atlas cell from the light row's new `t3.w` slot) and the
point map through per-face Unity-world->clip matrices (`cw_point_shadow`), with `shadowBias / scale`. Limits: 4 spots, 1 point
light, map sizes 1024/512 (Unity's own resolution rule not modelled). `dotnet build`: 0 Error(s). Markers `[c]` — needs a run
(bay7 spotlights) to judge.

### 16-20: shadow caster set, GL, batching, specular (already logged above)

(The earlier entries 3-5 cover `GL` immediate mode + `DrawMeshNow`, `StaticBatchingUtility.Combine` and the specular path.)
The shadow-caster depth extent now also includes every enabled `castShadows` renderer the light reaches, whether or not the
camera sees it, plus the terrain's world AABB (Unity's collector, FUN_004bd460); the traced 240 vs 294 difference is not
re-measured. `dotnet build`: 0 Error(s). Marker `[c]`.

### Batch 2 of PLAN items (2026-11-27) — 1-5: offline server-decided actions

`WebArchive.LocalDataServer` now answers the write actions that were never recorded: `skillUnlock`/`skillRent`
(`{"result":0,"new_cr","new_sp","new_gp"}` from the live profile, then the profile is stored after the client's next save
tick), `reset_skills`/`reset_skillscr` (clears the client's `skillsInfos[*].Unlocked`/`rentEnd`, answers user_id + currencies,
stores), `premiumWeaponUnlock` (`{"result":0}` → the game's normal CR unlock branch, since the GP rent end/newGP are server
decisions), `spinRoulette` (`{"index":"cr0"}` — the game's own first CR prize slot, `amountCR[0] * level`) and
`adm.php?q=customization/player/main_load` (empty `mod_info`/`weapon_info` with `data:{}`, `load`, `load_suits`,
`rarity_colors` containers of the exact shape the handlers read; the mod storages then hold no entries). `dotnet build`:
0 Error(s). Markers `[c]`.

### 6: the "27 missing" shader programs were in the raw bundles

`arb2gd.py:shader_sources()` now also reads the AssetBundle dumps (`*.bytes` under `_maps/*/glb/Assets`,
`_entities/*/glb/Assets`, `AssetRipper_Export/PrimaryContent_Bundles/Assets`) and prefers a copy with `SubProgram` over the
per-map/per-entity `DummyShaderTextExporter` placeholder. Regenerated: **190 Unity shaders / 388 generated** (was 157), the
24 available of the 27: optics (`Custom/OpticGlass`, `... sm2`, `CW FX/Collimator`, `CW FX/OpticSightW`, `p0/Optic`,
`Hidden/ScreenMask`), map `p0/*` detailed/cutout/fresnel/mask, tree/foliage, `EFT/Glass`, `EFT/BumpedGlass`,
`Terrain/Bumped Specular`, `Nature/Terrain/Bumped Specular` and the `Global Fog/*` object shaders. `Blend Zero Zero` now maps
to `blend_disabled` with a forced zero output (the mask passes). Only `FX/SimpleWater4` (WATER keyword variants only) and
`Nature/Tree Creator Bark` (only Bark Optimized exists) remain. `dotnet build`: 0 Error(s). Marker `[c]`.

### 7: ARB address register (GlobalFog)

The transpiler now handles `ADDRESS A0; ARL A0.x, src;` and relative constant access `c[A0.x + N]`: the address is an int
(`a_A0 = int(floor(src.x))`), `c[A0.x + N]` into a matrix uniform becomes `row(mat, a_A0)` (GlobalFog's
`_FrustumCornersWS` row lookup), otherwise a 4-way `cw_csel`. `Hidden/GlobalFog` and the fog object shaders generate now.
`dotnet build` is unaffected (Python); the generated shaders are not runtime-verified. Marker `[c]`.

### 8: `Graphics.DrawMesh` (world-space) + `SetRenderTarget`

`Graphics.DrawMesh` keeps one `MeshInstance3D` per (mesh, material, camera, submesh), rebuilt from the generated translation
of the material's Unity shader, positioned from the Unity matrix, on the mapped render layer, inside the camera's own
SubViewport when it has a targetTexture, and hidden when the call is not repeated in the current frame. `SetRenderTarget`
sets `RenderTexture.active`. Limitation: the optic scope mask uses a clip-space pass-through vertex program
(`MOV result.position, vertex.position`), which the generator does not write into Godot's `POSITION` — the mask quad is
not placed correctly yet. `dotnet build`: 0 Error(s). Marker `[c]`.

### 9: global shader properties

`Shader.SetGlobal*` values were stored and never read. `GeneratedShaders` now falls back to the global for any property the
material does not set (texture/cube, float, vector, matrix). Used by the game for `_Snow`/`_SnowFalling`, the terrain
`_BumpMap0..3`/`_Tile*`/`_Terrain` and `_WeaponScale`. `dotnet build`: 0 Error(s). Marker `[c]`.

### 10: shaders with ForwardBase but no PrePassBase

These are forward-rendered even in deferred (transparent objects). `arb2gd.py` routes them to `gen_forward`; `Global
Fog/Transparent Diffuse` now generates (the other two fog object shaders already did). `dotnet build`: 0 Error(s). Marker `[c]`.

### 11: `Time.captureFramerate` pacing, `Screen.sleepTimeout`

`captureFramerate` now also sets `Engine.MaxFps` (Unity paces rendering at that rate); `Screen.sleepTimeout` maps
`SleepTimeout.NeverSleep` to Godot's keep-screen-on. `dotnet build`: 0 Error(s). Markers `[c]`.

### 12: terrain detail database — evidence corrected

Some terrains *do* have 1-3 `m_DetailPrototypes` (old_sawmill, training, swamp, evac, lighthouse, interchange, crossroad,
terminal, terminal2, New Terrain*), so the earlier "empty prototypes" note was wrong. Every `m_Patches` entry in the YAML has
denormal float bounds (`2.29e-39`) and empty `layerIndices`/`numberOfObjects`: AssetRipper's YAML export mangles Unity 4's
packed DetailPatch, so the layer/density data a renderer needs is gone. Blocked on an AssetRipper fix/re-rip; documented in
PLAN.

### Batch 3 (40-item goal) — render callbacks, Camera.current

`OnPreCull`, `OnPreRender`, `OnWillRenderObject` and `OnPostRender` were never sent (the player loop had no render callbacks).
`CameraBridge` now calls them for the camera stack: the camera GameObject's scripts get PreCull/PreRender before the camera
setup and PostRender after the stack is submitted; `OnWillRenderObject` goes to every enabled script whose GameObject has an
enabled renderer in the camera's culling mask (list refreshed every 30 frames). `Camera.current` is set only during those
calls (Unity semantics, null elsewhere). `Camera.Render()` also poses the helper camera's target viewport now, so
`PlanarReflection` gets a correctly oriented reflection for the next frame. `dotnet build`: 0 Error(s). Marker `[c]`.

### Batch 3 — water: spatial GLSL path, LODs, keyword variants, GrabPass

The water shader only exists with `!!GLSL` subprograms. `arb2gd.py` gained `gen_glsl_spatial`: uniforms become Godot uniforms
(defaults from the Properties block), engine names map to the include's locals (`u_vpos`, `U_O2W`, `U_MVP`, `U_CAMPOS`,
`U_TIME`, `U_SCALE`, `U_ZBUF`, new `cw_screen_params`), `gl_Position` becomes `POSITION` (Unity clip space, correct for the
opengl3 renderer), `texture2D`/`texture2DProj` become `cw_tex2d`/`texture` (depth and screen textures use their hints, no
uuv flip), and GrabPass `_RefractionTex`/`_GrabTexture` are bound as Godot's screen texture. `gen_water` emits every
SubShader LOD (500/300) x the 8 WATER_REFLECTIVE|SIMPLE / WATER_EDGEBLEND / WATER_VERTEX_DISPLACEMENT variants (16 shaders);
`GeneratedShaders` picks one from `Shader.maximumLOD` (501/301/201 -> 500/300) and the global WATER_* keywords. Regenerated:
404 shaders, 191 Unity shaders, 3 known failures. Not seen running; LOD 200 (ARB-only) is not generated. Marker `[c]`.

### Batch 3 — clip-space vertex programs (scope mask)

The generator now detects a vertex program that writes `result.position` straight from `vertex.position` (screen masks) and
emits `POSITION = a_pos;`, so Godot uses the clip-space position instead of its own MVP. `Hidden/ScreenMask` gets it;
`Graphics.DrawMesh` no longer places a per-camera draw in the world before that camera's target viewport exists (it would
have covered the screen once). The scope mask is expected to render now (not seen running). `dotnet build`: 0 Error(s).
Marker `[c]`.

### Batch 3 — unrecorded rating tables

`getrating`/`getSeasonRating`/`getClanRating` requests with no recorded response are answered locally as
`{"result":0,"data":[]}` (recorded ones still win), so the rating tab finishes instead of showing the data error dialog.
`dotnet build`: 0 Error(s). Marker `[c]`.

### Batch 4 (40-item goal) — light cookies, pause, misc shim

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

### Batch 5 (40-item goal) — loader fields, light types, per-light shadow bias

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

### Last 10 items — water LOD 200, mips tool, detail prototypes, test switches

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

### Verification run 2026-11-27 (bay7, via chroot_run.sh)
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

### Terrain DetailPatch data (tool fix)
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

### Terrain details ported (2026-11-27, compile-checked only)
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

### Session summary 2026-11-27 (verification runs)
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
