using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
	/// The player loop. One instance lives as a Godot autoload (see CWBoot). Order per frame follows Unity 4:
	/// Awake/OnEnable (on creation) -> Start (before first Update) -> FixedUpdate* -> Update -> yield null/WaitForSeconds
	/// coroutines & Invoke -> Animation -> LateUpdate -> transforms to Godot -> OnGUI (driven by GUI root) -> WaitForEndOfFrame.
	public static class UnityRuntime
	{
		const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		static readonly HashSet<GameObject> s_Objects = new();
		static readonly List<MonoBehaviour> s_Behaviours = new();
		static readonly List<MonoBehaviour> s_PendingStart = new();
		static readonly HashSet<MonoBehaviour> s_Started = new();
		internal static bool HasStarted(MonoBehaviour mb) => s_Started.Contains(mb);
		static readonly HashSet<MonoBehaviour> s_Awoken = new();
		static readonly List<Object> s_DestroyQueue = new();
		static readonly List<(Object obj, float at)> s_DelayedDestroy = new();
		static readonly HashSet<Transform> s_DirtyTransforms = new();
		static readonly Dictionary<(Type, string), MethodInfo> s_Methods = new();
		internal static Godot.Node3D WorldRoot;
		internal static Godot.Node GodotRoot;
		static Type[] s_AllTypes;

		public static IEnumerable<MonoBehaviour> Behaviours => s_Behaviours;

		internal static MethodInfo Method(Type t, string name)
		{
			if (!s_Methods.TryGetValue((t, name), out var m))
			{
				for (var tt = t; tt != null && m == null; tt = tt.BaseType)
					m = tt.GetMethods(BF | BindingFlags.DeclaredOnly).FirstOrDefault(x => x.Name == name);
				s_Methods[(t, name)] = m;
			}
			return m;
		}
		internal static void Call(Object target, string name, params object[] args)
		{
			var m = Method(target.GetType(), name);
			if (m == null) return;
			var ps = m.GetParameters();
			object[] a = ps.Length == 0 ? null : (args != null && args.Length == ps.Length ? args : ps.Select((p, i) => args != null && i < args.Length ? args[i] : (p.HasDefaultValue ? p.DefaultValue : null)).ToArray());
			try
			{
				var r = m.Invoke(target, a);
				if (r is IEnumerator e && target is MonoBehaviour mb) StartCoroutine(mb, e, name);
			}
			catch (TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
		}

		public static Type ResolveType(string name)
		{
			s_AllTypes ??= AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } }).ToArray();
			return s_AllTypes.FirstOrDefault(t => t.FullName == name) ?? s_AllTypes.FirstOrDefault(t => t.Name == name);
		}

		// ---------------------------------------------------------------- registry
		internal static void Register(GameObject go) { s_Objects.Add(go); }
		internal static void Unregister(GameObject go) { s_Objects.Remove(go); }
		internal static void OnComponentAdded(Component c)
		{
			if (c is MonoBehaviour mb)
			{
				s_Behaviours.Add(mb);
				if (!c.gameObject.m_IsPrefabAsset && c.gameObject.activeInHierarchy) AwakeAndEnable(mb);
			}
			ComponentHooks.OnAdded(c);
		}
		internal static void RegisterBehaviour(MonoBehaviour mb) { if (!s_Behaviours.Contains(mb)) s_Behaviours.Add(mb); }
		internal static void ComponentReady(Component c) => ComponentHooks.OnAdded(c);
		internal static void AwakeAndEnable(MonoBehaviour mb)
		{
			if (s_Awoken.Add(mb)) Call(mb, "Awake");
			if (mb.m_Enabled && mb.gameObject.activeInHierarchy) { Call(mb, "OnEnable"); if (!s_Started.Contains(mb) && !s_PendingStart.Contains(mb)) s_PendingStart.Add(mb); }
		}
		internal static void OnComponentDestroyed(Component c)
		{
			if (c is MonoBehaviour mb)
			{
				if (mb.m_Enabled && mb.gameObject.activeInHierarchy && s_Awoken.Contains(mb)) Call(mb, "OnDisable");
				if (s_Awoken.Contains(mb)) Call(mb, "OnDestroy");
				CancelInvoke(mb, null); StopCoroutines(mb, null);
				s_Behaviours.Remove(mb); s_PendingStart.Remove(mb); s_Started.Remove(mb); s_Awoken.Remove(mb);
			}
			ComponentHooks.OnDestroyed(c);
		}
		internal static void OnEnabledChanged(Behaviour b)
		{
			if (b is MonoBehaviour mb && b.gameObject.activeInHierarchy && !b.gameObject.m_IsPrefabAsset)
			{
				if (!s_Awoken.Contains(mb)) { AwakeAndEnable(mb); return; }
				if (b.m_Enabled) { Call(mb, "OnEnable"); if (!s_Started.Contains(mb) && !s_PendingStart.Contains(mb)) s_PendingStart.Add(mb); }
				else Call(mb, "OnDisable");
			}
		}
		/// activeInHierarchy of `go` changed: notify it and every descendant that is itself active (an inactive child keeps
		/// its whole subtree out, as in Unity)
		internal static void PropagateActive(GameObject go, bool active)
		{
			void Walk(Transform t)
			{
				if (t != go.transform && !t.gameObject.m_ActiveSelf) return;
				ActiveChangedSingle(t.gameObject, active);
				foreach (var c in t.m_Children.ToArray()) Walk(c);
			}
			Walk(go.transform);
		}
		internal static void ActiveChangedSingle(GameObject g, bool active)
		{
			foreach (var c in g.m_Components.ToArray())
			{
				c.OnActiveChanged(active);
				if (c is MonoBehaviour mb && !g.m_IsPrefabAsset)
				{
					if (active) AwakeAndEnable(mb);
					else if (mb.m_Enabled && s_Awoken.Contains(mb)) { Call(mb, "OnDisable"); StopCoroutines(mb, null); }
				}
			}
		}
		internal static void OnReparented(Transform t) => ComponentHooks.OnReparented(t);
		internal static void MarkTransformDirty(Transform t) { s_DirtyTransforms.Add(t); }

		internal static void QueueDestroy(Object o) { if (!s_DestroyQueue.Contains(o)) s_DestroyQueue.Add(o); }
		internal static void DelayDestroy(Object o, float t) { s_DelayedDestroy.Add((o, Time.time + t)); }

		public static GameObject FindGameObject(string name)
		{
			if (name.Contains('/'))
			{
				string[] parts = name.TrimStart('/').Split('/', 2);
				foreach (var g in s_Objects) if (!g.m_Destroyed && g.transform.parent == null && g.name == parts[0] && g.activeInHierarchy) { var t = parts.Length > 1 ? g.transform.Find(parts[1]) : g.transform; if (t != null && t.gameObject.activeInHierarchy) return t.gameObject; }
				return null;
			}
			foreach (var g in s_Objects) if (!g.m_Destroyed && !g.m_IsPrefabAsset && g.name == name && g.activeInHierarchy) return g;
			return null;
		}
		public static IEnumerable<GameObject> FindGameObjectsWithTag(string tag) => s_Objects.Where(g => !g.m_Destroyed && !g.m_IsPrefabAsset && g.m_Tag == tag && g.activeInHierarchy);
		public static Object[] FindObjectsOfType(Type type, bool includeInactive = false)
		{
			if (typeof(GameObject).IsAssignableFrom(type)) return s_Objects.Where(g => !g.m_Destroyed && !g.m_IsPrefabAsset && (includeInactive || g.activeInHierarchy)).ToArray();
			var found = s_Objects.Where(g => !g.m_Destroyed && !g.m_IsPrefabAsset && (includeInactive || g.activeInHierarchy))
				.SelectMany(g => g.m_Components).Where(c => !c.m_Destroyed && type.IsInstanceOfType(c)).ToArray();
			// Unity returns an array whose runtime element type is the requested type (game code casts to T[])
			var arr = (Object[])Array.CreateInstance(typeof(Object).IsAssignableFrom(type) ? type : typeof(Object), found.Length);
			for (int i = 0; i < found.Length; i++) arr[i] = found[i];
			return arr;
		}
		internal static GameObject CreatePrimitive(PrimitiveType type) { var g = new GameObject(type.ToString()); ComponentHooks.MakePrimitive(g, type); return g; }

		// ---------------------------------------------------------------- Instantiate (deep clone of the Unity object graph)
		internal static Object Instantiate(Object original, Vector3? pos, Quaternion? rot)
		{
			if ((object)original == null) throw new ArgumentException("The thing you want to instantiate is null.");
			GameObject srcGo = original is GameObject g ? g : original is Component c ? c.gameObject : null;
			if (srcGo == null) return ObjectCloner.CloneAsset(original);
			GameObject clone = ObjectCloner.CloneHierarchy(srcGo, pos, rot);
			if (original is Component oc) return clone.m_Components[srcGo.m_Components.IndexOf(oc)];
			return clone;
		}

		// ---------------------------------------------------------------- Invoke
		class InvokeEntry { public MonoBehaviour target; public string method; public float at; public float repeat; }
		static readonly List<InvokeEntry> s_Invokes = new();
		internal static void Invoke(MonoBehaviour mb, string method, float time, float repeat) => s_Invokes.Add(new InvokeEntry { target = mb, method = method, at = Time.time + time, repeat = repeat });
		internal static void CancelInvoke(MonoBehaviour mb, string method) => s_Invokes.RemoveAll(e => e.target == (object)mb && (method == null || e.method == method));
		internal static bool IsInvoking(MonoBehaviour mb, string method) => s_Invokes.Any(e => e.target == (object)mb && (method == null || e.method == method));

		// ---------------------------------------------------------------- Coroutines
		static readonly List<Coroutine> s_Coroutines = new();
		internal static Coroutine StartCoroutine(MonoBehaviour owner, IEnumerator routine, string name)
		{
			var co = new Coroutine { routine = routine, name = name, owner = owner };
			StepCoroutine(co, first: true);
			if (!co.done) s_Coroutines.Add(co);
			return co;
		}
		internal static void StopCoroutines(MonoBehaviour mb, string name) { foreach (var c in s_Coroutines.Where(c => c.owner == (object)mb && (name == null || c.name == name))) c.done = true; }
		internal static void StopCoroutine(MonoBehaviour mb, IEnumerator e) { foreach (var c in s_Coroutines.Where(c => c.routine == e)) c.done = true; }
		internal static void StopCoroutine(MonoBehaviour mb, Coroutine co) { if (co != null) co.done = true; }
		class Waiter { public float until; public Coroutine waitFor; public object other; public bool endOfFrame; public bool fixedUpdate; }
		static readonly Dictionary<Coroutine, Waiter> s_Wait = new();
		static void StepCoroutine(Coroutine co, bool first = false)
		{
			if (co.done) return;
			if ((object)co.owner == null || co.owner.m_Destroyed) { co.done = true; return; }
			bool more;
			try { more = co.routine.MoveNext(); }
			catch (Exception ex) { Debug.LogException(ex); co.done = true; return; }
			if (!more) { co.done = true; s_Wait.Remove(co); return; }
			object y = co.routine.Current;
			var w = new Waiter();
			switch (y)
			{
				case null: break;
				case WaitForSeconds ws: w.until = Time.time + ws.m_Seconds; break;
				case WaitForEndOfFrame: w.endOfFrame = true; break;
				case WaitForFixedUpdate: w.fixedUpdate = true; break;
				case Coroutine c2: w.waitFor = c2; break;
				case IEnumerator nested: w.waitFor = StartCoroutine(co.owner, nested, null); break;
				default: w.other = y; break; // WWW, AsyncOperation...
			}
			s_Wait[co] = w;
		}
		static bool Ready(Coroutine co, bool endOfFrame)
		{
			if (!s_Wait.TryGetValue(co, out var w)) return !endOfFrame;
			if (w.endOfFrame) return endOfFrame;
			if (endOfFrame) return false;
			if (w.waitFor != null) return w.waitFor.done;
			if (w.other is WWW www) return www.isDone;
			if (w.other is AsyncOperation ao) return ao.isDone;
			return Time.time >= w.until;
		}
		static void RunCoroutines(bool endOfFrame)
		{
			foreach (var co in s_Coroutines.ToArray())
			{
				if (co.done) continue;
				if (!co.owner || !co.owner.gameObject.activeInHierarchy) continue;
				if (Ready(co, endOfFrame)) StepCoroutine(co);
			}
			s_Coroutines.RemoveAll(c => c.done);
		}

		// ---------------------------------------------------------------- frame
		static float s_FixedAccum;
		internal static event Action BeforeUpdate, AfterLateUpdate, Physics;
		internal static void Frame(double delta)
		{
			Time.Advance((float)delta);
			// Start for scripts enabled since last frame
			while (s_PendingStart.Count > 0)
			{
				var list = s_PendingStart.ToArray(); s_PendingStart.Clear();
				foreach (var mb in list) if (mb && mb.m_Enabled && mb.gameObject.activeInHierarchy && s_Started.Add(mb)) Call(mb, "Start");
			}
			// FixedUpdate steps
			s_FixedAccum += Time.deltaTime;
			int steps = 0;
			while (s_FixedAccum >= Time.fixedDeltaTime && steps < 8)
			{
				s_FixedAccum -= Time.fixedDeltaTime; steps++;
				Time.inFixedTimeStep = true; Time.fixedTime += Time.fixedDeltaTime; Time.fixedUnscaledTime += Time.fixedDeltaTime;
				ForEachActive("FixedUpdate");
				Physics?.Invoke();
				Time.inFixedTimeStep = false;
			}
			NetTransport.Pump();   // Unity: incoming network messages before Update
			BeforeUpdate?.Invoke();
			ForEachActive("Update");
			// Invokes
			foreach (var e in s_Invokes.ToArray())
			{
				if (!s_Invokes.Contains(e) || Time.time < e.at) continue;
				if (!e.target) { s_Invokes.Remove(e); continue; }
				if (e.repeat >= 0f) e.at += e.repeat <= 0f ? 0f : e.repeat; else s_Invokes.Remove(e);
				if (e.target.isActiveAndEnabled || e.repeat < 0f) Call(e.target, e.method);
			}
			RunCoroutines(false);
			Animation.TickAll(Time.deltaTime);
			ParticleSystem.TickAll(Time.deltaTime);
			ForEachActive("LateUpdate");
			Network.SendStates();
			AfterLateUpdate?.Invoke();
			FlushTransforms();
		}
		internal static void EndOfFrame()
		{
			RunCoroutines(true);
			foreach (var d in s_DelayedDestroy.ToArray()) if (Time.time >= d.at) { s_DelayedDestroy.Remove(d); QueueDestroy(d.obj); }
			foreach (var o in s_DestroyQueue.ToArray()) o.DestroyNow();
			s_DestroyQueue.Clear();
			Input.EndFrame();
		}
		internal static void FlushTransforms()
		{
			if (s_DirtyTransforms.Count == 0) return;
			foreach (var t in s_DirtyTransforms) if (!t.m_Destroyed) t.PushToGodot();
			s_DirtyTransforms.Clear();
		}
		static void ForEachActive(string message)
		{
			foreach (var mb in s_Behaviours.ToArray())
			{
				if (!mb.m_Enabled || mb.m_Destroyed || mb.gameObject.m_IsPrefabAsset || !s_Started.Contains(mb) || !mb.gameObject.activeInHierarchy) continue;
				var m = Method(mb.GetType(), message);
				if (m == null) continue;
				try { m.Invoke(mb, null); } catch (TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
			}
		}
		/// Unity: SendMessage calls the method on every MonoBehaviour of the object (disabled components included); with
		/// RequireReceiver a miss logs "SendMessage: object <name> doesn't have receiver for message \"<method>\"". The message
		/// text is not in the client's binaries (engine-side, Unity 4.1), so it is Unity's documented wording.
		internal static int SendMessage(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			foreach (var c in go.m_Components.ToArray())
				if (c is MonoBehaviour mb && Method(mb.GetType(), method) is MethodInfo m)
				{
					hits++;
					try
					{
						var r = m.Invoke(mb, m.GetParameters().Length == 0 ? null : new[] { value });
						if (r is IEnumerator e) StartCoroutine(mb, e, method);
					}
					catch (TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
				}
			if (hits == 0 && require) Debug.LogError($"SendMessage: object {go.name} doesn't have receiver for message \"{method}\"");
			return hits;
		}
		/// SendMessageUpwards: the object and every ancestor (one error if nobody received it).
		internal static void SendMessageUp(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			for (var t = go.transform; t != null; t = t.parent) hits += SendMessage(t.gameObject, method, value, false);
			if (hits == 0 && require) Debug.LogError($"SendMessage: object {go.name} doesn't have receiver for message \"{method}\"");
		}
		/// BroadcastMessage: the object and all its descendants (one error if nobody received it).
		internal static void BroadcastMessage(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			foreach (var t in go.transform.SelfAndDescendants(true)) hits += SendMessage(t.gameObject, method, value, false);
			if (hits == 0 && require) Debug.LogError($"BroadcastMessage: object {go.name} doesn't have receiver for message \"{method}\"");
		}
		/// Application.Quit was called: Unity finishes the frame, then quits (handled by CWBoot after the frame).
		internal static bool QuitRequested;
		static bool s_Quitting;
		internal static bool IsQuitting => s_Quitting;
		/// Unity's quit sequence: OnApplicationQuit to every active behaviour, then every scene object is unloaded
		/// (OnDisable/OnDestroy), then the process ends. Runs once (window close, Application.Quit, --cw-quit).
		internal static void ApplicationQuit()
		{
			if (s_Quitting) return;
			s_Quitting = true;
			int behaviours = s_Behaviours.Count;
			BroadcastAll("OnApplicationQuit");
			int roots = 0;
			foreach (var g in s_Objects.ToArray())
				if (!g.m_Destroyed && !g.m_IsPrefabAsset && g.transform.parent == null)
				{ roots++; try { g.DestroyNow(); } catch (System.Exception ex) { Debug.LogException(ex); } }
			Godot.GD.Print($"[quit] OnApplicationQuit sent; unloaded {roots} root objects ({behaviours} behaviours before, {s_Behaviours.Count} after)");
		}
		/// Broadcast to all active behaviours (OnLevelWasLoaded, OnApplicationQuit, ...)
		internal static void BroadcastAll(string message, object arg = null) { foreach (var mb in s_Behaviours.ToArray()) if (mb && mb.gameObject.activeInHierarchy && Method(mb.GetType(), message) != null) Call(mb, message, arg); }
	}

	/// Hooks for built-in components that own Godot nodes (renderers, colliders, cameras, lights, audio).
	internal static partial class ComponentHooks
	{
		static partial void OnAddedImpl(Component c);
		static partial void OnDestroyedImpl(Component c);
		static partial void OnReparentedImpl(Transform t);
		static partial void MakePrimitiveImpl(GameObject g, PrimitiveType type);
		internal static void OnAdded(Component c) => OnAddedImpl(c);
		internal static void OnDestroyed(Component c) => OnDestroyedImpl(c);
		internal static void OnReparented(Transform t) => OnReparentedImpl(t);
		internal static void MakePrimitive(GameObject g, PrimitiveType type) => MakePrimitiveImpl(g, type);
	}
}
