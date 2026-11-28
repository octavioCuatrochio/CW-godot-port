# Contract Wars → Godot: what is left to port

The decompiled `Assembly-CSharp` runs unmodified on the Unity shim (`CW_Godot/src/UnityShim/`). "Porting" = implementing
the Unity engine features that game code and data rely on, from original data only (decompile, Unity assets, compiled
shaders, captures of the original). Evidence and history: `PROGRESS.md`. Rules: `AGENTS.md`.

**Markers:** `[ ]` open · `[c]` implemented, **compiles** (`dotnet build` 0 errors), not yet seen running · `[x]` done and
verified in a run (screenshot/log/numbers) · `[~]` partly done · `[?]` verify first: data/usage suggests it may be unused.
Agents work in compile-check-only mode (see AGENTS.md): implement → `dotnet build` → mark `[c]` → log in PROGRESS.md.
Only a verification run (when the user asks for one) turns `[c]` into `[x]`.

Each item: **what** — where the game/data uses it — source of truth. Usage counts come from a grep of `src/Game` + `src/Lib`
and of `data/unity/**/*.json` (2026-11-27).

---

## A. Engine core (shim API gaps)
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

## B. Rendering
### B1. Lights and shadows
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
### B2. Shaders not yet ported (generator `_tools/arb2gd.py` → `shaders/gen`, route in `GeneratedShaders.cs`)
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
### B3. Engine rendering APIs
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
### B4. Asset fidelity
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

## C. Particles and effects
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

## D. Animation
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

## E. Physics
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

## F. Audio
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

## G. GUI (IMGUI)
- [c] **IMGUI window APIs** — closed: `GUI.Window`/`GUILayout.Window` have 0 callers (the game draws its forms itself), so
      `FocusWindow`/`BringWindowToFront/Back`/`UnfocusWindow`/`DragWindow` have nothing to act on (`Form.Show/Hide` call them).
      Also closed: `GUIStyle.DrawCursor`, `GUI.ScrollTo`, `GUILayout.FlexibleSpace`, `GUIUtility.QueryStateObject` — 0 callers.
- [c] `Font.RequestCharactersInTexture` — closed: 0 callers in `src/Game`+`src/Lib` (fonts are drawn by `GUIRoot` through Godot).
- [c] Rating tab: unrecorded rating types (`getrating`, `getSeasonRating`, `getClanRating`) now load as a valid empty table
      from the local data server (recorded responses, where present, are still used), so the tab finishes loading instead of
      showing the error popup.

## H. Networking (legacy Network API on the in-process loopback)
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

## I. Game flow and server data (offline)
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

## J. Verification owed (only when the user asks for runs)
- [ ] A person playing in a window (all tests so far are scripted Xvfb runs).
- [ ] All 25 maps and all downloaded weapons in a match.

---

## Done (verified)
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
