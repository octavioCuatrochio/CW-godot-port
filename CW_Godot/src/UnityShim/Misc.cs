using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using G = Godot;

namespace UnityEngine
{
	/// WWW: local content only. URLs are mapped by ContentResolver (asset bundles / data shipped with the port);
	/// anything that needed the (defunct) game servers fails like an unreachable host.
	public sealed class WWW : IDisposable
	{
		readonly string m_Url; byte[] m_Bytes; string m_Error;
		public WWW(string url) { m_Url = url; Resolve(null); }
		public WWW(string url, WWWForm form) { m_Url = url; Resolve(form?.data); }
		public WWW(string url, byte[] postData) { m_Url = url; Resolve(postData); }
		public WWW(string url, byte[] postData, Dictionary<string, string> headers) { m_Url = url; Resolve(postData); }
		public WWW(string url, byte[] postData, System.Collections.Hashtable headers) { m_Url = url; Resolve(postData); }
		volatile bool m_Done;
		void Resolve(byte[] post)
		{
			// REWRITE 3.2: a request that really goes over the network completes later, like Unity's WWW (coroutines wait on
			// isDone); answers from local content and the replay archive are immediate as before
			if (CW.Port.WebArchive.IsRemote(m_Url)) { System.Threading.ThreadPool.QueueUserWorkItem(_ => { Get(post); m_Done = true; }); return; }
			Get(post); m_Done = true;
		}
		void Get(byte[] post)
		{
			if (ContentResolver.TryGet(m_Url, post, out var data, out var err)) { m_Bytes = data; m_Error = err; } else m_Error = err ?? "Couldn't resolve host";
		}
		public string url => m_Url;
		public bool isDone => m_Done;
		public float progress => m_Done ? 1f : 0f;
		public float uploadProgress => m_Done ? 1f : 0f;
		public int bytesDownloaded => m_Bytes?.Length ?? 0;
		public string error => m_Error;
		public byte[] bytes => m_Bytes ?? Array.Empty<byte>();
		public int size => bytes.Length;
		public string text => m_Bytes == null ? "" : Encoding.UTF8.GetString(m_Bytes);
		public Texture2D texture { get { var t = new Texture2D(2, 2); if (m_Bytes != null) t.LoadImage(m_Bytes); return t; } }
		public Texture2D textureNonReadable => texture;
		public AudioClip audioClip => GetAudioClip(true);
		public AudioClip GetAudioClip(bool threeD) => GetAudioClip(threeD, false);
		public AudioClip GetAudioClip(bool threeD, bool stream) => m_Bytes == null ? null : new AudioClip(G.AudioStreamOggVorbis.LoadFromBuffer(m_Bytes), m_Url);
		public AudioClip GetAudioClip(bool threeD, bool stream, AudioType audioType) => GetAudioClip(threeD, stream);
		// downloaded bytes are identified by content (same bytes = same bundle); local installs by name
		public AssetBundle assetBundle => (m_Bytes != null && m_Bytes.Length > 8 ? AssetBundle.MemoryLoader?.Invoke(m_Bytes) : null) ?? AssetBundle.FromUrl(m_Url);
		public Dictionary<string, string> responseHeaders { get; } = new();
		public ThreadPriority threadPriority { get; set; }
		public void LoadImageIntoTexture(Texture2D tex) { if (m_Bytes != null) tex.LoadImage(m_Bytes); }
		public void Dispose() { }
		public static string EscapeURL(string s) => Uri.EscapeDataString(s ?? "");
		public static string EscapeURL(string s, Encoding e) => EscapeURL(s);
		public static string UnEscapeURL(string s) => Uri.UnescapeDataString(s ?? "");
		public static string UnEscapeURL(string s, Encoding e) => UnEscapeURL(s);
		public static WWW LoadFromCacheOrDownload(string url, int version) => new WWW(url);
		public static WWW LoadFromCacheOrDownload(string url, int version, uint crc) => new WWW(url);
	}
	public enum AudioType { UNKNOWN = 0, ACC = 1, AIFF = 2, IT = 10, MOD = 12, MPEG = 13, OGGVORBIS = 14, S3M = 17, WAV = 20, XM = 21 }
	public sealed class WWWForm
	{
		readonly List<(string k, string v)> m_Fields = new();
		public void AddField(string fieldName, string value) => m_Fields.Add((fieldName, value ?? ""));
		public void AddField(string fieldName, string value, Encoding e) => AddField(fieldName, value);
		public void AddField(string fieldName, int i) => AddField(fieldName, i.ToString());
		public void AddBinaryData(string fieldName, byte[] contents, string fileName = null, string mimeType = null) => m_Fields.Add((fieldName, Convert.ToBase64String(contents ?? Array.Empty<byte>())));
		public Dictionary<string, string> headers => new() { ["Content-Type"] = "application/x-www-form-urlencoded" };
		public byte[] data => Encoding.UTF8.GetBytes(string.Join("&", m_Fields.Select(f => WWW.EscapeURL(f.k) + "=" + WWW.EscapeURL(f.v))));
	}
	/// Maps content URLs to files shipped with the port. Populated at boot (see CWBoot).
	public static class ContentResolver
	{
		public delegate bool Handler(string url, byte[] post, out byte[] data, out string error);
		public static readonly List<Handler> Handlers = new();
		internal static bool TryGet(string url, byte[] post, out byte[] data, out string error)
		{
			foreach (var h in Handlers) if (h(url, post, out data, out error)) return true;
			data = null; error = "Couldn't resolve host '" + url + "'"; return false;
		}
	}

	public sealed class AssetBundle : Object
	{
		internal string m_Key;
		internal Object m_MainAsset;
		internal readonly Dictionary<string, Object> m_Assets = new();
		internal static Func<string, AssetBundle> Loader;
		internal static Func<byte[], AssetBundle> MemoryLoader;
		internal static AssetBundle FromUrl(string url) => Loader?.Invoke(url);
		public Object mainAsset => m_MainAsset;
		public bool Contains(string name) => m_Assets.ContainsKey(name);
		public Object Load(string name) => m_Assets.TryGetValue(name, out var o) ? o : null;
		public Object Load(string name, Type type) => m_Assets.TryGetValue(name, out var o) && type.IsInstanceOfType(o) ? o : null;
		public AssetBundleRequest LoadAsync(string name, Type type) => new AssetBundleRequest { asset = Load(name, type) };
		public Object[] LoadAll() => m_Assets.Values.ToArray();
		public Object[] LoadAll(Type type) => m_Assets.Values.Where(type.IsInstanceOfType).ToArray();
		public void Unload(bool unloadAllLoadedObjects)
		{
			// Unity: unloads the bundle; with unloadAllLoadedObjects the assets loaded from it are destroyed. Here the assets are
			// C# objects + Godot resources; those still referenced by the live scene are kept (a managed-heap scan is impossible
			// from the shim), everything else of this bundle is released. Callers: Downloader.Unload, Loader.Unload (level change).
			if (unloadAllLoadedObjects) AssetLifetime.Release(this);
			m_Assets.Clear(); m_MainAsset = null;
		}
		public static AssetBundle CreateFromMemoryImmediate(byte[] binary) => MemoryLoader?.Invoke(binary);
		public static AssetBundleCreateRequest CreateFromMemory(byte[] binary) => new AssetBundleCreateRequest { assetBundle = MemoryLoader?.Invoke(binary) };
		public static AssetBundle CreateFromFile(string path) => FromUrl(path);
	}
	public sealed class AssetBundleRequest : AsyncOperation { public Object asset { get; internal set; } }
	public sealed class AssetBundleCreateRequest : AsyncOperation { public AssetBundle assetBundle { get; internal set; } }

	public static class Resources
	{
		internal static Func<string, Type, Object> Loader;
		public static Object Load(string path) => Load(path, typeof(Object));
		public static T Load<T>(string path) where T : Object => (T)Load(path, typeof(T));
		public static Object Load(string path, Type systemTypeInstance) => Loader?.Invoke(path, systemTypeInstance);
		public static Object LoadAssetAtPath(string assetPath, Type type) => Loader?.Invoke(assetPath, type);
		public static Object[] LoadAll(string path) => Array.Empty<Object>();
		public static Object[] LoadAll(string path, Type t) => Array.Empty<Object>();
		public static Object[] FindObjectsOfTypeAll(Type type) => Object.FindObjectsOfTypeAll(type);
		public static void UnloadAsset(Object assetToUnload) => AssetLifetime.ReleaseObject(assetToUnload);
		/// Unity frees assets no object references. A managed-heap reachability scan is not possible from the shim, so this only
		/// reports the asset caches (it frees nothing that could still be in use); bundle assets are freed by
		/// AssetBundle.Unload(true) for the bundle's own objects that the live scene does not reference.
		public static AsyncOperation UnloadUnusedAssets() { AssetLifetime.UnloadUnused(); return new AsyncOperation(); }
	}

	/// Asset lifetime: what "unload" can free safely. A Godot resource is freed by dropping the reference the shim holds; a
	/// Unity object is additionally marked destroyed so nothing re-uses it.
	internal static class AssetLifetime
	{
		static readonly HashSet<Object> s_Live = new();
		/// every asset reachable from the live scene (renderers' materials and their textures, meshes, terrain data, clips)
		internal static void CollectLive()
		{
			s_Live.Clear();
			foreach (var r in Object.FindObjectsOfType<Renderer>())
			{
				if (r == null || r.m_Destroyed || r.gameObject == null || r.gameObject.m_IsPrefabAsset) continue;
				foreach (var m in r.m_Materials) { if (m == null) continue; s_Live.Add(m); foreach (var v in m.m_Props.Values) if (v is Texture t) s_Live.Add(t); }
				if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) s_Live.Add(smr.sharedMesh);
				var mf = r.gameObject.GetComponent<MeshFilter>();
				if (mf?.sharedMesh != null) s_Live.Add(mf.sharedMesh);
			}
			foreach (var te in Object.FindObjectsOfType<Terrain>())
			{
				if (te == null || te.terrainData == null) continue;
				s_Live.Add(te.terrainData);
				if (te.materialTemplate != null) s_Live.Add(te.materialTemplate);
				foreach (var sp in te.terrainData.splatPrototypes) { if (sp.texture != null) s_Live.Add(sp.texture); if (sp.normalMap != null) s_Live.Add(sp.normalMap); }
			}
			foreach (var a in Object.FindObjectsOfType<AudioSource>()) if (a != null && a.clip != null) s_Live.Add(a.clip);
			foreach (var rt in SceneVisuals.Lightmaps) if (rt != null) s_Live.Add(rt);
		}
		internal static void Release(AssetBundle b)
		{
			CollectLive();
			foreach (var o in b.m_Assets.Values.Concat(new[] { b.m_MainAsset }).Where(o => o != null).Distinct().ToArray())
				if (!s_Live.Contains(o)) ReleaseObject(o);
		}
		internal static void ReleaseObject(Object o)
		{
			switch (o)
			{
				case Mesh m: m.m_Godot = null; m.m_Vertices = Array.Empty<Vector3>(); m.m_SubMeshes = new List<int[]> { Array.Empty<int>() }; break;
				case RenderTexture rt: rt.Release(); break;
				case Texture t: t.m_Godot = null; break;
				case Material mat: mat.m_Godot = null; mat.m_Props.Clear(); break;
				case AudioClip c: c.m_Stream = null; c.m_Pcm = null; break;
				case AssetBundle b: b.m_Assets.Clear(); b.m_MainAsset = null; break;
				case GameObject g: if (!g.m_IsPrefabAsset) break; Object.DestroyImmediate(g, true); return;
			}
		}
		/// Resources.UnloadUnusedAssets: Unity frees every asset that no scene object or script references. Roots here: the live
		/// scene (CollectLive), every field of every live component, and the static fields of the game's own types (the shim's and
		/// engine namespaces are not roots: their caches hold everything). Fields, arrays, collections and delegate targets are
		/// followed. Candidates: the loader's cached textures, meshes, materials and audio clips; an unreachable one is released
		/// and evicted from the cache (a later load reads it again, like Unity reloading from disk).
		internal static void UnloadUnused()
		{
			CollectLive();
			var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
			var stack = new Stack<object>();
			void Push(object o) { if (o != null && !(o is string) && !(o is Godot.GodotObject) && !o.GetType().IsPrimitive && !o.GetType().IsEnum && seen.Add(o)) stack.Push(o); }
			foreach (var go in UnityRuntime.LiveObjects()) foreach (var c in go.m_Components) Push(c);
			foreach (var t in typeof(AssetLifetime).Assembly.GetTypes())
			{
				var ns = t.Namespace ?? "";
				if (ns.StartsWith("UnityEngine") || ns.StartsWith("CW") || ns.StartsWith("Godot") || ns.StartsWith("System") || t.IsGenericTypeDefinition) continue;
				foreach (var f in t.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
					if (!f.IsLiteral) { try { Push(f.GetValue(null)); } catch { } }
			}
			while (stack.Count > 0)
			{
				var o = stack.Pop();
				if (o is Object uo) { s_Live.Add(uo); if (uo is Material m) foreach (var v in m.m_Props.Values) Push(v); if (uo is GameObject || uo is Component) { if (uo is Component cc && cc.m_GameObject is GameObject g && !g.m_Destroyed) foreach (var c2 in g.m_Components) Push(c2); } }
				switch (o)
				{
					case Delegate d: foreach (var inv in d.GetInvocationList()) Push(inv.Target); continue;
					case System.Collections.IDictionary dict: foreach (System.Collections.DictionaryEntry e in dict) { Push(e.Key); Push(e.Value); } continue;
					case System.Collections.IEnumerable en when !(o is Object): foreach (var x in en) Push(x); continue;
				}
				for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
					foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
					{
						if (f.FieldType.IsPrimitive || f.FieldType == typeof(string) || f.FieldType.IsEnum) continue;
						object v; try { v = f.GetValue(o); } catch { continue; }
						Push(v);
					}
			}
			int freed = 0;
			foreach (var (key, a) in UnityLoader.CachedAssets().ToArray())
			{
				if (!(a is Texture || a is Mesh || a is Material || a is AudioClip) || s_Live.Contains(a)) continue;
				ReleaseObject(a); UnityLoader.Evict(key); freed++;
			}
			Debug.Log($"[assets] UnloadUnusedAssets: {s_Live.Count} reachable, {freed} unused cached assets released");
		}
	}

	/// Unity RenderSettings. Values are kept as Unity's raw (gamma) numbers and pushed to the global shader uniforms the
	/// ported shaders use (cw_ambient, cw_fog_color, cw_fog_params = mode, density, start, end): fog is computed in the
	/// shaders like Unity's fixed-function fog (gamma-space mix on eye depth). Godot's own environment fog stays off;
	/// its ambient gets the linear colour (only the not-yet-ported fallback materials use it).
	public static class RenderSettings
	{
		static bool s_Fog; static FogMode s_FogMode = FogMode.ExponentialSquared; static Color s_FogColor = Color.gray;
		static float s_FogDensity, s_FogStart, s_FogEnd = 300f; static Color s_Ambient = new Color(0.2f, 0.2f, 0.2f, 1f);
		public static bool fog { get => s_Fog; set { s_Fog = value; Push(); } }
		public static FogMode fogMode { get => s_FogMode; set { s_FogMode = value; Push(); } }
		public static Color fogColor { get => s_FogColor; set { s_FogColor = value; Push(); } }
		public static float fogDensity { get => s_FogDensity; set { s_FogDensity = value; Push(); } }
		public static float fogStartDistance { get => s_FogStart; set { s_FogStart = value; Push(); } }
		public static float fogEndDistance { get => s_FogEnd; set { s_FogEnd = value; Push(); } }
		public static Color ambientLight { get => s_Ambient; set { s_Ambient = value; Push(); } }
		internal static Color ambientLightUnity => s_Ambient;
		public static float haloStrength { get; set; } = 0.5f;
		public static float flareStrength { get; set; } = 1f;
		public static Material skybox { get; set; }
		internal static G.Environment Env;
		internal static void Push()
		{
			var rs = G.RenderingServer.Singleton;
			CW.Port.RenderCache.Global("cw_ambient", new G.Vector4(s_Ambient.r, s_Ambient.g, s_Ambient.b, s_Ambient.a));
			CW.Port.RenderCache.Global("cw_fog_color", new G.Vector4(s_FogColor.r, s_FogColor.g, s_FogColor.b, s_FogColor.a));
			CW.Port.RenderCache.Global("cw_fog_params", new G.Vector4(s_Fog ? (int)s_FogMode : 0, s_FogDensity, s_FogStart, s_FogEnd));
			if (Env != null) { Env.FogEnabled = false; Env.AmbientLightColor = new G.Color(s_Ambient.r, s_Ambient.g, s_Ambient.b).SrgbToLinear(); }
		}
	}
	/// Quality levels from the original ProjectSettings/QualitySettings.asset (_tools/export_project_settings.py ->
	/// data/project_settings.json "quality"). SetQualityLevel applies a level's values like Unity; the game then overrides
	/// some of them (UserGraphics). Values the renderer reads: pixelLightCount, shadows, shadowDistance, shadowCascades,
	/// softParticles (internal: Unity 4 has no public setter for it).
	public static class QualitySettings
	{
		static List<Godot.Collections.Dictionary> s_Levels;
		static int s_Current = -1;
		static List<Godot.Collections.Dictionary> Levels
		{
			get
			{
				if (s_Levels != null) return s_Levels;
				s_Levels = new();
				var txt = G.FileAccess.GetFileAsString("res://data/project_settings.json");
				var d = G.Json.ParseString(txt).AsGodotDictionary();
				if (d.TryGetValue("quality", out var q))
				{
					foreach (var lv in q.AsGodotDictionary()["levels"].AsGodotArray()) s_Levels.Add(lv.AsGodotDictionary());
					int cur = (int)q.AsGodotDictionary()["current"];
					Apply(Math.Clamp(cur, 0, Math.Max(0, s_Levels.Count - 1)));
				}
				return s_Levels;
			}
		}
		static float F(Godot.Collections.Dictionary l, string k, float def) => l.TryGetValue(k, out var v) ? (float)v : def;
		static void Apply(int index)
		{
			s_Current = index; var l = s_Levels[index];
			pixelLightCount = (int)F(l, "pixelLightCount", 4);
			shadows = (int)F(l, "shadows", 0);
			shadowProjection = (int)F(l, "shadowProjection", 1);
			shadowCascades = (int)F(l, "shadowCascades", 1);
			shadowDistance = F(l, "shadowDistance", 50f);
			shadowResolution = (int)F(l, "shadowResolution", 0);
			masterTextureLimit = (int)F(l, "textureQuality", 0);
			anisotropicFiltering = (AnisotropicFiltering)(int)F(l, "anisotropicTextures", 0);
			antiAliasing = (int)F(l, "antiAliasing", 0);
			softParticles = F(l, "softParticles", 0) != 0;
			softVegetation = F(l, "softVegetation", 0) != 0;
			lodBias = F(l, "lodBias", 1f);
			maximumLODLevel = (int)F(l, "maximumLODLevel", 0);
			particleRaycastBudget = (int)F(l, "particleRaycastBudget", 4096);
			blendWeights = (BlendWeights)(int)F(l, "blendWeights", 4);
		}
		public static string[] names => Levels.Select(l => l["name"].ToString()).ToArray();
		public static int GetQualityLevel() { _ = Levels; return s_Current; }
		public static void SetQualityLevel(int index) => SetQualityLevel(index, true);
		public static void SetQualityLevel(int index, bool applyExpensiveChanges) { if (index >= 0 && index < Levels.Count) Apply(index); }
		public static void IncreaseLevel(bool applyExpensiveChanges = false) => SetQualityLevel(Math.Min(GetQualityLevel() + 1, Levels.Count - 1));
		public static void DecreaseLevel(bool applyExpensiveChanges = false) => SetQualityLevel(Math.Max(GetQualityLevel() - 1, 0));
		public static int pixelLightCount { get; set; } = 4;
		internal static int shadows { get; private set; }               // 0 off, 1 hard only, 2 hard and soft
		internal static int shadowProjection { get; private set; } = 1;  // 0 close fit, 1 stable fit
		internal static int shadowResolution { get; private set; }
		internal static bool softParticles { get; private set; }
		public static float shadowDistance { get; set; } = 150f;
		public static int shadowCascades { get; set; } = 4;
		public static int masterTextureLimit { get; set; }
		public static AnisotropicFiltering anisotropicFiltering { get; set; }
		public static float lodBias { get; set; } = 1f;
		public static int maximumLODLevel { get; set; }
		public static int particleRaycastBudget { get; set; } = 4096;
		public static bool softVegetation { get; set; } = true;
		public static int maxQueuedFrames { get; set; } = -1;
		public static int vSyncCount { get => G.DisplayServer.WindowGetVsyncMode() == G.DisplayServer.VSyncMode.Disabled ? 0 : 1; set => G.DisplayServer.WindowSetVsyncMode(value == 0 ? G.DisplayServer.VSyncMode.Disabled : G.DisplayServer.VSyncMode.Enabled); }
		public static int antiAliasing { get; set; }
		public static ColorSpace activeColorSpace => ColorSpace.Gamma;
		public static ColorSpace desiredColorSpace => ColorSpace.Gamma;
		public static BlendWeights blendWeights { get; set; } = BlendWeights.FourBones;
		public static int currentLevel => GetQualityLevel();
	}
	public enum ColorSpace { Uninitialized = -1, Gamma = 0, Linear = 1 }
	public enum BlendWeights { OneBone = 1, TwoBones = 2, FourBones = 4 }
	public sealed class LightmapData { public Texture2D lightmapFar { get; set; } public Texture2D lightmapNear { get; set; } }
	public static class LightmapSettings { public static LightmapData[] lightmaps { get; set; } = Array.Empty<LightmapData>(); public static LightmapsMode lightmapsMode { get; set; } }

	public static class Graphics
	{
		public static void Blit(Texture source, RenderTexture dest) => ImageEffects.Blit(source, dest, null, -1);
		public static void Blit(Texture source, RenderTexture dest, Material mat, int pass = -1) => ImageEffects.Blit(source, dest, mat, pass);
		public static void Blit(Texture source, Material mat, int pass = -1) => ImageEffects.Blit(source, RenderTexture.active, mat, pass);
		public static void BlitMultiTap(Texture source, RenderTexture dest, Material mat, params Vector2[] offsets) { }
		/// Unity: draws the mesh for one frame as a scene object (culled by the camera like any renderer, one layer, optional
		/// single camera). The material is the generated translation of its Unity shader; a camera with a targetTexture gets
		/// the mesh inside that camera's SubViewport, so only that camera renders it. Re-issued every frame by the caller;
		/// entries not drawn in the current frame are hidden.
		sealed class DrawnMesh { public G.MeshInstance3D node; public Mesh mesh; public Material mat; public Camera cam; public int submesh, frame = -1; }
		static readonly List<DrawnMesh> s_Drawn = new();
		static readonly HashSet<string> s_DrawMeshWarned = new();
		public static void DrawMesh(Mesh mesh, Vector3 position, Quaternion rotation, Material material, int layer, Camera camera = null, int submeshIndex = 0)
			=> DrawMesh(mesh, Matrix4x4.TRS(position, rotation, Vector3.one), material, layer, camera, submeshIndex, null, true, true);
		public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera = null, int submeshIndex = 0)
			=> DrawMesh(mesh, matrix, material, layer, camera, submeshIndex, null, true, true);
		public static void DrawMesh(Mesh mesh, Vector3 position, Quaternion rotation, Material material, int layer, Camera camera, int submeshIndex, MaterialPropertyBlock properties, bool castShadows, bool receiveShadows)
			=> DrawMesh(mesh, Matrix4x4.TRS(position, rotation, Vector3.one), material, layer, camera, submeshIndex, properties, castShadows, receiveShadows);
		public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera, int submeshIndex, MaterialPropertyBlock properties, bool castShadows, bool receiveShadows)
		{
			if (mesh == null || material?.shader == null) return;
			var gm = mesh.UploadGodot();
			var mm = GeneratedShaders.Build(material, null, false, null);
			if (gm == null || mm == null)
			{
				if (s_DrawMeshWarned.Add(material.shader?.m_Name ?? "")) Debug.LogWarning($"Graphics.DrawMesh: no generated material for '{material.shader?.m_Name}'");
				return;
			}
			// a draw for one camera must live in that camera's target viewport; until the viewport exists (first frame) skip it
			if (camera != null && (camera.targetTexture == null || camera.targetTexture.m_Viewport == null || !G.GodotObject.IsInstanceValid(camera.targetTexture.m_Viewport))) return;
			var entry = s_Drawn.FirstOrDefault(d => d.mesh == mesh && d.mat == material && d.cam == camera && d.submesh == submeshIndex);
			if (entry == null)
			{
				var node = new G.MeshInstance3D { Name = "DrawMesh_" + (material.name ?? "mat") };
				entry = new DrawnMesh { node = node, mesh = mesh, mat = material, cam = camera, submesh = submeshIndex };
				s_Drawn.Add(entry);
				// a camera with a targetTexture renders its own viewport: put the mesh there so no other camera draws it
				var host = camera?.targetTexture?.m_Viewport;
				if (host != null && G.GodotObject.IsInstanceValid(host)) host.AddChild(node);
				else (UnityRuntime.WorldRoot ?? UnityRuntime.GodotRoot)?.AddChild(node);
			}
			var n = entry.node;
			if (!G.GodotObject.IsInstanceValid(n)) return;
			var pos = matrix.MultiplyPoint3x4(Vector3.zero);
			var rot = Quaternion.LookRotation(matrix.GetColumn(2), matrix.GetColumn(1));
			var sc = new Vector3(matrix.GetColumn(0).magnitude, matrix.GetColumn(1).magnitude, matrix.GetColumn(2).magnitude);
			n.GlobalTransform = new G.Transform3D(new G.Basis(Transform.ToGodot(rot).Normalized()).Scaled(new G.Vector3(sc.x, sc.y, sc.z)), Transform.ToGodot(pos));
			n.Layers = RenderLayers.MaskForLayer(layer);
			if (entry.cam == null) n.Layers |= RenderLayers.CasterBits;   // no single camera: visible like any renderer
			n.Mesh = gm; n.MaterialOverride = mm;
			n.CastShadow = castShadows ? G.GeometryInstance3D.ShadowCastingSetting.On : G.GeometryInstance3D.ShadowCastingSetting.Off;
			n.Visible = true; entry.frame = Time.frameCount;
		}
		internal static void EndFrameDrawn() { foreach (var d in s_Drawn) if (d.frame != Time.frameCount && d.node != null && G.GodotObject.IsInstanceValid(d.node)) d.node.Visible = false; }
		public static void SetRenderTarget(RenderTexture rt) => RenderTexture.active = rt;
		/// Unity: draws the mesh immediately, with the pass last selected by Material.SetPass, in the current GL matrices
		/// (identity after GL.LoadIdentity -> mesh vertices are clip space, as Quads builds them for DepthOfField34).
		public static void DrawMeshNow(Mesh mesh, Vector3 position, Quaternion rotation) => DrawMeshNow(mesh, Matrix4x4.TRS(position, rotation, Vector3.one));
		public static void DrawMeshNow(Mesh mesh, Matrix4x4 matrix)
		{
			if (mesh == null) return;
			mesh.LoadGlbAttributes();
			var verts = new List<ImageEffects.GLVertex>();
			foreach (var sub in mesh.m_SubMeshes)
				foreach (int i in sub)
				{
					if (i < 0 || i >= mesh.m_Vertices.Length) continue;
					verts.Add(new ImageEffects.GLVertex
					{
						pos = mesh.m_Vertices[i],
						tc0 = i < mesh.m_UV.Length ? new Vector4(mesh.m_UV[i].x, mesh.m_UV[i].y, 0f, 1f) : new Vector4(0, 0, 0, 1),
						tc1 = i < mesh.m_UV2.Length ? new Vector4(mesh.m_UV2[i].x, mesh.m_UV2[i].y, 0f, 1f) : new Vector4(0, 0, 0, 1),
						color = i < mesh.m_Colors.Length ? mesh.m_Colors[i] : Color.white,
					});
				}
			if (verts.Count < 3) return;
			var mv = GL.s_Modelview;
			GL.s_Modelview = matrix;   // DrawMeshNow's matrix replaces the modelview for this draw
			try { ImageEffects.GLDraw(GL.TRIANGLES, verts, Material.s_CurrentPass, Material.s_CurrentPassIndex); }
			finally { GL.s_Modelview = mv; }
		}
	}
	public static class GL
	{
		public const int TRIANGLES = 4, TRIANGLE_STRIP = 5, QUADS = 7, LINES = 1;
		// Unity's GL is immediate-mode OpenGL: a projection + modelview pair, a primitive list (position, texcoord per
		// unit, colour), and the pass last selected by Material.SetPass. Misc/ImageEffects.GLDraw turns End() into one node
		// of the Blit chain (a 2D mesh in the active render target, see ImageEffects.GLDraw).
		internal static Matrix4x4 s_Modelview = Matrix4x4.identity, s_Projection = Matrix4x4.identity;
		static readonly Stack<Matrix4x4> s_MvStack = new(), s_ProjStack = new();
		static int s_Mode = -1;
		static readonly List<ImageEffects.GLVertex> s_Verts = new();
		static Vector4 s_Tc0, s_Tc1;
		static UnityEngine.Color s_Color = UnityEngine.Color.white;

		/// current clip-space position of a Unity vertex (GL.LoadOrtho maps 0..1 to [-1,1] like glOrtho(0,1,0,1,-1,100))
		internal static Vector3 Project(Vector3 p)
		{
			Vector4 c = s_Projection * (s_Modelview * new Vector4(p.x, p.y, p.z, 1f));
			if (Mathf.Abs(c.w) < 1e-8f) return new Vector3(0f, 0f, 0f);
			return new Vector3(c.x / c.w, c.y / c.w, c.z / c.w);
		}

		/// Unity: clears the current render target (RenderTexture.active, else the screen). Used by DepthOfField34/Tonemapping.
		public static void Clear(bool clearDepth, bool clearColor, Color backgroundColor, float depth = 1f)
			=> ImageEffects.ClearActive(RenderTexture.active, backgroundColor);
		/// SunShafts only (no map uses it): clears the target with the skybox. The chain already contains the drawn skybox, so
		/// clearing would replace it; there is nothing to do. Documented in PROGRESS.
		public static void ClearWithSkybox(bool clearDepth, Camera camera) { }
		public static void PushMatrix() { s_MvStack.Push(s_Modelview); s_ProjStack.Push(s_Projection); }
		public static void PopMatrix() { if (s_MvStack.Count > 0) s_Modelview = s_MvStack.Pop(); if (s_ProjStack.Count > 0) s_Projection = s_ProjStack.Pop(); }
		public static void LoadOrtho() { s_Modelview = Matrix4x4.identity; s_Projection = Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 100f); }
		public static void LoadIdentity() => s_Modelview = Matrix4x4.identity;
		/// Unity: ortho 0..pixelWidth, 0..pixelHeight with the origin top-left (y down)
		public static void LoadPixelMatrix() => LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
		public static void LoadPixelMatrix(float left, float right, float bottom, float top) { s_Modelview = Matrix4x4.identity; s_Projection = Matrix4x4.Ortho(left, right, bottom, top, -1f, 100f); }
		public static void LoadProjectionMatrix(Matrix4x4 mat) => s_Projection = mat;
		public static void MultMatrix(Matrix4x4 mat) => s_Modelview = s_Modelview * mat;
		public static void Begin(int mode) { s_Mode = mode; s_Verts.Clear(); s_Tc0 = s_Tc1 = new Vector4(0f, 0f, 0f, 1f); s_Color = UnityEngine.Color.white; }
		public static void End()
		{
			if (s_Mode < 0) return;
			ImageEffects.GLDraw(s_Mode, s_Verts, Material.s_CurrentPass, Material.s_CurrentPassIndex);
			s_Mode = -1; s_Verts.Clear();
		}
		public static void Vertex3(float x, float y, float z) => Vertex(new Vector3(x, y, z));
		public static void Vertex(Vector3 v)
		{
			if (s_Mode < 0) return;
			s_Verts.Add(new ImageEffects.GLVertex { pos = v, tc0 = s_Tc0, tc1 = s_Tc1, color = s_Color });
		}
		public static void TexCoord2(float x, float y) { s_Tc0 = new Vector4(x, y, 0f, 1f); }
		public static void TexCoord(Vector3 v) { s_Tc0 = new Vector4(v.x, v.y, v.z, 1f); }
		public static void MultiTexCoord2(int unit, float x, float y) { if (unit == 0) s_Tc0 = new Vector4(x, y, 0f, 1f); else s_Tc1 = new Vector4(x, y, 0f, 1f); }
		public static void Color(UnityEngine.Color c) => s_Color = c;
		public static void Viewport(Rect pixelRect) { }
		public static void Flush() { }
		public static bool wireframe { get; set; }
		public static Matrix4x4 modelview { get => s_Modelview; set => s_Modelview = value; }
		/// Unity: flips which face of the polygons is front-facing. The effects that use it (water reflection) draw through a
		/// generated pass whose culling is fixed at generation time, so the state is recorded only.
		public static bool revertBackfacing { get; private set; }
		public static void SetRevertBackfacing(bool revertBackFaces) => revertBackfacing = revertBackFaces;
	}
	public static class Gizmos
	{
		public static Color color { get; set; }
		public static Matrix4x4 matrix { get; set; }
		public static void DrawLine(Vector3 from, Vector3 to) { }
		public static void DrawWireSphere(Vector3 center, float radius) { }
		public static void DrawSphere(Vector3 center, float radius) { }
		public static void DrawWireCube(Vector3 center, Vector3 size) { }
		public static void DrawCube(Vector3 center, Vector3 size) { }
		public static void DrawIcon(Vector3 center, string name) { }
		public static void DrawIcon(Vector3 center, string name, bool allowScaling) { }
		public static void DrawRay(Vector3 from, Vector3 direction) { }
		public static void DrawRay(Ray r) { }
		public static void DrawGUITexture(Rect screenRect, Texture texture) { }
	}
	public static class GeometryUtility
	{
		public static Plane[] CalculateFrustumPlanes(Camera camera)
		{
			Matrix4x4 m = camera.projectionMatrix * camera.worldToCameraMatrix; var p = new Plane[6];
			Vector4 r0 = m.GetRow(0), r1 = m.GetRow(1), r2 = m.GetRow(2), r3 = m.GetRow(3);
			Vector4[] e = { r3 + r0, r3 - r0, r3 + r1, r3 - r1, r3 + r2, r3 - r2 };
			for (int i = 0; i < 6; i++) { var n = new Vector3(e[i].x, e[i].y, e[i].z); float l = n.magnitude; p[i] = new Plane(n / l, e[i].w / l); }
			return p;
		}
		public static bool TestPlanesAABB(Plane[] planes, Bounds bounds)
		{
			foreach (var pl in planes) { Vector3 n = pl.normal; Vector3 pv = new Vector3(n.x >= 0 ? bounds.max.x : bounds.min.x, n.y >= 0 ? bounds.max.y : bounds.min.y, n.z >= 0 ? bounds.max.z : bounds.min.z); if (pl.GetDistanceToPoint(pv) < 0) return false; }
			return true;
		}
	}
	public static class Caching { public static bool CleanCache() => true; public static bool ready => true; public static long spaceOccupied => CW.Port.LocalContent.CacheSize(); public static long maximumAvailableDiskSpace { get; set; } = long.MaxValue; public static bool enabled { get; set; } = true; public static bool IsVersionCached(string url, int version) => CW.Port.LocalContent.IsCached(url, version); public static bool Authorize(string name, string domain, long size, string signature) => true; }
	public static class Profiler { public static void BeginSample(string name) { } public static void EndSample() { } public static bool enabled { get; set; } }
	public static class Security { public static bool PrefetchSocketPolicy(string ip, int atPort) => true; public static bool PrefetchSocketPolicy(string ip, int atPort, int timeout) => true; }
	public sealed class Cursor
	{
		/// Unity: replace the mouse cursor with a texture (hotspot = pixel offset inside it); null/texture-less restores the default.
		public static void SetCursor(Texture2D texture, Vector2 hotspot, CursorMode cursorMode)
		{
			var tex = texture?.GodotTexture;
			Godot.Input.SetCustomMouseCursor(tex, Godot.Input.CursorShape.Arrow, tex != null ? new Godot.Vector2(hotspot.x, hotspot.y) : (Godot.Vector2?)null);
		}
	}
	public enum CursorMode { Auto = 0, ForceSoftware = 1 }
	public enum CursorLockMode { None = 0, Locked = 1, Confined = 2 }
	public class StateMachineBehaviour { }
	public sealed class Avatar : Object { }
	/// Mecanim Animator (Unity 4) on 3rd-person weapon LOD prefabs; the game drives those with legacy code.
	public class Animator : Behaviour { public Avatar avatar { get; set; } public RuntimeAnimatorController runtimeAnimatorController { get; set; } public bool applyRootMotion { get; set; } public float speed { get; set; } = 1f; }
	public sealed class RuntimeAnimatorController : Object { }
	public sealed class Sprite : Object { }
	public sealed class WaitForRealSeconds { }
	public sealed class MaterialPropertyBlock { public void SetColor(string n, Color c) { } public void SetFloat(string n, float f) { } public void SetTexture(string n, Texture t) { } public void SetVector(string n, Vector4 v) { } public void Clear() { } }
}
