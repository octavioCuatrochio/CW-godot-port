using System;
using System.Collections.Generic;
using CW.Port;
using G = Godot;

namespace CW.Bots
{
	/// Closest point on the baked navmesh, for BotNav.Closest. Godot's NavigationServer3D.MapGetClosestPoint tests every
	/// polygon of the map (~1-2 ms on a 21k-polygon level, ~500 calls per 10 s with 10 bots: ~11 % of the server's main
	/// thread, and up to 30-60 ms in one FindCover). This answers the same question (the nearest point on the mesh surface,
	/// 3D distance) from the same polygons through a 2D grid of triangles: only the cells near the query are searched,
	/// ring by ring, until no unsearched triangle can be closer. Immutable once built, so any thread may query it.
	internal sealed class BotNavGrid
	{
		readonly G.Vector3[] m_A, m_B, m_C;      // triangles (polygon fans)
		readonly int[][] m_Cells;                // per cell: triangle indices
		readonly float m_Cell, m_MinX, m_MinZ;
		readonly int m_W, m_H;

		internal int Triangles => m_A.Length;

		BotNavGrid(List<(G.Vector3, G.Vector3, G.Vector3)> tris, float cell)
		{
			int n = tris.Count;
			m_A = new G.Vector3[n]; m_B = new G.Vector3[n]; m_C = new G.Vector3[n];
			float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
			for (int i = 0; i < n; i++)
			{
				(m_A[i], m_B[i], m_C[i]) = tris[i];
				foreach (var v in new[] { m_A[i], m_B[i], m_C[i] })
				{ minX = Math.Min(minX, v.X); maxX = Math.Max(maxX, v.X); minZ = Math.Min(minZ, v.Z); maxZ = Math.Max(maxZ, v.Z); }
			}
			m_Cell = cell; m_MinX = minX; m_MinZ = minZ;
			m_W = Math.Max(1, (int)Math.Ceiling((maxX - minX) / cell) + 1);
			m_H = Math.Max(1, (int)Math.Ceiling((maxZ - minZ) / cell) + 1);
			var lists = new List<int>[m_W * m_H];
			for (int i = 0; i < n; i++)
			{
				float x0 = Math.Min(m_A[i].X, Math.Min(m_B[i].X, m_C[i].X)), x1 = Math.Max(m_A[i].X, Math.Max(m_B[i].X, m_C[i].X));
				float z0 = Math.Min(m_A[i].Z, Math.Min(m_B[i].Z, m_C[i].Z)), z1 = Math.Max(m_A[i].Z, Math.Max(m_B[i].Z, m_C[i].Z));
				int cx0 = CX(x0), cx1 = CX(x1), cz0 = CZ(z0), cz1 = CZ(z1);
				for (int cz = cz0; cz <= cz1; cz++)
					for (int cx = cx0; cx <= cx1; cx++)
						(lists[cz * m_W + cx] ??= new List<int>()).Add(i);
			}
			m_Cells = new int[lists.Length][];
			for (int k = 0; k < lists.Length; k++) m_Cells[k] = lists[k]?.ToArray() ?? Array.Empty<int>();
		}

		int CX(float x) => Math.Clamp((int)((x - m_MinX) / m_Cell), 0, m_W - 1);
		int CZ(float z) => Math.Clamp((int)((z - m_MinZ) / m_Cell), 0, m_H - 1);

		/// the mesh's polygons (vertex indices into its vertex array) as triangle fans
		internal static BotNavGrid Build(G.NavigationMesh mesh, float cell = 4f)
		{
			var verts = mesh.GetVertices();
			var tris = new List<(G.Vector3, G.Vector3, G.Vector3)>();
			int pc = mesh.GetPolygonCount();
			for (int p = 0; p < pc; p++)
			{
				var poly = mesh.GetPolygon(p);
				for (int k = 1; k + 1 < poly.Length; k++) tris.Add((verts[poly[0]], verts[poly[k]], verts[poly[k + 1]]));
			}
			return tris.Count == 0 ? null : new BotNavGrid(tris, cell);
		}

		/// the nearest point of the mesh surface to p
		internal G.Vector3 Closest(G.Vector3 p)
		{
			int pcx = (int)Math.Floor((p.X - m_MinX) / m_Cell), pcz = (int)Math.Floor((p.Z - m_MinZ) / m_Cell);
			float best = float.MaxValue; G.Vector3 bestPt = p; bool any = false;
			int maxRing = Math.Max(m_W, m_H) + Math.Max(Math.Abs(pcx), Math.Abs(pcz)) + 1;
			for (int r = 0; r <= maxRing; r++)
			{
				// every triangle not yet searched lies in a cell at least (r - 1) cells away in x or z from p's cell, so at
				// least (r - 1) * cell away from p; once that exceeds the best distance the search is done
				if (any)
				{
					float lower = (r - 1) * m_Cell;
					if (lower > 0f && lower * lower > best) break;
				}
				// the cells at Chebyshev distance r from p's cell: rows pcz-r and pcz+r in full, the columns between
				for (int cx = pcx - r; cx <= pcx + r; cx++) { Visit(cx, pcz - r); if (r > 0) Visit(cx, pcz + r); }
				for (int cz = pcz - r + 1; cz <= pcz + r - 1; cz++) { Visit(pcx - r, cz); if (r > 0) Visit(pcx + r, cz); }
			}
			return bestPt;

			void Visit(int cx, int cz)
			{
				if (cx < 0 || cx >= m_W || cz < 0 || cz >= m_H) return;
				foreach (int i in m_Cells[cz * m_W + cx])
				{
					var q = ClosestOnTriangle(p, m_A[i], m_B[i], m_C[i]);
					float d = (q - p).LengthSquared();
					if (d < best) { best = d; bestPt = q; any = true; }
				}
			}
		}

		/// Ericson, Real-Time Collision Detection 5.1.5
		static G.Vector3 ClosestOnTriangle(G.Vector3 p, G.Vector3 a, G.Vector3 b, G.Vector3 c)
		{
			G.Vector3 ab = b - a, ac = c - a, ap = p - a;
			float d1 = ab.Dot(ap), d2 = ac.Dot(ap);
			if (d1 <= 0f && d2 <= 0f) return a;
			G.Vector3 bp = p - b; float d3 = ab.Dot(bp), d4 = ac.Dot(bp);
			if (d3 >= 0f && d4 <= d3) return b;
			float vc = d1 * d4 - d3 * d2;
			if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
			G.Vector3 cp = p - c; float d5 = ab.Dot(cp), d6 = ac.Dot(cp);
			if (d6 >= 0f && d5 <= d6) return c;
			float vb = d5 * d2 - d1 * d6;
			if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
			float va = d3 * d6 - d5 * d4;
			if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
			float denom = 1f / (va + vb + vc);
			return a + ab * (vb * denom) + ac * (vc * denom);
		}
	}
}
