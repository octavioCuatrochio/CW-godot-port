using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CWMaster;

/// data/accounts.json: one account per email. Passwords as PBKDF2-SHA256 (salted); session tokens are random and only
/// their SHA-256 is stored, so the file never holds anything a client could log in with.
sealed class Accounts
{
	public sealed class Account
	{
		public long Id { get; set; }
		public string Email { get; set; } = "";
		public string Nick { get; set; } = "";
		public string PassSalt { get; set; } = "";
		public string PassHash { get; set; } = "";
		public Dictionary<string, DateTime> Sessions { get; set; } = new();   // sha256(token) -> expiry (UTC)
		public DateTime Created { get; set; }
	}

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

	public (Account? account, string? error) Register(string email, string password, string nick)
	{
		email = email.Trim().ToLowerInvariant(); nick = nick.Trim();
		if (!email.Contains('@') || email.Length > 254) return (null, "invalid email");
		if (password.Length < 8) return (null, "password must be at least 8 characters");
		if (nick.Length is < 3 or > 20 || !nick.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.')) return (null, "nick: 3-20 letters, digits, _ - .");
		lock (_lock)
		{
			if (_all.Any(a => a.Email == email)) return (null, "email already registered");
			if (_all.Any(a => string.Equals(a.Nick, nick, StringComparison.OrdinalIgnoreCase))) return (null, "nick taken");
			var salt = RandomNumberGenerator.GetBytes(16);
			var a = new Account
			{
				Id = _all.Count == 0 ? 1 : _all.Max(x => x.Id) + 1, Email = email, Nick = nick, Created = DateTime.UtcNow,
				PassSalt = Convert.ToBase64String(salt), PassHash = Convert.ToBase64String(Hash(password, salt)),
			};
			_all.Add(a); Save();
			return (a, null);
		}
	}

	/// a new session token for a correct email + password, else null
	public (Account account, string token)? Login(string email, string password)
	{
		email = email.Trim().ToLowerInvariant();
		lock (_lock)
		{
			var a = _all.FirstOrDefault(x => x.Email == email);
			if (a == null) { Hash(password, new byte[16]); return null; }   // same cost either way
			if (!CryptographicOperations.FixedTimeEquals(Hash(password, Convert.FromBase64String(a.PassSalt)), Convert.FromBase64String(a.PassHash))) return null;
			string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
			foreach (var k in a.Sessions.Where(s => s.Value < DateTime.UtcNow).Select(s => s.Key).ToList()) a.Sessions.Remove(k);
			a.Sessions[TokenKey(token)] = DateTime.UtcNow + SessionLife;
			Save();
			return (a, token);
		}
	}

	public Account? BySession(string? token)
	{
		if (string.IsNullOrEmpty(token)) return null;
		string key = TokenKey(token);
		lock (_lock) return _all.FirstOrDefault(a => a.Sessions.TryGetValue(key, out var exp) && exp > DateTime.UtcNow);
	}

	public void Logout(string token)
	{
		lock (_lock) foreach (var a in _all) if (a.Sessions.Remove(TokenKey(token))) { Save(); return; }
	}

	public Account? ById(long id) { lock (_lock) return _all.FirstOrDefault(a => a.Id == id); }

	static byte[] Hash(string password, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
	static string TokenKey(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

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
