using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

namespace CWServer;

/// The local account, stored in the game's own `?action=load` response format (same store and merge as the port's
/// LocalDataServer). Seeded from the port's data/server/profile_local.json, else the last recorded `load`.
/// `save` (client, WPAK:false = data + class) and `idsave` (match server, WPAK:true = data + stats + class) are merged
/// into it per top-level key.
sealed class Profile(string file, string seed, Archive archive)
{
	readonly object _lock = new();
	JsonObject _p;

	JsonObject Get()
	{
		if (_p != null) return _p;
		if (File.Exists(file)) return _p = JsonNode.Parse(File.ReadAllText(file)).AsObject();
		if (File.Exists(seed)) { Log.Line("profile seeded from " + seed); return _p = JsonNode.Parse(File.ReadAllText(seed)).AsObject(); }
		var rec = archive.Entries.LastOrDefault(e => e.Query.TryGetValue("action", out var a) && a == "load" && e.Status == 200);
		if (rec == null) return null;
		Log.Line("profile seeded from the recorded load");
		return _p = JsonNode.Parse(Encoding.UTF8.GetString(rec.Data)).AsObject();
	}

	/// contractsTimer hours (Globals; the client reloads the profile when timer_end has passed: ContractsState.DeltaTime)
	public int ContractsHours = 24;

	public string Load(bool moder)
	{
		lock (_lock)
		{
			var p = Get();
			if (p == null) return null;
			// contracts period: the live server started a new one on load once timer_end passed (which contracts it then
			// gave is not recorded: indexes stay, the counters start again)
			if (p["data"]?["contracts"] is JsonObject ct && ContractsHours > 0)
			{
				long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), end = (long)GameData.Num(ct["timer_end"]);
				if (end <= now)
				{
					while (end <= now) end += ContractsHours * 3600L;
					ct["timer_end"] = end; ct["easy_counter"] = 0; ct["normal_counter"] = 0; ct["hard_counter"] = 0;
					Directory.CreateDirectory(Path.GetDirectoryName(file));
					File.WriteAllText(file, p.ToJsonString());
				}
			}
			if (!moder) return p.ToJsonString();
			// --moder (reference captures only): permission 2 so the original's console `leakstart` lets its own host in
			var c = p.DeepClone().AsObject();
			(c["data"] ??= new JsonObject())["permission"] = 2;
			return c.ToJsonString();
		}
	}

	/// runs a rule on the stored profile (root object: data/stats/class...) and persists it when the rule changed it
	public T Mutate<T>(Func<JsonObject, (T reply, bool changed)> rule)
	{
		lock (_lock)
		{
			var p = Get();
			if (p == null) return default;
			var (reply, changed) = rule(p);
			if (changed)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(file));
				File.WriteAllText(file, p.ToJsonString());
			}
			return reply;
		}
	}

	public bool Save(byte[] body, string action)
	{
		lock (_lock)
		{
			var p = Get();
			if (p == null) return false;
			string json = Decode(body);
			var saved = JsonNode.Parse(json).AsObject();
			// deep merge: the save omits fields the load format has (weapon "id", daily bonus "result", ...), keep those
			foreach (var key in new[] { "data", "stats", "class" })
				if (saved[key] is JsonNode v) p[key] = Merge(p[key], v);
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			File.WriteAllText(file, p.ToJsonString());
			Log.Line($"{action}: profile saved ({json.Length} bytes)");
			return true;
		}
	}

	/// body = zlib stream (ComponentAce SimpleZlib, as HtmlLayer sends saves), else plain text, optionally `json=<urlencoded>`
	public static string Decode(byte[] body)
	{
		string json = "";
		if (body.Length > 1)
			try
			{
				using var z = new ZLibStream(new MemoryStream(body), CompressionMode.Decompress);
				using var r = new StreamReader(z, Encoding.UTF8);
				json = r.ReadToEnd();
			}
			catch (InvalidDataException) { json = ""; }
		if (string.IsNullOrEmpty(json)) json = Encoding.UTF8.GetString(body);
		if (json.StartsWith("json=")) json = Uri.UnescapeDataString(json[5..]);
		return json;
	}

	/// objects: key by key (fields absent from the save are kept); equal-length arrays: element-wise; else the saved value
	static JsonNode Merge(JsonNode old, JsonNode saved)
	{
		if (old is JsonObject oo && saved is JsonObject so)
		{
			var r = oo.DeepClone().AsObject();
			foreach (var kv in so.ToList()) r[kv.Key] = kv.Value == null ? null : Merge(r[kv.Key], kv.Value);
			return r;
		}
		if (old is JsonArray oa && saved is JsonArray sa && oa.Count == sa.Count)
		{
			var r = new JsonArray();
			for (int i = 0; i < sa.Count; i++) r.Add(sa[i] == null ? null : Merge(oa[i], sa[i]));
			return r;
		}
		return saved.DeepClone();
	}
}
