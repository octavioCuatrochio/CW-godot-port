using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	internal static partial class SceneVisuals
	{
		// ------------------------------------------------------------ renderers & materials
		static readonly HashSet<string> s_Hide = new(CW.Dev.DevFlags.Hide.Split(',', StringSplitOptions.RemoveEmptyEntries));
		static readonly string s_SB = CW.Dev.DevFlags.StaticBatch;
		static bool StaticBatchOn(string name) => s_SB == null || s_SB == "1" || s_SB.Split(',').Contains(name);   // on by default; CW_STATIC_BATCH=0 (or a name list) restricts it
		internal static void SetupRenderers(GameObject go)
		{
			foreach (var r in go.m_Components.OfType<Renderer>())
			{
				G.GeometryInstance3D gi = null;
				// skinned instances live under the Skeleton3D of the renderer's bones; the renderer's own GameObject may itself
				// be a bone (bay7 crane 'Bone01', weapons 'Weapons_Root'), which has no node of its own
				if (r is SkinnedMeshRenderer)
				{
					gi = FindSkinnedInstance(r);
					if (gi == null && CW.CWBoot.DebugMode) CW.Port.Log.Warning($"[SceneVisuals] skinned '{go.name}' (root {go.transform.root.name}) has no Godot instance; from {string.Join(" < ", new System.Diagnostics.StackTrace(1).GetFrames().Take(4).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name))}");
				}
				else if (r is MeshRenderer && r.m_SubsetIndices.Length > 0 && StaticBatchOn(go.name) && go.GetComponent<MeshFilter>()?.sharedMesh is Mesh um
					&& um.m_AllSubMeshes is { } cm && r.m_SubsetIndices.All(i => i >= 0 && i < cm.Count) && UnityRuntime.WorldRoot != null)
				{
					// Unity static batching: the renderer draws these submeshes of the combined mesh, whose vertices, normals and
					// tangents Unity baked into world space at build time (normals by the inverse transpose), with an identity
					// object matrix. The scene glb's local copy of the object is hidden.
					var sb = new G.ArrayMesh();
					foreach (int i in r.m_SubsetIndices) sb.AddSurfaceFromArrays(cm[i].Item1, cm[i].Item2);
					var smi = new G.MeshInstance3D { Mesh = sb, Name = "StaticBatch_" + SceneBridge.SafeName(go.name) };
					UnityRuntime.WorldRoot.AddChild(smi);
					if (go.transform.m_Node is G.MeshInstance3D old)
					{
						old.Visible = false;
					}
					gi = smi;
				}
				else if (go.transform.m_Node is G.MeshInstance3D mi) gi = mi;
				else if (r is MeshRenderer && go.transform.m_Node is G.Node3D n3 && go.GetComponent<MeshFilter>()?.sharedMesh?.m_Godot is G.Mesh gm)
				{
					// the scene glb has no mesh here (built-in meshes such as Cube aren't in the map export): build it
					var mi2 = new G.MeshInstance3D { Mesh = gm, Name = "mesh" }; n3.AddChild(mi2); gi = mi2;
				}
				if (gi == null) continue;
				if (s_Hide.Contains(go.name)) { gi.Visible = false; continue; }   // dev: CW_HIDE=name1,name2 (A/B tests)
				r.m_Godot = gi;
				r.ApplyVisible();   // enabled && active && not LOD-culled
				RenderLayers.Apply(r);
				ApplyMaterials(r);
				r.MaterialsChanged += () => ApplyMaterials(r);
			}
		}
		static G.GeometryInstance3D FindSkinnedInstance(Renderer r)
		{
			// skinned instances are named after the renderer GameObject and live under the Skeleton3D of its bones
			var smr = (SkinnedMeshRenderer)r;
			if (BuiltSkinnedInstance(smr) is { } built) return Mark(built);   // converted scenes: BuildSkinned made it for this renderer
			var bone = smr.bones.FirstOrDefault(b => b != null && b.m_Skeleton != null);
			var sk = bone?.m_Skeleton;
			if (sk == null) return null;
			var free = sk.GetChildren().OfType<G.MeshInstance3D>().Where(m => m.GetMeta(SN.Of("cw_bound"), false).AsBool() == false).ToList();
			var found = free.FirstOrDefault(m => m.Name == SceneBridge.SafeName(r.gameObject.name)) ?? free.FirstOrDefault(m => SameBase(m.Name, r.gameObject.name));
			if (found == null && CW.CWBoot.DebugMode) CW.Port.Log.Warning($"[SceneVisuals] no skinned instance for '{r.gameObject.name}' under skeleton '{sk.Name}': [{string.Join(",", sk.GetChildren().Select(c => c.Name + ":" + c.GetClass() + (c.GetMeta(SN.Of("cw_bound"), false).AsBool() ? "(bound)" : "")))}] free={free.Count} same=[{string.Join(",", free.Select(m => SameBase(m.Name, r.gameObject.name)))}]");
			return found != null ? Mark(found) : null;
		}
		static G.MeshInstance3D Mark(G.MeshInstance3D m) { m.SetMeta(SN.Of("cw_bound"), true); return m; }

		internal static void ApplyMaterials(Renderer r)
		{
			r.m_GodotVersion++;   // ShadowCache: its Godot look is rebuilt
			if (r.m_Godot is not G.MeshInstance3D mi || mi.Mesh == null) return;
			if (r.m_Materials.Length > 0 && GeneratedShaders.LodExceeded(r.m_Materials[0]?.shader)) { mi.Visible = false; return; }
			int n = mi.Mesh.GetSurfaceCount();
			for (int s = 0; s < n; s++)
			{
				var um = s < r.m_Materials.Length ? r.m_Materials[s] : null;
				if (um == null) continue;
				bool noUv2 = mi.Mesh is G.ArrayMesh am && (am.SurfaceGetFormat(s) & G.Mesh.ArrayFormat.FormatTexUV2) == 0;
				var gm = GodotMaterial(um, r, mi.Mesh.SurfaceGetMaterial(s), noUv2);
				if (gm is G.ShaderMaterial sm && noUv2 && !sm.HasMeta(SN.Of("cw_shared")))
				{
					sm.SetShaderParameter(SN.Of("lightmap_from_uv1"), true);
					sm.SetShaderParameter(SN.Of("u_lm_from_uv1"), true);   // Unity: a mesh without UV2 is lightmapped with UV1
				}
				mi.SetSurfaceOverrideMaterial(s, gm);
				Watch(um, r);
			}
		}
		// Unity material property changes at runtime (SetTexture/SetColor/SetFloat... e.g. camouflage _DetailTex, fades):
		// generated shaders get their uniforms refilled in place, other materials are rebuilt for the renderer.
		static readonly HashSet<(Material, Renderer)> s_Watched = new();
		static void Watch(Material um, Renderer r)
		{
			if (!s_Watched.Add((um, r))) return;
			um.Changed += () =>
			{
				if (r.m_Godot is not G.MeshInstance3D mi || !G.GodotObject.IsInstanceValid(mi) || mi.Mesh == null) return;
				int idx = Array.IndexOf(r.m_Materials, um);
				if (idx < 0) return;
				if (mi.GetSurfaceOverrideMaterial(idx) is G.ShaderMaterial gm && gm.HasMeta(SN.Of("cw_gen_variant")) && GeneratedShaders.Has(um.shader?.m_Name ?? ""))
				{
					bool lm = (string)gm.GetMeta(SN.Of("cw_gen_variant")) == "lm";
					GeneratedShaders.Fill(gm, um, r, lm, lm && r.lightmapIndex >= 0 && r.lightmapIndex < Lightmaps.Count ? Lightmaps[r.lightmapIndex] : null);
				}
				else ApplyMaterials(r);
			};
		}
		/// Unity material -> Godot material. Lightmapped renderers use the exact port of Unity 3.5's lightmapped
		/// fragment program; others a standard material with the same texture/color/tiling.
		internal static G.Material GodotMaterial(Material um, Renderer r, G.Material imported, bool lmFromUv1 = false)
		{
			var main = um.GetTexture("_MainTex") as Texture; var st = um.m_TexST.TryGetValue("_MainTex", out var x) ? x : (Vector2.one, Vector2.zero);
			Color col = um.m_Props.ContainsKey("_Color") ? um.GetColor("_Color") : Color.white;
			bool lightmapped = r != null && r.lightmapIndex != 255 && r.lightmapIndex >= 0 && r.lightmapIndex < Lightmaps.Count;
			string sh = um.shader?.m_Name ?? "";
			// Deferred Lighting translation of the Unity shader (shaders/gen): exact compiled programs
			if (GeneratedShaders.Has(sh))
			{
				var gm = r != null ? GeneratedShaders.Shared(um, r, lightmapped, lightmapped ? Lightmaps[r.lightmapIndex] : null, lmFromUv1)
					: GeneratedShaders.Build(um, r, lightmapped, lightmapped ? Lightmaps[r.lightmapIndex] : null);
				if (gm != null) return gm;
			}
			if (sh == "Particles/VertexLit Blended")
			{
				var pv = new G.ShaderMaterial { Shader = s_ParticleVertexLitShader };
				pv.SetShaderParameter(SN.Of("main_tex"), main?.GodotTexture);
				pv.SetShaderParameter(SN.Of("main_tex_st"), new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				var ec = um.m_Props.ContainsKey("_EmisColor") ? um.GetColor("_EmisColor") : new Color(0.2f, 0.2f, 0.2f, 0f);
				pv.SetShaderParameter(SN.Of("emis_color"), new G.Vector4(ec.r, ec.g, ec.b, ec.a));
				return pv;
			}
			if (sh == "Particles/Additive")
			{
				var pm = new G.ShaderMaterial { Shader = s_ParticleAddShader };
				pm.SetShaderParameter(SN.Of("main_tex"), main?.GodotTexture);
				pm.SetShaderParameter(SN.Of("main_tex_st"), new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				var tc = um.m_Props.ContainsKey("_TintColor") ? um.GetColor("_TintColor") : new Color(0.5f, 0.5f, 0.5f, 0.5f);
				pm.SetShaderParameter(SN.Of("tint_color"), new G.Vector4(tc.r, tc.g, tc.b, tc.a));
				return pm;
			}
			if (LegacyShaderKnown(sh))
			{
				// shaders/unity_legacy*.gdshader: switches per Unity shader, from their compiled LIGHTMAP_ON / LIGHTMAP_OFF programs
				bool blend = sh.StartsWith("Transparent/") && !sh.Contains("Cutout");
				var m = new G.ShaderMaterial { Shader = blend ? s_AlphaShader : s_LightmapShader };
				if (blend && um.renderQueue > 0) m.RenderPriority = Math.Clamp((um.renderQueue - 3000) / 10, -128, 127);
				m.SetShaderParameter(SN.Of("main_tex"), main?.GodotTexture);
				m.SetShaderParameter(SN.Of("main_tex_st"), new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				m.SetShaderParameter(SN.Of("color"), new G.Vector4(col.r, col.g, col.b, col.a));
				m.SetShaderParameter(SN.Of("u_layer"), r?.gameObject.layer ?? 0);
				m.SetShaderParameter(SN.Of("use_lightmap"), lightmapped);
				if (lightmapped)
				{
					m.SetShaderParameter(SN.Of("lightmap"), Lightmaps[r.lightmapIndex].GodotTexture);
					var lt = r.lightmapTilingOffset; m.SetShaderParameter(SN.Of("lightmap_st"), new G.Vector4(lt.x, lt.y, lt.z, lt.w));
				}
				bool detailed = sh.Contains("Detailed") && lightmapped;   // p0/Detailed Bumped Specular: lightmapped variant = plain
				bool useBump = !detailed && sh.Contains("Bumped");
				bool cube = sh.Contains("Reflective");
				bool fresnel = sh.StartsWith("p0/") && !detailed && (cube || sh.Contains("Bumped Specular"));
				if (useBump && um.GetTexture("_BumpMap") is Texture bt && bt.GodotTexture != null)
				{
					m.SetShaderParameter(SN.Of("use_bump"), true); m.SetShaderParameter(SN.Of("bump_map"), bt.GodotTexture);
					var bst = um.m_TexST.TryGetValue("_BumpMap", out var b2) ? b2 : (Vector2.one, Vector2.zero);
					m.SetShaderParameter(SN.Of("bump_st"), new G.Vector4(bst.Item1.x, bst.Item1.y, bst.Item2.x, bst.Item2.y));
				}
				if (cube && um.GetTexture("_Cube") is Cubemap cm && cm.m_GodotCube != null)
				{
					m.SetShaderParameter(SN.Of("use_cube"), true); m.SetShaderParameter(SN.Of("cube"), cm.m_GodotCube);
					var rc = um.m_Props.ContainsKey("_ReflectColor") ? um.GetColor("_ReflectColor") : new Color(1, 1, 1, 0.5f);
					m.SetShaderParameter(SN.Of("reflect_color"), new G.Vector4(rc.r, rc.g, rc.b, rc.a));
				}
				if (fresnel)
				{
					m.SetShaderParameter(SN.Of("use_fresnel"), true);
					if (um.m_Props.ContainsKey("_SpecVals")) { var v = um.GetColor("_SpecVals"); m.SetShaderParameter(SN.Of("spec_vals"), new G.Vector4(v.r, v.g, v.b, v.a)); }
					if (um.m_Props.ContainsKey("_DefVals")) { var v = um.GetColor("_DefVals"); m.SetShaderParameter(SN.Of("def_vals"), new G.Vector4(v.r, v.g, v.b, v.a)); }
				}
				// specular of the LIGHTMAP_OFF (forward) programs: _SpecColor/_Shininess (+ _SpecPower on the p0 variants)
				if (!lightmapped && sh.Contains("Specular"))
				{
					m.SetShaderParameter(SN.Of("use_specular"), true);
					var sc = um.m_Props.ContainsKey("_SpecColor") ? um.GetColor("_SpecColor") : new Color(0.5f, 0.5f, 0.5f, 1f);
					m.SetShaderParameter(SN.Of("spec_color"), new G.Vector4(sc.r, sc.g, sc.b, sc.a));
					m.SetShaderParameter(SN.Of("shininess"), um.m_Props.TryGetValue("_Shininess", out var shv) && shv is float shf ? shf : 0.078125f);
					if (um.m_Props.TryGetValue("_SpecPower", out var spv) && spv is float spf) { m.SetShaderParameter(SN.Of("use_spec_power"), true); m.SetShaderParameter(SN.Of("spec_power"), spf); }
				}
				if (um.m_Props.TryGetValue("_IsFakePlayer", out var fk) && fk is float fkv && fkv < 0f) m.SetShaderParameter(SN.Of("fake_player_clip"), true);
			if (sh.Contains("Cutout") || sh.Contains("AlphaTest")) { m.SetShaderParameter(SN.Of("alpha_test"), true); m.SetShaderParameter(SN.Of("cutoff"), um.m_Props.TryGetValue("_Cutoff", out var co) ? (float)co : 0.5f); }
				return m;
			}
			if (s_Unknown.Add(sh)) G.GD.Print($"[visuals] shader '{sh}' not ported: StandardMaterial3D fallback ({um.name})");
			var sm = new G.StandardMaterial3D();
			if (main?.GodotTexture != null) sm.AlbedoTexture = main.GodotTexture;
			sm.AlbedoColor = new G.Color(col.r, col.g, col.b, col.a);
			sm.Uv1Scale = new G.Vector3(st.Item1.x, st.Item1.y, 1); sm.Uv1Offset = new G.Vector3(st.Item2.x, 1f - st.Item1.y - st.Item2.y, 0);
			var bump = um.GetTexture("_BumpMap"); if (bump?.GodotTexture != null) { sm.NormalEnabled = true; sm.NormalTexture = bump.GodotTexture; }
			string shader = um.shader?.m_Name ?? "";
			if (shader.Contains("Transparent")) sm.Transparency = shader.Contains("Cutout") ? G.BaseMaterial3D.TransparencyEnum.AlphaScissor : G.BaseMaterial3D.TransparencyEnum.Alpha;
			sm.Metallic = 0f; sm.Roughness = 1f;
			return sm;
		}

	}
}
