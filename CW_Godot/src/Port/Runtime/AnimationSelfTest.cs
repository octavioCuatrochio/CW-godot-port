using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// `--cw-selftest` case "animation" (REWRITE.md "Baked clips"): every clip of every Animation component in the loaded
	/// scene, its bake (ClipBake.Sample) against the exact Unity curves (AnimationCurve.Evaluate) at 257 times across the
	/// clip, on and between the bake's rows. Error relative to each component's range over the clip (floor
	/// ClipBake.RangeFloor); PASS within ClipBake.Tolerance (1 %).
	internal static class AnimationSelfTest
	{
		internal static void Run(Action<bool, string, string> report)
		{
			var clips = new HashSet<AnimationClip>();
			foreach (var a in CW.Port.Object.FindObjectsOfType<CW.Port.Animation>())
				foreach (CW.Port.AnimationState st in a) if (st?.clip != null) clips.Add(st.clip);
			long comps = 0, constant = 0, raised = 0; float worst = 0f; double sum = 0; long n = 0; string worstWhere = "";
			const int Steps = 256;
			var exact = new float[Steps + 1];
			foreach (var clip in clips)
			{
				var bake = clip.Bake; var buf = bake.NewBuffer();
				float len = Math.Max(clip.length, 0.0001f);
				if (bake.Mult > 1) raised++;
				var samples = new float[Steps + 1][];
				for (int s = 0; s <= Steps; s++) { bake.Sample(len * s / Steps, buf); samples[s] = (float[])buf.Clone(); }
				for (int ci = 0; ci < clip.m_Curves.Count; ci++)
				{
					var tc = clip.m_Curves[ci];
					int nc = tc.kind == 1 ? 4 : 3;
					for (int j = 0; j < nc; j++)
					{
						var c = j < tc.c.Length ? tc.c[j] : null;
						int slot = bake.Slot[bake.CurveBase[ci] + j];
						comps++; if (slot >= bake.Stride) constant++;
						float lo = float.MaxValue, hi = float.MinValue;
						for (int s = 0; s <= Steps; s++) { float v = exact[s] = c == null ? 0f : c.Evaluate(len * s / Steps); lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
						float scale = 1f / Math.Max(hi - lo, ClipBake.RangeFloor);
						for (int s = 0; s <= Steps; s++)
						{
							float d = Math.Abs(samples[s][slot] - exact[s]) * scale;
							sum += d; n++;
							if (d > worst) { worst = d; worstWhere = $"{clip.name} {tc.path} kind {tc.kind}.{j} t {len * s / Steps:F4}: baked {samples[s][slot]:G6} unity {exact[s]:G6} (range {hi - lo:G3}, rate {bake.Rate})"; }
						}
					}
				}
			}
			bool ok = clips.Count > 0 && worst <= ClipBake.Tolerance;
			report(ok, "animation", $"{clips.Count} clips baked, {comps} curve components ({constant} constant), {raised} clips above their sample rate; vs exact Unity curves: max {worst * 100:F3} %, mean {(n > 0 ? sum / n * 100 : 0):F4} % of range (tolerance {ClipBake.Tolerance * 100:F0} %)" + (worst > 0 ? $"; worst at {worstWhere}" : ""));
		}
	}
}
