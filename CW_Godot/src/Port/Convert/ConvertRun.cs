using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace CW.Port.Bundles
{
	/// What the launcher has converted, kept in <converted root>/converted.json:
	///   {"bundles": {"Levels/bay5.unity3d": <size of the downloaded file>, ...}, "notConverted": [...], "complete": bool}
	/// "complete" is true only when EVERY .unity3d of the CDN manifest is converted: only then are the downloaded
	/// bundles redundant, and only then does the launcher delete them (CdnFiles.RemoveConverted).
	internal static class ConvertedMarker
	{
		internal static string Root => UnityLoader.ConvertedRoot ?? InstallDir.Converted ?? Godot.ProjectSettings.GlobalizePath("user://converted");
		static string FilePath => System.IO.Path.Combine(Root, "converted.json");
		static Dictionary<string, long> s_Bundles; static bool s_Complete;

		static void Load()
		{
			if (s_Bundles != null) return;
			s_Bundles = new(); s_Complete = false;
			try
			{
				if (!File.Exists(FilePath)) return;
				var o = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();
				foreach (var kv in o["bundles"]!.AsObject()) s_Bundles[kv.Key] = (long)kv.Value!;
				s_Complete = (bool)o["complete"]!;
			}
			catch { s_Bundles = new(); s_Complete = false; }
		}
		internal static bool Complete { get { Load(); return s_Complete; } }
		/// forget the cached marker (the install folder changed)
		internal static void Reset() => s_Bundles = null;
		/// the downloaded bundle `rel` (e.g. "Levels/bay5.unity3d") was converted when it had this size
		internal static bool Has(string rel, long size) { Load(); return s_Bundles.TryGetValue(rel, out long s) && (size < 0 || s == size); }
		internal static bool HasLevel(string name) { Load(); return s_Complete && s_Bundles.ContainsKey("Levels/" + name + ".unity3d"); }
		internal static IReadOnlyDictionary<string, long> Bundles { get { Load(); return s_Bundles; } }

		internal static void Save(Dictionary<string, long> bundles, List<string> notConverted)
		{
			Directory.CreateDirectory(Root);
			var o = new JsonObject
			{
				["bundles"] = new JsonObject(bundles.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode)kv.Value))),
				["notConverted"] = new JsonArray(notConverted.Take(50).Select(x => (JsonNode)x).ToArray()),
				["complete"] = notConverted.Count == 0,
			};
			File.WriteAllText(FilePath + ".tmp", o.ToJsonString()); File.Move(FilePath + ".tmp", FilePath, true);
			s_Bundles = null;
		}
	}

	/// The launcher's Converting stage: converts the downloaded bundles to the files the game loads (LevelExporter) on a
	/// worker thread; the UI polls the public fields. Levels (ExportLevel) and asset bundles (Entities/**, Events/**:
	/// ExportBundle) and web bundles (files/**, camo textures: ExportWebBundle) are converted; anything else of the
	/// manifest stays in `NotConverted` and the run is not "complete" (nothing is deleted) until it has a converter.
	internal sealed class ConvertRun
	{
		internal volatile bool Busy; internal volatile string Error, Current;
		internal double Progress; internal int Done, Total, Failed;
		internal List<string> NotConverted = new();
		internal bool Complete => Error == null && Failed == 0 && NotConverted.Count == 0;

		internal const string InstallerPath = "CWClient_Install.exe";
		/// <converted root>/client/CWClient_Data/...: the client data files from the installer (mainData, sharedassets0.assets,
		/// Resources/unity default resources), byte for byte (each SHA-1-checked against the installer by InnoSetup.Extract)
		internal static string ClientDir => Path.Combine(ConvertedMarker.Root, "client");
		internal static string ClientPath(string dest) => Path.Combine(ClientDir, dest.Replace(@"{app}\", "").Replace('\\', '/'));
		internal static bool ClientFilesPresent() => ConvertTest.ClientFiles.All(f => File.Exists(ClientPath(f)));
		/// the client's files are extracted and converted (ClientExport: project settings, splash scene)
		internal static bool ClientDataReady() => ClientFilesPresent() && ClientExport.Done(ConvertedMarker.Root);
		static void ExtractClientFiles(string exe)
		{
			var setup = InnoSetup.Read(File.ReadAllBytes(exe));
			foreach (var (name, bytes) in setup.Extract(ConvertTest.ClientFiles))
			{
				string p = ClientPath(name);
				Directory.CreateDirectory(Path.GetDirectoryName(p)!);
				File.WriteAllBytes(p + ".tmp", bytes); File.Move(p + ".tmp", p, true);
			}
			CW.Port.Log.Info($"[convert] {setup.Version}: client files -> {ClientDir}");
		}

		/// `bundles`: manifest path + size of every file; `root`: where they are downloaded
		internal void Start(IEnumerable<(string path, long size)> bundles, string root)
		{
			Busy = true; Error = null; Done = Failed = 0; Progress = 0;
			// every bundle, plus the original installer (its client files); other CDN files (images, .meta) are used as they are
			var all = bundles.Where(b => b.path.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase) || b.path.Equals(InstallerPath, StringComparison.OrdinalIgnoreCase)).ToList();
			var levels = all.Where(b => b.path.StartsWith("Levels/") && !Path.GetFileName(b.path).StartsWith("_") && b.size > 0).ToList();
			var assetBundles = all.Where(b => ConvertTest.IsAssetBundle(b.path) && b.size > 0).ToList();   // Entities/**, Events/**
			var webBundles = all.Where(b => ConvertTest.IsWebBundle(b.path) && b.size > 0).ToList();   // files/** (camo textures)
			// the original installer (CWClient_Install.exe on the CDN): the client's own data files, taken out with InnoSetup
			var installer = all.Where(b => b.path.Equals(InstallerPath, StringComparison.OrdinalIgnoreCase) && b.size > 0).ToList();
			Total = levels.Count + assetBundles.Count + webBundles.Count + installer.Count;
			Task.Run(() =>
			{
				var converted = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(ConvertedMarker.Bundles);
				// 0-byte manifest entries (base_add, bay5_add, ... are empty on the CDN itself): nothing to convert, nothing lost
				foreach (var z in all.Where(b => b.size == 0)) converted[z.path] = 0;
				try
				{
					// the client's own data first (the installer's files -> project settings + splash scene): the levels and
					// bundles below need its custom tags. Converted before there were tags, their objects lost theirs: again.
					bool hadSettings = CW.Port.ProjectSettingsData.ReadText() != null;
					var ex = new LevelExporter(ConvertedMarker.Root);
					foreach (var (path, size) in installer)
					{
						Current = path;
						bool done = ConvertedMarker.Has(path, size) && ClientFilesPresent() && ClientExport.Done(ConvertedMarker.Root);
						if (!done)
							try
							{
								if (!ClientFilesPresent() || !ConvertedMarker.Has(path, size)) ExtractClientFiles(Path.Combine(root, path));
								ClientExport.Run(ex, ConvertedMarker.Root, Path.Combine(ClientDir, "CWClient_Data"));
								done = true;
							}
							catch (Exception e) { Interlocked.Increment(ref Failed); CW.Port.Log.Warning($"[convert] {path}: {e.GetType().Name}: {e.Message}"); }
						if (done) converted[path] = size; else converted.TryRemove(path, out _);
						Progress = (double)Interlocked.Increment(ref Done) / Total;
					}
					bool retag = !hadSettings && CW.Port.ProjectSettingsData.ReadText() != null;
					if (retag) CW.Port.Log.Info("[convert] project settings made now: levels and bundles are converted again with their tags");
					// one job per file, converted in parallel (LevelExporter is thread-safe; files do not reference each other),
					// largest first so a big level does not end up alone on one thread at the end
					var jobs = levels.Select(b => (b.path, b.size, kind: 'L')).Concat(assetBundles.Select(b => (b.path, b.size, kind: 'A')))
						.Concat(webBundles.Select(b => (b.path, b.size, kind: 'W')))
						.OrderByDescending(j => j.size).ToList();
					Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, job =>
					{
						var (path, size, kind) = job;
						Current = path;
						bool done = ConvertedMarker.Has(path, size) && !(retag && kind != 'W');
						// converted without tags and since deleted (CdnFiles.RemoveConverted): no longer converted, so the
						// file check lists it as missing and the launcher downloads and converts it again
						if (!done && retag && !File.Exists(Path.Combine(root, path))) { converted.TryRemove(path, out _); Progress = (double)Interlocked.Increment(ref Done) / Total; return; }
						if (!done)
							try
							{
								string name = Path.GetFileNameWithoutExtension(path), file = Path.Combine(root, path);
								switch (kind)
								{
									case 'L': ex.ExportLevel(name, UnityWebBundle.Read(file)); break;
									case 'A': ex.ExportBundle(name, UnityWebBundle.Read(file)); break;
									case 'W': ex.ExportWebBundle(name, file); break;
								}
								done = true;
							}
							catch (Exception e) { Interlocked.Increment(ref Failed); CW.Port.Log.Warning($"[convert] {path}: {e.GetType().Name}: {e.Message}"); }
						if (done) converted[path] = size;
						Progress = (double)Interlocked.Increment(ref Done) / Total;
					});
					// Levels/_newWWW_<x>, _cache_<x>: encrypted copies of <x> (add), only read with CVars.EncryptContent (off): covered by <x>
					foreach (var (path, size) in all.Where(b => b.path.StartsWith("Levels/_")))
					{
						string plain = System.Text.RegularExpressions.Regex.Replace(Path.GetFileName(path), "^_(newWWW|cache)_", "");
						if (converted.ContainsKey("Levels/" + plain)) converted[path] = size;
					}
					ex.SaveIndex();
					NotConverted = all.Where(b => !converted.ContainsKey(b.path)).Select(b => b.path).ToList();
					ConvertedMarker.Save(new Dictionary<string, long>(converted), NotConverted);
				}
				catch (Exception e) { Error = "Conversion failed: " + e.Message; }
				Busy = false;
			});
		}
	}
}
