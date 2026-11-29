using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// Rebuilds Unity scenes/prefabs/assets from data/unity/*.json (converted from the original YAML by
	/// _tools/unity_to_json.py). Unity semantics: objects + components are created and ALL serialized fields are
	/// assigned before any Awake runs.
	public static partial class UnityLoader
	{
		const string Root = "res://data/unity/";
		const string BinRoot = "res://data/unity_bin/";
		const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		static Dictionary<string, JVal> s_Index;
		static readonly Dictionary<string, Object> s_AssetCache = new();
		/// Resources.UnloadUnusedAssets (AssetLifetime): the cached assets, and dropping one so a later load reads it again
		internal static IEnumerable<KeyValuePair<string, Object>> CachedAssets() => s_AssetCache;
		internal static void Evict(string key) => s_AssetCache.Remove(key);
		static readonly Dictionary<string, Dictionary<string, JVal>> s_FileCache = new();
		internal static string LastSceneJson;   // last scene LoadFile (the 1.2 self-check compares it baked vs JSON)

		static bool Baked(string jsonRel) => G.FileAccess.FileExists(BinRoot + jsonRel + ".jb");
		/// the file's tree: the baked binary copy when `_tools/bake_unity_data.py` made one, else parsed JSON
		static JVal Parse(string resPath)
		{
			string rel = resPath.StartsWith(Root) ? resPath.Substring(Root.Length) : null;
			if (rel != null && Baked(rel))
			{
				long tb = LoadTiming.Start();
				try { return JVal.Load(BinRoot + rel + ".jb"); }
				finally { LoadTiming.Stop("baked data read (file read + binary tree)", tb); }
			}
			long t0 = LoadTiming.Start();
			try { return JVal.FromJson(JsonDocument.Parse(G.FileAccess.GetFileAsString(resPath)).RootElement); }
			finally { LoadTiming.Stop("json parse (file read + JsonDocument)", t0); }
		}
		internal static void Init()
		{
			if (s_Index != null) return;
			s_Index = new();
			foreach (var p in Parse(Root + "guid_index.json").EnumerateObject()) s_Index[p.Name] = p.Value;
			Resources.Loader = (path, type) => null;
		}
		static string Str(JVal e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
		internal static JVal? IndexEntry(string guid) => guid != null && s_Index.TryGetValue(guid, out var e) ? e : null;

		// ------------------------------------------------------------ file -> objects
		static Dictionary<string, JVal> Objects(string jsonRel)
		{
			if (!s_FileCache.TryGetValue(jsonRel, out var d))
			{
				d = new();
				foreach (var p in Parse(Root + jsonRel).GetProperty("objects").EnumerateObject()) d[p.Name] = p.Value;
				s_FileCache[jsonRel] = d;
			}
			return d;
		}

		sealed class Ctx
		{
			public string file;
			public Dictionary<string, JVal> objs;
			public int lightmapOffset;   // index of this file's first lightmap in SceneVisuals.Lightmaps (additive loads append)
			public readonly Dictionary<string, Object> created = new();   // fileID -> instance
			public bool prefab;
			public List<(Component c, JVal data)> pending = new();
		}

		/// Load a scene (live) or a prefab (template). Returns the root GameObjects.
		public static List<GameObject> LoadFile(string jsonRel, bool asPrefab)
		{
			long t0 = LoadTiming.Start();
			try { return LoadFileInner(jsonRel, asPrefab); }
			finally { LoadTiming.Stop(asPrefab ? "UnityLoader.LoadFile prefab" : "UnityLoader.LoadFile scene", t0); }
		}
		static List<GameObject> LoadFileInner(string jsonRel, bool asPrefab)
		{
			Init();
			var ctx = new Ctx { file = jsonRel, objs = Objects(jsonRel), prefab = asPrefab };
			if (!asPrefab) LastSceneJson = jsonRel;
			// 1) GameObjects
			foreach (var (fid, o) in ctx.objs)
			{
				if (AsInt(o.GetProperty("class")) != 1) continue;
				var d = o.GetProperty("data");
				var go = new GameObject(Str(d, "m_Name") ?? "", live: true) { m_IsPrefabAsset = asPrefab, m_Layer = d.TryGetProperty("m_Layer", out var l) ? AsInt(l) : 0, m_Tag = Str(d, "m_TagString") ?? "Untagged" };
				go.m_ActiveSelf = !d.TryGetProperty("m_IsActive", out var a) || AsInt(a) != 0;
				ctx.created[fid] = go;
			}
			// 2) components in the GameObject's component order (Transform is the GameObject's built-in one)
			foreach (var (fid, o) in ctx.objs)
			{
				if (AsInt(o.GetProperty("class")) != 1) continue;
				var go = (GameObject)ctx.created[fid];
				foreach (var entry in o.GetProperty("data").GetProperty("m_Component").EnumerateArray())
				{
					var kv = entry.EnumerateObject().First();
					int cls = int.Parse(kv.Name); string cfid = kv.Value.GetProperty("fileID").GetRawText();
					if (!ctx.objs.TryGetValue(cfid, out var co)) continue;
					var cdata = co.GetProperty("data");
					Component comp;
					if (cls == 4) comp = go.transform;
					else
					{
						Type t = ComponentType(cls, cdata);
						if (t == null) { continue; }
						comp = (Component)Activator.CreateInstance(t, true);
						comp.m_GameObject = go; go.m_Components.Add(comp);
						if (comp is MonoBehaviour mb) UnityRuntime.RegisterBehaviour(mb);
					}
					ctx.created[cfid] = comp;
					ctx.pending.Add((comp, cdata));
				}
			}
			// 3) hierarchy + fields
			foreach (var (comp, data) in ctx.pending)
			{
				if (comp is Transform t) ReadTransform(t, data, ctx);
			}
			foreach (var (comp, data) in ctx.pending)
			{
				if (comp is Transform) continue;
				try { ReadComponent(comp, data, ctx); }
				catch (Exception ex) { CW.Port.Log.Error($"Load {ctx.file} {comp.gameObject.name}/{comp.GetType().Name}: {ex.Message}"); }
			}
			if (!asPrefab)
			{
				foreach (var (fid, o) in ctx.objs)
				{
					int cls = AsInt(o.GetProperty("class")); var d = o.GetProperty("data");
					// Unity LoadLevelAdditive: the active level's RenderSettings stay (CW's LevelSettings pushes the map's own fog/
					// ambient/skybox itself); the additive level's lightmaps are appended and its renderers' indices offset
					if (LoadingAdditive && cls == 104) continue;
					if (cls == 157 && d.TryGetProperty("m_Lightmaps", out var lms))
					{
						if (!LoadingAdditive) SceneVisuals.Lightmaps.Clear();
						ctx.lightmapOffset = SceneVisuals.Lightmaps.Count;
						foreach (var lm in lms.EnumerateArray()) SceneVisuals.Lightmaps.Add(Ref(lm.GetProperty("m_Lightmap"), typeof(Texture2D), ctx) as Texture2D);
					}
					if (cls == 104) SceneEnvironment.Apply(d, (r, tt) => Ref(r, tt, ctx));
				}
			}
			var roots = ctx.created.Values.OfType<GameObject>().Where(g => g.transform.m_Parent == null).ToList();
			// 4) bring to life (scene): Godot side + Awake/OnEnable in Unity order
			if (!asPrefab)
			{
				long tb = LoadTiming.Start();
				SceneVisuals.Bind(jsonRel, roots);
				LoadTiming.Stop("SceneVisuals.Bind (scene glb, renderers, terrain)", tb);
				foreach (var (comp, _) in ctx.pending) UnityRuntime.ComponentReady(comp);
				foreach (var (comp, _) in ctx.pending) if (comp is MonoBehaviour mb && mb.gameObject.activeInHierarchy) UnityRuntime.AwakeAndEnable(mb);
			}
			else SceneVisuals.RegisterPrefab(jsonRel, roots);
			return roots;
		}

		static readonly Dictionary<int, Type> s_Builtin = new()
		{
			[20] = typeof(Camera), [23] = typeof(MeshRenderer), [33] = typeof(MeshFilter), [54] = typeof(Rigidbody), [64] = typeof(MeshCollider),
			[65] = typeof(BoxCollider), [81] = typeof(AudioListener), [82] = typeof(AudioSource), [92] = typeof(GUILayer), [108] = typeof(Light),
			[111] = typeof(Animation), [120] = typeof(LineRenderer), [124] = typeof(Behaviour), [135] = typeof(SphereCollider), [136] = typeof(CapsuleCollider),
			[137] = typeof(SkinnedMeshRenderer), [143] = typeof(CharacterController), [144] = typeof(CharacterJoint), [145] = typeof(SpringJoint), [146] = typeof(WheelCollider),
			[153] = typeof(ConstantForce), [154] = typeof(TerrainCollider), [119] = typeof(Projector), [114] = null, [124] = typeof(FlareLayer),
			[198] = typeof(ParticleSystem), [199] = typeof(ParticleSystemRenderer), [205] = typeof(LODGroup), [218] = typeof(Terrain), [96] = typeof(TrailRenderer),
			[15] = typeof(ParticleEmitter), [12] = typeof(ParticleAnimator), [26] = typeof(ParticleRenderer), [45] = typeof(Skybox), [87] = typeof(MeshRenderer),
			[132] = typeof(GUIText), [148] = typeof(CW.Net.NetView), [95] = typeof(Animator), [131] = typeof(GUITexture), [138] = typeof(FixedJoint), [59] = typeof(HingeJoint), [167] = typeof(AudioReverbZone), [164] = typeof(AudioReverbFilter), [169] = typeof(AudioLowPassFilter), [182] = typeof(WindZone),
		};
		static Type ComponentType(int cls, JVal data)
		{
			if (cls == 114)
			{
				var sg = data.TryGetProperty("m_Script", out var s) ? Str(s, "guid") : null;
				var ie = IndexEntry(sg);
				if (ie == null) { if (data.TryGetProperty("m_TerrainData", out _)) return typeof(Terrain); return null; } // builtin 114 (terrain in 3.x)
				var name = Str(ie.Value, "script"); var ns = Str(ie.Value, "namespace");
				var t = UnityRuntime.ResolveType(string.IsNullOrEmpty(ns) ? name : ns + "." + name) ?? UnityRuntime.ResolveType(name);
				if (t == null) CW.Port.Log.Warning($"script type not found: {name}");
				return t;
			}
			return s_Builtin.TryGetValue(cls, out var bt) ? bt : null;
		}

		static void ReadTransform(Transform t, JVal d, Ctx ctx)
		{
			t.m_LocalPosition = CW.Port.UnitySpace.Point(V3(d.GetProperty("m_LocalPosition")));   // Unity data -> Godot space
			t.m_LocalRotation = CW.Port.UnitySpace.Rotation(Q(d.GetProperty("m_LocalRotation")));
			t.m_LocalScale = V3(d.GetProperty("m_LocalScale"));
			t.m_Children.Clear();
			foreach (var c in d.GetProperty("m_Children").EnumerateArray())
				if (ctx.created.TryGetValue(c.GetProperty("fileID").GetRawText(), out var ct) && ct is Transform child) { child.m_Parent = t; t.m_Children.Add(child); UnityRuntime.OnReparented(child); }
		}

	}
}
