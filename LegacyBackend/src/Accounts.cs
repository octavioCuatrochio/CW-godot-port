using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace CWServer;

/// Every account and its stored state. data/accounts.json = email -> user id + credential; data/profiles/<uid>.json =
/// that account's profile in the game's `load` format (plus the server's own per-account state: mastering, attempts).
/// Sessions: init answers with a PHPSESSID cookie like the live server; HtmlLayer sends it back with every request
/// (Request.SendBody), which is how a request is tied to its account.
sealed class Accounts : IAccounts
{
	/// offline: any email logs in (the first login creates the account) and every session is trusted
	public bool IsRegistered(string email) => true;
	public bool MayWriteOthers(string uid) => true;

	readonly string _dir, _file, _seed;
	readonly Archive _archive;
	readonly object _lock = new();
	readonly Dictionary<string, Profile> _profiles = new();
	readonly Dictionary<string, string> _sessions = new();   // PHPSESSID -> uid (in memory: a restart = log in again)
	JsonObject _db;

	public Accounts(string dataDir, string seedProfile, Archive archive)
	{
		_dir = dataDir; _file = Path.Combine(dataDir, "accounts.json"); _seed = seedProfile; _archive = archive;
		Directory.CreateDirectory(Path.Combine(dataDir, "profiles"));
		_db = File.Exists(_file) ? JsonNode.Parse(File.ReadAllText(_file)).AsObject() : new JsonObject { ["accounts"] = new JsonObject() };
		// the recorded account (the live server's user id for the recorded login) keeps its id; its old single-profile
		// store (server/data/profile.json) becomes its profile file
		string legacy = Path.Combine(dataDir, "profile.json");
		var rec = RecordedInit();
		if (rec.uid != null && File.Exists(legacy) && !File.Exists(ProfilePath(rec.uid))) File.Move(legacy, ProfilePath(rec.uid));
	}

	public string SeedFile => _seed;
	public int ContractsHours = 24;
	JsonObject All => _db["accounts"].AsObject();
	string ProfilePath(string uid) => Path.Combine(_dir, "profiles", uid + ".json");
	void Save() { File.WriteAllText(_file, _db.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); }

	/// the email + user id of the last successful recorded live login
	(string email, string uid) RecordedInit()
	{
		var e = _archive.Entries.LastOrDefault(x => x.Status == 200 && x.Query.TryGetValue("action", out var a) && a == "init" && x.Query.ContainsKey("email"));
		if (e == null) return (null, null);
		var j = JsonNode.Parse(Encoding.UTF8.GetString(e.Data));
		if ((int?)j?["result"] != 0) return (null, null);
		return (Uri.UnescapeDataString(e.Query["email"]).ToLowerInvariant(), j["user_id"]?.ToString());
	}

	public string DefaultUid
	{
		get { lock (_lock) return All.Select(kv => kv.Value?["user_id"]?.ToString()).FirstOrDefault() ?? RecordedInit().uid ?? "1"; }
	}

	/// init: an unknown email creates the account. passHashed=True sends the last sessionHash (rotated per login),
	/// False sends the typed password (kept only as SHA-256). Returns null when the credential doesn't match.
	public string AuthHash(string uid) { lock (_lock) return All.Select(kv => kv.Value as JsonObject).FirstOrDefault(a => a?["user_id"]?.ToString() == uid)?["auth_hash"]?.ToString(); }

	public (string uid, string sessionHash, string cookie)? Login(string email, string password, bool hashed)
	{
		lock (_lock)
		{
			email = email.ToLowerInvariant();
			var acc = All[email] as JsonObject;
			if (acc == null)
			{
				var rec = RecordedInit();
				string uid = rec.email == email && rec.uid != null ? rec.uid
					// above every id this server knows (accounts + the recorded live account), so no recorded player id is reused
					: (All.Select(kv => long.TryParse(kv.Value?["user_id"]?.ToString(), out long v) ? v : 0)
						.Append(long.TryParse(rec.uid, out long ru) ? ru : 0).DefaultIfEmpty(0).Max() + 1).ToString();
				if (rec.uid != null && uid == rec.uid && email != rec.email) uid = (long.Parse(uid) + 1).ToString();
				acc = new JsonObject { ["user_id"] = uid, ["created"] = DateTime.UtcNow.ToString("o") };
				All[email] = acc;
				Log.Line($"new account {uid}");
			}
			// first login of an account: whatever it sends becomes its credential (offline: there is no other source)
			string pwd = hashed ? null : Sha(password);
			if (hashed)
			{
				if (acc["session_hash"] is JsonValue sh && (string)sh != password && acc["password_sha256"] != null) return null;
			}
			else if (acc["password_sha256"] is JsonValue ps && (string)ps != pwd) return null;
			if (pwd != null) acc["password_sha256"] = pwd;
			acc["auth_hash"] ??= Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();   // init "hash" (UserInfo.HashID)
			string session = Token(16);
			acc["session_hash"] = session;
			acc["last_login"] = DateTime.UtcNow.ToString("o");
			Save();
			string cookie = Token(26);
			_sessions[cookie] = (string)acc["user_id"];
			return ((string)acc["user_id"], session, cookie);
		}
	}

	public string UidForCookie(string cookieHeader)
	{
		if (string.IsNullOrEmpty(cookieHeader)) return null;
		foreach (var part in cookieHeader.Split(';', ','))
		{
			var kv = part.Trim().Split('=', 2);
			if (kv.Length == 2 && kv[0] == "PHPSESSID") lock (_lock) if (_sessions.TryGetValue(kv[1], out var uid)) return uid;
		}
		return null;
	}

	public bool Exists(string uid) { lock (_lock) return All.Any(kv => kv.Value?["user_id"]?.ToString() == uid) || File.Exists(ProfilePath(uid)); }

	/// the account's profile store; a new account starts from the seed profile (the recorded account's profile: the live
	/// server's new-player profile was never recorded), with its own id and name
	public Profile ProfileOf(string uid)
	{
		lock (_lock)
		{
			if (_profiles.TryGetValue(uid, out var p)) return p;
			var rec = RecordedInit();
			bool fresh = uid != rec.uid && !File.Exists(ProfilePath(uid));
			p = new Profile(ProfilePath(uid), _seed, _archive) { ContractsHours = ContractsHours };
			if (fresh)
			{
				string email = All.FirstOrDefault(kv => kv.Value?["user_id"]?.ToString() == uid).Key ?? uid;
				p.Mutate<bool>(root =>
				{
					foreach (var k in new[] { "server_mastering", "server_attempts", "server_clans" }) root.Remove(k);
					if (root["data"] is JsonObject d)
					{
						d["username"] = email.Split('@')[0];
						if (d["contracts"] is JsonObject c) c["user_id"] = uid;
						d["clanID"] = 0; d["clanTag"] = ""; d["clan_name"] = ""; d["isClanLeader"] = false; d["clan_role"] = 1;
					}
					root["user_id"] = uid;
					return (true, true);
				});
			}
			return _profiles[uid] = p;
		}
	}

	static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s ?? ""))).ToLowerInvariant();
	static string Token(int n) { const string a = "abcdefghijklmnopqrstuvwxyz0123456789"; var b = RandomNumberGenerator.GetBytes(n); return new string(b.Select(x => a[x % a.Length]).ToArray()); }
}

/// HttpMasterServer: dedicated/hosting servers register (ms/?action=register, HostInfo JSON, zlib); clients list
/// (?action=gethosts / ms/?action=list, zlib-compressed {"updated","hosts"}). Entries expire when not re-registered.
sealed class MasterServer
{
	readonly object _lock = new();
	readonly Dictionary<string, (JsonObject host, DateTime seen)> _hosts = new();
	static readonly TimeSpan Ttl = TimeSpan.FromSeconds(90);   // the live expiry is unknown; servers re-register while running

	public void Register(JsonObject host, string remoteIp)
	{
		if (string.IsNullOrEmpty(host["ip"]?.ToString()) || host["ip"]?.ToString() == "0.0.0.0") host["ip"] = remoteIp;
		string key = host["ip"] + ":" + host["port"];
		lock (_lock) _hosts[key] = (host, DateTime.UtcNow);
	}
	public void Unregister(string ip, string port) { lock (_lock) _hosts.Remove(ip + ":" + port); }
	/// more hosts for the list (MasterServer: the servers registered through /v1 with a hostInfo); null = none
	public Func<JsonArray> Extra;
	public JsonArray List()
	{
		lock (_lock)
		{
			foreach (var k in _hosts.Where(kv => DateTime.UtcNow - kv.Value.seen > Ttl).Select(kv => kv.Key).ToList()) _hosts.Remove(k);
			var all = _hosts.Values.Select(h => (JsonNode)h.host.DeepClone()).ToList();
			if (Extra?.Invoke() is { } extra) all.AddRange(extra.Select(h => h.DeepClone()));
			return new JsonArray(all.ToArray());
		}
	}
}
