using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CWMaster;

/// data/accounts.json: one account per email. Passwords as PBKDF2-SHA256 (salted). Every secret a client holds (the /v1
/// token, the game's "remember me" sessionHash) is random and stored only as its SHA-256, so the file never holds anything
/// a client could log in with.
sealed class Accounts
{
	public sealed class Account
	{
		public long Id { get; set; }
		public string Email { get; set; } = "";
		public string Nick { get; set; } = "";
		public string PassSalt { get; set; } = "";
		public string PassHash { get; set; } = "";
		public Dictionary<string, DateTime> Sessions { get; set; } = new();   // sha256(v1 token) -> expiry (UTC)
		public string GameSessionHash { get; set; }   // sha256 of the game's current sessionHash ("remember me")
		public string AuthHash { get; set; }          // the game's init "hash" (UserInfo.HashID), stable
		public long? OriginalUserId { get; set; }     // set when the profile was imported from the original servers
		public DateTime Created { get; set; }
	}

	/// account ids start here, above every id the original servers used, so an imported profile's references to other
	/// original players (friends, clan lists) never point at a remaster account
	const long FirstId = 1_000_000_000;
	const int Iterations = 210_000;
	static readonly TimeSpan SessionLife = TimeSpan.FromDays(30);
	readonly string _path;
	readonly object _lock = new();
	readonly List<Account> _all;
	static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

	public Accounts(string dataDir)
	{
		_path = Path.Combine(dataDir, "accounts.json");
		_all = File.Exists(_path) ? JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(_path), Json) ?? new() : new();
	}

	public static string NormEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

	public static string CheckNew(string email, string password)
	{
		email = NormEmail(email);
		if (!email.Contains('@') || email.Length > 254) return "invalid email";
		if ((password ?? "").Length < 8) return "password must be at least 8 characters";
		return null;
	}

	/// a nick derived from `wanted` (letters, digits, _ - .; 3-20) that nobody uses yet
	public string FreeNick(string wanted)
	{
		var clean = new string((wanted ?? "").Where(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.').Take(20).ToArray());
		if (clean.Length < 3) clean = "Player";
		lock (_lock)
		{
			string n = clean;
			for (int i = 2; _all.Any(a => string.Equals(a.Nick, n, StringComparison.OrdinalIgnoreCase)); i++)
				n = clean[..Math.Min(clean.Length, 20 - i.ToString().Length)] + i;
			return n;
		}
	}

	public (Account account, string error) Register(string email, string password, string nick, long? originalUserId = null)
	{
		if (CheckNew(email, password) is { } bad) return (null, bad);
		email = NormEmail(email);
		lock (_lock)
		{
			if (_all.Any(a => a.Email == email)) return (null, "email already registered");
			if (originalUserId != null && _all.Any(a => a.OriginalUserId == originalUserId)) return (null, "that original account was already imported");
			var salt = RandomNumberGenerator.GetBytes(16);
			var a = new Account
			{
				Id = _all.Count == 0 ? FirstId : Math.Max(FirstId, _all.Max(x => x.Id) + 1), Email = email, Nick = FreeNick(nick ?? email.Split('@')[0]),
				Created = DateTime.UtcNow, OriginalUserId = originalUserId,
				PassSalt = Convert.ToBase64String(salt), PassHash = Convert.ToBase64String(Hash(password, salt)),
				AuthHash = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
			};
			_all.Add(a); Save();
			return (a, null);
		}
	}

	public bool IsRegistered(string email) { email = NormEmail(email); lock (_lock) return _all.Any(a => a.Email == email); }
	public bool OriginalImported(long originalUserId) { lock (_lock) return _all.Any(a => a.OriginalUserId == originalUserId); }

	/// mark an account as imported from an original one (import-later into a fresh account). Fails if it already imported.
	public bool SetOriginalUserId(long id, long originalUserId)
	{
		lock (_lock)
		{
			var a = _all.FirstOrDefault(x => x.Id == id);
			if (a == null || a.OriginalUserId != null) return false;
			a.OriginalUserId = originalUserId; Save();
			return true;
		}
	}

	/// the account for email + password, else null (same cost either way)
	public Account Verify(string email, string password)
	{
		email = NormEmail(email);
		Account a; lock (_lock) a = _all.FirstOrDefault(x => x.Email == email);
		if (a == null) { Hash(password ?? "", new byte[16]); return null; }
		return CryptographicOperations.FixedTimeEquals(Hash(password ?? "", Convert.FromBase64String(a.PassSalt)), Convert.FromBase64String(a.PassHash)) ? a : null;
	}

	/// /v1 login: a new session token
	public (Account account, string token)? Login(string email, string password)
	{
		var a = Verify(email, password);
		if (a == null) return null;
		string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
		lock (_lock)
		{
			foreach (var k in a.Sessions.Where(s => s.Value < DateTime.UtcNow).Select(s => s.Key).ToList()) a.Sessions.Remove(k);
			a.Sessions[Sha(token)] = DateTime.UtcNow + SessionLife;
			Save();
		}
		return (a, token);
	}

	/// the game's login (init): the typed password, or (hashed) the sessionHash the last login gave; answers a new
	/// sessionHash (rotated every login, like the original server)
	public (Account account, string sessionHash)? GameLogin(string email, string secret, bool hashed)
	{
		Account a;
		if (hashed)
		{
			lock (_lock) a = _all.FirstOrDefault(x => x.Email == NormEmail(email));
			if (a?.GameSessionHash == null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a.GameSessionHash), Encoding.ASCII.GetBytes(Sha(secret ?? "")))) return null;
		}
		else a = Verify(email, secret);
		if (a == null) return null;
		string session = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
		lock (_lock) { a.GameSessionHash = Sha(session); Save(); }
		return (a, session);
	}

	public Account BySession(string token)
	{
		if (string.IsNullOrEmpty(token)) return null;
		string key = Sha(token);
		lock (_lock) return _all.FirstOrDefault(a => a.Sessions.TryGetValue(key, out var exp) && exp > DateTime.UtcNow);
	}

	public void Logout(string token)
	{
		string key = Sha(token ?? "");
		lock (_lock) foreach (var a in _all) if (a.Sessions.Remove(key)) { Save(); return; }
	}

	public Account ById(long id) { lock (_lock) return _all.FirstOrDefault(a => a.Id == id); }
	public Account ByEmail(string email) { email = NormEmail(email); lock (_lock) return _all.FirstOrDefault(a => a.Email == email); }

	static byte[] Hash(string password, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
	static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

	void Save() => Store.WriteAtomic(_path, JsonSerializer.Serialize(_all, Json));
}

static class Store
{
	/// write to a temp file, then rename: a crash never leaves a half-written file
	public static void WriteAtomic(string path, string text)
	{
		string tmp = path + ".tmp";
		File.WriteAllText(tmp, text);
		File.Move(tmp, path, overwrite: true);
	}
}
