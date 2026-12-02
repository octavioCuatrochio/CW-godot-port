using System;
using System.Collections.Generic;
using JsonFx.Json;

/// Spanish (ELanguage.ES, a port addition): the game tables the server sends in Russian and English (weapons,
/// achievements, skills, clan skills, hints, contracts, boxes), translated and bundled with the game in
/// res://data/lang/es/ (never downloaded). Each file is the English table (adm.php setting/get*En) with its texts in
/// Spanish; numbers, ids and prices are the same. Read once, on first use; null if a file is missing (Globals then
/// falls back to the English table).
internal static class SpanishTables
{
	const string Dir = "res://data/lang/es/";

	static Dictionary<string, object>[] s_Weapons, s_Achievements, s_Skills, s_Clanskills, s_Boxes;
	static Dictionary<string, object> s_Tasks;
	static string[] s_Hints;
	static readonly HashSet<string> s_Tried = new();

	internal static Dictionary<string, object>[] Weapons => Load(ref s_Weapons, "WeaponsEs.json", "weapons");
	internal static Dictionary<string, object>[] Achievements => Load(ref s_Achievements, "AchievementsEs.json", "achievements");
	internal static Dictionary<string, object>[] Skills => Load(ref s_Skills, "SkillsEs.json", "skills");
	internal static Dictionary<string, object>[] Clanskills => Load(ref s_Clanskills, "ClanSkillsEs.json", "clan_skills");
	internal static Dictionary<string, object>[] Boxes => Load(ref s_Boxes, "BoxesEs.json", "packages");
	internal static Dictionary<string, object> Tasks => Load(ref s_Tasks, "TaskEs.json", "tasks");
	internal static string[] Hints => Load(ref s_Hints, "HintsEs.json", "hints");

	static Dictionary<string, object> s_Mods;

	/// Spanish names of a weapon mod or character camo (ModsEs.json, by mod id; made by _tools/lang_es/mods_es.py):
	/// the server sends them in Russian or English to every language. Fields not in the table stay as sent.
	internal static void Mod(int id, ref string fullName, ref string shortName, ref string description)
	{
		if (!SpanishText.Active || Load(ref s_Mods, "ModsEs.json", "mods") == null) return;
		if (!s_Mods.TryGetValue(id.ToString(), out var o) || o is not Dictionary<string, object> e) return;
		if (e.TryGetValue("name", out var n) && n is string ns) fullName = ns;
		if (e.TryGetValue("short", out var sh) && sh is string ss) shortName = ss;
		if (e.TryGetValue("desc", out var d) && d is string ds) description = ds;
	}

	/// the default camo's built-in name
	internal static string DefaultCamo(string english) =>
		SpanishText.Active && Load(ref s_Mods, "ModsEs.json", "mods") != null && s_Mods.TryGetValue("default", out var o)
			&& o is Dictionary<string, object> e && e.TryGetValue("name", out var n) && n is string s ? s : english;

	static T Load<T>(ref T field, string file, string key) where T : class
	{
		if (field != null || !s_Tried.Add(file)) return field;
		try
		{
			string json = Godot.FileAccess.GetFileAsString(Dir + file);
			if (string.IsNullOrEmpty(json)) { CW.Port.Log.Warning("[lang] missing " + Dir + file); return null; }
			var root = (Dictionary<string, object>)JsonReader.Deserialize(json);
			field = (T)(key == null ? root : root[key]);
		}
		catch (Exception e) { CW.Port.Log.Warning("[lang] " + Dir + file + ": " + e.Message); }
		return field;
	}
}
