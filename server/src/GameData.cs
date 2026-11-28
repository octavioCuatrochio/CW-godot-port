using System.Text;
using System.Text.Json.Nodes;

namespace CWServer;

/// The game's own tables, as the live server sent them (latest recorded `adm.php?q=setting/get*` answer).
/// The client reads the same tables into Globals / WeaponInfo / SkillInfo / Packages, so prices here are the prices the
/// client shows and checks.
sealed class GameData(Archive archive)
{
	readonly Dictionary<string, JsonNode> _cache = new();

	JsonNode Setting(string name)
	{
		lock (_cache)
		{
			if (_cache.TryGetValue(name, out var n)) return n;
			var e = archive.Entries.LastOrDefault(x => x.Status == 200 && x.Path.EndsWith("adm.php")
				&& x.Query.TryGetValue("q", out var q) && Uri.UnescapeDataString(q) == "setting/" + name);
			n = e == null ? null : JsonNode.Parse(Encoding.UTF8.GetString(e.Data));
			if (n == null) Log.Line("no recorded setting/" + name);
			return _cache[name] = n;
		}
	}

	/// latest recorded adm.php answer for q (copy)
	public JsonObject Recorded(string q)
	{
		var e = archive.Entries.LastOrDefault(x => x.Status == 200 && x.Path.EndsWith("adm.php") && x.Query.TryGetValue("q", out var v) && Uri.UnescapeDataString(v) == q);
		return e == null ? null : JsonNode.Parse(Encoding.UTF8.GetString(e.Data)) as JsonObject;
	}

	public JsonObject Globals => Setting("getGlobals")?.AsObject();
	public JsonArray Weapons => Setting("getWeaponsEn")?["weapons"]?.AsArray();
	public JsonArray Skills => Setting("getSkillsEn")?["skills"]?.AsArray();
	public JsonArray Boxes => Setting("getBoxesEn")?["packages"]?.AsArray();
	public JsonArray ClanSkills => Setting("getClanSkillsEn")?["clan_skills"]?.AsArray();
	public JsonObject Tasks => Setting("getTaskEn")?.AsObject();
	public JsonObject Roulette => Setting("getRoulette")?.AsObject();

	/// Globals field as the client reads it: JSON value if the server sent one, else the client's default (Globals.cs)
	public int G(string key, int clientDefault) => Globals?[key] is JsonValue v ? (int)Num(v) : clientDefault;
	public double Gf(string key, double clientDefault) => Globals?[key] is JsonValue v ? Num(v) : clientDefault;
	public int GArr(string key, int i) => Globals?[key] is JsonArray a && i >= 0 && i < a.Count ? (int)Num(a[i]) : -1;

	public int SkillIndex(string type) => Skills?.Select((s, i) => (s, i)).FirstOrDefault(x => (string)x.s["type"] == type).i ?? -1;

	/// recorded rating tables (getrating ... / getSeasonRating): user_id -> repa, for vote's new_repa
	public int? RecordedRepa(string userId)
	{
		foreach (var e in Enumerable.Reverse(archive.Entries))
		{
			if (e.Status != 200 || !e.Query.TryGetValue("action", out var a) || !a.StartsWith("get", StringComparison.OrdinalIgnoreCase) || !a.Contains("ating")) continue;
			JsonNode j; try { j = JsonNode.Parse(Encoding.UTF8.GetString(e.Data)); } catch { continue; }
			if (j?["data"] is not JsonArray rows) continue;
			foreach (var r in rows)
				if (r?["user_id"]?.ToString() == userId && r["repa"] is JsonValue rv) return (int)Num(rv);
		}
		return null;
	}

	public static double Num(JsonNode n)
	{
		if (n is not JsonValue v) return 0;
		string t = v.ToJsonString().Trim('"');
		if (t == "true") return 1;
		return double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 0;
	}
}
