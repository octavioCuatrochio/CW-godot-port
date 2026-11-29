using CW.Port;
using CW.UI;
namespace CW.Port
{
	/// Unity's PlayerPrefs on a Godot ConfigFile (user://playerprefs.cfg, section "p"); the game calls it directly (phase 5.2).
	/// Values written stay in memory until Save(), like Unity's standalone player (which also saves on quit).
	public static class Prefs
	{
		const string Path = "user://playerprefs.cfg";
		static Godot.ConfigFile s_Cfg;
		static Godot.ConfigFile Cfg { get { if (s_Cfg == null) { s_Cfg = new Godot.ConfigFile(); s_Cfg.Load(Path); } return s_Cfg; } }
		public static void SetInt(string key, int value) => Cfg.SetValue("p", key, value);
		public static int GetInt(string key, int defaultValue = 0) => Cfg.HasSectionKey("p", key) ? (int)Cfg.GetValue("p", key) : defaultValue;
		public static void SetFloat(string key, float value) => Cfg.SetValue("p", key, value);
		public static float GetFloat(string key, float defaultValue = 0f) => Cfg.HasSectionKey("p", key) ? (float)Cfg.GetValue("p", key) : defaultValue;
		public static void SetString(string key, string value) => Cfg.SetValue("p", key, value);
		public static string GetString(string key, string defaultValue = "") => Cfg.HasSectionKey("p", key) ? (string)Cfg.GetValue("p", key) : defaultValue;
		public static bool HasKey(string key) => Cfg.HasSectionKey("p", key);
		public static void DeleteKey(string key) { if (HasKey(key)) Cfg.EraseSectionKey("p", key); }
		public static void DeleteAll() { s_Cfg = new Godot.ConfigFile(); }
		public static void Save() => Cfg.Save(Path);
	}
}
