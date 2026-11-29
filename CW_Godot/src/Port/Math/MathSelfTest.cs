using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using U = CW.Port;
using R = CW.MathRef;
using G = Godot;

namespace CW.Port
{
	/// `--cw-selftest` case "math" (REWRITE 4.1): the native UnityEngine math (computing with Godot's math types) against
	/// the frozen Unity-reference implementation (Port/Math/MathRef.cs, tag shim-checkpoint), over random inputs.
	/// Per operation: the largest absolute difference. Rotations are compared as rotations (q and -q are the same
	/// rotation: |dot| = 1) and their raw components are reported too; Euler angles through the rotation they produce.
	/// Cross/AngleAxis/Euler are checked raw (the Godot math core); their mirror conventions are SpaceSelfTest's (REWRITE 4.1b-2)
	internal static class MathSelfTest
	{
		const int N = 20000;
		const float Tol = 2e-4f;   // float noise of a different (but equivalent) formula on values of magnitude <= ~100

		static readonly System.Random s_Rng = new(12345);
		static float F(float a = 100f) => (float)(s_Rng.NextDouble() * 2 - 1) * a;
		static (U.Vector3 u, R.Vector3 r) V3(float a = 100f) { float x = F(a), y = F(a), z = F(a); return (new U.Vector3(x, y, z), new R.Vector3(x, y, z)); }
		static (U.Quaternion u, R.Quaternion r) Q(bool unit = true)
		{
			float x = F(1), y = F(1), z = F(1), w = F(1);
			if (unit) { float m = MathF.Sqrt(x * x + y * y + z * z + w * w); x /= m; y /= m; z /= m; w /= m; }
			return (new U.Quaternion(x, y, z, w), new R.Quaternion(x, y, z, w));
		}
		static float D(U.Vector3 a, R.Vector3 b) => Math.Max(Math.Abs(a.x - b.x), Math.Max(Math.Abs(a.y - b.y), Math.Abs(a.z - b.z)));
		static float D(U.Vector4 a, R.Vector4 b) => Math.Max(Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y)), Math.Max(Math.Abs(a.z - b.z), Math.Abs(a.w - b.w)));
		static float DQ(U.Quaternion a, R.Quaternion b) => Math.Max(Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y)), Math.Max(Math.Abs(a.z - b.z), Math.Abs(a.w - b.w)));
		/// rotation difference: 1 - |dot| of the normalised quaternions (0 = same rotation)
		static float DR(U.Quaternion a, R.Quaternion b)
		{
			float na = MathF.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z + a.w * a.w), nb = MathF.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z + b.w * b.w);
			return 1f - Math.Abs((a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w) / (na * nb));
		}
		static float DM(U.Matrix4x4 a, R.Matrix4x4 b) { float d = 0; for (int i = 0; i < 16; i++) d = Math.Max(d, Math.Abs(a[i] - b[i])); return d; }

		static readonly Dictionary<string, float> s_Max = new();
		static void Rec(string op, float d) { if (float.IsNaN(d)) d = float.PositiveInfinity; s_Max[op] = Math.Max(s_Max.TryGetValue(op, out var m) ? m : 0f, d); }

		internal static void Run(Action<bool, string, string> report)
		{
			s_Max.Clear();
			for (int i = 0; i < N; i++)
			{
				var (a, ar) = V3(); var (b, br) = V3(); var (n, nr) = V3(1f); float t = (float)s_Rng.NextDouble() * 1.4f - 0.2f;
				Rec("Vector3.Dot", Math.Abs(U.Vector3.Dot(a, b) - R.Vector3.Dot(ar, br)) / Math.Max(1f, Math.Abs(R.Vector3.Dot(ar, br))));
				Rec("Vector3.Cross", D(U.Vector3.CrossRaw(a, b), R.Vector3.Cross(ar, br)) / 100f);
				Rec("Vector3.magnitude", Math.Abs(a.magnitude - ar.magnitude));
				Rec("Vector3.normalized", D(a.normalized, ar.normalized));
				Rec("Vector3.Distance", Math.Abs(U.Vector3.Distance(a, b) - R.Vector3.Distance(ar, br)));
				Rec("Vector3.Lerp", D(U.Vector3.Lerp(a, b, t), R.Vector3.Lerp(ar, br, t)));
				Rec("Vector3.MoveTowards", D(U.Vector3.MoveTowards(a, b, t * 50f), R.Vector3.MoveTowards(ar, br, t * 50f)));
				Rec("Vector3.Reflect", D(U.Vector3.Reflect(a, n.normalized), R.Vector3.Reflect(ar, nr.normalized)));
				Rec("Vector3.Min/Max/Scale", Math.Max(D(U.Vector3.Min(a, b), R.Vector3.Min(ar, br)), Math.Max(D(U.Vector3.Max(a, b), R.Vector3.Max(ar, br)), D(U.Vector3.Scale(a, n), R.Vector3.Scale(ar, nr)))));
				Rec("Vector3 tiny normalize", D(new U.Vector3(1e-6f, 0, 0).normalized, new R.Vector3(1e-6f, 0, 0).normalized));

				var (q, qr) = Q(); var (p, pr) = Q();
				Rec("Quaternion*Quaternion", DQ(q * p, qr * pr));
				Rec("Quaternion*Vector3", D(q * a, qr * ar) / 100f);
				Rec("Quaternion.Dot", Math.Abs(U.Quaternion.Dot(q, p) - R.Quaternion.Dot(qr, pr)));
				float ang = F(360f); var (ax, axr) = V3(1f);
				Rec("Quaternion.AngleAxis", DQ(U.Quaternion.AngleAxisRaw(ang, ax), R.Quaternion.AngleAxis(ang, axr)));
				float ex = F(360f), ey = F(360f), ez = F(360f);
				Rec("Quaternion.Euler", DQ(U.Quaternion.EulerGui(ex, ey, ez), R.Quaternion.Euler(ex, ey, ez)));
				var ue = q.eulerAngles; var re = qr.eulerAngles;
				Rec("Quaternion.eulerAngles (as rotation)", DR(U.Quaternion.Euler(ue), R.Quaternion.Euler(re)));
				Rec("Quaternion.eulerAngles in [0,360)", (ue.x < -0.001f || ue.x >= 360f || ue.y < -0.001f || ue.y >= 360f || ue.z < -0.001f || ue.z >= 360f) ? 1f : 0f);
				Rec("Quaternion.Slerp (rotation)", DR(U.Quaternion.Slerp(q, p, t), R.Quaternion.Slerp(qr, pr, t)));
				Rec("Quaternion.Slerp (components)", DQ(U.Quaternion.Slerp(q, p, t), R.Quaternion.Slerp(qr, pr, t)));
				{ var (nq, nqr) = Q(unit: false); Rec("Quaternion.Slerp (non-unit, components)", DQ(U.Quaternion.Slerp(nq, p, t), R.Quaternion.Slerp(nqr, pr, t))); }
				{ var (nq, nqr) = Q(unit: false); Rec("Quaternion*Vector3 (non-unit)", D(nq * a, nqr * ar) / 100f); }
				Rec("Quaternion.FromToRotation (rotation)", DR(U.Quaternion.FromToRotation(a, b), R.Quaternion.FromToRotation(ar, br)));
				Rec("Quaternion.LookRotation (rotation)", DR(U.Quaternion.LookRotation(a, n), R.Quaternion.LookRotation(ar, nr)));
				Rec("Quaternion.LookRotation (components)", DQ(U.Quaternion.LookRotation(a, n), R.Quaternion.LookRotation(ar, nr)));
				Rec("Quaternion.Inverse", DQ(U.Quaternion.Inverse(q), R.Quaternion.Inverse(qr)));
				Rec("Quaternion.Normalize (non-unit)", DQ(U.Quaternion.Normalize(new U.Quaternion(q.x * 3, q.y * 3, q.z * 3, q.w * 3)), R.Quaternion.Normalize(new R.Quaternion(qr.x * 3, qr.y * 3, qr.z * 3, qr.w * 3))));

				var (s, sr) = V3(3f); s = new U.Vector3(Math.Abs(s.x) + 0.1f, Math.Abs(s.y) + 0.1f, Math.Abs(s.z) + 0.1f); sr = new R.Vector3(s.x, s.y, s.z);
				var m = U.Matrix4x4.TRS(a, q, s); var mr = R.Matrix4x4.TRS(ar, qr, sr);
				Rec("Matrix4x4.TRS", DM(m, mr) / 100f);
				var m2 = U.Matrix4x4.TRS(b, p, U.Vector3.one); var m2r = R.Matrix4x4.TRS(br, pr, R.Vector3.one);
				Rec("Matrix4x4 * Matrix4x4", DM(m * m2, mr * m2r) / 10000f);
				{ var ri = mr.inverse; float big = 1f; for (int k = 0; k < 16; k++) big = Math.Max(big, Math.Abs(ri[k])); Rec("Matrix4x4.inverse (relative to the largest entry)", DM(m.inverse, ri) / big); }   // Godot inverts in float, the reference in double
				Rec("Matrix4x4.MultiplyPoint3x4", D(m.MultiplyPoint3x4(b), mr.MultiplyPoint3x4(br)) / 1000f);
				Rec("Matrix4x4.MultiplyVector", D(m.MultiplyVector(b), mr.MultiplyVector(br)) / 1000f);
				Rec("Matrix4x4 * Vector4", D(m * new U.Vector4(b.x, b.y, b.z, 1f), mr * new R.Vector4(br.x, br.y, br.z, 1f)) / 1000f);
				Rec("Matrix4x4.transpose", DM(m.transpose, mr.transpose));
				float fov = 20f + (float)s_Rng.NextDouble() * 100f, asp = 0.5f + (float)s_Rng.NextDouble() * 2f;
				Rec("Matrix4x4.Perspective", DM(U.Matrix4x4.Perspective(fov, asp, 0.3f, 1000f), R.Matrix4x4.Perspective(fov, asp, 0.3f, 1000f)));
				Rec("Matrix4x4.Ortho", DM(U.Matrix4x4.Ortho(-a.x, a.x + 1f, -a.y, a.y + 1f, 0.3f, 1000f), R.Matrix4x4.Ortho(-ar.x, ar.x + 1f, -ar.y, ar.y + 1f, 0.3f, 1000f)));

				float f = F(), g = F();
				Rec("Mathf trig/pow/sqrt", Math.Max(Math.Max(Math.Abs(U.Mathf.Sin(f) - R.Mathf.Sin(f)), Math.Abs(U.Mathf.Cos(f) - R.Mathf.Cos(f))), Math.Max(Math.Abs(U.Mathf.Atan2(f, g) - R.Mathf.Atan2(f, g)), Math.Abs(U.Mathf.Sqrt(Math.Abs(f)) - R.Mathf.Sqrt(Math.Abs(f))))));
				Rec("Mathf rounding", Math.Max(Math.Abs(U.Mathf.Round(f) - R.Mathf.Round(f)), Math.Max(U.Mathf.RoundToInt(f * 0.5f) - R.Mathf.RoundToInt(f * 0.5f), Math.Max(U.Mathf.FloorToInt(f) - R.Mathf.FloorToInt(f), U.Mathf.CeilToInt(f) - R.Mathf.CeilToInt(f)))));
				Rec("Mathf Lerp/MoveTowards/InverseLerp/Clamp", Math.Max(Math.Max(Math.Abs(U.Mathf.Lerp(f, g, t) - R.Mathf.Lerp(f, g, t)), Math.Abs(U.Mathf.MoveTowards(f, g, t * 10f) - R.Mathf.MoveTowards(f, g, t * 10f))), Math.Max(Math.Abs(U.Mathf.InverseLerp(f, g, (f + g) * t) - R.Mathf.InverseLerp(f, g, (f + g) * t)), Math.Abs(U.Mathf.Clamp(f, -20f, 30f) - R.Mathf.Clamp(f, -20f, 30f)))));
			}
			// AnimationCurve: random keys (2..8, random tangents, some stepped), all wrap modes, times inside and outside
			var wraps = new[] { U.WrapMode.ClampForever, U.WrapMode.Loop, U.WrapMode.PingPong, U.WrapMode.Once };
			for (int c = 0; c < 2000; c++)
			{
				int nk = 2 + s_Rng.Next(7); float time = F(2f);
				var uk = new U.Keyframe[nk]; var rk = new R.Keyframe[nk];
				for (int k = 0; k < nk; k++)
				{
					time += 0.05f + (float)s_Rng.NextDouble() * 2f;
					float v = F(10f), ti = F(5f), to = s_Rng.Next(12) == 0 ? float.PositiveInfinity : F(5f);
					uk[k] = new U.Keyframe(time, v, ti, to); rk[k] = new R.Keyframe(time, v, ti, to);
				}
				var w = wraps[s_Rng.Next(wraps.Length)]; var w2 = wraps[s_Rng.Next(wraps.Length)];
				var uc = new U.AnimationCurve(uk) { preWrapMode = w, postWrapMode = w2 }; var rc = new R.AnimationCurve(rk) { preWrapMode = w, postWrapMode = w2 };
				float lo = uk[0].time - 5f, span = uk[nk - 1].time - uk[0].time + 10f;
				for (int k = 0; k < 40; k++)
				{
					float t = lo + (float)s_Rng.NextDouble() * span;
					Rec("AnimationCurve.Evaluate (relative to value range)", Math.Abs(uc.Evaluate(t) - rc.Evaluate(t)) / 10f);
				}
			}
			bool all = true;
			foreach (var (op, d) in s_Max)
			{
				bool ok = d <= Tol; all &= ok;
				report(ok, "math " + op, $"max diff {d:G3} over {N} random cases (tolerance {Tol:G2})");
			}
			report(all, "math", all ? "every native (Godot) operation matches the Unity reference" : "differences above tolerance (see the FAIL lines)");
		}
	}
}
