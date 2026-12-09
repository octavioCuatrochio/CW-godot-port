using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// Materials whose Unity shader has a Deferred Lighting translation (shaders/gen, _tools/arb2gd.py): the Godot
	/// ShaderMaterial gets every uniform the compiled programs read, from the Unity material's own properties, falling
	/// back to the defaults of the shader's Properties block (what Unity does for a property the material doesn't set).
	internal static class GeneratedShaders
	{
		sealed class Entry { public int Queue = 2000; public int Lod; public string Path; public List<string> NextPaths = new(); public G.Shader Shader; public List<G.Shader> NextShaders; public Dictionary<string, (string kind, string unity)> Uniforms = new(); public Dictionary<string, JsonElement> Props = new(); }
		static Dictionary<string, Dictionary<string, Entry>> s_Index;
		static readonly HashSet<string> s_Missing = new();

		static void Load()
		{
			s_Index = new();
			if (!G.FileAccess.FileExists("res://shaders/gen/index.json")) return;
			using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString("res://shaders/gen/index.json"));
			foreach (var sh in doc.RootElement.EnumerateObject())
			{
				var variants = new Dictionary<string, Entry>();
				foreach (var v in sh.Value.EnumerateObject())
				{
					var e = new Entry { Path = v.Value.GetProperty("gdshader").GetString() };
					if (v.Value.TryGetProperty("queue", out var q)) e.Queue = q.GetInt32();
					if (v.Value.TryGetProperty("lod", out var ld)) e.Lod = ld.GetInt32();
					if (v.Value.TryGetProperty("next_pass", out var np)) e.NextPaths.Add(np.GetString());
					// passes drawn in order after the first (arb2gd gen_alpha_mask_chain: the scope lens' stencil-masked passes)
					if (v.Value.TryGetProperty("next_passes", out var nps)) foreach (var x in nps.EnumerateArray()) e.NextPaths.Add(x.GetString());
					foreach (var u in v.Value.GetProperty("uniforms").EnumerateObject())
						e.Uniforms[u.Name] = (u.Value.GetProperty("kind").GetString(), u.Value.GetProperty("unity").GetString());
					foreach (var p in v.Value.GetProperty("props").EnumerateObject()) e.Props[p.Name] = p.Value.Clone();
					variants[v.Name] = e;
				}
				s_Index[sh.Name] = variants;
			}
		}

		// Unity 4.1.5's own default textures, as the original client uploads them (apitrace of its startup, calls 7527-7698):
		// white 255x4, black (0,0,0,0), gray 127x4, bump (127,127,255,127), red (255,0,0,0), default cube 128x4 per face.
		// A property default name Unity doesn't know (e.g. "_Skybox") falls back to gray.
		static readonly Dictionary<string, G.ImageTexture> s_Defaults = new();
		internal static G.Texture2D DefaultTex(string name)
		{
			name = (name ?? "").ToLowerInvariant();
			byte[] px = name switch { "white" or "" => new byte[] { 255, 255, 255, 255 }, "black" => new byte[] { 0, 0, 0, 0 }, "bump" => new byte[] { 127, 127, 255, 127 },
				"red" => new byte[] { 255, 0, 0, 0 }, _ => new byte[] { 127, 127, 127, 127 } };
			string key = string.Join(",", px);
			if (!s_Defaults.TryGetValue(key, out var t))
			{
				var data = new byte[4 * 4 * 4]; for (int i = 0; i < 16; i++) Array.Copy(px, 0, data, i * 4, 4);
				s_Defaults[key] = t = G.ImageTexture.CreateFromImage(G.Image.CreateFromData(4, 4, false, G.Image.Format.Rgba8, data));
			}
			return t;
		}
		static G.Cubemap s_DefaultCube;
		static G.Cubemap DefaultCube()
		{
			if (s_DefaultCube != null) return s_DefaultCube;
			var faces = new Godot.Collections.Array<G.Image>();
			for (int f = 0; f < 6; f++) faces.Add(G.Image.CreateFromData(1, 1, false, G.Image.Format.Rgba8, new byte[] { 128, 128, 128, 128 }));
			s_DefaultCube = new G.Cubemap(); s_DefaultCube.CreateFromImages(faces);
			return s_DefaultCube;
		}

		/// FX/SimpleWater4 variants are keyed w<SubShader LOD>_<r|s>_<eon|eoff>_<don|doff>: Unity picks the SubShader by
		/// Shader.maximumLOD / globalMaximumLOD / QualitySettings.maximumLODLevel and the program by the global WATER_* keywords.
		static bool IsWater(Dictionary<string, Entry> v) { foreach (var k in v.Keys) if (k.Length > 1 && k[0] == 'w' && char.IsDigit(k[1])) return true; return false; }
		static bool WaterVariant(Dictionary<string, Entry> v, Shader sh, out string key, out Entry e)
		{
			string kw = (Shader.IsKeywordEnabled("WATER_REFLECTIVE") ? "r" : "s") + "_"
				+ (Shader.IsKeywordEnabled("WATER_EDGEBLEND_ON") ? "eon" : "eoff") + "_"
				+ (Shader.IsKeywordEnabled("WATER_VERTEX_DISPLACEMENT_ON") ? "don" : "doff");
			int limit = int.MaxValue;
			if (sh != null && sh.maximumLOD > 0) limit = Math.Min(limit, sh.maximumLOD);
			if (Shader.globalMaximumLOD > 0) limit = Math.Min(limit, Shader.globalMaximumLOD);
			if (QualitySettings.maximumLODLevel > 0) limit = Math.Min(limit, QualitySettings.maximumLODLevel);
			key = null; e = null; int best = -1, lowest = int.MaxValue; string lowKey = null;
			foreach (var kv in v)
			{
				if (!kv.Key.EndsWith("_" + kw)) continue;
				int l = kv.Value.Lod;
				if (l <= limit && l > best) { best = l; key = kv.Key; e = kv.Value; }
				if (l < lowest) { lowest = l; lowKey = kv.Key; }
			}
			if (e == null) { if (lowKey == null) return false; key = lowKey; e = v[lowKey]; }
			return true;
		}
		internal static bool Has(string unityShader) { if (s_Index == null) Load(); return s_Index.ContainsKey(unityShader); }

		/// Unity's LOD limit: Shader.maximumLOD and globalMaximumLOD override QualitySettings.maximumLODLevel; 0 = no limit.
		/// The generated shader is the first (highest-LOD) SubShader of the Unity shader, so exceeding the limit means Unity
		/// would pick a lower SubShader (not generated yet) or render the Fallback; we skip the generated material.
		internal static bool LodExceeded(Shader s)
		{
			if (s == null || s_Index == null && !Has(s.m_Name)) return false;
			if (!s_Index.TryGetValue(s.m_Name ?? "", out var variants)) return false;
			int limit = int.MaxValue;
			if (s.maximumLOD > 0) limit = Math.Min(limit, s.maximumLOD);
			if (Shader.globalMaximumLOD > 0) limit = Math.Min(limit, Shader.globalMaximumLOD);
			if (QualitySettings.maximumLODLevel > 0) limit = Math.Min(limit, QualitySettings.maximumLODLevel);
			if (limit == int.MaxValue) return false;
			int lod = int.MaxValue; foreach (var e in variants.Values) lod = Math.Min(lod, e.Lod);
			return lod > limit;
		}

		internal static G.ShaderMaterial Build(Material um, Renderer r, bool lightmapped, Texture lightmap)
		{
			long t0 = LoadTiming.Start();
			try { return BuildInner(um, r, lightmapped, lightmap); }
			finally { LoadTiming.Stop("generated material build (ShaderMaterial + uniforms)", t0); }
		}
		static G.ShaderMaterial BuildInner(Material um, Renderer r, bool lightmapped, Texture lightmap)
		{
			if (s_Index == null) Load();
			if (!s_Index.TryGetValue(um.shader?.m_Name ?? "", out var variants)) return null;
			string key; Entry e;
			if (IsWater(variants))
			{
				if (!WaterVariant(variants, um.shader, out key, out e)) return null;
			}
			else
			{
				key = lightmapped ? "lm" : "nolm";
				// SOFTPARTICLES_ON when the quality level has soft particles (Unity: deferred always has the depth texture)
				if (!lightmapped && QualitySettings.softParticles && variants.ContainsKey("soft")) key = "soft";
				if (!variants.TryGetValue(key, out e) && !variants.TryGetValue("nolm", out e)) return null;
			}
			e.Shader ??= G.GD.Load<G.Shader>(e.Path);
			var m = new G.ShaderMaterial { Shader = e.Shader };
			m.SetMeta(SN.Of("cw_gen_variant"), key);
			if (CW.CWBoot.DebugMode && s_Missing.Add("variant:" + um.shader?.m_Name + ":" + key)) G.GD.Print($"[gen] {um.shader?.m_Name} -> {key} ({e.Path})");
			// Unity draw order for transparent queues (material renderQueue overrides the shader's Queue tag)
			int queue = um.m_CustomRenderQueue >= 0 ? um.m_CustomRenderQueue : e.Queue;
			if (queue >= 2500) m.RenderPriority = Math.Clamp((queue - 3000) / 10, -128, 127);
			if (e.NextPaths.Count > 0)
			{
				// the passes after the first, same uniforms: pass 2 of a blend mode split in two (e.g. One OneMinusSrcColor),
				// or a chain of Unity passes (gen_alpha_mask_chain), each drawn after the one before it
				e.NextShaders ??= e.NextPaths.Select(G.GD.Load<G.Shader>).ToList();
				var prev = m;
				foreach (var sh in e.NextShaders)
				{
					var np = new G.ShaderMaterial { Shader = sh, RenderPriority = Math.Min(127, prev.RenderPriority + 1) };
					np.SetMeta(SN.Of("cw_gen_variant"), key);
					prev.NextPass = np; prev = np;
				}
			}
			Fill(m, um, r, lightmapped, lightmap);
			return m;
		}

		// ---- REWRITE 1.4: renderers share one ShaderMaterial when everything Fill writes for them is the same: the Unity
		// material (Unity's sharedMaterial; a renderer.material copy is its own Material), the variant inputs, and the
		// per-renderer uniforms (u_layer, u_lightmap_st). Godot's instance uniforms would avoid the last part, but the
		// Compatibility renderer keeps them in one 64 KB buffer (4096 slots on this hardware) and a level has more renderers.
		// Shaders with u_radius (fixed-function lights) are not shared: Fill re-reads the renderer's bounds on every refill.
		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Material, Dictionary<(bool, G.Texture, bool, int, Vector4), G.ShaderMaterial>> s_Shared = new();
		static readonly Dictionary<G.Shader, bool> s_UsesRadius = new();
		internal static int SharedBuilt, SharedReused, Unshared;
		static bool UsesRadius(G.ShaderMaterial m)
		{
			for (var x = m; x != null; x = x.NextPass as G.ShaderMaterial)
			{
				if (x.Shader == null) continue;
				if (!s_UsesRadius.TryGetValue(x.Shader, out var u)) s_UsesRadius[x.Shader] = u = x.Shader.Code.Contains("unity_ff_common") || x.Shader.Code.Contains("u_radius");
				if (u) return true;
			}
			return false;
		}
		internal static G.ShaderMaterial Shared(Material um, Renderer r, bool lightmapped, Texture lightmap, bool lmFromUv1)
		{
			var map = s_Shared.GetOrCreateValue(um);
			var st = lightmapped && lightmap?.GodotTexture != null ? (r?.lightmapTilingOffset ?? new Vector4(1, 1, 0, 0)) : new Vector4(1, 1, 0, 0);
			var key = (lightmapped, lightmap?.GodotTexture, lmFromUv1, r?.gameObject.layer ?? 0, st);
			if (map.TryGetValue(key, out var m) && m != null && G.GodotObject.IsInstanceValid(m)) { SharedReused++; return m; }
			m = Build(um, r, lightmapped, lightmap);
			if (m == null) return null;
			if (lmFromUv1)
			{
				m.SetShaderParameter(SN.Of("lightmap_from_uv1"), true);
				m.SetShaderParameter(SN.Of("u_lm_from_uv1"), true);   // Unity: a mesh without UV2 is lightmapped with UV1
			}
			if (UsesRadius(m)) { Unshared++; return m; }
			m.SetMeta(SN.Of("cw_shared"), true);
			map[key] = m; SharedBuilt++;
			return m;
		}

		/// Unity reads Shader.SetGlobal* values at draw time for properties a material does not set itself. Every generated
		/// material uniform that fell back to a global is remembered, and a later SetGlobal* pushes the new value to it
		/// (StartData changes _WeaponScale with the weapon aspect after the weapon materials were filled).
		static readonly Dictionary<string, List<(WeakReference<G.ShaderMaterial> m, string u, string kind)>> s_GlobalUsers = new();
		static bool WatchGlobal(string name, G.ShaderMaterial m, string u, string kind)
		{
			if (!s_GlobalUsers.TryGetValue(name, out var l)) s_GlobalUsers[name] = l = new();
			foreach (var x in l) if (x.u == u && x.m.TryGetTarget(out var mm) && mm == m) return true;
			l.Add((new WeakReference<G.ShaderMaterial>(m), u, kind));
			return true;
		}
		internal static List<(G.ShaderMaterial m, string u)> GlobalUsers(string name) =>
			s_GlobalUsers.TryGetValue(name, out var l) ? l.Select(x => (x.m.TryGetTarget(out var mm) ? mm : null, x.u)).Where(x => x.Item1 != null && G.GodotObject.IsInstanceValid(x.Item1)).ToList() : new();
		internal static void OnGlobalChanged(string name, object value)
		{
			if (!s_GlobalUsers.TryGetValue(name, out var l)) return;
			l.RemoveAll(x => !x.m.TryGetTarget(out var mm) || !G.GodotObject.IsInstanceValid(mm));
			foreach (var (wm, u, kind) in l)
			{
				if (!wm.TryGetTarget(out var m)) continue;
				switch (value)
				{
					case float f when kind == "float": m.SetShaderParameter(SN.Of(u), f); break;
					case float f when kind == "vec": m.SetShaderParameter(SN.Of(u), new G.Vector4(f, 0, 0, 0)); break;
					case Vector4 v when kind == "vec": m.SetShaderParameter(SN.Of(u), new G.Vector4(v.x, v.y, v.z, v.w)); break;
					case Color c when kind == "vec": m.SetShaderParameter(SN.Of(u), new G.Vector4(c.r, c.g, c.b, c.a)); break;
					case Texture t when kind == "tex" && t.GodotTexture != null: m.SetShaderParameter(SN.Of(u), t.GodotTexture); break;
					case Cubemap cm when kind == "cube" && cm.m_GodotCube != null: m.SetShaderParameter(SN.Of(u), cm.m_GodotCube); break;
				}
			}
		}
		/// materials whose texture uniform holds a RenderTexture that had no Godot texture yet when they were filled. The
		/// scope lens (CW FX/OpticSightW: _CamTex = the optic camera's optic_texture) is built before the optic camera
		/// renders for the first time, so it kept the placeholder texture: a flat gray lens instead of the magnified view.
		/// Keyed by the material's Godot instance id (a weak reference to the C# wrapper dies with the wrapper while the material
		/// lives on, held by the mesh) and uniform: a material refilled every frame (Material.Changed) keeps one entry.
		static readonly Dictionary<(ulong m, string u), RenderTexture> s_PendingRT = new();
		/// CameraBridge: `rt` has its viewport texture now; bind it where a material was waiting for it
		internal static void OnRenderTextureReady(RenderTexture rt)
		{
			lock (s_PendingRT)
				foreach (var (k, prt) in s_PendingRT.ToList())
				{
					if (G.GodotObject.InstanceFromId(k.m) is not G.ShaderMaterial m) { s_PendingRT.Remove(k); continue; }
					if (prt != rt) continue;
					if (rt.GodotTexture != null) m.SetShaderParameter(SN.Of(k.u), rt.GodotTexture);
					s_PendingRT.Remove(k);
				}
		}
		/// (re)apply the Unity material's values to a generated ShaderMaterial (also on Material.Changed at runtime)
		internal static void Fill(G.ShaderMaterial m, Material um, Renderer r, bool lightmapped, Texture lightmap)
		{
			for (var x = m.NextPass as G.ShaderMaterial; x != null; x = x.NextPass as G.ShaderMaterial) FillOne(x, um, r, lightmapped, lightmap);
			FillOne(m, um, r, lightmapped, lightmap);
		}
		static void FillOne(G.ShaderMaterial m, Material um, Renderer r, bool lightmapped, Texture lightmap)
		{
			if (!s_Index.TryGetValue(um.shader?.m_Name ?? "", out var variants)) return;
			string key = m.HasMeta(SN.Of("cw_gen_variant")) ? (string)m.GetMeta(SN.Of("cw_gen_variant")) : (lightmapped ? "lm" : "nolm");
			if (!variants.TryGetValue(key, out var e) && !variants.TryGetValue("nolm", out e)) return;
			foreach (var (u, (kind, name)) in e.Uniforms)
			{
				switch (kind)
				{
					case "tex": case "cube":
					{
						if (name == "_CameraDepthTexture") break;   // hint_depth_texture: bound by the engine
						var own = um.GetTexture(name); if (own == null) WatchGlobal(name, m, u, kind);
						var t = own ?? Material.Global(name) as Texture;
						if (kind == "cube" && t is Cubemap cm && cm.m_GodotCube != null) m.SetShaderParameter(SN.Of(u), cm.m_GodotCube);
						else if (kind == "tex" && t?.GodotTexture != null) m.SetShaderParameter(SN.Of(u), t.GodotTexture);
						else
						{
							m.SetShaderParameter(SN.Of(u), kind == "cube" ? DefaultCube() : DefaultTex(e.Props.TryGetValue(name, out var pd) && pd.GetArrayLength() > 1 ? pd[1].GetString() : "white"));
							// a camera's RenderTexture gets its Godot texture when that camera first renders (CameraBridge.
							// EnsureTargetViewport), usually after its material was built: bind it then (OnRenderTextureReady)
							if (kind == "tex" && t is RenderTexture prt) lock (s_PendingRT) s_PendingRT[(m.GetInstanceId(), u)] = prt;
						}
						break;
					}
					case "clamp": m.SetShaderParameter(SN.Of(u), um.GetTexture(name) is Texture ct && ct.wrapMode == TextureWrapMode.Clamp); break;
					case "float":
						if (um.m_Props.TryGetValue(name, out var fv) && fv is float f) m.SetShaderParameter(SN.Of(u), f);
						else { WatchGlobal(name, m, u, kind); if (Material.Global(name) is float gf) m.SetShaderParameter(SN.Of(u), gf); }
						break;
					case "vec":
						if (name.EndsWith("_ST"))
						{
							string tn = name.Substring(0, name.Length - 3);
							if (um.m_TexST.TryGetValue(tn, out var st)) m.SetShaderParameter(SN.Of(u), new G.Vector4(st.scale.x, st.scale.y, st.offset.x, st.offset.y));
						}
						else if (um.m_Props.TryGetValue(name, out var vv) || (WatchGlobal(name, m, u, kind) && (vv = Material.Global(name)) != null))
						{
							if (vv is Color c) m.SetShaderParameter(SN.Of(u), new G.Vector4(c.r, c.g, c.b, c.a));
							else if (vv is Vector4 v4) m.SetShaderParameter(SN.Of(u), new G.Vector4(v4.x, v4.y, v4.z, v4.w));
							else if (vv is float vf) m.SetShaderParameter(SN.Of(u), new G.Vector4(vf, 0, 0, 0));
						}
						break;
				}
			}
			m.SetShaderParameter(SN.Of("u_layer"), r?.gameObject.layer ?? 0);
			if (r?.m_Godot is G.VisualInstance3D vi && G.GodotObject.IsInstanceValid(vi))
			{
				var bb = vi.GetAabb(); var sc = vi.GlobalTransform.Basis.Scale;
				m.SetShaderParameter(SN.Of("u_radius"), bb.Size.Length() * 0.5f * Mathf.Max(Mathf.Abs(sc.X), Mathf.Max(Mathf.Abs(sc.Y), Mathf.Abs(sc.Z))));
			}
			m.SetShaderParameter(SN.Of("u_lightmapped"), lightmapped);
			if (lightmapped && lightmap?.GodotTexture != null)
			{
				m.SetShaderParameter(SN.Of("u_lightmap"), lightmap.GodotTexture);
				var lt = r?.lightmapTilingOffset ?? new Vector4(1, 1, 0, 0);   // no renderer (terrain details): whole lightmap
				m.SetShaderParameter(SN.Of("u_lightmap_st"), new G.Vector4(lt.x, lt.y, lt.z, lt.w));
			}
		}
	}
}
