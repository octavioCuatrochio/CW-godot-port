using System;
using System.Collections.Generic;

namespace CW.Port.Px
{
	/// PhysX 2.8 Core/Common/src/SweepTests.cpp, from CWClient.exe (HISTORY.md (PHYSX) section 4). All inputs in one frame (Unity
	/// space relative to a touched-geometry offset); dir is unit.
	internal static class PxSweeps
	{
		const float kBias = 0.01f;   // DAT_00b77d18

		/// FUN_00a1cce0
		static bool CoarseCull(V3 center, V3 dir, float t, float radius, in Tri tri)
		{
			V3 tc = ((tri.p0 + tri.p1) + tri.p2) * 0.33333334f;
			float d = (float)(Math.Sqrt(PxMath.DistPointSegSq(center, dir, t, tc)) - radius - 1e-4f);
			if (0f > d) return true;
			float d2 = d * d;
			return (tri.p0 - tc).SqrMagnitude >= d2 || (tri.p1 - tc).SqrMagnitude >= d2 || (tri.p2 - tc).SqrMagnitude >= d2;
		}

		/// FUN_00a1cd90
		static bool CullTriangle(in Tri tri, V3 dir, float radius, float length, float dpc0)
		{
			float dp0 = V3.Dot(tri.p0, dir), dp1 = V3.Dot(tri.p1, dir), dp2 = V3.Dot(tri.p2, dir);
			float dp = Math.Min(Math.Min(dp0, dp1), dp2);
			if (dp > (radius + length) + dpc0) return false;
			if (dpc0 > dp0 && dpc0 > dp1 && dpc0 > dp2) return false;
			return true;
		}

		/// FUN_00a1c8b0: sphere (center, radius) swept along dir against one triangle with unit normal n (facing -dir)
		public static bool SweepSphereVsTri(in Tri tri, V3 n, V3 center, float radius, V3 dir, out float d)
		{
			d = 0f;
			V3 R = n * radius;
			if (V3.Dot(dir, R) >= 0f) R = -R;
			int r = PxMath.RayTriSpecial(center - R, dir, tri.p0, tri.p1, tri.p2, out float t, out float u, out float v);
			if (r == 0) return false;
			if (r == 2) { if (t < 0f) return false; d = t; return true; }
			float w = (1f - u) - v;
			V3 P = (tri.p1 * u + tri.p2 * v) + tri.p0 * w;
			int i0, other;
			bool vertex;
			if (u < 0f)
			{
				if (v < 0f) vertex = VertexTest(tri, P, i0 = 0, 1, 2, out other);
				else if (u + v > 1f) vertex = VertexTest(tri, P, i0 = 2, 0, 1, out other);
				else { vertex = false; i0 = 0; other = 2; }
			}
			else
			{
				if (v < 0f)
				{
					if (u + v > 1f) vertex = VertexTest(tri, P, i0 = 1, 0, 2, out other);
					else { vertex = false; i0 = 0; other = 1; }
				}
				else { vertex = false; i0 = 1; other = 2; }
			}
			if (vertex) return PxMath.RaySphere(center, dir, 100f, tri[i0], radius, out d);
			Span<float> ts = stackalloc float[2];
			int n2 = PxMath.RayCapsule(center, dir, tri[i0], tri[other], radius, ts);
			if (n2 == 0) return false;
			float tt = n2 == 1 ? ts[0] : Math.Min(ts[0], ts[1]);
			if (tt < 0f) return false;
			d = tt; return true;
		}

		/// FUN_00a1c7b0: true = the closest feature is vertex i0, else other = the edge's second vertex
		static bool VertexTest(in Tri tri, V3 P, int i0, int i1, int i2, out int other)
		{
			V3 a = tri[i0] - tri[i1];
			if (V3.Dot(a, a) > V3.Dot(a, P - tri[i1])) { other = i1; return false; }
			V3 b = tri[i0] - tri[i2];
			if (V3.Dot(b, b) > V3.Dot(b, P - tri[i2])) { other = i2; return false; }
			other = -1; return true;
		}

		/// FUN_00a20dc0 (indexed: cachedIndex < 0) and FUN_00a21000 (cached triangle first)
		public static bool SweepSphereTriangles(List<Tri> tris, int start, int count, V3 center, float radius, V3 dir, float length,
			int cachedIndex, out V3 hit, out V3 normal, out float d, out int index)
		{
			hit = default; normal = default; d = length; index = -1;
			if (count == 0) return false;
			float dpc0 = V3.Dot(center, dir);
			bool cached = cachedIndex >= 0 && cachedIndex < count;
			for (int ii = 0; ii < count; ii++)
			{
				int i = !cached ? ii : ii == 0 ? cachedIndex : ii == cachedIndex ? 0 : ii;
				var tri = tris[start + i];
				if (!CoarseCull(center, dir, d, radius, tri)) continue;
				if (!CullTriangle(tri, dir, radius, length, dpc0)) continue;
				V3 n = tri.DenormalizedNormal();
				float mag = n.Magnitude;
				if (mag == 0f) continue;
				if (V3.Dot(n, dir) > 0f) continue;
				n = n * (1f / mag);
				if (!SweepSphereVsTri(tri, n, center, radius, dir, out float t)) continue;
				float tb = (float)((double)V3.Dot(n, dir) * kBias + t);
				if (tb < d) { d = tb; index = i; }
			}
			if (index < 0) return false;
			var best = tris[start + index];
			V3 centerAt = center + dir * d;
			V3 triN = best.DenormalizedNormal().Normalized();
			float dUnbiased = d - V3.Dot(dir, triN) * kBias;
			hit = PxMath.ClosestPointOnTriangle(center + dir * dUnbiased, best.p0, best.p1, best.p2);
			normal = (centerAt - hit).Normalized();
			d = dUnbiased;
			return true;
		}

		/// FUN_00a1db80: each triangle facing the motion, extruded by +-e: one cap and the 6 side triangles of its 3 edge quads
		/// (each turned to face -dir); map[] gives the source triangle.
		public static void Extrude(List<Tri> src, int start, int count, V3 e, V3 dir, List<Tri> outTris, List<int> map)
		{
			// FUN_00a1db80 (mesh) / FUN_00a1ce30 (box): A = p - e, B = p + e (SSE float); cap = B if dot(n, e) >= 0 (SSE dot,
			// FUN_00a96880) else A; then the 3 edge quads as 6 triangles in this order and diagonal, each with vertices 1 and 2
			// swapped (FUN_00ad7650) when its normal faces along dir
			for (int i = 0; i < count; i++)
			{
				var t = src[start + i];
				V3 n = t.DenormalizedNormal();
				if (V3.Dot(n, dir) > 0f) continue;   // FUN_00821bb0 (x87) <= 0 kept
				V3 b0 = t.p0 + e, b1 = t.p1 + e, b2 = t.p2 + e, a0 = t.p0 - e, a1 = t.p1 - e, a2 = t.p2 - e;
				outTris.Add(V3.DotSse(n, e) >= 0f ? new Tri(b0, b1, b2) : new Tri(a0, a1, a2)); map.Add(i);
				Side(a1, b1, b2, dir, outTris, map, i);
				Side(a1, b2, a2, dir, outTris, map, i);
				Side(a0, a2, b2, dir, outTris, map, i);
				Side(a0, b2, b0, dir, outTris, map, i);
				Side(b0, b1, a1, dir, outTris, map, i);
				Side(b0, a1, a0, dir, outTris, map, i);
			}
		}
		static void Side(V3 p0, V3 p1, V3 p2, V3 dir, List<Tri> outTris, List<int> map, int src)
		{
			var t = new Tri(p0, p1, p2); if (V3.Dot(t.DenormalizedNormal(), dir) > 0f) t = t.Flipped();
			outTris.Add(t); map.Add(src);
		}

		[ThreadStatic] static List<Tri> s_Ext; [ThreadStatic] static List<int> s_Map;

		/// FUN_00a226e0 SweepCapsuleTriangles: capsule = center +- height*0.5 on the up axis, radius.
		/// A purely vertical move sweeps the leading sphere only (with the cached triangle); otherwise the triangles are extruded.
		public static bool SweepCapsuleTriangles(int up, List<Tri> tris, int start, int count, V3 center, float radius, float height,
			V3 dir, float length, int cachedIndex, out V3 hit, out V3 normal, out float d, out int index)
		{
			V3 side = dir; side[up] = 0f;
			if (side.IsZero)
			{
				V3 c = center;
				float hh = height * 0.5f;
				if ((BitConverter.SingleToInt32Bits(dir[up]) & int.MinValue) == 0) c[up] = c[up] + hh; else c[up] = c[up] - hh;
				return SweepSphereTriangles(tris, start, count, c, radius, dir, length, Math.Max(0, cachedIndex), out hit, out normal, out d, out index);
			}
			V3 e = V3.Zero; e[up] = height * 0.5f;
			return SweepSegmentExtruded(tris, start, count, center, e, radius, dir, length, out hit, out normal, out d, out index);
		}

		/// the extruded path: segment center +- e with radius, swept along dir (used for capsules of any axis and for boxes)
		public static bool SweepSegmentExtruded(List<Tri> tris, int start, int count, V3 center, V3 e, float radius, V3 dir, float length,
			out V3 hit, out V3 normal, out float d, out int index)
		{
			var ext = s_Ext ??= new List<Tri>(); var map = s_Map ??= new List<int>();
			ext.Clear(); map.Clear();
			Extrude(tris, start, count, e, dir, ext, map);
			if (!SweepSphereTriangles(ext, 0, ext.Count, center, radius, dir, length, -1, out hit, out normal, out d, out int ei)) { index = -1; return false; }
			index = map[ei];
			// the hit point on the source triangle (the extruded one lies on the Minkowski sum)
			var src = tris[start + index];
			V3 centerAt = center + dir * d;
			hit =ClosestOnTriToSegment(src, centerAt - e, centerAt + e);
			return true;
		}

		static V3 ClosestOnTriToSegment(in Tri t, V3 s0, V3 s1)
		{
			// a few points along the segment; the triangle point closest to the segment (only the reported hit point uses it)
			V3 best = default; float bd = float.MaxValue;
			for (int k = 0; k <= 8; k++)
			{
				V3 p = s0 + (s1 - s0) * (k / 8f);
				V3 q = PxMath.ClosestPointOnTriangle(p, t.p0, t.p1, t.p2);
				float dd = (q - p).SqrMagnitude;
				if (dd < bd) { bd = dd; best = q; }
			}
			return best;
		}

		/// FUN_00a200b0 SweepSphereCapsule: the sphere moves along dir against the capsule (p0, p1, capR)
		public static bool SweepSphereCapsule(V3 sc, float sr, V3 p0, V3 p1, float capR, V3 dir, float length, out float d, out V3 ip, out V3 nrm)
		{
			d = 0f; ip = default; nrm = default;
			Span<float> ts = stackalloc float[2];
			int n = PxMath.RayCapsule(sc, dir, p0, p1, capR + sr, ts);
			if (n == 0) return false;
			float t = n == 1 ? ts[0] : Math.Min(ts[0], ts[1]);
			if (!(t >= 0f && t < length)) return false;
			d = t;
			V3 at = sc + dir * t;
			PxMath.DistPointSegmentSq(p0, p1, at, out float pt);
			V3 q = p0 + (p1 - p0) * pt;
			nrm = (q - at).Normalized();     // from the sphere towards the capsule axis
			ip = q - nrm * capR;
			return true;
		}

		/// FUN_00a202c0 SweepCapsuleCapsule (Minkowski parallelogram + 4 edge capsules): capsule A moves along dir against B
		public static bool SweepCapsuleCapsule(V3 a0, V3 a1, float ar, V3 b0, V3 b1, float br, V3 dir, float length, out float d, out V3 ip, out V3 nrm)
		{
			d = 0f; ip = default; nrm = default;
			float r = ar + br;
			// M = B - A: the ray from the origin along dir against M inflated by r
			V3 m00 = b0 - a0, m01 = b0 - a1, m10 = b1 - a0, m11 = b1 - a1;
			float best = length; bool hit = false;
			V3 o = V3.Zero;
			V3 fn = V3.Cross(m10 - m00, m01 - m00);
			float fl = fn.Magnitude;
			if (fl > 1e-12f)
			{
				fn = fn * (1f / fl);
				if (V3.Dot(fn, dir) > 0f) fn = -fn;   // the face the ray meets
				V3 off = fn * r;
				foreach (var t in new[] { new Tri(m00 + off, m10 + off, m11 + off), new Tri(m00 + off, m11 + off, m01 + off) })
					if (PxMath.RayTriSpecial(o, dir, t.p0, t.p1, t.p2, out float tt, out _, out _) == 2 && tt >= 0f && tt < best) { best = tt; hit = true; }
			}
			if (!hit)
			{
				Span<float> ts = stackalloc float[2];
				(V3, V3)[] edges = { (m00, m10), (m10, m11), (m11, m01), (m01, m00) };
				foreach (var (e0, e1) in edges)
				{
					int n = PxMath.RayCapsule(o, dir, e0, e1, r, ts);
					if (n == 0) continue;
					float tt = n == 1 ? ts[0] : Math.Min(ts[0], ts[1]);
					if (tt >= 0f && tt < best) { best = tt; hit = true; }
				}
			}
			if (!hit) return false;
			d = best;
			V3 move = dir * d;
			PxMath.ClosestSegmentSegment(a0 + move, a1 + move, b0, b1, out V3 pa, out V3 pb);
			nrm = (pa - pb).Normalized();   // from B towards A
			ip = pb + nrm * br;
			return true;
		}

		// FUN_00a1fd90: Ice's box triangles, index table 0x00ccb208 over the corners of FUN_0084ae60
		// (0 = -x-y-z, 1 = +x-y-z, 2 = +x+y-z, 3 = -x+y-z, 4..7 the same at +z), no re-orientation
		static readonly int[] s_BoxTris = { 0, 2, 1, 0, 3, 2, 1, 6, 5, 1, 2, 6, 5, 7, 4, 5, 6, 7, 4, 3, 0, 4, 7, 3, 3, 6, 2, 3, 7, 6, 5, 0, 1, 5, 4, 0 };
		// the port builds corners from the Godot-space axes: its bit0 set = Godot +x = Unity local -x, so bit0 is inverted
		static readonly int[] s_IceToBits = { 1, 0, 2, 3, 5, 4, 6, 7 };
		/// the 12 triangles of a box from its 8 corners (port corner index = bit0 x, bit1 y, bit2 z of the local sign)
		public static void BoxTriangles(V3[] corners, V3 center, List<Tri> outTris)
		{
			for (int i = 0; i < 36; i += 3)
				outTris.Add(new Tri(corners[s_IceToBits[s_BoxTris[i]]], corners[s_IceToBits[s_BoxTris[i + 1]]], corners[s_IceToBits[s_BoxTris[i + 2]]]));
		}
	}
}
