using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CW.Port.Bundles
{
	/// `--cw-convert-test <dir>` (HISTORY.md (CONVERTER)): runs the converter's stages over every .unity3d bundle under <dir>
	/// (default: LocalContent.CdnRoot) and prints a report, then quits. Phase A: open, list, parse every object.
	internal static class ConvertTest
	{
		static readonly Dictionary<string, int> s_DumpNames = new(), s_GlbNames = new(), s_TexFmt = new(), s_PngNames = new(), s_AudNames = new();
		/// test output: one JSON per mesh (Unity space) for _tools' comparison against the dev pipeline's glbs
		static void DumpMesh(string dir, MeshData m)
		{
			Directory.CreateDirectory(dir);
			string n = string.Concat(m.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
			s_DumpNames.TryGetValue(n, out int k); s_DumpNames[n] = k + 1;
			var o = new System.Text.Json.Nodes.JsonObject
			{
				["name"] = m.Name, ["vc"] = m.VertexCount,
				["pos"] = new System.Text.Json.Nodes.JsonArray((m.Pos ?? Array.Empty<float>()).Select(f => (System.Text.Json.Nodes.JsonNode)f).ToArray()),
				["uv0"] = new System.Text.Json.Nodes.JsonArray((m.Uv0 ?? Array.Empty<float>()).Select(f => (System.Text.Json.Nodes.JsonNode)f).ToArray()),
				["uv1"] = new System.Text.Json.Nodes.JsonArray((m.Uv1 ?? Array.Empty<float>()).Select(f => (System.Text.Json.Nodes.JsonNode)f).ToArray()),
				["sub"] = new System.Text.Json.Nodes.JsonArray(m.SubMeshes.Select(a => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonArray(a.Select(i => (System.Text.Json.Nodes.JsonNode)i).ToArray())).ToArray()),
			};
			File.WriteAllText(Path.Combine(dir, (k == 0 ? n : n + "#" + k) + ".json"), o.ToJsonString());
		}

		/// a bundle of prefabs/assets (not a level): Entities/** (weapons, hands, lods, mods) and Events/** (seasonal)
		internal static bool IsAssetBundle(string path)
		{
			string p = path.Replace('\\', '/');
			return p.Contains("/Entities/") || p.StartsWith("Entities/") || p.Contains("/Events/") || p.StartsWith("Events/");
		}

		/// a runtime web bundle of the CDN (files/**: camo textures), read by WebBundles
		internal static bool IsWebBundle(string path)
		{
			string p = path.Replace('\\', '/');
			return p.Contains("/files/") || p.StartsWith("files/");
		}

		/// the client data files the port takes from the original installer (InnoSetup)
		internal static readonly string[] ClientFiles = { @"{app}\CWClient_Data\mainData", @"{app}\CWClient_Data\sharedassets0.assets", @"{app}\CWClient_Data\Resources\unity default resources" };

		internal static void Run(string dir)
		{
			// CW_CLIENT_EXPORT=<output root>: the client's data files under <dir> (mainData, sharedassets0.assets) -> project
			// settings + splash scene (ClientExport), as the launcher does after taking them out of the installer
			if (Environment.GetEnvironmentVariable("CW_CLIENT_EXPORT") is { Length: > 0 } clientOut)
			{
				var ex = new LevelExporter(clientOut);
				ClientExport.Run(ex, clientOut, dir);
				ex.SaveIndex();
				Godot.GD.Print($"[convert] client data -> {clientOut}: scenes {ex.Files}, textures {ex.Textures}, json assets {ex.Json}, skipped {ex.Skipped}");
				return;
			}
			// CW_INNO_EXE=<CWClient_Install.exe>: list the installer and extract the client data files into <dir>
			if (Environment.GetEnvironmentVariable("CW_INNO_EXE") is { Length: > 0 } exe)
			{
				var isw = System.Diagnostics.Stopwatch.StartNew();
				var setup = InnoSetup.Read(File.ReadAllBytes(exe));
				Godot.GD.Print($"[inno] {setup.Version}: {setup.Files.Count} files, {setup.Data.Count} data entries, compression {setup.Compression} ({isw.ElapsedMilliseconds} ms)");
				foreach (var f in setup.Files) Godot.GD.Print($"[inno]   {f.Destination} <- data {f.Location}" + (f.Location < setup.Data.Count ? $" ({setup.Data[(int)f.Location].FileSize} bytes)" : ""));
				foreach (var (name, fileBytes) in setup.Extract(ClientFiles))
				{
					string outp = Path.Combine(dir, name.Replace(@"{app}\", "").Replace('\\', '/'));
					Directory.CreateDirectory(Path.GetDirectoryName(outp)!);
					File.WriteAllBytes(outp, fileBytes);
					Godot.GD.Print($"[inno] extracted {name}: {fileBytes.Length} bytes, SHA-1 ok -> {outp}");
				}
				Godot.GD.Print($"[inno] done in {isw.ElapsedMilliseconds} ms");
				return;
			}
			if (string.IsNullOrEmpty(dir) || dir.StartsWith("--")) dir = LocalContent.CdnRoot;
			string baseDir = File.Exists(dir) ? Path.GetDirectoryName(dir) : dir;
			var files = File.Exists(dir) ? new List<string> { dir } : Directory.GetFiles(dir, "*.unity3d", SearchOption.AllDirectories).Where(p => new FileInfo(p).Length > 0).OrderBy(p => p).ToList();
			Godot.GD.Print($"[convert] {files.Count} bundles under {dir}");
			if (Environment.GetEnvironmentVariable("CW_CONVERT_ENTITIES") is { Length: > 0 } entRoot)
			{
				// asset bundles only (Entities/**, Events/**) -> LevelExporter.ExportBundle
				var ex = new LevelExporter(entRoot); var esw = System.Diagnostics.Stopwatch.StartNew(); int failed = 0, noMain = 0;
				// bundles in parallel (LevelExporter is thread-safe); each bundle is still converted on one thread
				var po = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
				System.Threading.Tasks.Parallel.ForEach(files.Where(IsAssetBundle), po, path =>
				{
					string name = Path.GetFileNameWithoutExtension(path);
					try
					{
						var m = ex.ExportBundle(name, UnityWebBundle.Read(path));
						if (m["main"] == null) { System.Threading.Interlocked.Increment(ref noMain); Godot.GD.Print($"[convert] bundle {name}: no main asset ({m["assets"]!.AsArray().Count} assets)"); }
					}
					catch (Exception e2) { System.Threading.Interlocked.Increment(ref failed); Godot.GD.Print($"[convert] bundle {name} FAILED {e2.GetType().Name}: {e2.Message}"); }
				});
				System.Threading.Tasks.Parallel.ForEach(files.Where(IsWebBundle), po, path =>
				{
					try { ex.ExportWebBundle(Path.GetFileNameWithoutExtension(path), path); }
					catch (Exception e2) { System.Threading.Interlocked.Increment(ref failed); Godot.GD.Print($"[convert] web bundle {Path.GetFileName(path)} FAILED {e2.GetType().Name}: {e2.Message}"); }
				});
				Godot.GD.Print($"[convert] references to other bundles: {ex.CrossBundle.Count}" + (ex.CrossBundle.IsEmpty ? "" : " e.g. " + string.Join(", ", ex.CrossBundle.Distinct().Take(5))));
				ex.SaveIndex();
				Godot.GD.Print($"[convert] web bundles {ex.WebBundles}");
				Godot.GD.Print($"[convert] bundles -> {entRoot} in {esw.Elapsed.TotalSeconds:F1} s: bundles {ex.Bundles}, failed {failed}, without main asset {noMain}; meshes {ex.Meshes}, textures {ex.Textures}, audio {ex.Audio}, json assets {ex.Json}, clips {ex.Clips}, skipped {ex.Skipped}");
				return;
			}
			var perClass = new SortedDictionary<int, (int ok, int bad)>();
			int bundles = 0, failedBundles = 0, objects = 0, badObjects = 0; long bytes = 0;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			foreach (var path in files)
			{
				string rel = Path.GetRelativePath(baseDir, path);
				try
				{
					var b = UnityWebBundle.Read(path);
					bundles++; bytes += b.Data.Length;
					foreach (var e in b.Files)
					{
						var sf = SerializedFile.Read(e.Name, b.FileBytes(e));
						if (int.TryParse(Environment.GetEnvironmentVariable("CW_CONVERT_DUMP"), out int dumpCls) && sf.Types.TryGetValue(dumpCls, out var dt))
						{ void P(TypeNode n, int d) { Godot.GD.Print($"[tree] {new string(' ', d * 2)}{n.Type} {n.Name} size={n.Size} flags={n.MetaFlag:X} arr={n.IsArray}"); foreach (var c in n.Children) P(c, d + 1); } Godot.GD.Print($"[tree] {e.Name} ({sf.UnityVersion}) class {dumpCls}:"); P(dt, 0); }
						int ok = 0, bad = 0; string firstErr = null;
						foreach (var o in sf.Objects)
						{
							objects++;
							perClass.TryGetValue(o.ClassID, out var c);
							try
							{
								var node = TypeTreeReader.Read(sf, o); ok++; c.ok++;
								if (o.ClassID == 43 && Environment.GetEnvironmentVariable("CW_CONVERT_MESHDUMP") is { Length: > 0 } md) DumpMesh(md, MeshReader.Read(node));
								if (o.ClassID == 28 && Environment.GetEnvironmentVariable("CW_CONVERT_TEXSTATS") == "1")
								{ string k = $"fmt {node.L("m_TextureFormat")}"; s_TexFmt.TryGetValue(k, out int tc); s_TexFmt[k] = tc + 1; }
								if (o.ClassID == 83 && Environment.GetEnvironmentVariable("CW_CONVERT_AUDIO") is { Length: > 0 } ad)
								{
									var au = AudioReader.Read(node); Directory.CreateDirectory(ad);
									string fn = string.Concat(au.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
									s_AudNames.TryGetValue(fn, out int ak); s_AudNames[fn] = ak + 1;
									File.WriteAllBytes(Path.Combine(ad, (ak == 0 ? fn : fn + "#" + ak) + "." + au.Extension), au.Bytes);
									string k = $"audio {au.Extension} type {au.Type}"; s_TexFmt.TryGetValue(k, out int ac); s_TexFmt[k] = ac + 1;
								}
								if ((o.ClassID == 28 || o.ClassID == 89) && Environment.GetEnvironmentVariable("CW_CONVERT_PNG") is { Length: > 0 } pd)
								{
									var tex = o.ClassID == 89 ? TextureDecoder.ReadCubemap(node) : TextureDecoder.Read(node);
									if (tex.Rgba != null)
									{
										Directory.CreateDirectory(pd);
										string fn = string.Concat(tex.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
										s_PngNames.TryGetValue(fn, out int pk); s_PngNames[fn] = pk + 1;
										var img = Godot.Image.CreateFromData(tex.Width, tex.Height, false, Godot.Image.Format.Rgba8, tex.Rgba);
										img.SavePng(Path.Combine(pd, (pk == 0 ? fn : fn + "#" + pk) + ".png"));
									}
									else { string k = $"unsupported fmt {tex.Format} {tex.Name} {tex.Width}x{tex.Height}"; s_TexFmt.TryGetValue(k, out int uc); s_TexFmt[k] = uc + 1; }
								}
								if (o.ClassID == 43 && Environment.GetEnvironmentVariable("CW_CONVERT_GLB") is { Length: > 0 } gd)
								{
									var mesh = MeshReader.Read(node); Directory.CreateDirectory(gd);
									string fn = mesh.Name.Replace(':', '_'); s_GlbNames.TryGetValue(fn, out int gk); s_GlbNames[fn] = gk + 1;
									File.WriteAllBytes(Path.Combine(gd, (gk == 0 ? fn : fn + "#" + gk) + ".glb"), GlbWriter.Write(mesh));
								}
							}
							catch (Exception ex) { bad++; badObjects++; c.bad++; firstErr ??= ex.Message; }
							perClass[o.ClassID] = c;
						}
						Godot.GD.Print($"[convert] {rel} :: {e.Name} typeIds [{string.Join(",", sf.Types.Keys)}] dump={Environment.GetEnvironmentVariable("CW_CONVERT_DUMP")} v{sf.Version} {sf.UnityVersion} types {sf.Types.Count} objects {sf.Objects.Count} ok {ok} bad {bad} externals {sf.Externals.Count}" + (firstErr != null ? " first error: " + firstErr : ""));
					}
				}
				catch (Exception ex) { failedBundles++; Godot.GD.Print($"[convert] {rel}: FAILED {ex.GetType().Name}: {ex.Message}"); }
			}
			if (Environment.GetEnvironmentVariable("CW_CONVERT_LEVELS") is { Length: > 0 } outRoot)
			{
				var ex = new LevelExporter(outRoot); var lsw = System.Diagnostics.Stopwatch.StartNew();
				System.Threading.Tasks.Parallel.ForEach(files.Where(p => Path.GetDirectoryName(p)!.EndsWith("Levels") && !Path.GetFileName(p).StartsWith("_")),
					new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, path =>
				{
					string map = Path.GetFileNameWithoutExtension(path);
					try { ex.ExportLevel(map, UnityWebBundle.Read(path)); Godot.GD.Print($"[convert] level {map} exported"); }
					catch (Exception e2) { Godot.GD.Print($"[convert] level {map} FAILED {e2.GetType().Name}: {e2.Message}"); }
				});
				Godot.GD.Print($"[convert] references to other bundles: {ex.CrossBundle.Count}" + (ex.CrossBundle.IsEmpty ? "" : " e.g. " + string.Join(", ", ex.CrossBundle.Distinct().Take(5))));
				ex.SaveIndex();
				Godot.GD.Print($"[convert] levels -> {outRoot} in {lsw.Elapsed.TotalSeconds:F1} s: scenes {ex.Files}, meshes {ex.Meshes}, textures {ex.Textures}, audio {ex.Audio}, json assets {ex.Json}, clips {ex.Clips} (compressed {ClipExporter.Compressed}), skipped {ex.Skipped}");
			}
			Godot.GD.Print($"[convert] done in {sw.Elapsed.TotalSeconds:F1} s: bundles {bundles} ok, {failedBundles} failed, {bytes / 1048576} MB unpacked, objects {objects}, unparsed {badObjects}");
			foreach (var (k, v) in s_TexFmt) Godot.GD.Print($"[convert] texture {k}: {v}");
			foreach (var (cls, c) in perClass) Godot.GD.Print($"[convert]   class {cls,4}: {c.ok} parsed, {c.bad} failed");
		}
	}
}
