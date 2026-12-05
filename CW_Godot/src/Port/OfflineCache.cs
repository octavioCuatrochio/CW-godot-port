using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace CW.Port
{
	/// The offline copy of the game's web data, for the launcher's Offline choice (play locally against bots).
	///
	/// While the player is signed in on a Remastered server (WebArchive server mode), every successful read the game makes
	/// (the login, settings, game data, the profile; never a write) is kept in <user>/offline/archive.jsonl, the format of
	/// WebArchive's archive. Offline, WebArchive replays from that folder: the same game code gets the same answers without
	/// a server, and LocalDataServer answers the account's own actions from the copied profile (offline progress is kept in
	/// that folder's profile_local.json, apart from the online profile). One entry per request (method, URL without the
	/// volatile parameters, body): a newer answer replaces the older one, entries of earlier sessions are kept.
	/// Passwords never reach the file (the login's password parameter is blanked).
	internal static class OfflineCache
	{
		/// this run plays offline (the launcher's Offline choice, or --cw-net offline): the main menu offers "Play locally"
		internal static bool Active;

		/// CW_OFFLINE_DIR (tests) or user://offline
		internal static string Dir => s_Dir ??= Environment.GetEnvironmentVariable("CW_OFFLINE_DIR") is { Length: > 0 } d ? d : Godot.ProjectSettings.GlobalizePath("user://offline");
		static string s_Dir;
		static string FilePath => Path.Combine(Dir, "archive.jsonl");

		/// where offline play replays from: the kept copy, else a developer's recorded archive (WebArchive's default
		/// folder, data/server or CW_ARCHIVE_DIR); null when there is neither (sign in on Remastered once first)
		internal static string Source
		{
			get
			{
				if (File.Exists(FilePath)) return Dir;
				if (File.Exists(Path.Combine(WebArchive.DefaultDir, "archive.jsonl"))) return WebArchive.DefaultDir;
				return null;
			}
		}

		static readonly object s_Lock = new();
		static Dictionary<string, WebArchive.Entry> s_Entries;
		static System.Threading.Timer s_Flush;
		static readonly Regex s_Password = new(@"([?&]password=)[^&]*", RegexOptions.IgnoreCase);

		/// server mode: an answer the game got; kept when it is a successful read of the game's own web API
		internal static void Keep(WebArchive.Entry e, string method, string url, string body)
		{
			try
			{
				if (e == null || e.Status != 200 || e.Data == null || e.Data.Length == 0) return;
				var uri = new Uri(url);
				if (uri.Host.StartsWith("cdn", StringComparison.OrdinalIgnoreCase) || WebArchive.IsWrite(url)) return;
				url = s_Password.Replace(url, "$1");
				var kept = WebArchive.Make(method, url, body ?? "", e.Status, e.Message, e.Headers, e.Data);
				string key = method + " " + WebArchive.Strip(url) + "\n" + kept.Body;
				lock (s_Lock)
				{
					if (s_Entries == null)
					{
						s_Entries = new Dictionary<string, WebArchive.Entry>();
						WebArchive.Load(FilePath, old => s_Entries[old.Method + " " + WebArchive.Strip(old.Url) + "\n" + old.Body] = old);
					}
					s_Entries[key] = kept;
					// written once the burst of requests is over (the game makes ~20 at once while it starts)
					s_Flush ??= new System.Threading.Timer(_ => Flush());
					s_Flush.Change(3000, Timeout.Infinite);
				}
			}
			catch (Exception ex) { Log.Warning("[offline] not kept: " + ex.Message); }
		}

		static void Flush()
		{
			try
			{
				List<WebArchive.Entry> all;
				lock (s_Lock) all = new List<WebArchive.Entry>(s_Entries.Values);
				Directory.CreateDirectory(Dir);
				string tmp = FilePath + ".tmp";
				using (var w = new StreamWriter(tmp))
					foreach (var e in all) w.WriteLine(WebArchive.Line(e));
				File.Move(tmp, FilePath, overwrite: true);
				Log.Info($"[offline] kept {all.Count} answers for offline play in {Dir}");
			}
			catch (Exception ex) { Log.Warning("[offline] could not write " + FilePath + ": " + ex.Message); }
		}
	}
}
