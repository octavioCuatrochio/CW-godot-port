using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CW.Port
{
	/// The player loop. One instance lives as a Godot autoload (see CWBoot). Order per frame follows Unity 4:
	/// Awake/OnEnable (on creation) -> Start (before first Update) -> FixedUpdate* -> Update -> yield null/WaitForSeconds
	/// coroutines & Invoke -> Animation -> LateUpdate -> transforms to Godot -> OnGUI (driven by GUI root) -> WaitForEndOfFrame.
	public static class UnityRuntime
	{
		const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		static readonly HashSet<GameObject> s_Objects = new();
		/// live scene objects (not prefab templates, not destroyed): roots for Resources.UnloadUnusedAssets
		internal static IEnumerable<GameObject> LiveObjects() => s_Objects.Where(g => !g.m_Destroyed && !g.m_IsPrefabAsset).ToArray();
		static readonly List<MonoBehaviour> s_Behaviours = new();
		static readonly List<MonoBehaviour> s_PendingStart = new();
		static readonly HashSet<MonoBehaviour> s_Started = new();
		internal static bool HasStarted(MonoBehaviour mb) => s_Started.Contains(mb);
		static readonly HashSet<MonoBehaviour> s_Awoken = new();
		static readonly List<Object> s_DestroyQueue = new();
		static readonly List<(Object obj, float at)> s_DelayedDestroy = new();
		static readonly HashSet<Transform> s_DirtyBones = new();   // bone Transforms whose pose changed this frame
		static readonly Dictionary<(Type, string), MethodInfo> s_Methods = new();
		internal static Godot.Node3D WorldRoot;
		internal static Godot.Node GodotRoot;
		static Type[] s_AllTypes;

		public static IEnumerable<MonoBehaviour> Behaviours => s_Behaviours;

		static readonly Stack<List<Component>> s_SnapPool = new();
		static readonly Dictionary<MethodInfo, ParameterInfo[]> s_Params = new();
		/// m.GetParameters(), cached (read-only: callers must not change the array)
		internal static ParameterInfo[] Params(MethodInfo m) { if (!s_Params.TryGetValue(m, out var p)) s_Params[m] = p = m.GetParameters(); return p; }
		static int ParamCount(MethodInfo m) => Params(m).Length;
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
				if (r is CW.Port.Routine rt && target is MonoBehaviour mb) CW.Port.Routine.Start(mb, rt, name);
			}
			catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
		}

		public static Type ResolveType(string name)
		{
			s_AllTypes ??= AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return Type.EmptyTypes; } }).ToArray();
			if (name.StartsWith("UnityEngine.")) name = "CW.Port." + name.Substring(12);   // Unity's engine types are Port types (phase 5.10)
			return s_AllTypes.FirstOrDefault(t => t.FullName == name) ?? s_AllTypes.FirstOrDefault(t => t.Name == name);
		}

		// ---------------------------------------------------------------- registry
		internal static void Register(GameObject go) { s_Objects.Add(go); s_CompStamp++; }
		/// perf: bumps when a component or GameObject is created (FindObjectOfType's cache key, with GameObject.s_HierStamp)
		internal static long s_CompStamp;
		internal static void Unregister(GameObject go) { s_Objects.Remove(go); }
		internal static void OnComponentAdded(Component c)
		{
			s_CompStamp++; BumpType(c);
			if (c is MonoBehaviour mb)
			{
				s_Behaviours.Add(mb); s_BehaviourSet.Add(mb); NoteWillRender(mb); NoteFixed(mb);
				CW.Port.BehaviourNode.Attach(mb);
				if (!c.gameObject.m_IsPrefabAsset && c.gameObject.activeInHierarchy) AwakeAndEnable(mb);
			}
			if (c is Animation an) CW.Port.AnimationHost.Attach(an);
			ComponentHooks.OnAdded(c);
		}
		internal static void RegisterBehaviour(MonoBehaviour mb) { if (s_BehaviourSet.Add(mb)) { s_Behaviours.Add(mb); NoteWillRender(mb); NoteFixed(mb); CW.Port.BehaviourNode.Attach(mb); } }
		static readonly HashSet<MonoBehaviour> s_BehaviourSet = new();   // perf: membership of s_Behaviours
		// perf: FixedUpdate scripts in s_Behaviours order with bound delegates (was ToArray + reflection Invoke on every script)
		static readonly List<(MonoBehaviour mb, Action call)> s_Fixed = new();
		static (MonoBehaviour mb, Action call)[] s_FixedArr; 
		static void NoteFixed(MonoBehaviour mb)
		{
			var m = Method(mb.GetType(), "FixedUpdate");
			if (m == null) return;
			Action call;
			if (m.GetParameters().Length != 0) call = () => m.Invoke(mb, null);
			else try { call = (Action)Delegate.CreateDelegate(typeof(Action), mb, m); } catch (ArgumentException) { call = () => m.Invoke(mb, null); }
			s_Fixed.Add((mb, call)); s_FixedArr = null;
		}
		static void RunFixedUpdate()
		{
			var arr = s_FixedArr ??= s_Fixed.ToArray();
			foreach (var (mb, call) in arr)
			{
				if (!mb.m_Enabled || mb.m_Destroyed || mb.gameObject.m_IsPrefabAsset || !s_Started.Contains(mb) || !mb.gameObject.activeInHierarchy) continue;
				if (CW.Dev.Oracle.CallsOn) CW.Dev.Oracle.Call("FixedUpdate", mb);   // oracle
				try { call(); }
				catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
				catch (Exception ex) { CW.Port.Log.Exception(ex); }
			}
		}
		/// behaviours whose script has OnWillRenderObject (CameraBridge; perf: no scene scan per camera)
		internal static readonly List<MonoBehaviour> WillRenderBehaviours = new();
		static void NoteWillRender(MonoBehaviour mb) { if (Method(mb.GetType(), "OnWillRenderObject") != null) WillRenderBehaviours.Add(mb); }
		internal static void ComponentReady(Component c) { s_CompStamp++; BumpType(c); if (c is Animation an) CW.Port.AnimationHost.Attach(an); ComponentHooks.OnAdded(c); }
		internal static void AwakeAndEnable(MonoBehaviour mb)
		{
			if (s_Awoken.Add(mb)) Call(mb, "Awake");
			if (mb.m_Enabled && mb.gameObject.activeInHierarchy) { Call(mb, "OnEnable"); if (!s_Started.Contains(mb) && !s_PendingStart.Contains(mb)) s_PendingStart.Add(mb); }
		}
		internal static void OnComponentDestroyed(Component c)
		{
			if (c is MonoBehaviour mb) SendDestroyMessages(mb);
			ComponentHooks.OnDestroyed(c);
		}
		/// OnDisable/OnDestroy and the script's removal from the frame lists; runs once (later calls send nothing).
		/// GameObject.DestroyNow sends it to all of an object's scripts before any of its components is destroyed: Unity
		/// calls OnDestroy while the object's other components are still there (NewBillboard.OnDestroy reads `renderer`).
		internal static void SendDestroyMessages(MonoBehaviour mb)
		{
			if (mb.m_Enabled && mb.gameObject.activeInHierarchy && s_Awoken.Contains(mb)) Call(mb, "OnDisable");
			if (s_Awoken.Contains(mb)) Call(mb, "OnDestroy");
			CancelInvoke(mb, null); CW.Port.Routine.StopAll(mb);
			if (s_BehaviourSet.Remove(mb)) { s_Behaviours.Remove(mb); int fi = s_Fixed.FindIndex(x => x.mb == (object)mb); if (fi >= 0) { s_Fixed.RemoveAt(fi); s_FixedArr = null; } }
			s_PendingStart.Remove(mb); s_Started.Remove(mb); s_Awoken.Remove(mb);
			CW.Port.BehaviourNode.Detach(mb);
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
					else if (mb.m_Enabled && s_Awoken.Contains(mb)) { Call(mb, "OnDisable"); CW.Port.Routine.StopAll(mb); }
				}
			}
		}
		internal static void OnReparented(Transform t) => ComponentHooks.OnReparented(t);
		internal static void MarkBoneDirty(Transform t) { s_DirtyBones.Add(t); }

		internal static void QueueDestroy(Object o) { if (!s_DestroyQueue.Contains(o)) s_DestroyQueue.Add(o); }
		internal static void DelayDestroy(Object o, float t) { s_DelayedDestroy.Add((o, CW.Port.GameTime.time + t)); }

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
		// perf: FindObjectsOfType(T) keeps, per type, every matching component of a live non-template GameObject (active or
		// not) in scan order; the list is rebuilt only after a component of T (or a subtype) was created, and each call
		// applies the destroyed/template/active filter to it, so the result equals a full scan.
		static readonly Dictionary<Type, long> s_TypeStamp = new();
		static readonly Dictionary<Type, (long stamp, List<Component> all)> s_FindAll = new();
		/// every component joins its GameObject through here (all creation paths): FindObject(s)OfType caches see it
		internal static void ComponentCreated(Component c) { s_CompStamp++; BumpType(c); }
		static void BumpType(Component c)
		{
			for (var t = c.GetType(); t != null && t != typeof(object); t = t.BaseType)
				s_TypeStamp[t] = s_TypeStamp.TryGetValue(t, out var v) ? v + 1 : 1;
		}
		public static Object[] FindObjectsOfType(Type type, bool includeInactive = false)
		{
			if (!typeof(Component).IsAssignableFrom(type) || type.IsInterface) return FindObjectsOfTypeScan(type, includeInactive);
			var found = new List<Object>();
			FindComponentsOfType(type, includeInactive, found);
			var arr = (Object[])Array.CreateInstance(type, found.Count);
			for (int i = 0; i < found.Count; i++) arr[i] = found[i];
			return arr;
		}
		/// FindObjectsOfType's result appended to a caller's list (HOTSPOTS H11b: per-frame callers reuse one list instead
		/// of a new array). Component types only.
		internal static void FindComponentsOfType(Type type, bool includeInactive, List<Object> found)
		{
			var e = TypeList(type);
			int dead = 0;
			foreach (var c in e.all)
			{
				var g = c.m_GameObject;
				if (c.m_Destroyed || g == null || g.m_Destroyed) { dead++; continue; }
				if (g.m_IsPrefabAsset || !(includeInactive || g.activeInHierarchy)) continue;
				found.Add(c);
			}
			if (dead > 64 && dead > e.all.Count / 2) e.all.RemoveAll(c => c.m_Destroyed || c.m_GameObject == null || c.m_GameObject.m_Destroyed);
		}
		/// every live component of the type in scene-scan order (s_Objects, then component order), rebuilt only after a
		/// component of the type (or a subtype) was created; destroyed / inactive entries are filtered by the readers
		static (long stamp, List<Component> all) TypeList(Type type)
		{
			long st = s_TypeStamp.TryGetValue(type, out var v) ? v : 0;
			if (!s_FindAll.TryGetValue(type, out var e) || e.stamp != st)
			{
				var list = new List<Component>();
				foreach (var g in s_Objects)
				{
					if (g.m_Destroyed || g.m_IsPrefabAsset) continue;
					var cs = g.m_Components;
					for (int i = 0; i < cs.Count; i++) { var c = cs[i]; if (!c.m_Destroyed && type.IsInstanceOfType(c)) list.Add(c); }
				}
				s_FindAll[type] = e = (st, list);
			}
			return e;
		}
		static Object[] FindObjectsOfTypeScan(Type type, bool includeInactive)
		{
			// perf: plain loops (same filter and order as the former LINQ chain)
			var found = new List<Object>();
			bool goType = typeof(GameObject).IsAssignableFrom(type);
			foreach (var g in s_Objects)
			{
				if (g.m_Destroyed || g.m_IsPrefabAsset || !(includeInactive || g.activeInHierarchy)) continue;
				if (goType) { found.Add(g); continue; }
				var cs = g.m_Components;
				for (int i = 0; i < cs.Count; i++) { var c = cs[i]; if (!c.m_Destroyed && type.IsInstanceOfType(c)) found.Add(c); }
			}
			if (goType) { var ga = new GameObject[found.Count]; for (int i = 0; i < ga.Length; i++) ga[i] = (GameObject)found[i]; return ga; }   // typed like Unity (game code casts to GameObject[])
			// Unity returns an array whose runtime element type is the requested type (game code casts to T[])
			var arr = (Object[])Array.CreateInstance(typeof(Object).IsAssignableFrom(type) ? type : typeof(Object), found.Count);
			for (int i = 0; i < found.Count; i++) arr[i] = found[i];
			return arr;
		}
		/// the first object FindObjectsOfType(type) would return, without building the array
		// perf: the game polls singletons with FindObjectOfType every frame (SingletoneComponent.Instance); the scan result is
		// reused while the scene is unchanged (same result as a new scan)
		static readonly Dictionary<Type, (Object o, long comp, long hier)> s_FindOne = new();
		/// CW_FIND_CHECK=1: every FindObjectOfType by type list is compared with the full scan (counts in the [cw-churn] line)
		internal static readonly bool s_FindCheck = System.Environment.GetEnvironmentVariable("CW_FIND_CHECK") == "1";
		internal static long s_FindChecked, s_FindMismatch;
		public static Object FindObjectOfType(Type type)
		{
			// exact: reused only while no object/component was created and nothing was activated, re-parented or destroyed
			if (s_FindOne.TryGetValue(type, out var hit) && hit.comp == s_CompStamp && hit.hier == GameObject.s_HierStamp) return hit.o;
			// HOTSPOTS H30: a component type takes the first active entry of its per-type list (the same object the scene scan
			// finds first: the list is in scan order and rebuilt when such a component is created), so creating unrelated
			// objects (bullets, effects) no longer forces a scan of every GameObject
			Object r;
			if (typeof(Component).IsAssignableFrom(type) && !type.IsInterface)
			{
				r = null;
				foreach (var c in TypeList(type).all)
				{
					var g = c.m_GameObject;
					if (c.m_Destroyed || g == null || g.m_Destroyed || g.m_IsPrefabAsset || !g.activeInHierarchy) continue;
					r = c; break;
				}
				if (s_FindCheck) { var scan = FindObjectOfTypeScan(type); s_FindChecked++; if (!ReferenceEquals(scan, r)) { s_FindMismatch++; if (s_FindMismatch <= 5) CW.Port.Log.Warning($"[find-check] {type.Name}: list {r} scan {scan}"); } }
			}
			else r = FindObjectOfTypeScan(type);
			s_FindOne[type] = (r, s_CompStamp, GameObject.s_HierStamp);
			return r;
		}
		static Object FindObjectOfTypeScan(Type type)
		{
			bool goType = typeof(GameObject).IsAssignableFrom(type);
			foreach (var g in s_Objects)
			{
				if (g.m_Destroyed || g.m_IsPrefabAsset || !g.activeInHierarchy) continue;
				if (goType) return g;
				var cs = g.m_Components;
				for (int i = 0; i < cs.Count; i++) { var c = cs[i]; if (!c.m_Destroyed && type.IsInstanceOfType(c)) return c; }
			}
			return null;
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
		/// Unity waits (WaitForSeconds, Invoke) run on Godot timers (REWRITE 3.4): a SceneTreeTimer per wait arms it;
		/// the code still resumes in Unity's slot (after Update) on the first frame whose CW.Port.GameTime.time reaches the target.
		/// Godot steps its timers after the scripts' _Process, so during a frame a timer is one frame's delta behind
		/// CW.Port.GameTime.time (measured: the step seen in frame N is frame N-1's delta); it is therefore set to finish up to
		/// Unity's longest frame (maximumDeltaTime) early, and Unity's clock picks the exact frame. Same delta as
		/// _Process (scaled step; Engine.TimeScale stays 1). `--cw-selftest` case "waits" checks every resume frame.
		internal sealed class GodotWait
		{
			public bool fired;
			public GodotWait(float unitySeconds)
			{
				float scale = CW.Port.GameTime.timeScale;
				if (scale <= 0f) return;   // Unity's clock is stopped: the wait never ends while it stays stopped
				if (unitySeconds <= 0f || Godot.Engine.GetMainLoop() is not Godot.SceneTree tree) { fired = true; return; }
				var t = tree.CreateTimer(System.Math.Max(0.0, unitySeconds / scale - CW.Port.GameTime.maximumDeltaTime), processAlways: true, processInPhysics: false, ignoreTimeScale: false);
				t.Timeout += () => fired = true;
			}
		}
		class InvokeEntry { public MonoBehaviour target; public string method; public float at; public float repeat; public GodotWait wait; }
		static readonly List<InvokeEntry> s_Invokes = new();
		internal static void Invoke(MonoBehaviour mb, string method, float time, float repeat) => s_Invokes.Add(new InvokeEntry { target = mb, method = method, at = CW.Port.GameTime.time + time, repeat = repeat, wait = new GodotWait(time) });
		internal static void CancelInvoke(MonoBehaviour mb, string method) => s_Invokes.RemoveAll(e => e.target == (object)mb && (method == null || e.method == method));
		internal static bool IsInvoking(MonoBehaviour mb, string method) => s_Invokes.Any(e => e.target == (object)mb && (method == null || e.method == method));

		// ---------------------------------------------------------------- frame
		static float s_FixedAccum;
		internal static event Action BeforeUpdate, AfterLateUpdate, Physics;
		/// REWRITE 3.6c: the frame is split over Godot's process pass (CW.Port.BehaviourNode lists the order); Update and
		/// LateUpdate are called by the behaviours' host nodes between these steps.
		internal static bool FrameRunning;
		/// Unity calls Update/LateUpdate on `mb` this frame
		internal static bool Runs(MonoBehaviour mb) => mb.m_Enabled && !mb.m_Destroyed && !mb.gameObject.m_IsPrefabAsset && s_Started.Contains(mb) && mb.gameObject.activeInHierarchy;
		internal static void FrameBegin(double delta)
		{
			CW.Port.GameTime.Advance((float)delta);
			CW.Dev.Oracle.FrameTick();   // oracle
			// Start for scripts enabled since last frame
			while (s_PendingStart.Count > 0)
			{
				var list = s_PendingStart.ToArray(); s_PendingStart.Clear();
				foreach (var mb in list) if (mb && mb.m_Enabled && mb.gameObject.activeInHierarchy && s_Started.Add(mb)) { if (CW.Dev.Oracle.CallsOn) CW.Dev.Oracle.Call("Start", mb); Call(mb, "Start"); }   // oracle
			}
			// FixedUpdate steps
			s_FixedAccum += CW.Port.GameTime.deltaTime;
			int steps = 0;
			while (s_FixedAccum >= CW.Port.GameTime.fixedDeltaTime && steps < 8)
			{
				s_FixedAccum -= CW.Port.GameTime.fixedDeltaTime; steps++;
				CW.Port.GameTime.inFixedTimeStep = true; CW.Port.GameTime.fixedTime += CW.Port.GameTime.fixedDeltaTime; CW.Port.GameTime.fixedUnscaledTime += CW.Port.GameTime.fixedDeltaTime;
				RunFixedUpdate();
				if (CW.Dev.Oracle.StateOn) CW.Dev.Oracle.State();   // oracle
				Physics?.Invoke();
				CW.Port.Px.PxController.Simulate();   // PhysX kinematic targets (controller proxies) take effect
				CW.Port.GameTime.inFixedTimeStep = false;
			}
			CW.Net.GameNet.Poll();   // Unity: incoming network messages before Update
			BeforeUpdate?.Invoke();
		}
		internal static void FrameMid()
		{
			// Invokes
			foreach (var e in s_Invokes.ToArray())
			{
				if (!s_Invokes.Contains(e) || CW.Port.GameTime.time < e.at || (e.wait != null && !e.wait.fired && CW.Port.GameTime.timeScale > 0f)) continue;
				if (!e.target) { s_Invokes.Remove(e); continue; }
				if (e.repeat >= 0f) { e.at += e.repeat <= 0f ? 0f : e.repeat; e.wait = new GodotWait(e.at - CW.Port.GameTime.time); } else s_Invokes.Remove(e);   // Unity schedules from the previous target
				if (e.target.isActiveAndEnabled || e.repeat < 0f) { if (CW.Dev.Oracle.CallsOn) CW.Dev.Oracle.Call("invoke", e.target, e.method); Call(e.target, e.method); }   // oracle
			}
			CW.Port.Routine.RunAll(false);
			// Animation updates run next on their AnimationHost nodes (priority 550, REWRITE 3.5b), then FrameParticles
		}
		internal static void FrameParticles() { CW.Port.AnimationBatch.Flush(); ParticleSystem.TickAll(CW.Port.GameTime.deltaTime); }
		internal static void FrameEnd()
		{
			CW.Net.GameNet.SendStates();
			AfterLateUpdate?.Invoke();
			FlushBonePoses();
		}
		internal static void EndOfFrame()
		{
			CW.Port.Routine.RunAll(true);
			foreach (var d in s_DelayedDestroy.ToArray()) if (CW.Port.GameTime.time >= d.at) { s_DelayedDestroy.Remove(d); QueueDestroy(d.obj); }
			foreach (var o in s_DestroyQueue.ToArray()) o.DestroyNow();
			s_DestroyQueue.Clear();
			CW.Port.GameInput.EndFrame();
		}
		/// bone poses to their Skeleton3Ds once per frame (other Transforms write their node at once, REWRITE 3.6b)
		internal static void FlushBonePoses()
		{
			if (s_DirtyBones.Count == 0) return;
			foreach (var t in s_DirtyBones) if (!t.m_Destroyed) t.PushBonePose();
			s_DirtyBones.Clear();
		}
		static void ForEachActive(string message)
		{
			foreach (var mb in s_Behaviours.ToArray())
			{
				if (!mb.m_Enabled || mb.m_Destroyed || mb.gameObject.m_IsPrefabAsset || !s_Started.Contains(mb) || !mb.gameObject.activeInHierarchy) continue;
				var m = Method(mb.GetType(), message);
				if (m == null) continue;
				try { m.Invoke(mb, null); } catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
			}
		}
		/// Unity: SendMessage calls the method on every MonoBehaviour of the object (disabled components included); with
		/// RequireReceiver a miss logs "SendMessage: object <name> doesn't have receiver for message \"<method>\"". The message
		/// text is not in the client's binaries (engine-side, Unity 4.1), so it is Unity's documented wording.
		internal static int SendMessage(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			// perf (HOTSPOTS H06): the component snapshot comes from a pool (receivers may add/remove components or send
			// messages themselves), and the parameter count is cached per method instead of GetParameters() per call
			var snap = s_SnapPool.Count > 0 ? s_SnapPool.Pop() : new List<Component>();
			snap.AddRange(go.m_Components);
			try
			{
				foreach (var c in snap)
					if (c is MonoBehaviour mb && Method(mb.GetType(), method) is MethodInfo m)
					{
						hits++;
						try
						{
							var r = m.Invoke(mb, ParamCount(m) == 0 ? null : new[] { value });
							if (r is CW.Port.Routine rt) CW.Port.Routine.Start(mb, rt, method);
						}
						catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
					}
			}
			finally { snap.Clear(); s_SnapPool.Push(snap); }
			if (hits == 0 && require) CW.Port.Log.Error($"SendMessage: object {go.name} doesn't have receiver for message \"{method}\"");
			return hits;
		}
		/// SendMessageUpwards: the object and every ancestor (one error if nobody received it).
		internal static void SendMessageUp(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			// REWRITE 3.6d: up the node tree (= the hierarchy); nodes without a Transform (glb meshes, skeletons) are passed through
			foreach (var t in NodeAncestors(go.transform)) hits += SendMessage(t.gameObject, method, value, false);
			if (hits == 0 && require) CW.Port.Log.Error($"SendMessage: object {go.name} doesn't have receiver for message \"{method}\"");
		}
		/// the Transform and its ancestors, from the node chain (nodes without a Transform — glb meshes, skeletons — are passed through)
		internal static IEnumerable<Transform> NodeAncestors(Transform from)
		{
			for (Godot.Node n = from.m_Node; n != null && n != WorldRoot; n = n.GetParent())
				if (Transform.OfNode(n) is Transform t) yield return t;
		}
		/// the Transform and its descendants, depth-first in sibling order over the node tree (snapshot: receivers may reparent)
		internal static List<Transform> NodeDescendants(Transform from)
		{
			var res = new List<Transform>(); var stack = new Stack<Godot.Node>(); stack.Push(from.m_Node);
			while (stack.Count > 0)
			{
				var n = stack.Pop();
				if (Transform.OfNode(n) is Transform t && !t.m_Destroyed) res.Add(t);
				for (int i = n.GetChildCount() - 1; i >= 0; i--) stack.Push(n.GetChild(i));
			}
			return res;
		}
		/// BroadcastMessage: the object and all its descendants (one error if nobody received it).
		internal static void BroadcastMessage(GameObject go, string method, object value, bool require)
		{
			int hits = 0;
			// REWRITE 3.6d: depth-first over the node tree from the object's node, in sibling order
			foreach (var t in NodeDescendants(go.transform)) hits += SendMessage(t.gameObject, method, value, false);
			if (hits == 0 && require) CW.Port.Log.Error($"BroadcastMessage: object {go.name} doesn't have receiver for message \"{method}\"");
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
				{ roots++; try { g.DestroyNow(); } catch (System.Exception ex) { CW.Port.Log.Exception(ex); } }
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
