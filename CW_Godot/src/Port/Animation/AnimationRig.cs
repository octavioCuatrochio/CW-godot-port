using System;
using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// REWRITE.md "Animation rig" (user request: a 1:1 rewrite of the animation pose pipeline, data-oriented C#).
	///
	/// One per Animation component: the Transforms it drives get a number (a target) once, and every (target, kind) a
	/// channel = target * 3 + kind (0 position, 1 rotation, 2 scale). Each AnimationState keeps a binding of its clip's
	/// curves to channels (and its mixing-transform answers), so a pose evaluation is array work: no dictionary per curve,
	/// no hierarchy walk per curve, no per-call collections.
	///
	/// Evaluate is Unity 4's legacy blend as AnimationBlend.Evaluate (the reference) computes it, the same float operations
	/// in the same order, on the clips' baked samples (ClipBake: within 1 % of each curve's range of Unity's exact values;
	/// the reference samples the exact curves). Layers
	/// from highest to lowest, each taking the weight the higher layers left per channel; inside a layer the states' samples
	/// in m_States order, normalised when the layer's weights sum above 1; rotations sign-aligned to the channel's first
	/// sample, summed and normalised; the leftover weight keeps the current pose; additive states on top. The results
	/// come out in the reference's order too (targets in first-written order). `CW_JOBS_VERIFY=1` compares every pose
	/// with the reference (rotation and position error).
	///
	/// Threading: a rig is evaluated by one thread at a time (AnimationBatch hands each Animation to one job); everything
	/// it writes during Evaluate (its scratch, its target table, its states' bindings) belongs to that Animation.
	internal sealed class AnimationRig
	{
		/// an AnimationState's clip curves bound to this rig's channels
		internal sealed class Bind
		{
			public AnimationRig rig; public AnimationClip clip;
			public Transform[] tr;    // the Transform each channel below was bound for (re-bound when the clip's resolved Transform changes)
			public int[] ch;          // curve -> channel
			public sbyte[] mix;       // curve -> mixing-transform answer: 0 unknown, 1 mixes, 2 not
			public int mixVer = -1, hierVer = -1;
		}

		readonly Animation m_An;
		internal Animation Owner => m_An;
		internal AnimationRig(Animation an) { m_An = an; }

		// ---- targets and channels
		Transform[] m_Tr = new Transform[32];
		int m_TrCount;
		readonly Dictionary<Transform, int> m_TrIdx = new(AnimationBlend.RefCmpT.I);
		// per target
		int[] m_ResStamp = new int[32], m_ResSlot = new int[32];
		// per channel
		int[] m_LayStamp = new int[96], m_LayEntry = new int[96], m_AccStamp = new int[96], m_AccSlot = new int[96], m_ConStamp = new int[96];
		float[] m_Consumed = new float[96];
		int m_EvalStamp, m_LayerStamp;

		int Target(Transform t)
		{
			if (m_TrIdx.TryGetValue(t, out int i)) return i;
			i = m_TrCount++;
			if (i == m_Tr.Length)
			{
				int n = m_Tr.Length * 2;
				Array.Resize(ref m_Tr, n); Array.Resize(ref m_ResStamp, n); Array.Resize(ref m_ResSlot, n);
				int c = n * 3;
				Array.Resize(ref m_LayStamp, c); Array.Resize(ref m_LayEntry, c); Array.Resize(ref m_AccStamp, c);
				Array.Resize(ref m_AccSlot, c); Array.Resize(ref m_ConStamp, c); Array.Resize(ref m_Consumed, c);
			}
			m_Tr[i] = t; m_TrIdx[t] = i;
			return i;
		}

		Bind BindOf(AnimationState s, AnimationClip clip, int curves)
		{
			var b = s.m_Bind;
			if (b == null || b.rig != this || !ReferenceEquals(b.clip, clip) || b.ch.Length != curves)
			{
				b = new Bind { rig = this, clip = clip, tr = new Transform[curves], ch = new int[curves], mix = new sbyte[curves] };
				s.m_Bind = b;
			}
			if (s.m_Mixing.Count > 0 && (b.mixVer != s.m_MixVer || b.hierVer != Transform.s_HierVer))
			{
				Array.Clear(b.mix); b.mixVer = s.m_MixVer; b.hierVer = Transform.s_HierVer;
			}
			return b;
		}

		/// the curve's channel for this Transform (bound once; again when the clip's resolved Transform is another one)
		int Channel(Bind b, int ci, Transform tr, int kind)
		{
			if (ReferenceEquals(b.tr[ci], tr)) return b.ch[ci];
			b.tr[ci] = tr; b.mix[ci] = 0;
			return b.ch[ci] = Target(tr) * 3 + kind;
		}

		/// Animation.Mixes for this curve, answered once per binding (mixing transforms and hierarchy unchanged)
		bool Mixes(AnimationState s, Bind b, int ci, Transform tr)
		{
			if (s.m_Mixing.Count == 0) return true;
			sbyte m = b.mix[ci];
			if (m == 0) b.mix[ci] = m = m_An.Mixes(s, tr) ? (sbyte)1 : (sbyte)2;
			return m == 1;
		}

		// ---- layer entries (a channel's samples in one layer, in state order) and their samples
		int m_EntryCount; int[] m_ECh = new int[96], m_EHead = new int[96], m_ETail = new int[96]; float[] m_EWsum = new float[96];
		int m_ValCount; float[] m_VW = new float[256]; G.Vector4[] m_VV = new G.Vector4[256]; int[] m_VNext = new int[256];
		// ---- accumulators, in first-touched order
		int m_AccCount; int[] m_ACh = new int[96];
		G.Vector3[] m_APos = new G.Vector3[96], m_AScl = new G.Vector3[96]; G.Vector4[] m_ARot = new G.Vector4[96];
		float[] m_AWp = new float[96], m_AWr = new float[96], m_AWs = new float[96];
		G.Quaternion[] m_AFirst = new G.Quaternion[96]; bool[] m_AHasRot = new bool[96];
		// ---- the result: targets in first-written order
		internal int ResCount;
		internal Transform[] ResTr = new Transform[32];
		internal AnimationBlend.Pose[] ResPose = new AnimationBlend.Pose[32];

		readonly List<AnimationState> m_Active = new();
		readonly List<int> m_Layers = new();
		static readonly Comparison<int> s_Desc = (x, y) => y.CompareTo(x);

		static G.Vector3 V3(G.Vector4 v) => new(v.X, v.Y, v.Z);
		static G.Quaternion Q(G.Vector4 v) => new(v.X, v.Y, v.Z, v.W);

		AnimationBlend.Pose Now(int target)
			=> m_ResStamp[target] == m_EvalStamp ? ResPose[m_ResSlot[target]] : AnimationBlend.Current(m_Tr[target]);
		void SetRes(int target, in AnimationBlend.Pose p)
		{
			if (m_ResStamp[target] == m_EvalStamp) { ResPose[m_ResSlot[target]] = p; return; }
			int k = ResCount++;
			if (k == ResTr.Length) { Array.Resize(ref ResTr, k * 2); Array.Resize(ref ResPose, k * 2); }
			ResTr[k] = m_Tr[target]; ResPose[k] = p;
			m_ResStamp[target] = m_EvalStamp; m_ResSlot[target] = k;
		}
		void AddVal(int e, float w, G.Vector4 v)
		{
			int k = m_ValCount++;
			if (k == m_VW.Length) { Array.Resize(ref m_VW, k * 2); Array.Resize(ref m_VV, k * 2); Array.Resize(ref m_VNext, k * 2); }
			m_VW[k] = w; m_VV[k] = v; m_VNext[k] = -1;
			if (m_EHead[e] < 0) m_EHead[e] = k; else m_VNext[m_ETail[e]] = k;
			m_ETail[e] = k;
		}
		int NewEntry(int ch)
		{
			int e = m_EntryCount++;
			if (e == m_ECh.Length) { int n = e * 2; Array.Resize(ref m_ECh, n); Array.Resize(ref m_EHead, n); Array.Resize(ref m_ETail, n); Array.Resize(ref m_EWsum, n); }
			m_ECh[e] = ch; m_EWsum[e] = 0f; m_EHead[e] = -1;
			m_LayStamp[ch] = m_LayerStamp; m_LayEntry[ch] = e;
			return e;
		}
		int AccFor(int ch)
		{
			if (m_AccStamp[ch] == m_EvalStamp) return m_AccSlot[ch];
			int a = m_AccCount++;
			if (a == m_ACh.Length)
			{
				int n = a * 2;
				Array.Resize(ref m_ACh, n); Array.Resize(ref m_APos, n); Array.Resize(ref m_AScl, n); Array.Resize(ref m_ARot, n);
				Array.Resize(ref m_AWp, n); Array.Resize(ref m_AWr, n); Array.Resize(ref m_AWs, n); Array.Resize(ref m_AFirst, n); Array.Resize(ref m_AHasRot, n);
			}
			m_ACh[a] = ch; m_APos[a] = m_AScl[a] = default; m_ARot[a] = default; m_AWp[a] = m_AWr[a] = m_AWs[a] = 0f; m_AFirst[a] = default; m_AHasRot[a] = false;
			m_AccStamp[ch] = m_EvalStamp; m_AccSlot[ch] = a;
			return a;
		}

		/// main thread, before an evaluation (AnimationBatch.Defer, Apply): bakes the active states' clips and resolves the
		/// Transforms their curves drive (a destroyed one again); adds those Transforms to `driven`. Returns the curve count.
		internal int Prepare(List<Transform> driven)
		{
			var an = m_An; int curves = 0;
			foreach (var st in an.m_States)
			{
				if (!st.m_Enabled || st.m_Weight <= 0f || st.m_Clip == null) continue;
				var clip = st.m_Clip; _ = clip.Bake; _ = clip.length;
				var cs = clip.m_Curves; var trs = an.CurveTransforms(clip);
				for (int ci = 0; ci < cs.Count; ci++)
				{
					var tr = trs[ci]; if (!tr) trs[ci] = tr = an.Resolve(cs[ci].path);
					if (tr != null) driven?.Add(tr);
				}
				curves += cs.Count;
			}
			return curves;
		}

		/// the pose of the Animation's active states, from the Transforms' current local poses, into ResTr/ResPose
		internal void Evaluate()
		{
			var an = m_An;
			ResCount = 0; m_AccCount = 0;
			if (m_EvalStamp > int.MaxValue - 4096 || m_LayerStamp > int.MaxValue - 4096) ResetStamps();   // between evaluations only
			m_EvalStamp++;
			var active = m_Active; active.Clear();
			foreach (var st in an.m_States) if (st.m_Enabled && st.m_Weight > 0f && st.m_Clip != null) active.Add(st);
			if (active.Count == 0) return;
			var layers = m_Layers; layers.Clear();
			foreach (var st in active) if (st.blendMode != AnimationBlendMode.Additive && !layers.Contains(st.layer)) layers.Add(st.layer);
			layers.Sort(s_Desc);
			foreach (int layer in layers)
			{
				m_LayerStamp++;
				m_EntryCount = 0; m_ValCount = 0;
				foreach (var s in active)
				{
					if (s.blendMode == AnimationBlendMode.Additive || s.layer != layer) continue;
					float t = an.StateTime(s);
					var clip = s.m_Clip; var curves = clip.m_Curves; var trs = an.CurveTransforms(clip);
					var b = BindOf(s, clip, curves.Count);
					var bake = clip.Bake; var buf = s.SampleBuffer(bake, t); var slot = bake.Slot; var cbase = bake.CurveBase;
					float sw = s.m_Weight;
					for (int ci = 0; ci < curves.Count; ci++)
					{
						var tc = curves[ci];
						var tr = trs[ci];   // resolved by Prepare (main thread)
						if (tr is null) continue;
						int ch = Channel(b, ci, tr, tc.kind);
						if (!Mixes(s, b, ci, tr)) continue;
						int k = cbase[ci];
						var v = tc.kind == 1 ? AnimationBlend.Normalized4(new G.Vector4(buf[slot[k]], buf[slot[k + 1]], buf[slot[k + 2]], buf[slot[k + 3]]))
							: new G.Vector4(buf[slot[k]], buf[slot[k + 1]], buf[slot[k + 2]], 0f);
						int e = m_LayStamp[ch] == m_LayerStamp ? m_LayEntry[ch] : NewEntry(ch);
						AddVal(e, sw, v); m_EWsum[e] += sw;
					}
				}
				for (int e = 0; e < m_EntryCount; e++)
				{
					int ch = m_ECh[e];
					float left = 1f - (m_ConStamp[ch] == m_EvalStamp ? m_Consumed[ch] : 0f); if (left <= 0f) continue;
					float wsum = m_EWsum[e];
					float norm = wsum > 1f ? 1f / wsum : 1f;
					int a = AccFor(ch);
					int kind = ch % 3;
					float used = 0f;
					for (int k = m_EHead[e]; k >= 0; k = m_VNext[k])
					{
						var v = m_VV[k];
						float w = m_VW[k] * norm * left; used += w;
						if (kind == 0) { m_APos[a] += V3(v) * w; m_AWp[a] += w; }
						else if (kind == 2) { m_AScl[a] += V3(v) * w; m_AWs[a] += w; }
						else
						{
							var q = Q(v); var vv = v;
							if (!m_AHasRot[a]) { m_AFirst[a] = q; m_AHasRot[a] = true; } else if (m_AFirst[a].Dot(q) < 0f) vv = -v;
							m_ARot[a] += vv * w; m_AWr[a] += w;
						}
					}
					m_Consumed[ch] = (m_ConStamp[ch] == m_EvalStamp ? m_Consumed[ch] : 0f) + used; m_ConStamp[ch] = m_EvalStamp;
				}
			}
			for (int a = 0; a < m_AccCount; a++)
			{
				int ch = m_ACh[a], target = ch / 3;
				var p = Now(target);
				switch (ch % 3)
				{
					case 0: { float wp = m_AWp[a]; p.pos = wp >= 1f - 1e-5f ? m_APos[a] : m_APos[a] + p.pos * (1f - wp); p.hasPos = true; break; }
					case 2: { float ws = m_AWs[a]; p.scl = ws >= 1f - 1e-5f ? m_AScl[a] : m_AScl[a] + p.scl * (1f - ws); p.hasScl = true; break; }
					default:
					{
						var r = m_ARot[a]; float wr = m_AWr[a];
						if (wr < 1f - 1e-5f) { var cv = new G.Vector4(p.rot.X, p.rot.Y, p.rot.Z, p.rot.W); if (cv.Dot(r) < 0) cv = -cv; r += cv * (1f - wr); }
						p.rot = Transform.UnitRotation(Q(AnimationBlend.Normalized4(r))); p.hasRot = true; break;
					}
				}
				SetRes(target, p);
			}
			// additive: value(t) - value(0) of the state, on top of the blended result
			foreach (var s in active)
			{
				if (s.blendMode != AnimationBlendMode.Additive) continue;
				float t = an.StateTime(s);
				var clip = s.m_Clip; var curves = clip.m_Curves; var trs = an.CurveTransforms(clip);
				var b = BindOf(s, clip, curves.Count);
				var bake = clip.Bake; var buf = s.SampleBuffer(bake, t); var buf0 = s.SampleBuffer0(bake); var slot = bake.Slot; var cbase = bake.CurveBase;
				for (int ci = 0; ci < curves.Count; ci++)
				{
					var tc = curves[ci];
					var tr = trs[ci];
					if (tr is null) continue;
					int ch = Channel(b, ci, tr, tc.kind);
					if (!Mixes(s, b, ci, tr)) continue;
					int target = ch / 3;
					int k = cbase[ci];
					var v0 = new G.Vector4(buf0[slot[k]], buf0[slot[k + 1]], buf0[slot[k + 2]], tc.kind == 1 ? buf0[slot[k + 3]] : 0f);
					var v = new G.Vector4(buf[slot[k]], buf[slot[k + 1]], buf[slot[k + 2]], tc.kind == 1 ? buf[slot[k + 3]] : 0f);
					var p = Now(target);
					if (tc.kind == 0) { p.pos += (V3(v) - V3(v0)) * s.m_Weight; p.hasPos = true; }
					else if (tc.kind == 2) { p.scl += (V3(v) - V3(v0)) * s.m_Weight; p.hasScl = true; }
					else
					{
						var d = Q(v) * AnimationBlend.UnityInverse(Q(v0));
						if (d.W < 0f) d = -d;   // Dot(d, identity) = d.w
						p.rot = Transform.UnitRotation(p.rot * AnimationBlend.Slerp(G.Quaternion.Identity, d, s.m_Weight)); p.hasRot = true;
					}
					SetRes(target, p);
				}
			}
		}

		void ResetStamps()
		{
			Array.Clear(m_ResStamp); Array.Clear(m_LayStamp); Array.Clear(m_AccStamp); Array.Clear(m_ConStamp);
			m_EvalStamp = 0; m_LayerStamp = 0;
		}

		/// the result to the Transforms (their nodes follow at once, bones at the end of the frame)
		internal void Write()
		{
			for (int i = 0; i < ResCount; i++)
			{
				ref var p = ref ResPose[i];
				ResTr[i].SetGodotLocal(p.hasPos ? p.pos : null, p.hasRot ? p.rot : null, p.hasScl ? p.scl : null);
			}
		}

		/// the result as the reference's dictionary (self-test and verification only)
		internal Dictionary<Transform, AnimationBlend.Pose> ToDictionary()
		{
			var d = new Dictionary<Transform, AnimationBlend.Pose>(AnimationBlend.RefCmpT.I);
			for (int i = 0; i < ResCount; i++) d[ResTr[i]] = ResPose[i];
			return d;
		}
	}
}
