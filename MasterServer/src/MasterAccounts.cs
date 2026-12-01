using System.Security.Cryptography;
using System.Text.Json.Nodes;
using CWServer;

namespace CWMaster;

/// MasterServer's account store as the game API (LegacyBackend's code) sees it: only registered accounts log in (an
/// unknown email gets result 2001: the launcher offers import / start fresh), no session = no account, and only match-server
/// accounts (config matchServerAccounts) load or save other players' profiles. Profiles are kept in the game's own `load`
/// format (data/profiles/<id>.json), so the game reads them unchanged.
sealed class MasterAccounts : IAccounts
{
	readonly Config _config;
	readonly Accounts _accounts;
	readonly string _profileDir, _freshFile;
	readonly Archive _archive;
	readonly object _lock = new();
	readonly Dictionary<string, Profile> _profiles = new();
	readonly Dictionary<string, string> _cookies = new();   // PHPSESSID -> uid (memory: a restart = log in again)
	public int ContractsHours = 24;

	public MasterAccounts(Config config, Accounts accounts, string dataDir, string seedProfile, Archive archive)
	{
		_config = config; _accounts = accounts; _archive = archive;
		_profileDir = Path.Combine(dataDir, "profiles"); Directory.CreateDirectory(_profileDir);
		_freshFile = Path.Combine(dataDir, "fresh_profile.json");
		if (!File.Exists(_freshFile) && File.Exists(seedProfile))
		{
			Store.WriteAtomic(_freshFile, FreshProfile.From(JsonNode.Parse(File.ReadAllText(seedProfile)).AsObject()).ToJsonString());
			Log.Line($"[master] fresh-player profile made from {seedProfile} -> {_freshFile} (review it: starting money and unlocks)");
		}
	}

	public string SeedFile => _freshFile;
	public string DefaultUid => null;
	public bool IsRegistered(string email) => _accounts.IsRegistered(email);
	public bool MayWriteOthers(string uid) => long.TryParse(uid, out long id) && _accounts.ById(id) is { } a && _config.IsMatchServerAccount(a.Email);

	public (string uid, string sessionHash, string cookie)? Login(string email, string password, bool hashed)
	{
		if (_accounts.GameLogin(email, password, hashed) is not { } ok) return null;
		string uid = ok.account.Id.ToString();
		string cookie = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
		lock (_lock) _cookies[cookie] = uid;
		return (uid, ok.sessionHash, cookie);
	}

	public string AuthHash(string uid) => long.TryParse(uid, out long id) ? _accounts.ById(id)?.AuthHash : null;

	public string UidForCookie(string cookieHeader)
	{
		if (string.IsNullOrEmpty(cookieHeader)) return null;
		foreach (var part in cookieHeader.Split(';', ','))
		{
			var kv = part.Trim().Split('=', 2);
			if (kv.Length == 2 && kv[0] == "PHPSESSID") lock (_lock) if (_cookies.TryGetValue(kv[1], out var uid)) return uid;
		}
		return null;
	}

	public bool Exists(string uid) => long.TryParse(uid, out long id) && _accounts.ById(id) != null;

	public Profile ProfileOf(string uid)
	{
		lock (_lock)
		{
			if (_profiles.TryGetValue(uid, out var p)) return p;
			return _profiles[uid] = new Profile(Path.Combine(_profileDir, uid + ".json"), _freshFile, _archive) { ContractsHours = ContractsHours };
		}
	}

	/// a new account's profile: `root` (an imported original profile) or the fresh-player one, made this account's
	public void CreateProfile(Accounts.Account a, JsonObject root)
	{
		root ??= JsonNode.Parse(File.ReadAllText(_freshFile)).AsObject();
		string uid = a.Id.ToString();
		root.Remove("server_clans");
		root["user_id"] = uid;
		if (root["server_mastering"] is JsonObject m) m["user_id"] = uid;
		if (root["data"] is JsonObject d)
		{
			d["username"] = a.Nick;
			if (d["contracts"] is JsonObject c) c["user_id"] = uid;
			// clans don't carry over (they live on the original servers)
			d["clanID"] = 0; d["clanTag"] = ""; d["clan_name"] = ""; d["isClanLeader"] = false; d["clan_role"] = 1; d["clan_requests"] = 0; d["clan_message"] = "";
		}
		lock (_lock)
		{
			Store.WriteAtomic(Path.Combine(_profileDir, uid + ".json"), root.ToJsonString());
			_profiles.Remove(uid);
		}
	}
}

/// the profile a new player starts with. The original servers' new-player profile was never recorded, so it is the seed
/// profile (a level-0 account) with every bit of progress reset: XP, counters, stats, achievements, awards, clan, contracts.
/// Money and unlocks stay the seed's: set them in data/fresh_profile.json to the remaster's starting values.
static class FreshProfile
{
	public static JsonObject From(JsonObject seed)
	{
		var p = (JsonObject)seed.DeepClone();
		foreach (var k in p.Select(kv => kv.Key).Where(k => k.StartsWith("server_")).ToList()) p.Remove(k);
		p["newUser"] = true;
		if (p["data"] is JsonObject d)
		{
			foreach (var k in new[] { "currentXP", "killCount", "deathCount", "winCount", "lossCount", "currentLevel", "hcCurrentXP", "hcKillCount",
				"hcDeathCount", "hcWinCount", "hcLossCount", "friendsAdded", "delta_xp", "delta_cr", "clan_earn", "clan_earn_proc", "clan_place", "repa", "banned", "permission" })
				if (d.ContainsKey(k)) d[k] = 0;
			d["newLevel"] = -1; d["awards"] = new JsonObject(); d["is_suspect"] = false; d["isWinner"] = false; d["is_imported"] = false; d["social_id"] = "";
			if (d["achievements"] is JsonArray ach) d["achievements"] = new JsonArray(ach.Select(_ => (JsonNode)0).ToArray());
			if (d["contracts"] is JsonObject c) foreach (var k in new[] { "easy_counter", "normal_counter", "hard_counter" }) if (c.ContainsKey(k)) c[k] = 0;
		}
		if (p["stats"] is JsonObject s)
			foreach (var k in s.Select(kv => kv.Key).ToList())
				s[k] = s[k] is JsonArray arr ? new JsonArray(arr.Select(_ => (JsonNode)0).ToArray()) : 0;
		return p;
	}
}
