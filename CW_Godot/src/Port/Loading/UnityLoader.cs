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
		/// HISTORY.md (CONVERTER) phase E: the in-game converter's output (CW_CONVERTED_ROOT, else user://converted when it exists).
		/// Its guid_index is merged over the shipped one; its paths are "converted://<relative to that root>".
		internal const string ConvertedScheme = "converted://";
		/// CW_CONVERTED_ROOT, else the install folder's converted data (InstallDir: <dir>/converted), else user://converted;
		/// null while none holds a guid index. Re-resolved after the launcher changes the install folder (InstallDir.Set).
		internal static string ConvertedRoot { get { if (!s_ConvResolved) { s_ConvRoot = ResolveConvertedRoot(); s_ConvResolved = true; } return s_ConvRoot; } }
		static string s_ConvRoot; static bool s_ConvResolved;
		internal static void ResetConvertedRoot() => s_ConvResolved = false;
		static string ResolveConvertedRoot()
		{
			var env = System.Environment.GetEnvironmentVariable("CW_CONVERTED_ROOT");
			if (!string.IsNullOrEmpty(env)) return env;
			static bool Has(string r) => r != null && System.IO.File.Exists(System.IO.Path.Combine(r, "data/unity/guid_index.json"));
			if (Has(InstallDir.Converted)) return InstallDir.Converted;
			var u = G.ProjectSettings.GlobalizePath("user://converted");
			return Has(u) ? u : null;
		}
		/// converted data is used when asked for (CW_CONVERTED_ROOT) or once the launcher converted every downloaded bundle
		internal static bool UseConverted => ConvertedRoot != null && (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CW_CONVERTED_ROOT")) || CW.Port.Bundles.ConvertedMarker.Complete);
		internal static string ConvertedAbs(string p) => ConvertedRoot == null ? null : System.IO.Path.Combine(ConvertedRoot, p.Substring(ConvertedScheme.Length));
		/// a data file named by the index or a scene path: shipped (relative to Root) or converted ("converted://...")
		internal static string DataPath(string rel) => rel.StartsWith(ConvertedScheme) ? ConvertedAbs(rel) : Root + rel;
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
		static string s_MergedConverted;
		internal static void Init()
		{
			if (s_Index == null)
			{
				s_Index = new();
				if (G.FileAccess.FileExists(Root + "guid_index.json"))
					foreach (var p in Parse(Root + "guid_index.json").EnumerateObject()) s_Index[p.Name] = p.Value;
				Resources.Loader = (path, type) => null;
			}
			// the converted index is merged whenever the converted root changes, not only at the first lookup: the launcher
			// converts (or the player picks an install folder) after the index was first built, then boots the game in the
			// same process; with the index built once, a converted scene's references (scripts: Main) resolved to nothing
			string cr = ConvertedRoot;
			if (cr != null && cr != s_MergedConverted && System.IO.File.Exists(System.IO.Path.Combine(cr, "data/unity/guid_index.json")))
			{
				s_MergedConverted = cr;
				// converted entries: their "json" is relative to the converted data root -> "converted://data/unity/<json>"
				var ci = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(cr, "data/unity/guid_index.json")))!.AsObject();
				foreach (var (g, v) in ci)
				{
					var o = v!.AsObject();
					if (o["json"] is { } jn) o["json"] = ConvertedScheme + "data/unity/" + (string)jn;
					s_Index[g] = JVal.FromJson(JsonDocument.Parse(o.ToJsonString()).RootElement);
				}
				CW.Port.Log.Info($"[converted] {ci.Count} index entries from {cr}");
			}
		}
		static string Str(JVal e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
		/// AssetRipper could not resolve the project's custom tags and wrote "unknown_<n>" (n = 20000 + index in the
		/// TagManager list): map them back, so tag checks such as bullet penetration (piercesAll/Heavy/Medium/Light) see
		/// the real names
		static string TagFromJson(string t)
		{
			if (t == null) return "Untagged";
			if (t.StartsWith("unknown_") && int.TryParse(t.AsSpan(8), out int n))
			{
				ProjectSettingsData.Load();
				if (n >= 20000 && n - 20000 < ProjectSettingsData.Tags.Length) return ProjectSettingsData.Tags[n - 20000];
			}
			return t;
		}
		internal static JVal? IndexEntry(string guid) => guid != null && s_Index.TryGetValue(guid, out var e) ? e : null;

		// ------------------------------------------------------------ file -> objects
		static Dictionary<string, JVal> Objects(string jsonRel)
		{
			if (!s_FileCache.TryGetValue(jsonRel, out var d))
			{
				d = new();
				foreach (var p in Parse(DataPath(jsonRel)).GetProperty("objects").EnumerateObject()) d[p.Name] = p.Value;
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
				var go = new GameObject(Str(d, "m_Name") ?? "", live: true) { m_IsPrefabAsset = asPrefab, m_Layer = d.TryGetProperty("m_Layer", out var l) ? AsInt(l) : 0, m_Tag = TagFromJson(Str(d, "m_TagString")) };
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
						comp.m_GameObject = go; go.m_Components.Add(comp); UnityRuntime.ComponentCreated(comp);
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
				foreach (var (comp, _) in ctx.pending)
				{
					// perf/robustness: one component throwing here (e.g. a TerrainCollider with malformed heightmap data in
					// BuildShape) must not abort attaching the remaining colliders — that left the scene missing collision and
					// dropped the player through the map. Mirror the guarded ReadComponent loop above.
					try { UnityRuntime.ComponentReady(comp); }
					catch (Exception ex) { CW.Port.Log.Error($"ComponentReady {ctx.file} {comp.gameObject.name}/{comp.GetType().Name}: {ex}"); }
				}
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
				if (ctx.created.TryGetValue(c.GetProperty("fileID").GetRawText(), out var ct) && ct is Transform child) { child.m_Parent = t; Transform.s_HierVer++; t.m_Children.Add(child); UnityRuntime.OnReparented(child); }
		}

	}
}
