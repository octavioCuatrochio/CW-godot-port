using System.Text.Json;
using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.UI
{
	/// Unity's built-in game UiSkin ("GameSkin"): what UiState.skin is while the game has set none (the OnGUI
	/// MonoBehaviours: Main's fps label, the admin debug tools). Values read from the original client's
	/// `unity default resources` by `_tools/extract_builtin_gameskin.py` (data/unity/builtin_gameskin.json).
	/// Style backgrounds: the built-in textures the styles point to (data/unity/builtin_gameskin/<pathID>.png, same tool).
	public static class BuiltinSkin
	{
		const string Path = "res://data/unity/builtin_gameskin.json";

		public static UiSkin Load()
		{
			var skin = new UiSkin();
			if (!G.FileAccess.FileExists(Path)) { G.GD.PushError($"[ui] {Path} missing: run _tools/extract_builtin_gameskin.py"); return skin; }
			using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString(Path));
			foreach (var p in typeof(UiSkin).GetProperties())
				if (p.PropertyType == typeof(UiStyle) && p.CanWrite && doc.RootElement.TryGetProperty(p.Name, out var js))
					p.SetValue(skin, Style(js));
			return skin;
		}

		static UiStyle Style(JsonElement j)
		{
			var s = new UiStyle { name = j.GetProperty("name").GetString() };
			s.normal = State(j, "normal"); s.hover = State(j, "hover"); s.active = State(j, "active"); s.focused = State(j, "focused");
			s.onNormal = State(j, "onNormal"); s.onHover = State(j, "onHover"); s.onActive = State(j, "onActive"); s.onFocused = State(j, "onFocused");
			s.border = Offset(j, "border"); s.margin = Offset(j, "margin"); s.padding = Offset(j, "padding"); s.overflow = Offset(j, "overflow");
			s.fontSize = j.GetProperty("fontSize").GetInt32();
			s.fontStyle = (FontStyle)j.GetProperty("fontStyle").GetInt32();
			s.alignment = (TextAnchor)j.GetProperty("alignment").GetInt32();
			s.wordWrap = j.GetProperty("wordWrap").GetBoolean();
			s.richText = j.GetProperty("richText").GetBoolean();
			s.clipping = (TextClipping)j.GetProperty("clipping").GetInt32();
			s.imagePosition = (ImagePosition)j.GetProperty("imagePosition").GetInt32();
			var co = j.GetProperty("contentOffset");
			s.contentOffset = new Vector2(co[0].GetSingle(), co[1].GetSingle());
			s.fixedWidth = j.GetProperty("fixedWidth").GetSingle();
			s.fixedHeight = j.GetProperty("fixedHeight").GetSingle();
			s.stretchWidth = j.GetProperty("stretchWidth").GetBoolean();
			s.stretchHeight = j.GetProperty("stretchHeight").GetBoolean();
			return s;
		}

		static UiStyleState State(JsonElement j, string name)
		{
			var st = j.GetProperty(name);
			var c = st.GetProperty("textColor");
			var bg = st.GetProperty("background");
			return new UiStyleState { textColor = new Color(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle()),
				background = bg.ValueKind == JsonValueKind.Number ? Background(bg.GetInt32()) : null };
		}

		static readonly System.Collections.Generic.Dictionary<int, Texture2D> s_Textures = new();
		static Texture2D Background(int pathId)
		{
			if (s_Textures.TryGetValue(pathId, out var t)) return t;
			string path = $"res://data/unity/builtin_gameskin/{pathId}.png";
			t = null;
			if (G.FileAccess.FileExists(path))
			{
				t = new Texture2D(2, 2);
				if (!t.LoadImage(G.FileAccess.GetFileAsBytes(path))) t = null;
			}
			else G.GD.PushError($"[ui] {path} missing: run _tools/extract_builtin_gameskin.py");
			return s_Textures[pathId] = t;
		}

		static RectOffset Offset(JsonElement j, string name)
		{
			var a = j.GetProperty(name);
			return new RectOffset(a[0].GetInt32(), a[1].GetInt32(), a[2].GetInt32(), a[3].GetInt32());
		}
	}
}
