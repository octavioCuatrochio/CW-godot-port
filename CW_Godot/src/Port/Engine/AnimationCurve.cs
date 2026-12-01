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
		// perf: AnimationClip.SampleCurve's per-clip lookups (track index, bezier keys) cached on the curve for its owner clip
		internal object m_SampleOwner, m_SampleKeys; internal int m_SampleTrack;
		public WrapMode preWrapMode { get; set; } = WrapMode.ClampForever;
		public WrapMode postWrapMode { get; set; } = WrapMode.ClampForever;
		public AnimationCurve(params Keyframe[] keys) { m_Keys = keys ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); KeysChanged(); }
		public AnimationCurve() { m_Keys = Array.Empty<Keyframe>(); }
		public Keyframe[] keys { get => (Keyframe[])m_Keys.Clone(); set { m_Keys = value ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); KeysChanged(); } }
		public int length => m_Keys.Length;
		public Keyframe this[int index] => m_Keys[index];
		public int AddKey(float time, float value) => AddKey(new Keyframe(time, value));
		public int AddKey(Keyframe key) { var l = m_Keys.ToList(); if (l.Any(k => k.time == key.time)) return -1; l.Add(key); l.Sort((a, b) => a.time.CompareTo(b.time)); m_Keys = l.ToArray(); KeysChanged(); return Array.IndexOf(m_Keys, key); }
		public int MoveKey(int index, Keyframe key) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); return AddKey(key); }
		public void RemoveKey(int index) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); KeysChanged(); }
		public void SmoothTangents(int index, float weight) { }
		/// Unity's Hermite key curve evaluated by Godot's Curve (REWRITE 4.1): Curve.Sample is the cubic with control
		/// points at 1/3 of each key interval, i.e. the Hermite form of the keys' tangents (left = inTangent, right =
		/// outTangent). Wrap modes (Unity) are applied first; a stepped segment (an infinite tangent) holds the left
		/// key's value, which a Godot curve cannot express. Checked against the Unity reference: `--cw-selftest` "math".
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
			if (m_Stepped)
			{
				int i = 0; while (i < n - 2 && time >= m_Keys[i + 1].time) i++;
				if (float.IsInfinity(m_Keys[i].outTangent) || float.IsInfinity(m_Keys[i + 1].inTangent)) return m_Keys[i].value;
			}
			return (m_Godot ??= BuildGodotCurve()).Sample(time);
		}
		Godot.Curve m_Godot;
		bool m_Stepped;
		Godot.Curve BuildGodotCurve()
		{
			var c = new Godot.Curve { MinDomain = m_Keys[0].time, MaxDomain = m_Keys[m_Keys.Length - 1].time, MinValue = -1e30f, MaxValue = 1e30f };
			foreach (var k in m_Keys)
				c.AddPoint(new Godot.Vector2(k.time, k.value), float.IsInfinity(k.inTangent) ? 0f : k.inTangent, float.IsInfinity(k.outTangent) ? 0f : k.outTangent);
			return c;
		}
		void KeysChanged() { m_Godot = null; m_Stepped = m_Keys.Any(k => float.IsInfinity(k.inTangent) || float.IsInfinity(k.outTangent)); }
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
