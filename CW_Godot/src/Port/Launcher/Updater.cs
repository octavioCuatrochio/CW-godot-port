using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CW.Port
{
	/// The launcher's self-update from the GitHub releases of the port.
	///  - Check: the newest non-draft release (prereleases count) whose tag (vX.Y.Z) is above this build's version
	///    (project.godot application/config/version) and has this platform's zip, CWRecomp-{linux,windows}-x86_64.zip.
	///  - Install: download the zip next to the game (.update/), check it against the release's SHA256SUMS.txt, unpack it,
	///    then quit and let a small script (sh / PowerShell, in the temp folder) wait for this process to end, copy the new
	///    files over the old ones (files that are not in the zip, e.g. data/server/profile_local.json, stay) and start the
	///    game again. Windows can't overwrite a running .exe / loaded DLLs, hence the script.
	/// CW_UPDATE_FEED replaces the release list's URL (testing with a local fake release).
	/// Only exported builds of a player (not the editor, not with --cw-no-update or CW_NO_UPDATE set). Both run on worker
	/// threads; the launcher polls the public fields.
	internal sealed class Updater
	{
		const string Repo = "octavioCuatrochio/CW-godot-port";
		internal const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
		const string SumsName = "SHA256SUMS.txt";
		static readonly HttpClient s_Http = MakeClient();

		internal sealed class Release { public string Tag, Version, ZipName, ZipUrl, SumsUrl, PageUrl; public long ZipSize; }

		/// this build's version ("" in a build without one: no update check)
		internal static string CurrentVersion => (string)Godot.ProjectSettings.GetSetting("application/config/version", "");

		static string Platform => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsLinux() ? "linux" : null;
		static string ExePath => Godot.OS.GetExecutablePath();
		static string GameDir => Path.GetDirectoryName(ExePath);
		static string StageDir => Path.Combine(GameDir, ".update");

		internal static bool Enabled
		{
			get
			{
				if (Godot.OS.HasFeature("editor") || !Godot.OS.HasFeature("template")) return false;
				if (Platform == null || ParseVersion(CurrentVersion) == null) return false;
				if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CW_NO_UPDATE"))) return false;
				return !CW.Port.CmdLine.UserArgs.Contains("--cw-no-update") && !Godot.OS.GetCmdlineArgs().Contains("--cw-no-update");
			}
		}

		static HttpClient MakeClient()
		{
			var c = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
			c.DefaultRequestHeaders.UserAgent.ParseAdd("CWRecomp-launcher");   // GitHub's API refuses requests without one
			return c;
		}

		/// "v1.2.3", "1.2", "1.2.3-beta" -> 1.2.3 (null: not a version)
		internal static Version ParseVersion(string s)
		{
			if (string.IsNullOrWhiteSpace(s)) return null;
			s = s.Trim().TrimStart('v', 'V');
			int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
			if (cut >= 0) s = s[..cut];
			if (!s.Contains('.')) s += ".0";
			return Version.TryParse(s, out var v) ? v : null;
		}

		/// the newest release above this build, or null (none, or the check failed: an update check never gets in the way)
		internal static async Task<Release> CheckAsync()
		{
			try
			{
				var current = ParseVersion(CurrentVersion);
				// CW_UPDATE_FEED: another URL answering like GitHub's release list (tests: a local fake release)
				string feed = System.Environment.GetEnvironmentVariable("CW_UPDATE_FEED") is { Length: > 0 } f ? f : $"https://api.github.com/repos/{Repo}/releases?per_page=20";
				using var req = new HttpRequestMessage(HttpMethod.Get, feed);
				req.Headers.Accept.ParseAdd("application/vnd.github+json");
				using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
				using var resp = await s_Http.SendAsync(req, cts.Token).ConfigureAwait(false);
				if (!resp.IsSuccessStatusCode) { CW.Port.Log.Info($"[update] check: {(int)resp.StatusCode}"); return null; }
				using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false));
				string zipName = $"CWRecomp-{Platform}-x86_64.zip";
				Release best = null;
				Version bestV = current;
				foreach (var r in doc.RootElement.EnumerateArray())
				{
					if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
					string tag = r.GetProperty("tag_name").GetString();
					var v = ParseVersion(tag);
					if (v == null || v <= bestV) continue;
					string zipUrl = null, sumsUrl = null; long size = 0;
					foreach (var a in r.GetProperty("assets").EnumerateArray())
					{
						string name = a.GetProperty("name").GetString();
						if (name == zipName) { zipUrl = a.GetProperty("browser_download_url").GetString(); size = a.GetProperty("size").GetInt64(); }
						else if (name == SumsName) sumsUrl = a.GetProperty("browser_download_url").GetString();
					}
					if (zipUrl == null || sumsUrl == null) continue;
					bestV = v;
					best = new Release { Tag = tag, Version = v.ToString(), ZipName = zipName, ZipUrl = zipUrl, SumsUrl = sumsUrl, ZipSize = size, PageUrl = r.GetProperty("html_url").GetString() };
				}
				CW.Port.Log.Info(best == null ? $"[update] up to date ({CurrentVersion})" : $"[update] {best.Tag} available (this build {CurrentVersion})");
				return best;
			}
			catch (Exception e)
			{
				CW.Port.Log.Info("[update] check failed: " + e.Message);
				return null;
			}
		}

		// ------------------------------------------------------------------ install

		// progress, written by the worker thread
		internal volatile bool Busy, Ready;
		internal volatile string Error;
		internal volatile string Step = "";
		internal long BytesDone, BytesTotal;
		CancellationTokenSource m_Cancel;
		string m_NewRoot;

		internal void Cancel() => m_Cancel?.Cancel();

		/// download, verify and unpack; Ready when Apply can run
		internal void StartInstall(Release r)
		{
			Busy = true; Ready = false; Error = null; BytesDone = 0; BytesTotal = r.ZipSize;
			m_Cancel = new CancellationTokenSource();
			var ct = m_Cancel.Token;
			Task.Run(async () =>
			{
				try
				{
					Step = "Preparing…";
					if (Directory.Exists(StageDir)) Directory.Delete(StageDir, true);
					try { Directory.CreateDirectory(StageDir); File.WriteAllText(Path.Combine(StageDir, "probe"), ""); }
					catch (Exception e) { throw new UpdateError(SpanishText.L("Can't write to the game's folder: ") + e.Message); }

					Step = "Checking the download…";
					string sums = await s_Http.GetStringAsync(r.SumsUrl, ct).ConfigureAwait(false);
					string want = sums.Split('\n').Select(l => l.Trim().Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries))
						.Where(p => p.Length == 2 && p[1].TrimStart('*') == r.ZipName).Select(p => p[0].ToLowerInvariant()).FirstOrDefault();
					if (want == null) throw new UpdateError(SpanishText.L("The release has no checksum for this download."));

					Step = "Downloading…";
					string zip = Path.Combine(StageDir, r.ZipName);
					using (var resp = await s_Http.GetAsync(r.ZipUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
					{
						resp.EnsureSuccessStatusCode();
						if (resp.Content.Headers.ContentLength is long len) BytesTotal = len;
						using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
						using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
						using var dst = File.Create(zip);
						var buf = new byte[1 << 16];
						int n;
						while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
						{
							hash.AppendData(buf, 0, n);
							await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
							Interlocked.Add(ref BytesDone, n);
						}
						string got = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
						if (got != want) throw new UpdateError(SpanishText.L("The download is damaged (checksum mismatch). Try again."));
					}

					Step = "Unpacking…";
					string unpacked = Path.Combine(StageDir, "new");
					ZipFile.ExtractToDirectory(zip, unpacked, overwriteFiles: true);   // refuses entries outside the folder
					File.Delete(zip);
					// the zip holds one folder (CWRecomp-<platform>-x86_64/) with the game in it
					var dirs = Directory.GetDirectories(unpacked);
					m_NewRoot = dirs.Length == 1 && Directory.GetFiles(unpacked).Length == 0 ? dirs[0] : unpacked;
					if (!File.Exists(Path.Combine(m_NewRoot, Path.GetFileName(ExePath))) && !Directory.GetFiles(m_NewRoot, OperatingSystem.IsWindows() ? "*.exe" : "*.x86_64").Any())
						throw new UpdateError(SpanishText.L("The download has no game in it."));
					ct.ThrowIfCancellationRequested();
					Ready = true;
				}
				catch (OperationCanceledException) { Error = SpanishText.L("Update cancelled."); Cleanup(); }
				catch (UpdateError e) { Error = e.Message; Cleanup(); }
				catch (Exception e) { Error = SpanishText.L("Update failed: ") + e.Message; Cleanup(); CW.Port.Log.Warning("[update] " + e); }
				finally { Busy = false; }
			});
		}

		sealed class UpdateError : Exception { public UpdateError(string m) : base(m) { } }

		static void Cleanup()
		{
			try { if (Directory.Exists(StageDir)) Directory.Delete(StageDir, true); } catch { }
		}

		/// start the script that copies the new files in once this process ends, then starts the game again; the caller quits
		internal bool Apply()
		{
			try
			{
				int pid = Environment.ProcessId;
				string exe = ExePath, dir = GameDir, stage = StageDir, src = m_NewRoot;
				var psi = new ProcessStartInfo { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
				if (OperatingSystem.IsWindows())
				{
					string ps1 = Path.Combine(Path.GetTempPath(), $"cwrecomp-update-{pid}.ps1");
					File.WriteAllText(ps1, WindowsScript(pid, src, dir, stage, exe), new UTF8Encoding(true));   // BOM: PowerShell 5 reads it as UTF-8
					psi.FileName = "powershell.exe";
					foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", ps1 }) psi.ArgumentList.Add(a);
				}
				else
				{
					string sh = Path.Combine(Path.GetTempPath(), $"cwrecomp-update-{pid}.sh");
					File.WriteAllText(sh, LinuxScript(pid, src, dir, stage, exe));
					psi.FileName = "/bin/sh";
					psi.ArgumentList.Add(sh);
				}
				Process.Start(psi);
				CW.Port.Log.Info("[update] installing on exit, then restarting");
				return true;
			}
			catch (Exception e)
			{
				Error = SpanishText.L("Update failed: ") + e.Message;
				CW.Port.Log.Warning("[update] " + e);
				return false;
			}
		}

		static string Sh(string s) => "'" + s.Replace("'", "'\\''") + "'";
		static string Ps(string s) => "'" + s.Replace("'", "''") + "'";

		static string LinuxScript(int pid, string src, string dir, string stage, string exe) =>
$@"#!/bin/sh
# CW Recomp update: wait for the game to quit, copy the new files in, start it again
while kill -0 {pid} 2>/dev/null; do sleep 0.3; done
if cp -Rf {Sh(src)}/. {Sh(dir)}/; then
	chmod +x {Sh(exe)}
	rm -rf {Sh(stage)}
fi
rm -f ""$0""
cd {Sh(dir)} && exec {Sh(exe)} >/dev/null 2>&1
";

		static string WindowsScript(int pid, string src, string dir, string stage, string exe) =>
$@"# CW Recomp update: wait for the game to quit, copy the new files in, start it again
$src = {Ps(src)}; $dst = {Ps(dir)}
try {{ Wait-Process -Id {pid} -Timeout 120 -ErrorAction SilentlyContinue }} catch {{}}
$ok = $true
foreach ($f in Get-ChildItem -LiteralPath $src -Recurse -File) {{
	$t = Join-Path $dst $f.FullName.Substring($src.Length + 1)
	New-Item -ItemType Directory -Force -Path (Split-Path -Parent $t) | Out-Null
	$done = $false
	for ($i = 0; $i -lt 20 -and -not $done; $i++) {{
		try {{ Copy-Item -LiteralPath $f.FullName -Destination $t -Force -ErrorAction Stop; $done = $true }} catch {{ Start-Sleep -Milliseconds 500 }}
	}}
	if (-not $done) {{ $ok = $false }}
}}
if ($ok) {{ Remove-Item -LiteralPath {Ps(stage)} -Recurse -Force -ErrorAction SilentlyContinue }}
Start-Process -FilePath {Ps(exe)} -WorkingDirectory $dst
Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
";
	}
}
