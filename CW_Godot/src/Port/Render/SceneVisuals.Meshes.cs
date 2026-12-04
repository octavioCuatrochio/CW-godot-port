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
		// ------------------------------------------------------------ meshes (by GUID, content-matched glb)
		static readonly Dictionary<string, Mesh> s_Meshes = new();
		internal static Mesh LoadMesh(string arGlbRel, string name)
		{
			if (arGlbRel == null) return null;
			if (s_Meshes.TryGetValue(arGlbRel, out var m)) { LoadTiming.Note("mesh load (glb) (cache hit)"); return m; }
			long t0 = LoadTiming.Start();
			try { return LoadMeshInner(arGlbRel, name); }
			finally { LoadTiming.Stop("mesh load (glb)", t0); }
		}
		static Mesh LoadMeshInner(string arGlbRel, string name)
		{
			if (s_Meshes.TryGetValue(arGlbRel, out var m)) return m;
			// AssetRipper_Export/.../Assets/<rel>  ->  res://assets/models/meshes/<file> (Mesh/) or models/weapons (top level)
			string file = System.IO.Path.GetFileName(arGlbRel);
			string res = arGlbRel.StartsWith("maps/") || arGlbRel.StartsWith("entities/") || arGlbRel.StartsWith("builtin/") ? $"res://assets/{arGlbRel}"
				: arGlbRel.StartsWith("Mesh/") ? $"res://assets/models/meshes/{file}" : $"res://assets/models/weapons/{file}";
			m = new Mesh { name = name };
			G.Node convScene = null;
			if (arGlbRel.StartsWith(UnityLoader.ConvertedScheme))
			{
				// HISTORY.md (CONVERTER): a glb the in-game converter wrote, read at run time (no editor import)
				var doc = new G.GltfDocument(); var st = new G.GltfState();
				// the dedicated server keeps the glb's exact positions (MeshCollider triangles): Godot's import would otherwise
				// store them as 16 bits over the surface's AABB (ARRAY_FLAG_COMPRESS_ATTRIBUTES), moving vertices by up to
				// 1/65535 of the mesh size. The client keeps the compressed (smaller) render meshes.
				uint flags = CW.CWBoot.Dedicated ? 64u : 0u;   // GltfDocument IMPORT_FLAG_FORCE_DISABLE_MESH_COMPRESSION
				if (doc.AppendFromFile(UnityLoader.ConvertedAbs(arGlbRel), st, flags) == G.Error.Ok) convScene = doc.GenerateScene(st);
			}
			if (convScene != null || G.ResourceLoader.Exists(res))
			{
				var scene = convScene ?? G.GD.Load<G.PackedScene>(res).Instantiate();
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
				mesh.Changed += () => MeshChanged(m2);   // perf (HOTSPOTS H05): rebound once per frame, see FlushChangedMeshes
			}
			if (!list.Contains(mf)) list.Add(mf);
			BindRuntimeMesh(mf);
		}
		// perf (HOTSPOTS H05): a script sets several arrays per edit (DecalSystem: vertices, normals, uv, tangents; tracers:
		// vertices, uv, colors32), and each set fired a full upload + rebind. Now the edits of a frame are collected and each
		// mesh is uploaded and rebound once, at the end of the frame before the cameras render (CWBoot.AfterFrame), so the
		// frame shows the same final geometry. Insertion order is kept, so the meshes bind in the order they first changed.
		static readonly List<Mesh> s_ChangedOrder = new();
		static readonly HashSet<Mesh> s_ChangedSet = new();
		static void MeshChanged(Mesh m) { if (s_ChangedSet.Add(m)) s_ChangedOrder.Add(m); }
		internal static void FlushChangedMeshes()
		{
			for (int i = 0; i < s_ChangedOrder.Count; i++)   // a bind cannot edit a mesh, but index-based in case one is added
			{
				var m = s_ChangedOrder[i];
				if (s_RuntimeMeshes.TryGetValue(m, out var l)) for (int j = 0; j < l.Count; j++) { var f = l[j]; BindRuntimeMesh(f); }
			}
			s_ChangedOrder.Clear(); s_ChangedSet.Clear();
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

	}
}
