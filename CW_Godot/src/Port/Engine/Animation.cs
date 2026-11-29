using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public enum AnimationCullingType { AlwaysAnimate = 0, BasedOnRenderers = 1, BasedOnClipBounds = 2, BasedOnUserBounds = 3 }

	/// Unity legacy clip. Curves are Unity's Hermite keys (from the .anim asset), evaluated exactly like AnimationCurve.
	public sealed class AnimationClip : Object
	{
		internal sealed class TransformCurve { public string path; public int kind; /*0 pos,1 rot,2 scale*/ public AnimationCurve[] c; }
		internal readonly List<TransformCurve> m_Curves = new();
		internal readonly List<(string path, Type type, string prop, AnimationCurve curve)> m_Floats = new();
		internal readonly List<AnimationEvent> m_Events = new();
		float m_Length = -1f;
		public float length { get { if (m_Length < 0) m_Length = m_Curves.SelectMany(c => c.c).Concat(m_Floats.Select(f => f.curve)).Where(c => c.length > 0).Select(c => c[c.length - 1].time).DefaultIfEmpty(0f).Max(); return m_Length; } }
		public float frameRate { get; set; } = 30f;
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public Bounds localBounds { get; set; }
		public void SetCurve(string relativePath, Type type, string propertyName, AnimationCurve curve)
		{
			m_Length = -1f; m_Godot = null;
			if (type == typeof(Transform))
			{
				int kind = propertyName.StartsWith("localPosition") || propertyName.StartsWith("m_LocalPosition") ? 0 : propertyName.StartsWith("localRotation") || propertyName.StartsWith("m_LocalRotation") ? 1 : 2;
				var tc = m_Curves.FirstOrDefault(x => x.path == relativePath && x.kind == kind);
				if (tc == null) { tc = new TransformCurve { path = relativePath, kind = kind, c = new AnimationCurve[kind == 1 ? 4 : 3] }; m_Curves.Add(tc); }
				int comp = "xyzw".IndexOf(propertyName[propertyName.Length - 1]);
				if (comp >= 0 && comp < tc.c.Length) tc.c[comp] = curve;
			}
			else m_Floats.Add((relativePath, type, propertyName, curve));
		}
		public void ClearCurves() { m_Curves.Clear(); m_Floats.Clear(); m_Length = -1f; m_Godot = null; }
		public void EnsureQuaternionContinuity() { }
		public void AddEvent(AnimationEvent evt) => m_Events.Add(evt);
		internal void AddTransformCurve(string path, int kind, AnimationCurve[] c) { m_Curves.Add(new TransformCurve { path = path, kind = kind, c = c }); m_Length = -1f; m_Godot = null; }

		// ------------------------------------------------------------ native sampling (REWRITE 3.5)
		/// The clip as a Godot Animation: one bezier track per transform-curve component. A Unity key segment is a
		/// Hermite cubic; a bezier with handles at +-1/3 of the key interval (value offset = tangent * interval / 3) is
		/// the same cubic. Sampled with Animation.BezierTrackInterpolate. Curves Godot's bezier cannot hold (stepped
		/// keys = infinite tangents, or a wrap mode other than clamp) keep AnimationCurve.Evaluate (track -1).
		/// `--cw-selftest` "animation": every loaded clip's tracks against AnimationCurve.Evaluate.
		Godot.Animation m_Godot;
		readonly Dictionary<AnimationCurve, int> m_Track = new();
		internal Godot.Animation GodotAnimation => m_Godot ??= BuildGodotAnimation();
		Godot.Animation BuildGodotAnimation()
		{
			var anim = new Godot.Animation { Length = Math.Max(length, 0.0001f) };
			m_Track.Clear();
			foreach (var tc in m_Curves)
				foreach (var c in tc.c)
				{
					if (c == null || m_Track.ContainsKey(c)) continue;
					m_Track[c] = BezierTrack(anim, c, $"{tc.path}:{tc.kind}:{m_Track.Count}");
				}
			return anim;
		}
		static int BezierTrack(Godot.Animation anim, AnimationCurve c, string path)
		{
			int n = c.length;
			if (n == 0) return -1;
			bool clampWrap(WrapMode w) => w is WrapMode.ClampForever or WrapMode.Default or WrapMode.Once;
			if (!clampWrap(c.preWrapMode) || !clampWrap(c.postWrapMode)) return -1;
			for (int i = 0; i < n; i++) if (float.IsInfinity(c[i].inTangent) || float.IsInfinity(c[i].outTangent)) return -1;
			int tr = anim.AddTrack(Godot.Animation.TrackType.Bezier);
			anim.TrackSetPath(tr, path);
			for (int i = 0; i < n; i++)
			{
				var k = c[i];
				float dtIn = i > 0 ? (k.time - c[i - 1].time) / 3f : 0f, dtOut = i < n - 1 ? (c[i + 1].time - k.time) / 3f : 0f;
				anim.BezierTrackInsertKey(tr, k.time, k.value, new Godot.Vector2(-dtIn, -k.inTangent * dtIn), new Godot.Vector2(dtOut, k.outTangent * dtOut));
			}
			return tr;
		}
		/// one curve at time t: Godot's bezier track, or the curve itself when Godot cannot hold it
		internal float SampleCurve(AnimationCurve c, float t)
		{
			if (c == null) return 0f;
			var anim = GodotAnimation;
			if (!m_Track.TryGetValue(c, out int tr) || tr < 0) return c.Evaluate(t);
			if (c.length == 1) return c[0].value;
			return anim.BezierTrackInterpolate(tr, t);
		}
		internal bool SampleCurveIsNative(AnimationCurve c) { _ = GodotAnimation; return c != null && m_Track.TryGetValue(c, out int tr) && tr >= 0; }
		internal Vector4 Sample(TransformCurve tc, float t) => new Vector4(SampleCurve(tc.c[0], t), SampleCurve(tc.c[1], t), SampleCurve(tc.c[2], t), tc.c.Length > 3 ? SampleCurve(tc.c[3], t) : 0f);
	}

	public sealed class AnimationEvent
	{
		public string stringParameter { get; set; } = "";
		public float floatParameter { get; set; }
		public int intParameter { get; set; }
		public Object objectReferenceParameter { get; set; }
		public string functionName { get; set; } = "";
		public float time { get; set; }
		public SendMessageOptions messageOptions { get; set; }
		public AnimationState animationState { get; internal set; }
	}

	public sealed class AnimationState : TrackedReference
	{
		internal Animation m_Owner; internal AnimationClip m_Clip; internal string m_Name;
		internal float m_Time; internal bool m_Enabled; internal float m_Weight;
		internal float m_FadeTarget = -1f, m_FadeSpeed; internal bool m_StopAfterFade;
		internal readonly HashSet<Transform> m_Mixing = new(); internal bool m_MixingRecursive;
		public bool enabled { get => m_Enabled; set => m_Enabled = value; }
		public float weight { get => m_Weight; set => m_Weight = value; }
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public float time { get => m_Time; set => m_Time = value; }
		public float normalizedTime { get => length > 0 ? m_Time / length : 0f; set => m_Time = value * length; }
		public float speed { get; set; } = 1f;
		public float normalizedSpeed { get => length > 0 ? speed / length : 0f; set => speed = value * length; }
		public float length => m_Clip?.length ?? 0f;
		public int layer { get; set; }
		public AnimationClip clip => m_Clip;
		public string name { get => m_Name; set => m_Name = value; }
		public AnimationBlendMode blendMode { get; set; } = AnimationBlendMode.Blend;
		public void AddMixingTransform(Transform mix) => AddMixingTransform(mix, true);
		public void AddMixingTransform(Transform mix, bool recursive) { m_Mixing.Add(mix); m_MixingRecursive = recursive; }
		public void RemoveMixingTransform(Transform mix) => m_Mixing.Remove(mix);
		internal WrapMode EffectiveWrap => wrapMode != WrapMode.Default ? wrapMode : m_Clip != null && m_Clip.wrapMode != WrapMode.Default ? m_Clip.wrapMode : m_Owner.wrapMode;
	}
	public class TrackedReference { public static implicit operator bool(TrackedReference o) => o != null; }

	public sealed class Animation : Behaviour, IEnumerable
	{
		static readonly List<Animation> s_All = new();
		internal readonly List<AnimationState> m_States = new();
		internal AnimationClip m_DefaultClip;
		internal Godot.Node m_Host;   // REWRITE 3.5b: its clock node (CW.Port.AnimationHost)
		public Animation() { s_All.Add(this); }
		internal override void DestroyNow() { s_All.Remove(this); CW.Port.AnimationHost.Detach(this); base.DestroyNow(); }
		public AnimationClip clip { get => m_DefaultClip; set => m_DefaultClip = value; }
		public bool playAutomatically { get; set; } = true;
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public bool animatePhysics { get; set; }
		public bool animateOnlyIfVisible { get; set; } = true;
		public AnimationCullingType cullingType { get; set; }
		public Bounds localBounds { get; set; }
		public bool isPlaying => m_States.Any(s => s.m_Enabled);
		public AnimationState this[string name] => m_States.FirstOrDefault(s => s.m_Name == name);
		public int GetClipCount() => m_States.Count;
		public AnimationClip GetClip(string name) => this[name]?.m_Clip;
		public IEnumerator GetEnumerator() => m_States.ToList().GetEnumerator();
		public void AddClip(AnimationClip clip, string newName) => AddClip(clip, newName, int.MinValue, int.MaxValue);
		public void AddClip(AnimationClip clip, string newName, int firstFrame, int lastFrame, bool addLoopFrame = false)
		{
			if (clip == null) return;
			var s = this[newName];
			if (s == null) { s = new AnimationState { m_Owner = this, m_Name = newName }; m_States.Add(s); }
			s.m_Clip = clip;
		}
		public void RemoveClip(AnimationClip clip) => m_States.RemoveAll(s => s.m_Clip == clip);
		public void RemoveClip(string clipName) => m_States.RemoveAll(s => s.m_Name == clipName);
		public bool IsPlaying(string name) => this[name]?.m_Enabled ?? false;

		static readonly HashSet<string> s_Missing = new();
		void Missing(string name)
		{
			if (CW.CWBoot.DebugMode && s_Missing.Add(gameObject.name + "/" + name))
				Log.Warning($"[Animation] '{gameObject.name}': no clip '{name}' (has {m_States.Count}: {string.Join(",", m_States.Take(12).Select(x => x.m_Name))})");
		}
		public bool Play() => Play(PlayMode.StopSameLayer);
		public bool Play(PlayMode mode) { var s = m_DefaultClip != null ? m_States.FirstOrDefault(x => x.m_Clip == m_DefaultClip) : m_States.FirstOrDefault(); return s != null && Play(s.m_Name, mode); }
		public bool Play(string animation) => Play(animation, PlayMode.StopSameLayer);
		public bool Play(string animation, PlayMode mode)
		{
			var s = this[animation]; if (s == null) { Missing(animation); return false; }
			foreach (var o in m_States) if (o != s && (mode == PlayMode.StopAll || o.layer == s.layer)) StopState(o);
			if (!s.m_Enabled) s.m_Time = s.speed < 0 ? s.length : 0f;
			s.m_Enabled = true; s.m_Weight = 1f; s.m_FadeTarget = -1f;
			return true;
		}
		public void CrossFade(string animation) => CrossFade(animation, 0.3f, PlayMode.StopSameLayer);
		public void CrossFade(string animation, float fadeLength) => CrossFade(animation, fadeLength, PlayMode.StopSameLayer);
		public void CrossFade(string animation, float fadeLength, PlayMode mode)
		{
			var s = this[animation]; if (s == null) { Missing(animation); return; }
			if (fadeLength <= 0f) { Play(animation, mode); return; }
			foreach (var o in m_States) if (o != s && o.m_Enabled && (mode == PlayMode.StopAll || o.layer == s.layer)) Fade(o, 0f, fadeLength, true);
			if (!s.m_Enabled) { s.m_Time = s.speed < 0 ? s.length : 0f; s.m_Weight = 0f; }
			s.m_Enabled = true; Fade(s, 1f, fadeLength, false);
		}
		public void Blend(string animation) => Blend(animation, 1f, 0.3f);
		public void Blend(string animation, float targetWeight) => Blend(animation, targetWeight, 0.3f);
		public void Blend(string animation, float targetWeight, float fadeLength)
		{
			var s = this[animation]; if (s == null) return;
			if (!s.m_Enabled) { s.m_Enabled = true; s.m_Weight = 0f; s.m_Time = 0f; }
			if (fadeLength <= 0f) { s.m_Weight = targetWeight; s.m_FadeTarget = -1f; } else Fade(s, targetWeight, fadeLength, false);
		}
		static void Fade(AnimationState s, float target, float length, bool stopAfter) { s.m_FadeTarget = target; s.m_FadeSpeed = Math.Abs(target - s.m_Weight) / Math.Max(length, 1e-5f); s.m_StopAfterFade = stopAfter; }
		public AnimationState PlayQueued(string animation, QueueMode queue = QueueMode.CompleteOthers, PlayMode mode = PlayMode.StopSameLayer) { Play(animation, mode); return this[animation]; }
		public AnimationState CrossFadeQueued(string animation, float fadeLength = 0.3f, QueueMode queue = QueueMode.CompleteOthers, PlayMode mode = PlayMode.StopSameLayer) { CrossFade(animation, fadeLength, mode); return this[animation]; }
		public void Stop() { foreach (var s in m_States) StopState(s); }
		public void Stop(string name) { var s = this[name]; if (s != null) StopState(s); }
		static void StopState(AnimationState s) { s.m_Enabled = false; s.m_Weight = 0f; s.m_Time = 0f; s.m_FadeTarget = -1f; }
		public void Rewind() { foreach (var s in m_States) s.m_Time = 0f; }
		public void Rewind(string name) { var s = this[name]; if (s != null) s.m_Time = 0f; }
		public void Sample() => Apply();
		public void SyncLayer(int layer) { }

		// ------------------------------------------------------------ evaluation
		static readonly HashSet<Animation> s_AutoPlayed = new();
		/// Animations whose host node Godot did not process this frame (added during this frame's process pass): Unity
		/// updated every live Animation after Update, including ones created earlier in the same frame
		internal static void CatchUp() { foreach (var a in s_All.ToArray()) if (a) a.HostTick(CW.Port.GameTime.deltaTime); }
		/// one Unity Animation update, called by this component's AnimationHost node (REWRITE 3.5b)
		int m_TickedFrame = -1;
		internal void HostTick(float dt)
		{
			if (m_TickedFrame == CW.Port.GameTime.frameCount) return;   // once per frame (host, or the catch-up below)
			m_TickedFrame = CW.Port.GameTime.frameCount;
			if (!this || !m_Enabled || !gameObject.activeInHierarchy || gameObject.m_IsPrefabAsset) return;
			// Unity: playAutomatically plays the default clip when the Animation starts (bay7's crane 'cran_anim')
			if (playAutomatically && m_DefaultClip != null && s_AutoPlayed.Add(this) && !isPlaying) Play();
			Tick(dt);
		}
		void Tick(float dt)
		{
			foreach (var s in m_States.ToArray())
			{
				if (!s.m_Enabled) continue;
				if (s.m_FadeTarget >= 0f)
				{
					s.m_Weight = Mathf.MoveTowards(s.m_Weight, s.m_FadeTarget, s.m_FadeSpeed * dt);
					if (s.m_Weight == s.m_FadeTarget) { if (s.m_StopAfterFade && s.m_FadeTarget <= 0f) { StopState(s); continue; } s.m_FadeTarget = -1f; }
				}
				float prev = s.m_Time;
				s.m_Time += dt * s.speed;
				FireEvents(s, prev, s.m_Time);
				var w = s.EffectiveWrap; float len = s.length;
				if ((w == WrapMode.Once || w == WrapMode.Default) && len > 0f && (s.speed >= 0 ? s.m_Time >= len : s.m_Time <= 0f))
				{
					// Once: sample last frame then stop
					s.m_Time = s.speed >= 0 ? len : 0f; Apply(); StopState(s);
				}
			}
			Apply();
		}
		void FireEvents(AnimationState s, float from, float to)
		{
			if (s.m_Clip == null || s.m_Clip.m_Events.Count == 0) return;
			foreach (var e in s.m_Clip.m_Events) if (e.time > from && e.time <= to) { e.animationState = s; UnityRuntime.SendMessage(gameObject, e.functionName, e.stringParameter != "" ? e.stringParameter : e.objectReferenceParameter != null ? e.objectReferenceParameter : e.floatParameter != 0 ? (object)e.floatParameter : e.intParameter, false); }
		}
		static float WrapTime(float t, float len, WrapMode w)
		{
			if (len <= 0f) return 0f;
			switch (w)
			{
				case WrapMode.Loop: return Mathf.Repeat(t, len);
				case WrapMode.PingPong: return Mathf.PingPong(t, len);
				default: return Mathf.Clamp(t, 0f, len);
			}
		}
		readonly Dictionary<string, Transform> m_PathCache = new();
		internal Transform Resolve(string path) { if (!m_PathCache.TryGetValue(path, out var t) || !t) { t = path == "" ? transform : transform.Find(path); m_PathCache[path] = t; } return t; }
		internal float StateTime(AnimationState s) => WrapTime(s.m_Time, s.length, s.EffectiveWrap);
		internal bool Mixes(AnimationState s, Transform t)
		{
			if (s.m_Mixing.Count == 0) return true;
			for (var x = t; x != null; x = x.parent) { if (s.m_Mixing.Contains(x)) return x == t || s.m_MixingRecursive; }
			return false;
		}
		/// REWRITE 3.5b: Unity's legacy blend in Godot types, written to the Transform nodes (Port/Animation/AnimationBlend.cs)
		void Apply() => CW.Port.AnimationBlend.Apply(this);
	}
}
