using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Realtime directional-light shadows exactly as the Unity 4 player computes them (decompiled CWClient.exe, see
	/// _reference/unity_player_decomp/README.md; verified against two apitrace captures of the original in a match):
	///   D = min(camera far, QualitySettings.shadowDistance)                                 (FUN_004ba5a0)
	///   fade factor t = 0.4 * clamp01(1 - fieldOfView / 180)                                 (FUN_004b9360)
	///   fade sphere: centre = camera + forward * t*D, radius R = (1-t)*D                     (FUN_004ba2b0)
	///   _LightShadowData = (1 - strength, far / D, 1 / (0.2 D), -(R - 0.2 D) / (0.2 D))      (FUN_004ba490)
	///   stable fit: last cascade far F = s*D, s = (t + sqrt(t^2 + (1-t)^2 L^2 - t^2 L^2)) / L^2,
	///     L = |far frustum corner| / far = sqrt(1 + tan^2(fov/2)(1 + aspect^2))              (FUN_004bd460)
	///   splits = near + ratio * (F - near), ratio {0,1} / {0,1/3,1} / {0,1/15,0.2,7/15,1}    (FUN_004baa30)
	///   cascade sphere = minimal sphere of the slice: c = min((1+k^2)(n+f)/2, f), r^2 = (f-c)^2 + f^2 k^2
	///   shadow camera: light axes; centre snapped with fmod(dot(centre, axis), 2r/res) (FPREM) on right/up;
	///     eye = centre - snaps - forward * 1.1h, ortho +-r, near 0.1h, far 2.2h, h = half the light-space depth of
	///     the shadow casters' bounds; caster bias = Light.shadowBias world units; map size
	///     nextPow2(round(max(pixel w,h) * 3.8)) >> (3 - shadowResolution), clamped [32, 4096]; 2 or 4 cascades share it
	///     (each cascade res = size/2)                                                          (FUN_004bb530, FUN_004be770)
	///   caster pass: cull off, glPolygonOffset(1,1), 16-bit depth, GL_NEAREST (trace)
	/// One Godot SubViewport + orthographic Camera3D per cascade (children of ImageEffects.Screen, so they render first).
	/// The Godot camera sits `Back` units behind Unity's eye so casters in front of Unity's near plane still render
	/// (the caster program clamps them to the near plane, "pancaking"); depth is normalised to Unity's [near, far] in the
	/// shaders (CW_SHADOW_CASTER / cw_dir_shadow in unity_deferred_common.gdshaderinc).
	internal static class ShadowBridge
	{
		internal static Light Light;
		const float Back = 1000f;
		sealed class Cascade { public G.SubViewport vp; public G.Camera3D cam; }
		static readonly List<Cascade> s_Casc = new();
		static readonly G.Basis s_FlipY = CW.Port.UnitySpace.LookFlip;

		internal static Light PickLight()
		{
			if (QualitySettings.shadows == 0) return null;
			// perf (HOTSPOTS H04): the first light with the highest intensity, as the stable OrderByDescending did
			Light best = null;
			foreach (var l in CW.Port.RenderCache.Lights)
				if (l.type == LightType.Directional && l.shadows != LightShadows.None && l.isActiveAndEnabled && l.intensity > 0f
					&& (best == null || Comparer<float>.Default.Compare(l.intensity, best.intensity) > 0)) best = l;
			return best;
		}

		static void Off() { CW.Port.RenderCache.Global("cw_shadow_count", 0); foreach (var c in s_Casc) Mode(c.vp, G.SubViewport.UpdateMode.Disabled); }

		internal static void Sync(G.Node screen, Camera cam)
		{
			Light = PickLight();
			if (cam == null || screen == null) { Off(); return; }
			SyncSpots(screen);   // spot/point maps do not depend on a directional shadow light
			if (Light == null || CW.Dev.DevFlags.NoShadow) { Off(); return; }   // dev: CW_NOSHADOW=1
			var ct = cam.transform; Vector3 camPos = ct.position, fwd = ct.forward;
			float near = cam.nearClipPlane, far = cam.farClipPlane, fov = cam.fieldOfView, aspect = cam.aspect;
			float D = Mathf.Min(far, QualitySettings.shadowDistance);
			if (D <= near) { Off(); return; }
			float t = 0.4f * Mathf.Clamp01(1f - fov / 180f);
			Vector3 fadeC = camPos + fwd * (t * D); float R = (1f - t) * D;
			float strength = Light.shadowStrength;
			float fr = 0.2f * D, fz = 1f / (R - (R - fr)), fw = -(R - fr) * fz;
			float tanY = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), k2 = tanY * tanY * (1f + aspect * aspect), L2 = 1f + k2;
			float F = QualitySettings.shadowProjection == 1 ? (t + Mathf.Sqrt(t * t + (1f - t) * (1f - t) * L2 - t * t * L2)) / L2 * D : D;
			int n = QualitySettings.shadowCascades >= 4 ? 4 : QualitySettings.shadowCascades >= 2 ? 2 : 1;
			float[] ratio = n == 4 ? new[] { 0f, 1f / 15f, 0.2f, 7f / 15f, 1f } : n == 2 ? new[] { 0f, 1f / 3f, 1f } : new[] { 0f, 1f };
			// map size (directional)
			int res0 = Light.m_ShadowResolution >= 0 ? Light.m_ShadowResolution : QualitySettings.shadowResolution;
			int px = Mathf.Max(cam.pixelWidth, cam.pixelHeight);
			int size = NextPow2(Mathf.RoundToInt(px * 3.8f)) >> (3 - Mathf.Clamp(res0, 0, 3));
			size = Mathf.Clamp(size, 32, 4096);
			int res = n == 1 ? size : size / 2;
			CW.Port.RenderCache.Global("cw_shadow_soft", QualitySettings.shadows == 2 ? 1 : 0);   // hard and soft
			CW.Port.RenderCache.Global("cw_shadow_texel", 1f / res);
			// light axes and the casters' light-space depth extent
			var lt = Light.transform; Vector3 lR = lt.right, lU = lt.up, lF = lt.forward;
			float zmin = float.MaxValue, zmax = float.MinValue;
			// Unity's caster set: enabled renderers with castShadows whose layer the light reaches, plus the terrain (Unity
			// renders terrain into the shadow maps through its own caster). All casters count, whether or not the camera sees
			// them; only their world AABB matters for the depth extent.
			void AddCasterBounds(Bounds b)
			{
				for (int i = 0; i < 8; i++)
				{
					var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
					float z = Vector3.Dot(p, lF); zmin = Mathf.Min(zmin, z); zmax = Mathf.Max(zmax, z);
				}
			}
			foreach (var r in CW.Port.RenderCache.Renderers)   // min/max: order-free (REWRITE 2.4: registry instead of a scene scan)
			{
				if (!CW.Port.RenderCache.Live(r)) continue;
				if (!r.castShadows || !r.isVisible || (Light.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
				if (!HasCasterPass(r)) continue;   // Unity: only shaders with a ShadowCaster pass render into the shadow map
				AddCasterBounds(r.bounds);
			}
			foreach (var te in CW.Port.RenderCache.Terrains)
			{
				if (!CW.Port.RenderCache.Live(te)) continue;
				if (te == null || te.terrainData == null || !te.isActiveAndEnabled) continue;
				var sz = te.terrainData.size; var tt = te.transform;
				var centre = tt.TransformPoint(CW.Port.UnitySpace.Point(new Vector3(sz.x * 0.5f, sz.y * 0.5f, sz.z * 0.5f)));   // terrain-local Unity coordinates
				AddCasterBounds(new Bounds(centre, new Vector3(sz.x * tt.lossyScale.x, sz.y * tt.lossyScale.y, sz.z * tt.lossyScale.z)));
			}
			float h = zmax > zmin ? (zmax - zmin) * 0.5f : D;
			while (s_Casc.Count < n)
			{
				var c = new Cascade { vp = new G.SubViewport { Name = "UnityShadowCascade" + s_Casc.Count, World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled } };
				c.cam = new G.Camera3D { Projection = G.Camera3D.ProjectionType.Orthogonal, CullMask = RenderLayers.CascadeBit(s_Casc.Count),
					Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.Color, BackgroundColor = new G.Color(1, 1, 1, 1) } };
				c.vp.AddChild(c.cam); screen.AddChild(c.vp); s_Casc.Add(c);
			}
			for (int i = 0; i < s_Casc.Count; i++)
			{
				var c = s_Casc[i];
				if (i >= n) { if (c.vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) c.vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled; continue; }
				float sn = near + ratio[i] * (F - near), sf = near + ratio[i + 1] * (F - near);
				float cd = Mathf.Min((1f + k2) * (sn + sf) * 0.5f, sf);
				float rad = Mathf.Sqrt((sf - cd) * (sf - cd) + sf * sf * k2);
				Vector3 centre = camPos + fwd * cd;
				float texel = 2f * rad / res;
				float snapX = FMod(Vector3.Dot(centre, lR), texel), snapY = FMod(Vector3.Dot(centre, lU), texel);
				Vector3 eye = centre - lR * snapX - lU * snapY - lF * (1.1f * h);
				float zn = 0.1f * h, zf = 2.2f * h;
				var vsz = new G.Vector2I(res, res);
				if (c.vp.Size != vsz) c.vp.Size = vsz;
				if (c.vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Always) c.vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
				var cxf = new G.Transform3D(new G.Basis(Transform.ToGodot(lt.rotation).Normalized()) * s_FlipY, Transform.ToGodot(eye - lF * Back));
				// written on change (REWRITE 2.4); fov unused by the orthographic projection (Godot's default kept)
				CW.Port.RenderCache.Camera(c.cam, cxf, G.Camera3D.ProjectionType.Orthogonal, 75f, 2f * rad, 0.05f, Back + zf + 1f, RenderLayers.CascadeBit(i));
				if (!c.cam.Current) c.cam.Current = true;
				// receiver: Unity world -> this camera's view space (Godot view * x-mirror)
				var view = cxf.AffineInverse() * new G.Transform3D(G.Basis.FromScale(new G.Vector3(-1, 1, 1)), G.Vector3.Zero);
				CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_shadow_v", i), new G.Projection(view));
				CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_shadow_p", i), new G.Vector4(zn, zf, Back, Light.shadowBias));
				CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_shadow_s", i), new G.Vector4(-centre.x, centre.y, centre.z, rad * rad)   /* Unity-space shaders (REWRITE 4.1b-2) */);
				CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_shadow_map", i), c.vp.GetTexture());
				s_Radius[i] = rad;
			}
			CW.Port.RenderCache.Global("cw_shadow_radius", new G.Vector4(s_Radius[0], s_Radius[1], s_Radius[2], s_Radius[3]));
			CW.Port.RenderCache.Global("cw_shadow_data", new G.Vector4(1f - strength, far / D, fz, fw));
			CW.Port.RenderCache.Global("cw_shadow_fade", new G.Vector4(-fadeC.x, fadeC.y, fadeC.z, 1f)   /* Unity-space shaders (REWRITE 4.1b-2) */);
			CW.Port.RenderCache.Global("cw_shadow_count", n);
			// dev: CW_SHADOWDUMP=<prefix> saves the cascade maps once, 20 s after shadows start
			// dev: --cw-shadowdump <when>:<prefix> saves the cascade maps (DumpPrefix set by the dev harness)
			if (DumpPrefix != null)
			{
				for (int i = 0; i < n; i++) s_Casc[i].vp.GetTexture().GetImage()?.SavePng($"{DumpPrefix}{i}.png");
				CW.Port.Log.Info($"[shadow] dumped {n} cascades h {h}");
				// ground truth for the dump: rays toward the light from the camera and from the surface at the view centre
				var toLight = -lF;
				// only colliders of visible shadow casters count (trigger volumes like 'shadowZone' are game logic, not geometry)
				bool Caster(RaycastHit x) => x.collider != null && !x.collider.isTrigger && x.collider.gameObject.GetComponent<Renderer>() is Renderer rr && rr.enabled && rr.castShadows;
				string Ray(Vector3 from)
				{
					var hs = Physics.RaycastAll(from + toLight * 0.05f, toLight, 2000f).Where(Caster).OrderBy(x => x.distance).ToList();
					var all = Physics.RaycastAll(from + toLight * 0.05f, toLight, 2000f).OrderBy(x => x.distance).Take(3).Select(x => $"{x.collider?.gameObject.name}{(x.collider != null && x.collider.isTrigger ? "(trigger)" : "")}@{x.distance:F1}");
					return (hs.Count > 0 ? $"blocked by caster '{hs[0].collider.gameObject.name}' at {hs[0].distance:F1} m" : "no caster toward the sun") + $" [all hits: {string.Join(", ", all)}]";
				}
				CW.Port.Log.Info($"[shadow] sun ray from camera {camPos}: {Ray(camPos)}");
				var vhits = Physics.RaycastAll(camPos, fwd, 200f).Where(x => x.collider != null && !x.collider.gameObject.name.StartsWith("NPC_")).OrderBy(x => x.distance).ToList();
				if (vhits.Count > 0 && vhits[0] is var vh) CW.Port.Log.Info($"[shadow] sun ray from view centre '{vh.collider?.gameObject.name}' {vh.point}: {Ray(vh.point + vh.normal * 0.02f)}; N.L {Vector3.Dot(vh.normal, toLight):F2}");
				DumpPrefix = null;
			}
			if (CW.CWBoot.DebugMode && (s_LastCam != cam || s_LastF != F))
			{
				s_LastCam = cam; s_LastF = F;
				CW.Port.Log.Info($"[shadow] cam '{cam.name}' fov {fov} aspect {aspect} light '{Light.name}' D {D} t {t} F {F} cascades {n} map {size} (res {res}) h {h} sphere0 {s_Radius[0]} sphere1 {s_Radius[1]}");
			}
		}
		// ---------------------------------------------------------------- spot / point shadows (SHADOWS_DEPTH, SHADOWS_CUBE)
		// Unity renders a depth map per shadow-casting spot/point light. Here up to four spot lights (the brightest) get one
		// perspective face each (camera at the light, fov = spotAngle) and the brightest point light gets six 90-degree faces;
		// every face is packed into one 2x2 (spot) / 3x2 (point) atlas so the shaders need one sampler each. Casters write
		// linear light-space depth / scale (RenderLayers.SpotCasterBit / PointCasterBit), the light pre-pass projects the
		// shaded point into the same space (cw_spot_shadow / cw_point_shadow).
		internal const int MaxSpotShadows = 4;
		const int SpotFaceSize = 1024, PointFaceSize = 512;
		/// REWRITE.md: Forward+/Mobile receivers sample each face map directly (cw_spotmap0..3, cw_pointmap0..5), the same
		/// texels the atlas copied 1:1 (nearest filtering), without the two 2D atlas passes (~1.8 ms GPU per frame).
		/// Compatibility keeps the atlases: its 16 texture units per fragment shader leave no room for 8 more samplers.
		static readonly bool DirectFaces = G.RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
		internal static readonly List<Light> Spots = new();
		internal static Light PointLight;
		sealed class SpotShadow { public G.SubViewport atlas; public G.SubViewport[] face; public G.Camera3D[] cam; public G.TextureRect[] rect; }
		sealed class PointShadow { public G.SubViewport atlas; public G.SubViewport[] face; public G.Camera3D[] cam; public G.TextureRect[] rect; }
		static SpotShadow s_Spot; static PointShadow s_Point;
		static G.ImageTexture s_ShadowDummy;
		static readonly Vector3[] s_FaceEuler = { new(0, 90, 0), new(0, -90, 0), new(-90, 0, 0), new(90, 0, 0), new(0, 0, 0), new(0, 180, 0) };

		// REWRITE 2.4: face cameras and viewports written on change
		static void Mode(G.SubViewport vp, G.SubViewport.UpdateMode m) { if (vp.RenderTargetUpdateMode != m) vp.RenderTargetUpdateMode = m; }
		static void Face(G.Camera3D c, in G.Transform3D xf, float fov, float far)
		{
			if (CW.Port.RenderCache.Changed(c, "xf", xf)) c.GlobalTransform = xf;
			if (CW.Port.RenderCache.Changed(c, "fov", fov)) c.Fov = fov;
			if (CW.Port.RenderCache.Changed(c, "near", 0.05f)) c.Near = 0.05f;
			if (CW.Port.RenderCache.Changed(c, "far", far)) c.Far = far;
			if (!c.Current) c.Current = true;
		}
		static void ShadowDummy()
		{
			if (s_ShadowDummy != null) return;
			s_ShadowDummy = G.ImageTexture.CreateFromImage(G.Image.CreateFromData(1, 1, false, G.Image.Format.Rgb8, new byte[] { 255, 255, 255 }));
			CW.Port.RenderCache.Global("cw_spotmap", s_ShadowDummy);
			CW.Port.RenderCache.Global("cw_pointmap", s_ShadowDummy);
			for (int i = 0; i < MaxSpotShadows; i++) CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_spotmap", i), s_ShadowDummy);
			for (int i = 0; i < 6; i++) CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_pointmap", i), s_ShadowDummy);
			CW.Port.RenderCache.Global("cw_spot_scale", 1f);
			CW.Port.RenderCache.Global("cw_point_scale", 1f);
		}

		static readonly List<Light> s_SpotCand = new();
		static readonly Comparison<Light> s_ByIntensityDesc = (a, b) => Comparer<float>.Default.Compare(b.intensity, a.intensity);
		internal static void UpdateSpotList()
		{
			Spots.Clear(); PointLight = null;
			if (QualitySettings.shadows == 0) return;
			// perf: a light whose range sphere is outside every camera's view frustum lights no visible pixel, so its shadow map
			// is never sampled (Unity culls such lights too); it gets no shadow slot and its map is not rendered
			var cams = Camera.allCameras;
			// perf (HOTSPOTS H04): reused lists and a stable sort instead of LINQ (same selection and order)
			var spots = s_SpotCand; spots.Clear(); Light point = null;
			foreach (var l in CW.Port.RenderCache.Lights)
			{
				if (!(l.shadows != LightShadows.None && l.isActiveAndEnabled && l.intensity > 0f && (l.type == LightType.Directional || InAnyView(cams, l)))) continue;   // perf: one frustum test per light (was lazily run per query)
				if (l.type == LightType.Spot) spots.Add(l);
				else if (l.type == LightType.Point && (point == null || Comparer<float>.Default.Compare(l.intensity, point.intensity) > 0)) point = l;
			}
			if (spots.Count > 1) StableSort.Sort(spots, s_ByIntensityDesc);
			for (int i = 0; i < spots.Count && i < MaxSpotShadows; i++) Spots.Add(spots[i]);
			PointLight = point;
		}
		static readonly HashSet<(int, bool)> s_CullLog = new();
		static bool InAnyView(Camera[] cams, Light l)
		{
			var c = l.transform.GodotPosition; float r = Mathf.Max(l.range, 0f);
			bool vis = false;
			foreach (var cam in cams)
			{
				// Unity: QualitySettings.shadowDistance cuts the shadows of every light type; a light whose range sphere lies
				// wholly beyond it (from the camera) casts no shadow into the visible range
				if ((c - cam.transform.GodotPosition).Length() - r > QualitySettings.shadowDistance) continue;
				if (cam.orthographic || SphereInView(cam, c, r)) { vis = true; break; }
			}
			if (CW.CWBoot.DebugMode && s_CullLog.Add((l.GetInstanceID(), vis)))
				CW.Port.Log.Info($"[shadow-cull] '{l.name}' {l.type} pos {c} range {r} visible {vis}; cams " + string.Join(", ", System.Linq.Enumerable.Select(cams, x => $"{x.name} pos {x.transform.GodotPosition} fov {x.fieldOfView} asp {x.aspect} near {x.nearClipPlane} far {x.farClipPlane} in {SphereInView(x, c, r)}")));
			return vis;
		}
		/// sphere (Godot space) against the camera's perspective frustum, as CameraBridge.Pose places the Godot camera
		static bool SphereInView(Camera cam, G.Vector3 centre, float r)
		{
			var t = cam.transform;
			var v = new G.Transform3D(new G.Basis(t.GodotRotation.Normalized()) * s_FlipY, t.GodotPosition).AffineInverse() * centre;
			float z = -v.Z;   // depth along the view direction
			float near = Mathf.Max(cam.nearClipPlane, 0.001f), far = cam.farClipPlane;
			if (z + r < near || z - r > far) return false;
			float tv = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), th = tv * Mathf.Max(cam.aspect, 1e-4f);
			float nh = Mathf.Sqrt(1f + th * th), nv = Mathf.Sqrt(1f + tv * tv);
			if ((v.X - th * z) / nh > r || (-v.X - th * z) / nh > r) return false;
			if ((v.Y - tv * z) / nv > r || (-v.Y - tv * z) / nv > r) return false;
			return true;
		}
		internal static int SpotSlot(Light l) => l == null ? -1 : Spots.IndexOf(l);
		internal static bool IsPointShadow(Light l) => l != null && l == PointLight;

		static void EnsureSpot(G.Node screen, int n)
		{
			if (s_Spot != null) return;
			s_Spot = new SpotShadow { atlas = new G.SubViewport { Name = "UnitySpotShadowAtlas", Size = new G.Vector2I(2 * SpotFaceSize, 2 * SpotFaceSize), Disable3D = true, RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always,
				World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled, TransparentBg = false } };
			s_Spot.face = new G.SubViewport[MaxSpotShadows]; s_Spot.cam = new G.Camera3D[MaxSpotShadows]; s_Spot.rect = new G.TextureRect[MaxSpotShadows];
			for (int i = 0; i < MaxSpotShadows; i++)
			{
				var vp = new G.SubViewport { Name = "UnitySpotShadow" + i, Size = new G.Vector2I(SpotFaceSize, SpotFaceSize), World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled };
				var cam = new G.Camera3D { Projection = G.Camera3D.ProjectionType.Perspective, CullMask = RenderLayers.SpotCasterBit,
					Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.Color, BackgroundColor = new G.Color(1, 1, 1, 1) } };
				vp.AddChild(cam); if (DirectFaces) screen.AddChild(vp); else s_Spot.atlas.AddChild(vp);
				s_Spot.face[i] = vp; s_Spot.cam[i] = cam;
			}
			if (DirectFaces) { s_Spot.atlas.QueueFree(); s_Spot.atlas = null; return; }
			for (int i = 0; i < MaxSpotShadows; i++)
			{
				var r = new G.TextureRect { Texture = s_Spot.face[i].GetTexture(), MouseFilter = G.Control.MouseFilterEnum.Ignore, StretchMode = G.TextureRect.StretchModeEnum.Scale,
					Position = new G.Vector2((i % 2) * SpotFaceSize, (i / 2) * SpotFaceSize), Size = new G.Vector2(SpotFaceSize, SpotFaceSize) };
				s_Spot.atlas.AddChild(r); s_Spot.rect[i] = r;
			}
			screen.AddChild(s_Spot.atlas);
		}

		static void EnsurePoint(G.Node screen)
		{
			if (s_Point != null) return;
			s_Point = new PointShadow { atlas = new G.SubViewport { Name = "UnityPointShadowAtlas", Size = new G.Vector2I(3 * PointFaceSize, 2 * PointFaceSize), Disable3D = true, RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always,
				World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled, TransparentBg = false } };
			s_Point.face = new G.SubViewport[6]; s_Point.cam = new G.Camera3D[6]; s_Point.rect = new G.TextureRect[6];
			for (int i = 0; i < 6; i++)
			{
				var vp = new G.SubViewport { Name = "UnityPointShadow" + i, Size = new G.Vector2I(PointFaceSize, PointFaceSize), World3D = screen.GetViewport().World3D, Msaa3D = G.Viewport.Msaa.Disabled };
				var cam = new G.Camera3D { Projection = G.Camera3D.ProjectionType.Perspective, CullMask = RenderLayers.PointCasterBit, Fov = 90f,
					Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.Color, BackgroundColor = new G.Color(1, 1, 1, 1) } };
				vp.AddChild(cam); if (DirectFaces) screen.AddChild(vp); else s_Point.atlas.AddChild(vp);
				s_Point.face[i] = vp; s_Point.cam[i] = cam;
			}
			if (DirectFaces) { s_Point.atlas.QueueFree(); s_Point.atlas = null; return; }
			for (int i = 0; i < 6; i++)
			{
				var r = new G.TextureRect { Texture = s_Point.face[i].GetTexture(), MouseFilter = G.Control.MouseFilterEnum.Ignore, StretchMode = G.TextureRect.StretchModeEnum.Scale,
					Position = new G.Vector2((i % 3) * PointFaceSize, (i / 3) * PointFaceSize), Size = new G.Vector2(PointFaceSize, PointFaceSize) };
				s_Point.atlas.AddChild(r); s_Point.rect[i] = r;
			}
			screen.AddChild(s_Point.atlas);
		}

		static void SyncSpots(G.Node screen)
		{
			ShadowDummy();
			float scale = 0f, bias = 0.05f;
			foreach (var l in Spots) { scale = Mathf.Max(scale, l.range); bias = Mathf.Max(bias, l.shadowBias); }
			if (Spots.Count > 0)
			{
				EnsureSpot(screen, Spots.Count);
				for (int i = 0; i < MaxSpotShadows; i++)
				{
					var c = s_Spot.cam[i];
					if (i >= Spots.Count) { Mode(s_Spot.face[i], G.SubViewport.UpdateMode.Disabled); continue; }
					var l = Spots[i]; var lt = l.transform;
					var sxf = new G.Transform3D(new G.Basis(lt.GodotRotation.Normalized()) * s_FlipY, lt.GodotPosition);
					Face(c, sxf, l.spotAngle, Mathf.Max(scale, 1f));
					// rendered at the end of the frame only if it can change (ShadowCache, lossless)
					ShadowCache.Want(s_Spot.face[i], HashCode.Combine(l.GetInstanceID(), sxf, l.spotAngle, scale, bias), sxf.Origin, Mathf.Max(scale, 1f));
				}
				if (DirectFaces) for (int i = 0; i < MaxSpotShadows; i++) CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_spotmap", i), i < Spots.Count ? s_Spot.face[i].GetTexture() : (G.Texture2D)s_ShadowDummy);
				else CW.Port.RenderCache.Global("cw_spotmap", s_Spot.atlas.GetTexture());
				CW.Port.RenderCache.Global("cw_spot_scale", Mathf.Max(scale, 1e-3f));
				CW.Port.RenderCache.Global("cw_spot_bias", bias / Mathf.Max(scale, 1e-3f));
			}

			var pl = PointLight;
			if (pl != null)
			{
				EnsurePoint(screen);
				float ps = Mathf.Max(pl.range, 1e-3f);
				var pt = pl.transform;
				for (int i = 0; i < 6; i++)
				{
					var rot = pt.rotation * Quaternion.Euler(s_FaceEuler[i]);
					var c = s_Point.cam[i];
					var fxf = new G.Transform3D(new G.Basis(Transform.ToGodot(rot).Normalized()) * s_FlipY, Transform.ToGodot(pt.position));
					Face(c, fxf, 90f, ps);
					ShadowCache.Want(s_Point.face[i], HashCode.Combine(pl.GetInstanceID(), fxf, ps, pl.shadowBias), fxf.Origin, ps);
					// Unity-space world -> this face's clip space (undo the bridge's x mirror like the directional cascades)
					var view = fxf.AffineInverse() * new G.Transform3D(G.Basis.FromScale(new G.Vector3(-1, 1, 1)), G.Vector3.Zero);
					CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_point_m", i), c.GetCameraProjection() * new G.Projection(view));
				}
				if (DirectFaces) for (int i = 0; i < 6; i++) CW.Port.RenderCache.Global(CW.Port.RenderCache.Indexed("cw_pointmap", i), s_Point.face[i].GetTexture());
				else CW.Port.RenderCache.Global("cw_pointmap", s_Point.atlas.GetTexture());
				{ var pu = CW.Port.UnitySpace.Point(pt.position); CW.Port.RenderCache.Global("cw_point_pos", new G.Vector3(pu.x, pu.y, pu.z)); }   // shaders see Unity space
				CW.Port.RenderCache.Global("cw_point_scale", ps);
				CW.Port.RenderCache.Global("cw_point_bias", pl.shadowBias / ps);
				CW.Port.RenderCache.Global("cw_point_on", 1);
			}
			else { CW.Port.RenderCache.Global("cw_point_on", 0); if (s_Point != null) foreach (var f in s_Point.face) Mode(f, G.SubViewport.UpdateMode.Disabled); }
			if (CW.CWBoot.DebugMode && (s_LastSpots != Spots.Count || s_LastPoint != (pl != null)))
			{
				s_LastSpots = Spots.Count; s_LastPoint = pl != null;
				CW.Port.Log.Info($"[shadow] spot shadow lights {Spots.Count} (scale {scale}), point shadow '{pl?.name}'");
			}
		}
		static int s_LastSpots = -1; static bool s_LastPoint;
		static readonly float[] s_Radius = new float[4];
		static Camera s_LastCam; static float s_LastF;
		internal static string DumpPrefix;
		/// Unity casts shadows only through a shader's ShadowCaster pass (transparent shaders have none, e.g. the SunOnGlass
		/// sprite): a renderer is a caster when one of its materials' shaders has it. Generated shaders mark the missing pass
		/// with CW_SHADOW_SKIP (their pixels discard in the shadow cameras); other materials count as casters.
		static readonly Dictionary<G.Shader, bool> s_Caster = new();
		static bool HasCasterPass(Renderer r)
		{
			if (r.m_Godot is not G.GeometryInstance3D gi || !G.GodotObject.IsInstanceValid(gi)) return true;
			bool any = false;
			bool Check(G.Material m)
			{
				any = true;
				if (m is not G.ShaderMaterial sm || sm.Shader == null) return true;
				if (!s_Caster.TryGetValue(sm.Shader, out var c)) s_Caster[sm.Shader] = c = !sm.Shader.Code.Contains("CW_SHADOW_SKIP");
				return c;
			}
			if (gi.MaterialOverride != null) return Check(gi.MaterialOverride);
			if (gi is G.MeshInstance3D mi && mi.Mesh != null)
				for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
				{
					var m = mi.GetSurfaceOverrideMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
					if (m != null && Check(m)) return true;
				}
			return !any;
		}
		static int NextPow2(int v) { v--; v |= v >> 1; v |= v >> 2; v |= v >> 4; v |= v >> 8; v |= v >> 16; return v + 1; }
		static float FMod(float a, float b) => b == 0f ? 0f : a - b * (float)Math.Truncate(a / b);   // x87 FPREM: sign of the dividend
	}
}
