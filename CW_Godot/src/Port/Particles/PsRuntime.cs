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

		public void Upload(G.Vector3[] verts, G.Vector3[] norms, G.Color[] cols, G.Vector2[] uvs, int[] idx)
		{
			if (m_Node == null || !G.GodotObject.IsInstanceValid(m_Node)) return;
			m_Mesh.ClearSurfaces();
			if (verts.Length == 0) { m_Node.Visible = false; return; }
			using var arr = new Godot.Collections.Array();   // perf: freed now, not by the finalizer thread
			arr.Resize((int)G.Mesh.ArrayType.Max);
			arr[(int)G.Mesh.ArrayType.Vertex] = verts;
			if (norms != null) arr[(int)G.Mesh.ArrayType.Normal] = norms;
			arr[(int)G.Mesh.ArrayType.Color] = cols;
			arr[(int)G.Mesh.ArrayType.TexUV] = uvs;
			arr[(int)G.Mesh.ArrayType.Index] = idx;
			m_Mesh.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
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
