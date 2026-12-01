using System.Text;
using System.Text.Json;

namespace CWServer;

/// gw-01.contractwarsgame.com: the game's web API (`/?action=`, clans.php, adm.php?q=, ...).
/// Order: actions implemented here -> recorded live response -> MISS (logged to data/misses.jsonl for the inventory).
/// Only rules that are known go in here (from the client code or recorded responses); see ACTIONS.md for what is open.
sealed class Api(Archive archive, IAccounts accounts, GameData g, Clans clans, MasterServer master, bool moder, string missFile)
{
	readonly object _missLock = new();

	public HttpResponse Handle(HttpRequest r)
	{
		var q = Archive.Query(r.QueryString);
		string action = q.TryGetValue("action", out var a) ? Uri.UnescapeDataString(a) : null;
		string adm = r.Path.EndsWith("adm.php") && q.TryGetValue("q", out var qq) ? Uri.UnescapeDataString(qq) : null;
		// the account: session cookie from init; without one (the port's in-process mode, old clients) the first account
		string uid = accounts.UidForCookie(r.Headers.TryGetValue("Cookie", out var ck) ? ck : null) ?? accounts.DefaultUid;
		// no session and no default account (MasterServer): nothing tied to an account answers (the login, the anti-cheat
		// keepalive and the host list still do); global reads (setting/getMaps ...) still come from the recordings below
		bool anonymousOk = action is "init" or "keepalive" or "gethosts" || r.Path.EndsWith("/ms/") || r.Path.EndsWith("/ms");
		if (uid == null && !anonymousOk && (action is "load" or "save" or "idload" or "idsave" || r.Path.EndsWith("clans.php")))
			return HttpResponse.Text("{\"result\":1,\"error\":\"not logged in\"}");

		var local = uid == null && !anonymousOk ? null : Local(r, q, action, adm, uid);
		if (local != null) { Log.Line($"{r.Method} {r.Path} {action ?? adm} [{uid}] -> local"); return local; }

		var bodies = new HashSet<string> { r.Body.Length > 0 ? Convert.ToBase64String(r.Body) : "", Encoding.UTF8.GetString(r.Body) };
		var e = archive.Find(r.Method, r.Path, q, bodies);
		if (e != null)
		{
			Log.Line($"{r.Method} {r.Path} {action ?? adm ?? ""} -> recorded {e.Status} ({e.Data.Length} bytes)");
			return new HttpResponse { Status = e.Status, Message = e.Message, Headers = e.Headers.Where(h => !h[0].Equals("set-cookie", StringComparison.OrdinalIgnoreCase)).ToList(), Body = e.Data };
		}
		Miss(r, action ?? adm);
		return HttpResponse.NotFound();
	}

	/// RequestCompressed (decompress: true): the reply body is a zlib stream (SimpleZlib.Decompress)
	static HttpResponse Zlib(string json)
	{
		using var ms = new MemoryStream();
		using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
			z.Write(Encoding.UTF8.GetBytes(json));
		return HttpResponse.Bytes(ms.ToArray(), "text/html");
	}

	HttpResponse Local(HttpRequest r, Dictionary<string, string> q, string action, string adm, string uid)
	{
		// server-side calls (match server: idload/idsave/customization/server/load) name the player explicitly
		string forUid = q.TryGetValue("user_id", out var qu) && (action == "idload" || action == "idsave") ? Uri.UnescapeDataString(qu) : uid;
		var profile = forUid == null ? null : accounts.ProfileOf(forUid);
		var rules = profile == null ? null : new Rules(profile, g);
		// reading / writing someone else's whole profile (a match server loading / saving a player): only accounts allowed to
		const string denied = "{\"result\":1,\"error\":\"not allowed\"}";
		if (action is "idsave" or "idload" && forUid != uid && forUid != "-999" && !accounts.MayWriteOthers(uid)) return HttpResponse.Text(denied);
		if (r.Path.EndsWith("/ms/") || r.Path.EndsWith("/ms"))
		{
			switch (action)
			{
				case "register":
				{
					var host = System.Text.Json.Nodes.JsonNode.Parse(Profile.Decode(r.Body)) as System.Text.Json.Nodes.JsonObject;
					if (host == null) return HttpResponse.Text("{\"result\":1}");
					master.Register(host, r.RemoteIp);
					return HttpResponse.Text("{\"result\":0}");
				}
				case "unregister":
					master.Unregister(q.TryGetValue("ip", out var ip) ? ip : r.RemoteIp, q.TryGetValue("port", out var port) ? port : "");
					return HttpResponse.Text("{\"result\":0}");
				case "list":
					return Zlib(new System.Text.Json.Nodes.JsonObject { ["updated"] = true, ["hosts"] = master.List() }.ToJsonString());
			}
		}
		if (adm != null)
		{
			// writes the client does not read back, or only checks "result" (same set as the port's LocalDataServer)
			// writes the client only checks "result" for and whose effect no client code defines
			if (adm == "customization/player/save" || adm == "suspecter/report" || adm.StartsWith("ladder/skill/")
				|| adm.StartsWith("customization/player/set_camo_info/"))
				return HttpResponse.Text("{\"result\":0}");
			if (adm.StartsWith("customization/player/save_suits/")) return HttpResponse.Text(rules.SaveSuit(adm, r.Body).ToJsonString());
			if (adm == "customization/player/load_suits") return rules.LoadSuits() is { } su ? HttpResponse.Text(su.ToJsonString()) : null;
			// UnlockMasteringWtask (match server): wtask/server_unlock/<uid>/<weapon> = that player's weapon task meta
			const string su2 = "customization/player/wtask/server_unlock/";
			if (adm.StartsWith(su2))
			{
				var pr = adm[su2.Length..].Split('/');
				if (pr.Length < 2 || !accounts.Exists(pr[0])) return HttpResponse.Text("{\"result\":1}");
				if (pr[0] != uid && !accounts.MayWriteOthers(uid)) return HttpResponse.Text(denied);
				return HttpResponse.Text(new Rules(accounts.ProfileOf(pr[0]), g).HandleAdm("customization/player/set_wtask_info/" + pr[1], q).ToJsonString());
			}
			// ServerNetPlayer.OnCustomizationLoaded: the joining player's mastering state (MasteringInfo, same format as
			// customization/player/load); the live server answered NULL to unofficial servers
			const string sl = "customization/server/load/";
			if (adm.StartsWith(sl))
			{
				string who = adm[sl.Length..].Trim('/');
				if (!accounts.Exists(who)) return null;
				return new Rules(accounts.ProfileOf(who), g).HandleAdm("customization/player/load", q) is { } m ? HttpResponse.Text(m.ToJsonString()) : null;
			}
			return rules.HandleAdm(adm, q) is { } ra ? HttpResponse.Text(ra.ToJsonString()) : null;
		}
		switch (action)
		{
			// HttpMasterServer.RequestHostList (standalone realm): registered servers, zlib (RequestCompressed)
			case "gethosts":
				return Zlib(new System.Text.Json.Nodes.JsonObject { ["updated"] = true, ["hosts"] = master.List() }.ToJsonString());
			case "load":
			case "idload":
			{
				// developer bots (IDUtil.BotID): the seed profile, read-only (as the port's LocalDataServer)
				if (action == "idload" && forUid == "-999") return File.Exists(accounts.SeedFile) ? HttpResponse.Text(File.ReadAllText(accounts.SeedFile)) : null;
				var p = profile.Load(moder);
				return p == null ? null : HttpResponse.Text(p);
			}
			case "save":
			case "idsave":
				if (forUid == "-999") return HttpResponse.Text("{\"result\":0}");
				return profile.Save(r.Body, action) ? HttpResponse.Text("{\"result\":0}") : null;
			// the client's anti-cheat keepalive (CygWin32L, NetEmulation on join/leave): the live endpoint replies
			// {"result":0,"data":1} and the client only re-inits the session when data is false
			case "keepalive":
				return HttpResponse.Text("{\"result\":0,\"data\":1}");
			// login (InitUser): the account for this email (created on first login), a new rotating sessionHash
			// (PlayerPrefs "Password"), a session cookie; the rest of the reply = the recorded live answer
			case "init":
			{
				var e = archive.Entries.LastOrDefault(x => x.Status == 200 && x.Query.TryGetValue("action", out var ia) && ia == "init"
					&& x.Data.Length > 0 && Encoding.UTF8.GetString(x.Data).Contains("\"result\":0"));
				if (e == null) return null;
				string email = q.TryGetValue("email", out var em) ? Uri.UnescapeDataString(em) : "";
				string pass = q.TryGetValue("password", out var pw) ? Uri.UnescapeDataString(pw) : "";
				bool hashed = q.TryGetValue("passHashed", out var ph) && ph.Equals("True", StringComparison.OrdinalIgnoreCase);
				var j = System.Text.Json.Nodes.JsonNode.Parse(Encoding.UTF8.GetString(e.Data)).AsObject();
				// MasterServer: an email nobody registered -> 2001; the launcher then offers to import the original
				// profile or to start fresh (MasterServer /v1/auth/import, /v1/auth/register) and logs in again
				if (email.Length > 0 && !accounts.IsRegistered(email))
					return HttpResponse.Text("{\"result\":2001,\"error\":\"not registered\",\"data\":false,\"ss\":\"none\"}");
				var login = email.Length > 0 ? accounts.Login(email, pass, hashed) : null;
				if (login == null)   // a saved (hashed) password that no longer matches: the live refusal (recorded); a typed one: wrong password
					return HttpResponse.Text(hashed ? "{\"result\":1007,\"error\":\"wrong hash\",\"data\":false,\"ss\":\"none\"}" : "{\"result\":1001,\"error\":\"wrong email or password\",\"data\":false,\"ss\":\"none\"}");
				var (luid, session, cookie) = login.Value;
				j["user_id"] = long.Parse(luid);
				j["sessionHash"] = session;
				j["hash"] = accounts.AuthHash(luid);
				j["time"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
				var res = HttpResponse.Text(j.ToJsonString());
				res.Headers.Add(new[] { "Set-Cookie", "PHPSESSID=" + cookie + "; path=/" });
				return res;
			}
		}
		if (action != null && (r.Path.EndsWith("clans.php") || action == "resetClanRequests") && clans.Handle(uid, action, q) is { } rc)
			return HttpResponse.Text(rc.ToJsonString());
		return action != null && !r.Path.EndsWith("clans.php") && rules.Handle(action, q) is { } rr ? HttpResponse.Text(rr.ToJsonString()) : null;
	}

	void Miss(HttpRequest r, string action)
	{
		Log.Line($"MISS {r.Method} http://{r.Host}{r.Target} body={Encoding.UTF8.GetString(r.Body.Take(200).ToArray())}");
		string line = JsonSerializer.Serialize(new Dictionary<string, object> {
			["time"] = DateTime.UtcNow.ToString("o"), ["method"] = r.Method, ["host"] = r.Host, ["path"] = r.Path,
			["action"] = action ?? "", ["target"] = r.Target, ["body_len"] = r.Body.Length });
		lock (_missLock)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(missFile));
			File.AppendAllText(missFile, line + "\n");
		}
	}
}

/// cdn-01.contractwarsgame.com: static files. Mirror Unity/_cdn/<path after /standalone/>; bundles from the original
/// install's Cache (4-byte StandaloneCacher prefix stripped, `.meta` = {"size": n}), as LocalContent / replay_server.py.
sealed class Cdn(string mirror, string cache, Archive archive)
{
	public HttpResponse Handle(HttpRequest r)
	{
		string path = r.Path;
		string rel = path.Contains("/standalone/") ? path.Split("/standalone/", 2)[1] : path.TrimStart('/');
		rel = Uri.UnescapeDataString(rel);
		if (rel.Contains("..")) return HttpResponse.NotFound();
		string name = Path.GetFileName(rel), ext = Path.GetExtension(name);
		string cached = Path.Combine(cache, Path.GetFileNameWithoutExtension(name) + ".unity3d");
		string mirrored = Path.Combine(mirror, rel);
		byte[] data;
		if ((ext == ".unity3d" || ext == ".meta") && File.Exists(cached))
			data = ext == ".meta" ? Encoding.UTF8.GetBytes("{\"size\": " + new FileInfo(cached).Length + "}") : File.ReadAllBytes(cached)[4..];
		else if (File.Exists(mirrored)) data = File.ReadAllBytes(mirrored);
		else
		{
			var e = archive.Find("GET", path, new(), new[] { "" });
			if (e == null) { Log.Line("CDN MISS " + path); return HttpResponse.NotFound(); }
			data = e.Data;
		}
		Log.Line($"CDN {rel} ({data.Length} bytes)");
		return HttpResponse.Bytes(data);
	}
}
