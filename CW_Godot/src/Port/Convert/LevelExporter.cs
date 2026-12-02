using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CW.Port.Bundles
{
	/// A level bundle (Levels/<map>.unity3d: the scene file BuildPlayer-<map> + BuildPlayer-<map>.sharedAssets) -> the
	/// files UnityLoader reads, under an output root laid out like the dev pipeline's:
	///   data/unity/maps/<map>/Scenes/buildplayer-<map>.unity.json     the scene (every object of the scene file)
	///   data/unity/maps/<map>/assets/<guid>.json                       materials, terrain data, physic materials, ...
	///   assets/maps/<map>/<guid>.glb|.png|.ogg                         meshes, textures, audio
	///   data/unity/guid_index.json                                     merged index (paths: "converted://" = output root)
	internal sealed class LevelExporter
	{
		public const string Scheme = "converted://";
		readonly string m_Root; readonly System.Collections.Concurrent.ConcurrentDictionary<string, JsonObject> m_Index;
		/// converted web bundles {name: sha1} (data/webbundles/names.json), written with the index
		readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> m_WebNames = new();
		public int Files, Meshes, Textures, Audio, Json, Skipped, Clips;

		public LevelExporter(string root)
		{
			m_Root = root;
			// the project's custom tags (TagManager): data/project_settings.json, shipped by the dev build or made by ClientExport
			try { var ps = JsonNode.Parse(CW.Port.ProjectSettingsData.ReadText() ?? "{}"); JsonExporter.CustomTags = ps?["tags"]?.AsArray().Select(x => (string)x).ToList() ?? new(); } catch { }
			string ip = Path.Combine(root, "data/unity/guid_index.json");
			m_Index = new(File.Exists(ip) ? JsonNode.Parse(File.ReadAllText(ip))!.AsObject().ToDictionary(kv => kv.Key, kv => kv.Value!.AsObject().DeepClone().AsObject()) : new());
			string np = Path.Combine(root, "data/webbundles/names.json");
			if (File.Exists(np)) foreach (var (k, v) in JsonNode.Parse(File.ReadAllText(np))!.AsObject()) m_WebNames[k] = (string)v!;
		}

		public void SaveIndex()
		{
			var o = new JsonObject(); foreach (var (k, v) in m_Index) o[k] = v.DeepClone();
			Directory.CreateDirectory(Path.Combine(m_Root, "data/unity"));
			File.WriteAllText(Path.Combine(m_Root, "data/unity/guid_index.json"), o.ToJsonString());
			if (!m_WebNames.IsEmpty)
			{
				var n = new JsonObject(); foreach (var (k, v) in m_WebNames.OrderBy(x => x.Key)) n[k] = v;
				Directory.CreateDirectory(Path.Combine(m_Root, "data/webbundles"));
				File.WriteAllText(Path.Combine(m_Root, "data/webbundles/names.json"), n.ToJsonString());
			}
		}

		static readonly Regex s_ShaderName = new("Shader\\s+\"([^\"]+)\"");

		public void ExportLevel(string map, UnityWebBundle b, Action<string, double> progress = null)
		{
			var files = b.Files.Select(e => SerializedFile.Read(e.Name, b.FileBytes(e))).ToList();
			ExportLevel(map, files, files.FirstOrDefault(f => !f.Name.EndsWith(".sharedAssets", StringComparison.OrdinalIgnoreCase)), progress);
		}

		/// Unity's global managers (PlayerSettings, InputManager, TagManager, ...): in the client's mainData beside level 0's
		/// objects, not part of the scene
		static readonly HashSet<int> s_GlobalManagers = new() { 5, 6, 11, 13, 30, 47, 55, 71, 78, 94, 98, 116, 126, 129, 141, 142, 147, 149, 155 };

		/// a level from its scene file and the files of its assets (a level bundle's, or the client's mainData + sharedassets0)
		public void ExportLevel(string map, List<SerializedFile> files, SerializedFile scene, Action<string, double> progress = null)
		{
			NoteExternals(map, files);
			string area = "maps/" + map;
			string dataDir = Path.Combine(m_Root, "data/unity", area), assetDir = Path.Combine(m_Root, "assets", area);
			var prefabsOf = files.Where(f => f != scene).ToDictionary(f => f, f => RegisterPrefabs(f));
			Directory.CreateDirectory(Path.Combine(dataDir, "Scenes")); Directory.CreateDirectory(Path.Combine(dataDir, "assets")); Directory.CreateDirectory(assetDir);
			int total = files.Sum(f => f.Objects.Count), done = 0;
			foreach (var f in files)
			{
				bool isScene = f == scene;
				if (isScene)
				{
					// Meshes (decals, built into the scene) and physic materials stored in the scene file are assets of their own
					// in the dev pipeline: written beside the sharedAssets ones, and referenced by guid
					var split = new HashSet<long>(f.Objects.Where(o => o.ClassID is 43 or 134).Select(o => o.PathID));
					using var ms = new MemoryStream();
					using (var w = new Utf8JsonWriter(ms))
					{
						w.WriteStartObject(); w.WritePropertyName("objects"); w.WriteStartObject();
						foreach (var o in f.Objects)
						{
							progress?.Invoke(map, (double)++done / total);
							if (split.Contains(o.PathID) || s_GlobalManagers.Contains(o.ClassID)) continue;
							var n = TypeTreeReader.Read(f, o);
							JsonExporter.WriteObject(w, f, o, n, (file, pid) => string.Equals(file, f.Name, StringComparison.OrdinalIgnoreCase) && !split.Contains(pid));
						}
						w.WriteEndObject(); w.WriteEndObject();
					}
					File.WriteAllBytes(Path.Combine(dataDir, "Scenes", $"buildplayer-{map}.unity.json"), ms.ToArray());
					System.Threading.Interlocked.Increment(ref Files);
					foreach (var o in f.Objects.Where(o => split.Contains(o.PathID))) ExportAsset(area, f, o, TypeTreeReader.Read(f, o));
					continue;
				}
				// prefab hierarchies (GameObjects with Transforms in a sharedAssets file) are one json each: kind "prefab", the
				// root GameObject's path id as mainFileID (UnityLoader.LoadFile(asPrefab: true)); loose they could not be instantiated
				var prefabs = prefabsOf[f]; var inPrefab = new HashSet<long>(prefabs.Values.SelectMany(x => x));
				foreach (var (rootGo, members) in prefabs) ExportPrefab(area, f, rootGo, members);
				foreach (var o in f.Objects)
				{
					progress?.Invoke(map, (double)++done / total);
					if (inPrefab.Contains(o.PathID)) continue;
					ExportAsset(area, f, o, TypeTreeReader.Read(f, o));
				}
			}
		}

		/// An asset bundle (Entities/**, Events/**: weapons, hands, lods, mods, the winter event) -> its prefabs and assets under
		/// data/unity/entities/<bundle>/ and assets/entities/<bundle>/, plus data/unity/entities/<bundle>/bundle.json:
		///   {"name": .., "main": {guid, fileID, name, kind} | null, "assets": [{name, guid, fileID, kind}, ...]}
		/// from the bundle's own AssetBundle object (m_MainAsset, m_Container), which LocalContent.LoadBundle serves as
		/// mainAsset / Load(name). (The dev pipeline guessed the main asset: the prefab named like the bundle, else the first.)
		public JsonObject ExportBundle(string bundleName, UnityWebBundle b)
		{
			string area = "entities/" + bundleName;
			var files = b.Files.Select(e => SerializedFile.Read(e.Name, b.FileBytes(e))).ToList();
			NoteExternals(bundleName, files);
			var prefabsOf = files.ToDictionary(f => f, f => RegisterPrefabs(f));
			var refs = new List<(SerializedFile f, Node pptr, string key, bool main)>();
			foreach (var f in files)
			{
				var prefabs = prefabsOf[f]; var inPrefab = new HashSet<long>(prefabs.Values.SelectMany(x => x));
				foreach (var (rootGo, members) in prefabs) ExportPrefab(area, f, rootGo, members);
				foreach (var o in f.Objects)
				{
					if (inPrefab.Contains(o.PathID)) continue;
					var n = TypeTreeReader.Read(f, o);
					if (o.ClassID != 142) { ExportAsset(area, f, o, n); continue; }
					// AssetBundle: what the bundle exposes (resolved below, once every asset has its index entry)
					if (n.N("m_MainAsset")?.N("asset") is Node ma) refs.Add((f, ma, null, true));
					foreach (Node pair in n.A("m_Container") ?? new())
						if ((pair["second"] as Node)?.N("asset") is Node ap) refs.Add((f, ap, pair["first"] as string, false));
				}
			}
			JsonObject main = null; var assets = new JsonArray();
			foreach (var (f, pptr, key, isMain) in refs)
			{
				var (g, fid) = JsonExporter.Resolve(f, pptr, (_, _) => false);
				if (g == null || fid == 0) continue;
				var e = m_Index.TryGetValue(g, out var ie) ? ie : null;
				// the object's own name: a prefab member referenced by its root's guid is named by the prefab entry only when it IS the root
				string nm = e?["path"] is JsonNode pn ? ((string)pn).Split('/').Last() : key;
				var r = new JsonObject { ["name"] = nm, ["guid"] = g, ["fileID"] = fid.ToString(), ["kind"] = (string)e?["kind"] ?? "?", ["key"] = key };
				if (isMain) main = r; else assets.Add(r);
			}
			var manifest = new JsonObject { ["name"] = bundleName, ["main"] = main, ["assets"] = assets };
			Directory.CreateDirectory(Path.Combine(m_Root, "data/unity", area));
			File.WriteAllText(Path.Combine(m_Root, "data/unity", area, "bundle.json"), manifest.ToJsonString());
			System.Threading.Interlocked.Increment(ref Bundles);
			return manifest;
		}
		public int Bundles, WebBundles;
		/// files a bundle references outside itself (other than Unity's built-in resources): a reference into another bundle's
		/// prefab members would make the result depend on conversion order (PrefabMembers), so the converter reports them
		public readonly System.Collections.Concurrent.ConcurrentBag<string> CrossBundle = new();
		void NoteExternals(string bundle, List<SerializedFile> files)
		{
			var own = new HashSet<string>(files.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
			foreach (var f in files)
				foreach (var x in f.Externals)
				{
					string n = Path.GetFileName(x.Path), l = n.ToLowerInvariant();
					if (own.Contains(n) || l.EndsWith("unity default resources") || l.EndsWith("unity builtin extra")) continue;
					CrossBundle.Add(bundle + " -> " + n);
				}
		}

		/// A runtime web bundle (files/customization/camo/textures/*.unity3d: one camo texture each) -> the layout
		/// WebBundles.Load reads, keyed like the dev data by the SHA-1 of the bundle file (what the game hands
		/// AssetBundle.CreateFromMemory): data/webbundles/<sha1>/index.json + <texture>.png, and data/webbundles/names.json
		/// {bundle name: sha1} for when the download is gone (LocalContent.Resolve / LoadBundle).
		public void ExportWebBundle(string bundleName, string path)
		{
			var bytes = File.ReadAllBytes(path);
			string sha1 = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(bytes)).ToLowerInvariant();
			var b = UnityWebBundle.Read(path);
			string dir = Path.Combine(m_Root, "data/webbundles", sha1); Directory.CreateDirectory(dir);
			var assets = new JsonArray(); long mainPid = 0; string mainFile = null;
			var files = b.Files.Select(e => SerializedFile.Read(e.Name, b.FileBytes(e))).ToList();
			foreach (var f in files)
				foreach (var o in f.Objects.Where(o => o.ClassID == 142))
					if (TypeTreeReader.Read(f, o).N("m_MainAsset")?.N("asset") is Node ma && ma.L("m_FileID") == 0) { mainPid = ma.L("m_PathID"); mainFile = f.Name; }
			foreach (var f in files)
			{
				foreach (var o in f.Objects.Where(o => o.ClassID == 28))
				{
					var t = TextureDecoder.Read(TypeTreeReader.Read(f, o));
					if (t.Rgba == null) { System.Threading.Interlocked.Increment(ref Skipped); continue; }
					string file = t.Name + ".png";
					PngWriter.Save(Path.Combine(dir, file), t.Width, t.Height, t.Rgba);
					assets.Add(new JsonObject { ["kind"] = "texture", ["name"] = t.Name, ["file"] = file, ["main"] = f.Name == mainFile && o.PathID == mainPid, ["mipmaps"] = t.MipMap });
					System.Threading.Interlocked.Increment(ref Textures);
				}
			}
			File.WriteAllText(Path.Combine(dir, "index.json"), new JsonObject { ["name"] = bundleName, ["assets"] = assets }.ToJsonString());
			m_WebNames[bundleName] = sha1;
			System.Threading.Interlocked.Increment(ref WebBundles);
		}

		/// the prefab hierarchies of a file, and every member registered with its prefab's guid: a reference to an object
		/// inside another prefab (its Transform, a component) is written as {prefab guid, member fileID}, the form the dev
		/// pipeline's data has and UnityLoader resolves (before, such references got a guid of their own that no index held)
		static Dictionary<long, HashSet<long>> RegisterPrefabs(SerializedFile f)
		{
			var prefabs = Prefabs(f);
			foreach (var (rootGo, members) in prefabs)
			{
				string g = JsonExporter.GuidFor(f.Name, rootGo);
				foreach (var m in members) JsonExporter.PrefabMembers[(f.Name.ToLowerInvariant(), m)] = g;
			}
			return prefabs;
		}

		static byte[] FontBytes(Node n) => (n["m_FontData"] is Node v ? v["Array"] : n["m_FontData"]) as byte[];

		static long Pid(Node p) => p == null || p.L("m_FileID") != 0 ? 0 : p.L("m_PathID");

		/// root GameObject path id -> the path ids of every object of its hierarchy (GameObjects, Transforms, components)
		static Dictionary<long, HashSet<long>> Prefabs(SerializedFile f)
		{
			var tr = new Dictionary<long, (long go, long father)>(); var comps = new Dictionary<long, List<long>>();
			foreach (var o in f.Objects)
			{
				if (o.ClassID != 4 && o.ClassID != 1) continue;
				var n = TypeTreeReader.Read(f, o);
				if (o.ClassID == 4) tr[o.PathID] = (Pid(n.N("m_GameObject")), Pid(n.N("m_Father")));
				else comps[o.PathID] = (n.A("m_Component") ?? new()).Cast<Node>().Select(c => Pid(c["second"] as Node)).Where(x => x != 0).ToList();
			}
			var kids = tr.Where(kv => kv.Value.father != 0).GroupBy(kv => kv.Value.father).ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToList());
			var result = new Dictionary<long, HashSet<long>>();
			foreach (var (tid, (go, father)) in tr)
			{
				if (father != 0 || go == 0 || !comps.ContainsKey(go)) continue;
				var members = new HashSet<long>(); var stack = new Stack<long>(); stack.Push(tid);
				while (stack.Count > 0)
				{
					long t = stack.Pop(); if (!members.Add(t)) continue;
					long g = tr[t].go; if (g != 0 && members.Add(g) && comps.TryGetValue(g, out var cs)) foreach (var c in cs) members.Add(c);
					if (kids.TryGetValue(t, out var ch)) foreach (var c in ch) stack.Push(c);
				}
				result[go] = members;
			}
			return result;
		}

		void ExportPrefab(string area, SerializedFile f, long rootGo, HashSet<long> members)
		{
			string guid = JsonExporter.GuidFor(f.Name, rootGo);
			using var ms = new MemoryStream();
			string name = "";
			using (var w = new Utf8JsonWriter(ms))
			{
				w.WriteStartObject(); w.WritePropertyName("objects"); w.WriteStartObject();
				foreach (var o in f.Objects.Where(o => members.Contains(o.PathID)))
				{
					var n = TypeTreeReader.Read(f, o);
					if (o.PathID == rootGo) name = n.S("m_Name") ?? "";
					JsonExporter.WriteObject(w, f, o, n, (file, pid) => string.Equals(file, f.Name, StringComparison.OrdinalIgnoreCase) && members.Contains(pid));
				}
				w.WriteEndObject(); w.WriteEndObject();
			}
			Directory.CreateDirectory(Path.Combine(m_Root, "data/unity", area, "assets"));
			File.WriteAllBytes(Path.Combine(m_Root, "data/unity", area, "assets", guid + ".json"), ms.ToArray());
			m_Index[guid] = new JsonObject { ["path"] = $"{area}/{name}", ["kind"] = "prefab", ["json"] = $"{area}/assets/{guid}.json", ["class"] = 1, ["mainFileID"] = rootGo.ToString() };
			System.Threading.Interlocked.Increment(ref Json);
		}

		void ExportAsset(string area, SerializedFile f, SerializedFile.ObjectInfo o, Node n)
		{
					string guid = JsonExporter.GuidFor(f.Name, o.PathID), name = n.S("m_Name") ?? "";
				string dataDir = Path.Combine(m_Root, "data/unity", area), assetDir = Path.Combine(m_Root, "assets", area);
				Directory.CreateDirectory(Path.Combine(dataDir, "assets")); Directory.CreateDirectory(assetDir);
				var entry = new JsonObject { ["path"] = $"{area}/{name}" };
				switch (o.ClassID)
				{
					case 43:
					{
						var mesh = MeshReader.Read(n);
						File.WriteAllBytes(Path.Combine(assetDir, guid + ".glb"), GlbWriter.Write(mesh));
						entry["kind"] = "mesh"; entry["glb"] = $"{Scheme}assets/{area}/{guid}.glb"; System.Threading.Interlocked.Increment(ref Meshes);
							// skinned meshes: the bind poses (Unity space, row-major 4x4 per bone); the runtime builds the Skeleton3D / Skin from them
							if (mesh.BindPoses is { Length: > 0 } bp) entry["bindposes"] = new JsonArray(bp.Select(f => (JsonNode)f).ToArray());
							break;
					}
					case 28: case 89:
					{
						var t = o.ClassID == 89 ? TextureDecoder.ReadCubemap(n) : TextureDecoder.Read(n);
						if (t.Rgba == null) { System.Threading.Interlocked.Increment(ref Skipped); return; }
						PngWriter.Save(Path.Combine(assetDir, guid + ".png"), t.Width, t.Height, t.Rgba);
						entry["kind"] = "texture"; entry["res"] = $"{Scheme}assets/{area}/{guid}.png";
						entry["import"] = new JsonObject { ["wrapMode"] = t.WrapMode.ToString(), ["filterMode"] = t.FilterMode.ToString(), ["aniso"] = t.Aniso.ToString(), ["mipmaps"] = t.MipMap ? "1" : "0" };
						if (o.ClassID == 89) entry["import"]!["textureType"] = "5";   // TextureImporter cubemap: UnityLoader builds it with Cubemap.FromStrip
						System.Threading.Interlocked.Increment(ref Textures); break;
					}
					case 83:
					{
						var a = AudioReader.Read(n);
						File.WriteAllBytes(Path.Combine(assetDir, guid + "." + a.Extension), a.Bytes);
						entry["kind"] = "audio"; entry["res"] = $"{Scheme}assets/{area}/{guid}.{a.Extension}"; System.Threading.Interlocked.Increment(ref Audio); break;
					}
					case 74:    // AnimationClip -> clips/<guid>.json (UnityLoader.LoadClip)
					{
						var fobj = f; 
						var clip = ClipExporter.Export(n, pp => { var (g, fid) = JsonExporter.Resolve(fobj, pp, (_, _) => false); return fid == 0 ? new JsonObject { ["fileID"] = 0 } : new JsonObject { ["fileID"] = fid, ["guid"] = g, ["type"] = 2 }; });
						Directory.CreateDirectory(Path.Combine(m_Root, "data/unity/clips"));
						File.WriteAllText(Path.Combine(m_Root, "data/unity/clips", guid + ".json"), clip.ToJsonString());
						entry["kind"] = "clip"; entry["json"] = $"clips/{guid}.json"; System.Threading.Interlocked.Increment(ref Clips); break;
					}
					case 128 when FontBytes(n) is { Length: > 4 } fb:   // Font: the TTF/OTF inside is a file of its own (loader: kind "font")
					{
						string ext = fb[0] == 'O' && fb[1] == 'T' && fb[2] == 'T' && fb[3] == 'O' ? "otf" : "ttf";
						File.WriteAllBytes(Path.Combine(assetDir, guid + "." + ext), fb);
						entry["kind"] = "font"; entry["res"] = $"{Scheme}assets/{area}/{guid}.{ext}"; System.Threading.Interlocked.Increment(ref Json); break;
					}
					case 115:   // MonoScript: the class the MonoBehaviours run
						entry["kind"] = "script"; entry["script"] = n.S("m_ClassName"); entry["namespace"] = n.S("m_Namespace") ?? ""; break;
					case 48:    // Shader: looked up by name
					{
						var src = n.S("m_Script") ?? ""; var m = s_ShaderName.Match(src);
						entry["kind"] = "shader"; entry["name"] = m.Success ? m.Groups[1].Value : name; break;
					}
					default:
					{
						using var ms = new MemoryStream();
						using (var w = new Utf8JsonWriter(ms))
						{
							w.WriteStartObject(); w.WritePropertyName("objects"); w.WriteStartObject();
							long pid = o.PathID;
							JsonExporter.WriteObject(w, f, o, n, (file, p) => string.Equals(file, f.Name, StringComparison.OrdinalIgnoreCase) && p == pid);
							w.WriteEndObject(); w.WriteEndObject();
						}
						File.WriteAllBytes(Path.Combine(dataDir, "assets", guid + ".json"), ms.ToArray());
						entry["kind"] = o.ClassID switch { 21 => "material", 134 => "physicMaterial", 84 => "renderTexture", _ => "asset" };
						entry["json"] = $"{area}/assets/{guid}.json"; entry["class"] = o.ClassID; entry["mainFileID"] = o.PathID.ToString();
						System.Threading.Interlocked.Increment(ref Json); break;
					}
				}
				m_Index[guid] = entry;
		}
	}
}
