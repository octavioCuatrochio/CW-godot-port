using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace UnityEngine
{
	/// Binds loaded Unity objects to the AssetRipper (patched) glbs and drives Godot-side rendering objects.
	internal static class SceneVisuals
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
			if (!G.ResourceLoader.Exists(glb)) { glb = $"res://assets/scenes/{stem.Replace("buildplayer-", "")}.glb"; if (!G.ResourceLoader.Exists(glb)) { Debug.LogWarning("no glb for scene " + stem); return; } }
			var inst = G.GD.Load<G.PackedScene>(glb).Instantiate<G.Node3D>();
			UnityRuntime.WorldRoot.AddChild(inst);
			foreach (var r in roots)
			{
				var gnode = inst.GetChildren().OfType<G.Node3D>().FirstOrDefault(n => n.Name == SceneBridge.SafeName(r.name) || n.Name == r.name);
				if (gnode == null) { Debug.LogWarning($"scene root {r.name} not in {glb}"); continue; }
				// the glb root node sits at the scene root (patched AssetRipper keeps the root TRS)
				BindTree(r.transform, gnode);
			}
			foreach (var r in roots) foreach (var t in r.transform.SelfAndDescendants(true)) SetupRenderers(t.gameObject);
			foreach (var r in roots) foreach (var pj in r.GetComponentsInChildren<Projector>(true)) SetupProjector(pj);
			foreach (var r in roots) foreach (var te in r.GetComponentsInChildren<Terrain>(true)) SetupTerrain(te, jsonRel);
		}

		// ------------------------------------------------------------ terrain: AssetRipper's baked terrain mesh + splat shader
		static readonly G.Shader s_TerrainShader = G.GD.Load<G.Shader>("res://shaders/unity_terrain.gdshader");
		/// The exported terrain mesh has no normals (glTF importers then make flat ones): Unity's terrain uses its heightmap
		/// normals (Sobel of the heightmap). Vertex (x, z) grid index from the terrain-local position (glTF x is mirrored).
		static bool s_SobelChecked;
		/// Development check of TerrainData.CalculateNormalSobel against central differences of the heightmap (the surface
		/// the mesh approximates): sign and slope scale must agree; parity with the original needs a capture (PLAN B4).
		static void CheckSobel(TerrainData td)
		{
			if (s_SobelChecked || !CW.CWBoot.DebugMode || td.heightmapWidth < 3 || td.m_Heights == null) return;
			s_SobelChecked = true;
			float maxd = 0f; int n = 0;
			for (int gz = 1; gz < td.heightmapHeight - 1; gz += 7)
				for (int gx = 1; gx < td.heightmapWidth - 1; gx += 7)
				{
					var sn = td.CalculateNormalSobel(gx, gz);
					float sx = td.heightmapScale.x, sz = td.heightmapScale.z;
					float hl = td.GetHeight(gx - 1, gz), hr = td.GetHeight(gx + 1, gz), hd = td.GetHeight(gx, gz - 1), hu = td.GetHeight(gx, gz + 1);
					var fd = new Vector3(-(hr - hl) / (2f * sx), 1f, -(hu - hd) / (2f * sz)).normalized;
					maxd = Mathf.Max(maxd, Vector3.Angle(sn, fd)); n++;
				}
			Debug.Log($"[terrain] '{td.name}' Sobel vs finite-difference normals: max {maxd:F2} deg over {n} samples");
		}
		static void FixTerrainNormals(List<G.MeshInstance3D> mis, TerrainData td)
		{
			CheckSobel(td);
			foreach (var mi in mis)
			{
				if (mi.Mesh is not G.ArrayMesh am) continue;
				var nm = new G.ArrayMesh();
				for (int si = 0; si < am.GetSurfaceCount(); si++)
				{
					var arr = am.SurfaceGetArrays(si);
					var vs = arr[(int)G.Mesh.ArrayType.Vertex].AsVector3Array();
					var ns = new G.Vector3[vs.Length];
					float maxErr = 0f, maxErrT = 0f; int bad = 0;
					for (int vi = 0; vi < vs.Length; vi++)
					{
						int gx = Mathf.RoundToInt(-vs[vi].X / td.heightmapScale.x), gz = Mathf.RoundToInt(vs[vi].Z / td.heightmapScale.z);
						if (CW.CWBoot.DebugMode && gx >= 0 && gz >= 0 && gx < td.heightmapWidth && gz < td.heightmapHeight)
						{
							float e = Mathf.Abs(vs[vi].Y - td.GetHeight(gx, gz)); maxErr = Mathf.Max(maxErr, e); if (e > 0.5f) bad++;
							maxErrT = Mathf.Max(maxErrT, Mathf.Abs(vs[vi].Y - td.GetHeight(gz, gx)));   // the other axis order, for comparison
						}
						var un = td.CalculateNormalSobel(gx, gz);
						ns[vi] = new G.Vector3(-un.x, un.y, un.z);
					}
					if (CW.CWBoot.DebugMode && si == 0) Debug.Log($"[terrain] '{td.name}' mesh vs heightmap: max |dy| {maxErr:F3} m ({bad} vertices > 0.5 m) over {vs.Length} vertices; swapped axes would give {maxErrT:F3} m");
					arr[(int)G.Mesh.ArrayType.Normal] = ns;
					arr[(int)G.Mesh.ArrayType.Tangent] = default;
					nm.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
				}
				mi.Mesh = nm;
			}
		}
		static G.ArrayMesh BuildTerrainMesh(TerrainData td)
		{
			int w = td.heightmapWidth, h = td.heightmapHeight; var sc = td.heightmapScale;
			var vs = new G.Vector3[w * h]; var uv = new G.Vector2[w * h];
			for (int gx = 0; gx < w; gx++)
				for (int gz = 0; gz < h; gz++)
				{
					int i = gx * h + gz;
					vs[i] = new G.Vector3(-gx * sc.x, td.GetHeight(gx, gz), gz * sc.z);
					uv[i] = new G.Vector2(gx / (float)(w - 1), gz / (float)(h - 1));
				}
			var idx = new int[(w - 1) * (h - 1) * 6]; int k = 0;
			for (int gx = 0; gx < w - 1; gx++)
				for (int gz = 0; gz < h - 1; gz++)
				{
					int a = gx * h + gz, b = a + 1, c = a + h, d = c + 1;   // b = z+1, c = x+1 (same winding as the glb's first triangle)
					idx[k++] = a; idx[k++] = b; idx[k++] = c; idx[k++] = c; idx[k++] = b; idx[k++] = d;
				}
			var arr = new G.Collections.Array(); arr.Resize((int)G.Mesh.ArrayType.Max);
			arr[(int)G.Mesh.ArrayType.Vertex] = vs; arr[(int)G.Mesh.ArrayType.TexUV] = uv; arr[(int)G.Mesh.ArrayType.Index] = idx;
			var m = new G.ArrayMesh { ResourceName = td.name };
			m.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
			return m;
		}
		static void SetupTerrain(Terrain te, string jsonRel)
		{
			var td = te.terrainData; if (td == null) return;
			G.Node3D inst;
			if (td.m_Heights != null && td.heightmapWidth > 1 && td.heightmapHeight > 1)
			{
				// Unity builds the terrain mesh from the heightmap at runtime; AssetRipper's exported terrain mesh is transposed
				// (it matches the z-major reading of the x-major serialized heightmap: max error 0.000 m vs 16 m on interchange),
				// so the mesh is built here from TerrainData, in the same layout as that glb (vertex grid z-fastest, UV =
				// (x/size.x, z/size.z) unflipped, Godot x = -Unity x).
				inst = new G.Node3D { Name = td.name };
				inst.AddChild(new G.MeshInstance3D { Name = td.name, Mesh = BuildTerrainMesh(td) });
			}
			else
			{
				string glb = jsonRel.StartsWith("maps/") ? $"res://assets/maps/{jsonRel.Split('/')[1]}/{td.name}.glb" : $"res://assets/scenes/{td.name}.glb";
				if (!G.ResourceLoader.Exists(glb)) { Debug.LogWarning("no terrain glb " + glb); return; }
				inst = G.GD.Load<G.PackedScene>(glb).Instantiate<G.Node3D>();
			}
			// Unity terrains use only the GameObject's position: rotation and scale are ignored (old_sawmill's Terrain object is
			// rotated 5.35 deg about x). The mesh is terrain-local (already in the bridge's mirrored axes).
			inst.TopLevel = true;
			inst.Transform = new G.Transform3D(G.Basis.Identity, Transform.ToGodot(te.transform.position)) * inst.Transform;
			SceneBridge.EnsureNode(te.transform).AddChild(inst);
			var size = td.size;
			TerrainDetails.Setup(te, inst);   // grass / detail meshes (Unity 4 DetailRenderer)
			// Unity 4 Terrain.materialTemplate: the custom material (AdditiveReplacer's snow terrain) replaces the splat shaders.
			if (te.materialTemplate != null)
			{
				FixTerrainNormals(inst.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>().ToList(), td);
				void BindTemplate()
				{
					var um = te.materialTemplate;
					var gm = um != null ? GodotMaterial(um, null, null) : null;
					if (gm == null) return;
					foreach (var mi in inst.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>())
					{
						mi.MaterialOverride = gm;
						mi.Layers = RenderLayersBit(te.gameObject.layer) | (te.castShadows ? RenderLayers.CasterBits : 0u);
					}
				}
				BindTemplate();
				te.MaterialTemplateChanged += BindTemplate;
				te.LightmapChanged += BindTemplate;
				return;
			}
			if (GeneratedShaders.Has("Nature/Terrain/Diffuse") && td.m_Alphamaps.Length > 0 && td.m_Alphamaps[0]?.GodotTexture != null && td.splatPrototypes.Length <= 4)
			{
				// Unity's own terrain shader (first pass), set up the way Unity 4's TerrainRenderer does: _Control = alphamap 0,
				// _SplatN with scale size/tileSize and offset tileOffset/tileSize. The alphamap is stored bottom-up (raw Unity
				// rows); the generated programs sample top-down images like every other texture, so it is flipped here.
				var um = new Material(Shader.Find("Nature/Terrain/Diffuse")) { name = "TerrainFirstPass" };
				var ci = td.m_Alphamaps[0].GodotTexture.GetImage(); ci.FlipY();
				um.SetTexture("_Control", new Texture2D(ci.GetWidth(), ci.GetHeight()) { m_Godot = G.ImageTexture.CreateFromImage(ci), wrapMode = TextureWrapMode.Clamp, name = "alphamap0" });
				for (int i = 0; i < td.splatPrototypes.Length; i++)
				{
					var sp = td.splatPrototypes[i];
					float tx = Math.Max(sp.tileSize.x, 1e-4f), ty = Math.Max(sp.tileSize.y, 1e-4f);
					um.SetTexture("_Splat" + i, sp.texture);
					um.SetTextureScale("_Splat" + i, new Vector2(size.x / tx, size.z / ty));
					um.SetTextureOffset("_Splat" + i, new Vector2(sp.tileOffset.x / tx, sp.tileOffset.y / ty));
				}
				var mis = inst.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>().ToList();
				FixTerrainNormals(mis, td);
				void Bind()
				{
					bool lm = te.lightmapIndex >= 0 && te.lightmapIndex < 254 && te.lightmapIndex < Lightmaps.Count && Lightmaps[te.lightmapIndex] != null;
					var gm = GeneratedShaders.Build(um, null, lm, null);
					if (gm == null) return;
					gm.SetShaderParameter("u_layer", te.gameObject.layer);
					gm.SetShaderParameter("u_lm_from_uv1", true);   // terrain mesh: one UV set (Unity lightmaps terrain with it)
					if (lm)
					{
						gm.SetShaderParameter("u_lightmap", Lightmaps[te.lightmapIndex].GodotTexture);
						gm.SetShaderParameter("u_lightmap_st", new G.Vector4(1, 1, 0, 0));   // Unity 4 terrain: whole lightmap
					}
					foreach (var mi in mis) { mi.MaterialOverride = gm; mi.Layers = RenderLayersBit(te.gameObject.layer) | (te.castShadows ? RenderLayers.CasterBits : 0u); }
				}
				Bind(); te.LightmapChanged += Bind;
				return;
			}
			var m = new G.ShaderMaterial { Shader = s_TerrainShader };
			for (int i = 0; i < Math.Min(4, td.splatPrototypes.Length); i++)
			{
				var sp = td.splatPrototypes[i];
				if (sp.texture?.GodotTexture != null) m.SetShaderParameter("splat" + i, sp.texture.GodotTexture);
				float tx = Math.Max(sp.tileSize.x, 1e-4f), ty = Math.Max(sp.tileSize.y, 1e-4f);
				m.SetShaderParameter($"splat{i}_st", new G.Vector4(size.x / tx, size.z / ty, sp.tileOffset.x / tx, sp.tileOffset.y / ty));
			}
			if (td.m_Alphamaps.Length > 0 && td.m_Alphamaps[0]?.GodotTexture != null) m.SetShaderParameter("control_tex", td.m_Alphamaps[0].GodotTexture);
			if (td.splatPrototypes.Length > 4) Debug.LogWarning($"terrain {td.name}: {td.splatPrototypes.Length} splats, only the first 4 drawn");
			void Lm()
			{
				bool lm = te.lightmapIndex >= 0 && te.lightmapIndex < 254 && te.lightmapIndex < Lightmaps.Count && Lightmaps[te.lightmapIndex] != null;
				m.SetShaderParameter("use_lightmap", lm);
				if (lm) m.SetShaderParameter("lightmap", Lightmaps[te.lightmapIndex].GodotTexture);
			}
			Lm(); te.LightmapChanged += Lm;
			foreach (var mi in inst.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>())
			{
				mi.MaterialOverride = m;
				var go = te.gameObject; mi.Layers = RenderLayersBit(go.layer);
			}
		}
		static uint RenderLayersBit(int unityLayer) => RenderLayers.MaskForLayer(unityLayer);
		static void BindTree(Transform t, G.Node3D node)
		{
			t.BindNode(node, readFromNode: false);
			node.Visible = t.gameObject.m_ActiveSelf;
			// match children by name; same-name siblings in order
			var gch = node.GetChildren().OfType<G.Node3D>().ToList();
			// glTF keeps Unity's child order, but Godot's importer renames same-name siblings (Cube, Cube2, ...):
			// bind by position when the child lists line up (each Godot name = the Unity name, optionally + a number)
			var plain = gch.Where(x => x is not G.Skeleton3D).ToList();
			if (plain.Count == t.m_Children.Count && t.m_Children.Count > 0 &&
				t.m_Children.Select((c, i) => SameBase(plain[i].Name, c.gameObject.name)).All(ok => ok))
			{
				for (int i = 0; i < plain.Count; i++) BindTree(t.m_Children[i], plain[i]);
				return;
			}
			var used = new HashSet<G.Node3D>();
			foreach (var c in t.m_Children)
			{
				string n = SceneBridge.SafeName(c.gameObject.name);
				var g = gch.FirstOrDefault(x => !used.Contains(x) && (x.Name == n || x.Name == c.gameObject.name) && !(x is G.Skeleton3D))
					?? gch.FirstOrDefault(x => !used.Contains(x) && !(x is G.Skeleton3D) && SameBase(x.Name, c.gameObject.name));
				if (g != null) { used.Add(g); BindTree(c, g); continue; }
				// bones: Godot turned joint nodes into a Skeleton3D under this node
				foreach (var sk in gch.OfType<G.Skeleton3D>())
					if (BindBones(c, sk)) { break; }
			}
		}
		static bool SameBase(string godotName, string unityName)
		{
			string a = SceneBridge.SafeName(unityName);
			if (godotName == a || godotName == unityName) return true;
			if (!godotName.StartsWith(a, System.StringComparison.Ordinal)) return false;
			// separators: Godot's "_"/none, and \x01 = the temporary unique-name suffix of the AssetRipper fork's skinned-mesh export
			var rest = godotName.Substring(a.Length).TrimStart('_', '\x01');
			return rest.Length > 0 && rest.All(char.IsDigit);
		}
		static bool BindBones(Transform t, G.Skeleton3D sk)
		{
			// Godot's glTF importer makes node (and so bone) names unique scene-wide by appending a counter
			int b = sk.FindBone(t.gameObject.name);
			if (b < 0) b = sk.FindBone(SceneBridge.SafeName(t.gameObject.name));
			if (b < 0)
				for (int i = 0; i < sk.GetBoneCount(); i++)
					if (SameBase(sk.GetBoneName(i), t.gameObject.name) && !sk.HasMeta("cw_bone_" + i)) { b = i; break; }
			if (b < 0) return false;
			sk.SetMeta("cw_bone_" + b, true);
			t.BindBone(sk, b);
			foreach (var c in t.m_Children)
			{
				if (!BindBones(c, sk))
				{
					// non-bone child of a bone (e.g. weapon holder): Godot keeps it as a BoneAttachment child
					// (attachment keyed by the bone's Godot name, which the importer may have uniquified; child names too)
					string bn = sk.GetBoneName(b);
					var att = sk.GetChildren().OfType<G.BoneAttachment3D>().FirstOrDefault(a => a.BoneName == bn || a.BoneName == t.gameObject.name);
					var kids = att?.GetChildren().OfType<G.Node3D>().Where(x => !x.HasMeta("cw_bound_tree")).ToList();
					var g = kids?.FirstOrDefault(x => x.Name == SceneBridge.SafeName(c.gameObject.name)) ?? kids?.FirstOrDefault(x => SameBase(x.Name, c.gameObject.name));
					if (g != null) { g.SetMeta("cw_bound_tree", true); BindTree(c, g); }
				}
			}
			return true;
		}

		// ------------------------------------------------------------ renderers & materials
		static readonly HashSet<string> s_Hide = new((System.Environment.GetEnvironmentVariable("CW_HIDE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
		static readonly string s_SB = System.Environment.GetEnvironmentVariable("CW_STATIC_BATCH");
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
					if (gi == null && CW.CWBoot.DebugMode) Debug.LogWarning($"[SceneVisuals] skinned '{go.name}' has no Godot instance");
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
						if (System.Environment.GetEnvironmentVariable("CW_BATCH_OLDCAST") != null) { old.Layers = r.castShadows ? RenderLayers.CasterBits : 0u; smi.SetMeta("cw_nocast", true); }
						else old.Visible = false;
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
			var bone = smr.bones.FirstOrDefault(b => b != null && b.m_Skeleton != null);
			var sk = bone?.m_Skeleton;
			if (sk == null) return null;
			var free = sk.GetChildren().OfType<G.MeshInstance3D>().Where(m => m.GetMeta("cw_bound", false).AsBool() == false).ToList();
			var found = free.FirstOrDefault(m => m.Name == SceneBridge.SafeName(r.gameObject.name)) ?? free.FirstOrDefault(m => SameBase(m.Name, r.gameObject.name));
			if (found == null && CW.CWBoot.DebugMode) Debug.LogWarning($"[SceneVisuals] no skinned instance for '{r.gameObject.name}' under skeleton '{sk.Name}': [{string.Join(",", sk.GetChildren().Select(c => c.Name + ":" + c.GetClass() + (c.GetMeta("cw_bound", false).AsBool() ? "(bound)" : "")))}] free={free.Count} same=[{string.Join(",", free.Select(m => SameBase(m.Name, r.gameObject.name)))}]");
			return found != null ? Mark(found) : null;
		}
		static G.MeshInstance3D Mark(G.MeshInstance3D m) { m.SetMeta("cw_bound", true); return m; }

		internal static void ApplyMaterials(Renderer r)
		{
			if (r.m_Godot is not G.MeshInstance3D mi || mi.Mesh == null) return;
			if (r.m_Materials.Length > 0 && GeneratedShaders.LodExceeded(r.m_Materials[0]?.shader)) { mi.Visible = false; return; }
			int n = mi.Mesh.GetSurfaceCount();
			for (int s = 0; s < n; s++)
			{
				var um = s < r.m_Materials.Length ? r.m_Materials[s] : null;
				if (um == null) continue;
				var gm = GodotMaterial(um, r, mi.Mesh.SurfaceGetMaterial(s));
				if (gm is G.ShaderMaterial sm && mi.Mesh is G.ArrayMesh am && (am.SurfaceGetFormat(s) & G.Mesh.ArrayFormat.FormatTexUV2) == 0)
				{
					sm.SetShaderParameter("lightmap_from_uv1", true);
					sm.SetShaderParameter("u_lm_from_uv1", true);   // Unity: a mesh without UV2 is lightmapped with UV1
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
				if (mi.GetSurfaceOverrideMaterial(idx) is G.ShaderMaterial gm && gm.HasMeta("cw_gen_variant") && GeneratedShaders.Has(um.shader?.m_Name ?? ""))
				{
					bool lm = (string)gm.GetMeta("cw_gen_variant") == "lm";
					GeneratedShaders.Fill(gm, um, r, lm, lm && r.lightmapIndex >= 0 && r.lightmapIndex < Lightmaps.Count ? Lightmaps[r.lightmapIndex] : null);
				}
				else ApplyMaterials(r);
			};
		}
		/// Unity material -> Godot material. Lightmapped renderers use the exact port of Unity 3.5's lightmapped
		/// fragment program; others a standard material with the same texture/color/tiling.
		internal static G.Material GodotMaterial(Material um, Renderer r, G.Material imported)
		{
			var main = um.GetTexture("_MainTex") as Texture; var st = um.m_TexST.TryGetValue("_MainTex", out var x) ? x : (Vector2.one, Vector2.zero);
			Color col = um.m_Props.ContainsKey("_Color") ? um.GetColor("_Color") : Color.white;
			bool lightmapped = r != null && r.lightmapIndex != 255 && r.lightmapIndex >= 0 && r.lightmapIndex < Lightmaps.Count;
			string sh = um.shader?.m_Name ?? "";
			// Deferred Lighting translation of the Unity shader (shaders/gen): exact compiled programs
			if (GeneratedShaders.Has(sh))
			{
				var gm = GeneratedShaders.Build(um, r, lightmapped, lightmapped ? Lightmaps[r.lightmapIndex] : null);
				if (gm != null) return gm;
			}
			if (sh == "Particles/VertexLit Blended")
			{
				var pv = new G.ShaderMaterial { Shader = s_ParticleVertexLitShader };
				pv.SetShaderParameter("main_tex", main?.GodotTexture);
				pv.SetShaderParameter("main_tex_st", new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				var ec = um.m_Props.ContainsKey("_EmisColor") ? um.GetColor("_EmisColor") : new Color(0.2f, 0.2f, 0.2f, 0f);
				pv.SetShaderParameter("emis_color", new G.Vector4(ec.r, ec.g, ec.b, ec.a));
				return pv;
			}
			if (sh == "Particles/Additive")
			{
				var pm = new G.ShaderMaterial { Shader = s_ParticleAddShader };
				pm.SetShaderParameter("main_tex", main?.GodotTexture);
				pm.SetShaderParameter("main_tex_st", new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				var tc = um.m_Props.ContainsKey("_TintColor") ? um.GetColor("_TintColor") : new Color(0.5f, 0.5f, 0.5f, 0.5f);
				pm.SetShaderParameter("tint_color", new G.Vector4(tc.r, tc.g, tc.b, tc.a));
				return pm;
			}
			if (LegacyShaderKnown(sh))
			{
				// shaders/unity_legacy*.gdshader: switches per Unity shader, from their compiled LIGHTMAP_ON / LIGHTMAP_OFF programs
				bool blend = sh.StartsWith("Transparent/") && !sh.Contains("Cutout");
				var m = new G.ShaderMaterial { Shader = blend ? s_AlphaShader : s_LightmapShader };
				if (blend && um.renderQueue > 0) m.RenderPriority = Math.Clamp((um.renderQueue - 3000) / 10, -128, 127);
				m.SetShaderParameter("main_tex", main?.GodotTexture);
				m.SetShaderParameter("main_tex_st", new G.Vector4(st.Item1.x, st.Item1.y, st.Item2.x, st.Item2.y));
				m.SetShaderParameter("color", new G.Vector4(col.r, col.g, col.b, col.a));
				m.SetShaderParameter("u_layer", r?.gameObject.layer ?? 0);
				m.SetShaderParameter("use_lightmap", lightmapped);
				if (lightmapped)
				{
					m.SetShaderParameter("lightmap", Lightmaps[r.lightmapIndex].GodotTexture);
					var lt = r.lightmapTilingOffset; m.SetShaderParameter("lightmap_st", new G.Vector4(lt.x, lt.y, lt.z, lt.w));
				}
				bool detailed = sh.Contains("Detailed") && lightmapped;   // p0/Detailed Bumped Specular: lightmapped variant = plain
				bool useBump = !detailed && sh.Contains("Bumped");
				bool cube = sh.Contains("Reflective");
				bool fresnel = sh.StartsWith("p0/") && !detailed && (cube || sh.Contains("Bumped Specular"));
				if (useBump && um.GetTexture("_BumpMap") is Texture bt && bt.GodotTexture != null)
				{
					m.SetShaderParameter("use_bump", true); m.SetShaderParameter("bump_map", bt.GodotTexture);
					var bst = um.m_TexST.TryGetValue("_BumpMap", out var b2) ? b2 : (Vector2.one, Vector2.zero);
					m.SetShaderParameter("bump_st", new G.Vector4(bst.Item1.x, bst.Item1.y, bst.Item2.x, bst.Item2.y));
				}
				if (cube && um.GetTexture("_Cube") is Cubemap cm && cm.m_GodotCube != null)
				{
					m.SetShaderParameter("use_cube", true); m.SetShaderParameter("cube", cm.m_GodotCube);
					var rc = um.m_Props.ContainsKey("_ReflectColor") ? um.GetColor("_ReflectColor") : new Color(1, 1, 1, 0.5f);
					m.SetShaderParameter("reflect_color", new G.Vector4(rc.r, rc.g, rc.b, rc.a));
				}
				if (fresnel)
				{
					m.SetShaderParameter("use_fresnel", true);
					if (um.m_Props.ContainsKey("_SpecVals")) { var v = um.GetColor("_SpecVals"); m.SetShaderParameter("spec_vals", new G.Vector4(v.r, v.g, v.b, v.a)); }
					if (um.m_Props.ContainsKey("_DefVals")) { var v = um.GetColor("_DefVals"); m.SetShaderParameter("def_vals", new G.Vector4(v.r, v.g, v.b, v.a)); }
				}
				// specular of the LIGHTMAP_OFF (forward) programs: _SpecColor/_Shininess (+ _SpecPower on the p0 variants)
				if (!lightmapped && sh.Contains("Specular"))
				{
					m.SetShaderParameter("use_specular", true);
					var sc = um.m_Props.ContainsKey("_SpecColor") ? um.GetColor("_SpecColor") : new Color(0.5f, 0.5f, 0.5f, 1f);
					m.SetShaderParameter("spec_color", new G.Vector4(sc.r, sc.g, sc.b, sc.a));
					m.SetShaderParameter("shininess", um.m_Props.TryGetValue("_Shininess", out var shv) && shv is float shf ? shf : 0.078125f);
					if (um.m_Props.TryGetValue("_SpecPower", out var spv) && spv is float spf) { m.SetShaderParameter("use_spec_power", true); m.SetShaderParameter("spec_power", spf); }
				}
				if (um.m_Props.TryGetValue("_IsFakePlayer", out var fk) && fk is float fkv && fkv < 0f) m.SetShaderParameter("fake_player_clip", true);
			if (sh.Contains("Cutout") || sh.Contains("AlphaTest")) { m.SetShaderParameter("alpha_test", true); m.SetShaderParameter("cutoff", um.m_Props.TryGetValue("_Cutoff", out var co) ? (float)co : 0.5f); }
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

		// ------------------------------------------------------------ meshes (by GUID, content-matched glb)
		static readonly Dictionary<string, Mesh> s_Meshes = new();
		internal static Mesh LoadMesh(string arGlbRel, string name)
		{
			if (arGlbRel == null) return null;
			if (s_Meshes.TryGetValue(arGlbRel, out var m)) return m;
			// AssetRipper_Export/.../Assets/<rel>  ->  res://assets/models/meshes/<file> (Mesh/) or models/weapons (top level)
			string file = System.IO.Path.GetFileName(arGlbRel);
			string res = arGlbRel.StartsWith("maps/") || arGlbRel.StartsWith("entities/") || arGlbRel.StartsWith("builtin/") ? $"res://assets/{arGlbRel}"
				: arGlbRel.StartsWith("Mesh/") ? $"res://assets/models/meshes/{file}" : $"res://assets/models/weapons/{file}";
			m = new Mesh { name = name };
			if (G.ResourceLoader.Exists(res))
			{
				var scene = G.GD.Load<G.PackedScene>(res).Instantiate();
				// a Unity mesh with N submeshes is exported as N "SubMesh_i" nodes, one glTF mesh each: merge them in order into
				// one ArrayMesh with N surfaces (Unity submesh i <-> renderer material i). Single-mesh glbs pass through.
				var mis = scene.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>().Where(x => x.Mesh is G.ArrayMesh).ToList();
				var subNodes = mis.Where(x => x.Name.ToString().StartsWith("SubMesh_")).OrderBy(x => int.TryParse(x.Name.ToString().Substring(8), out int k) ? k : 0).ToList();
				G.ArrayMesh am = null;
				if (subNodes.Count > 1)
				{
					am = new G.ArrayMesh { ResourceName = name };
					var all = new List<(G.Mesh.PrimitiveType, G.Collections.Array)>();
					foreach (var sn in subNodes)
					{
						var src = (G.ArrayMesh)sn.Mesh;
						for (int si = 0; si < src.GetSurfaceCount(); si++)
						{
							var arrs = src.SurfaceGetArrays(si);
							all.Add((src.SurfaceGetPrimitiveType(si), arrs));
							// Godot caps a mesh at 256 surfaces; static-batch combined meshes can have more (kept in m_AllSubMeshes)
							if (am.GetSurfaceCount() >= G.RenderingServer.MaxMeshSurfaces) continue;
							am.AddSurfaceFromArrays(src.SurfaceGetPrimitiveType(si), arrs);
							am.SurfaceSetMaterial(am.GetSurfaceCount() - 1, src.SurfaceGetMaterial(si));
						}
					}
					m.m_AllSubMeshes = all;
				}
				else am = mis.FirstOrDefault()?.Mesh as G.ArrayMesh;
				if (am != null)
				{
					m.m_Godot = am;
					m.m_FromGlb = true;
					// Unity-space vertex/triangle data (for MeshCollider, Mesh.vertices): undo the x mirror; winding back to Unity (clockwise)
					var verts = new List<Vector3>(); var subs = new List<int[]>();
					for (int s = 0; s < am.GetSurfaceCount(); s++)
					{
						var arr = am.SurfaceGetArrays(s); int baseIdx = verts.Count;
						var pv = arr[(int)G.Mesh.ArrayType.Vertex].AsVector3Array();
						verts.AddRange(pv.Select(Transform.FromGodot));
						var idx = arr[(int)G.Mesh.ArrayType.Index].AsInt32Array();
						var tri = new int[idx.Length];
						for (int i = 0; i + 2 < idx.Length; i += 3) { tri[i] = idx[i] + baseIdx; tri[i + 1] = idx[i + 2] + baseIdx; tri[i + 2] = idx[i + 1] + baseIdx; }
						subs.Add(tri);
					}
					m.m_Vertices = verts.ToArray(); m.m_SubMeshes = subs; m.RecalculateBounds();
				}
				scene.Free();
			}
			s_Meshes[arGlbRel] = m;
			return m;
		}

		// ------------------------------------------------------------ runtime-built meshes (game DecalSystem, CombineMeshes)
		// Unity applies vertex/triangle edits immediately, so a mesh a script builds (bullet holes, blood decals) has to be
		// uploaded and its renderer bound the moment it gets geometry. Meshes from the AssetRipper export are left alone.
		static readonly Dictionary<Mesh, List<MeshFilter>> s_RuntimeMeshes = new();
		internal static void OnMeshAssigned(MeshFilter mf)
		{
			var mesh = mf.sharedMesh;
			if (mesh == null || mesh.m_FromGlb) return;
			if (!s_RuntimeMeshes.TryGetValue(mesh, out var list))
			{
				var m2 = mesh;
				s_RuntimeMeshes[mesh] = list = new List<MeshFilter>();
				mesh.Changed += () => { if (s_RuntimeMeshes.TryGetValue(m2, out var l)) foreach (var f in l.ToArray()) BindRuntimeMesh(f); };
			}
			if (!list.Contains(mf)) list.Add(mf);
			BindRuntimeMesh(mf);
		}
		static void BindRuntimeMesh(MeshFilter mf)
		{
			if (mf == null || mf.m_Destroyed) return;
			var mesh = mf.sharedMesh;
			if (mesh == null || mesh.m_FromGlb) return;
			var go = mf.gameObject;
			if (go.m_IsPrefabAsset) return;   // templates get their visuals when cloned (OnCloned)
			var r = go.GetComponent<MeshRenderer>();
			if (r == null) return;
			var gm = mesh.UploadGodot();   // null while the script has not filled in any triangles yet
			SceneBridge.EnsureNode(mf.transform);
			if (r.m_Godot is G.MeshInstance3D mi && G.GodotObject.IsInstanceValid(mi)) { mi.Mesh = gm; ApplyMaterials(r); return; }
			if (gm == null) return;
			SetupRenderers(go);
		}

		// ------------------------------------------------------------ projectors (blob shadows: map "square_shadow" decals)
		// Unity renders the scene geometry inside the projector frustum with the projector's material, sampling the cookie
		// projectively. Here the cookie is projected onto a ground quad fitted with raycasts (the 19 projectors in the data are
		// all orthographic and point down at the ground): the 4 corner rays of the frustum are cast at the physics world until
		// they hit (physics is ready a frame or two after the scene loads) and the quad is placed at the hits, falling back to
		// the far plane. The generated Projector/Multiply program outputs black with the cookie's alpha, so blend_mix darkens.
		static void SetupProjector(Projector pj)
		{
			var um = pj.material;
			if (um == null) return;
			var node = new G.MeshInstance3D { Name = "Projector_" + SceneBridge.SafeName(pj.gameObject.name) };
			UnityRuntime.WorldRoot.AddChild(node);
			node.Layers = 0;   // hidden until the fit succeeds
			var gm = GodotMaterial(um, null, null);
			if (gm == null) return;
			node.MaterialOverride = gm;
			float halfH = pj.orthographic ? pj.orthographicSize : Mathf.Tan(pj.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(pj.farClipPlane, 0.01f);
			float halfW = halfH * (pj.aspectRatio > 0f ? pj.aspectRatio : 1f);
			float len = Mathf.Max(pj.farClipPlane - pj.nearClipPlane, 0.01f);
			int tries = 0;
			System.Func<bool> TryFit = null;
			TryFit = () =>
			{
				if (pj == null || pj.m_Destroyed || !G.GodotObject.IsInstanceValid(node)) return true;
				var t = pj.transform;
				Vector3 o = t.position + t.forward * pj.nearClipPlane, f = t.forward, r = t.right, u = t.up;
				var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
				var pts = new Vector3[4]; bool ok = true;
				for (int i = 0; i < 4; i++)
				{
					var origin = o + r * (corners[i].x * halfW) + u * (corners[i].y * halfH);
					pts[i] = PhysicsBridge.Raycast(origin, f, out var hit, len, pj.ignoreLayers == 0 ? Physics.DefaultRaycastLayers : ~pj.ignoreLayers) ? hit.m_Point : origin + f * len;
					ok &= hit.m_Collider != null;
				}
				if (!ok && ++tries < 60) return false;   // physics not ready yet: retry next frames, then take the far-plane fallback
				var am = new G.ArrayMesh();
				var arr = new Godot.Collections.Array();
				arr.Resize((int)G.Mesh.ArrayType.Max);
				arr[(int)G.Mesh.ArrayType.Vertex] = new[] { Transform.ToGodot(pts[0]), Transform.ToGodot(pts[3]), Transform.ToGodot(pts[2]), Transform.ToGodot(pts[1]) };
				arr[(int)G.Mesh.ArrayType.TexUV] = new[] { new G.Vector2(0, 0), new G.Vector2(1, 0), new G.Vector2(1, 1), new G.Vector2(0, 1) };
				arr[(int)G.Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
				am.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
				node.Mesh = am;
				node.Layers = RenderLayers.MaskForLayer(pj.gameObject.layer);
				node.Visible = true;
				return true;
			};
			s_PendingFits.Add(TryFit);   // retried each frame until physics answers
		}
		static readonly List<System.Func<bool>> s_PendingFits = new();
		internal static void FitPending()
		{
			for (int i = s_PendingFits.Count - 1; i >= 0; i--) if (s_PendingFits[i]()) s_PendingFits.RemoveAt(i);
		}

		// ------------------------------------------------------------ prefabs & clones
		internal static void RegisterPrefab(string jsonRel, List<GameObject> roots) { }
		/// Called after ObjectCloner built a clone: give it Godot visuals.
		internal static void OnCloned(GameObject src, GameObject clone, Dictionary<Object, Object> map)
		{
			var srcNode = src.transform.m_Node;
			if (srcNode != null && G.GodotObject.IsInstanceValid(srcNode))
			{
				// duplicate the source's Godot subtree, rebind by structure
				var dup = (G.Node3D)srcNode.Duplicate();
				var parent = clone.transform.m_Parent != null ? SceneBridge.EnsureNode(clone.transform.m_Parent) : UnityRuntime.WorldRoot;
				parent.AddChild(dup);
				foreach (var m in dup.FindChildren("*", "MeshInstance3D", true, false)) m.SetMeta("cw_bound", false);
				BindTree(clone.transform, dup);
				foreach (var t in clone.transform.SelfAndDescendants(true)) { t.MarkDirtyForGodot(); SetupRenderers(t.gameObject); }
				return;
			}
			// prefab template (no Godot node): build renderers from MeshFilter meshes
			foreach (var t in clone.transform.SelfAndDescendants(true))
			{
				var mf = t.gameObject.GetComponent<MeshFilter>(); var mr = t.gameObject.GetComponent<MeshRenderer>();
				if (mf?.sharedMesh?.m_Godot != null && mr != null)
				{
					SceneBridge.EnsureNode(t);
					var mi = new G.MeshInstance3D { Mesh = mf.sharedMesh.m_Godot, Name = "mesh" };
					t.m_Node.AddChild(mi);
					mr.m_Godot = mi; mi.Visible = mr.m_Enabled; ApplyMaterials(mr); mr.MaterialsChanged += () => ApplyMaterials(mr);
				}
			}
		}
	}
}
