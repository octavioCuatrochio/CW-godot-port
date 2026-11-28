using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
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
			m_Length = -1f;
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
		public void ClearCurves() { m_Curves.Clear(); m_Floats.Clear(); m_Length = -1f; }
		public void EnsureQuaternionContinuity() { }
		public void AddEvent(AnimationEvent evt) => m_Events.Add(evt);
		internal void AddTransformCurve(string path, int kind, AnimationCurve[] c) { m_Curves.Add(new TransformCurve { path = path, kind = kind, c = c }); m_Length = -1f; }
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
		public Animation() { s_All.Add(this); }
		internal override void DestroyNow() { s_All.Remove(this); base.DestroyNow(); }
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
				Debug.LogWarning($"[Animation] '{gameObject.name}': no clip '{name}' (has {m_States.Count}: {string.Join(",", m_States.Take(12).Select(x => x.m_Name))})");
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
		internal static void TickAll(float dt)
		{
			foreach (var a in s_All.ToArray())
			{
				if (!a || !a.m_Enabled || !a.gameObject.activeInHierarchy || a.gameObject.m_IsPrefabAsset) continue;
				// Unity: playAutomatically plays the default clip when the Animation starts (bay7's crane 'cran_anim')
				if (a.playAutomatically && a.m_DefaultClip != null && s_AutoPlayed.Add(a) && !a.isPlaying) a.Play();
				a.Tick(dt);
			}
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
		Transform Resolve(string path) { if (!m_PathCache.TryGetValue(path, out var t) || !t) { t = path == "" ? transform : transform.Find(path); m_PathCache[path] = t; } return t; }
		bool Mixes(AnimationState s, Transform t)
		{
			if (s.m_Mixing.Count == 0) return true;
			for (var x = t; x != null; x = x.parent) { if (s.m_Mixing.Contains(x)) return x == t || s.m_MixingRecursive; }
			return false;
		}
		class Acc { public Vector3 pos; public Vector4 rot; public Vector3 scl; public float wp, wr, ws; public Quaternion firstRot; public bool hasRot; }
		void Apply()
		{
			var active = m_States.Where(s => s.m_Enabled && s.m_Weight > 0f && s.m_Clip != null).ToList();
			if (active.Count == 0) return;
			var acc = new Dictionary<(Transform, int), Acc>();
			var consumed = new Dictionary<(Transform, int), float>();
			// Unity: layers from highest to lowest; each layer gets the weight left over by higher layers. Additive layers are
			// applied on top of that result afterwards (they don't consume weight).
			foreach (var layerGroup in active.Where(s => s.blendMode != AnimationBlendMode.Additive).GroupBy(s => s.layer).OrderByDescending(g => g.Key))
			{
				var layerAdds = new Dictionary<(Transform, int), (float wsum, List<(AnimationState s, Vector4 v)> vals)>();
				foreach (var s in layerGroup)
				{
					float t = WrapTime(s.m_Time, s.length, s.EffectiveWrap);
					foreach (var tc in s.m_Clip.m_Curves)
					{
						var tr = Resolve(tc.path); if (tr == null || !Mixes(s, tr)) continue;
						var v = new Vector4(tc.c[0]?.Evaluate(t) ?? 0, tc.c[1]?.Evaluate(t) ?? 0, tc.c[2]?.Evaluate(t) ?? 0, tc.c.Length > 3 ? tc.c[3]?.Evaluate(t) ?? 0 : 0);
						if (tc.kind == 1) v = v.normalized;
						var key = (tr, tc.kind);
						if (!layerAdds.TryGetValue(key, out var e)) e = (0f, new());
						e.vals.Add((s, v)); e.wsum += s.m_Weight; layerAdds[key] = e;
					}
				}
				foreach (var kv in layerAdds)
				{
					float left = 1f - (consumed.TryGetValue(kv.Key, out var c) ? c : 0f); if (left <= 0f) continue;
					float norm = kv.Value.wsum > 1f ? 1f / kv.Value.wsum : 1f;
					if (!acc.TryGetValue(kv.Key, out var a)) acc[kv.Key] = a = new Acc();
					float used = 0f;
					foreach (var (s, v) in kv.Value.vals)
					{
						float w = s.m_Weight * norm * left; used += w;
						if (kv.Key.Item2 == 0) { a.pos += (Vector3)v * w; a.wp += w; }
						else if (kv.Key.Item2 == 2) { a.scl += (Vector3)v * w; a.ws += w; }
						else
						{
							var q = new Quaternion(v.x, v.y, v.z, v.w);
							Vector4 vv = v;
							if (!a.hasRot) { a.firstRot = q; a.hasRot = true; } else if (Quaternion.Dot(a.firstRot, q) < 0f) vv = -v;
							a.rot += vv * w; a.wr += w;
						}
					}
					consumed[kv.Key] = (consumed.TryGetValue(kv.Key, out var c2) ? c2 : 0f) + used;
				}
			}
			foreach (var kv in acc)
			{
				var tr = kv.Key.Item1; var a = kv.Value;
				switch (kv.Key.Item2)
				{
					case 0: tr.localPosition = a.wp >= 1f - 1e-5f ? a.pos : a.pos + tr.localPosition * (1f - a.wp); break;
					case 2: tr.localScale = a.ws >= 1f - 1e-5f ? a.scl : a.scl + tr.localScale * (1f - a.ws); break;
					case 1:
					{
						Vector4 r = a.rot;
						if (a.wr < 1f - 1e-5f) { var cur = tr.localRotation; var cv = new Vector4(cur.x, cur.y, cur.z, cur.w); if (Vector4.Dot(cv, r) < 0) cv = -cv; r += cv * (1f - a.wr); }
						r = r.normalized; tr.localRotation = new Quaternion(r.x, r.y, r.z, r.w); break;
					}
				}
			}
			// AnimationBlendMode.Additive: the layer's pose relative to its own first frame, added on top of the blended result.
			// CW authors its "Attack_Shot"/"Hit_Body" additive clips from the standing pose (their frame 0 equals the Wait
			// pose for the same bones), which is how Unity's legacy additive layers are written: value(t) - value(0).
			foreach (var s in active.Where(x => x.blendMode == AnimationBlendMode.Additive))
			{
				float t = WrapTime(s.m_Time, s.length, s.EffectiveWrap);
				foreach (var tc in s.m_Clip.m_Curves)
				{
					var tr = Resolve(tc.path); if (tr == null || !Mixes(s, tr)) continue;
					var v0 = new Vector4(tc.c[0]?.Evaluate(0f) ?? 0, tc.c[1]?.Evaluate(0f) ?? 0, tc.c[2]?.Evaluate(0f) ?? 0, tc.c.Length > 3 ? tc.c[3]?.Evaluate(0f) ?? 0 : 0);
					var v = new Vector4(tc.c[0]?.Evaluate(t) ?? 0, tc.c[1]?.Evaluate(t) ?? 0, tc.c[2]?.Evaluate(t) ?? 0, tc.c.Length > 3 ? tc.c[3]?.Evaluate(t) ?? 0 : 0);
					if (tc.kind == 0) tr.localPosition += ((Vector3)v - (Vector3)v0) * s.m_Weight;
					else if (tc.kind == 2) tr.localScale += ((Vector3)v - (Vector3)v0) * s.m_Weight;
					else
					{
						var d = new Quaternion(v.x, v.y, v.z, v.w) * Quaternion.Inverse(new Quaternion(v0.x, v0.y, v0.z, v0.w));
						if (Quaternion.Dot(d, Quaternion.identity) < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
						tr.localRotation = tr.localRotation * Quaternion.Slerp(Quaternion.identity, d, s.m_Weight);
					}
				}
			}
		}
	}
}
