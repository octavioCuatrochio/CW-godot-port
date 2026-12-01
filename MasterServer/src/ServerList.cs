using System.Text.Json.Nodes;

namespace CWMaster;

/// the match servers players can join, in memory: a server registers and then re-registers (heartbeat) every few seconds
/// while it runs; one that stops for longer than ServerTtlSeconds drops off. Key = ip:port, ip as seen by the master.
sealed class ServerList(Config config)
{
	sealed record Entry(string Ip, int Port, bool Official, JsonObject Info, DateTime Seen);

	readonly object _lock = new();
	readonly Dictionary<string, Entry> _byKey = new();

	/// fields a match server may set; anything else in the body is ignored
	static readonly string[] Fields = { "name", "map", "mode", "players", "maxPlayers", "passworded", "minLevel", "maxLevel", "hardcore", "region", "version" };

	public (JsonObject? entry, string? error) Register(string ip, JsonObject body, bool official)
	{
		string proto = body["proto"]?.ToString() ?? "";
		if (!config.Protocols.Contains(proto)) return (null, $"unsupported proto '{proto}' (this master lists: {string.Join(", ", config.Protocols)})");
		if (body["port"] is not JsonValue pv || !pv.TryGetValue(out int port) || port is < 1 or > 65535) return (null, "port missing or invalid");
		if (!official && !config.AllowCommunityServers) return (null, "community servers are not accepted here");
		var info = new JsonObject { ["proto"] = proto };
		foreach (var f in Fields) if (body[f] is { } v) info[f] = v.DeepClone();
		string key = ip + ":" + port;
		lock (_lock)
		{
			Expire();
			if (!official && !_byKey.ContainsKey(key) && _byKey.Values.Count(e => e.Ip == ip) >= config.MaxServersPerIp) return (null, "too many servers from this address");
			_byKey[key] = new Entry(ip, port, official, info, DateTime.UtcNow);
		}
		return (Public(new Entry(ip, port, official, info, DateTime.UtcNow)), null);
	}

	public bool Unregister(string ip, int port) { lock (_lock) return _byKey.Remove(ip + ":" + port); }

	public JsonArray List(string? proto)
	{
		lock (_lock)
		{
			Expire();
			return new JsonArray(_byKey.Values.Where(e => proto == null || e.Info["proto"]?.ToString() == proto)
				.OrderByDescending(e => e.Official).ThenBy(e => e.Info["name"]?.ToString())
				.Select(e => (JsonNode)Public(e)).ToArray());
		}
	}

	/// is ip:port a listed official server (the source of a match result)
	public bool IsOfficial(string ip, int port) { lock (_lock) return _byKey.TryGetValue(ip + ":" + port, out var e) && e.Official; }

	void Expire()
	{
		var cutoff = DateTime.UtcNow.AddSeconds(-config.ServerTtlSeconds);
		foreach (var k in _byKey.Where(kv => kv.Value.Seen < cutoff).Select(kv => kv.Key).ToList()) _byKey.Remove(k);
	}

	static JsonObject Public(Entry e)
	{
		var o = (JsonObject)e.Info.DeepClone();
		o["ip"] = e.Ip; o["port"] = e.Port; o["official"] = e.Official;
		return o;
	}
}
