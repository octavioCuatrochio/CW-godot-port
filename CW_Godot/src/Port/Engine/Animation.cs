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
		internal sealed class TransformCurve
		{
			public string path; public int kind; /*0 pos,1 rot,2 scale*/ public AnimationCurve[] c;
		}
		internal readonly List<TransformCurve> m_Curves = new();
		internal readonly List<(string path, Type type, string prop, AnimationCurve curve)> m_Floats = new();
		internal readonly List<AnimationEvent> m_Events = new();
		float m_Length = -1f;
		public float length { get { if (m_Length < 0) m_Length = m_Curves.SelectMany(c => c.c).Concat(m_Floats.Select(f => f.curve)).Where(c => c.length > 0).Select(c => c[c.length - 1].time).DefaultIfEmpty(0f).Max(); return m_Length; } }
		public float frameRate { get; set; } = 30f;
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public Bounds localBounds { get; set; }
		public void AddEvent(AnimationEvent evt) => m_Events.Add(evt);
		internal void AddTransformCurve(string path, int kind, AnimationCurve[] c) { m_Curves.Add(new TransformCurve { path = path, kind = kind, c = c }); m_Length = -1f; m_Bake = null; }

		// ------------------------------------------------------------ sampling (REWRITE.md "Baked clips")
		/// the exact Unity value of a transform curve at t (AnimationCurve.Evaluate per component); the reference path
		internal Vector4 Sample(TransformCurve tc, float t)
			=> new Vector4(Comp(tc, 0, t), Comp(tc, 1, t), Comp(tc, 2, t), tc.c.Length > 3 ? Comp(tc, 3, t) : 0f);
		static float Comp(TransformCurve tc, int i, float t) { var c = tc.c[i]; return c == null ? 0f : c.Evaluate(t); }
		/// the clip baked for the pose pipeline (built on the main thread, read by job threads)
		ClipBake m_Bake;
		internal ClipBake Bake => m_Bake ??= ClipBake.Build(this);
		internal bool IsBaked => m_Bake != null;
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
		internal AnimationRig.Bind m_Bind; internal int m_MixVer;   // REWRITE.md "Animation rig": the clip's curves bound to the rig
		// REWRITE.md "Baked clips": the clip sampled at the state's time (and at 0, the additive base), reused while unchanged
		float[] m_Buf, m_Buf0; ClipBake m_BufBake, m_Buf0Bake; float m_BufT = float.NaN;
		internal float[] SampleBuffer(ClipBake b, float t)
		{
			if (!ReferenceEquals(m_BufBake, b)) { m_Buf = b.NewBuffer(); m_BufBake = b; m_BufT = float.NaN; }
			if (!(t == m_BufT)) { b.Sample(t, m_Buf); m_BufT = t; }
			return m_Buf;
		}
		internal float[] SampleBuffer0(ClipBake b)
		{
			if (!ReferenceEquals(m_Buf0Bake, b)) { m_Buf0 = b.NewBuffer(); b.Sample(0f, m_Buf0); m_Buf0Bake = b; }
			return m_Buf0;
		}
		public bool enabled { get => m_Enabled; set => m_Enabled = value; }
		public float weight { get => m_Weight; set => m_Weight = value; }
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public float time { get => m_Time; set => m_Time = value; }
		public float normalizedTime { get => length > 0 ? m_Time / length : 0f; set => m_Time = value * length; }
		public float speed { get; set; } = 1f;
		public float length => m_Clip?.length ?? 0f;
		public int layer { get; set; }
		public AnimationClip clip => m_Clip;
		public string name { get => m_Name; set => m_Name = value; }
		public AnimationBlendMode blendMode { get; set; } = AnimationBlendMode.Blend;
		public void AddMixingTransform(Transform mix) => AddMixingTransform(mix, true);
		public void AddMixingTransform(Transform mix, bool recursive) { m_Mixing.Add(mix); m_MixingRecursive = recursive; m_MixVer++; }
		// REWRITE.md: the state's sampled curve values at its current time (and at time 0, the additive base), reused while
		// the clip and the time are unchanged (held / clamped poses). Sampling is a pure function of (curve, time), so a hit
		// is the same bits. Owned by this state, i.e. by the one thread evaluating its Animation.
		Vector4[] m_SmpV, m_Smp0V; int[] m_SmpOk, m_Smp0Ok; int m_SmpGen = 1, m_Smp0Gen = 1; float m_SmpT = float.NaN; AnimationClip m_SmpClip, m_Smp0Clip;
		/// CW_JOBS_VERIFY: the serial re-evaluation samples everything afresh (main thread, between jobs)
		internal static bool s_BypassCache;
		internal Vector4 SampleAt(int ci, AnimationClip.TransformCurve tc, float t)
		{
			var clip = m_Clip; int n = clip.m_Curves.Count;
			if (s_BypassCache) return clip.Sample(tc, t);
			if (!ReferenceEquals(m_SmpClip, clip) || m_SmpV == null || m_SmpV.Length != n || !(t == m_SmpT))
			{
				if (m_SmpV == null || m_SmpV.Length != n) { m_SmpV = new Vector4[n]; m_SmpOk = new int[n]; }
				m_SmpClip = clip; m_SmpT = t; m_SmpGen++;
			}
			if (m_SmpOk[ci] == m_SmpGen) return m_SmpV[ci];
			var v = clip.Sample(tc, t); m_SmpV[ci] = v; m_SmpOk[ci] = m_SmpGen; return v;
		}
		internal Vector4 SampleAt0(int ci, AnimationClip.TransformCurve tc)
		{
			var clip = m_Clip; int n = clip.m_Curves.Count;
			if (s_BypassCache) return clip.Sample(tc, 0f);
			if (!ReferenceEquals(m_Smp0Clip, clip) || m_Smp0V == null || m_Smp0V.Length != n)
			{
				if (m_Smp0V == null || m_Smp0V.Length != n) { m_Smp0V = new Vector4[n]; m_Smp0Ok = new int[n]; }
				m_Smp0Clip = clip; m_Smp0Gen++;
			}
			if (m_Smp0Ok[ci] == m_Smp0Gen) return m_Smp0V[ci];
			var v = clip.Sample(tc, 0f); m_Smp0V[ci] = v; m_Smp0Ok[ci] = m_Smp0Gen; return v;
		}
		internal WrapMode EffectiveWrap => wrapMode != WrapMode.Default ? wrapMode : m_Clip != null && m_Clip.wrapMode != WrapMode.Default ? m_Clip.wrapMode : m_Owner.wrapMode;
	}
	public class TrackedReference { public static implicit operator bool(TrackedReference o) => o != null; }

	public sealed class Animation : Behaviour, IEnumerable
	{
		static readonly List<Animation> s_All = new();
		internal readonly List<AnimationState> m_States = new();
		internal AnimationClip m_DefaultClip;
		internal Godot.Node m_Host;   // REWRITE 3.5b: its clock node (CW.Port.AnimationHost)
		// REWRITE.md "Animation rig"; owner-checked: ObjectCloner copies this field into a clone, which then builds its own
		AnimationRig m_Rig; internal AnimationRig Rig => m_Rig != null && m_Rig.Owner == this ? m_Rig : (m_Rig = new AnimationRig(this));
		public Animation() { s_All.Add(this); }
		internal override void DestroyNow() { s_All.Remove(this); CW.Port.AnimationHost.Detach(this); base.DestroyNow(); }
		public AnimationClip clip { get => m_DefaultClip; set => m_DefaultClip = value; }
		public bool playAutomatically { get; set; } = true;
		public WrapMode wrapMode { get; set; } = WrapMode.Default;
		public bool animatePhysics { get; set; }
		public AnimationCullingType cullingType { get; set; }
		public Bounds localBounds { get; set; }
		public bool isPlaying => m_States.Any(s => s.m_Enabled);
		public AnimationState this[string name] => m_States.FirstOrDefault(s => s.m_Name == name);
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
		public void Sample() { AnimationBatch.Flush(); Apply(); }

		// ------------------------------------------------------------ evaluation
		static readonly HashSet<Animation> s_AutoPlayed = new();
		/// Animations whose host node Godot did not process this frame (added during this frame's process pass): Unity
		/// updated every live Animation after Update, including ones created earlier in the same frame
		// perf (HOTSPOTS H09): the snapshots below (Animations created or states added while iterating are not visited, as with
		// the ToArray copies they replace) live in reused lists; Tick may nest through events, so its lists come from a pool
		static readonly List<Animation> s_CatchUpSnap = new();
		static readonly Stack<List<AnimationState>> s_StatePool = new();
		internal static void CatchUp()
		{
			s_CatchUpSnap.Clear(); s_CatchUpSnap.AddRange(s_All);
			try { for (int i = 0; i < s_CatchUpSnap.Count; i++) { var a = s_CatchUpSnap[i]; if (a) a.HostTick(CW.Port.GameTime.deltaTime); } }
			finally { s_CatchUpSnap.Clear(); }
			AnimationBatch.Flush();
		}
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
			var snap = s_StatePool.Count > 0 ? s_StatePool.Pop() : new List<AnimationState>();
			snap.AddRange(m_States);
			try { TickStates(snap, dt); }
			finally { snap.Clear(); s_StatePool.Push(snap); }
		}
		void TickStates(List<AnimationState> snap, float dt)
		{
			foreach (var s in snap)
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
					// Once: sample last frame then stop (REWRITE.md: earlier deferred poses first, as Unity applied them before)
					s.m_Time = s.speed >= 0 ? len : 0f; AnimationBatch.Flush(); Apply(); StopState(s);
				}
			}
			// REWRITE.md: the pose is evaluated with the other Animations of this frame on the job threads and written back
			// in this same order (AnimationBatch); Unity's per-Animation order is kept for everything with side effects
			bool culled = Culled();
			if (CW.CWBoot.DebugMode) AnimationBatch.Census(this, culled);
			if (!culled) AnimationBatch.Defer(this);
		}

		// ---- Unity's legacy Animation.cullingType: BasedOnRenderers skips the pose when none of the object's renderers is
		// in any camera's view (state times and events still advance; the last pose stays, so nothing snaps to a bind pose).
		// Only while a camera renders (never on a dedicated server), and objects without renderers keep animating
		// (server-side hitboxes). The view test uses the game's Camera (pose as CameraBridge gives it, field of view,
		// aspect, clip planes, culling mask): the Unity Camera's own Godot node is not the one that renders, so the earlier
		// test against it found no camera and culled nothing. Margin (user request: no stale pose popping into view): the
		// view is widened by CullMarginDeg on every side and the bounds by a metre, so a character is posed before it
		// enters the screen, also on a fast turn (the camera moves after the animation step).
		const float CullMarginDeg = 20f;
		struct CullView { public Godot.Transform3D inv; public float tanX, tanY, near, far; public int mask; }
		List<Renderer> m_CullRenderers; int m_CullScan = -1000;
		static int s_FrustumFrame = -1; static readonly List<CullView> s_Views = new();
		static void BuildViews()
		{
			s_Views.Clear();
			foreach (var c in Camera.AllList)
			{
				if (!Camera.IsActiveCamera(c) || c.cullingMask == 0) continue;
				if (c.orthographic) { s_Views.Clear(); s_Views.Add(new CullView { mask = -1, far = -1f }); return; }   // not handled: animate everything
				var t = c.transform;
				var xf = new Godot.Transform3D(new Godot.Basis(t.GodotRotation.Normalized()) * CW.Port.UnitySpace.LookFlip, t.GodotPosition);
				float halfY = Mathf.Clamp(c.fieldOfView * 0.5f + CullMarginDeg, 1f, 89f) * Mathf.Deg2Rad;
				float tanY = Mathf.Tan(halfY), aspect = c.aspect > 0f ? c.aspect : 1f;
				float halfX = Mathf.Clamp(Mathf.Atan(Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg + CullMarginDeg, 1f, 89f) * Mathf.Deg2Rad;
				s_Views.Add(new CullView { inv = xf.AffineInverse(), tanX = Mathf.Tan(halfX), tanY = tanY, near = c.nearClipPlane, far = c.farClipPlane, mask = c.cullingMask });
			}
		}
		/// Godot space, camera looking along -Z: the sphere around the box against the widened view
		static bool InView(in CullView v, Godot.Aabb box)
		{
			if (v.far < 0f) return true;
			var p = v.inv * box.GetCenter();
			float r = box.Size.Length() * 0.5f, z = -p.Z;
			if (z + r < 0f || z - r > v.far) return false;   // behind the camera / beyond the far plane
			if (z <= r) return true;   // around the camera
			return Math.Abs(p.X) - r <= z * v.tanX && Math.Abs(p.Y) - r <= z * v.tanY;
		}
		bool Culled()
		{
			if (cullingType != AnimationCullingType.BasedOnRenderers) return false;
			// HOTSPOTS S01: a dedicated server renders nothing, but its players' hit boxes are posed by these Animations; it
			// animates everything, as it did before culling worked (a camera object on the server culled a model)
			if (CW.CWBoot.Dedicated) return false;
			int f = CW.Port.GameTime.frameCount;
			if (s_FrustumFrame != f) { s_FrustumFrame = f; BuildViews(); }
			if (s_Views.Count == 0) return false;
			if (m_CullRenderers == null || f - m_CullScan > 60) { m_CullRenderers ??= new(); m_CullRenderers.Clear(); m_CullRenderers.AddRange(GetComponentsInChildren<Renderer>(true)); m_CullScan = f; }
			AnimationBatch.FlushIfMoves(m_CullRenderers);   // REWRITE.md: a deferred pose that moves these renderers is written first
			bool any = false;
			foreach (var r in m_CullRenderers)
			{
				if (!r || !r.isVisible || r.m_Godot is not Godot.VisualInstance3D vi || !Godot.GodotObject.IsInstanceValid(vi) || !vi.IsInsideTree()) continue;
				any = true;
				var box = (vi.GlobalTransform * vi.GetAabb()).Grow(1f);   // margin: skinned bounds follow the bind pose
				int bit = 1 << (r.gameObject.layer & 31);
				foreach (var v in s_Views) if ((v.mask & bit) != 0 && InView(v, box)) return false;
			}
			return any;
		}
		void FireEvents(AnimationState s, float from, float to)
		{
			if (s.m_Clip == null || s.m_Clip.m_Events.Count == 0) return;
			foreach (var e in s.m_Clip.m_Events) if (e.time > from && e.time <= to) { AnimationBatch.Flush(); e.animationState = s; UnityRuntime.SendMessage(gameObject, e.functionName, e.stringParameter != "" ? e.stringParameter : e.objectReferenceParameter != null ? e.objectReferenceParameter : e.floatParameter != 0 ? (object)e.floatParameter : e.intParameter, false); }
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
		/// perf: each clip's curves resolved to Transforms once (a destroyed or missing entry is resolved again, as Resolve does)
		readonly Dictionary<AnimationClip, Transform[]> m_CurveTr = new();
		internal Transform[] CurveTransforms(AnimationClip c)
		{
			if (!m_CurveTr.TryGetValue(c, out var a) || a.Length != c.m_Curves.Count) m_CurveTr[c] = a = new Transform[c.m_Curves.Count];
			return a;
		}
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
