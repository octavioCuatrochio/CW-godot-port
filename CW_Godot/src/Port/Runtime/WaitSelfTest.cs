using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CW.Port
{
	/// `--cw-selftest` case "waits" (REWRITE 3.4): WaitForSeconds / InvokeRepeating on Godot timers must resume on exactly
	/// the frame Unity would: the first frame whose Time.time reaches the target. 30 coroutines with random waits and
	/// one InvokeRepeating; each resume is checked against the Time.time of that frame and of the frame before.
	internal sealed class WaitProbe : MonoBehaviour
	{
		internal static readonly List<string> Bad = new();
		internal static int Done, Repeats;
		internal static float PrevFrameTime = -1f, ThisFrameTime = -1f;
		internal static bool Finished => Done >= 30 && Repeats >= 5;
		float m_NextRepeat;

		bool m_Reported;
		void Update()
		{
			PrevFrameTime = ThisFrameTime; ThisFrameTime = Time.time;

			if (Finished && !m_Reported)
			{
				m_Reported = true;
				foreach (var b in Bad) Godot.GD.Print("[selftest] INFO waits: " + b);
				Godot.GD.Print($"[selftest] {(Bad.Count == 0 ? "PASS" : "FAIL")} waits: {Done} WaitForSeconds + {Repeats} InvokeRepeating on Godot timers, {Bad.Count} not on Unity's frame" + (Bad.Count > 0 ? "; first: " + Bad[0] : ""));
			}
		}

		internal static void Begin()
		{
			var go = new GameObject("selftest_waits"); var p = go.AddComponent<WaitProbe>();
			var rng = new System.Random(7);
			for (int i = 0; i < 30; i++) p.StartCoroutine(p.Wait(0.05f + (float)rng.NextDouble() * 1.45f));
			p.StartRepeat(0.3f, 0.2f);
		}

		internal IEnumerator Wait(float seconds)
		{
			float until = Time.time + seconds;
			yield return new WaitForSeconds(seconds);
			Check($"WaitForSeconds({seconds:F3})", until);
			Done++;
		}

		internal void StartRepeat(float first, float rate) { m_NextRepeat = Time.time + first; m_Rate = rate; InvokeRepeating("Repeat", first, rate); }
		float m_Rate;
		void Repeat()
		{
			Check("InvokeRepeating", m_NextRepeat);
			m_NextRepeat += m_Rate;
			if (++Repeats >= 5) CancelInvoke("Repeat");
		}

		static void Check(string what, float until)
		{
			float now = Time.time;
			// Unity: resumes on the first frame with Time.time >= target (coroutines/Invoke run after Update this frame)
			if (now < until) Bad.Add($"{what} early: now {now:F4} < target {until:F4}");
			else if (PrevFrameTime >= until) Bad.Add($"{what} late: previous frame {PrevFrameTime:F4} already reached target {until:F4} (now {now:F4}, frame {Time.frameCount}, dt {Time.deltaTime:F4}, unscaled dt {Time.unscaledDeltaTime:F4}, scale {Time.timeScale})");
		}
	}
}
