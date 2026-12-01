using System;

namespace CW.Port.Px
{
	/// PhysX 2.8 NxVec3 as compiled into CWClient.exe (see HISTORY.md (PHYSX) "Numeric note"): SSE ops are float; the x87 dot product
	/// (FUN_00821bb0: z*z' + y*y' then + x*x', 53-bit) is evaluated in double and rounded where the original stores it.
	internal struct V3
	{
		public float x, y, z;
		public V3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
		public static readonly V3 Zero = default;
		public float this[int i]
		{
			readonly get => i == 0 ? x : i == 1 ? y : z;
			set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; }
		}
		public static V3 operator +(V3 a, V3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
		public static V3 operator -(V3 a, V3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
		public static V3 operator -(V3 a) => new(-a.x, -a.y, -a.z);
		public static V3 operator *(V3 a, float s) => new(a.x * s, a.y * s, a.z * s);
		public static V3 operator *(float s, V3 a) => new(a.x * s, a.y * s, a.z * s);
		/// x87 dot (FUN_00821bb0), rounded to float
		/// SSE float dot in Ice order ((z*z + y*y) + x*x), e.g. FUN_00a96880
		public static float DotSse(V3 a, V3 b) => (a.z * b.z + a.y * b.y) + a.x * b.x;
		public static float Dot(V3 a, V3 b) => (float)((double)a.z * b.z + (double)a.y * b.y + (double)a.x * b.x);
		/// FUN_00827e40
		public static V3 Cross(V3 a, V3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
		/// FUN_00832e10 (x87 sqrt)
		public readonly float Magnitude => (float)Math.Sqrt((double)x * x + (double)y * y + (double)z * z);
		public readonly float SqrMagnitude => Dot(this, this);
		/// FUN_00821cd0: SSE; unchanged when the squared length is 0
		public readonly V3 Normalized()
		{
			float m = x * x + y * y + z * z;
			if (m == 0f) return this;
			float inv = 1f / MathF.Sqrt(m);
			return new V3(x * inv, y * inv, z * inv);
		}
		/// FUN_00a165a0: all components zero, sign ignored
		public readonly bool IsZero => ((BitConverter.SingleToInt32Bits(x) | BitConverter.SingleToInt32Bits(y) | BitConverter.SingleToInt32Bits(z)) & 0x7fffffff) == 0;
		public override readonly string ToString() => $"({x:F4},{y:F4},{z:F4})";
	}

	/// NxExtendedVec3 (double) - controller positions and touched-geometry offsets
	internal struct D3
	{
		public double x, y, z;
		public D3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
		public double this[int i]
		{
			readonly get => i == 0 ? x : i == 1 ? y : z;
			set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; }
		}
		public static D3 operator +(D3 a, V3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
		public static V3 operator -(D3 a, D3 b) => new((float)(a.x - b.x), (float)(a.y - b.y), (float)(a.z - b.z));
		public static D3 From(V3 v) => new(v.x, v.y, v.z);
		public readonly V3 ToV3() => new((float)x, (float)y, (float)z);
		public override readonly string ToString() => $"({x:F4},{y:F4},{z:F4})";
	}

	internal struct Tri
	{
		public V3 p0, p1, p2;
		public Tri(V3 a, V3 b, V3 c) { p0 = a; p1 = b; p2 = c; }
		public readonly V3 this[int i] => i == 0 ? p0 : i == 1 ? p1 : p2;
		/// FUN_00a168c0: (p0-p1) x (p0-p2)
		public readonly V3 DenormalizedNormal() => V3.Cross(p0 - p1, p0 - p2);
		public readonly Tri Flipped() => new(p0, p2, p1);
		public readonly Tri Offset(V3 o) => new(p0 - o, p1 - o, p2 - o);
	}

	/// Core/Common geometry kernels decoded from CWClient.exe (HISTORY.md (PHYSX) section 4)
	internal static class PxMath
	{
		/// FUN_00a1cc30: squared distance from point to the segment origin + dir*[0, t] (dir unit)
		public static float DistPointSegSq(V3 origin, V3 dir, float t, V3 point)
		{
			V3 diff = point - origin;
			float fT = V3.Dot(diff, dir);
			if (fT > 0f) diff = fT >= t ? diff - dir * t : diff - dir * fT;
			return diff.SqrMagnitude;
		}

		/// FUN_00a1c5c0 (Moller-Trumbore): 0 parallel, 1 outside (u, v valid), 2 inside (t valid)
		public static int RayTriSpecial(V3 orig, V3 dir, V3 v0, V3 v1, V3 v2, out float t, out float u, out float v)
		{
			t = 0f; u = 0f; v = 0f;
			V3 e1 = v1 - v0, e2 = v2 - v0;
			V3 pv = V3.Cross(dir, e2);
			float det = V3.Dot(e1, pv);
			if (det > -1e-6f && det < 1e-6f) return 0;
			float inv = (float)(1.0 / det);
			V3 tv = orig - v0;
			u = (float)((double)V3.Dot(tv, pv) * inv);
			V3 qv = V3.Cross(tv, e1);
			v = (float)((double)V3.Dot(dir, qv) * inv);
			if (u < 0f || u > 1f || v < 0f || u + v > 1f) return 1;
			t = (float)((double)V3.Dot(e2, qv) * inv);
			return 2;
		}

		/// FUN_00a1c6f0: ray (unit dir) against a sphere; an origin inside gives t = 0
		public static bool RaySphere(V3 origin, V3 dir, float maxT, V3 center, float radius, out float t)
		{
			t = 0f;
			V3 m = center - origin;
			float b = V3.Dot(dir, m), c = V3.Dot(m, m), r2 = radius * radius;
			if (r2 >= c) return true;
			if (0f >= b) return false;
			if (b - maxT > radius) return false;
			float disc = r2 - (c - b * b);
			if (0f > disc) return false;
			t = (float)(b - (double)MathF.Sqrt(disc));
			return t <= maxT;
		}

		/// FUN_00a173e0 (Ice version of Eberly's line/capsule, segment on [0, L] from p0). Up to two t values, in units of dir.
		public static int RayCapsule(V3 origin, V3 dir, V3 p0, V3 p1, float radius, Span<float> outT)
		{
			V3 W = p1 - p0;
			float L = W.Magnitude;
			if (L == 0f) { if (RaySphereBoth(origin, dir, p0, radius, out float a, out float b)) { outT[0] = a; outT[1] = b; return 2; } return 0; }
			W = W * (1f / L);
			V3 U;
			if (Math.Abs(W.x) >= Math.Abs(W.y)) { float inv = (float)(1.0 / Math.Sqrt((double)W.z * W.z + (double)W.x * W.x)); U = new V3(-W.z * inv, 0f, W.x * inv); }
			else { float inv = (float)(1.0 / Math.Sqrt((double)W.z * W.z + (double)W.y * W.y)); U = new V3(0f, W.z * inv, -W.y * inv); }
			V3 Vv = V3.Cross(W, U).Normalized();
			V3 D = new(V3.Dot(U, dir), V3.Dot(Vv, dir), V3.Dot(W, dir));
			float dl = D.Magnitude;
			float s = (float)(1.0 / dl);
			D = D * s;
			V3 diff = origin - p0;
			V3 P = new(V3.Dot(U, diff), V3.Dot(Vv, diff), V3.Dot(W, diff));
			float r2 = radius * radius;
			if (Math.Abs(D.z) >= 0.9999999f || dl < 1.1920929e-7f)
			{
				float disc = r2 - P.x * P.x - P.y * P.y;
				if (disc < 0f || D.z == 0f) return 0;
				float root = MathF.Sqrt(disc);
				if (D.z < 0f) { outT[0] = (P.z + root) * s; outT[1] = -(s * ((L - P.z) + root)); }
				else { outT[0] = -((root + P.z) * s); outT[1] = s * ((L - P.z) + root); }
				return 2;
			}
			float a2 = D.x * D.x + D.y * D.y;
			float a1 = D.x * P.x + D.y * P.y;
			float a0 = (P.x * P.x + P.y * P.y) - r2;
			float discr = a1 * a1 - a0 * a2;
			if (discr < 0f) return 0;
			int q = 0;
			if (discr <= 0f)
			{
				float tt = -(a1 / a2);
				float zz = tt * D.z + P.z;
				if (zz >= 0f && zz <= L) { outT[0] = tt * s; return 1; }
			}
			else
			{
				float root = MathF.Sqrt(discr), inv = 1f / a2;
				float tt = (-a1 - root) * inv, zz = tt * D.z + P.z;
				if (zz >= 0f && zz <= L) outT[q++] = tt * s;
				tt = (root - a1) * inv; zz = tt * D.z + P.z;
				if (zz >= 0f && zz <= L) outT[q++] = tt * s;
				if (q == 2) return 2;
			}
			// hemisphere at p0
			a1 = P.z * D.z + a1;
			a0 = P.z * P.z + a0;
			float d0 = a1 * a1 - a0;
			if (d0 <= 0f)
			{
				if (d0 == 0f && -a1 * D.z + P.z <= 0f) { outT[q++] = -a1 * s; if (q == 2) return 2; }
			}
			else
			{
				float root = MathF.Sqrt(d0);
				float tt = -a1 - root;
				if (tt * D.z + P.z <= 0f) { outT[q++] = tt * s; if (q == 2) return 2; }
				tt = root - a1;
				if (tt * D.z + P.z <= 0f) { outT[q++] = tt * s; if (q == 2) return 2; }
			}
			// hemisphere at p1
			a1 = a1 - D.z * L;
			float d1 = a1 * a1 - ((L - P.z * 2f) * L + a0);
			if (d1 <= 0f)
			{
				if (d1 == 0f && L <= -a1 * D.z + P.z) { outT[q++] = -a1 * s; if (q == 2) return 2; }
			}
			else
			{
				float root = MathF.Sqrt(d1);
				float tt = -a1 - root;
				if (L <= tt * D.z + P.z) { outT[q++] = tt * s; if (q == 2) return 2; }
				tt = root - a1;
				if (L <= tt * D.z + P.z) { outT[q++] = tt * s; if (q == 2) return 2; }
			}
			return q;
		}

		static bool RaySphereBoth(V3 o, V3 d, V3 c, float r, out float t0, out float t1)
		{
			t0 = t1 = 0f;
			V3 m = o - c;
			float a = V3.Dot(d, d), b = V3.Dot(m, d), cc = V3.Dot(m, m) - r * r;
			float disc = b * b - a * cc;
			if (disc < 0f || a == 0f) return false;
			float root = MathF.Sqrt(disc);
			t0 = (-b - root) / a; t1 = (-b + root) / a;
			return true;
		}

		/// FUN_00ae0660: squared distance point / segment, t = parameter on [0,1]
		public static float DistPointSegmentSq(V3 p0, V3 p1, V3 point, out float t)
		{
			V3 d = point - p0, e = p1 - p0;
			float dot = e.x * d.x + e.z * d.z + e.y * d.y;
			if (dot > 0f)
			{
				float len = e.z * e.z + e.x * e.x + e.y * e.y;
				if (dot < len) { dot /= len; d = d - e * dot; } else { dot = 1f; d = d - e; }
			}
			else dot = 0f;
			t = dot;
			return (float)((double)d.y * d.y + (double)d.z * d.z + (double)d.x * d.x);
		}

		/// FUN_00a1b370: closest points between segments a0-a1 and b0-b1
		public static void ClosestSegmentSegment(V3 a0, V3 a1, V3 b0, V3 b1, out V3 pa, out V3 pb)
		{
			V3 d1 = a1 - a0, d2 = b1 - b0, r = a0 - b0;
			float a = V3.Dot(d1, d1), e = V3.Dot(d2, d2), f = V3.Dot(d2, r);
			float s, t;
			if (a <= 1e-12f && e <= 1e-12f) { pa = a0; pb = b0; return; }
			if (a <= 1e-12f) { s = 0f; t = Clamp01(f / e); }
			else
			{
				float c = V3.Dot(d1, r);
				if (e <= 1e-12f) { t = 0f; s = Clamp01(-c / a); }
				else
				{
					float b = V3.Dot(d1, d2), denom = a * e - b * b;
					s = denom != 0f ? Clamp01((b * f - c * e) / denom) : 0f;
					t = (b * s + f) / e;
					if (t < 0f) { t = 0f; s = Clamp01(-c / a); }
					else if (t > 1f) { t = 1f; s = Clamp01((b - c) / a); }
				}
			}
			pa = a0 + d1 * s; pb = b0 + d2 * t;
		}
		static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

		/// closest point on a triangle to p (Ericson). Replaces ComputeImpactData FUN_00a1f780 (the sphere touches the triangle at
		/// the triangle point closest to its centre; same point up to rounding; only the reported hit point depends on it).
		public static V3 ClosestPointOnTriangle(V3 p, V3 a, V3 b, V3 c)
		{
			V3 ab = b - a, ac = c - a, ap = p - a;
			float d1 = V3.Dot(ab, ap), d2 = V3.Dot(ac, ap);
			if (d1 <= 0f && d2 <= 0f) return a;
			V3 bp = p - b; float d3 = V3.Dot(ab, bp), d4 = V3.Dot(ac, bp);
			if (d3 >= 0f && d4 <= d3) return b;
			float vc = d1 * d4 - d3 * d2;
			if (vc <= 0f && d1 >= 0f && d3 <= 0f) { float v = d1 / (d1 - d3); return a + ab * v; }
			V3 cp = p - c; float d5 = V3.Dot(ab, cp), d6 = V3.Dot(ac, cp);
			if (d6 >= 0f && d5 <= d6) return c;
			float vb = d5 * d2 - d1 * d6;
			if (vb <= 0f && d2 >= 0f && d6 <= 0f) { float w = d2 / (d2 - d6); return a + ac * w; }
			float va = d3 * d6 - d5 * d4;
			if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) { float w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); return b + (c - b) * w; }
			float den = 1f / (va + vb + vc);
			float vv = vb * den, ww = vc * den;
			return a + ab * vv + ac * ww;
		}
	}
}
