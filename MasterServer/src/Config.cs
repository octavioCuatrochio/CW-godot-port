using System.Text.Json;

namespace CWMaster;

/// data/config.json (created with defaults on first run)
sealed class Config
{
	/// protocols this master lists (a match server registering another one is refused)
	public string[] Protocols { get; set; } = { "cw-enet/1" };
	/// match servers must re-register (heartbeat) within this many seconds or they drop off the list
	public int ServerTtlSeconds { get; set; } = 60;
	/// keys of official match servers (X-Server-Key on /v1): listed as official, may write profiles. `openssl rand -hex 32`
	public string[] OfficialServerKeys { get; set; } = Array.Empty<string>();
	/// accounts (emails) official match servers log in with: through the game API they may load and save other players'
	/// profiles (idload/idsave). Everyone else can only touch their own.
	public string[] MatchServerAccounts { get; set; } = Array.Empty<string>();
	/// let anyone list a community server (unofficial, cannot write profiles)
	public bool AllowCommunityServers { get; set; } = true;
	public int MaxServersPerIp { get; set; } = 8;
	/// importing a profile from the original servers (/v1/auth/import): where, as which client version, how often per IP
	public string OriginalApi { get; set; } = "https://gw-01.contractwarsgame.com";
	public string OriginalVersion { get; set; } = "1.6797";
	public int ImportsPerIpPerHour { get; set; } = 5;

	public static Config Load(string dataDir)
	{
		string path = Path.Combine(dataDir, "config.json");
		var opts = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
		var c = File.Exists(path) ? JsonSerializer.Deserialize<Config>(File.ReadAllText(path), opts) ?? new Config() : new Config();
		File.WriteAllText(path, JsonSerializer.Serialize(c, opts));   // adds settings new in this version, keeps the rest
		return c;
	}

	public bool IsOfficialKey(string key) =>
		!string.IsNullOrEmpty(key) && OfficialServerKeys.Any(k => System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
			System.Text.Encoding.UTF8.GetBytes(k), System.Text.Encoding.UTF8.GetBytes(key)));

	public bool IsMatchServerAccount(string email) => MatchServerAccounts.Any(e => string.Equals(e, email, StringComparison.OrdinalIgnoreCase));
}
