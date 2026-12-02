using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// Unity 4 image effects: Graphics.Blit, temporary RenderTextures and the per-camera OnRenderImage chain, so the
	/// original Standard Assets scripts (decompiled firstpass: Bloom, AntialiasingAsPostEffect, ColorCorrectionCurves,
	/// Vignetting, ...) run unchanged.
	///
	/// Every Blit is one pass of the Unity shader's compiled ARB programs (shaders/gen/blit, _tools/arb2gd.py), drawn as a
	/// full-rect canvas item into its own SubViewport. A RenderTexture's contents are "the viewport of the last Blit that
	/// wrote it", so ping-pong chains (A->B, B->A) just pick up a new viewport per call. Order: Godot renders a viewport's
	/// child viewports before the viewport itself, so the Blit viewports form one nested chain (Blit i is a child of
	/// Blit i+1) and the camera stack (Screen) is the deepest; everything in a frame then renders in call order.
	internal static class ImageEffects
	{
		const int ChainLength = 48;   // max Blit passes per frame (Bloom ~10, AA 1, CC 1, Vignetting 7)

		sealed class Node { public G.SubViewport vp; public G.ColorRect rect; public G.MeshInstance2D mesh; public G.ShaderMaterial mat; }
		sealed class PassEntry { public string Path; public G.Shader Shader; public Dictionary<string, (string kind, string unity)> Uniforms = new(); public Dictionary<string, JsonElement> Props = new(); }

		static readonly List<Node> s_Chain = new();
		static int s_Used;
		/// <summary>Camera.hdr of the camera stack: Screen and the first passes read an HDR target (Unity allocates the
		/// camera target as ARGBHalf when hdr is on, so values above 1 reach the effects).</summary>
		internal static bool HdrSource;
		static bool IsHdr(RenderTexture rt) => rt != null && rt.format is RenderTextureFormat.ARGBHalf or RenderTextureFormat.DefaultHDR or RenderTextureFormat.RFloat or RenderTextureFormat.RHalf;
		static Dictionary<string, PassEntry[]> s_Index;
		static readonly HashSet<string> s_Warned = new();
		static Material s_Copy;
		internal static G.SubViewport Screen;          // the camera stack renders here (child of Blit 0)
		internal static RenderTexture ScreenRT;        // OnRenderImage source of the first effect
		internal static RenderTexture FrameBuffer;     // destination = null (the screen)
		internal static bool InFrame;

		/// back-buffer (screen) image for ReadPixels when no RenderTexture is active; Unity origin bottom-left
		internal static G.Image ScreenImage()
		{
			var tex = Screen?.GetTexture();
			if (tex == null) return null;
			var img = RenderThread.Snap(tex.GetImage());
			if (img == null || img.IsCompressed()) return null;
			img.Convert(G.Image.Format.Rgba8);
			return img;
		}

		static void Load()
		{
			s_Index = new();
			const string path = "res://shaders/gen/blit_index.json";
			if (!G.FileAccess.FileExists(path)) return;
			using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString(path));
			foreach (var sh in doc.RootElement.EnumerateObject())
			{
				var passes = new List<PassEntry>();
				foreach (var p in sh.Value.EnumerateArray())
				{
					if (p.ValueKind != JsonValueKind.Object) { passes.Add(null); continue; }
					var e = new PassEntry { Path = p.GetProperty("gdshader").GetString() };
					foreach (var u in p.GetProperty("uniforms").EnumerateObject())
						e.Uniforms[u.Name] = (u.Value.GetProperty("kind").GetString(), u.Value.GetProperty("unity").GetString());
					foreach (var pr in p.GetProperty("props").EnumerateObject()) e.Props[pr.Name] = pr.Value.Clone();
					passes.Add(e);
				}
				s_Index[sh.Name] = passes.ToArray();
			}
		}

		/// builds the nested Blit chain under `host` once; returns the Screen viewport (where the cameras go)
		internal static G.SubViewport Setup(G.Node host)
		{
			if (Screen != null && G.GodotObject.IsInstanceValid(Screen)) return Screen;
			if (s_Index == null) Load();
			G.Node parent = host;
			var nodes = new Node[ChainLength];
			for (int i = ChainLength - 1; i >= 0; i--)
			{
				var n = new Node { vp = new G.SubViewport { Name = "UnityBlit" + i, TransparentBg = true, Disable3D = true, RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled, Size = new G.Vector2I(4, 4) } };
				n.mat = new G.ShaderMaterial();
				n.rect = new G.ColorRect { Material = n.mat, MouseFilter = G.Control.MouseFilterEnum.Ignore, Size = new G.Vector2(4, 4) };
				n.vp.AddChild(n.rect);
				parent.AddChild(n.vp);
				parent = n.vp; nodes[i] = n;
			}
			s_Chain.Clear(); s_Chain.AddRange(nodes);
			Screen = new G.SubViewport { Name = "UnityScreen", World3D = host.GetViewport().World3D, RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always };
			// dev (REWRITE.md perf measurements): CW_RENDER_SCALE=0.25 renders the 3D scene at a quarter of the size, so a
			// GPU-bound machine shows the CPU-side frame cost
			if (float.TryParse(System.Environment.GetEnvironmentVariable("CW_RENDER_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rs)) Screen.Scaling3DScale = rs;
			parent.AddChild(Screen);
			ScreenRT = new RenderTexture(4, 4, 24) { name = "CameraTarget", m_Godot = Screen.GetTexture() };
			FrameBuffer = new RenderTexture(4, 4, 0) { name = "FrameBuffer" };
			return Screen;
		}

		internal static void BeginFrame(G.Vector2I size)
		{
			s_Used = 0;
			if (Screen.Size != size) Screen.Size = size;
			ScreenRT.width = FrameBuffer.width = size.X; ScreenRT.height = FrameBuffer.height = size.Y;
			ScreenRT.m_Godot = Screen.GetTexture();
			FrameBuffer.m_Godot = null;
			foreach (var t in s_AllTemps) t.m_Godot = null;   // temporaries' contents don't survive the frame
		}
		internal static void EndFrame()
		{
			for (int i = s_Used; i < s_Chain.Count; i++)
				if (s_Chain[i].vp.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) s_Chain[i].vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Disabled;
		}

		// ------------------------------------------------------------------ OnRenderImage
		static readonly Type[] s_RIArgs = { typeof(RenderTexture), typeof(RenderTexture) };
		static readonly Dictionary<Type, MethodInfo> s_RI = new();
		static MethodInfo RenderImage(Type t)
		{
			if (!s_RI.TryGetValue(t, out var m))
			{
				for (var tt = t; tt != null && m == null; tt = tt.BaseType)
					m = tt.GetMethod("OnRenderImage", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, s_RIArgs, null);
				s_RI[t] = m;
			}
			return m;
		}
		/// enabled behaviours with OnRenderImage on these cameras, in camera order then component order (Unity's order)
		internal static List<(MonoBehaviour mb, MethodInfo m)> Effects(IEnumerable<Camera> cams)
		{
			var list = new List<(MonoBehaviour, MethodInfo)>();
			foreach (var c in cams)
				foreach (var comp in c.gameObject.m_Components)
					if (comp is MonoBehaviour mb && mb.isActiveAndEnabled && UnityRuntime.HasStarted(mb) && RenderImage(mb.GetType()) is MethodInfo m) list.Add((mb, m));
			return list;
		}
		/// runs the chain: source = the camera stack; the last effect writes the screen. Returns the texture to show.
		internal static G.Texture2D Run(List<(MonoBehaviour mb, MethodInfo m)> fx)
		{
			s_FxLogFrame++;
			// dev: CW_FX_MAX=n runs only the first n effects; logs the chain once
			if (int.TryParse(CW.Dev.DevFlags.FxMax, out var fmax) && fmax < fx.Count) fx = fx.GetRange(0, Math.Max(0, fmax));
			string sig = string.Join(",", fx.Select(f => f.mb.GetType().Name));
			if (s_Warned.Add("chain:" + sig)) CW.Port.Log.Info("[fx] OnRenderImage chain: " + sig);
			if (fx.Count == 0) return Screen.GetTexture();
			InFrame = true;
			RenderTexture src = ScreenRT;
			try
			{
				for (int i = 0; i < fx.Count; i++)
				{
					RenderTexture dst = i == fx.Count - 1 ? null : RenderTexture.GetTemporary(src.width, src.height);
					s_FxCamera = fx[i].mb.GetComponent<Camera>();
					try { fx[i].m.Invoke(fx[i].mb, new object[] { src, dst }); }
					catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
					if (src != ScreenRT) RenderTexture.ReleaseTemporary(src);
					if (dst != null) src = dst;
				}
			}
			finally { InFrame = false; s_FxCamera = null; }
			// dev: CW_FX_DUMP=<dir> saves every chain node of the 5th frame whose chain has SunShafts (after the frame is drawn)
			if (s_FxDump != null && sig.Contains("SunShafts") && ++s_FxDumpN == 5)
			{
				int used = s_Used;
				G.Callable cb = default;
				cb = G.Callable.From(() =>
				{
					G.RenderingServer.Singleton.Disconnect(G.RenderingServer.SignalName.FramePostDraw, cb);
					System.IO.Directory.CreateDirectory(s_FxDump);
					Screen.GetTexture().GetImage()?.SavePng($"{s_FxDump}/screen.png");
					for (int k = 0; k < used; k++) s_Chain[k].vp.GetTexture().GetImage()?.SavePng($"{s_FxDump}/node{k}.png");
					CW.Port.Log.Info($"[fx] dumped {used} chain nodes to {s_FxDump}");
				});
				G.RenderingServer.Singleton.Connect(G.RenderingServer.SignalName.FramePostDraw, cb);
			}
			return FrameBuffer.m_Godot ?? Screen.GetTexture();
		}

		// ------------------------------------------------------------------ Graphics.Blit
		internal static void Blit(Texture source, RenderTexture dest, Material mat, int pass)
		{
			if (Screen == null) return;
			if (mat == null) { s_Copy ??= new Material(Shader.Find("Hidden/BlitCopy")) { name = "BlitCopy" }; mat = s_Copy; pass = 0; }
			string sn = mat.shader?.m_Name ?? "";
			if (!s_Index.TryGetValue(sn, out var passes))
			{
				if (s_Warned.Add(sn)) CW.Port.Log.Warning($"Graphics.Blit: no generated passes for shader '{sn}' - copying");
				if (mat == s_Copy) return;
				Blit(source, dest, null, 0); return;
			}
			if (pass >= 0)
			{
				if (pass >= passes.Length || passes[pass] == null)
				{
					if (s_Warned.Add(sn + "#" + pass)) CW.Port.Log.Warning($"Graphics.Blit: '{sn}' has no pass {pass}");
					return;
				}
				Draw(source, dest, mat, passes[pass]);
			}
			else
				foreach (var p in passes) if (p != null) Draw(source, dest, mat, p);   // pass -1: every pass in order
		}

		static readonly bool s_FxLog = CW.Dev.DevFlags.FxLog; static int s_FxLogFrame; static int s_FxDumpN; static readonly string s_FxDump = CW.Dev.DevFlags.FxDump;
		static void Draw(Texture source, RenderTexture dest, Material mat, PassEntry e)
		{
			if (s_FxLog && s_FxLogFrame % 30 == 1 && mat != null)
				CW.Port.Log.Info($"[fxlog] {s_FxLogFrame} node{s_Used} src=node{s_Chain.FindIndex(c => source?.GodotTexture != null && c.vp.GetTexture() == source.GodotTexture)}{(source == ScreenRT ? "(screen)" : "")} {mat.shader?.name} -> {(dest == null ? "screen" : dest.width + "x" + dest.height)} " +
					string.Join(" ", mat.m_Props.Where(kv => kv.Value is Vector4 || kv.Value is float || kv.Value is Color).Select(kv => kv.Key + "=" + kv.Value)));
			if (s_Used >= s_Chain.Count)
			{
				if (s_Warned.Add("chain")) CW.Port.Log.Error($"Graphics.Blit: more than {ChainLength} passes in one frame");
				return;
			}
			var target = dest ?? FrameBuffer;
			var n = s_Chain[s_Used++];
			var size = new G.Vector2I(Math.Max(1, target.width), Math.Max(1, target.height));
			if (n.vp.Size != size) { n.vp.Size = size; n.rect.Size = new G.Vector2(size.X, size.Y); }
			n.vp.UseHdr2D = HdrSource || IsHdr(target);
			n.vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
			if (n.mesh != null) n.mesh.Visible = false;
			n.rect.Visible = true;
			e.Shader ??= G.GD.Load<G.Shader>(e.Path);
			if (n.mat.Shader != e.Shader) n.mat.Shader = e.Shader;
			s_Self = n.vp.GetTexture();
			Fill(n.mat, e, mat, source, target);
			// Unity _WorldSpaceCameraPos during OnRenderImage = the rendering camera (Unity space; CustomGlobalFog reads it)
			var cp = CW.Port.UnitySpace.Point((s_FxCamera ?? Camera.main)?.transform.position ?? Vector3.zero);
			n.mat.SetShaderParameter(SN.Of("cw_blit_campos"), new G.Vector4(cp.x, cp.y, cp.z, 1f));
			target.m_Godot = n.vp.GetTexture();
		}
		static Camera s_FxCamera;

		static G.Texture2D s_Self;
		static G.Texture2D m_SelfTex(G.ShaderMaterial _) => s_Self;		static Texture s_DepthWrap; static readonly HashSet<string> s_DepthWarned = new();
		/// Unity image effects can sample the camera depth texture (Camera.depthTextureMode). DepthBridge renders it (packed
		/// 24-bit RGB, the same convention the scene shaders read); a pass that asks for a depth texture gets that one when its
		/// material has none of its own. _CameraDepthNormalsTexture is not built (no pass in the game's effects needs it).
		static Texture DepthTexFor(string name)
		{
			var dt = name.Contains("Normals") ? DepthBridge.DepthNormalsTexture : DepthBridge.DepthTexture;
			if (dt == null) { if (s_DepthWarned.Add(name)) CW.Port.Log.Warning($"[fx] '{name}' requested but the camera has no depth texture (depthTextureMode == None)"); return null; }
			if (s_DepthWrap is not Texture2D t) s_DepthWrap = t = new Texture2D(1, 1);
			t.m_Godot = dt;
			return t;
		}
		static void Fill(G.ShaderMaterial m, PassEntry e, Material um, Texture source, RenderTexture target)
		{
			Texture Tex(string name) => name == "_MainTex" ? source : um.GetTexture(name) ?? (name.Contains("Depth") || name.Contains("depth") ? DepthTexFor(name) : null);
			foreach (var (u, (kind, name)) in e.Uniforms)
			{
				switch (kind)
				{
					case "tex":
					{
						var t = Tex(name);
						m.SetShaderParameter(SN.Of(u), t?.GodotTexture != null ? t.GodotTexture : GeneratedShaders.DefaultTex(e.Props.TryGetValue(name, out var pd) && pd.GetArrayLength() > 1 ? pd[1].GetString() : "white"));
						break;
					}
					case "clamp": { var t = Tex(name); m.SetShaderParameter(SN.Of(u), t == null || t.wrapMode == TextureWrapMode.Clamp); break; }
					case "float":
						if (um.m_Props.TryGetValue(name, out var fv)) m.SetShaderParameter(SN.Of(u), fv is float f ? f : fv is Vector4 fv4 ? fv4.x : 0f);
						break;
					case "vec":
						if (name == "_ScreenParams")
							m.SetShaderParameter(SN.Of(u), new G.Vector4(target.width, target.height, 1f + 1f / target.width, 1f + 1f / target.height));
						else if (name.EndsWith("_TexelSize"))
						{
							var t = Tex(name.Substring(0, name.Length - 10));
							int w = Math.Max(1, t?.width ?? 1), h = Math.Max(1, t?.height ?? 1);
							m.SetShaderParameter(SN.Of(u), new G.Vector4(1f / w, 1f / h, w, h));
						}
						else if (name.EndsWith("_ST"))
						{
							string tn = name.Substring(0, name.Length - 3);
							var st = um.m_TexST.TryGetValue(tn, out var x) ? x : (Vector2.one, Vector2.zero);
							m.SetShaderParameter(SN.Of(u), new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
						}
						else if (um.m_Props.TryGetValue(name, out var vv))
						{
							if (vv is Color c) m.SetShaderParameter(SN.Of(u), new G.Vector4(c.r, c.g, c.b, c.a));
							else if (vv is Vector4 v4) m.SetShaderParameter(SN.Of(u), new G.Vector4(v4.x, v4.y, v4.z, v4.w));
							else if (vv is float vf) m.SetShaderParameter(SN.Of(u), new G.Vector4(vf, 0, 0, 0));
						}
						break;
					case "mat":
						if (um.m_Props.TryGetValue(name, out var mv) && mv is Matrix4x4 mm)
							m.SetShaderParameter(SN.Of(u), new G.Projection(new G.Vector4(mm.m00, mm.m10, mm.m20, mm.m30), new G.Vector4(mm.m01, mm.m11, mm.m21, mm.m31), new G.Vector4(mm.m02, mm.m12, mm.m22, mm.m32), new G.Vector4(mm.m03, mm.m13, mm.m23, mm.m33)));
						break;
				}
			}
			// previous contents of the destination (Blend); a never-written RT reads as Unity's cleared black
			var prev = target.m_Godot;
			if (prev == m_SelfTex(m)) prev = null;
			m.SetShaderParameter(SN.Of("u_dst"), prev ?? GeneratedShaders.DefaultTex("black"));
		}

		// ------------------------------------------------------------------ GL immediate mode
		internal struct GLVertex { public Vector3 pos; public Vector4 tc0, tc1; public Color color; }
		static readonly HashSet<string> s_GLWarned = new();
		internal static int PassCount(string shaderName) { if (s_Index == null) Load(); return s_Index.TryGetValue(shaderName ?? "", out var p) ? p.Length : 0; }

		/// Unity GL immediate mode (Begin/End, LoadOrtho or a custom projection) draws screen-space primitives with the
		/// material pass last selected by Material.SetPass, into RenderTexture.active (else the screen). Each primitive set
		/// becomes one node of the Blit chain: a 2D mesh at the primitive's pixel positions, whose UV is the corner id so the
		/// pass reads that corner's Unity position/texcoords/colour from the uniforms of unity_blit_common.gdshaderinc.
		internal static void GLDraw(int mode, List<GLVertex> verts, Material um, int pass)
		{
			if (Screen == null || verts.Count < 3 || um?.shader == null) return;
			string sn = um.shader.m_Name ?? "";
			if (!s_Index.TryGetValue(sn, out var passes) || passes.Length == 0)
			{
				if (s_GLWarned.Add(sn)) CW.Port.Log.Warning($"GL: no generated passes for shader '{sn}' (immediate-mode draw skipped)");
				return;
			}
			int pi = pass < 0 ? 0 : pass;
			if (pi >= passes.Length || passes[pi] == null) { if (s_GLWarned.Add(sn + "#" + pi)) CW.Port.Log.Warning($"GL: '{sn}' has no pass {pi}"); return; }
			var target = RenderTexture.active ?? FrameBuffer;
			if (target == null || s_Used >= s_Chain.Count) return;
			// vertices -> triangles
			var tri = new List<int>();
			switch (mode)
			{
				case GL.TRIANGLES: for (int i = 0; i + 2 < verts.Count; i += 3) { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); } break;
				case GL.QUADS: for (int i = 0; i + 3 < verts.Count; i += 4) { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3); } break;
				case GL.TRIANGLE_STRIP: for (int i = 0; i + 2 < verts.Count; i++) { if ((i & 1) == 0) { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); } else { tri.Add(i + 1); tri.Add(i); tri.Add(i + 2); } } break;
				default: return;   // LINES: not used by the game's effects
			}
			if (tri.Count == 0) return;
			var size = new G.Vector2I(Math.Max(1, target.width), Math.Max(1, target.height));
			float minx = float.MaxValue, maxx = float.MinValue, miny = float.MaxValue, maxy = float.MinValue;
			foreach (var v in verts) { minx = Mathf.Min(minx, v.pos.x); maxx = Mathf.Max(maxx, v.pos.x); miny = Mathf.Min(miny, v.pos.y); maxy = Mathf.Max(maxy, v.pos.y); }
			float mx = (minx + maxx) * 0.5f, my = (miny + maxy) * 0.5f;
			var pv = new Vector4[4]; var t0 = new Vector4[4]; var t1 = new Vector4[4]; var co = new Vector4[4];
			for (int i = 0; i < 4; i++) { pv[i] = new Vector4(0, 0, 0.1f, 1); t0[i] = t1[i] = new Vector4(0, 0, 0, 1); co[i] = Vector4.one; }
			var positions = new G.Vector3[verts.Count]; var uvs = new G.Vector2[verts.Count];
			for (int i = 0; i < verts.Count; i++)
			{
				var v = verts[i];
				var clip = GL.Project(v.pos);
				positions[i] = new G.Vector3((clip.x * 0.5f + 0.5f) * size.X, (0.5f - clip.y * 0.5f) * size.Y, 0f);
				int cx = v.pos.x > mx ? 1 : 0, cy = v.pos.y > my ? 1 : 0;
				uvs[i] = new G.Vector2(cx, 1 - cy);   // canvas UV corner id (v down) read by cw_gl_sel
				pv[cx + 2 * (1 - cy)] = new Vector4(v.pos.x, v.pos.y, v.pos.z, 1f);
				t0[cx + 2 * (1 - cy)] = v.tc0; t1[cx + 2 * (1 - cy)] = v.tc1;
				co[cx + 2 * (1 - cy)] = new Vector4(v.color.r, v.color.g, v.color.b, v.color.a);
			}
			var n = s_Chain[s_Used++];
			if (n.vp.Size != size) { n.vp.Size = size; n.rect.Size = new G.Vector2(size.X, size.Y); }
			n.vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
			n.vp.UseHdr2D = HdrSource || IsHdr(target);
			n.rect.Visible = false;
			if (n.mesh == null)
			{
				n.mesh = new G.MeshInstance2D { Name = "GLQuad" };
				n.vp.AddChild(n.mesh);
			}
			n.mesh.Visible = true;
			using var arrays = new Godot.Collections.Array();
			arrays.Resize((int)G.Mesh.ArrayType.Max);
			arrays[(int)G.Mesh.ArrayType.Vertex] = positions;
			arrays[(int)G.Mesh.ArrayType.TexUV] = uvs;
			arrays[(int)G.Mesh.ArrayType.Index] = tri.ToArray();
			var mesh = new G.ArrayMesh(); mesh.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arrays);
			n.mesh.Mesh = mesh;
			n.mesh.Material = n.mat;
			var e = passes[pi];
			e.Shader ??= G.GD.Load<G.Shader>(e.Path);
			if (n.mat.Shader != e.Shader) n.mat.Shader = e.Shader;
			s_Self = n.vp.GetTexture();
			var tex = um.GetTexture("_MainTex");
			Fill(n.mat, e, um, tex, target);
			n.mat.SetShaderParameter(SN.Of("cw_gl_quad"), 1);
			for (int i = 0; i < 4; i++)
			{
				n.mat.SetShaderParameter("cw_gl_pos" + i, new G.Vector4(pv[i].x, pv[i].y, pv[i].z, pv[i].w));
				n.mat.SetShaderParameter("cw_gl_tc0" + "abcd"[i], new G.Vector4(t0[i].x, t0[i].y, t0[i].z, t0[i].w));
				n.mat.SetShaderParameter("cw_gl_tc1" + "abcd"[i], new G.Vector4(t1[i].x, t1[i].y, t1[i].z, t1[i].w));
				n.mat.SetShaderParameter("cw_gl_col" + "abcd"[i], new G.Vector4(co[i].x, co[i].y, co[i].z, co[i].w));
			}
			target.m_Godot = n.vp.GetTexture();
		}

		// ------------------------------------------------------------------ GL.Clear (active render target)
		static G.Shader s_ClearShader;
		/// Unity's GL.Clear clears the current render target (RenderTexture.active or the screen). Here every render target is
		/// one node of the Blit chain, so a clear writes a solid-colour node and makes it the target's texture: a later
		/// Graphics.Blit from that RenderTexture samples the cleared image. Depth is not modelled (no depth attachment in the
		/// chain); this only matters for GL immediate-mode draws, which are not ported.
		internal static void ClearActive(RenderTexture dest, Color c)
		{
			if (Screen == null) return;
			var target = dest ?? FrameBuffer;
			if (target == null || s_Used >= s_Chain.Count) return;
			var n = s_Chain[s_Used++];
			var size = new G.Vector2I(Math.Max(1, target.width), Math.Max(1, target.height));
			if (n.vp.Size != size) { n.vp.Size = size; n.rect.Size = new G.Vector2(size.X, size.Y); }
			n.vp.RenderTargetUpdateMode = G.SubViewport.UpdateMode.Always;
			s_ClearShader ??= new G.Shader { Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled, cull_disabled, depth_draw_never;\nuniform vec4 clear_color = vec4(0.0);\nvoid fragment() { ALBEDO = clear_color.rgb; ALPHA = clear_color.a; }\n" };
			if (n.mat.Shader != s_ClearShader) n.mat.Shader = s_ClearShader;
			n.mat.SetShaderParameter(SN.Of("clear_color"), new G.Vector4(c.r, c.g, c.b, c.a));
			target.m_Godot = n.vp.GetTexture();
		}

		// ------------------------------------------------------------------ RenderTexture.GetTemporary pool
		static readonly List<RenderTexture> s_Free = new(), s_AllTemps = new();
		internal static RenderTexture GetTemporary(int w, int h, int depth, RenderTextureFormat fmt)
		{
			int i = s_Free.FindIndex(r => r.width == w && r.height == h && r.depth == depth && r.format == fmt);
			if (i >= 0) { var r = s_Free[i]; s_Free.RemoveAt(i); return r; }
			var n = new RenderTexture(w, h, depth, fmt) { name = "TempBuffer" }; s_AllTemps.Add(n); return n;
		}
		internal static void ReleaseTemporary(RenderTexture rt) { if (rt != null && !s_Free.Contains(rt)) s_Free.Add(rt); }
	}
}
