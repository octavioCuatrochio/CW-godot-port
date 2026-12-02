using System;
using System.Collections.Generic;

/// Spanish (ELanguage.ES): English text the game draws without going through Language (literals in the GUI code, the
/// port's own screens) shown in Spanish. res://data/lang/es/ui.json maps the exact English text to the Spanish one;
/// UiText.SetText and UiDraw's buttons pass every drawn string through Ui(). Exact matches only (after trimming), so
/// player names and chat lines are never touched unless they equal a known UI phrase.
internal static class SpanishText
{
	static Dictionary<string, string> s_Map;
	static bool s_Tried;

	static bool s_Es;
	static Godot.Translation s_Godot;

	/// Spanish selected (set by ApplyLocale: the language setter, and the launcher from the saved preference)
	internal static bool Active => s_Es;

	/// Russian selected: the game is Russian through RUSLang; only the port's launcher needs a table
	/// (res://data/lang/ru/launcher.json, made by _tools/lang_ru/launcher_ru.py), used by L/F and Godot's auto-translation
	static bool s_Ru;
	static Dictionary<string, string> s_RuMap;
	static Godot.Translation s_GodotRu;

	/// switch the Spanish lookups and Godot's own translation (auto-translated Control texts: the launcher) on or off
	internal static void ApplyLocale(ELanguage lang)
	{
		s_Es = lang == ELanguage.ES;
		s_Ru = lang == ELanguage.RU;
		if (s_Es && s_Godot == null && Map != null)
		{
			s_Godot = new Godot.Translation { Locale = "es" };
			foreach (var kv in Map) s_Godot.AddMessage(kv.Key, kv.Value);
			Godot.TranslationServer.AddTranslation(s_Godot);
		}
		if (s_Ru && s_GodotRu == null)
		{
			s_RuMap = LoadMap("res://data/lang/ru/launcher.json") ?? new Dictionary<string, string>();
			s_GodotRu = new Godot.Translation { Locale = "ru" };
			foreach (var kv in s_RuMap) s_GodotRu.AddMessage(kv.Key, kv.Value);
			Godot.TranslationServer.AddTranslation(s_GodotRu);
		}
		Godot.TranslationServer.SetLocale(s_Es ? "es" : s_Ru ? "ru" : "en");
	}

	/// a text the code builds once: Spanish / Russian (launcher) if selected and known, else the English one
	internal static string L(string english)
	{
		if (s_Es) return Lookup(english) ?? english;
		if (s_Ru && english != null && s_RuMap != null && s_RuMap.TryGetValue(english, out var ru)) return ru;
		return english;
	}

	/// string.Format of a phrase with placeholders ({0}, {1}…), the format itself translated
	internal static string F(string englishFormat, params object[] args) => string.Format(L(englishFormat), args);

	/// the text to draw: its Spanish version if Spanish is selected and the text is a known phrase
	internal static string Ui(string text)
	{
		if (string.IsNullOrEmpty(text) || !Active) return text;
		var map = Map;
		if (map == null) return text;
		if (map.TryGetValue(text, out var es)) return es;
		// same phrase with surrounding spaces (layout padding in the original GUI code)
		string t = text.Trim();
		if (t.Length != text.Length && t.Length > 0 && map.TryGetValue(t, out es)) return text.Replace(t, es);
		return text;
	}

	/// Spanish: CDN pictures with Russian text baked in (the loading screen's map picture img/levelsplash/<map>.jpg, the Help
	/// screen's screenshots img/help/help_*.png) come from res://data/lang/es/<folder>/ when a translated one is bundled
	static readonly string[] s_AssetFolders = { "levelsplash", "help" };
	internal static bool TryAsset(string url, out byte[] bytes)
	{
		bytes = null;
		if (!s_Es || url == null) return false;
		foreach (var folder in s_AssetFolders)
		{
			string key = "img/" + folder + "/";
			int i = url.IndexOf(key, StringComparison.Ordinal);
			if (i < 0) continue;
			string file = url.Substring(i + key.Length);
			int q = file.IndexOfAny(new[] { '?', '#' });
			if (q >= 0) file = file.Substring(0, q);
			string path = "res://data/lang/es/" + folder + "/" + file;
			if (file.Contains('/') || !Godot.FileAccess.FileExists(path)) return false;
			bytes = Godot.FileAccess.GetFileAsBytes(path);
			return bytes != null && bytes.Length > 0;
		}
		return false;
	}

	/// Spanish: a game texture with Russian text baked in, replaced by the bundled res://data/lang/es/textures/<file>
	/// (made by _tools/lang_es/*_es.py); null when not Spanish or not bundled (the caller keeps the original)
	internal static CW.Port.Texture2D Texture(string file)
	{
		if (!s_Es) return null;
		string path = "res://data/lang/es/textures/" + file;
		if (!Godot.FileAccess.FileExists(path)) return null;
		var t = new CW.Port.Texture2D(2, 2);
		return t.LoadImage(Godot.FileAccess.GetFileAsBytes(path)) ? t : null;
	}

	/// Spanish: a bank history comment as the game server writes it (English, fixed formats: "Progress bonus (2) level",
	/// "CHARACTER CAMO: GSTORM", "WEAPON BUY ({kac_pdw_ShortName})", "CLAN DONATION (GP)"); unknown ones unchanged
	internal static string BankComment(string c)
	{
		if (!s_Es || string.IsNullOrEmpty(c)) return c;
		var m = System.Text.RegularExpressions.Regex.Match(c, @"^Progress bonus \((\d+)\) level$");
		if (m.Success) return "Bonus de progreso (nivel " + m.Groups[1].Value + ")";
		if (c.StartsWith("CHARACTER CAMO: ", StringComparison.Ordinal)) return "CAMUFLAJE DE PERSONAJE: " + c.Substring(16);
		m = System.Text.RegularExpressions.Regex.Match(c, @"^WEAPON BUY \((.*)\)$");
		if (m.Success)
		{
			// the server left its placeholder in ({kac_pdw_ShortName}): the weapon's code name, readable
			string w = System.Text.RegularExpressions.Regex.Replace(m.Groups[1].Value, @"^\{(.*?)(_ShortName)?\}$", "$1").Replace('_', ' ').ToUpperInvariant();
			return "COMPRA DE ARMA (" + w + ")";
		}
		if (c == "CLAN DONATION (CREDITS)") return "DONACIÓN AL CLAN (CR)";
		if (c == "CLAN DONATION (GP)") return "DONACIÓN AL CLAN (GP)";
		return c;
	}

	/// the phrase in Spanish if known, else null (for screens that build their text once)
	internal static string Lookup(string english) => Map != null && english != null && Map.TryGetValue(english, out var es) ? es : null;

	static Dictionary<string, string> Map
	{
		get
		{
			if (s_Map != null || s_Tried) return s_Map;
			s_Tried = true;
			return s_Map = LoadMap("res://data/lang/es/ui.json");
		}
	}

	/// an English -> translated phrase table (JSON object); null if missing or unreadable
	static Dictionary<string, string> LoadMap(string path)
	{
		try
		{
			string json = Godot.FileAccess.GetFileAsString(path);
			if (string.IsNullOrEmpty(json)) { CW.Port.Log.Warning("[lang] missing " + path); return null; }
			var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);
			return new Dictionary<string, string>(d, StringComparer.Ordinal);
		}
		catch (Exception e) { CW.Port.Log.Warning("[lang] " + path + ": " + e.Message); return null; }
	}
}
