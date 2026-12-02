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

		internal static G.Vector4 Normalized4(G.Vector4 v) { float m = (float)Math.Sqrt(v.Dot(v)); return m > Vector4.kEpsilon ? v / m : G.Vector4.Zero; }
		static G.Quaternion Q(G.Vector4 v) => new(v.X, v.Y, v.Z, v.W);
		static G.Vector4 V4(Vector4 v) => new(v.x, v.y, v.z, v.w);
		static G.Vector3 V3(G.Vector4 v) => new(v.X, v.Y, v.Z);
		internal static G.Quaternion UnityInverse(G.Quaternion q) { float n = q.Dot(q); if (n <= 0) return G.Quaternion.Identity; float inv = 1f / n; return new G.Quaternion(-q.X * inv, -q.Y * inv, -q.Z * inv, q.W * inv); }
		internal static G.Quaternion Slerp(G.Quaternion a, G.Quaternion b, float t)
		{
			t = Mathf.Clamp01(t);
			if (a.IsNormalized() && b.IsNormalized()) return a.Slerp(b, t);
			return GM.Q(Quaternion.SlerpUnclamped(GM.U(a), GM.U(b), t));
		}

		/// REFERENCE (REWRITE.md "Animation rig"): the dictionary implementation the AnimationRig replaced, kept to check it
		/// (`CW_JOBS_VERIFY=1`: every rig pose against this one, bit for bit).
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
		internal sealed class RefCmpT : IEqualityComparer<Transform>
		{
			public static readonly RefCmpT I = new();
			public bool Equals(Transform a, Transform b) => ReferenceEquals(a, b);
			public int GetHashCode(Transform t) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(t);
		}
		/// REWRITE.md: Evaluate's scratch collections, one set per thread (Evaluate runs on the job threads)
		sealed class Ctx
		{
			public readonly Dictionary<Transform, Pose> s_Res = new(RefCmp.I);
			public readonly List<AnimationState> s_Active = new();
			public readonly List<int> s_Layers = new();
			public readonly Dictionary<(Transform, int), LayerEntry> s_LayerIdx = new(RefCmp.I);
			public readonly List<LayerEntry> s_LayerOrder = new(), s_EntryPool = new();
			public readonly Dictionary<(Transform, int), Acc> s_Acc = new(RefCmp.I);
			public readonly List<((Transform, int) key, Acc a)> s_AccOrder = new();
			public readonly List<Acc> s_AccPool = new();
			public readonly Dictionary<(Transform, int), float> s_Consumed = new(RefCmp.I);
		}
		[ThreadStatic] static Ctx t_Ctx;
		internal static Dictionary<Transform, Pose> Evaluate(Animation an, Func<Transform, Pose> cur)
		{
			var x = t_Ctx ??= new Ctx();
			var s_Res = x.s_Res; var s_Active = x.s_Active; var s_Layers = x.s_Layers; var s_LayerIdx = x.s_LayerIdx;
			var s_LayerOrder = x.s_LayerOrder; var s_EntryPool = x.s_EntryPool; var s_Acc = x.s_Acc; var s_AccOrder = x.s_AccOrder;
			var s_AccPool = x.s_AccPool; var s_Consumed = x.s_Consumed;
			bool job = Jobs.InJob;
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
						var tr = trs[ci]; if (!tr) { if (job) continue; trs[ci] = tr = an.Resolve(tc.path); }   // job: resolved by AnimationBatch.Defer
						if (tr == null || !an.Mixes(s, tr)) continue;
						var v = V4(s.SampleAt(ci, tc, t));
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
				var curvesA = s.m_Clip.m_Curves; var trsA = an.CurveTransforms(s.m_Clip);
				for (int ci = 0; ci < curvesA.Count; ci++)
				{
					var tc = curvesA[ci];
					// REWRITE.md: the per-clip resolved Transforms (same answer as Resolve: a live cached entry, else a new Find)
					var tr = trsA[ci]; if (!tr) { if (job) continue; trsA[ci] = tr = an.Resolve(tc.path); }
					if (tr == null || !an.Mixes(s, tr)) continue;
					var v0 = V4(s.SampleAt0(ci, tc)); var v = V4(s.SampleAt(ci, tc, t));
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
			// REWRITE.md "Baked clips": the rig samples baked clips (each curve within 1 % of its range, floor 0.01), the frozen
			// blend the exact curves: within 1 mm / 1e-3 quaternion units (about 0.1 degree) per channel
			bool ok = s_Calls > 0 && s_MaxPos <= 1e-3f && s_MaxRot <= 1e-3f && s_MaxScl <= 1e-3f;
			G.GD.Print($"[selftest] {(ok ? "PASS" : "FAIL")} animation blend: {s_Calls} Animation updates, {s_Channels} channels vs the frozen Unity-API blend; max |d| pos {s_MaxPos:G3} rot {s_MaxRot:G3} scale {s_MaxScl:G3} (worst {s_Worst})");
		}

		internal static Pose Current(Transform t) => new() { pos = t.g_LocalPosition, rot = t.g_LocalRotation, scl = t.g_LocalScale };
		internal static readonly Func<Transform, Pose> CurrentFn = Current;
		internal static bool Comparing => s_CompareFrames > 0;

		/// blend (the Animation's rig) and write the result to the Transforms (their nodes follow at once, 3.6b)
		internal static void Apply(Animation an)
		{
			var rig = an.Rig;
			rig.Prepare(null);
			rig.Evaluate();
			if (AnimationBatch.Verify) AnimationBatch.VerifyRig(an);
			Write(an);
		}
		/// REWRITE.md: the write-back of the rig's last evaluation (the self-test compares it with the frozen blend first)
		internal static void Write(Animation an)
		{
			var rig = an.Rig;
			if (s_CompareFrames > 0) Compare(an, rig.ToDictionary());
			rig.Write();
		}
	}

	/// REWRITE 3.5b: an Animation component's clock as a Godot node under its GameObject's node. It runs where Unity 4 ran
	/// the Animation update (after Update, invokes and coroutines, before particles and LateUpdate: priority 550 between
	/// FramePhase "Mid" 500 and "Particles" 600) with Unity's CW.Port.GameTime.deltaTime, so state times, fades, wrap and events keep
	/// Unity's timing.
	internal static class AnimationHost
	{
		internal const int Priority = 550;
		internal static void Attach(Animation an)
		{
			if (an.m_Host != null) return;
			var node = an.gameObject.transform.m_Node;
			if (node == null || !G.GodotObject.IsInstanceValid(node)) return;
			// the former AnimationHost._Process (REWRITE.md: run by the HostScheduler's animation phase)
			void Run()
			{
				try { an.HostTick(CW.Port.GameTime.deltaTime); }
				catch (Exception ex) { CW.Port.Log.Exception(ex); }
			}
			var h = HostScheduler.Make(HostScheduler.Anim, "Animation", Run);
			an.m_Host = h;
			node.AddChild(h);
		}
		internal static void Detach(Animation an) { if (an.m_Host != null) HostScheduler.Release(an.m_Host); an.m_Host = null; }
	}
}

namespace CW.Port
{
	/// REWRITE.md (4 cores): the frame's Animation poses, evaluated together on the job threads.
	///
	/// Unity updated each Animation in turn: advance its states (events fire), then blend and write its pose. The AnimationHost
	/// nodes still advance the states in that order; the blend+write is deferred here. Flush evaluates every deferred pose in
	/// parallel (AnimationBlend.Evaluate is a pure function of the state times and the local poses of the Transforms the
	/// Animation drives) and writes them back in the deferral order, so the result is the serial one bit for bit, as long as
	/// nothing reads a deferred pose before its write. Every such reader flushes first:
	///   - game code: animation events (Animation.FireEvents), Animation.Sample, everything after priority 550 (CatchUp,
	///     FrameParticles);
	///   - a later Animation driving a Transform an earlier deferred one drives (overlap check in Defer);
	///   - a later Animation whose renderer-culling test reads node poses a deferred one moves (FlushIfMoves);
	///   - a `Once` state's final sample (Animation.Tick applies it at once).
	/// Clips whose curves need Godot's Curve (stepped / looping keys) and the bezier self-check are evaluated on the main
	/// thread during the flush, still in order.
	internal static class AnimationBatch
	{
		sealed class Item
		{
			public Animation an;
			public bool main;   // evaluate on the main thread
			public int cost;    // curves of its active states (scheduling only)
		}
		static readonly List<Item> s_Items = new(), s_Pool = new();
		// REWRITE.md "Animation rig": the Transforms a deferred pose drives carry this batch's number (Transform.m_AnimDriven)
		// instead of sitting in a set; a flush starts a new batch
		static int s_Batch = 1;
		static readonly List<Transform> s_Scratch = new();
		static int s_Curves;
		static readonly Action<int> s_Eval = EvalItem;
		// REWRITE.md: the parallel flush hands out the heaviest poses first, one at a time (longest-processing-time first),
		// so no thread is left with a chunk of heavy poses while the others idle. Only which thread evaluates a pose changes;
		// each pose is still a pure function of its inputs and the write-back stays in deferral order.
		static int[] s_Order = Array.Empty<int>();
		static readonly Comparison<int> s_ByCost = (a, b) => { int c = s_Items[b].cost.CompareTo(s_Items[a].cost); return c != 0 ? c : a.CompareTo(b); };
		static readonly IComparer<int> s_ByCostCmp = Comparer<int>.Create(s_ByCost);
		static readonly Action<int> s_EvalOrdered = k => EvalItem(s_Order[k]);
		internal static long Batches, Poses, Parallel;   // stats (--cw-debug)
		// CW_JOBS_VERIFY=1: every pose evaluated on a job thread is evaluated again here, serially, and compared bit for bit
		// (REWRITE.md "Animation rig": also every rig pose against the reference implementation, AnimationBlend.Evaluate)
		internal static readonly bool Verify = System.Environment.GetEnvironmentVariable("CW_JOBS_VERIFY") == "1";
		internal static long VerifiedChannels, VerifyMismatch;
		/// REWRITE.md "Baked clips": the rig (baked clips) against the reference (exact curves): structure must match (same
		/// Transforms, same channels), values within the bake tolerance; the worst rotation (degrees) and position (metres)
		/// differences are reported on the [cw-jobs] line
		internal static double VerifyMaxDeg, VerifyMaxPos;
		internal static void VerifyRig(Animation an)
		{
			var rig = an.Rig;
			AnimationState.s_BypassCache = true;
			Dictionary<Transform, AnimationBlend.Pose> res;
			try { res = AnimationBlend.Evaluate(an, AnimationBlend.CurrentFn); } finally { AnimationState.s_BypassCache = false; }
			bool bad = res.Count != rig.ResCount;
			int k = 0;
			foreach (var kv in res)
			{
				if (bad) break;
				var t = rig.ResTr[k]; var p = rig.ResPose[k]; k++;
				var q = kv.Value;
				VerifiedChannels++;
				if (!ReferenceEquals(t, kv.Key) || p.hasPos != q.hasPos || p.hasRot != q.hasRot || p.hasScl != q.hasScl) { bad = true; break; }
				if (p.hasRot) { double d = Math.Min(1.0, Math.Abs((double)p.rot.Dot(q.rot))); VerifyMaxDeg = Math.Max(VerifyMaxDeg, 2 * Math.Acos(d) * 180 / Math.PI); }
				if (p.hasPos) VerifyMaxPos = Math.Max(VerifyMaxPos, (p.pos - q.pos).Length());
			}
			if (bad && VerifyMismatch++ < 20) CW.Port.Log.Warning($"[jobs-verify] animation pose structure differs: {an.gameObject.name}");
		}
		static bool Bits(Godot.Vector3 a, Godot.Vector3 b) => BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);
		static bool Bits(Godot.Quaternion a, Godot.Quaternion b) => BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z) && BitConverter.SingleToInt32Bits(a.W) == BitConverter.SingleToInt32Bits(b.W);

		internal static void Defer(Animation an)
		{
			if (Jobs.Workers <= 1) { long a0 = System.Diagnostics.Stopwatch.GetTimestamp(); AnimationBlend.Apply(an); EvalTicks += System.Diagnostics.Stopwatch.GetTimestamp() - a0; return; }   // pre-rewrite path
			long d0 = System.Diagnostics.Stopwatch.GetTimestamp();
			// main-thread preparation: bakes the clips, resolves the Transforms (AnimationRig.Prepare)
			bool main = false;
			s_Scratch.Clear();
			int curves = an.Rig.Prepare(s_Scratch);
			// a Transform an earlier deferred pose drives: that pose first (its write is what this one blends from)
			foreach (var t in s_Scratch) if (t.m_AnimDriven == s_Batch) { Flush(); break; }
			foreach (var t in s_Scratch) t.m_AnimDriven = s_Batch;
			if (s_Pool.Count == 0) s_Pool.Add(new Item());
			var it = s_Pool[^1]; s_Pool.RemoveAt(s_Pool.Count - 1);
			it.an = an; it.main = main; it.cost = curves;
			s_Items.Add(it); s_Curves += curves;
			DeferTicks += System.Diagnostics.Stopwatch.GetTimestamp() - d0;
		}
		internal static string MaxName = "";
		// --cw-debug: which Animations reach the pose step, by object name and culling type, and how many were culled
		static readonly Dictionary<string, (int posed, int culled)> s_Census = new();
		internal static void Census(Animation an, bool culled)
		{
			var k = $"{an.gameObject.name}/{an.cullingType}";
			s_Census.TryGetValue(k, out var v);
			s_Census[k] = culled ? (v.posed, v.culled + 1) : (v.posed + 1, v.culled);
		}
		static string CensusReport(int frames)
		{
			if (s_Census.Count == 0) return "";
			int n = Math.Max(1, frames);
			var top = s_Census.OrderByDescending(kv => kv.Value.posed).Take(12).Select(kv => $"{kv.Key} {(double)kv.Value.posed / n:F1}/{(double)kv.Value.culled / n:F1}").ToList();
			int posed = s_Census.Values.Sum(v => v.posed), culled = s_Census.Values.Sum(v => v.culled);
			s_Census.Clear();
			return $"; per frame posed/culled {(double)posed / n:F1}/{(double)culled / n:F1}: " + string.Join(", ", top);
		}
		static readonly bool ExpSerial = System.Environment.GetEnvironmentVariable("CW_EXP_SERIAL") == "1";
		static int ActiveCount(Animation an) { int n = 0; foreach (var st in an.m_States) if (st.m_Enabled && st.m_Weight > 0f && st.m_Clip != null) n++; return n; }
		internal static long DeferTicks, EvalTicks, WriteTicks, ItemTicks, ItemMax, ItemCount, MainItems;
		internal static string TimeReport(int frames)
		{
			double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1, frames);
			double us = 1e6 / System.Diagnostics.Stopwatch.Frequency;
			var r = $"defer {DeferTicks * f:F2} eval {EvalTicks * f:F2} write {WriteTicks * f:F2}; job items/frame {(double)ItemCount / Math.Max(1, frames):F0} (cpu {ItemTicks * f:F2} ms, max item {ItemMax * us:F0} us), main items/frame {(double)MainItems / Math.Max(1, frames):F1}, max: {MaxName}";
			r += CensusReport(frames);
			DeferTicks = EvalTicks = WriteTicks = ItemTicks = ItemMax = ItemCount = MainItems = 0; return r;
		}

		/// flush when one of these renderers (or a parent) is a Transform a deferred pose drives
		internal static void FlushIfMoves(List<Renderer> renderers)
		{
			if (s_Items.Count == 0) return;
			foreach (var r in renderers)
			{
				if ((object)r == null || r.m_Destroyed) continue;
				for (var t = r.transform; t != null; t = t.m_Parent) if (t.m_AnimDriven == s_Batch) { Flush(); return; }
			}
		}

		static void EvalItem(int i)
		{
			var it = s_Items[i];
			if (it.main) return;
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			Collect(it);
			long d = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
			System.Threading.Interlocked.Add(ref ItemTicks, d);
			long m; while (d > (m = System.Threading.Volatile.Read(ref ItemMax)) && System.Threading.Interlocked.CompareExchange(ref ItemMax, d, m) != m) { }
			if (d >= ItemMax) MaxName = $"{it.an.gameObject.name} states {it.an.m_States.Count} active {ActiveCount(it.an)} transforms {it.an.Rig.ResCount}";
			System.Threading.Interlocked.Increment(ref ItemCount);
		}
		static void Collect(Item it) => it.an.Rig.Evaluate();

		internal static void Flush()
		{
			int n = s_Items.Count;
			if (n == 0) return;
			Batches++; Poses += n;
			long e0 = System.Diagnostics.Stopwatch.GetTimestamp();
			// small batches stay on the main thread (waking the workers costs more than a couple of light poses)
			if (n >= 2 && s_Curves >= 96 && !ExpSerial)
			{
				Parallel += n;
				if (s_Order.Length < n) s_Order = new int[Math.Max(n, s_Order.Length * 2)];
				for (int i = 0; i < n; i++) s_Order[i] = i;
				Array.Sort(s_Order, 0, n, s_ByCostCmp);
				Jobs.Run(n, s_EvalOrdered, chunk: 1);
			}
			else { bool was = Jobs.InJob; Jobs.InJob = true; try { for (int i = 0; i < n; i++) EvalItem(i); } finally { Jobs.InJob = was; } }
			long w0 = System.Diagnostics.Stopwatch.GetTimestamp(); EvalTicks += w0 - e0;
			for (int i = 0; i < n; i++)
			{
				var it = s_Items[i];
				try
				{
					if (it.main) { MainItems++; Collect(it); }   // Godot Curve / bezier self-check: main thread, in order
					if (Verify) VerifyRig(it.an);
					AnimationBlend.Write(it.an);
				}
				catch (Exception ex) { CW.Port.Log.Exception(ex); }
				it.an = null; s_Pool.Add(it);
			}
			s_Items.Clear(); s_Batch++; s_Curves = 0;
			WriteTicks += System.Diagnostics.Stopwatch.GetTimestamp() - w0;
		}
	}
}
