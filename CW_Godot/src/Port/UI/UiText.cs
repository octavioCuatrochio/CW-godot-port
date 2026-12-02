using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using G = Godot;

namespace CW.UI
{
	/// MainGUI.TextLabel / GetSettings on a Godot Label: the colour string picks colour and font ("#rrggbb" + optional
	/// font code at [8]: D = DNC57, T = Tahoma, M = Micra, A = the skin font). Colour = hex / 256 (as the game).
	/// The label's padding, wrap and line spacing come from ui/cw_theme.tres (GUIskin label: padding 0/0/3/3, wordWrap).
	public static class UiText
	{
		// MainGUI serialized fonts (ui_refs.py MainGUI): fontDNC57, fontMicra; fontTahoma is a Unity font asset without a
		// font file (the IMGUI path draws it with Godot's fallback font); skin font = GUIskin m_Font
		// (res://assets is not in git, UiAssets: DNC57 falls back to the launcher's copy, Micra to Godot's fallback font)
		static readonly G.Font s_DNC57 = UiAssets.Font("res://assets/fonts/DNC57_0.otf", "res://launcherAssets/fonts/DNC57_0.otf");
		static G.Font s_Micra = UiAssets.Font("res://assets/fonts/korataki_0.ttf");
		static readonly G.Font s_Skin = s_DNC57;
		/// Micra again once the launcher converted the data (UiAssets.Retry): at boot on a first start it isn't there yet
		internal static void Reload() { if (s_Micra == G.ThemeDB.FallbackFont) { s_Micra = UiAssets.Font("res://assets/fonts/korataki_0.ttf"); s_Settings.Clear(); } }
		public static G.Font DNC57 => s_DNC57;
		public static G.Font Micra => s_Micra;
		public static G.Font Tahoma => G.ThemeDB.FallbackFont;

		/// the Godot font the IMGUI path drew a Unity font with (null = the skin font; a font asset without a file = fallback)
		public static G.Font FontOf(CW.Port.Font f) => f == null ? s_Skin : f.m_Godot ?? G.ThemeDB.FallbackFont;

		struct Setting { public G.Font Font; public G.Color Color; }
		static readonly Dictionary<string, Setting> s_Settings = new();

		static Setting Settings(string textColor)
		{
			if (s_Settings.TryGetValue(textColor, out var v)) return v;
			v.Font = s_DNC57;
			if (textColor.Length > 7)
				switch (textColor[8])
				{
					case 'D': v.Font = s_DNC57; break;
					case 'T': v.Font = Tahoma; break;
					case 'M': v.Font = s_Micra; break;
					case 'A': v.Font = s_Skin; break;
				}
			float r = Convert.ToInt32(textColor.Substring(1, 2), 16), g = Convert.ToInt32(textColor.Substring(3, 2), 16), b = Convert.ToInt32(textColor.Substring(5, 2), 16);
			v.Color = new G.Color(r / 256f, g / 256f, b / 256f);
			s_Settings[textColor] = v;
			return v;
		}

		/// the colour GetSettings gives a colour string (hex / 256)
		public static G.Color SettingsColor(string textColor) => Settings(textColor == null || textColor.Length < 7 ? "#FFFFFF" : textColor).Color;

		/// TextLabel(rect, content, textSize, textColor, alignment, wordWrap) drawn under UiState.color = tint
		public static void Set(G.Label l, string text, int textSize, string textColor, G.Color tint)
		{
			if (textColor == null || textColor.Length < 7) textColor = "#FFFFFF";
			var s = Settings(textColor);
			SetText(l, text);
			Style(l, s.Font, textSize, new G.Color(s.Color.R * tint.R, s.Color.G * tint.G, s.Color.B * tint.B, tint.A));
		}

		/// MainGUI.TextField (not editable): optional "[#rrggbb]" prefix overrides the colour; invalid hex = black;
		/// wrap/clipping are whatever skin.label holds (TextLabel leaves wordWrap = its argument, default true)
		public static void Field(G.Label l, string text, int textSize, string textColor, G.Color tint)
		{
			if (text.Length > 2 && text[0] == '[' && text[1] == '#' && text.Length > 9) { textColor = text.Substring(1, 7); text = text.Remove(0, 9); }
			textColor = textColor.Trim();
			if (textColor.Length < 7) textColor = "#FFFFFF";
			var font = s_DNC57;
			if (textColor.Length > 7)
				switch (textColor[8]) { case 'D': font = s_DNC57; break; case 'T': font = Tahoma; break; case 'M': font = s_Micra; break; case 'A': font = s_Skin; break; }
			float r = 0, g = 0, b = 0;
			if (System.Text.RegularExpressions.Regex.IsMatch(textColor.Substring(1, 6), "^[0-9,A-F,a-f]+$"))
			{ r = Convert.ToInt32(textColor.Substring(1, 2), 16); g = Convert.ToInt32(textColor.Substring(3, 2), 16); b = Convert.ToInt32(textColor.Substring(5, 2), 16); }
			SetText(l, text);
			Style(l, font, textSize, new G.Color(r / 256f * tint.R, g / 256f * tint.G, b / 256f * tint.B, tint.A));
		}

		/// MainGUI.CalcWidth: skin.textArea CalcMinMaxWidth = unwrapped text width + textArea padding (3 + 3)
		public static float CalcWidth(string text, G.Font font, int fontSize)
		{
			if (string.IsNullOrEmpty(text)) return 0f;
			if (text.Length > 9 && text[0] == '[' && text[1] == '#') text = text.Remove(0, 9);
			return font.GetMultilineStringSize(text, G.HorizontalAlignment.Left, -1, fontSize).X + 6f;
		}

		/// TextAnchor (UpperLeft 0 … LowerRight 8) on a Label
		public static void Align(G.Label l, CW.UI.TextAnchor a)
		{
			l.HorizontalAlignment = (G.HorizontalAlignment)((int)a % 3); State(l).HAlign = l.HorizontalAlignment;
			l.VerticalAlignment = (G.VerticalAlignment)((int)a / 3);
		}

		/// Puts the label where the IMGUI path drew the text (GUIRoot.DrawTextCmd): inner = rect minus the style padding,
		/// block = the font's multiline size (wrapped at inner width when wordWrap), aligned in inner by the anchor; text
		/// may overflow (TextClipping.Overflow). Godot never sizes a Label below its text, so the label gets the block's
		/// height at the computed top and grows sideways the way the alignment overflows. Call after Set/Field.
		public static void Place(G.Label l, float x, float y, float w, float h, CW.UI.TextAnchor a, bool wordWrap,
			float padLeft = 0f, float padRight = 0f, float padTop = 3f, float padBottom = 3f)
		{
			float ix = x + padLeft, iy = y + padTop, iw = w - padLeft - padRight, ih = h - padTop - padBottom;
			var st = State(l);
			var font = st.Font ?? l.GetThemeFont(SN.Of("font")); int fs = st.Font != null ? st.Size : l.GetThemeFontSize(SN.Of("font_size"));
			// perf: the text block size is measured again only when what it depends on changed
			string text = TextOf(l, st);
			if (st.MText != text || st.MFont != font || st.MSize != fs || st.MWrap != wordWrap || (wordWrap && st.MWidth != iw))
			{
				st.MSizeV = wordWrap
					? font.GetMultilineStringSize(text, G.HorizontalAlignment.Left, iw, fs, -1, G.TextServer.LineBreakFlag.WordBound | G.TextServer.LineBreakFlag.Mandatory)
					: font.GetMultilineStringSize(text, G.HorizontalAlignment.Left, -1, fs);
				st.MText = text; st.MFont = font; st.MSize = fs; st.MWrap = wordWrap; st.MWidth = iw;
			}
			var size = st.MSizeV;
			int hA = (int)a % 3, vA = (int)a / 3;
			float top = vA == 0 ? iy : vA == 1 ? iy + (ih - size.Y) * 0.5f : iy + ih - size.Y;
			if (!st.Placed)
			{
				st.Placed = true;
				l.AddThemeStyleboxOverride(SN.Of("normal"), s_NoPad);
				l.AddThemeConstantOverride(SN.Of("line_spacing"), 0);
				l.VerticalAlignment = G.VerticalAlignment.Top;
			}
			var wrapMode = wordWrap ? G.TextServer.AutowrapMode.Word : G.TextServer.AutowrapMode.Off;
			// perf: wrap/alignment/grow kept C#-side (read from the node once); UiText is their only writer
			st.Wrap ??= l.AutowrapMode; st.HAlign ??= l.HorizontalAlignment; st.Grow ??= l.GrowHorizontal;
			// a wrap change updates the label's minimum size only later: a Size set now is grown to the old (one-line) width,
			// so the size is applied again on the next frames
			if (st.Wrap != wrapMode) { l.AutowrapMode = wrapMode; st.Wrap = wrapMode; st.Resize = 2; }
			if ((int)st.HAlign.Value != hA) { l.HorizontalAlignment = (G.HorizontalAlignment)hA; st.HAlign = (G.HorizontalAlignment)hA; }
			var grow = hA == 0 ? G.Control.GrowDirection.End : hA == 1 ? G.Control.GrowDirection.Both : G.Control.GrowDirection.Begin;
			if (st.Grow != grow) { l.GrowHorizontal = grow; st.Grow = grow; }
			var pos = new G.Vector2(ix, top);
			if (!wordWrap && hA != 0 && size.X > iw) pos = new G.Vector2(hA == 1 ? ix + (iw - size.X) * 0.5f : ix + iw - size.X, top);
			var sz = new G.Vector2(iw, size.Y);
			// Godot order kept: Position, then Size (a Size change re-applies the grow direction from the new position)
			bool again = st.Resize > 0;
			if (again) st.Resize--;
			if (st.Pos != pos || st.Sz != sz || !st.PosSet || again) { l.Position = new G.Vector2(ix, top); l.Size = sz; if (pos.X != ix) l.Position = pos; st.Pos = pos; st.Sz = sz; st.PosSet = true; }
		}
		/// font/size/colour overrides written only when they change (each write re-themes the label)
		internal static void Style(G.Label l, G.Font font, int size, G.Color color)
		{
			var st = State(l);
			if (st.Font != font) { l.AddThemeFontOverride(SN.Of("font"), font); st.Font = font; }
			if (st.Size != size) { l.AddThemeFontSizeOverride(SN.Of("font_size"), size); st.Size = size; }
			if (!st.ColorSet || st.Color != color) { l.AddThemeColorOverride(SN.Of("font_color"), color); st.Color = color; st.ColorSet = true; }
		}
		/// perf: the label's text kept C#-side (reading Label.Text back marshals a string every call); every write to a
		/// Label's text in the UI goes through here
		internal static void SetText(G.Label l, string text)
		{
			text = SpanishText.Ui(text);   // Spanish: literals the game draws without Language
			var st = State(l);
			if (!st.TextKnown) { st.Text = l.Text; st.TextKnown = true; }
			if (st.Text != text) { l.Text = text; st.Text = text; }
		}
		static string TextOf(G.Label l, LabelState st)
		{
			if (!st.TextKnown) { st.Text = l.Text; st.TextKnown = true; }
			return st.Text;
		}
		sealed class LabelState
		{
			public string Text; public bool TextKnown;
			public int Resize;
			public G.TextServer.AutowrapMode? Wrap; public G.HorizontalAlignment? HAlign; public G.Control.GrowDirection? Grow;
			public G.Font Font; public int Size = -1; public G.Color Color; public bool ColorSet;
			public bool Placed, PosSet; public G.Vector2 Pos, Sz;
			public string MText; public G.Font MFont; public int MSize; public bool MWrap; public float MWidth; public G.Vector2 MSizeV;
		}
		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<G.Label, LabelState> s_State = new();
		static LabelState State(G.Label l) => s_State.GetOrCreateValue(l);
		static readonly G.StyleBoxEmpty s_NoPad = new();

		/// UiState.Label(rect, text, style) for a label generated by ui_scenes.style_label (padding/anchor/wrap in metadata)
		public static void PlaceStyled(G.Label l, string text, float x, float y, float w, float h, G.Color? tint = null)
		{
			SetText(l, text);
			if (tint is { } t) l.Modulate = t;
			var p = (G.Vector4)l.GetMeta(SN.Of("pad"));
			Place(l, x, y, w, h, (CW.UI.TextAnchor)(int)l.GetMeta(SN.Of("anchor")), (bool)l.GetMeta(SN.Of("wrap")), p.X, p.Y, p.Z, p.W);
		}

		static readonly System.Text.RegularExpressions.Regex s_Tags = new(@"</?(b|i|color|size)(=[^>]*)?>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		static readonly System.Text.RegularExpressions.Regex s_Rich = new(@"<(/?)(b|i|color|size)(?:=([^>]*))?>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		/// the IMGUI path drew a rich-text label entirely in its first <color=…> (GUIRoot.DrawTextCmd)
		public static G.Color? FirstColorTag(string t)
		{
			if (t == null || t.IndexOf('<') < 0) return null;   // perf (HOTSPOTS H11): the pattern needs a '<'
			var m = System.Text.RegularExpressions.Regex.Match(t ?? "", @"<color=([^>]*)>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if (!m.Success) return null;
			var v = m.Groups[1].Value.Trim('"', '\'');
			if (v.StartsWith("#")) { var h = v.Substring(1); if (h.Length == 6) h += "ff"; if (h.Length == 8 && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out uint u)) return new G.Color((u >> 24 & 255) / 255f, (u >> 16 & 255) / 255f, (u >> 8 & 255) / 255f, (u & 255) / 255f); return null; }
			return v.ToLowerInvariant() switch { "red" => new G.Color(1, 0, 0), "green" => new G.Color(0, 0.5f, 0), "blue" => new G.Color(0, 0, 1), "white" => G.Colors.White, "black" => G.Colors.Black, "yellow" => new G.Color(1, 1, 0), "orange" => new G.Color(1, 0.65f, 0), "grey" or "gray" => new G.Color(0.5f, 0.5f, 0.5f), _ => null };
		}

		/// a richText style measures without its tags (GUIRoot.Strip)
		public static string Strip(string t) => t == null ? "" : t.IndexOf('<') < 0 ? t : s_Tags.Replace(t, "");   // perf (H11): no '<', no tag

		/// Unity rich text (<b> <i> <color=…> <size=…>) as RichTextLabel BBCode
		public static string ToBBCode(string t)
		{
			t = (t ?? "").Replace("[", "[lb]");
			return s_Rich.Replace(t, m =>
			{
				bool close = m.Groups[1].Value == "/"; string tag = m.Groups[2].Value.ToLowerInvariant(), arg = m.Groups[3].Value.Trim('"', '\'');
				return tag switch
				{
					"b" => close ? "[/b]" : "[b]", "i" => close ? "[/i]" : "[i]",
					"color" => close ? "[/color]" : $"[color={arg}]",
					_ => close ? "[/font_size]" : $"[font_size={arg}]",
				};
			});
		}

		/// MainGUI.CalcHeight: skin.textArea (padding 3/3/3/3, wordWrap, richText) CalcHeight at width
		/// (an empty string is one line high in Unity; Godot measures it as 0)
		public static float CalcHeight(string text, float width, G.Font font, int fontSize)
		{
			text = Strip(text);
			float h = text.Length == 0 ? font.GetHeight(fontSize)
				: font.GetMultilineStringSize(text, G.HorizontalAlignment.Left, width - 6f, fontSize, -1, G.TextServer.LineBreakFlag.WordBound | G.TextServer.LineBreakFlag.Mandatory).Y;
			return h + 6f;
		}

		/// the Unity KeyCode of a Godot key event (as the shim's Input bridge maps it)
		public static CW.Port.KeyCode KeyCodeOf(G.InputEventKey k) => CW.Port.GameInput.FromGodot(k.PhysicalKeycode != G.Key.None ? k.PhysicalKeycode : k.Keycode);

		public static G.Color ToGodot(this CW.Port.Color c) => new(G.Mathf.Clamp(c.r, 0f, 1f), G.Mathf.Clamp(c.g, 0f, 1f), G.Mathf.Clamp(c.b, 0f, 1f), G.Mathf.Clamp(c.a, 0f, 1f));   // GUI Color32
	}
}
