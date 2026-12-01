using System.Text.Json.Nodes;

namespace CWMaster;

/// data/profiles/<userId>.json: each player's profile (progress, inventory, loadouts...). Free-form JSON for now; the
/// format is the remaster's to define. Players read their own; only official match servers write (match results), so a
/// modified client cannot give itself progress.
sealed class Profiles
{
	readonly string _dir;
	readonly object _lock = new();

	public Profiles(string dataDir) { _dir = Path.Combine(dataDir, "profiles"); Directory.CreateDirectory(_dir); }

	string PathOf(long id) => Path.Combine(_dir, id + ".json");

	public JsonObject Get(long id, string nick)
	{
		lock (_lock)
		{
			var p = File.Exists(PathOf(id)) ? JsonNode.Parse(File.ReadAllText(PathOf(id))) as JsonObject : null;
			p ??= NewProfile(id, nick);
			return (JsonObject)p.DeepClone();
		}
	}

	/// merges the given top-level fields into the profile (match results: xp, stats, unlocks...); id/nick/version are kept
	public JsonObject Update(long id, string nick, JsonObject changes)
	{
		lock (_lock)
		{
			var p = Get(id, nick);
			foreach (var (k, v) in changes)
				if (k is not ("id" or "nick" or "version")) p[k] = v?.DeepClone();
			p["version"] = (long.TryParse(p["version"]?.ToString(), out long ver) ? ver : 0) + 1;   // int or long, whichever JSON gave
			p["updated"] = DateTime.UtcNow.ToString("O");
			Store.WriteAtomic(PathOf(id), p.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
			return (JsonObject)p.DeepClone();
		}
	}

	static JsonObject NewProfile(long id, string nick) => new()
	{
		["id"] = id, ["nick"] = nick, ["version"] = 0, ["level"] = 1, ["xp"] = 0, ["stats"] = new JsonObject(),
	};
}
