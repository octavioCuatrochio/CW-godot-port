using System.Text.Json;

namespace CWMaster;

/// data/config.json (created with defaults on first run)
sealed class Config
{
	/// protocols this master lists (a match server registering another one is refused)
	public string[] Protocols { get; set; } = { "cw-enet/1" };
	/// match servers must re-register (heartbeat) within this many seconds or they drop off the list
	public int ServerTtlSeconds { get; set; } = 60;
	/// keys of official match servers (sent as X-Server-Key): listed as official, and the only ones allowed to write
	/// player profiles (match results). Generate with `openssl rand -hex 32`.
	public string[] OfficialServerKeys { get; set; } = Array.Empty<string>();
	/// let anyone list a community server (unofficial, cannot write profiles)
	public bool AllowCommunityServers { get; set; } = true;
	/// at most this many listed servers per IP (community servers)
	public int MaxServersPerIp { get; set; } = 8;

	public static Config Load(string dataDir)
	{
		string path = Path.Combine(dataDir, "config.json");
		var opts = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
		if (!File.Exists(path)) { var d = new Config(); File.WriteAllText(path, JsonSerializer.Serialize(d, opts)); return d; }
		return JsonSerializer.Deserialize<Config>(File.ReadAllText(path), opts) ?? new Config();
	}

	public bool IsOfficialKey(string? key) =>
		!string.IsNullOrEmpty(key) && OfficialServerKeys.Any(k => System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
			System.Text.Encoding.UTF8.GetBytes(k), System.Text.Encoding.UTF8.GetBytes(key)));
}
