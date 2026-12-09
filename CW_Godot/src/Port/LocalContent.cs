using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// Serves the game's content URLs (formerly cdn-01.contractwarsgame.com) from the local install + converted data.
	///  .../Levels/<name>.meta      -> {"size": <real size of the installed bundle>}  (what the CDN returned)
	///  .../<name>.unity3d          -> the installed bundle bytes (game only checks for errors / passes to AssetBundle)
	///  CW.Port.WebRequest.assetBundle for a bundle-> AssetBundle whose mainAsset is the same-named prefab (scene bundles: LoadLevel).
	internal static class LocalContent
	{
		static string CacheDir => Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".wine/drive_c/Games/CWClient/Cache");
		static readonly string[] SceneBundles = { "build", "add", "bay7", "preweapon", "bay7_add" };
		/// the CDN mirror (bare bundles, CDN .meta next to them, static images), filled by _tools/fetch_cdn_*.py on the dev
		/// machine or by the launcher (Port/Launcher): $CW_CDN_DIR, else the install folder chosen in the launcher
		/// (InstallDir: <dir>/cdn), else the dev mirror when present, else user://cdn
		internal static string CdnRoot => s_CdnRoot ??= ResolveCdnRoot();
		static string s_CdnRoot;
		internal static void ResetCdnRoot() => s_CdnRoot = null;
		static string ResolveCdnRoot()
		{
			string env = Environment.GetEnvironmentVariable("CW_CDN_DIR");
			if (!string.IsNullOrEmpty(env)) return env;
			if (InstallDir.Cdn is string inst) return inst;
			string dev = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Desktop/CW/Unity/_cdn");
			if (Directory.Exists(dev)) return dev;
			return Godot.ProjectSettings.GlobalizePath("user://cdn");
		}
		static string CdnDir => Path.Combine(CdnRoot, "Levels");
		/// a scene bundle = installed scene, or a map converted by _tools/import_map.py (data/unity/maps/<map>/, incl. <map>_add)
		static bool IsSceneBundle(string name) =>
			SceneBundles.Contains(name) || Godot.DirAccess.DirExistsAbsolute(Godot.ProjectSettings.GlobalizePath("res://data/unity/maps/" + (name.EndsWith("_add") ? name[..^4] : name)))
			// a level the converter wrote (HISTORY.md (CONVERTER): server_add, ... once the dev data is gone)
			|| UnityLoader.UseConverted && Directory.Exists(Path.Combine(UnityLoader.ConvertedRoot, "data/unity/maps", name));

		internal static void Install()
		{
			CW.Port.ContentResolver.Handlers.Add(Resolve);
			AssetBundle.Loader = LoadBundle;
			AssetBundle.MemoryLoader = FromMemory;
		}
		/// Caching.IsVersionCached: the installed Cache file's 4-byte prefix is the cached bundle version (written by the game's
		/// StandaloneCacher), and Unity's "version 0 = any cached copy" rule applies. Bundles we only have as a CDN mirror or a
		/// converted map stand in for the cache entry (the original bundled them with the current version).
		internal static bool IsCached(string url, int version)
		{
			string name = BundleName(url);
			if (name == null) return false;
			string bundle = Path.Combine(CacheDir, name + ".unity3d");
			if (File.Exists(bundle))
			{
				using var fs = File.OpenRead(bundle);
				var head = new byte[4];
				if (fs.Read(head, 0, 4) == 4) return version == 0 || BitConverter.ToInt32(head, 0) == version;
				return false;
			}
			if (File.Exists(Path.Combine(CdnDir, name + ".unity3d")) || CW.Port.Bundles.ConvertedMarker.HasLevel(name) || IsSceneBundle(name)) return true;
			if (HasConvertedBundle(name)) return true;
			if (Godot.FileAccess.FileExists("res://data/unity/" + name + ".prefab.json")) return true;
			return EntityPrefab(name) != null;
		}
		/// bytes in the installed Cache (Caching.spaceOccupied)
		internal static long CacheSize()
		{
			try { return Directory.Exists(CacheDir) ? Directory.GetFiles(CacheDir).Sum(f => new FileInfo(f).Length) : 0; } catch { return 0; }
		}
		static string BundleName(string url)
		{
			string u = url.Split('?')[0];
			string f = u.Substring(u.LastIndexOf('/') + 1);
			if (f.EndsWith(".unity3d") || f.EndsWith(".meta")) return Path.GetFileNameWithoutExtension(f);
			return null;
		}
		static bool Resolve(string url, byte[] post, out byte[] data, out string error)
		{
			data = null; error = null;
			// any public CDN file mirrored under _cdn/ (fetch_cdn_levels.py / fetch_cdn_urls.py), same relative path
			int sa = url.IndexOf("/standalone/", StringComparison.Ordinal);
			string cdnRel = sa >= 0 ? url[(sa + "/standalone/".Length)..].Split('?')[0] : null;
			string name = BundleName(url);
			// a converted asset bundle whose download is gone (the launcher deletes them once everything is converted): an empty
			// body, so WebRequest.assetBundle falls back to AssetBundle.FromUrl -> LoadBundle -> ConvertedBundle
			if (name != null && url.Split('?')[0].EndsWith(".unity3d") && HasConvertedBundle(name) && !File.Exists(Path.Combine(CacheDir, name + ".unity3d"))
				&& !(cdnRel != null && File.Exists(Path.Combine(CdnRoot, cdnRel))))
			{ data = Array.Empty<byte>(); return true; }
			// its .meta (Downloader.DownloadMeta, before every bundle download): the CDN's {"size": n} only feeds the progress bar,
			// and an empty body is read as "no size" (the CDN serves the <map>_add metas that way). Without this answer offline
			// play had none (the replay keeps no CDN files): every weapon and attachment loaded on demand failed (mastering
			// weapons, scopes, mods: "no recorded response for cdn-01 .../mastering/mods/<mod>.meta")
			if (name != null && url.Split('?')[0].EndsWith(".meta") && HasConvertedBundle(name) && !File.Exists(Path.Combine(CacheDir, name + ".unity3d"))
				&& !(cdnRel != null && File.Exists(Path.Combine(CdnRoot, cdnRel))))
			{ data = Array.Empty<byte>(); return true; }
			// the same for a converted map's scene bundle (Levels/<map>.unity3d, <map>_add): LoadBundle gives an empty scene
			// bundle and Levels.cs loads the scene from the converted install (an install without the original's Cache)
			if (name != null && url.Split('?')[0].EndsWith(".unity3d") && UnityLoader.UseConverted
				&& Directory.Exists(Path.Combine(UnityLoader.ConvertedRoot, "data/unity/maps", name)) && !File.Exists(Path.Combine(CacheDir, name + ".unity3d"))
				&& !(cdnRel != null && File.Exists(Path.Combine(CdnRoot, cdnRel))))
			{ data = Array.Empty<byte>(); return true; }
			if (cdnRel != null && name != null && !File.Exists(Path.Combine(CacheDir, name + ".unity3d")))
			{
				string mirror = Path.Combine(CdnRoot, cdnRel);
				if (File.Exists(mirror) && !cdnRel.EndsWith(".meta"))
				{
					data = File.ReadAllBytes(mirror); string h = Hash(data);
					// runtime web bundles (camo textures, ...) are exported by content hash (data/webbundles/<sha1>):
					// leave those to WebBundles; only level/entity bundles are claimed by name
					if (!Godot.FileAccess.FileExists("res://data/webbundles/" + h.ToLowerInvariant() + "/index.json")) s_ByContent[h] = name;
					return true;
				}
				if (cdnRel.EndsWith(".meta") && File.Exists(mirror)) { data = File.ReadAllBytes(mirror); return true; }
			}
			// other mirrored static files (help/menu images, camo previews, ...): served as-is
			if (cdnRel != null && name == null && File.Exists(Path.Combine(CdnRoot, cdnRel))) { data = File.ReadAllBytes(Path.Combine(CdnRoot, cdnRel)); return true; }
			if (name == null) return false;
			string bundle = Path.Combine(CacheDir, name + ".unity3d");
			if (!File.Exists(bundle))
			{
				string cdn = Path.Combine(CdnDir, name + ".unity3d");
				if (!File.Exists(cdn)) return false;   // not available locally (e.g. CDN camo/mod bundles): WebArchive
				if (url.Split('?')[0].EndsWith(".meta")) { data = File.ReadAllBytes(Path.Combine(CdnDir, name + ".meta")); return true; }
				data = File.ReadAllBytes(cdn); s_ByContent[Hash(data)] = name; return true;
			}
			if (url.Split('?')[0].EndsWith(".meta")) { data = Encoding.UTF8.GetBytes("{\"size\":" + new FileInfo(bundle).Length + "}"); return true; }
			// installed Cache files carry StandaloneCacher's 4-byte version prefix; the CDN served the bare bundle
			var raw = File.ReadAllBytes(bundle);
			data = raw.Length > 4 ? raw[4..] : Array.Empty<byte>();
			s_ByContent[Hash(data)] = name;
			return true;
		}
		/// index in Globals.I.maps of the first map whose level bundle is installed (offline hosting default)
		internal static int FirstInstalledMap()
		{
			for (int i = 0; i < Globals.I.maps.Length; i++)
			{
				var f = new FileInfo(Path.Combine(CacheDir, Globals.I.maps[i].Name + ".unity3d"));
				if ((f.Exists && f.Length > 4) || IsSceneBundle(Globals.I.maps[i].Name) && Globals.I.maps[i].Name != "build") return i;
			}
			return 0;
		}
		static readonly Dictionary<string, string> s_ByContent = new();
		static readonly HashSet<string> s_Unknown = new();
		// perf: a byte[] is hashed once (Resolve hashes the bytes it serves, FromMemory gets the same array back)
		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], string> s_HashOf = new();
		static string Hash(byte[] b)
		{
			if (s_HashOf.TryGetValue(b, out var h)) return h;
			h = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(b));
			s_HashOf.AddOrUpdate(b, h);
			return h;
		}
		// perf: content hash of each installed Cache file (without the 4-byte version prefix), recomputed only when the file changes
		static readonly Dictionary<string, (long len, DateTime mtime, string hash)> s_CacheHashes = new();
		static string CacheFileHash(string f)
		{
			var fi = new FileInfo(f);
			if (s_CacheHashes.TryGetValue(f, out var c) && c.len == fi.Length && c.mtime == fi.LastWriteTimeUtc) return c.hash;
			var raw = File.ReadAllBytes(f);
			string h = raw.Length > 4 ? Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(raw.AsSpan(4))) : null;
			s_CacheHashes[f] = (fi.Length, fi.LastWriteTimeUtc, h);
			return h;
		}
		/// AssetBundle.CreateFromMemory(bytes): identify the bundle by its content (bytes we served or the installed Cache)
		static AssetBundle FromMemory(byte[] bytes)
		{
			string h = Hash(bytes);
			if (s_Unknown.Contains(h)) return WebBundles.Load(h, bytes);
			if (!s_ByContent.TryGetValue(h, out var name) && Directory.Exists(CacheDir))   // no original install (Wine) on this machine: nothing to match
				foreach (var f in Directory.GetFiles(CacheDir, "*.unity3d")) { if (CacheFileHash(f) == h) { name = Path.GetFileNameWithoutExtension(f); s_ByContent[h] = name; break; } }
			if (name == null) { s_Unknown.Add(h); return WebBundles.Load(h, bytes); }
			return LoadBundle(name + ".unity3d");
		}
		/// data/unity/entities/<bundle>/**.prefab.json (import_entities.py): the prefab named like the bundle, else the first
		static string EntityPrefab(string name)
		{
			string dir = Godot.ProjectSettings.GlobalizePath("res://data/unity/entities/" + name);
			if (!Directory.Exists(dir)) return null;
			var all = Directory.GetFiles(dir, "*.prefab.json", SearchOption.AllDirectories).OrderBy(f => f).ToList();
			if (all.Count == 0) return null;
			var pick = all.FirstOrDefault(f => Path.GetFileName(f).Equals(name + ".prefab.json", StringComparison.OrdinalIgnoreCase)) ?? all[0];
			return Path.GetRelativePath(Godot.ProjectSettings.GlobalizePath("res://data/unity"), pick).Replace('\\', '/');
		}
		/// <converted root>/data/unity/entities/<bundle>/bundle.json (LevelExporter.ExportBundle), when converted data is in use
		static string ConvertedBundleManifest(string name)
		{
			if (!UnityLoader.UseConverted) return null;
			string p = Path.Combine(UnityLoader.ConvertedRoot, "data/unity/entities", name, "bundle.json");
			return File.Exists(p) ? p : null;
		}
		/// a converted bundle of either kind exists for this name (entity/event manifest or camo web bundle)
		static bool HasConvertedBundle(string name) => ConvertedBundleManifest(name) != null || WebBundles.ConvertedSha1(name) != null;
		/// a converted asset bundle: mainAsset = the bundle's own m_MainAsset, Load(name) = its root prefabs by name (as the
		/// dev-data path serves them), loaded through the converted guid index
		static AssetBundle ConvertedBundle(string name)
		{
			string mp = ConvertedBundleManifest(name);
			if (mp == null) return null;
			var b = new AssetBundle { name = name, m_Key = name };
			using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(mp));
			CW.Port.Object Load(System.Text.Json.JsonElement e)
			{
				var t = e.GetProperty("kind").GetString() == "prefab" ? typeof(GameObject) : typeof(CW.Port.Object);
				return UnityLoader.Asset(e.GetProperty("guid").GetString(), e.GetProperty("fileID").GetString(), t);
			}
			foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
			{
				if (a.GetProperty("kind").GetString() != "prefab") continue;
				if (Load(a) is GameObject go && !b.m_Assets.ContainsKey(go.name)) b.m_Assets[go.name] = go;
			}
			if (doc.RootElement.GetProperty("main") is { ValueKind: System.Text.Json.JsonValueKind.Object } m)
			{
				b.m_MainAsset = Load(m);
				if (b.m_MainAsset != null && !b.m_Assets.ContainsKey(b.m_MainAsset.name)) b.m_Assets[b.m_MainAsset.name] = b.m_MainAsset;
			}
			if (b.m_MainAsset == null) CW.Port.Log.Warning("[converted] bundle " + name + ": no main asset");
			CW.Port.Log.Info($"[converted] bundle {name}: main {b.m_MainAsset?.name ?? "-"}, {b.m_Assets.Count} prefabs");
			return b;
		}
		static readonly Dictionary<string, AssetBundle> s_Bundles = new();
		static AssetBundle LoadBundle(string url)
		{
			string name = BundleName(url) ?? Path.GetFileNameWithoutExtension(url);
			if (s_Bundles.TryGetValue(name, out var b)) return b;
			if (ConvertedBundle(name) is { } cb) return s_Bundles[name] = cb;
			if (WebBundles.ConvertedSha1(name) is { } wsha) return s_Bundles[name] = WebBundles.Load(wsha.ToUpperInvariant(), null);
			b = new AssetBundle { name = name, m_Key = name };
			if (!IsSceneBundle(name))
			{
				// prefab bundle: main asset = <name>.prefab from the converted project
				string json = name + ".prefab.json";
				if (Godot.FileAccess.FileExists("res://data/unity/" + json))
				{
					var roots = UnityLoader.LoadFile(json, asPrefab: true);
					b.m_MainAsset = roots.FirstOrDefault();
					foreach (var r in roots) b.m_Assets[r.name] = r;
				}
				else if (EntityPrefab(name) is string ej)
				{
					var roots = UnityLoader.LoadFile(ej, asPrefab: true);
					b.m_MainAsset = roots.FirstOrDefault();
					foreach (var r in roots) b.m_Assets[r.name] = r;
				}
				else CW.Port.Log.Warning("bundle has no converted prefab: " + name);
			}
			s_Bundles[name] = b;
			return b;
		}
	}
}

namespace CW.Port
{
	/// Bundles downloaded from the CDN at runtime (camouflage textures, ...), recorded in the WebArchive and extracted
	/// offline by `_tools/extract_web_bundles.py` (patched AssetRipper) into data/webbundles/<sha1>/index.json.
	internal static class WebBundles
	{
		static readonly Dictionary<string, AssetBundle> s_Cache = new();
		/// converted web bundles (LevelExporter.ExportWebBundle): <converted root>/data/webbundles/names.json {name: sha1}
		static Dictionary<string, string> s_ConvNames;
		internal static string ConvertedSha1(string name)
		{
			if (!UnityLoader.UseConverted) return null;
			if (s_ConvNames == null)
			{
				s_ConvNames = new();
				string np = System.IO.Path.Combine(UnityLoader.ConvertedRoot, "data/webbundles/names.json");
				if (System.IO.File.Exists(np))
					foreach (var p in System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(np)).RootElement.EnumerateObject()) s_ConvNames[p.Name] = p.Value.GetString();
			}
			return s_ConvNames.TryGetValue(name, out var s) ? s : null;
		}
		internal static AssetBundle Load(string sha1, byte[] bytes)
		{
			if (s_Cache.TryGetValue(sha1, out var b)) { CW.Port.LoadTiming.Note("CDN bundle load (cache hit)"); return b; }
			string conv = UnityLoader.UseConverted ? System.IO.Path.Combine(UnityLoader.ConvertedRoot, "data/webbundles", sha1.ToLowerInvariant()) : null;
			if (conv != null && System.IO.File.Exists(System.IO.Path.Combine(conv, "index.json")))
			{
				b = new AssetBundle { name = sha1, m_Key = sha1 };
				using var cdoc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(conv, "index.json")));
				foreach (var a in cdoc.RootElement.GetProperty("assets").EnumerateArray())
				{
					if (a.GetProperty("kind").GetString() != "texture") continue;
					long t0 = CW.Port.LoadTiming.Start();
					var img = Godot.Image.LoadFromFile(System.IO.Path.Combine(conv, a.GetProperty("file").GetString()));
					// mips as the bundle's texture had them (the dev data imported them with the same setting)
					if (a.TryGetProperty("mipmaps", out var mm) && mm.GetBoolean()) img.GenerateMipmaps();
					var o = new Texture2D(Godot.ImageTexture.CreateFromImage(img), a.GetProperty("name").GetString());
					CW.Port.LoadTiming.Stop("CDN texture load (converted)", t0);
					b.m_Assets[o.name] = o;
					if (a.GetProperty("main").GetBoolean()) b.m_MainAsset = o;
				}
				if (CW.CWBoot.DebugMode) CW.Port.Log.Info($"[converted] web bundle {sha1}: main {b.m_MainAsset?.name ?? "-"}");
				return s_Cache[sha1] = b;
			}
			string dir = "res://data/webbundles/" + sha1.ToLowerInvariant() + "/";
			if (!Godot.FileAccess.FileExists(dir + "index.json"))
			{
				CW.Port.Log.Warning("[WebBundles] not extracted yet: " + sha1 + " (run _tools/extract_web_bundles.py)");
				return s_Cache[sha1] = null;
			}
			b = new AssetBundle { name = sha1, m_Key = sha1 };
			using var doc = System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString(dir + "index.json"));
			foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
			{
				string kind = a.GetProperty("kind").GetString(), aname = a.GetProperty("name").GetString(), file = a.GetProperty("file").GetString();
				CW.Port.Object o = null;
				if (kind == "texture")
				{
					long t0 = CW.Port.LoadTiming.Start();
					// NATIVE_PLAN 1.3: the imported copy (_tools/import_cdn_textures.py) when present
					string imported = "res://assets/cdn/" + sha1.ToLowerInvariant() + "/" + file;
					if (Godot.ResourceLoader.Exists(imported))
					{
						o = new Texture2D(Godot.GD.Load<Godot.Texture2D>(imported), aname);
						CW.Port.LoadTiming.Stop("CDN texture load (imported res://)", t0);
					}
					else
					{
						var img = Godot.Image.LoadFromFile(Godot.ProjectSettings.GlobalizePath(dir + file));
						o = new Texture2D(Godot.ImageTexture.CreateFromImage(img), aname);
						CW.Port.LoadTiming.Stop("CDN texture load (Image.LoadFromFile, no import)", t0);
					}
				}
				if (o == null) continue;
				b.m_Assets[aname] = o;
				if (a.TryGetProperty("main", out var m) && m.GetBoolean()) b.m_MainAsset = o;
			}
			return s_Cache[sha1] = b;
		}
	}
}
