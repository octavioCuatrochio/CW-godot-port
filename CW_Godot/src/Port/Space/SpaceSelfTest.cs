using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using U = CW.Port;
using R = CW.MathRef;

namespace CW.Port
{
	/// `--cw-selftest` case "space" (REWRITE 4.1b-2): every API the game uses across the mirror must equal the frozen
	/// Unity reference (Port/Math/MathRef.cs) mapped into Godot space by S = diag(-1,1,1). Random Unity-space inputs
	/// (vectors, unit quaternions, Unity Euler angles in [0,360)), 2000 cases; rotations are compared as rotations
	/// (1 - |dot| of the normalised quaternions), Euler angles through the rotation they produce.
	internal static class SpaceSelfTest
	{
		const int N = 2000;
		const float Tol = 2e-4f;

		static readonly System.Random s_Rng = new(20241128);
		static float F(float a = 1f) => (float)(s_Rng.NextDouble() * 2 - 1) * a;
		static float Deg() => (float)s_Rng.NextDouble() * 360f;   // Unity eulerAngles are in [0, 360)

		static (U.Vector3 u, R.Vector3 r) V3(float a = 100f) { float x = F(a), y = F(a), z = F(a); return (new U.Vector3(x, y, z), new R.Vector3(x, y, z)); }
		static (U.Vector3 u, R.Vector3 r) Unit3()
		{
			float x = F(1), y = F(1), z = F(1), m = MathF.Sqrt(x * x + y * y + z * z);
			x /= m; y /= m; z /= m;
			return (new U.Vector3(x, y, z), new R.Vector3(x, y, z));
		}
		static (U.Quaternion u, R.Quaternion r) Q()
		{
			float x = F(1), y = F(1), z = F(1), w = F(1), m = MathF.Sqrt(x * x + y * y + z * z + w * w);
			x /= m; y /= m; z /= m; w /= m;
			return (new U.Quaternion(x, y, z, w), new R.Quaternion(x, y, z, w));
		}

		static R.Vector3 RV(U.Vector3 v) => new(v.x, v.y, v.z);
		static U.Vector3 PU(R.Vector3 v) => new(v.x, v.y, v.z);
		static R.Quaternion UR(U.Quaternion q) => new(q.x, q.y, q.z, q.w);
		static U.Quaternion RU(R.Quaternion q) => new(q.x, q.y, q.z, q.w);

		static float D(U.Vector3 a, R.Vector3 b) => Math.Max(Math.Abs(a.x - b.x), Math.Max(Math.Abs(a.y - b.y), Math.Abs(a.z - b.z)));
		static float D(U.Vector3 a, U.Vector3 b) => D(a, RV(b));
		static float DR(U.Quaternion a, U.Quaternion b) => DR(a, UR(b));
		/// rotation difference: 1 - |dot| of the normalised quaternions (0 = same rotation)
		static float DR(U.Quaternion a, R.Quaternion b)
		{
			float na = MathF.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z + a.w * a.w), nb = MathF.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z + b.w * b.w);
			return 1f - Math.Abs((a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w) / (na * nb));
		}

		internal static void Run(Action<bool, string, string> report)
		{
			var max = new Dictionary<string, float>();
			void Rec(string k, float d) { if (float.IsNaN(d)) d = float.PositiveInfinity; max[k] = Math.Max(max.TryGetValue(k, out var m) ? m : 0f, d); }
			var go = new U.GameObject("selftest_space");
			try
			{
				var t = go.transform;
				for (int n = 0; n < N; n++)
				{
					// Euler: Unity angles -> shim (Godot space) == the reference rotation in Godot space
					var e = new U.Vector3(Deg(), Deg(), Deg());
					Rec("Quaternion.Euler", DR(U.Quaternion.Euler(e), UnitySpace.Rotation(RU(R.Quaternion.Euler(RV(e))))));

					// eulerAngles: shim angles of the mirrored rotation reproduce the reference rotation
					var (qu, qur) = Q();
					var qg = UnitySpace.Rotation(qu);
					var eul = qg.eulerAngles;   // the shim reads Unity angles off the Godot-space rotation
					Rec("Quaternion.eulerAngles", DR(RU(R.Quaternion.Euler(RV(eul))), qur));

					// Cross: the shim's Unity result for mirrored inputs is the mirror of Unity's result
					var (a, ar) = V3(10f); var (b, br) = V3(10f);
					Rec("Vector3.Cross", D(U.Vector3.Cross(UnitySpace.Point(a), UnitySpace.Point(b)), UnitySpace.Point(PU(R.Vector3.Cross(ar, br)))));

					// AngleAxis (angle keeps its sign, the axis is mirrored); ToAngleAxis must give the rotation back
					var (ax, axr) = Unit3(); float ang = F(180f);
					var qa = U.Quaternion.AngleAxis(ang, UnitySpace.Point(ax));
					Rec("Quaternion.AngleAxis", DR(qa, UnitySpace.Rotation(RU(R.Quaternion.AngleAxis(ang, axr)))));
					qa.ToAngleAxis(out float ang2, out U.Vector3 ax2);
					Rec("Quaternion.ToAngleAxis", DR(U.Quaternion.AngleAxis(ang2, ax2), UR(qa)));

					// LookRotation with a non-degenerate up: mirror of Unity's basis
					var (fu, fr) = Unit3();
					var upr = R.Vector3.Cross(fr, Math.Abs(fr.y) < 0.9f ? R.Vector3.up : R.Vector3.right).normalized;
					Rec("Quaternion.LookRotation", DR(U.Quaternion.LookRotation(UnitySpace.Point(fu), UnitySpace.Point(PU(upr))),
						UnitySpace.Rotation(RU(R.Quaternion.LookRotation(fr, upr)))));

					// the Transform's Unity-space basis vectors
					var (qb, qbr) = Q();
					t.rotation = UnitySpace.Rotation(qb);
					Rec("Transform.right", D(t.right, UnitySpace.Point(PU(qbr * R.Vector3.right))));
					Rec("Transform.up", D(t.up, UnitySpace.Point(PU(qbr * R.Vector3.up))));
					Rec("Transform.forward", D(t.forward, UnitySpace.Point(PU(qbr * R.Vector3.forward))));

					// Rotate (Self): rotation * Euler(e)
					var (qr, qrr) = Q();
					t.rotation = UnitySpace.Rotation(qr);
					var e2 = new U.Vector3(Deg(), Deg(), Deg());
					t.Rotate(e2);
					Rec("Transform.Rotate", DR(t.rotation, UnitySpace.Rotation(RU(qrr * R.Quaternion.Euler(RV(e2))))));

					// RotateAround: position rotates about the pivot, rotation by AngleAxis on the left
					var (pivot, pivotr) = V3(10f); var (pos, posr) = V3(10f);
					var (axb, axbr) = Unit3(); float ang3 = F(180f);
					var (qra, qrar) = Q();
					t.position = UnitySpace.Point(pos); t.rotation = UnitySpace.Rotation(qra);
					var qrot = R.Quaternion.AngleAxis(ang3, axbr);
					t.RotateAround(UnitySpace.Point(pivot), UnitySpace.Point(axb), ang3);
					Rec("Transform.RotateAround position", D(t.position, UnitySpace.Point(PU(pivotr + qrot * (posr - pivotr)))));
					Rec("Transform.RotateAround rotation", DR(t.rotation, UnitySpace.Rotation(RU(qrot * qrar))));
				}
			}
			finally { U.Object.DestroyImmediate(go); }

			bool all = true;
			foreach (var (k, d) in max) { bool ok = d <= Tol; all &= ok; report(ok, "space " + k, $"max diff {d:G3} over {N} random Unity-space cases"); }
			report(all, "space", all ? "mirror-convention APIs match the Unity reference" : "differences above tolerance");
		}
	}
}
