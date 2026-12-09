using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using G = Godot;

namespace CW.Port
{
	/// Deep copy of a GameObject hierarchy (Unity Instantiate semantics): every component's serialized/public
	/// fields are copied; references to objects inside the copied hierarchy are remapped to the clones.
	internal static class ObjectCloner
	{
		const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		internal static GameObject CloneHierarchy(GameObject src, Vector3? pos, Quaternion? rot)
		{
			var map = new Dictionary<Object, Object>();
			var clone = CloneGo(src, null, map, live: true);
			if (pos.HasValue) clone.transform.position = pos.Value;
			if (rot.HasValue) clone.transform.rotation = rot.Value;
			// copy component state with remapping, then wake up (Unity: Awake after the whole hierarchy exists)
			foreach (var kv in map) if (kv.Key is Component sc && kv.Value is Component dc && !(sc is Transform)) CopyFields(sc, dc, map);
			// CopyFields also copied the SOURCE's Godot physics objects (a live source has them). A clone must build its own
			// when its colliders attach (ComponentReady below): with the copies, Refresh saw "already on this body" and the
			// clone's colliders shared the source's RigidBody3D/StaticBody3D and shapes. Both objects then wrote their pose
			// to the same body every frame, so the hit boxes of a pooled soldier stood where the other copy was: a ragdoll
			// started there (the bot vanished on death and its corpse appeared elsewhere, e.g. at the player's feet) and
			// shots hit the misplaced boxes (blood in front of the camera). Same idea as the renderers' m_Godot (OnClonedImpl).
			foreach (var kv in map)
				switch (kv.Value)
				{
					case Collider cc: cc.m_Body = null; cc.m_Shape = null; cc.m_SyncedBody = null; cc.m_SyncedXf = default; cc.m_SyncedStamp = 0; break;
					case Rigidbody crb: crb.m_Godot = null; break;
					case Joint cj: cj.m_Joint = null; break;
				}
			// LODGroup levels reference renderers: remap them to the clone's
			foreach (var kv in map)
				if (kv.Key is LODGroup sl && kv.Value is LODGroup dl)
				{
					dl.m_Lods = sl.m_Lods.Select(l => (l.height, l.renderers.Select(r => map.TryGetValue(r, out var nr) ? nr as Renderer : r).ToArray())).ToList();
				}
			// Animation keeps its states in a readonly list (skipped above): Unity's Instantiate copies the clips and each
			// state's settings
			foreach (var kv in map)
				if (kv.Key is Animation sa && kv.Value is Animation da)
					foreach (var st in sa.m_States)
					{
						da.AddClip(st.m_Clip, st.m_Name);
						var nst = da[st.m_Name]; if (nst == null) continue;
						nst.wrapMode = st.wrapMode; nst.speed = st.speed; nst.layer = st.layer; nst.m_Weight = st.m_Weight;
						nst.m_Time = st.m_Time; nst.m_Enabled = st.m_Enabled;
					}
			SceneBridge.OnCloned(src, clone, map);
			clone.name = src.name + "(Clone)";
			foreach (var t in clone.transform.SelfAndDescendants(true))
				foreach (var c in t.gameObject.m_Components.ToArray())
				{
					UnityRuntime.ComponentReady(c);
					if (c is MonoBehaviour mb && t.gameObject.activeInHierarchy) UnityRuntime.AwakeAndEnable(mb);
				}
			return clone;
		}
		static GameObject CloneGo(GameObject src, Transform parent, Dictionary<Object, Object> map, bool live)
		{
			var go = new GameObject(src.name, true) { m_Layer = src.m_Layer, m_Tag = src.m_Tag, m_ActiveSelf = src.m_ActiveSelf, isStatic = src.isStatic };
			map[src] = go; map[src.transform] = go.transform;
			var t = go.transform; var st = src.transform;
			t.m_LocalPosition = st.m_LocalPosition; t.m_LocalRotation = st.m_LocalRotation; t.m_LocalScale = st.m_LocalScale;
			if (parent != null) { t.m_Parent = parent; parent.m_Children.Add(t); UnityRuntime.OnReparented(t); }   // the node follows (REWRITE 3.6a)
			foreach (var c in src.m_Components)
			{
				if (c is Transform || c.m_Destroyed) continue;
				var nc = (Component)Activator.CreateInstance(c.GetType(), true);
				nc.m_GameObject = go; go.m_Components.Add(nc); UnityRuntime.ComponentCreated(nc); map[c] = nc;
				if (nc is MonoBehaviour nmb) UnityRuntime.RegisterBehaviour(nmb);
			}
			foreach (var ch in st.m_Children) CloneGo(ch.gameObject, t, map, live);
			return go;
		}
		static readonly Dictionary<Type, FieldInfo[]> s_Fields = new();
		static FieldInfo[] Fields(Type t)
		{
			if (!s_Fields.TryGetValue(t, out var f))
			{
				var list = new List<FieldInfo>();
				for (var x = t; x != null && x != typeof(Object); x = x.BaseType)
					list.AddRange(x.GetFields(BF | BindingFlags.DeclaredOnly).Where(fi => !fi.IsLiteral && !fi.IsInitOnly && fi.Name != "m_GameObject" && fi.Name != "m_InstanceID"));
				s_Fields[t] = f = list.ToArray();
			}
			return f;
		}
		internal static void CopyFields(object src, object dst, Dictionary<Object, Object> map)
		{
			foreach (var f in Fields(src.GetType()))
			{
				if (f.Name.StartsWith("<") && (f.Name.Contains("k__BackingField") == false)) continue;
				object v = f.GetValue(src);
				f.SetValue(dst, Remap(v, map, f.FieldType));
			}
		}
		static object Remap(object v, Dictionary<Object, Object> map, Type declared)
		{
			switch (v)
			{
				case null: return null;
				case Object o: return map.TryGetValue(o, out var r) ? r : o;
				case Array a when a.GetType().GetElementType() is Type et && (typeof(Object).IsAssignableFrom(et) || !et.IsValueType && et != typeof(string)):
				{
					var na = Array.CreateInstance(et, a.Length);
					for (int i = 0; i < a.Length; i++) na.SetValue(Remap(a.GetValue(i), map, et), i);
					return na;
				}
				case Array a2: return a2.Clone();
				case IList l when v.GetType().IsGenericType && v.GetType().GetGenericTypeDefinition() == typeof(List<>):
				{
					var nl = (IList)Activator.CreateInstance(v.GetType());
					foreach (var item in l) nl.Add(Remap(item, map, v.GetType().GetGenericArguments()[0]));
					return nl;
				}
				case string: return v;
				default:
					var t = v.GetType();
					// Unity serializes [Serializable] plain classes by value
					if (!t.IsValueType && t.IsSerializable && !(v is Delegate) && t.GetConstructor(Type.EmptyTypes) != null)
					{
						var n = Activator.CreateInstance(t); CopyFields(v, n, map); return n;
					}
					return v;
			}
		}
		internal static Object CloneAsset(Object o)
		{
			switch (o)
			{
				case Material m: return new Material(m) { name = m.name + "(Clone)" };
				case Texture2D t:   // Unity: an independent copy (pixel edits on the clone don't touch the original)
				{
					var img = t.m_Image != null ? (Godot.Image)t.m_Image.Duplicate() : null;
					var n = img != null ? new Texture2D(Godot.ImageTexture.CreateFromImage(RenderThread.Snap(img)), t.name + "(Clone)") { m_Image = img } : new Texture2D(t.m_Godot, t.name + "(Clone)");
					n.filterMode = t.filterMode; n.wrapMode = t.wrapMode; n.anisoLevel = t.anisoLevel; return n;
				}
				case Mesh me: { var n = new Mesh(); CopyFields(me, n, new()); n.name = me.name + "(Clone)"; if (!me.m_FromGlb) n.m_Godot = null; return n; }   // a script mesh gets its own Godot copy
				default: { var n = (Object)Activator.CreateInstance(o.GetType(), true); CopyFields(o, n, new()); n.name = o.name + "(Clone)"; return n; }
			}
		}
	}

	/// Godot node management for GameObjects: every Transform owns a Node3D from creation (REWRITE 3.6a); this hangs it in the tree.
	internal static partial class SceneBridge
	{
		/// every Transform owns its node (REWRITE 3.6a); this makes sure it hangs in the hierarchy (parent's node, or the world)
		internal static G.Node3D EnsureNode(Transform t)
		{
			if (t.m_Node.GetParent() == null)
			{
				G.Node parentNode = t.m_Parent != null ? EnsureNode(t.m_Parent) : UnityRuntime.WorldRoot;
				parentNode?.AddChild(t.m_Node);
				t.m_Node.Visible = t.gameObject.m_ActiveSelf;
			}
			return t.m_Node;
		}
		/// a new live root object: its node goes under the world
		internal static void AttachRoot(Transform t) { if (t.m_Parent == null && t.m_Node.GetParent() == null) UnityRuntime.WorldRoot?.AddChild(t.m_Node); }
		internal static string SafeName(string s) => string.IsNullOrEmpty(s) ? "_" : s.Replace("/", "_").Replace(":", "_").Replace("@", "_").Replace(".", "_").Replace("%", "_").Replace("\"", "_");
		static partial void OnClonedImpl(GameObject src, GameObject clone, Dictionary<Object, Object> map);
		internal static void OnCloned(GameObject src, GameObject clone, Dictionary<Object, Object> map) => OnClonedImpl(src, clone, map);
	}

	/// Unity "levels": scenes listed in the build (EditorBuildSettings) loaded via the scene loader.
	internal static class SceneManagerShim
	{
		internal static List<string> Levels = new();
		internal static Func<string, bool, AsyncOperation> Load;
		internal static int LevelCount => Levels.Count;
		internal static bool Exists(string name) => Levels.Contains(name);
		internal static AsyncOperation LoadLevel(int index, bool additive) => index >= 0 && index < Levels.Count ? LoadLevel(Levels[index], additive) : new AsyncOperation();
		internal static AsyncOperation LoadLevel(string name, bool additive)
		{
			if (Load == null) { CW.Port.Log.Error("LoadLevel: no scene loader"); return new AsyncOperation(); }
			return Load(name, additive);
		}
	}
}

// ------------------------------------------------------------------ Standard Assets image effects
// The original scripts (decompiled Assembly-UnityScript-firstpass) live in src/Lib/ImageEffects and run unchanged;
// Graphics.Blit / RenderTexture are implemented by the shim (ImageEffects pipeline).
[System.AttributeUsage(System.AttributeTargets.Method)] public sealed class ImageEffectTransformsToLDR : System.Attribute { }
