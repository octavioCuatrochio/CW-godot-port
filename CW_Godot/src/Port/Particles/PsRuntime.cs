using System.Runtime.InteropServices;
using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// Per-instance runtime state. Owned by one ParticleSystem; clones create their own.
	internal sealed class PsRuntime
	{
		public readonly ParticleSystem Owner;
		public readonly List<PsPart> Parts = new();
		public float T, EmitAcc;
		public bool Playing, Logged; public float LastNearLog;
		public readonly bool[] BurstDone = new bool[4];
		public Vector3 LastPos, EmitterVel;
		public readonly PsRng Rng;
		G.MeshInstance3D m_Node;
		G.ArrayMesh m_Mesh;
		Material m_MatSrc; G.Material m_GMat;

		public PsRuntime(ParticleSystem owner) { Owner = owner; Rng = new PsRng(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(owner) ^ unchecked((int)owner.randomSeed * 7919)); LastPos = owner.transform.position; }
		public void ResetBursts() { Array.Clear(BurstDone); }

		public void EnsureNode(ParticleSystemRenderer rend, Material mat)
		{
			if (m_Node == null || !G.GodotObject.IsInstanceValid(m_Node))
			{
				m_Node = new G.MeshInstance3D { Name = "ShurikenParticles" };
				m_Mesh = new G.ArrayMesh();
				m_Node.Mesh = m_Mesh;
				UnityRuntime.WorldRoot.AddChild(m_Node);
			}
			if (m_MatSrc != mat || m_GMat == null)
			{
				m_MatSrc = mat;
				m_GMat = SceneVisuals.GodotMaterial(mat, rend, null);
				m_Node.MaterialOverride = m_GMat;
			}
			rend.m_Godot = m_Node;
			RenderLayers.Apply(rend);
			m_Node.Visible = true;
		}

		public void Hide() { if (m_Node != null && G.GodotObject.IsInstanceValid(m_Node)) m_Node.Visible = false; }

		static Godot.Collections.Array s_Arrays;
		static readonly int[] s_Slots = { (int)G.Mesh.ArrayType.Vertex, (int)G.Mesh.ArrayType.Normal, (int)G.Mesh.ArrayType.Color, (int)G.Mesh.ArrayType.TexUV, (int)G.Mesh.ArrayType.Index };
		static Godot.Collections.Array NewArrays() { var a = new Godot.Collections.Array(); a.Resize((int)G.Mesh.ArrayType.Max); return a; }
		/// perf (HOTSPOTS H08): the draw item's lists go to Godot as spans (no per-frame ToArray copies); each Variant is freed
		/// at once (no finalizer churn). The packed arrays get the same elements as the arrays did.
		public void Upload(System.Collections.Generic.List<G.Vector3> verts, System.Collections.Generic.List<G.Vector3> norms, System.Collections.Generic.List<G.Color> cols, System.Collections.Generic.List<G.Vector2> uvs, System.Collections.Generic.List<int> idx)
		{
			if (m_Node == null || !G.GodotObject.IsInstanceValid(m_Node)) return;
			m_Mesh.ClearSurfaces();
			if (verts.Count == 0) { m_Node.Visible = false; return; }
			// perf (REWRITE.md): one surface Array for every upload (main thread only), the same contents as a fresh one:
			// every slot this sets is set or reset each time, the rest stay nil; emptied after the copy into the mesh
			var arr = s_Arrays ??= NewArrays();
			using (var v = G.Variant.CreateFrom(CollectionsMarshal.AsSpan(verts))) arr[(int)G.Mesh.ArrayType.Vertex] = v;
			if (norms != null) { using var v = G.Variant.CreateFrom(CollectionsMarshal.AsSpan(norms)); arr[(int)G.Mesh.ArrayType.Normal] = v; }
			else arr[(int)G.Mesh.ArrayType.Normal] = default(G.Variant);
			using (var v = G.Variant.CreateFrom(CollectionsMarshal.AsSpan(cols))) arr[(int)G.Mesh.ArrayType.Color] = v;
			using (var v = G.Variant.CreateFrom(CollectionsMarshal.AsSpan(uvs))) arr[(int)G.Mesh.ArrayType.TexUV] = v;
			using (var v = G.Variant.CreateFrom(CollectionsMarshal.AsSpan(idx))) arr[(int)G.Mesh.ArrayType.Index] = v;
			m_Mesh.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
			foreach (var i in s_Slots) arr[i] = default(G.Variant);
			m_Node.Visible = true;
		}
		public void LogMeshMode(ParticleSystem ps, ParticleSystemRenderer rend, G.ArrayMesh mesh, Material mat)
		{
			if (Logged || !CW.CWBoot.DebugMode) return;
			Logged = true;
			CW.Port.Log.Info($"[shuriken] '{ps.name}' drawn in Mesh mode: {Parts.Count} particles, mesh '{rend.m_Mesh?.name}' ({mesh.GetSurfaceCount()} surfaces), shader {mat.shader?.m_Name}");
		}

		public void Dispose() { if (m_Node != null && G.GodotObject.IsInstanceValid(m_Node)) m_Node.QueueFree(); m_Node = null; }
	}

}
