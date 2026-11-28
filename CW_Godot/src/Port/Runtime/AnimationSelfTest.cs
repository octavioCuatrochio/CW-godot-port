using System;
using System.Collections.Generic;
using UnityEngine;

namespace CW.Port
{
	/// `--cw-selftest` case "animation" (REWRITE 3.5): every clip of every Animation component in the loaded scene,
	/// each transform curve sampled by its Godot Animation bezier track (AnimationClip.SampleCurve) against
	/// AnimationCurve.Evaluate, at 64 times across the clip. Reports clips, tracks, curves kept on Evaluate (stepped
	/// keys or a non-clamp wrap mode) and the largest difference (absolute; relative to the range for ranges above 1).
	internal static class AnimationSelfTest
	{
		internal static void Run(Action<bool, string, string> report)
		{
			var clips = new HashSet<AnimationClip>();
			foreach (var a in UnityEngine.Object.FindObjectsOfType<UnityEngine.Animation>())
				foreach (UnityEngine.AnimationState st in a) if (st?.clip != null) clips.Add(st.clip);
			int tracks = 0, kept = 0; float worst = 0f; string worstWhere = "";
			foreach (var clip in clips)
			{
				var anim = clip.GodotAnimation;
				float len = Math.Max(clip.length, 0.0001f);
				foreach (var tc in clip.m_Curves)
					foreach (var c in tc.c)
					{
						if (c == null || c.length == 0) continue;
						float lo = float.MaxValue, hi = float.MinValue;
						for (int i = 0; i < c.length; i++) { lo = Math.Min(lo, c[i].value); hi = Math.Max(hi, c[i].value); }
						float range = Math.Max(hi - lo, 1f);   // absolute error for curves spanning less than 1 (quaternion components, small offsets)
						bool native = false;
						for (int k = 0; k <= 64; k++)
						{
							float t = len * k / 64f;
							float d = Math.Abs(clip.SampleCurve(c, t) - c.Evaluate(t)) / range;
							if (d > worst)
							{
								worst = d; worstWhere = $"{clip.name} {tc.path} kind {tc.kind} t {t:F4}: godot {clip.SampleCurve(c, t):G6} unity {c.Evaluate(t):G6}; keys";
								for (int i = 0; i < c.length; i++) if (Math.Abs(c[i].time - t) < 0.2f) worstWhere += $" [{c[i].time:F4} {c[i].value:G5} in {c[i].inTangent:G4} out {c[i].outTangent:G4}]";
							}
						}
						native = anim.GetTrackCount() > 0 && clip.SampleCurveIsNative(c);
						if (native) tracks++; else kept++;
					}
			}
			bool ok = clips.Count > 0 && worst <= 1e-3f;
			report(ok, "animation", $"{clips.Count} clips, {tracks} curves on Godot bezier tracks, {kept} kept on AnimationCurve (stepped/wrap), max difference {worst:G3} (absolute, or relative to the curve's range when it spans more than 1)" + (worst > 0 ? $" at {worstWhere}" : ""));
		}
	}
}
