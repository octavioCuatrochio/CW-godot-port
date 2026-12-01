using System;
using System.Collections.Generic;
using System.Linq;
using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.Port
{
	/// REWRITE 3.5b: Unity 4 legacy Animation blending in Godot types, written to the Transform nodes. Godot's AnimationMixer
	/// blends differently (slerped deltas from each track's initial value, no per-layer leftover weight), so the blend rule is
	/// Unity's, computed with Godot math; clips are sampled from their Godot Animation tracks (3.5a). Unity's own formulas are
	/// kept where Godot's differ: Vector4.normalized (zero below 1e-5), Quaternion.Inverse (conjugate / |q|², any length), and
	/// Slerp on non-unit input (CW.Port.Quaternion.SlerpUnclamped). `--cw-selftest` "animation blend" compares every live
	/// Animation against the frozen pre-3.5b implementation (AnimationRef).
	internal static class AnimationBlend
	{
		internal struct Pose { public G.Vector3 pos, scl; public G.Quaternion rot; public bool hasPos, hasRot, hasScl; }
		sealed class Acc { public G.Vector3 pos, scl; public G.Vector4 rot; public float wp, wr, ws; public G.Quaternion firstRot; public bool hasRot; }

		static G.Vector4 Normalized4(G.Vector4 v) { float m = (float)Math.Sqrt(v.Dot(v)); return m > Vector4.kEpsilon ? v / m : G.Vector4.Zero; }
		static G.Quaternion Q(G.Vector4 v) => new(v.X, v.Y, v.Z, v.W);
		static G.Vector4 V4(Vector4 v) => new(v.x, v.y, v.z, v.w);
		static G.Vector3 V3(G.Vector4 v) => new(v.X, v.Y, v.Z);
		static G.Quaternion UnityInverse(G.Quaternion q) { float n = q.Dot(q); if (n <= 0) return G.Quaternion.Identity; float inv = 1f / n; return new G.Quaternion(-q.X * inv, -q.Y * inv, -q.Z * inv, q.W * inv); }
		static G.Quaternion Slerp(G.Quaternion a, G.Quaternion b, float t)
		{
			t = Mathf.Clamp01(t);
			if (a.IsNormalized() && b.IsNormalized()) return a.Slerp(b, t);
			return GM.Q(Quaternion.SlerpUnclamped(GM.U(a), GM.U(b), t));
		}

		/// the pose the Animation's active states give, from the current local poses (`cur`); only the channels a clip drives.
		/// perf: same iteration orders and float operations as the LINQ version it replaces (layers high to low, states in
		/// m_States order, curves in clip order, channels in first-touched order), on collections reused between calls.
		/// The returned dictionary is reused by the next call.
		sealed class LayerEntry { public (Transform, int) key; public float wsum; public readonly List<(AnimationState s, G.Vector4 v)> vals = new(); }
		// perf (lossless): within one Evaluate every key is a distinct live Transform, so reference equality answers exactly
		// what Object.Equals (CompareBaseObjects) does, without its alive checks; enumeration stays insertion-ordered
		sealed class RefCmp : IEqualityComparer<Transform>, IEqualityComparer<(Transform, int)>
		{
			public static readonly RefCmp I = new();
			public bool Equals(Transform a, Transform b) => ReferenceEquals(a, b);
			public int GetHashCode(Transform t) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(t);
			public bool Equals((Transform, int) a, (Transform, int) b) => ReferenceEquals(a.Item1, b.Item1) && a.Item2 == b.Item2;
			public int GetHashCode((Transform, int) k) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(k.Item1) * 4 + k.Item2;
		}
		static readonly Dictionary<Transform, Pose> s_Res = new(RefCmp.I);
		static readonly List<AnimationState> s_Active = new();
		static readonly List<int> s_Layers = new();
		static readonly Dictionary<(Transform, int), LayerEntry> s_LayerIdx = new(RefCmp.I);
		static readonly List<LayerEntry> s_LayerOrder = new(), s_EntryPool = new();
		static readonly Dictionary<(Transform, int), Acc> s_Acc = new(RefCmp.I);
		static readonly List<((Transform, int) key, Acc a)> s_AccOrder = new();
		static readonly List<Acc> s_AccPool = new();
		static readonly Dictionary<(Transform, int), float> s_Consumed = new(RefCmp.I);
		internal static Dictionary<Transform, Pose> Evaluate(Animation an, Func<Transform, Pose> cur)
		{
			var res = s_Res; res.Clear();
			var active = s_Active; active.Clear();
			foreach (var st in an.m_States) if (st.m_Enabled && st.m_Weight > 0f && st.m_Clip != null) active.Add(st);
			if (active.Count == 0) return res;
			Pose Now(Transform t) => res.TryGetValue(t, out var p) ? p : cur(t);
			s_Acc.Clear(); s_AccOrder.Clear(); s_Consumed.Clear();
			int accUsed = 0, entryUsed = 0;
			// layers from highest to lowest; each gets the weight the higher layers left; additive states go on top afterwards
			s_Layers.Clear();
			foreach (var st in active) if (st.blendMode != AnimationBlendMode.Additive && !s_Layers.Contains(st.layer)) s_Layers.Add(st.layer);
			s_Layers.Sort((x, y) => y.CompareTo(x));
			foreach (int layer in s_Layers)
			{
				s_LayerIdx.Clear(); s_LayerOrder.Clear();
				foreach (var s in active)
				{
					if (s.blendMode == AnimationBlendMode.Additive || s.layer != layer) continue;
					float t = an.StateTime(s);
					var curves = s.m_Clip.m_Curves; var trs = an.CurveTransforms(s.m_Clip);
					for (int ci = 0; ci < curves.Count; ci++)
					{
						var tc = curves[ci];
						var tr = trs[ci]; if (!tr) trs[ci] = tr = an.Resolve(tc.path);
						if (tr == null || !an.Mixes(s, tr)) continue;
						var v = V4(s.m_Clip.Sample(tc, t));
						if (tc.kind == 1) v = Normalized4(v);
						var key = (tr, tc.kind);
						if (!s_LayerIdx.TryGetValue(key, out var e))
						{
							if (entryUsed == s_EntryPool.Count) s_EntryPool.Add(new LayerEntry());
							e = s_EntryPool[entryUsed++]; e.key = key; e.wsum = 0f; e.vals.Clear();
							s_LayerIdx[key] = e; s_LayerOrder.Add(e);
						}
						e.vals.Add((s, v)); e.wsum += s.m_Weight;
					}
				}
				foreach (var e in s_LayerOrder)
				{
					float left = 1f - (s_Consumed.TryGetValue(e.key, out var c) ? c : 0f); if (left <= 0f) continue;
					float norm = e.wsum > 1f ? 1f / e.wsum : 1f;
					if (!s_Acc.TryGetValue(e.key, out var a))
					{
						if (accUsed == s_AccPool.Count) s_AccPool.Add(new Acc());
						a = s_AccPool[accUsed++]; a.pos = a.scl = default; a.rot = default; a.wp = a.wr = a.ws = 0f; a.firstRot = default; a.hasRot = false;
						s_Acc[e.key] = a; s_AccOrder.Add((e.key, a));
					}
					float used = 0f;
					foreach (var (s, v) in e.vals)
					{
						float w = s.m_Weight * norm * left; used += w;
						if (e.key.Item2 == 0) { a.pos += V3(v) * w; a.wp += w; }
						else if (e.key.Item2 == 2) { a.scl += V3(v) * w; a.ws += w; }
						else
						{
							var q = Q(v); var vv = v;
							if (!a.hasRot) { a.firstRot = q; a.hasRot = true; } else if (a.firstRot.Dot(q) < 0f) vv = -v;
							a.rot += vv * w; a.wr += w;
						}
					}
					s_Consumed[e.key] = (s_Consumed.TryGetValue(e.key, out var c2) ? c2 : 0f) + used;
				}
			}
			foreach (var (key, a) in s_AccOrder)
			{
				var tr = key.Item1; var p = Now(tr);
				switch (key.Item2)
				{
					case 0: p.pos = a.wp >= 1f - 1e-5f ? a.pos : a.pos + p.pos * (1f - a.wp); p.hasPos = true; break;
					case 2: p.scl = a.ws >= 1f - 1e-5f ? a.scl : a.scl + p.scl * (1f - a.ws); p.hasScl = true; break;
					case 1:
					{
						var r = a.rot;
						if (a.wr < 1f - 1e-5f) { var cv = new G.Vector4(p.rot.X, p.rot.Y, p.rot.Z, p.rot.W); if (cv.Dot(r) < 0) cv = -cv; r += cv * (1f - a.wr); }
						p.rot = Transform.UnitRotation(Q(Normalized4(r))); p.hasRot = true; break;
					}
				}
				res[tr] = p;
			}
			// additive: value(t) - value(0) of the state, on top of the blended result
			foreach (var s in active)
			{
				if (s.blendMode != AnimationBlendMode.Additive) continue;
				float t = an.StateTime(s);
				foreach (var tc in s.m_Clip.m_Curves)
				{
					var tr = an.Resolve(tc.path); if (tr == null || !an.Mixes(s, tr)) continue;
					var v0 = V4(s.m_Clip.Sample(tc, 0f)); var v = V4(s.m_Clip.Sample(tc, t));
					var p = Now(tr);
					if (tc.kind == 0) { p.pos += (V3(v) - V3(v0)) * s.m_Weight; p.hasPos = true; }
					else if (tc.kind == 2) { p.scl += (V3(v) - V3(v0)) * s.m_Weight; p.hasScl = true; }
					else
					{
						var d = Q(v) * UnityInverse(Q(v0));
						if (d.W < 0f) d = -d;   // Dot(d, identity) = d.w
						p.rot = Transform.UnitRotation(p.rot * Slerp(G.Quaternion.Identity, d, s.m_Weight)); p.hasRot = true;
					}
					res[tr] = p;
				}
			}
			return res;
		}

		// ---- `--cw-selftest` "animation blend": every Apply of the next frames also runs the frozen reference on the same input
		static int s_CompareFrames, s_LastFrame = -1, s_Calls, s_Channels;
		static float s_MaxPos, s_MaxRot, s_MaxScl; static string s_Worst = "";
		internal static void BeginCompare(int frames) { s_CompareFrames = frames; s_LastFrame = CW.Port.GameTime.frameCount; }
		static void Compare(Animation an, Dictionary<Transform, Pose> res)
		{
			var refRes = AnimationRef.Evaluate(an, t => { var c = Current(t); return (Transform.FromGodot(c.pos), Transform.FromGodot(c.rot), Transform.FromGodot(c.scl)); });
			s_Calls++;
			foreach (var (t, p) in res)
			{
				if (!refRes.TryGetValue(t, out var r)) { s_MaxPos = float.PositiveInfinity; s_Worst = "missing in reference: " + t.name; continue; }
				void Max(ref float m, float d, string what) { if (d > m) { m = d; s_Worst = $"{an.gameObject.name}/{t.name} {what}"; } }
				if (p.hasPos) { s_Channels++; Max(ref s_MaxPos, (p.pos - Transform.ToGodot(r.pos)).Length(), "pos"); }
				if (p.hasScl) { s_Channels++; Max(ref s_MaxScl, (p.scl - Transform.ToGodot(r.scl)).Length(), "scale"); }
				if (p.hasRot) { s_Channels++; var q = Transform.ToGodot(r.rot); Max(ref s_MaxRot, Math.Min((p.rot - q).Length(), (p.rot + q).Length()), "rot"); }
			}
			if (refRes.Count != res.Count) { s_MaxPos = float.PositiveInfinity; s_Worst = $"{an.gameObject.name}: {res.Count} vs {refRes.Count} transforms"; }
			if (CW.Port.GameTime.frameCount != s_LastFrame) { s_LastFrame = CW.Port.GameTime.frameCount; if (--s_CompareFrames == 0) Report(); }
		}
		static void Report()
		{
			bool ok = s_Calls > 0 && s_MaxPos <= 1e-5f && s_MaxRot <= 1e-5f && s_MaxScl <= 1e-5f;
			G.GD.Print($"[selftest] {(ok ? "PASS" : "FAIL")} animation blend: {s_Calls} Animation updates, {s_Channels} channels vs the frozen Unity-API blend; max |d| pos {s_MaxPos:G3} rot {s_MaxRot:G3} scale {s_MaxScl:G3} (worst {s_Worst})");
		}

		internal static Pose Current(Transform t) => new() { pos = t.g_LocalPosition, rot = t.g_LocalRotation, scl = t.g_LocalScale };

		/// blend and write the result to the Transforms (their nodes follow at once, 3.6b)
		internal static void Apply(Animation an)
		{
			var res = Evaluate(an, Current);
			if (s_CompareFrames > 0) Compare(an, res);
			foreach (var (t, p) in res)
				t.SetGodotLocal(p.hasPos ? p.pos : null, p.hasRot ? p.rot : null, p.hasScl ? p.scl : null);
		}
	}

	/// REWRITE 3.5b: an Animation component's clock as a Godot node under its GameObject's node. It runs where Unity 4 ran
	/// the Animation update (after Update, invokes and coroutines, before particles and LateUpdate: priority 550 between
	/// FramePhase "Mid" 500 and "Particles" 600) with Unity's CW.Port.GameTime.deltaTime, so state times, fades, wrap and events keep
	/// Unity's timing.
	internal sealed partial class AnimationHost : G.Node
	{
		internal const int Priority = 550;
		Animation m_Anim;
		internal static void Attach(Animation an)
		{
			if (an.m_Host != null) return;
			var node = an.gameObject.transform.m_Node;
			if (node == null || !G.GodotObject.IsInstanceValid(node)) return;
			var h = new AnimationHost { m_Anim = an, Name = "Animation", ProcessPriority = Priority };
			h.SetMeta(SN.Of("cw_host"), true);
			an.m_Host = h;
			node.AddChild(h);
		}
		internal static void Detach(Animation an) { if (an.m_Host != null && G.GodotObject.IsInstanceValid(an.m_Host)) an.m_Host.QueueFree(); an.m_Host = null; }
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		public override void _Process(double delta)
		{
			if (!UnityRuntime.FrameRunning || m_Anim == null) return;
			try { m_Anim.HostTick(CW.Port.GameTime.deltaTime); }
			catch (Exception ex) { CW.Port.Log.Exception(ex); }
		}
	}
}
