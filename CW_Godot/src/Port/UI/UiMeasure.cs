using System.Text.RegularExpressions;
using G = Godot;

namespace CW.UI
{
	/// GUIStyle text measuring (CalcSize/CalcHeight/lineHeight): the font of the style (or GUI.skin's), its size (the
	/// style's fontSize, else the font's native size, else 16) and rich-text tags stripped. Moved from the IMGUI shim
	/// (UnityShim/GUIRoot.cs at tag shim-checkpoint) unchanged.
	public static class UiMeasure
	{
		static G.Font s_Default;
		static readonly Regex s_Tags = new(@"</?(b|i|color|size)(=[^>]*)?>", RegexOptions.IgnoreCase);

		public static G.Font GodotFont(UnityEngine.GUIStyle s)
		{
			var f = s?.font ?? UnityEngine.GUI.skin.font;
			if (f?.m_Godot != null) return f.m_Godot;
			return s_Default ??= G.ThemeDB.FallbackFont;
		}

		public static int FontSize(UnityEngine.GUIStyle s)
		{
			if (s != null && s.fontSize > 0) return s.fontSize;
			var f = s?.font ?? UnityEngine.GUI.skin.font; return f != null && f.m_NativeSize > 0 ? f.m_NativeSize : 16;
		}

		public static float LineHeight(UnityEngine.GUIStyle s) => GodotFont(s).GetHeight(FontSize(s));

		public static string Strip(UnityEngine.GUIStyle s, string t) => s != null && s.richText ? s_Tags.Replace(t, "") : t;

		public static UnityEngine.Vector2 MeasureText(UnityEngine.GUIStyle s, string text, float wrapWidth)
		{
			var f = GodotFont(s); int fs = FontSize(s); text = Strip(s, text ?? "");
			if (wrapWidth > 0 && s != null && s.wordWrap) { var v = f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, wrapWidth, fs, -1, G.TextServer.LineBreakFlag.WordBound | G.TextServer.LineBreakFlag.Mandatory); return new UnityEngine.Vector2(v.X, v.Y); }
			var sz = f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, -1, fs); return new UnityEngine.Vector2(sz.X, sz.Y);
		}
	}
}
