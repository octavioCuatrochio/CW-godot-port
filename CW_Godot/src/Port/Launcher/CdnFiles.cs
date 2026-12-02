using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CW.Port
{
	/// The launcher's game-file check: the original CDN's files the game loads (level / entity / mod bundles, camo textures,
	/// help and splash images, and the original installer CWClient_Install.exe for the client's own data files), listed in res://launcherAssets/cdn_manifest.json (path + size, made by
	/// _tools/make_launcher_manifest.py) and kept in LocalContent.CdnRoot, where LocalContent serves them to the game.
	/// Check = every listed file exists with its size (size -1: just exists); Download = fetch the rest from the CDN.
	/// Both run on worker threads; the launcher's UI polls the public fields.
	internal sealed class CdnFiles
	{
		internal sealed class Entry { public string Path; public long Size; }

		const string ManifestPath = Launcher.AssetsDir + "cdn_manifest.json";
		const int Workers = 6;
		static readonly HttpClient s_Http = MakeClient();

		readonly List<Entry> m_All = new();
		string m_Base;
		CancellationTokenSource m_Cancel;

		/// files missing or with the wrong size after the last Check
		internal List<Entry> Missing = new();
		internal string Root => LocalContent.CdnRoot;
		internal int Total => m_All.Count;
		internal long TotalBytes => m_All.Sum(e => Math.Max(0, e.Size));
		internal long MissingBytes => Missing.Sum(e => Math.Max(0, e.Size));

		// progress, written by the worker threads
		internal volatile bool Busy;
		internal volatile string Error;
		internal int Checked;
		internal int Done, Failed;
		internal long BytesDone, BytesToGet;
		internal readonly List<string> FailedFiles = new();

		static HttpClient MakeClient()
		{
			var c = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
			c.DefaultRequestHeaders.UserAgent.ParseAdd("UnityPlayer/4.1.5f1");   // what the original client sent (CDN tools use it too)
			return c;
		}

		internal bool LoadManifest()
		{
			try
			{
				using var doc = System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ManifestPath));
				m_Base = doc.RootElement.GetProperty("base").GetString();
				m_All.Clear();
				foreach (var f in doc.RootElement.GetProperty("files").EnumerateArray())
					m_All.Add(new Entry { Path = f[0].GetString(), Size = f[1].GetInt64() });
				return m_All.Count > 0;
			}
			catch (Exception e)
			{
				Error = SpanishText.L("File list unreadable: ") + e.Message;
				return false;
			}
		}

		/// size check of every listed file (no hashing: a launch would otherwise read 1 GB)
		internal void StartCheck()
		{
			Busy = true; Error = null; Checked = 0;
			Task.Run(() =>
			{
				var missing = new List<Entry>();
				try
				{
					foreach (var e in m_All)
					{
						var fi = new FileInfo(Path.Combine(Root, e.Path));
						if ((!fi.Exists || (e.Size >= 0 && fi.Length != e.Size)) && !(CW.Port.Bundles.ConvertedMarker.Complete && CW.Port.Bundles.ConvertedMarker.Has(e.Path, e.Size))) missing.Add(e);
						Interlocked.Increment(ref Checked);
					}
				}
				catch (Exception ex) { Error = SpanishText.L("Check failed: ") + ex.Message; }
				Missing = missing;
				Busy = false;
			});
		}

		internal void StartDownload()
		{
			var todo = new Queue<Entry>(Missing);
			Busy = true; Error = null; Done = 0; Failed = 0; BytesDone = 0; BytesToGet = MissingBytes;
			lock (FailedFiles) FailedFiles.Clear();
			m_Cancel = new CancellationTokenSource();
			var ct = m_Cancel.Token;
			Task.Run(async () =>
			{
				try
				{
					Directory.CreateDirectory(Root);
					var workers = Enumerable.Range(0, Workers).Select(_ => Task.Run(async () =>
					{
						while (!ct.IsCancellationRequested)
						{
							Entry e;
							lock (todo) { if (todo.Count == 0) return; e = todo.Dequeue(); }
							if (await Fetch(e, ct)) Interlocked.Increment(ref Done);
							else if (!ct.IsCancellationRequested)
							{
								Interlocked.Increment(ref Failed);
								lock (FailedFiles) FailedFiles.Add(e.Path);
							}
						}
					}, ct)).ToArray();
					await Task.WhenAll(workers);
				}
				catch (OperationCanceledException) { }
				catch (Exception ex) { Error = SpanishText.L("Download failed: ") + ex.Message; }
				Busy = false;
			});
		}

		internal void Cancel() => m_Cancel?.Cancel();

		internal IEnumerable<(string path, long size)> Listed => m_All.Select(e => (e.Path, e.Size));

		/// Deletes the downloaded bundles once EVERY bundle is converted (ConvertedMarker.Complete) and each converted
		/// output is on disk; otherwise deletes nothing. Only files the marker lists (same path, same size) are removed.
		/// Returns the number of files deleted and sets `freed`.
		internal int RemoveConverted(out long freed)
		{
			freed = 0; int n = 0;
			if (!CW.Port.Bundles.ConvertedMarker.Complete) return 0;
			string conv = CW.Port.Bundles.ConvertedMarker.Root;
			if (!File.Exists(Path.Combine(conv, "data/unity/guid_index.json"))) return 0;
			foreach (var e in m_All)
			{
				bool installer = e.Path.Equals(CW.Port.Bundles.ConvertRun.InstallerPath, StringComparison.OrdinalIgnoreCase);
				if (!(e.Path.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase) || installer) || !CW.Port.Bundles.ConvertedMarker.Has(e.Path, e.Size)) continue;
				if (installer && !CW.Port.Bundles.ConvertRun.ClientFilesPresent()) continue;   // its files must be out of it first
				if (e.Path.StartsWith("Levels/") && !File.Exists(Path.Combine(conv, "data/unity/maps", Path.GetFileNameWithoutExtension(e.Path), "Scenes", $"buildplayer-{Path.GetFileNameWithoutExtension(e.Path)}.unity.json"))) continue;
				var fi = new FileInfo(Path.Combine(Root, e.Path));
				if (!fi.Exists || fi.Length != e.Size) continue;
				try { freed += fi.Length; fi.Delete(); n++; } catch { freed -= fi.Length; }
			}
			return n;
		}

		/// one file, 3 tries: streamed to <file>.part, size-checked, then moved into place
		async Task<bool> Fetch(Entry e, CancellationToken ct)
		{
			string dst = Path.Combine(Root, e.Path), part = dst + ".part";
			Directory.CreateDirectory(Path.GetDirectoryName(dst));
			for (int attempt = 0; attempt < 3 && !ct.IsCancellationRequested; attempt++)
			{
				long got = 0;
				try
				{
					using (var resp = await s_Http.GetAsync(m_Base + e.Path, HttpCompletionOption.ResponseHeadersRead, ct))
					{
						if ((int)resp.StatusCode == 404) return false;   // the CDN no longer has it: retrying won't help
						resp.EnsureSuccessStatusCode();
						using var src = await resp.Content.ReadAsStreamAsync(ct);
						using var fs = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
						var buf = new byte[1 << 16];
						int n;
						while ((n = await src.ReadAsync(buf, ct)) > 0)
						{
							await fs.WriteAsync(buf.AsMemory(0, n), ct);
							got += n;
							Interlocked.Add(ref BytesDone, n);
						}
					}
					if (e.Size >= 0 && got != e.Size) throw new IOException($"size {got}, expected {e.Size}");
					File.Move(part, dst, overwrite: true);
					return true;
				}
				catch (OperationCanceledException) { Interlocked.Add(ref BytesDone, -got); TryDelete(part); return false; }
				catch (Exception ex)
				{
					Interlocked.Add(ref BytesDone, -got);
					TryDelete(part);
					CW.Port.Log.Warning($"[launcher] {e.Path}: {ex.Message} (try {attempt + 1}/3)");
					try { await Task.Delay(1500, ct); } catch (OperationCanceledException) { return false; }
				}
			}
			return false;
		}

		static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
	}
}
