using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Binds loaded Unity objects to the AssetRipper (patched) glbs and drives Godot-side rendering objects.
	internal static partial class SceneVisuals
	{
		static readonly G.Shader s_ParticleVertexLitShader = G.GD.Load<G.Shader>("res://shaders/unity_particle_vertexlit.gdshader");
		static readonly G.Shader s_LightmapShader = G.GD.Load<G.Shader>("res://shaders/unity_legacy_lm.gdshader");
		static readonly G.Shader s_AlphaShader = G.GD.Load<G.Shader>("res://shaders/unity_legacy_alpha.gdshader");
		static readonly G.Shader s_ParticleAddShader = G.GD.Load<G.Shader>("res://shaders/unity_particle_add.gdshader");
		static readonly HashSet<string> s_Unknown = new();
		/// Unity shaders the legacy uber shader reproduces (diffuse / bumped / reflective / CW p0 fresnel, opaque, cutout, blended).
		/// Specular highlights of the LIGHTMAP_OFF variants are not ported yet; everything else falls back to StandardMaterial3D.
		static bool LegacyShaderKnown(string sh)
		{
			if (sh.StartsWith("p0/")) return !sh.Contains("AWH");
			string b = sh.StartsWith("Transparent/Cutout/") ? sh.Substring(19) : sh.StartsWith("Transparent/") ? sh.Substring(12)
				: sh.StartsWith("Legacy Shaders/") ? sh.Substring(15) : sh;
			if (b.StartsWith("Reflective/")) b = b.Substring(11);
			return b is "Diffuse" or "Bumped Diffuse" or "Specular" or "Bumped Specular" or "VertexLit" or "Lightmapped/Diffuse";
		}
		internal static readonly List<Texture2D> Lightmaps = new();

		// ------------------------------------------------------------ scenes
		internal static void Bind(string jsonRel, List<GameObject> roots)
		{
			// data path "Scenes/buildplayer-bay7.unity.json" -> res://assets/scenes/buildplayer-bay7.glb
			string stem = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(jsonRel));
			string glb = $"res://assets/scenes/{stem}.glb";
			if (jsonRel.StartsWith("maps/")) glb = $"res://assets/maps/{jsonRel.Split('/')[1]}/{stem}.glb";   // import_map.py
			if (!G.ResourceLoader.Exists(glb)) { glb = $"res://assets/scenes/{stem.Replace("buildplayer-", "")}.glb"; if (!G.ResourceLoader.Exists(glb)) { CW.Port.Log.Warning("no glb for scene " + stem); return; } }
			var inst = G.GD.Load<G.PackedScene>(glb).Instantiate<G.Node3D>();
			UnityRuntime.WorldRoot.AddChild(inst);
			foreach (var r in roots)
			{
				var gnode = inst.GetChildren().OfType<G.Node3D>().FirstOrDefault(n => n.Name == SceneBridge.SafeName(r.name) || n.Name == r.name);
				if (gnode == null) { CW.Port.Log.Warning($"scene root {r.name} not in {glb}"); continue; }
				// the glb root node sits at the scene root (patched AssetRipper keeps the root TRS)
				BindTree(r.transform, gnode);
				r.transform.SortChildNodes();
			}
			foreach (var r in roots) foreach (var t in r.transform.SelfAndDescendants(true)) SetupRenderers(t.gameObject);
			foreach (var r in roots) foreach (var pj in r.GetComponentsInChildren<Projector>(true)) SetupProjector(pj);
			foreach (var r in roots) foreach (var te in r.GetComponentsInChildren<Terrain>(true)) SetupTerrain(te, jsonRel);
		}

	}
}
