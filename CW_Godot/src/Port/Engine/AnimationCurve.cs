using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	// ---------------------------------------------------------------- AnimationCurve (Unity Hermite evaluation)
	public struct Keyframe
	{
		public float time, value, inTangent, outTangent;
		public int tangentMode;
		public Keyframe(float time, float value) { this.time = time; this.value = value; inTangent = 0; outTangent = 0; tangentMode = 0; }
		public Keyframe(float time, float value, float inTangent, float outTangent) { this.time = time; this.value = value; this.inTangent = inTangent; this.outTangent = outTangent; tangentMode = 0; }
	}

	[Serializable]
	public sealed class AnimationCurve
	{
		Keyframe[] m_Keys;
		public WrapMode preWrapMode { get; set; } = WrapMode.ClampForever;
		public WrapMode postWrapMode { get; set; } = WrapMode.ClampForever;
		public AnimationCurve(params Keyframe[] keys) { m_Keys = keys ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); }
		public AnimationCurve() { m_Keys = Array.Empty<Keyframe>(); }
		public Keyframe[] keys { get => (Keyframe[])m_Keys.Clone(); set { m_Keys = value ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); } }
		public int length => m_Keys.Length;
		public Keyframe this[int index] => m_Keys[index];
		public int AddKey(float time, float value) => AddKey(new Keyframe(time, value));
		public int AddKey(Keyframe key) { var l = m_Keys.ToList(); if (l.Any(k => k.time == key.time)) return -1; l.Add(key); l.Sort((a, b) => a.time.CompareTo(b.time)); m_Keys = l.ToArray(); return Array.IndexOf(m_Keys, key); }
		public int MoveKey(int index, Keyframe key) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); return AddKey(key); }
		public void RemoveKey(int index) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); }
		public void SmoothTangents(int index, float weight) { }
		/// Unity's Hermite key curve (left tangent = inTangent, right = outTangent); wrap modes applied first; a stepped
		/// segment (an infinite tangent) holds the left key's value. Checked against the Unity reference: `--cw-selftest` "math".
		public float Evaluate(float time)
		{
			int n = m_Keys.Length;
			if (n == 0) return 0f;
			if (n == 1) return m_Keys[0].value;
			float t0 = m_Keys[0].time, t1 = m_Keys[n - 1].time, len = t1 - t0;
			if (time < t0) time = Wrap(time, t0, len, preWrapMode, true);
			else if (time > t1) time = Wrap(time, t0, len, postWrapMode, false);
			if (time <= t0) return m_Keys[0].value;
			if (time >= t1) return m_Keys[n - 1].value;
			// REWRITE.md "Baked clips": Unity's Hermite exactly as the frozen reference (CW.MathRef.AnimationCurve.Evaluate),
			// the segment found by binary search (the reference's linear scan stops at the same one: the last key at or
			// before the time, at most n-2). Pure: safe on job threads.
			var keys = m_Keys;
			int lo = 0, hi = n - 2;
			while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (keys[mid].time <= time) lo = mid; else hi = mid - 1; }
			var ka = keys[lo]; var kb = keys[lo + 1];
			float dt = kb.time - ka.time;
			if (float.IsInfinity(ka.outTangent) || float.IsInfinity(kb.inTangent)) return ka.value;   // stepped
			float s = (time - ka.time) / dt;
			float s2 = s * s, s3 = s2 * s;
			float h00 = 2 * s3 - 3 * s2 + 1, h10 = s3 - 2 * s2 + s, h01 = -2 * s3 + 3 * s2, h11 = s3 - s2;
			return h00 * ka.value + h10 * dt * ka.outTangent + h01 * kb.value + h11 * dt * kb.inTangent;
		}
		/// ClipBake (REWRITE.md "Baked clips"): the curve's slope (value per second) just before and just after `time`, within
		/// the keys' span (0 outside it, where Evaluate holds the end values; 0 in a stepped segment). At a key they are the
		/// key's in/out tangents; inside a segment both are the Hermite's derivative. A key within `snap` seconds counts as
		/// at `time` (the shipped clips' keys sit a few microseconds off their frame grid: 3.8e-6, 0.0333366).
		internal void Slopes(float time, out float inS, out float outS, float snap = 0f)
		{
			inS = outS = 0f;
			int n = m_Keys.Length;
			if (n < 2) return;
			var keys = m_Keys;
			if (snap > 0f)
			{
				int lo = 0, hi = n - 1;   // last key at or before time (or 0)
				while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (keys[mid].time <= time) lo = mid; else hi = mid - 1; }
				if (Math.Abs(keys[lo].time - time) <= snap) time = keys[lo].time;
				else if (lo + 1 < n && Math.Abs(keys[lo + 1].time - time) <= snap) time = keys[lo + 1].time;
			}
			if (time < keys[0].time || time > keys[n - 1].time) return;
			// right side: the segment Evaluate uses (last key at or before time, at most n-2)
			if (time < keys[n - 1].time)
			{
				int lo = 0, hi = n - 2;
				while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (keys[mid].time <= time) lo = mid; else hi = mid - 1; }
				outS = SegSlope(keys[lo], keys[lo + 1], time);
			}
			// left side: the segment ending at or after time (first key after the one strictly before time)
			if (time > keys[0].time)
			{
				int lo = 0, hi = n - 2;
				while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (keys[mid].time < time) lo = mid; else hi = mid - 1; }
				inS = SegSlope(keys[lo], keys[lo + 1], time);
			}
		}
		static float SegSlope(Keyframe ka, Keyframe kb, float time)
		{
			float dt = kb.time - ka.time;
			if (!(dt > 0f) || float.IsInfinity(ka.outTangent) || float.IsInfinity(kb.inTangent)) return 0f;
			float s = Math.Clamp((time - ka.time) / dt, 0f, 1f), s2 = s * s;
			float d00 = 6 * s2 - 6 * s, d10 = 3 * s2 - 4 * s + 1, d01 = -6 * s2 + 6 * s, d11 = 3 * s2 - 2 * s;
			return (d00 * ka.value + d01 * kb.value) / dt + d10 * ka.outTangent + d11 * kb.inTangent;
		}
		static float Wrap(float time, float t0, float len, WrapMode mode, bool pre)
		{
			if (len <= 0f) return t0;
			switch (mode)
			{
				case WrapMode.Loop: return t0 + Mathf.Repeat(time - t0, len);
				case WrapMode.PingPong: return t0 + Mathf.PingPong(time - t0, len);
				default: return pre ? t0 : t0 + len;
			}
		}
		public static AnimationCurve Linear(float timeStart, float valueStart, float timeEnd, float valueEnd) { float tan = (valueEnd - valueStart) / (timeEnd - timeStart); return new AnimationCurve(new Keyframe(timeStart, valueStart, 0, tan), new Keyframe(timeEnd, valueEnd, tan, 0)); }
		public static AnimationCurve EaseInOut(float timeStart, float valueStart, float timeEnd, float valueEnd) => new AnimationCurve(new Keyframe(timeStart, valueStart, 0, 0), new Keyframe(timeEnd, valueEnd, 0, 0));
	}
}
