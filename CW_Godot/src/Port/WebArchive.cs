using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// Record / replay of the game's live web API, so the game runs offline on the server's real data.
	///
	///   godot-mono -- --cw-net record   unchanged game code talks to the real servers; every response is appended
	///                                   to data/server/archive.jsonl
	///   (default)  replay               nothing leaves the machine; each request gets the recorded response whose
	///                                   method + path + parameters match best (volatile `expire`/`sig` ignored)
	///
	/// Two network paths exist in the game: its own socket client `Request` (HtmlLayer, BaseHttpRequest; hooked by one
	/// line in `Request.Send`) and Unity `CW.Port.WebRequest` (shim -> CW.Port.ContentResolver). Both go through here.
	/// The archive holds the account's session data (login, tokens): it is private and stays local.
	internal static class WebArchive
	{
		internal enum Mode { Replay, Record, Server }
		internal static Mode Current = Mode.Replay;
		internal static bool Offline => Current != Mode.Record;   // replay and server mode never reach the live servers
		/// data/server of the project (archive.jsonl, profile_local.json); CW_ARCHIVE_DIR elsewhere: an exported build has no
		/// project folder (the Android match server app keeps them in its app folder)
		internal static string Dir { get; private set; } = DefaultDir;
		internal static string DefaultDir => System.Environment.GetEnvironmentVariable("CW_ARCHIVE_DIR") is { Length: > 0 } d ? d : Godot.ProjectSettings.GlobalizePath("res://data/server");
		static string FilePath => Path.Combine(Dir, "archive.jsonl");
		static readonly string[] Volatile = { "expire", "sig" };

		internal sealed class Entry
		{
			public string Method, Url, Body; public int Status; public string Message;
			public List<string[]> Headers; public byte[] Data;
			public string Path; public Dictionary<string, string> Query;
		}
		static readonly List<Entry> s_Entries = new();
		static readonly object s_Lock = new();

		internal static void Install(string[] args)
		{
			int i = Array.IndexOf(args, "--cw-net");
			if (i >= 0 && i + 1 < args.Length && args[i + 1] == "record") Current = Mode.Record;
			// --cw-net server=<host:port>: every web API request goes to the offline backend (server/), cookies included
			if (i >= 0 && i + 1 < args.Length && args[i + 1].StartsWith("server=")) { Current = Mode.Server; s_ServerBase = BaseUrl(args[i + 1][7..]); }
			// --cw-net offline: what the launcher's Offline choice does (replay from the offline copy, OfflineCache)
			if (i >= 0 && i + 1 < args.Length && args[i + 1] == "offline" && OfflineCache.Source is { } src) { Dir = src; OfflineCache.Active = true; }
			// the game starts ~20 web requests at once and each waits synchronously on HttpClient's async work; with the
			// default minimum (= cores) new pool threads come at ~1/s and the requests hit the 30 s timeout
			ThreadPool.GetMinThreads(out int w, out int io);
			ThreadPool.SetMinThreads(Math.Max(w, 64), Math.Max(io, 64));
			Load();
			CW.Port.ContentResolver.Handlers.Add(ResolveWWW);
			CW.Port.Log.Info($"[WebArchive] mode={Current} recorded={s_Entries.Count}");
		}

		/// the launcher's server choice (Port/Launcher), made before the game's first web request: Record = the official
		/// servers (reads only, writes blocked as always), Server = the offline backend at <host:port>
		internal static void Select(Mode mode, string serverAddress = null)
		{
			Current = mode;
			if (mode == Mode.Server) s_ServerBase = BaseUrl(serverAddress ?? "127.0.0.1:80");
			CW.Port.Log.Info($"[WebArchive] launcher selected mode={Current}" + (mode == Mode.Server ? " " + s_ServerBase : ""));
		}

		/// the launcher's Offline choice: replay mode answered from `dir` (OfflineCache.Source: the copy kept from the last
		/// Remastered sign-in, or a developer's recorded archive), before the game's first web request
		internal static void SelectOffline(string dir)
		{
			Current = Mode.Replay;
			OfflineCache.Active = true;
			lock (s_Lock) { Dir = dir; s_Entries.Clear(); }
			Load();
			CW.Port.Log.Info($"[WebArchive] launcher selected offline: {dir} recorded={s_Entries.Count}");
		}

		/// a server address as the base URL: "host:port" = plain http (local / LAN); a full "https://host[:port]" (a public
		/// server behind a TLS proxy, MasterServerRs/HARDENING.md) or "http://..." is kept as given
		static string BaseUrl(string address)
		{
			address = address.Trim().TrimEnd('/');
			return address.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? address : "http://" + address;
		}

		// ------------------------------------------------------------------ game socket client (Request.Send)
		/// Called at the start of the network part of `Request.Send()`. Returns true when the request was taken over.
		static string s_ServerBase;
		/// the server mode's base URL (http://host:port), also for the launcher's account calls (MasterServer /v1)
		internal static string ServerBase => s_ServerBase;
		static bool IsCdn(Uri u) => u.Host.StartsWith("cdn", StringComparison.OrdinalIgnoreCase);

		/// server mode: the request as the game's own client would send it (method, body, Host, session cookies), to server/
		static Entry ToServer(string method, Uri uri, byte[] body)
		{
			if (CW.Dev.Oracle.Replaying)   // oracle: --cw-oracle-replay answers from the recording
			{
				CW.Dev.Oracle.TryReplay(method, uri.AbsoluteUri, body, out int rs, out string rm, out var rh, out var rd);
				CW.Dev.Oracle.Http(method, uri.AbsoluteUri, body, rs, rm, rh, rd);
				return Make(method, uri.AbsoluteUri, "", rs, rm, rh, rd);
			}
			// REWRITE 3.2: Godot's HTTP client (GodotHttp); the Host header names the game's server, the connection goes to server/
			// (over https the proxy in front routes by Host, so there Godot sends the server's own host)
			var hdr = new List<string>();
			if (!s_ServerBase.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) hdr.Add("Host: " + uri.Host);
			lock (HtmlLayer.Cookies) foreach (var c in HtmlLayer.Cookies) hdr.Add("Cookie: " + c);
			var resp = GodotHttp.Send(method, s_ServerBase + uri.PathAndQuery, hdr, body != null && body.Length > 0 ? body : null);
			var data = resp.Body;
			var headers = resp.Headers;
			// Request.SendCallback: the first Set-Cookie becomes the session cookie
			var set = headers.Where(h => h[0].Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)).Select(h => h[1]).ToList();
			if (set.Count > 0) lock (HtmlLayer.Cookies) if (HtmlLayer.Cookies.Count == 0) HtmlLayer.Cookies = set;
			if (CW.Dev.Oracle.HttpOn) CW.Dev.Oracle.Http(method, uri.AbsoluteUri, body, resp.Status, resp.Reason, headers, data);   // oracle
			return Make(method, uri.AbsoluteUri, "", resp.Status, resp.Reason, headers, data);
		}

		internal static bool Intercept(Request req)
		{
			if (req.uri == null) return false;
			if ((Current == Mode.Server || CW.Dev.Oracle.Replaying) && !IsCdn(req.uri))
			{
				// own thread: the synchronous Send would otherwise hold thread-pool threads that HttpClient itself needs
				// (the game starts ~20 setting requests at once; with two instances on the CPU they timed out)
				if (CW.Dev.Oracle.Replaying) { try { req.response = new Response(new MemoryStream(Serialize(ToServer(req.method, req.uri, req.bytes != null && req.bytes.Length > 0 && !(req.bytes.Length == 1 && req.bytes[0] == 0) ? req.bytes : null))), string.Empty); } catch (Exception ex) { req.exception = ex; } req.isDone = true; return true; }   // oracle: inline, deterministic
				new Thread(() =>
				{
					try
					{
						var body = req.bytes != null && req.bytes.Length > 0 && !(req.bytes.Length == 1 && req.bytes[0] == 0) ? req.bytes : null;
						Entry e;
						try { e = ToServer(req.method, req.uri, body); }
						catch (IOException) { e = ToServer(req.method, req.uri, body); }   // a failed connection: once more
						if (Current == Mode.Server && !CW.Dev.Oracle.Replaying) OfflineCache.Keep(e, req.method, req.uri.AbsoluteUri, RequestBody(req));
						req.response = new Response(new MemoryStream(Serialize(e)), string.Empty);
					}
					catch (Exception ex) { req.exception = ex; }
					req.isDone = true;
				}) { IsBackground = true, Name = "cw-net " + req.uri.AbsolutePath }.Start();
				return true;
			}
			if (Current == Mode.Record && IsWrite(req.uri.AbsoluteUri))
			{
				req.exception = new Exception("record mode: write request not sent to the live server: " + Strip(req.uri.AbsoluteUri));
				CW.Port.Log.Warning("[WebArchive] blocked " + Strip(req.uri.AbsoluteUri));
				req.isDone = true;
				return true;
			}
			if (Current == Mode.Record)
			{
				ThreadPool.QueueUserWorkItem(_ =>
				{
					s_SendCallback.Invoke(req, new object[] { null });   // the game's own transport, unchanged
					if (req.exception == null && req.response != null)
						Save(req.method, req.uri.AbsoluteUri, RequestBody(req), req.response.status, req.response.message,
							ResponseHeaders(req.response), req.response.bytes);
				});
				return true;
			}
			var e = LocalDataServer.Answer(req.uri.AbsoluteUri, req.bytes) ?? Find(req.method, req.uri.AbsoluteUri, RequestBody(req));
			if (e == null)
			{
				req.exception = new Exception("offline: no recorded response for " + Strip(req.uri.AbsoluteUri));
				CW.Port.Log.Warning("[WebArchive] " + req.exception.Message);
			}
			else req.response = new Response(new MemoryStream(Serialize(e)), string.Empty);   // the game's own parser
			req.isDone = true;
			return true;
		}
		/// Record mode only lets reads reach the live server. A local test match must never write to the real account
		/// (match results, purchases, saves), so anything else is not sent and the game sees a failed request.
		/// Read = the action's last segment is get*, load, *_load, idload, init or keepalive, plus the two calls the
		/// original client makes on every start (recordfriends, getAttempts), and the list/info reads (list, list_clans, wl_list, clan_info). URLs without an action (static files) pass.
		static readonly System.Text.RegularExpressions.Regex s_Action = new(@"[?&](?:action|q)=([^&]*)");
		static readonly System.Text.RegularExpressions.Regex s_Read = new(@"^(get\w*|load|\w+_load|idload|init|keepalive|recordfriends|list\w*|\w+_list|clan_info)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		/// Checked in the client code (2026-11-27): named like reads but they change the account, so they are never sent.
		/// GetDailyBonus = claims the bonus (reply new_cr/new_gp/new_sp/weapon_id); payments_pending = mail.ru "FundsDelivery".
		static readonly HashSet<string> s_WriteNamed = new(StringComparer.OrdinalIgnoreCase) { "GetDailyBonus", "payments_pending" };
		/// Reads whose names the pattern above misses (full action / adm.php q value; entries ending in '/' are prefixes).
		/// Each one only fetches and displays data in the client: CarrierGUI.LoadInfo (overview, notask=1), HallOfFameRequest,
		/// CheckClanTag/Name/TagColor (availability check), LoadModInfo, GetRarityColors, LoadWeaponModsInfo, MasteringLoadSuits,
		/// ServerNetPlayer customization load, LoadLeagueInfo, LoadProfileInfo, LoadLeagueRating.
		static readonly string[] s_ReadNamed = {
			"overview", "hall_of_fame_unit", "check", "customization/client/mod", "customization/client/rarity_colors",
			"customization/client/weapon/", "customization/player/load_suits", "customization/server/load/", "ladder/info",
			"ladder/profileinfo", "ladder/rating", "ladder/rating/prev", "ladder/selfrating" };
		internal static bool IsWrite(string url)
		{
			var m = s_Action.Match(url);
			if (!m.Success) return false;
			string full = Uri.UnescapeDataString(m.Groups[1].Value);
			if (s_WriteNamed.Contains(full)) return true;
			if (s_ReadNamed.Any(r => r.EndsWith('/') ? full.StartsWith(r, StringComparison.Ordinal) : full == r)) return false;
			return !s_Read.IsMatch(full.Split('/').Last());
		}
		static readonly MethodInfo s_SendCallback = typeof(Request).GetMethod("SendCallback", BindingFlags.Instance | BindingFlags.NonPublic);
		static readonly FieldInfo s_RespHeaders = typeof(Response).GetField("headers", BindingFlags.Instance | BindingFlags.NonPublic);

		static string RequestBody(Request r)
		{
			if (r.bytes != null && r.bytes.Length > 0 && !(r.bytes.Length == 1 && r.bytes[0] == 0)) return Convert.ToBase64String(r.bytes);
			return r.Text ?? string.Empty;
		}
		static List<string[]> ResponseHeaders(Response r)
		{
			var h = (Dictionary<string, List<string>>)s_RespHeaders.GetValue(r);
			return h.SelectMany(kv => kv.Value.Select(v => new[] { kv.Key, v })).ToList();
		}
		/// HTTP/1.1 response with Content-Length; the parser yields the same status, headers and body bytes
		static byte[] Serialize(Entry e)
		{
			var sb = new StringBuilder();
			sb.Append("HTTP/1.1 ").Append(e.Status).Append(' ').Append(e.Message).Append("\r\n");
			foreach (var h in e.Headers)
				if (!h[0].Equals("transfer-encoding", StringComparison.OrdinalIgnoreCase) && !h[0].Equals("content-length", StringComparison.OrdinalIgnoreCase)) sb.Append(h[0]).Append(": ").Append(h[1]).Append("\r\n");
			sb.Append("content-length: ").Append(e.Data.Length).Append("\r\n\r\n");
			var head = Encoding.UTF8.GetBytes(sb.ToString());
			return head.Concat(e.Data).ToArray();
		}

		// ------------------------------------------------------------------ Unity CW.Port.WebRequest
		/// a CW.Port.WebRequest whose answer comes over the network (server mode web API, record mode): Unity completes those asynchronously
		internal static bool IsRemote(string url) => (url.StartsWith("http://") || url.StartsWith("https://")) && (Current == Mode.Record || ((Current == Mode.Server || CW.Dev.Oracle.Replaying) && !IsCdn(new Uri(url))));
		static bool ResolveWWW(string url, byte[] post, out byte[] data, out string error)
		{
			data = null; error = null;
			if (!url.StartsWith("http://") && !url.StartsWith("https://")) return false;
			string method = post != null ? "POST" : "GET";
			string body = post != null ? Encoding.UTF8.GetString(post) : string.Empty;
			if ((Current == Mode.Server || CW.Dev.Oracle.Replaying) && !IsCdn(new Uri(url)))
			{
				try
				{
					var e2 = ToServer(method, new Uri(url), post);
					if (Current == Mode.Server && !CW.Dev.Oracle.Replaying) OfflineCache.Keep(e2, method, url, body);
					data = e2.Data;
					if (e2.Status >= 400) error = e2.Status + " " + e2.Message;
				}
				catch (Exception ex) { error = ex.Message; }
				return true;
			}
			if (Current == Mode.Record && IsWrite(url)) { error = "record mode: write request not sent"; CW.Port.Log.Warning("[WebArchive] blocked " + Strip(url)); return true; }
			if (Current == Mode.Record)
			{
				try
				{
					var resp = GodotHttp.Send(method, url, post != null ? new[] { "Content-Type: application/x-www-form-urlencoded" } : null, post);
					data = resp.Body;
					int code = resp.Status;
					Save(method, url, body, code, resp.Reason, new List<string[]>(), data);
					if (code >= 400) error = code + " " + resp.Reason;
				}
				catch (Exception ex) { error = ex.Message; }
				return true;
			}
			var e = Find(method, url, body);
			if (e == null) { error = "offline: no recorded response for " + Strip(url); CW.Port.Log.Warning("[WebArchive] " + error); return true; }
			data = e.Data;
			if (e.Status >= 400) error = e.Status + " " + e.Message;   // Unity CW.Port.WebRequest reports HTTP errors in .error
			return true;
		}

		// ------------------------------------------------------------------ storage + matching
		static void Save(string method, string url, string body, int status, string message, List<string[]> headers, byte[] data)
		{
			// a plain-password login (passHashed=False) carries the password in the URL: never write it to disk
			if (url.Contains("passHashed=False"))
				url = System.Text.RegularExpressions.Regex.Replace(url, @"([?&]password=)[^&]*", "$1REDACTED");
			var e = Make(method, url, body, status, message, headers, data);
			string line = Line(e);
			lock (s_Lock)
			{
				Directory.CreateDirectory(Dir);
				File.AppendAllText(FilePath, line + "\n");
				s_Entries.Add(e);
			}
			CW.Port.Log.Info($"[WebArchive] recorded {method} {Strip(url)} -> {status} ({data?.Length ?? 0} bytes)");
		}
		/// one archive.jsonl line
		internal static string Line(Entry e) => JsonSerializer.Serialize(new Dictionary<string, object> {
			["method"] = e.Method, ["url"] = e.Url, ["body"] = e.Body, ["status"] = e.Status, ["message"] = e.Message,
			["headers"] = e.Headers, ["data"] = Convert.ToBase64String(e.Data ?? Array.Empty<byte>()) });
		internal static Entry Make(string method, string url, string body, int status, string message, List<string[]> headers, byte[] data)
		{
			var u = new Uri(url);
			return new Entry { Method = method, Url = url, Body = body ?? "", Status = status, Message = message ?? "", Headers = headers ?? new(),
				Data = data ?? Array.Empty<byte>(), Path = u.AbsolutePath, Query = Query(u.Query) };
		}
		static void Load()
		{
			Load(FilePath, e => { lock (s_Lock) s_Entries.Add(e); });
		}
		/// the entries of an archive file (archive.jsonl format), in order
		internal static void Load(string filePath, Action<Entry> add)
		{
			if (!File.Exists(filePath)) return;
			foreach (var line in File.ReadLines(filePath))
			{
				if (string.IsNullOrWhiteSpace(line)) continue;
				JsonDocument d;
				try { d = JsonDocument.Parse(line); } catch (JsonException) { CW.Port.Log.Warning("[WebArchive] skipping truncated line"); continue; }
				using var _d = d; var r = d.RootElement;
				var hs = r.GetProperty("headers").EnumerateArray().Select(h => h.EnumerateArray().Select(x => x.GetString()).ToArray()).ToList();
				add(Make(r.GetProperty("method").GetString(), r.GetProperty("url").GetString(), r.GetProperty("body").GetString(),
					r.GetProperty("status").GetInt32(), r.GetProperty("message").GetString(), hs, Convert.FromBase64String(r.GetProperty("data").GetString())));
			}
		}
		internal static Dictionary<string, string> Query(string q)
		{
			var d = new Dictionary<string, string>();
			foreach (var p in q.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
			{
				int i = p.IndexOf('='); string k = i < 0 ? p : p[..i];
				if (Array.IndexOf(Volatile, k) < 0) d[k] = i < 0 ? "" : p[(i + 1)..];
			}
			return d;
		}
		internal static string Strip(string url)
		{
			var u = new Uri(url); var q = Query(u.Query);
			return u.Host + u.AbsolutePath + (q.Count > 0 ? "?" + string.Join("&", q.Select(kv => kv.Key + "=" + kv.Value)) : "");
		}
		/// Same method, path and parameter names; most equal parameter values (then same body) wins; later recordings win ties.
		internal static Entry Local(string url, string json) =>
			Make("POST", url, "", 200, "OK", new List<string[]> { new[] { "content-type", "text/html" } }, Encoding.UTF8.GetBytes(json));
		internal static Entry Find(string method, string url, string body)
		{
			var u = new Uri(url); var q = Query(u.Query);
			Entry best = null; int bestScore = -1;
			lock (s_Lock)
				foreach (var e in s_Entries)
				{
					if (e.Method != method || e.Path != u.AbsolutePath || e.Query.Count != q.Count || !q.Keys.All(e.Query.ContainsKey)) continue;
					int score = 2 * q.Count(kv => e.Query[kv.Key] == kv.Value) + (e.Body == (body ?? "") ? 1 : 0);
					if (score >= bestScore) { best = e; bestScore = score; }
				}
			return best;
		}
	}

	/// The original install's PlayerPrefs live in the Wine registry (HKCU\Software\Absolutsoft\Contract Wars; Unity appends
	/// `_h<hash>` to each name). Imported once into the port's PlayerPrefs so it starts with the same saved settings/login.
	internal static class WinePlayerPrefs
	{
		internal static void Import()
		{
			if (CW.Port.Prefs.HasKey("__wine_imported")) return;
			string reg = Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".wine/user.reg");
			if (!File.Exists(reg)) return;
			bool inSection = false; int n = 0;
			foreach (var raw in File.ReadLines(reg))
			{
				if (raw.StartsWith("[")) { inSection = raw.StartsWith(@"[Software\\Absolutsoft\\Contract Wars]"); continue; }
				if (!inSection || !raw.StartsWith("\"")) continue;
				int eq = raw.IndexOf("\"=", 1); if (eq < 0) continue;
				string name = System.Text.RegularExpressions.Regex.Replace(raw[1..eq], @"_h\d+$", "");
				string val = raw[(eq + 2)..];
				if (CW.Port.Prefs.HasKey(name)) continue;
				if (val.StartsWith("dword:")) CW.Port.Prefs.SetInt(name, unchecked((int)Convert.ToUInt32(val[6..], 16)));
				else if (val.StartsWith("\"")) CW.Port.Prefs.SetString(name, val[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\"));
				else continue;
				n++;
			}
			CW.Port.Prefs.SetInt("__wine_imported", 1);
			CW.Port.Prefs.Save();
			CW.Port.Log.Info($"[WinePlayerPrefs] imported {n} values");
		}
	}
}

namespace CW.Port
{
	/// Server-side web calls of the in-process host. The live API only answers official dedicated servers
	/// (`idload` returns {"result":666,...} to anyone else), so these are answered locally from recorded client data:
	///   ?action=idload&user_id=<me>  ->  the recorded `?action=load` of the same account: the same profile JSON, read by
	///                                    the same `UserInfo.Read(data, WPAK: true)` the client uses in LoadProfile.
	internal static class LocalDataServer
	{
		/// The offline player's profile, in the game's own `?action=load` response format. Starts as the recorded `load`;
		/// `?action=idsave` (server, after a match: UserInfo.ToJSON(WPAK:true) = data + stats + class) and `?action=save`
		/// (client: WPAK:false = data + class) are merged into it per top-level key and written to
		/// data/server/profile_local.json; `load` and `idload` then return it. (Same reader both ways: UserInfo.Read/Convert.)
		static string ProfilePath => Path.Combine(WebArchive.Dir, "profile_local.json");
		static System.Text.Json.Nodes.JsonObject s_Profile;
		static System.Text.Json.Nodes.JsonObject Profile(string baseUrl)
		{
			if (s_Profile != null) return s_Profile;
			if (File.Exists(ProfilePath)) return s_Profile = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(ProfilePath)).AsObject();
			var rec = WebArchive.Find("POST", baseUrl + "?action=load", "");
			if (rec == null || rec.Status != 200) return null;
			return s_Profile = System.Text.Json.Nodes.JsonNode.Parse(Encoding.UTF8.GetString(rec.Data)).AsObject();
		}

		/// objects: key by key (fields absent from the save are kept); equal-length arrays: element-wise; else the saved value
		static System.Text.Json.Nodes.JsonNode Merge(System.Text.Json.Nodes.JsonNode old, System.Text.Json.Nodes.JsonNode saved)
		{
			if (old is System.Text.Json.Nodes.JsonObject oo && saved is System.Text.Json.Nodes.JsonObject so)
			{
				var r = (System.Text.Json.Nodes.JsonObject)oo.DeepClone();
				foreach (var kv in so.ToList()) r[kv.Key] = kv.Value == null ? null : Merge(r[kv.Key], kv.Value);
				return r;
			}
			if (old is System.Text.Json.Nodes.JsonArray oa && saved is System.Text.Json.Nodes.JsonArray sa && oa.Count == sa.Count)
			{
				var r = new System.Text.Json.Nodes.JsonArray();
				for (int i = 0; i < sa.Count; i++) r.Add(sa[i] == null ? null : Merge(oa[i], sa[i]));
				return r;
			}
			return saved.DeepClone();
		}
		static int s_PersistAt = -1; static string s_BaseUrl;
		/// called every frame (CWBoot): store the client's profile after a locally answered purchase was applied by the game
		internal static void Tick()
		{
			if (s_PersistAt < 0 || CW.Port.GameTime.frameCount < s_PersistAt || Main.UserInfo == null) return;
			s_PersistAt = -1;
			var p = Profile(s_BaseUrl); if (p == null) return;
			var saved = System.Text.Json.Nodes.JsonNode.Parse(Main.UserInfo.ToJSON(WPAK: true)).AsObject();
			foreach (var key in new[] { "data", "stats", "class" })
				if (saved[key] is System.Text.Json.Nodes.JsonNode v) p[key] = Merge(p[key], v);
			File.WriteAllText(ProfilePath, p.ToJsonString());
			CW.Port.Log.Info("[LocalDataServer] client profile stored after purchase");
		}
		internal static WebArchive.Entry Answer(string url, byte[] body)
		{
			var u = new Uri(url); var q = WebArchive.Query(u.Query);
			// adm.php calls carry their operation in "q" (customization/player/main_load: character camo/mastering state)
			if (u.AbsolutePath.EndsWith("adm.php") && q.TryGetValue("q", out var adm))
			{
				// adm.php actions with local, state-free answers (no live data exists offline)
				// main_load is a read and the archive has recorded answers (11): replay those. The empty containers are only a
				// fallback when nothing matches (empty load_suits made LoadProfile throw KeyNotFound on Suits[suitNameIndex]).
				if (adm == "customization/player/main_load")
					return WebArchive.Find("POST", url, "") != null || WebArchive.Find("GET", url, "") != null ? null : WebArchive.Local(url,"{\"mod_info\":{\"result\":0,\"data\":{}},\"weapon_info\":{\"result\":0,\"data\":{}},\"load\":{},\"load_suits\":{},\"rarity_colors\":{}}");
				// ServerNetPlayer.OnCustomizationLoaded (in-process host): the joining player's mastering state. The live server
				// answers it empty to unofficial servers (recorded 2026-11-27; MasteringInfo.Initialize("") throws and the join
				// never finishes). Same format as customization/player/load (server/src/Api.cs): replay the recorded one.
				if (adm.StartsWith("customization/server/load/")
					&& WebArchive.Find("POST", u.GetLeftPart(UriPartial.Path) + "?q=customization/player/load", "") is { Data.Length: > 0 } pl)
					return WebArchive.Local(url, Encoding.UTF8.GetString(pl.Data));
				// write actions the client does not read back, or only checks "result"
				if (adm == "customization/player/save" || adm == "suspecter/report" || adm.StartsWith("ladder/skill/")
					|| adm.StartsWith("customization/player/save_suits/") || adm.StartsWith("customization/player/set_")
					|| adm.StartsWith("customization/player/camo/") || adm.StartsWith("customization/player/mod/buy/"))
					return WebArchive.Local(url, "{\"result\":0}");
			}
			if (!q.TryGetValue("action", out var action)) return null;
			string baseUrl = u.GetLeftPart(UriPartial.Path);
			string me = Main.UserInfo?.userID.ToString();
			bool mine = !q.TryGetValue("user_id", out var uid) || uid == me;
			switch (action)
			{
				// Unity MasterServer / the game's HttpMasterServer host list (PLAN H): no external master server exists offline.
				// Answer "updated" (Main.CheckVersion for the standalone realm) and an empty host list so the browser finishes
				// (Peer.GamesListLoaded) instead of waiting for a request that can never succeed. Hosting yourself is the
				// offline "ShowCreateServer" flow, not a list entry.
				case "gethosts":
				case "list" when u.AbsolutePath.EndsWith("/ms/") || u.AbsolutePath.EndsWith("/ms"):
					return WebArchive.Local(url, "{\"updated\":true,\"hosts\":[]}");
				// StandaloneKeepaliveRequest (the hosting game's minute ping, with its hostData in the query, so it never
				// matches a recording): "data":1 = the session is alive, as the live gateway answers. Without an answer
				// every ping threw KeyNotFound on "data" in OnResponse.
				case "keepalive":
					return WebArchive.Local(url, "{\"result\":0,\"data\":1}");
				case "idload" when uid == IDUtil.BotID.ToString():
				{
					// developer test bots (addbot / --cw-bots): the data server's bot profile was never recorded; the bots get the
					// recorded player profile (real data, same format) - test only, not a gameplay feature of the original
					var p = Profile(baseUrl);
					return p == null ? null : WebArchive.Local(url, p.ToJsonString());
				}
				case "load":
				case "idload" when mine:
				{
					var p = Profile(baseUrl);
					return p == null ? null : WebArchive.Local(url, p.ToJsonString());
				}
				// ---- server-decided actions that were never recorded (PLAN I). Offline the local profile is the account:
				// the answer has the shape the game's handler reads and the values it would have had (the client applies its
				// own costs/effects where it does so against the live server).
				case "vote":
				{
					if (Main.UserInfo == null) return null;
					return WebArchive.Local(url, "{\"result\":0,\"message\":\"\",\"new_votes\":" + (Main.UserInfo.votes.Value + 1) + ",\"new_repa\":" + (int)Main.UserInfo.repa.Value + "}");
				}
				case "wl_list":
					return WebArchive.Local(url, "{\"result\":0,\"list\":[]}");
				case "wl_add":
				case "wl_remove":
				case "ban":
					return WebArchive.Local(url, "{\"result\":0}");
				case "getrating":
				case "getSeasonRating":
				case "getClanRating":
				{
					// rating tables: use the recorded response when there is one (the live API recorded some types only);
					// the other types load as a valid empty table so the rating tab shows "no entries" instead of failing.
					if (WebArchive.Find("POST", url, "") != null || WebArchive.Find("GET", url, "") != null) return null;
					CW.Port.Log.Info($"[LocalDataServer] {action}: no recorded response, empty table");
					return WebArchive.Local(url, "{\"result\":0,\"data\":[]}");
				}
				case "skillUnlock":
				case "skillRent":
				{
					if (Profile(baseUrl) == null || Main.UserInfo == null) return null;
					s_PersistAt = CW.Port.GameTime.frameCount + 10; s_BaseUrl = baseUrl;
					CW.Port.Log.Info($"[LocalDataServer] {action} -> unlocked offline (currencies unchanged)");
					return WebArchive.Local(url, "{\"result\":0,\"new_cr\":" + Main.UserInfo.CR.Value + ",\"new_sp\":" + Main.UserInfo.SP.Value +
						",\"new_gp\":" + Main.UserInfo.GP.Value + "}");
				}
				case "reset_skills":
				case "reset_skillscr":
				{
					var p = Profile(baseUrl);
					if (p == null || Main.UserInfo == null) return null;
					int cleared = 0;
					foreach (var sk in Main.UserInfo.skillsInfos)
						if (sk != null && sk.Unlocked) { sk.Unlocked = false; sk.rentEnd = 0; cleared++; }
					s_PersistAt = CW.Port.GameTime.frameCount + 10; s_BaseUrl = baseUrl;
					CW.Port.Log.Info($"[LocalDataServer] {action}: {cleared} skills cleared offline");
					return WebArchive.Local(url, "{\"result\":0,\"user_id\":" + Main.UserInfo.userID + ",\"new_sp\":" + Main.UserInfo.SP.Value +
						",\"new_gp\":" + Main.UserInfo.GP.Value + ",\"new_cr\":" + Main.UserInfo.CR.Value + "}");
				}
				case "premiumWeaponUnlock":
				{
					// the GP rent end / newGP are server decisions that were not recorded; answer as a normal (CR) unlock:
					// without "premiumBuy" UnlockWeapon.OnResponse unlocks permanently and subtracts the CR price client-side
					if (Profile(baseUrl) == null) return null;
					s_PersistAt = CW.Port.GameTime.frameCount + 10; s_BaseUrl = baseUrl;
					CW.Port.Log.Info("[LocalDataServer] premiumWeaponUnlock -> CR unlock offline");
					return WebArchive.Local(url, "{\"result\":0}");
				}
				case "spinRoulette":
				{
					// the server's prize roll was not recorded; the first CR slot is a valid entry of the game's own
					// RouletteInfo table (Globals.I.RouletteInfo.amountCR[0] * level is applied client-side)
					if (Profile(baseUrl) == null) return null;
					s_PersistAt = CW.Port.GameTime.frameCount + 10; s_BaseUrl = baseUrl;
					CW.Port.Log.Info("[LocalDataServer] spinRoulette -> cr0 offline");
					return WebArchive.Local(url, "{\"result\":0,\"index\":\"cr0\"}");
				}
				case "weaponUnlock":
				{
					// credits purchase: on result 0 the client itself unlocks the weapon and subtracts the price (UnlockWeapon,
					// incl. its car_weap skill discount); its own updated profile is then stored (PersistClientSoon)
					if (Profile(baseUrl) == null) return null;
					s_PersistAt = CW.Port.GameTime.frameCount + 10; s_BaseUrl = baseUrl;
					CW.Port.Log.Info("[LocalDataServer] weaponUnlock " + (q.TryGetValue("weapon_index", out var wi) ? wi : "?"));
					return WebArchive.Local(url, "{\"result\":0}");
				}
				case "idsave" when mine:
				case "save":
				{
					var p = Profile(baseUrl); if (p == null) return null;
					string json = body != null && body.Length > 1 ? ComponentAce.Compression.Libs.zlib.SimpleZlib.Decompress(body) : "";
					if (string.IsNullOrEmpty(json) && body != null) json = Encoding.UTF8.GetString(body);
					if (json.StartsWith("json=")) json = Uri.UnescapeDataString(json[5..]);
					var saved = System.Text.Json.Nodes.JsonNode.Parse(json).AsObject();
					// deep merge: the save omits fields the load format has (weapon "id", daily bonus "result", ...), keep those
					foreach (var key in new[] { "data", "stats", "class" })
						if (saved[key] is System.Text.Json.Nodes.JsonNode v) p[key] = Merge(p[key], v);
					Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
					File.WriteAllText(ProfilePath, p.ToJsonString());
					CW.Port.Log.Info($"[LocalDataServer] {action}: profile saved ({json.Length} bytes) -> {ProfilePath}");
					return WebArchive.Local(url, "{\"result\":0}");
				}
			}
			return null;
		}
	}
}
