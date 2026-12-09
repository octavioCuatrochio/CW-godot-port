using CW.Port;
using CW.UI;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Unity cameras -> one Godot Camera3D (first step of the render bridge).
	/// Unity draws enabled cameras in ascending `depth`; a camera with clear flags Skybox/SolidColor wipes everything drawn
	/// before it, so the visible world is the one of the highest-depth *clearing* camera. Depth-only cameras (the
	/// first-person hands overlay) draw on top of it; they are not composited yet.
	/// Pose: the Transform's Godot-space world TRS (REWRITE 4.1b); Unity cameras look +Z, Godot cameras −Z -> UnitySpace.LookFlip.
	/// Unity fieldOfView is vertical, like Godot's default KEEP_HEIGHT.
	internal static class CameraBridge
	{
		static G.Camera3D s_Cam;
		static readonly G.Basis s_FlipY = CW.Port.UnitySpace.LookFlip;
		// depth-only cameras drawn after the base camera (Unity order = ascending depth): one transparent SubViewport each,
		// sharing the main World3D, shown over the 3D view and under the IMGUI layer (CanvasLayer 100)
		sealed class Overlay { public G.SubViewport vp; public G.Camera3D cam; public G.TextureRect rect; }
		static readonly List<Overlay> s_Overlays = new();
		static G.CanvasLayer s_OverlayLayer;

		static void Pose(G.Camera3D gc, Camera cam)
		{
			var t = cam.transform;
			// Godot-space transform, no conversion; written only when something changed (REWRITE 2.4)
			CW.Port.RenderCache.Camera(gc, new G.Transform3D(new G.Basis(t.GodotRotation.Normalized()) * s_FlipY, t.GodotPosition),
				cam.orthographic ? G.Camera3D.ProjectionType.Orthogonal : G.Camera3D.ProjectionType.Perspective,
				cam.fieldOfView, cam.orthographicSize * 2f, Mathf.Max(cam.nearClipPlane, 0.001f), cam.farClipPlane, RenderLayers.Mask(cam.cullingMask));
		}

		// realtime directional lights -> shader globals (the two brightest, like Unity's per-pixel forward lights) + Godot
		// DirectionalLight3D for the not-yet-ported fallback materials
		static readonly List<G.DirectionalLight3D> s_Dir = new();
		static readonly List<Light> s_Dirs = new();
		static float DirKey(Light l) => l.intensity * (l.color.r + l.color.g + l.color.b);
		static readonly System.Comparison<Light> s_DirOrder = (a, b) => Comparer<float>.Default.Compare(DirKey(b), DirKey(a));   // descending
		static readonly List<Camera> s_TargetCams = new(), s_ScreenCams = new(); static readonly HashSet<RenderTexture> s_Live = new();
		static readonly System.Comparison<Camera> s_CamOrder = (a, b) => { int c = Comparer<float>.Default.Compare(a.depth, b.depth); return c != 0 ? c : a.m_EnableSeq.CompareTo(b.m_EnableSeq); };
		/// allCameras (active) with or without a target texture, by depth then enable order (as OrderBy(depth).ThenBy(seq))
		static List<Camera> CamerasSorted(bool withTarget)
		{
			var l = withTarget ? s_TargetCams : s_ScreenCams; l.Clear();
			foreach (var c in Camera.AllList) if (Camera.IsActiveCamera(c) && (c.targetTexture != null) == withTarget) l.Add(c);
			StableSort.Sort(l, s_CamOrder);
			return l;
		}
		static readonly string[,] s_LightNames = { { "cw_light0_dir", "cw_light0_col" }, { "cw_light1_dir", "cw_light1_col" } };
		static void SyncLights(G.Node host)
		{
			// perf (HOTSPOTS H04): the LINQ Where/OrderByDescending/Take(2) as a reused list and a stable sort (same order)
			var dirs = s_Dirs; dirs.Clear();
			foreach (var l in CW.Port.RenderCache.Lights) if (l.type == LightType.Directional && l.isActiveAndEnabled && l.intensity > 0f) dirs.Add(l);
			if (dirs.Count > 1) StableSort.Sort(dirs, s_DirOrder);
			for (int i = 0; i < 2; i++)
			{
				string n = i == 0 ? "cw_light0" : "cw_light1";
				string nDir = s_LightNames[i, 0], nCol = s_LightNames[i, 1];   // HOTSPOTS H31: no per-frame concatenation
				if (i < dirs.Count)
				{
					var l = dirs[i];
					var towards = -(l.transform.GodotRotation.Normalized() * new G.Vector3(0, 0, 1)).Normalized();   // Unity +Z forward is +Z in Godot space too
					CW.Port.RenderCache.Global(nDir, new G.Vector4(towards.X, towards.Y, towards.Z, 1f));
					CW.Port.RenderCache.Global(nCol, new G.Vector4(l.color.r * l.intensity, l.color.g * l.intensity, l.color.b * l.intensity, 1f));
					if (i >= s_Dir.Count) { var d = new G.DirectionalLight3D { Name = "UnityDirLight" + i }; host.AddChild(d); s_Dir.Add(d); }
					var dl = s_Dir[i]; var col = new G.Color(l.color.r, l.color.g, l.color.b).SrgbToLinear(); float energy = l.intensity * 2f;
					var xf = new G.Transform3D(G.Basis.LookingAt(-towards, Mathf.Abs(towards.Y) > 0.99f ? G.Vector3.Forward : G.Vector3.Up), G.Vector3.Zero);
					if (CW.Port.RenderCache.Changed(dl, "visible", true)) dl.Visible = true;
					if (CW.Port.RenderCache.Changed(dl, "color", col)) dl.LightColor = col;
					if (CW.Port.RenderCache.Changed(dl, "energy", energy)) dl.LightEnergy = energy;
					if (CW.Port.RenderCache.Changed(dl, "xf", xf)) dl.GlobalTransform = xf;
				}
				else
				{
					CW.Port.RenderCache.Global(nDir, G.Vector4.Zero);
					if (i < s_Dir.Count && CW.Port.RenderCache.Changed(s_Dir[i], "visible", false)) s_Dir[i].Visible = false;
				}
			}
		}
		// cameras with a targetTexture (e.g. the camo screen's characterViewer -> MainGUI.CharacterViewer): each RenderTexture
		// gets a SubViewport of its size sharing the main World3D; its ViewportTexture is the texture the GUI draws.
		// Clear flags: Depth/Nothing = transparent, SolidColor = backgroundColor, Skybox = the world environment's background.
		static readonly HashSet<RenderTexture> s_LiveTargets = new();
		static G.Node s_Host;
		static void EnsureTargetViewport(Camera c, G.Node host)
		{
			var rt = c.targetTexture;
			if (rt == null) return;
			if (rt.m_Viewport != null && G.GodotObject.IsInstanceValid(rt.m_Viewport)) return;
			rt.m_Viewport = new G.SubViewport { Name = "UnityRT_" + rt.name, World3D = host.GetViewport().World3D };
			rt.m_Viewport.AddChild(new G.Camera3D { Name = "Cam" });
			host.AddChild(rt.m_Viewport);
			rt.m_Godot = rt.m_Viewport.GetTexture();
			GeneratedShaders.OnRenderTextureReady(rt);   // materials built before this camera's first render (the scope lens)
		}
		/// Camera.Render(): Unity renders into targetTexture right away. Godot renders viewports in its own frame pass, so this
		/// creates/refreshes the camera's viewport (and keeps it updating) and the contents are one frame behind Unity's
		/// synchronous render — enough for PlanarReflection-style per-frame uses; callers that Blit the texture in the same call
		/// (WinterScript's snow map) see the previously rendered contents.
		internal static void RenderNow(Camera c)
		{
			if (c == null || c.targetTexture == null) return;   // rendering the screen out of band: the frame does it
			var host = s_Host ?? UnityRuntime.WorldRoot;
			if (host == null) return;
			EnsureTargetViewport(c, host);
			if (c.targetTexture.m_Viewport != null && G.GodotObject.IsInstanceValid(c.targetTexture.m_Viewport))
			{
				var vp = c.targetTexture.m_Viewport;
				// Unity's Camera.Render() draws once. Always here left a one-shot caller's viewport (WinterScript's snow-depth
				// camera: 2048x2048, destroyed the same frame) re-rendering the whole scene every frame (55 ms GPU); a caller that
				// renders every frame re-arms it with each call, and a live enabled camera is kept Always by the sync below.
				if (vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Always) vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Once;
				if (vp.GetNodeOrNull<G.Camera3D>("Cam") is G.Camera3D gc)
				{
					// pose it now so the next viewport render matches Unity's synchronous Camera.Render (one frame behind)
					vp.Size = new G.Vector2I(System.Math.Max(1, c.targetTexture.width), System.Math.Max(1, c.targetTexture.height));
					bool transparent = c.clearFlags == CameraClearFlags.Depth || c.clearFlags == CameraClearFlags.Nothing;
					vp.TransparentBg = transparent;
					var env = gc.Environment ??= new G.Environment();
					env.BackgroundMode = transparent ? G.Environment.BGMode.ClearColor : G.Environment.BGMode.Color;
					env.BackgroundColor = OutputIsSrgb ? c.backgroundColor.ToGodot() : c.backgroundColor.ToGodot().SrgbToLinear();
					gc.Environment = env;
					Pose(gc, c); if (!gc.Current) gc.Current = true;
				}
			}
		}

		// ---------------------------------------------------------------- Unity render callbacks
		// OnPreCull / OnPreRender / OnPostRender on the camera's own scripts and OnWillRenderObject on every script whose
		// GameObject has a renderer visible to that camera, with Camera.current set (Unity's semantics). Our cameras render
		// in Godot's frame pass, so "post render" runs after the camera stack is submitted (a frame late for effects that
		// mutate the screen, but water/reflection code only needs the pre/will-render order).
		// perf: scripts with OnWillRenderObject come from a registry kept as behaviours are added (was a scene-wide
		// FindObjectsOfType<MonoBehaviour>() every 30 frames, and on every camera every frame when the scene had none)
		static readonly List<MonoBehaviour> s_WillRender = new();
		static void RefreshWillRender()
		{
			s_WillRender.Clear();
			var all = UnityRuntime.WillRenderBehaviours;
			all.RemoveAll(mb => (object)mb == null || mb.m_Destroyed);
			foreach (var mb in all) if (!mb.gameObject.m_IsPrefabAsset && mb.gameObject.activeInHierarchy) s_WillRender.Add(mb);
		}
		static void CallCameraMessage(Camera cam, string msg)
		{
			if (cam == null) return;
			foreach (var comp in cam.gameObject.m_Components)
				if (comp is MonoBehaviour mb && mb.isActiveAndEnabled && UnityRuntime.HasStarted(mb)) UnityRuntime.Call(mb, msg);
		}
		static void CallWillRender(Camera cam)
		{
			RefreshWillRender();
			Camera prev = Camera.s_Current; Camera.s_Current = cam;
			try
			{
				foreach (var mb in s_WillRender)
				{
					if (mb == null || mb.m_Destroyed || !mb.isActiveAndEnabled) continue;
					var r = mb.gameObject.GetComponent<Renderer>();
					if (r == null || !r.enabled || !mb.gameObject.activeInHierarchy) continue;
					if (cam.cullingMask != 0 && (cam.cullingMask & (1 << mb.gameObject.layer)) == 0) continue;
					UnityRuntime.Call(mb, "OnWillRenderObject");
				}
			}
			finally { Camera.s_Current = prev; }
		}
		internal static void RenderCallbacks(Camera cam)
		{
			Camera prev = Camera.s_Current; Camera.s_Current = cam;
			try { CallCameraMessage(cam, "OnPreCull"); CallCameraMessage(cam, "OnPreRender"); CallWillRender(cam); }
			finally { Camera.s_Current = prev; }
		}
		internal static void EndCameraCallbacks(Camera cam)
		{
			Camera prev = Camera.s_Current; Camera.s_Current = cam;
			try { CallCameraMessage(cam, "OnPostRender"); } finally { Camera.s_Current = prev; }
		}
		static void SyncTargetCameras(G.Node host)
		{
			s_Host = host;
			var live = s_Live; live.Clear();
			foreach (var c in CamerasSorted(withTarget: true))
			{
				var rt = c.targetTexture; live.Add(rt);
				EnsureTargetViewport(c, host);
				var vp = rt.m_Viewport; var gc = vp.GetNode<G.Camera3D>("Cam");
				var size = new G.Vector2I(System.Math.Max(1, rt.width), System.Math.Max(1, rt.height));
				if (vp.Size != size) vp.Size = size;
				if (vp.UseHdr2D != c.hdr) vp.UseHdr2D = c.hdr;   // Unity: an hdr camera's targetTexture is a floating-point target
				if (vp.Msaa3D != MsaaMode) vp.Msaa3D = MsaaMode;
				if (vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Always) vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
				bool transparent = c.clearFlags == CameraClearFlags.Depth || c.clearFlags == CameraClearFlags.Nothing;
				if (vp.TransparentBg != transparent) vp.TransparentBg = transparent;
				// Skybox with no RenderSettings.skybox: Unity clears to the camera's backgroundColor
				if (c.clearFlags == CameraClearFlags.SolidColor || transparent || RenderSettings.skybox == null)
				{
					var env = gc.Environment ??= RenderSettings.Env?.Duplicate() as G.Environment ?? new G.Environment();
					env.BackgroundMode = transparent ? G.Environment.BGMode.ClearColor : G.Environment.BGMode.Color;
					env.BackgroundColor = OutputIsSrgb ? c.backgroundColor.ToGodot() : c.backgroundColor.ToGodot().SrgbToLinear();
				}
				else gc.Environment = null;   // Skybox: the world's environment
				Pose(gc, c); if (!gc.Current) gc.Current = true;
			}
			foreach (var rt in s_LiveTargets)
				if (!live.Contains(rt) && rt.m_Viewport != null && G.GodotObject.IsInstanceValid(rt.m_Viewport)) rt.m_Viewport.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled;
			s_LiveTargets.Clear(); s_LiveTargets.UnionWith(live);
		}
		internal static void Sync(G.Node host)
		{
			SyncLights(host);
			CW.Port.RenderCache.Global("cw_tex_limit", Mathf.Max(0, QualitySettings.masterTextureLimit));
			LODGroup.UpdateAll();
			LightBridge.Sync();
			SyncTargetCameras(host);
			if (s_Cam == null || !G.GodotObject.IsInstanceValid(s_Cam))
			{
				// the camera stack renders into ImageEffects.Screen (deepest viewport of the Blit chain); the root viewport
				// only shows the result (Screen, or the last OnRenderImage's output), under the IMGUI layer
				var screen = ImageEffects.Setup(host);
				s_Cam = new G.Camera3D { Name = "UnityCamera" };
				screen.AddChild(s_Cam);
				s_OverlayLayer = new G.CanvasLayer { Name = "UnityCameraOverlays", Layer = 50 };
				screen.AddChild(s_OverlayLayer);
				var dl = new G.CanvasLayer { Name = "UnityDisplay", Layer = -100 };
				s_Display = new G.TextureRect { Name = "Display", MouseFilter = G.Control.MouseFilterEnum.Ignore, StretchMode = G.TextureRect.StretchModeEnum.Scale, ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize };
				s_Display.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
				// the screen ignores the framebuffer alpha (FXAA II, for one, writes alpha 0): show RGB, opaque
				s_Display.Material = new G.ShaderMaterial { Shader = new G.Shader { Code = "shader_type canvas_item;\nrender_mode blend_disabled;\nvoid fragment() { COLOR = vec4(texture(TEXTURE, UV).rgb, 1.0); }\n" } };
				dl.AddChild(s_Display); host.AddChild(dl);
			}
			var size = host.GetViewport() is G.Viewport v ? (G.Vector2I)v.GetVisibleRect().Size : new G.Vector2I(1366, 768);
			ImageEffects.BeginFrame(size);
			var cams = CamerasSorted(withTarget: false);
			Camera cam = null;
			for (int i = cams.Count - 1; i >= 0; i--) if (cams[i].clearFlags != CameraClearFlags.Depth && cams[i].clearFlags != CameraClearFlags.Nothing) { cam = cams[i]; break; }
			if (cam == null) { s_Cam.Current = false; foreach (var o in s_Overlays) o.rect.Visible = false; s_Display.Texture = ImageEffects.Screen.GetTexture(); ImageEffects.EndFrame(); return; }
			RenderCallbacks(cam);
			CW.Port.RenderCache.InvalidateLights();   // OnPreCull/OnPreRender scripts may have toggled lights
			Pose(s_Cam, cam);
			if (!s_Cam.Current) s_Cam.Current = true;
			var scr = ImageEffects.Screen;
			if (scr.UseHdr2D != cam.hdr) scr.UseHdr2D = cam.hdr;   // Camera.hdr: the camera target is HDR (Unity ARGBHalf)
			if (scr.Msaa3D != MsaaMode) scr.Msaa3D = MsaaMode;
			ImageEffects.HdrSource = cam.hdr;
			RenderLayers.SyncCullDistances(cam);
			CW.Port.RenderCache.Global("cw_proj_params", new G.Vector4(1f, cam.nearClipPlane, cam.farClipPlane, 1f / cam.farClipPlane));
			CW.Port.RenderCache.Global("cw_screen_params", new G.Vector4(cam.pixelWidth, cam.pixelHeight, 1f + 1f / Mathf.Max(1, cam.pixelWidth), 1f + 1f / Mathf.Max(1, cam.pixelHeight)));
			ApplyClear(cam);
			ShadowBridge.Sync(ImageEffects.Screen, cam);
			DepthBridge.Sync(ImageEffects.Screen, cams.SkipWhile(c => c != cam).LastOrDefault(c => c.depthTextureMode != DepthTextureMode.None), size, Pose);
			var over = cams.SkipWhile(c => c != cam).Skip(1).Where(c => c.clearFlags == CameraClearFlags.Depth && c.cullingMask != 0).ToList();
			for (int i = 0; i < over.Count; i++)
			{
				if (i >= s_Overlays.Count)
				{
					var o = new Overlay { vp = new G.SubViewport { TransparentBg = true, RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always, World3D = host.GetViewport().World3D } };
					o.cam = new G.Camera3D { Environment = new G.Environment { BackgroundMode = G.Environment.BGMode.ClearColor, AmbientLightSource = G.Environment.AmbientSource.Color } };
					o.vp.AddChild(o.cam); s_OverlayLayer.AddChild(o.vp);
					o.rect = new G.TextureRect { Texture = o.vp.GetTexture(), MouseFilter = G.Control.MouseFilterEnum.Ignore, StretchMode = G.TextureRect.StretchModeEnum.Scale };
					o.rect.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
					s_OverlayLayer.AddChild(o.rect);
					s_Overlays.Add(o);
				}
				var ov = s_Overlays[i];
				if (ov.vp.Size != size) ov.vp.Size = size;
				if (ov.vp.UseHdr2D != over[i].hdr) ov.vp.UseHdr2D = over[i].hdr;
				if (ov.vp.Msaa3D != MsaaMode) ov.vp.Msaa3D = MsaaMode;
				Pose(ov.cam, over[i]); if (!ov.cam.Current) ov.cam.Current = true;
				ov.rect.Visible = true;
			}
			for (int i = over.Count; i < s_Overlays.Count; i++) s_Overlays[i].rect.Visible = false;
			// OnRenderImage: Unity renders the whole stack into one target when a camera has image effects, so the chain
			// gets everything drawn so far. Effects on a camera that is not the last one are applied to the full stack
			// here (no CW camera setup does that).
			var stack = new List<Camera> { cam }; stack.AddRange(over);
			var shown = ImageEffects.Run(ImageEffects.Effects(stack));
			if (s_Display.Texture != shown) s_Display.Texture = shown;   // perf: only on change
			ImageEffects.EndFrame();
			Graphics.EndFrameDrawn();
			EndCameraCallbacks(cam);
		}
		static G.TextureRect s_Display;
		internal static G.Camera3D MainCamera => s_Cam;
		/// QualitySettings.antiAliasing (2/4/8, applied by Unity to the camera target) -> Godot viewport MSAA
		internal static G.Viewport.Msaa MsaaMode => QualitySettings.antiAliasing >= 8 ? G.Viewport.Msaa.Msaa8X : QualitySettings.antiAliasing >= 4 ? G.Viewport.Msaa.Msaa4X : QualitySettings.antiAliasing >= 2 ? G.Viewport.Msaa.Msaa2X : G.Viewport.Msaa.Disabled;

		// Camera clear flags -> environment background: Skybox = RenderSettings.skybox (RenderFX/Skybox port), else the
		// camera's background color (Unity gamma value -> linear).
		/// Compatibility (OpenGL) renderer: shader/sky/background output reaches the screen unencoded, so Unity's gamma values
		/// are written as-is; Forward+/Mobile sRGB-encode, so they get the linear value. (Measured on the Xvfb framebuffer.)
		internal static readonly bool OutputIsSrgb = G.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
		static G.ShaderMaterial s_SkyMat; static Material s_SkySrc; static G.Sky s_Sky;
		static readonly G.Shader s_SkyShader = G.GD.Load<G.Shader>("res://shaders/unity_skybox6.gdshader");
		static readonly G.Shader s_SkyCubed = G.GD.Load<G.Shader>("res://shaders/unity_skybox_cubed.gdshader");
		static void ApplyClear(Camera cam)
		{
			var env = RenderSettings.Env; if (env == null) return;
			var sk = RenderSettings.skybox;
			string skn = sk?.shader?.m_Name ?? "";
			if (cam.clearFlags == CameraClearFlags.Skybox && sk != null && skn == "RenderFX/Skybox Cubed")
			{
				if (s_SkySrc != sk)
				{
					s_SkySrc = sk;
					s_SkyMat = new G.ShaderMaterial { Shader = s_SkyCubed };
					if (sk.GetTexture("_Tex") is Cubemap cm && cm.m_GodotCube != null) s_SkyMat.SetShaderParameter(SN.Of("tex"), cm.m_GodotCube);
					var tint = sk.m_Props.ContainsKey("_Tint") ? sk.GetColor("_Tint") : new Color(0.5f, 0.5f, 0.5f, 0.5f);
					s_SkyMat.SetShaderParameter(SN.Of("tint"), new G.Vector4(tint.r, tint.g, tint.b, tint.a));
					s_SkyMat.SetShaderParameter(SN.Of("output_is_srgb"), OutputIsSrgb);
					s_Sky = new G.Sky { SkyMaterial = s_SkyMat, ProcessMode = G.Sky.ProcessModeEnum.Automatic };
				}
				SetSky(env, s_Sky);
			}
			else if (cam.clearFlags == CameraClearFlags.Skybox && sk != null && skn == "RenderFX/Skybox")
			{
				if (s_SkySrc != sk)
				{
					s_SkySrc = sk;
					s_SkyMat = new G.ShaderMaterial { Shader = s_SkyShader };
					foreach (var (u, p) in new[] { ("front_tex", "_FrontTex"), ("back_tex", "_BackTex"), ("left_tex", "_LeftTex"), ("right_tex", "_RightTex"), ("up_tex", "_UpTex"), ("down_tex", "_DownTex") })
						if (sk.GetTexture(p) is Texture t && t.GodotTexture != null) s_SkyMat.SetShaderParameter(SN.Of(u), t.GodotTexture);
					var tint = sk.m_Props.ContainsKey("_Tint") ? sk.GetColor("_Tint") : new Color(0.5f, 0.5f, 0.5f, 0.5f);
					s_SkyMat.SetShaderParameter(SN.Of("tint"), new G.Vector4(tint.r, tint.g, tint.b, tint.a));
					s_SkyMat.SetShaderParameter(SN.Of("output_is_srgb"), OutputIsSrgb);
					s_Sky = new G.Sky { SkyMaterial = s_SkyMat, ProcessMode = G.Sky.ProcessModeEnum.Automatic };
				}
				SetSky(env, s_Sky);
			}
			else
			{
				var bg = OutputIsSrgb ? cam.backgroundColor.ToGodot() : cam.backgroundColor.ToGodot().SrgbToLinear();   // Unity gamma value
				if (env.BackgroundMode != G.Environment.BGMode.Color) env.BackgroundMode = G.Environment.BGMode.Color;
				if (env.BackgroundColor != bg) env.BackgroundColor = bg;
			}
		}
		/// perf: the environment's sky/background mode written only when they change (a sky write makes Godot redo the sky);
		/// the sky's radiance is only needed when it changes (the generated materials are unshaded: Automatic, not Realtime)
		static G.Sky s_EnvSky;
		static void SetSky(G.Environment env, G.Sky sky)
		{
			if (s_EnvSky != sky || env.Sky != sky) { env.Sky = sky; s_EnvSky = sky; }
			if (env.BackgroundMode != G.Environment.BGMode.Sky) env.BackgroundMode = G.Environment.BGMode.Sky;
		}
	}
}
