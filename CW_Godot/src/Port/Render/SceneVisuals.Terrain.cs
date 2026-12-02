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
		// ------------------------------------------------------------ terrain: AssetRipper's baked terrain mesh + splat shader
		static readonly G.Shader s_TerrainShader = G.GD.Load<G.Shader>("res://shaders/unity_terrain.gdshader");
		/// The exported terrain mesh has no normals (glTF importers then make flat ones): Unity's terrain uses its heightmap
		/// normals (Sobel of the heightmap). Vertex (x, z) grid index from the terrain-local position (glTF x is mirrored).
		static bool s_SobelChecked;
		/// Development check of TerrainData.CalculateNormalSobel against central differences of the heightmap. Unity's normal
		/// (CWClient.exe FUN_00575930) is normalize(-dX, 5, -dZ) with a Sobel dX/spacing ~ 8 * slope, i.e. the geometric normal
		/// with its slope scaled by 8/5: that is the expectation here (sign, axes and scale must agree).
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
					var fd = new Vector3(-(hr - hl) / (2f * sx) * 8f / 5f, 1f, -(hu - hd) / (2f * sz) * 8f / 5f).normalized;
					maxd = Mathf.Max(maxd, Vector3.Angle(sn, fd)); n++;
				}
			CW.Port.Log.Info($"[terrain] '{td.name}' Sobel vs finite-difference normals: max {maxd:F2} deg over {n} samples");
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
					if (CW.CWBoot.DebugMode && si == 0) CW.Port.Log.Info($"[terrain] '{td.name}' mesh vs heightmap: max |dy| {maxErr:F3} m ({bad} vertices > 0.5 m) over {vs.Length} vertices; swapped axes would give {maxErrT:F3} m");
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
				if (!G.ResourceLoader.Exists(glb)) { CW.Port.Log.Warning("no terrain glb " + glb); return; }
				inst = G.GD.Load<G.PackedScene>(glb).Instantiate<G.Node3D>();
			}
			// Unity terrains use only the GameObject's position: rotation and scale are ignored (old_sawmill's Terrain object is
			// rotated 5.35 deg about x). The mesh is terrain-local (already in the bridge's mirrored axes).
			inst.TopLevel = true;
			inst.Transform = new G.Transform3D(G.Basis.Identity, te.transform.GodotPosition) * inst.Transform;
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
				var alpha = td.m_Alphamaps[0]; Texture2D control;
				if (alpha.m_PreFlipped) { alpha.wrapMode = TextureWrapMode.Clamp; control = alpha; }   // baked PNG (1.5): already top-down
				else { var ci = RenderThread.Snap(alpha.GodotTexture.GetImage()); ci.FlipY(); control = new Texture2D(ci.GetWidth(), ci.GetHeight()) { m_Godot = G.ImageTexture.CreateFromImage(ci), wrapMode = TextureWrapMode.Clamp, name = "alphamap0" }; }
				um.SetTexture("_Control", control);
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
					gm.SetShaderParameter(SN.Of("u_layer"), te.gameObject.layer);
					gm.SetShaderParameter(SN.Of("u_lm_from_uv1"), true);   // terrain mesh: one UV set (Unity lightmaps terrain with it)
					if (lm)
					{
						gm.SetShaderParameter(SN.Of("u_lightmap"), Lightmaps[te.lightmapIndex].GodotTexture);
						gm.SetShaderParameter(SN.Of("u_lightmap_st"), new G.Vector4(1, 1, 0, 0));   // Unity 4 terrain: whole lightmap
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
				m.SetShaderParameter(SN.Of($"splat{i}_st"), new G.Vector4(size.x / tx, size.z / ty, sp.tileOffset.x / tx, sp.tileOffset.y / ty));
			}
			if (td.m_Alphamaps.Length > 0 && td.m_Alphamaps[0]?.GodotTexture != null) m.SetShaderParameter(SN.Of("control_tex"), td.m_Alphamaps[0].GodotTexture);
			if (td.splatPrototypes.Length > 4) CW.Port.Log.Warning($"terrain {td.name}: {td.splatPrototypes.Length} splats, only the first 4 drawn");
			void Lm()
			{
				bool lm = te.lightmapIndex >= 0 && te.lightmapIndex < 254 && te.lightmapIndex < Lightmaps.Count && Lightmaps[te.lightmapIndex] != null;
				m.SetShaderParameter(SN.Of("use_lightmap"), lm);
				if (lm) m.SetShaderParameter(SN.Of("lightmap"), Lightmaps[te.lightmapIndex].GodotTexture);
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
			// match children by name; same-name siblings in order. Placeholder nodes of child Transforms (moved here by BindNode)
			// are not candidates: binding a child replaces its own placeholder; an unmatched child keeps it, now under `node`
			var placeholders = new HashSet<G.Node>(t.m_Children.Where(c => c.m_NodePlaceholder).Select(c => (G.Node)c.m_Node));
			var gch = node.GetChildren().OfType<G.Node3D>().Where(x => !placeholders.Contains(x)).ToList();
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
					var kids = att?.GetChildren().OfType<G.Node3D>().Where(x => !x.HasMeta(SN.Of("cw_bound_tree"))).ToList();
					var g = kids?.FirstOrDefault(x => x.Name == SceneBridge.SafeName(c.gameObject.name)) ?? kids?.FirstOrDefault(x => SameBase(x.Name, c.gameObject.name));
					// REWRITE 3.6d: the node goes under the bone Transform's own node (which carries the bone's local pose), so the
					// node tree is the Unity hierarchy; the BoneAttachment3D is left empty
					if (g != null) { g.SetMeta(SN.Of("cw_bound_tree"), true); BindTree(c, g); g.GetParent().RemoveChild(g); t.m_Node.AddChild(g); c.SortChildNodes(); }
				}
			}
			return true;
		}

	}
}
