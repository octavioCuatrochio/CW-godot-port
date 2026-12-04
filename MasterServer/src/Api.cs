using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using CWServer;

namespace CWMaster;

/// /v1: this server's own JSON API. Players send `Authorization: Bearer <token>` (from /v1/auth/login); official match
/// servers send `X-Server-Key: <key>` (config officialServerKeys). The game client itself uses the original-format API
/// (Program.cs); the launcher uses /v1/auth/import and /v1/auth/register when that login answers "not registered".
sealed class V1Api(Config config, Accounts accounts, MasterAccounts store, ServerList servers, OriginalServers original, Archive archive)
{
	readonly Dictionary<string, (long id, string server, DateTime expires)> _tickets = new();
	readonly Dictionary<string, List<DateTime>> _imports = new();   // ip -> import attempts (rate limit)
	readonly GameData gameData = new(archive);
	readonly object _lock = new();
	static readonly TimeSpan TicketLife = TimeSpan.FromSeconds(60);

	sealed record Req(string Method, string[] Seg, Dictionary<string, string> Query, string Bearer, string ServerKey, string Ip, JsonObject Body, byte[] Raw);

	public HttpResponse Handle(HttpRequest http)
	{
		JsonObject body = null;
		if (http.Body.Length > 0)
		{
			if (http.Body.Length > 1 << 20) return Error(413, "body too large");
			// the save bodies are the game's own (zlib / plain / json=): handed to the route raw
			bool rawBody = http.Method == "POST" && http.Path.StartsWith("/v1/profiles/") && (http.Path.EndsWith("/save") || http.Path.EndsWith("/mastering"));
			if (!rawBody)
				try { body = JsonNode.Parse(http.Body) as JsonObject; } catch (System.Text.Json.JsonException) { return Error(400, "body is not JSON"); }
		}
		string auth = http.Headers.TryGetValue("Authorization", out var a) ? a : null;
		var r = new Req(http.Method, http.Path.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray(), Archive.Query(http.QueryString),
			auth != null && auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth[7..].Trim() : null,
			http.Headers.TryGetValue("X-Server-Key", out var k) ? k : null, http.RemoteIp, body, http.Body);
		var res = Route(r);
		Log.Line($"[v1] {r.Method} /{string.Join('/', r.Seg)} -> {res.Status} ({r.Ip})");   // never the body: it can hold passwords
		return res;
	}

	HttpResponse Route(Req r) => (r.Method, r.Seg.FirstOrDefault(), r.Seg.Length) switch
	{
		("GET", "health", 1) => Ok(new JsonObject { ["ok"] = true, ["protocols"] = new JsonArray(config.Protocols.Select(p => (JsonNode)p).ToArray()) }),
		("POST", "auth", 2) when r.Seg[1] == "register" => Register(r),
		("POST", "auth", 2) when r.Seg[1] == "import" => Import(r),
		("POST", "auth", 2) when r.Seg[1] == "login" => Login(r),
		("POST", "auth", 2) when r.Seg[1] == "logout" => Logout(r),
		("POST", "account", 2) when r.Seg[1] == "import" => ImportIntoSelf(r),
		("GET", "profile", 1) => OwnProfile(r),
		("GET", "profiles", 2) => ReadProfile(r, r.Seg[1]),
		("PATCH", "profiles", 2) => WriteProfile(r, r.Seg[1]),
		("GET", "servers", 1) => Ok(new JsonObject { ["servers"] = servers.List(r.Query.TryGetValue("proto", out var p) && p != "" ? Uri.UnescapeDataString(p) : null) }),
		("POST", "servers", 1) => RegisterServer(r),
		("DELETE", "servers", 2) => int.TryParse(r.Seg[1], out int port) && servers.Unregister(r.Ip, port) ? Ok() : Error(404, "not listed"),
		("POST", "players", 2) when r.Seg[1] == "verify" => VerifyPlayer(r),
		("GET", "profiles", 3) when r.Seg[2] == "mastering" => ReadMastering(r, r.Seg[1]),
		("POST", "profiles", 3) when r.Seg[2] == "save" => SaveProfile(r, r.Seg[1]),
		("POST", "profiles", 3) when r.Seg[2] == "mastering" => SaveMastering(r, r.Seg[1]),
		("GET", "gamedata", >= 2) => GameDataOf(r),
		("POST", "tickets", 1) => IssueTicket(r),
		("POST", "tickets", 2) when r.Seg[1] == "redeem" => RedeemTicket(r),
		_ => Error(404, "not found"),
	};

	static string Str(Req r, string key) => r.Body?[key]?.ToString() ?? "";

	/// start fresh: a new account with the fresh-player profile
	HttpResponse Register(Req r)
	{
		var (a, err) = accounts.Register(Str(r, "email"), Str(r, "password"), Str(r, "nick") is { Length: > 0 } n ? n : null);
		if (a == null) return Error(err == "email already registered" ? 409 : 400, err);
		store.CreateProfile(a, null);
		Log.Line($"[v1] new account {a.Id} (fresh)");
		return Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick, ["imported"] = false });
	}

	/// sign in to the original servers with these credentials and return the profile, or an error response (rate-limited
	/// per IP so this server is not a password-guessing proxy). The result's `imported_from` is stamped on the profile.
	(OriginalServers.Result res, HttpResponse error) FetchOriginal(string ip, string email, string password)
	{
		lock (_lock)
		{
			var list = _imports.TryGetValue(ip, out var l) ? l : _imports[ip] = new();
			list.RemoveAll(t => t < DateTime.UtcNow.AddHours(-1));
			if (list.Count >= config.ImportsPerIpPerHour) return (null, Error(429, "too many import attempts from this address; try again later", 1006));
			list.Add(DateTime.UtcNow);
		}
		var res = original.Fetch(email, password).GetAwaiter().GetResult();
		if (!res.Ok) return (null, Error(res.Code == 1001 ? 401 : res.Code == 1006 ? 429 : 502, res.Error, res.Code));
		if (accounts.OriginalImported(res.OriginalUserId)) return (null, Error(409, "that original account was already imported", 4090));
		res.Profile["imported_from"] = new JsonObject { ["server"] = "original", ["user_id"] = res.OriginalUserId, ["at"] = DateTime.UtcNow.ToString("o") };
		if (res.Mastering != null) res.Profile["server_mastering"] = res.Mastering;
		return (res, null);
	}

	/// the player agreed to let this server use their email + password once to copy their profile from the original
	/// servers; the new account here gets the same email + password
	HttpResponse Import(Req r)
	{
		if (r.Body?["consent"]?.GetValueKind() != System.Text.Json.JsonValueKind.True) return Error(400, "consent missing: the player must agree to the one-time use of their credentials");
		string email = Accounts.NormEmail(Str(r, "email")), password = Str(r, "password");
		if (Accounts.CheckNew(email, password) is { } bad) return Error(400, bad);
		if (accounts.IsRegistered(email)) return Error(409, "email already registered");
		var (res, error) = FetchOriginal(r.Ip, email, password);
		if (error != null) return error;
		var (a, err) = accounts.Register(email, password, res.Profile["data"]?["username"]?.ToString(), res.OriginalUserId);
		if (a == null) return Error(409, err);
		store.CreateProfile(a, res.Profile);
		Log.Line($"[v1] new account {a.Id} (imported from the original servers)");
		return Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick, ["imported"] = true, ["mastering"] = res.Mastering != null });
	}

	/// import later: a logged-in account that started fresh (never imported) copies an original profile into itself. The
	/// original credentials (`origEmail`/`origPassword`, default to this account's own email) are used once, with consent.
	HttpResponse ImportIntoSelf(Req r)
	{
		var a = accounts.BySession(r.Bearer);
		if (a == null) return Error(401, "not logged in");
		if (a.OriginalUserId != null) return Error(409, "this account has already imported a profile", 4091);
		if (r.Body?["consent"]?.GetValueKind() != System.Text.Json.JsonValueKind.True) return Error(400, "consent missing: the player must agree to the one-time use of their credentials");
		string origEmail = Str(r, "origEmail") is { Length: > 0 } oe ? oe : a.Email, origPass = Str(r, "origPassword");
		var (res, error) = FetchOriginal(r.Ip, origEmail, origPass);
		if (error != null) return error;
		if (!accounts.SetOriginalUserId(a.Id, res.OriginalUserId)) return Error(409, "this account has already imported a profile", 4091);
		store.CreateProfile(a, res.Profile);
		Log.Line($"[v1] account {a.Id} imported an original profile (import-later)");
		return Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick, ["imported"] = true, ["mastering"] = res.Mastering != null });
	}

	HttpResponse Login(Req r)
	{
		if (!accounts.IsRegistered(Str(r, "email"))) return Error(404, "not registered", 2001);
		var res = accounts.Login(Str(r, "email"), Str(r, "password"));
		if (res is not { } ok) return Error(401, "wrong email or password");
		return Ok(new JsonObject { ["token"] = ok.token, ["id"] = ok.account.Id, ["nick"] = ok.account.Nick });
	}

	HttpResponse Logout(Req r)
	{
		if (r.Bearer == null) return Error(401, "not logged in");
		accounts.Logout(r.Bearer);
		return Ok();
	}

	HttpResponse OwnProfile(Req r)
	{
		var a = accounts.BySession(r.Bearer);
		return a == null ? Error(401, "not logged in") : Raw(store.ProfileOf(a.Id.ToString()).Load(false));
	}

	/// anyone: the public part; an official match server: everything
	HttpResponse ReadProfile(Req r, string idText)
	{
		if (!long.TryParse(idText, out long id) || accounts.ById(id) == null) return Error(404, "no such player");
		string json = store.ProfileOf(id.ToString()).Load(false);
		if (config.IsOfficialKey(r.ServerKey)) return Raw(json);
		if (IsListedCaller(r)) return Raw(CommunityProfile(json));
		var d = JsonNode.Parse(json)?["data"];
		return Ok(new JsonObject
		{
			["id"] = id, ["nick"] = d?["username"]?.DeepClone(), ["level"] = d?["currentLevel"]?.DeepClone(), ["xp"] = d?["currentXP"]?.DeepClone(),
			["kills"] = d?["killCount"]?.DeepClone(), ["deaths"] = d?["deathCount"]?.DeepClone(), ["wins"] = d?["winCount"]?.DeepClone(), ["losses"] = d?["lossCount"]?.DeepClone(),
		});
	}

	/// official match servers: merge top-level parts (data / stats / class ...) into a profile
	HttpResponse WriteProfile(Req r, string idText)
	{
		if (!config.IsOfficialKey(r.ServerKey)) return Error(403, "only official match servers write profiles");
		if (!long.TryParse(idText, out long id) || accounts.ById(id) == null) return Error(404, "no such player");
		if (r.Body == null) return Error(400, "body missing");
		store.ProfileOf(id.ToString()).Mutate(p =>
		{
			foreach (var (k, v) in r.Body) if (k is not ("user_id" or "imported_from")) p[k] = v?.DeepClone();
			return (true, true);
		});
		return Ok();
	}

	/// a community match server (no official key) that names its own listed ip:port (`?port=` or body `port`)
	bool IsListedCaller(Req r)
	{
		int port = 0;
		if (!(r.Query.TryGetValue("port", out var q) && int.TryParse(q, out port)) && r.Body?["port"] is JsonValue pv) pv.TryGetValue(out port);
		return port > 0 && servers.IsListed(r.Ip, port);
	}

	/// what a community server gets of a profile: the game's own format (ServerLoad.OnLoad / UserInfo.Read parse it unchanged,
	/// so loadout, skills, weapons and stats stay) minus what identifies or bills the account: the import record, clans
	/// and the contact / social fields
	static readonly string[] PrivateData = { "email", "mail", "social_id", "hash", "sessionHash", "password" };
	static string CommunityProfile(string json)
	{
		if (JsonNode.Parse(json) is not JsonObject p) return json;
		p.Remove("imported_from"); p.Remove("server_clans"); p.Remove("server_mastering");
		if (p["data"] is JsonObject d) foreach (var k in PrivateData) d.Remove(k);
		return p.ToJsonString();
	}

	/// the account's profile for a mastering / save route: official key, else (reads only) a listed community server
	long? PlayerId(string idText) => long.TryParse(idText, out long id) && accounts.ById(id) != null ? id : null;

	/// POST /v1/players/verify {id, hash, port}: replaces what idload&hash= checked. Only a listed server may ask.
	HttpResponse VerifyPlayer(Req r)
	{
		if (!IsListedCaller(r)) return Error(403, "only a listed match server (its ip:port) may verify players");
		if (!long.TryParse(Str(r, "id"), out long id) || accounts.ById(id) is not { } a || a.AuthHash == null) return Error(404, "no such player or wrong hash");
		var given = Encoding.UTF8.GetBytes(Str(r, "hash")); var want = Encoding.UTF8.GetBytes(a.AuthHash);
		if (!CryptographicOperations.FixedTimeEquals(given, want)) return Error(404, "no such player or wrong hash");
		int permission = JsonNode.Parse(store.ProfileOf(id.ToString()).Load(false) ?? "{}")?["data"]?["permission"] is JsonValue pv && pv.TryGetValue(out int pm) ? pm : 0;
		return Ok(new JsonObject { ["id"] = id, ["nick"] = a.Nick, ["permission"] = permission });
	}

	/// GET /v1/profiles/<id>/mastering: the text adm.php?q=customization/server/load/<id> answers (404 where that answers NULL)
	HttpResponse ReadMastering(Req r, string idText)
	{
		if (!config.IsOfficialKey(r.ServerKey) && !IsListedCaller(r)) return Error(403, "match servers only");
		if (PlayerId(idText) is not { } id) return Error(404, "no such player");
		var rules = new Rules(store.ProfileOf(id.ToString()), gameData);
		return rules.HandleAdm("customization/player/load", new()) is { } m ? Raw(m.ToJsonString()) : Error(404, "no mastering state");
	}

	/// POST /v1/profiles/<id>/save: the body idsave takes (zlib / plain / json=), merged by Profile.Save as idsave does.
	/// Answer {"result":0} (what OnProfileSaved reads); {"result":1} when the profile can't be saved.
	HttpResponse SaveProfile(Req r, string idText)
	{
		if (!config.IsOfficialKey(r.ServerKey)) return Error(403, "only official match servers save profiles");
		if (PlayerId(idText) is not { } id) return Error(404, "no such player");
		if (r.Raw.Length == 0) return Error(400, "body missing");
		try { return store.ProfileOf(id.ToString()).Save(r.Raw, "v1 save") ? Raw("{\"result\":0}") : Raw("{\"result\":1}"); }
		catch (System.Text.Json.JsonException) { return Error(400, "body is not JSON"); }
		catch (InvalidOperationException) { return Error(400, "body is not a JSON object"); }
	}

	/// POST /v1/profiles/<id>/mastering: the body of adm.php?q=customization/player/save ({userID: MasteringWeaponStats}).
	/// The game API answers that call {"result":0} and keeps nothing (no merge code exists for it), so this does the same.
	HttpResponse SaveMastering(Req r, string idText)
	{
		if (!config.IsOfficialKey(r.ServerKey)) return Error(403, "only official match servers save mastering");
		if (PlayerId(idText) is null) return Error(404, "no such player");
		return Raw("{\"result\":0}");
	}

	/// GET /v1/gamedata/<adm query, e.g. setting/getGlobals>: the recorded adm.php?q=<name> answer, bytes as recorded
	HttpResponse GameDataOf(Req r)
	{
		string name = string.Join('/', r.Seg.Skip(1));
		var e = archive.Entries.LastOrDefault(x => x.Status == 200 && x.Path.EndsWith("adm.php") && x.Query.TryGetValue("q", out var q) && Uri.UnescapeDataString(q) == name);
		return e == null ? Error(404, "no such game data") : new HttpResponse { Headers = { new[] { "content-type", "application/json" } }, Body = e.Data };
	}

	HttpResponse RegisterServer(Req r)
	{
		if (r.Body == null) return Error(400, "body missing");
		bool official = config.IsOfficialKey(r.ServerKey);
		if (r.ServerKey != null && !official) return Error(403, "unknown server key");
		var (entry, err) = servers.Register(r.Ip, r.Body, official);
		return entry == null ? Error(400, err) : Ok(new JsonObject { ["server"] = entry, ["ttl"] = config.ServerTtlSeconds });
	}

	HttpResponse IssueTicket(Req r)
	{
		var a = accounts.BySession(r.Bearer);
		if (a == null) return Error(401, "not logged in");
		string server = Str(r, "server");
		if (server == "") return Error(400, "server missing");
		string ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
		lock (_lock)
		{
			foreach (var key in _tickets.Where(t => t.Value.expires < DateTime.UtcNow).Select(t => t.Key).ToList()) _tickets.Remove(key);
			_tickets[ticket] = (a.Id, server, DateTime.UtcNow + TicketLife);
		}
		return Ok(new JsonObject { ["ticket"] = ticket, ["expiresIn"] = (int)TicketLife.TotalSeconds });
	}

	HttpResponse RedeemTicket(Req r)
	{
		if (r.Body?["port"] is not JsonValue pv || !pv.TryGetValue(out int port)) return Error(400, "port missing");
		(long id, string server, DateTime expires) t;
		lock (_lock) if (!_tickets.Remove(Str(r, "ticket"), out t) || t.expires < DateTime.UtcNow) return Error(404, "unknown or expired ticket");
		if (t.server != r.Ip + ":" + port) return Error(403, "ticket was issued for another server");
		var a = accounts.ById(t.id);
		return Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick });
	}

	static HttpResponse Ok(JsonNode body = null) => Json(200, body ?? new JsonObject { ["ok"] = true });
	static HttpResponse Raw(string json) => new() { Headers = { new[] { "content-type", "application/json" } }, Body = Encoding.UTF8.GetBytes(json ?? "{}") };
	static HttpResponse Error(int status, string message, int code = 0)
	{
		var o = new JsonObject { ["error"] = message };
		if (code != 0) o["code"] = code;
		return Json(status, o);
	}
	static HttpResponse Json(int status, JsonNode body) => new()
	{
		Status = status, Message = status == 200 ? "OK" : "Error",
		Headers = { new[] { "content-type", "application/json" } }, Body = Encoding.UTF8.GetBytes(body.ToJsonString()),
	};
}
