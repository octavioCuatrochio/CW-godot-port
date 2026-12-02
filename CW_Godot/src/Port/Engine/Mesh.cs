using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public struct BoneWeight
	{
		public float weight0, weight1, weight2, weight3;
		public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
	}

	public sealed class Mesh : Object
	{
		internal List<(Godot.Mesh.PrimitiveType, Godot.Collections.Array)> m_AllSubMeshes;   // every submesh of a multi-submesh glb (static batching)
		internal Godot.Mesh m_Godot;
		internal int m_Version;   // bumped on every upload of new contents (ShadowCache)
		internal Vector3[] m_Vertices = Array.Empty<Vector3>();
		internal Vector3[] m_Normals = Array.Empty<Vector3>();
		internal Vector4[] m_Tangents = Array.Empty<Vector4>();
		internal Vector2[] m_UV = Array.Empty<Vector2>(), m_UV2 = Array.Empty<Vector2>();
		internal Color[] m_Colors = Array.Empty<Color>();
		internal List<int[]> m_SubMeshes = new() { Array.Empty<int>() };
		internal BoneWeight[] m_BoneWeights = Array.Empty<BoneWeight>();
		internal Matrix4x4[] m_BindPoses = Array.Empty<Matrix4x4>();
		internal bool m_Dirty;
		internal bool m_FromGlb;   // m_Godot came from the AssetRipper export (never rebuilt from the CPU arrays)
		bool m_GlbAttrLoaded;
		/// UV convention: Mesh.uv/uv2 are Unity's (v up); Godot surfaces hold (u, 1 - v) like the glb export, which the shaders
		/// flip back (`1.0 - UV.y`). UploadGodot and LoadGlbAttributes convert.
		/// A glb mesh only gets its Unity-space vertices/triangles at load (SceneVisuals). Normals, tangents, uv, uv2 and colours
		/// are read back from the Godot surfaces on first use (inverse of UploadGodot's conversion), so Mesh.normals/uv and
		/// CombineMeshes (StaticBatchingUtility.Combine) see the real data instead of empty arrays (batches had no uv -> white).
		internal void LoadGlbAttributes()
		{
			if (!m_FromGlb || m_GlbAttrLoaded || m_Godot is not Godot.ArrayMesh am) return;
			m_GlbAttrLoaded = true;
			int n = m_Vertices.Length, ns = am.GetSurfaceCount(), cnt = 0;
			var nv = new Vector3[n]; var tv = new Vector4[n]; var u1 = new Vector2[n]; var u2 = new Vector2[n]; var cv = new Color[n];
			bool hn = false, ht = false, h1 = false, h2 = false, hc = false;
			for (int s = 0; s < ns; s++)
			{
				var arr = am.SurfaceGetArrays(s);
				int sc = arr[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array().Length;
				if (cnt + sc > n) return;   // vertex layout differs from m_Vertices: keep the arrays empty
				var a = arr[(int)Godot.Mesh.ArrayType.Normal];
				if (a.VariantType != Godot.Variant.Type.Nil) { hn = true; var x = a.AsVector3Array(); for (int i = 0; i < x.Length && i < sc; i++) nv[cnt + i] = Transform.FromGodot(x[i]); }
				a = arr[(int)Godot.Mesh.ArrayType.Tangent];
				if (a.VariantType != Godot.Variant.Type.Nil) { ht = true; var x = a.AsFloat32Array(); for (int i = 0; 4 * i + 3 < x.Length && i < sc; i++) tv[cnt + i] = new Vector4(x[4 * i], x[4 * i + 1], x[4 * i + 2], -x[4 * i + 3]); }
				a = arr[(int)Godot.Mesh.ArrayType.TexUV];
				if (a.VariantType != Godot.Variant.Type.Nil) { h1 = true; var x = a.AsVector2Array(); for (int i = 0; i < x.Length && i < sc; i++) u1[cnt + i] = new Vector2(x[i].X, 1f - x[i].Y); }
				a = arr[(int)Godot.Mesh.ArrayType.TexUV2];
				if (a.VariantType != Godot.Variant.Type.Nil) { h2 = true; var x = a.AsVector2Array(); for (int i = 0; i < x.Length && i < sc; i++) u2[cnt + i] = new Vector2(x[i].X, 1f - x[i].Y); }
				a = arr[(int)Godot.Mesh.ArrayType.Color];
				if (a.VariantType != Godot.Variant.Type.Nil) { hc = true; var x = a.AsColorArray(); for (int i = 0; i < x.Length && i < sc; i++) cv[cnt + i] = new Color(x[i].R, x[i].G, x[i].B, x[i].A); }
				cnt += sc;
			}
			if (cnt != n) return;
			if (hn) m_Normals = nv; if (ht) m_Tangents = tv; if (h1) m_UV = u1; if (h2) m_UV2 = u2; if (hc) m_Colors = cv;
		}
		internal event Action Changed;   // geometry edited: Unity applies vertex/triangle edits immediately
		Bounds m_Bounds;
		void Touch() { m_Dirty = true; Changed?.Invoke(); }
		public Vector3[] vertices { get => (Vector3[])m_Vertices.Clone(); set { m_Vertices = value ?? Array.Empty<Vector3>(); RecalculateBounds(); Touch(); } }
		public Vector3[] normals { get { LoadGlbAttributes(); return (Vector3[])m_Normals.Clone(); } set { m_Normals = value ?? Array.Empty<Vector3>(); Touch(); } }
		public Vector4[] tangents { get { LoadGlbAttributes(); return (Vector4[])m_Tangents.Clone(); } set { m_Tangents = value ?? Array.Empty<Vector4>(); Touch(); } }
		public Vector2[] uv { get { LoadGlbAttributes(); return (Vector2[])m_UV.Clone(); } set { m_UV = value ?? Array.Empty<Vector2>(); Touch(); } }
		public Vector2[] uv1 { get => uv2; set => uv2 = value; }
		public Vector2[] uv2 { get { LoadGlbAttributes(); return (Vector2[])m_UV2.Clone(); } set { m_UV2 = value ?? Array.Empty<Vector2>(); Touch(); } }
		public Color[] colors { get { LoadGlbAttributes(); return (Color[])m_Colors.Clone(); } set { m_Colors = value ?? Array.Empty<Color>(); Touch(); } }
		// perf (HOTSPOTS H05): plain loops instead of LINQ (same conversions); tracers set this every frame they change
		public Color32[] colors32
		{
			get { LoadGlbAttributes(); var r = new Color32[m_Colors.Length]; for (int i = 0; i < r.Length; i++) r[i] = m_Colors[i]; return r; }
			set
			{
				if (value == null) m_Colors = Array.Empty<Color>();
				else { var c = new Color[value.Length]; for (int i = 0; i < c.Length; i++) c[i] = value[i]; m_Colors = c; }
				Touch();
			}
		}
		public int[] triangles { get => m_SubMeshes.SelectMany(x => x).ToArray(); set { m_SubMeshes = new List<int[]> { value ?? Array.Empty<int>() }; Touch(); } }
		public BoneWeight[] boneWeights { get => (BoneWeight[])m_BoneWeights.Clone(); set { m_BoneWeights = value ?? Array.Empty<BoneWeight>(); Touch(); } }
		public Matrix4x4[] bindposes { get => (Matrix4x4[])m_BindPoses.Clone(); set { m_BindPoses = value ?? Array.Empty<Matrix4x4>(); Touch(); } }
		public int vertexCount => m_Vertices.Length;
		public int subMeshCount { get => m_SubMeshes.Count; set { while (m_SubMeshes.Count < value) m_SubMeshes.Add(Array.Empty<int>()); while (m_SubMeshes.Count > value) m_SubMeshes.RemoveAt(m_SubMeshes.Count - 1); } }
		public int[] GetTriangles(int submesh) => (int[])m_SubMeshes[submesh].Clone();
		public void SetTriangles(int[] triangles, int submesh) { subMeshCount = Math.Max(subMeshCount, submesh + 1); m_SubMeshes[submesh] = triangles ?? Array.Empty<int>(); Touch(); }
		public Bounds bounds { get => m_Bounds; set => m_Bounds = value; }
		public void Clear() { m_Vertices = Array.Empty<Vector3>(); m_Normals = Array.Empty<Vector3>(); m_Tangents = Array.Empty<Vector4>(); m_UV = m_UV2 = Array.Empty<Vector2>(); m_Colors = Array.Empty<Color>(); m_SubMeshes = new List<int[]> { Array.Empty<int>() }; Touch(); }
		public void Clear(bool keepVertexLayout) => Clear();
		public void RecalculateBounds() { if (m_Vertices.Length == 0) { m_Bounds = default; return; } var b = new Bounds(m_Vertices[0], Vector3.zero); foreach (var v in m_Vertices) b.Encapsulate(v); m_Bounds = b; }
		public void RecalculateNormals()
		{
			var n = new Vector3[m_Vertices.Length];
			foreach (var tri in m_SubMeshes) for (int i = 0; i + 2 < tri.Length; i += 3) { var a = m_Vertices[tri[i]]; var fn = Vector3.Cross(m_Vertices[tri[i + 1]] - a, m_Vertices[tri[i + 2]] - a); n[tri[i]] += fn; n[tri[i + 1]] += fn; n[tri[i + 2]] += fn; }
			for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized; m_Normals = n; Touch();
		}
		public void Optimize() { }
		public void MarkDynamic() { }
		public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes = true, bool useMatrices = true)
		{
			// Unity keeps an attribute when any source has it; sources without it get zeros (white for colours), so every
			// array stays the length of the vertex array (otherwise UploadGodot drops it for the whole combined mesh)
			var src = combine.Where(ci => ci.mesh != null).ToList();
			foreach (var ci in src) ci.mesh.LoadGlbAttributes();
			bool hn = src.Any(ci => ci.mesh.m_Normals.Length > 0), ht = src.Any(ci => ci.mesh.m_Tangents.Length > 0), h1 = src.Any(ci => ci.mesh.m_UV.Length > 0),
				h2 = src.Any(ci => ci.mesh.m_UV2.Length > 0), hc = src.Any(ci => ci.mesh.m_Colors.Length > 0);
			var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tans = new List<Vector4>(); var uvs = new List<Vector2>(); var uv2s = new List<Vector2>(); var cols = new List<Color>(); var subs = new List<List<int>>();
			static IEnumerable<T> Fit<T>(T[] a, int n, T def) => a.Length == n ? a : Enumerable.Repeat(def, n);
			foreach (var ci in src)
			{
				var mesh = ci.mesh; int nv = mesh.m_Vertices.Length;
				int baseIdx = verts.Count; var m = ci.transform;
				verts.AddRange(useMatrices ? mesh.m_Vertices.Select(v => m.MultiplyPoint3x4(v)) : mesh.m_Vertices);
				if (hn) norms.AddRange(Fit(mesh.m_Normals, nv, Vector3.zero).Select(v => useMatrices ? m.MultiplyVector(v).normalized : v));
				if (ht) tans.AddRange(Fit(mesh.m_Tangents, nv, Vector4.zero).Select(t => { if (!useMatrices) return t; var d = m.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized; return new Vector4(d.x, d.y, d.z, t.w); }));
				if (h1) uvs.AddRange(Fit(mesh.m_UV, nv, Vector2.zero));
				if (h2) uv2s.AddRange(Fit(mesh.m_UV2, nv, Vector2.zero));
				if (hc) cols.AddRange(Fit(mesh.m_Colors, nv, Color.white));
				var tri = mesh.m_SubMeshes[Math.Min(ci.subMeshIndex, mesh.m_SubMeshes.Count - 1)].Select(i => i + baseIdx);
				if (mergeSubMeshes) { if (subs.Count == 0) subs.Add(new List<int>()); subs[0].AddRange(tri); } else subs.Add(tri.ToList());
			}
			m_Vertices = verts.ToArray(); m_Normals = norms.ToArray(); m_Tangents = tans.ToArray(); m_UV = uvs.ToArray(); m_UV2 = uv2s.ToArray(); m_Colors = cols.ToArray();
			m_SubMeshes = subs.Count == 0 ? new List<int[]> { Array.Empty<int>() } : subs.Select(s => s.ToArray()).ToList(); RecalculateBounds(); Touch();
		}

		/// conversion the AssetRipper export applies (x mirrored, triangle winding reversed, tangent w negated because a
		/// reflection flips the handedness). Returns null while there is nothing to draw.
		internal Godot.Mesh UploadGodot()
		{
			if (m_FromGlb && m_Godot != null) return m_Godot;
			// perf (HOTSPOTS H05): unchanged since the last upload -> the same surfaces (Graphics.DrawMesh calls this every
			// draw, runtime meshes on every bind). Every CPU-side edit goes through Touch (m_Dirty).
			if (!m_Dirty && m_Godot is Godot.ArrayMesh cached) return cached.GetSurfaceCount() > 0 ? cached : null;
			if (m_Vertices.Length == 0 || m_SubMeshes.All(s => s.Length == 0)) return null;
			var am = m_Godot as Godot.ArrayMesh;
			if (am == null) { am = new Godot.ArrayMesh { ResourceName = name }; m_Godot = am; }
			am.ClearSurfaces(); m_Version++;
			var pv = new Godot.Vector3[m_Vertices.Length];
			for (int i = 0; i < pv.Length; i++) pv[i] = Transform.ToGodot(m_Vertices[i]);
			Godot.Vector3[] nv = null;
			if (m_Normals.Length == pv.Length) { nv = new Godot.Vector3[pv.Length]; for (int i = 0; i < nv.Length; i++) nv[i] = Transform.ToGodot(m_Normals[i]); }
			float[] tv = null;   // Godot ARRAY_TANGENT is a flat PackedFloat32Array (x, y, z, w per vertex)
			if (m_Tangents.Length == pv.Length) { tv = new float[pv.Length * 4]; for (int i = 0; i < pv.Length; i++) { var t = m_Tangents[i]; tv[4 * i] = t.x; tv[4 * i + 1] = t.y; tv[4 * i + 2] = t.z; tv[4 * i + 3] = -t.w; } }   // tangents: Godot-space xyz (REWRITE 4.1b-2); w negated: the mirror reverses cross(n, t)
			Godot.Vector2[] uv = null;
			if (m_UV.Length == pv.Length) { uv = new Godot.Vector2[pv.Length]; for (int i = 0; i < uv.Length; i++) uv[i] = new Godot.Vector2(m_UV[i].x, 1f - m_UV[i].y); }
			Godot.Vector2[] uv2 = null;
			if (m_UV2.Length == pv.Length) { uv2 = new Godot.Vector2[pv.Length]; for (int i = 0; i < uv2.Length; i++) uv2[i] = new Godot.Vector2(m_UV2[i].x, 1f - m_UV2[i].y); }
			Godot.Color[] cv = null;
			if (m_Colors.Length == pv.Length) { cv = new Godot.Color[pv.Length]; for (int i = 0; i < cv.Length; i++) cv[i] = new Godot.Color(m_Colors[i].r, m_Colors[i].g, m_Colors[i].b, m_Colors[i].a); }
			foreach (var sub in m_SubMeshes)
			{
				if (sub.Length < 3) continue;
				if (sub.Any(i => i < 0 || i >= pv.Length)) continue;   // Unity tolerates stale indices; skip such a submesh
				var idx = new int[sub.Length];
				for (int i = 0; i + 2 < sub.Length; i += 3) { idx[i] = sub[i]; idx[i + 1] = sub[i + 2]; idx[i + 2] = sub[i + 1]; }
				using var arr = new Godot.Collections.Array();
				arr.Resize((int)Godot.Mesh.ArrayType.Max);
				arr[(int)Godot.Mesh.ArrayType.Vertex] = pv;
				if (nv != null) arr[(int)Godot.Mesh.ArrayType.Normal] = nv;
				if (tv != null) arr[(int)Godot.Mesh.ArrayType.Tangent] = tv;
				if (uv != null) arr[(int)Godot.Mesh.ArrayType.TexUV] = uv;
				if (uv2 != null) arr[(int)Godot.Mesh.ArrayType.TexUV2] = uv2;
				if (cv != null) arr[(int)Godot.Mesh.ArrayType.Color] = cv;
				arr[(int)Godot.Mesh.ArrayType.Index] = idx;
				am.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr);
				if (am.GetSurfaceCount() >= Godot.RenderingServer.MaxMeshSurfaces) break;
			}
			m_Dirty = false;
			return am.GetSurfaceCount() > 0 ? am : null;
		}
	}
	public struct CombineInstance { public Mesh mesh { get; set; } public int subMeshIndex { get; set; } public Matrix4x4 transform { get; set; } }

}
