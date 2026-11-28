using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
	public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }
	public enum SendMessageOptions { RequireReceiver, DontRequireReceiver }
	public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

	/// Unity Object: destroyed objects compare equal to null ("fake null").
	public class Object
	{
		static int s_NextId = 1;
		internal readonly int m_InstanceID = s_NextId++;
		internal bool m_Destroyed;
		string m_Name = "";
		public virtual string name { get => m_Name; set => m_Name = value ?? ""; }
		public HideFlags hideFlags { get; set; }
		public int GetInstanceID() => m_InstanceID;
		public override int GetHashCode() => m_InstanceID;
		public override bool Equals(object other) => other is Object o ? CompareBaseObjects(this, o) : other == null && !IsAlive(this);
		public override string ToString() => name;
		static bool IsAlive(Object o) => (object)o != null && !o.m_Destroyed;
		static bool CompareBaseObjects(Object a, Object b)
		{
			bool an = !IsAlive(a), bn = !IsAlive(b);
			if (an && bn) return true;
			if (an || bn) return false;
			return ReferenceEquals(a, b);
		}
		public static bool operator ==(Object x, Object y) => CompareBaseObjects(x, y);
		public static bool operator !=(Object x, Object y) => !CompareBaseObjects(x, y);
		public static implicit operator bool(Object exists) => IsAlive(exists);

		public static void Destroy(Object obj) => Destroy(obj, 0f);
		public static void Destroy(Object obj, float t) { if ((object)obj == null) return; if (t <= 0f) UnityRuntime.QueueDestroy(obj); else UnityRuntime.DelayDestroy(obj, t); }
		public static void DestroyImmediate(Object obj) { if ((object)obj != null) obj.DestroyNow(); }
		public static void DestroyImmediate(Object obj, bool allowDestroyingAssets) => DestroyImmediate(obj);
		public static void DestroyObject(Object obj) => Destroy(obj);
		public static void DestroyObject(Object obj, float t) => Destroy(obj, t);
		public static void DontDestroyOnLoad(Object target) { if (target is GameObject g) g.m_DontDestroy = true; else if (target is Component c) c.gameObject.m_DontDestroy = true; }
		internal virtual void DestroyNow() { m_Destroyed = true; }

		public static Object Instantiate(Object original) => UnityRuntime.Instantiate(original, null, null);
		public static Object Instantiate(Object original, Vector3 position, Quaternion rotation) => UnityRuntime.Instantiate(original, position, rotation);
		public static T Instantiate<T>(T original) where T : Object => (T)UnityRuntime.Instantiate(original, null, null);

		public static T FindObjectOfType<T>() where T : Object => (T)FindObjectOfType(typeof(T));
		public static Object FindObjectOfType(Type type) => FindObjectsOfType(type).FirstOrDefault();
		public static T[] FindObjectsOfType<T>() where T : Object => FindObjectsOfType(typeof(T)).Cast<T>().ToArray();
		public static Object[] FindObjectsOfType(Type type) => UnityRuntime.FindObjectsOfType(type);
		public static Object[] FindObjectsOfTypeAll(Type type) => UnityRuntime.FindObjectsOfType(type, includeInactive: true);
		public static Object[] FindSceneObjectsOfType(Type type) => FindObjectsOfType(type);
	}

	public sealed class GameObject : Object
	{
		internal readonly List<Component> m_Components = new();
		internal bool m_ActiveSelf = true;
		internal bool m_DontDestroy;
		internal bool m_Destroying;
		internal int m_Layer;
		internal string m_Tag = "Untagged";
		internal bool m_IsPrefabAsset;            // template object (not in the live scene)
		public bool isStatic { get; set; }

		public GameObject() : this("New Game Object") { }
		public GameObject(string name) : this(name, true) { }
		public GameObject(string name, params Type[] components) : this(name, true) { foreach (var t in components) AddComponent(t); }
		internal GameObject(string name, bool live)
		{
			this.name = name;
			var tr = new Transform(); tr.m_GameObject = this; m_Components.Add(tr); tr.RegisterNode();
			tr.m_Node.Name = SceneBridge.SafeName(name);
			if (live) { UnityRuntime.Register(this); SceneBridge.AttachRoot(tr); }
		}

		public Transform transform => (Transform)m_Components[0];
		public GameObject gameObject => this;
		public int layer
		{
			get => m_Layer;
			set
			{
				m_Layer = value;
				foreach (var r in m_Components.OfType<Renderer>()) RenderLayers.Apply(r);           // Godot render layers follow
				foreach (var c in m_Components.OfType<Collider>()) PhysicsBridge.Refresh(c);      // and physics layer/mask
			}
		}
		public string tag { get => m_Tag; set => m_Tag = value; }
		public bool CompareTag(string t) => m_Tag == t;
		public bool activeSelf => m_ActiveSelf;
		public bool activeInHierarchy { get { var t = transform; while (t != null) { if (!t.gameObject.m_ActiveSelf) return false; t = t.parent; } return true; } }
		public bool active { get => activeInHierarchy; set => SetActive(value); }
		public void SetActive(bool value)
		{
			if (m_ActiveSelf == value) return;
			bool was = activeInHierarchy; m_ActiveSelf = value; bool now = activeInHierarchy;
			transform.SyncVisibility();
			if (was != now) UnityRuntime.PropagateActive(this, now);
		}
		/// Unity 3.x: sets activeSelf on the whole subtree; every object whose activeInHierarchy changes gets its callbacks
		public void SetActiveRecursively(bool state)
		{
			var all = transform.SelfAndDescendants(true).ToList();
			var was = all.Select(t => t.gameObject.activeInHierarchy).ToList();
			foreach (var t in all) { t.gameObject.m_ActiveSelf = state; t.SyncVisibility(); }
			for (int i = 0; i < all.Count; i++)
				if (all[i].gameObject.activeInHierarchy != was[i]) UnityRuntime.ActiveChangedSingle(all[i].gameObject, !was[i]);
		}

		public Component AddComponent(Type type)
		{
			AddRequiredComponents(type);
			var c = (Component)Activator.CreateInstance(type, true);
			c.m_GameObject = this; m_Components.Add(c);
			UnityRuntime.OnComponentAdded(c);
			return c;
		}
		/// Unity adds the components a type Requires (recursively) before adding it (e.g. DecalsMeshRenderer -> MeshFilter + MeshRenderer)
		void AddRequiredComponents(Type type)
		{
			foreach (var rc in type.GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>())
				foreach (var rt in new[] { rc.m_Type0, rc.m_Type1, rc.m_Type2 })
					if (rt != null && GetComponent(rt) == null) AddComponent(rt);
		}
		public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));
		public Component AddComponent(string className) => AddComponent(UnityRuntime.ResolveType(className));
		public Component GetComponent(Type type) { foreach (var c in m_Components) if (!c.m_Destroyed && type.IsInstanceOfType(c)) return c; return null; }
		public T GetComponent<T>() => (T)(object)GetComponent(typeof(T));
		public Component GetComponent(string type) { var t = UnityRuntime.ResolveType(type); return t == null ? null : GetComponent(t); }
		public Component[] GetComponents(Type type) => m_Components.Where(c => !c.m_Destroyed && type.IsInstanceOfType(c)).ToArray();
		public T[] GetComponents<T>() => m_Components.Where(c => !c.m_Destroyed && c is T).Cast<T>().ToArray();
		public Component GetComponentInChildren(Type type) => transform.GetComponentInChildren(type);
		public T GetComponentInChildren<T>() => transform.GetComponentInChildren<T>();
		public Component[] GetComponentsInChildren(Type type, bool includeInactive = false) => transform.GetComponentsInChildren(type, includeInactive);
		public T[] GetComponentsInChildren<T>(bool includeInactive = false) => transform.GetComponentsInChildren<T>(includeInactive);
		public T GetComponentInParent<T>() => transform.GetComponentInParent<T>();
		public void SendMessage(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver) => UnityRuntime.SendMessage(this, methodName, value, options == SendMessageOptions.RequireReceiver);
		public void SendMessage(string methodName, SendMessageOptions options) => SendMessage(methodName, null, options);
		public void SendMessageUpwards(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver)
			=> UnityRuntime.SendMessageUp(this, methodName, value, options == SendMessageOptions.RequireReceiver);
		public void BroadcastMessage(string methodName, object parameter = null, SendMessageOptions options = SendMessageOptions.RequireReceiver)
			=> UnityRuntime.BroadcastMessage(this, methodName, parameter, options == SendMessageOptions.RequireReceiver);
		public void BroadcastMessage(string methodName, SendMessageOptions options) => BroadcastMessage(methodName, null, options);

		public static GameObject Find(string name) => UnityRuntime.FindGameObject(name);
		public static GameObject FindWithTag(string tag) => UnityRuntime.FindGameObjectsWithTag(tag).FirstOrDefault();
		public static GameObject FindGameObjectWithTag(string tag) => FindWithTag(tag);
		public static GameObject[] FindGameObjectsWithTag(string tag) => UnityRuntime.FindGameObjectsWithTag(tag).ToArray();
		public static GameObject CreatePrimitive(PrimitiveType type) => UnityRuntime.CreatePrimitive(type);

		// Unity 3.x/4.x quick accessors
		public Renderer renderer => GetComponent<Renderer>();
		public Collider collider => GetComponent<Collider>();
		public Animation animation => GetComponent<Animation>();
		public AudioSource audio => GetComponent<AudioSource>();
		public Camera camera => GetComponent<Camera>();
		public Light light => GetComponent<Light>();
		public Rigidbody rigidbody => GetComponent<Rigidbody>();
		public ParticleSystem particleSystem => GetComponent<ParticleSystem>();
		public ParticleEmitter particleEmitter => GetComponent<ParticleEmitter>();
		public GUITexture guiTexture => GetComponent<GUITexture>();
		public GUIText guiText => GetComponent<GUIText>();

		internal override void DestroyNow()
		{
			if (m_Destroyed || m_Destroying) return;
			m_Destroying = true;
			foreach (var ch in transform.m_Children.ToArray()) ch.gameObject.DestroyNow();
			foreach (var c in m_Components.ToArray()) if (!(c is Transform)) c.DestroyNow();
			var tr = transform; tr.SetParent(null, false);
			if (tr.m_Node != null && Godot.GodotObject.IsInstanceValid(tr.m_Node)) tr.m_Node.QueueFree();
			tr.UnregisterNode();
			tr.m_Destroyed = true;
			base.DestroyNow();
			UnityRuntime.Unregister(this);
		}
	}

	public class Component : Object
	{
		internal GameObject m_GameObject;
		public GameObject gameObject => m_GameObject;
		public Transform transform => m_GameObject?.transform;
		public override string name { get => m_GameObject?.name ?? ""; set { if (m_GameObject != null) m_GameObject.name = value; } }
		public string tag { get => m_GameObject.tag; set => m_GameObject.tag = value; }
		public bool CompareTag(string t) => m_GameObject.CompareTag(t);
		public Component GetComponent(Type type) => m_GameObject.GetComponent(type);
		public T GetComponent<T>() => m_GameObject.GetComponent<T>();
		public Component GetComponent(string type) => m_GameObject.GetComponent(type);
		public Component[] GetComponents(Type type) => m_GameObject.GetComponents(type);
		public T[] GetComponents<T>() => m_GameObject.GetComponents<T>();
		public Component GetComponentInChildren(Type t) => m_GameObject.GetComponentInChildren(t);
		public T GetComponentInChildren<T>() => m_GameObject.GetComponentInChildren<T>();
		public Component[] GetComponentsInChildren(Type t, bool includeInactive = false) => m_GameObject.GetComponentsInChildren(t, includeInactive);
		public T[] GetComponentsInChildren<T>(bool includeInactive = false) => m_GameObject.GetComponentsInChildren<T>(includeInactive);
		public T GetComponentInParent<T>() => m_GameObject.GetComponentInParent<T>();
		public void SendMessage(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver) => m_GameObject.SendMessage(methodName, value, options);
		public void SendMessage(string methodName, SendMessageOptions options) => m_GameObject.SendMessage(methodName, null, options);
		public void SendMessageUpwards(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver) => m_GameObject.SendMessageUpwards(methodName, value, options);
		public void BroadcastMessage(string methodName, object parameter = null, SendMessageOptions options = SendMessageOptions.RequireReceiver) => m_GameObject.BroadcastMessage(methodName, parameter, options);
		public void BroadcastMessage(string methodName, SendMessageOptions options) => m_GameObject.BroadcastMessage(methodName, null, options);
		public Renderer renderer => m_GameObject.renderer;
		public Collider collider => m_GameObject.collider;
		public Animation animation => m_GameObject.animation;
		public AudioSource audio => m_GameObject.audio;
		public Camera camera => m_GameObject.camera;
		public Light light => m_GameObject.light;
		public Rigidbody rigidbody => m_GameObject.rigidbody;
		public ParticleSystem particleSystem => m_GameObject.particleSystem;
		public ParticleEmitter particleEmitter => m_GameObject.particleEmitter;
		public GUITexture guiTexture => m_GameObject.guiTexture;
		public GUIText guiText => m_GameObject.guiText;
		internal override void DestroyNow()
		{
			if (m_Destroyed) return;
			if (this is Transform && m_GameObject != null && !m_GameObject.m_Destroyed) { m_GameObject.DestroyNow(); return; }
			UnityRuntime.OnComponentDestroyed(this);
			base.DestroyNow();
			m_GameObject?.m_Components.Remove(this);
		}
		internal virtual void OnActiveChanged(bool active) { }
	}

	public class Behaviour : Component
	{
		internal bool m_Enabled = true;
		public bool enabled
		{
			get => m_Enabled;
			set { if (m_Enabled == value) return; m_Enabled = value; UnityRuntime.OnEnabledChanged(this); OnEnabledChanged(); }
		}
		internal virtual void OnEnabledChanged() { }
		public bool isActiveAndEnabled => m_Enabled && gameObject.activeInHierarchy;
	}

	public class MonoBehaviour : Behaviour
	{
		internal System.Collections.Generic.List<Godot.Node> m_Hosts;   // REWRITE 3.6c: its Update/LateUpdate host nodes (CW.Port.BehaviourNode)
		public bool useGUILayout { get; set; } = true;
		public void Invoke(string methodName, float time) => UnityRuntime.Invoke(this, methodName, time, -1f);
		public void InvokeRepeating(string methodName, float time, float repeatRate) => UnityRuntime.Invoke(this, methodName, time, repeatRate);
		public void CancelInvoke() => UnityRuntime.CancelInvoke(this, null);
		public void CancelInvoke(string methodName) => UnityRuntime.CancelInvoke(this, methodName);
		public bool IsInvoking() => UnityRuntime.IsInvoking(this, null);
		public bool IsInvoking(string methodName) => UnityRuntime.IsInvoking(this, methodName);
		public Coroutine StartCoroutine(IEnumerator routine) => UnityRuntime.StartCoroutine(this, routine, null);
		public Coroutine StartCoroutine(string methodName) => StartCoroutine(methodName, null);
		public Coroutine StartCoroutine(string methodName, object value)
		{
			var m = GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			var e = (IEnumerator)m.Invoke(this, m.GetParameters().Length == 0 ? null : new[] { value });
			return UnityRuntime.StartCoroutine(this, e, methodName);
		}
		public Coroutine StartCoroutine_Auto(IEnumerator routine) => StartCoroutine(routine);
		public void StopCoroutine(string methodName) => UnityRuntime.StopCoroutines(this, methodName);
		public void StopCoroutine(IEnumerator routine) => UnityRuntime.StopCoroutine(this, routine);
		public void StopCoroutine(Coroutine routine) => UnityRuntime.StopCoroutine(this, routine);
		public void StopAllCoroutines() => UnityRuntime.StopCoroutines(this, null);
		public static void print(object message) => Debug.Log(message);
	}

	public class YieldInstruction { }
	public sealed class Coroutine : YieldInstruction { internal IEnumerator routine; internal string name; internal MonoBehaviour owner; internal bool done; }
	public sealed class WaitForSeconds : YieldInstruction { internal float m_Seconds; public WaitForSeconds(float seconds) { m_Seconds = seconds; } }
	public sealed class WaitForEndOfFrame : YieldInstruction { }
	public sealed class WaitForFixedUpdate : YieldInstruction { }
	public class AsyncOperation : YieldInstruction
	{
		public bool isDone { get; internal set; } = true;
		public float progress { get; internal set; } = 1f;
		public int priority { get; set; }
		public bool allowSceneActivation { get; set; } = true;
	}
}
