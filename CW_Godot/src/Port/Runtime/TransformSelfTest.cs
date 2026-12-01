using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using U = CW.Port;
using R = CW.MathRef;

namespace CW.Port
{
	/// `--cw-selftest` case "transform" (REWRITE 3.6/4.1b): the Transform stores Godot-space values and Godot computes the
	/// hierarchy; its Unity-space API must give what Unity's matrix chain gives. Random 3-level hierarchies (random local
	/// TRS: unit rotations, positive scales), every world query against the frozen Unity reference (MathRef TRS chain),
	/// then the world setters and SetParent(worldPositionStays) read back.
	internal static class TransformSelfTest
	{
		static readonly System.Random s_Rng = new(99);
		static float F(float a) => (float)(s_Rng.NextDouble() * 2 - 1) * a;
		static U.Quaternion Rot() { float x = F(1), y = F(1), z = F(1), w = F(1), m = MathF.Sqrt(x * x + y * y + z * z + w * w); return new U.Quaternion(x / m, y / m, z / m, w / m); }
		static R.Vector3 RV(U.Vector3 v) => new(v.x, v.y, v.z);
		static R.Quaternion RQ(U.Quaternion q) => new(q.x, q.y, q.z, q.w);
		static float D(U.Vector3 a, R.Vector3 b) => Math.Max(Math.Abs(a.x - b.x), Math.Max(Math.Abs(a.y - b.y), Math.Abs(a.z - b.z)));
		static float DR(U.Quaternion a, R.Quaternion b) => 1f - Math.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
		static float DM(U.Matrix4x4 a, R.Matrix4x4 b) { float d = 0; for (int i = 0; i < 16; i++) d = Math.Max(d, Math.Abs(a[i] - b[i])); return d; }

		internal static void Run(Action<bool, string, string> report)
		{
			var max = new Dictionary<string, float>();
			void Rec(string k, float d) { if (float.IsNaN(d)) d = float.PositiveInfinity; max[k] = Math.Max(max.TryGetValue(k, out var m) ? m : 0f, d); }
			var made = new List<U.GameObject>();
			for (int n = 0; n < 300; n++)
			{
				var t = new U.Transform[3]; var lp = new U.Vector3[3]; var lr = new U.Quaternion[3]; var ls = new U.Vector3[3];
				for (int i = 0; i < 3; i++)
				{
					var go = new U.GameObject("selftest_tf"); made.Add(go); t[i] = go.transform;
					if (i > 0) t[i].parent = t[i - 1];
					lp[i] = new U.Vector3(F(10), F(10), F(10)); lr[i] = Rot(); ls[i] = new U.Vector3(0.3f + (float)s_Rng.NextDouble() * 2, 0.3f + (float)s_Rng.NextDouble() * 2, 0.3f + (float)s_Rng.NextDouble() * 2);
					t[i].localPosition = lp[i]; t[i].localRotation = lr[i]; t[i].localScale = ls[i];
				}
				// Unity reference: world = TRS0 * TRS1 * TRS2, rotation = r0 * r1 * r2
				var m = R.Matrix4x4.TRS(RV(lp[0]), RQ(lr[0]), RV(ls[0])) * R.Matrix4x4.TRS(RV(lp[1]), RQ(lr[1]), RV(ls[1])) * R.Matrix4x4.TRS(RV(lp[2]), RQ(lr[2]), RV(ls[2]));
				var rq = RQ(lr[0]) * RQ(lr[1]) * RQ(lr[2]);
				var leaf = t[2];
				Rec("localToWorldMatrix", DM(leaf.localToWorldMatrix, m) / 100f);
				Rec("position", D(leaf.position, m.MultiplyPoint3x4(R.Vector3.zero)) / 100f);
				Rec("rotation", DR(leaf.rotation, rq));
				var p = new U.Vector3(F(5), F(5), F(5));
				Rec("TransformPoint", D(leaf.TransformPoint(p), m.MultiplyPoint3x4(RV(p))) / 100f);
				Rec("InverseTransformPoint", D(leaf.InverseTransformPoint(p), m.inverse.MultiplyPoint3x4(RV(p))) / 100f);
				Rec("TransformDirection", D(leaf.TransformDirection(p), rq * RV(p)) / 10f);
				Rec("InverseTransformDirection", D(leaf.InverseTransformDirection(p), R.Quaternion.Inverse(rq) * RV(p)) / 10f);
				Rec("TransformVector", D(leaf.TransformVector(p), m.MultiplyVector(RV(p))) / 100f);
				// Unity GetWorldScaleLossy: diagonal of inverse(world rotation) * world rotation-and-scale
				var iq = R.Quaternion.Inverse(rq);
				Rec("lossyScale", D(leaf.lossyScale, new R.Vector3((iq * m.MultiplyVector(new R.Vector3(1, 0, 0))).x, (iq * m.MultiplyVector(new R.Vector3(0, 1, 0))).y, (iq * m.MultiplyVector(new R.Vector3(0, 0, 1))).z)));
				// world setters read back
				var wp = new U.Vector3(F(20), F(20), F(20)); var wr = Rot();
				leaf.position = wp; leaf.rotation = wr;
				Rec("position set/get", D(leaf.position, RV(wp)) / 100f);
				Rec("rotation set/get", DR(leaf.rotation, RQ(wr)));
				// reparent keeping the world pose
				var before = leaf.position; var beforeR = leaf.rotation;
				leaf.SetParent(t[0], true);
				Rec("SetParent(worldPositionStays) position", D(leaf.position, RV(before)) / 100f);
				Rec("SetParent(worldPositionStays) rotation", DR(leaf.rotation, RQ(beforeR)));
			}
			foreach (var go in made) U.Object.DestroyImmediate(go);
			bool all = true;
			foreach (var (k, d) in max) { bool ok = d <= 2e-4f; all &= ok; report(ok, "transform " + k, $"max diff {d:G3} over 300 random 3-level hierarchies"); }
			report(all, "transform", all ? "Godot-space Transform matches Unity's matrix chain" : "differences above tolerance");
		}
	}
}
