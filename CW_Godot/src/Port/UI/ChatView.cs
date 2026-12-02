using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;

namespace CW.UI
{
	/// Chat (ChatGUI), ui/ChatGUI.tscn. Port of ChatGUI.GameGUI / DrawMsg: group at ChatGUI.Rect (13,265,1024,1024); the
	/// input line (UiState.TextArea "chat" in the label style, Tahoma 10, max 100) over `background`, then the messages bottom-up.
	/// Message text is Unity rich text (nick in <color>) drawn as BBCode; heights = MainGUI.CalcHeight (skin.textArea).
	/// Keys go to ChatGUI.KeyDown first (PreGUI ran before the text area), so Return never reaches the edit box.
	public partial class ChatView : UiView
	{
		[G.Export] public G.Texture2D Background, Background75, BackgroundRadio;

		G.Control m_Group;
		G.TextureRect m_InputBg;
		G.Label m_Prefix;
		G.TextEdit m_Edit;
		readonly List<(G.Control root, G.TextureRect bg, G.RichTextLabel text)> m_Rows = new();
		ChatGUI m_Form;

		public override void _Ready()
		{
			m_Group = GetNode<G.Control>("Group");
			m_InputBg = m_Group.GetNode<G.TextureRect>("InputBg");
			m_Prefix = m_Group.GetNode<G.Label>("Prefix");
			m_Edit = m_Group.GetNode<G.TextEdit>("Edit");
			m_Edit.TextChanged += () =>
			{
				// UiState.TextArea(rect, text, maxLength = gui.textMaxSize = 100)
				if (m_Edit.Text.Length > 100) { m_Edit.Text = m_Edit.Text[..100]; m_Edit.SetCaretColumn(100); }
				if (m_Form != null) m_Form.Msg = m_Edit.Text;
			};
		}

		bool InputGate => m_Form != null && MainGUI.Instance != null && MainGUI.Instance.isRendering;

		public override void _Input(G.InputEvent e)
		{
			if (!InputGate || e is not G.InputEventKey { Pressed: true } k) return;
			m_Form.Msg = m_Edit.Text;
			if (m_Form.KeyDown(UiText.KeyCodeOf(k)))
			{
				GetViewport().SetInputAsHandled();
				m_Edit.Text = m_Form.Msg;
			}
		}

		const string Tahoma10White = "#FFFFFF_Tahoma";

		protected override void GuiFrame()
		{
			m_Form ??= UiRoot.Find<ChatGUI>();
			OrderKey = Key(1, m_Form);
			var f = m_Form;
			if (InputGate) f.Prune();
			var main = MainGUI.Instance;
			bool show = f != null && UiRoot.HudVisible && f.isRendering
				&& !SingletoneForm<Console>.Instance.Visible && !main.Visible && !Main.UserInfo.settings.graphics.HideInterface;
			Visible = show;
			if (!show) { m_Edit.ReleaseFocus(); return; }

			var tahoma = UiText.Tahoma;
			float num = 0f;
			m_InputBg.Visible = m_Prefix.Visible = m_Edit.Visible = f.chatVisible;
			if (f.chatVisible)
			{
				num += UiText.CalcHeight(f.Msg, 155f, tahoma, 10);
				m_InputBg.Position = G.Vector2.Zero;
				m_InputBg.Size = new G.Vector2(Background.GetWidth() - 17, num);
				string prefix = f.TalkAll ? Language.ChToAll : Language.ChToTeam;
				UiText.Set(m_Prefix, prefix + ": ", 10, Colors.RadarYellowWeb + "_Tahoma", G.Colors.White);
				UiText.Place(m_Prefix, 2f, -1f, 155f, 30f, CW.UI.TextAnchor.UpperLeft, true);
				var r = f.TalkAll ? new G.Rect2(30f, -1f, 155f, num) : new G.Rect2(50f, -1f, 135f, num);
				// TextField(editable) = TextArea in the label style: text at the padding (0, 3), no background
				m_Edit.Position = new G.Vector2(r.Position.X, r.Position.Y + 3f);
				m_Edit.Size = new G.Vector2(r.Size.X, System.Math.Max(r.Size.Y - 6f, 1f));
				m_Edit.AddThemeFontOverride(SN.Of("font"), tahoma);
				m_Edit.AddThemeFontSizeOverride(SN.Of("font_size"), 10);
				if (m_Edit.Text != f.Msg) m_Edit.Text = f.Msg;
				if (!m_Edit.HasFocus()) m_Edit.GrabFocus();   // UiState.FocusControl("chat")
			}
			else m_Edit.ReleaseFocus();

			var msgs = f.Messages;
			while (m_Rows.Count < msgs.Count) AddRow();
			for (int i = 0; i < m_Rows.Count; i++) m_Rows[i].root.Visible = i < msgs.Count;
			for (int i = 0; i < msgs.Count; i++)
			{
				var info = msgs[msgs.Count - i - 1];
				num += DrawMsg(m_Rows[i], info, num + 2f, tahoma) + 2f;
			}
		}

		static readonly System.Collections.Generic.Dictionary<(string, string, string), (float h, string bb)> s_Cache = new();
		static G.Font s_CacheFont;
		float DrawMsg((G.Control root, G.TextureRect bg, G.RichTextLabel text) row, ChatData info, float posY, G.Font tahoma)
		{
			string text = info.nick + ":";
			string color = Colors.RadarWhiteWeb, text2 = Colors.RadarWhiteWeb;
			bool radio = false;
			switch (info.info)
			{
				case ChatInfo.teammate_message: color = Colors.RadarBlueWeb; break;
				case ChatInfo.enemy_message: color = Colors.RadarRedWeb; break;
				case ChatInfo.radio_message: case ChatInfo.radio_message_at_hit: color = Colors.RadarBlueWeb; radio = true; break;
				case ChatInfo.gameflow_message: text = info.nick; break;
				case ChatInfo.network_message: text = info.nick; text2 = color = Colors.RadarGrayWeb; break;
				case ChatInfo.notify_message: text = info.nick; text2 = color = Colors.RadarRedWeb; break;
			}
			// perf (HOTSPOTS H22): the height (regex strip + text shaping) and the BBCode (regex) depend only on these strings
			// and the font, so they are computed once per distinct message instead of per row per frame
			if (!ReferenceEquals(s_CacheFont, tahoma) || s_Cache.Count > 512) { s_Cache.Clear(); s_CacheFont = tahoma; }
			var key = (text, color, info.msg ?? "");
			if (!s_Cache.TryGetValue(key, out var cached))
				s_Cache[key] = cached = (UiText.CalcHeight(text + info.msg, 185f, tahoma, 10), UiText.ToBBCode(Helpers.ColoredText(text, color) + " " + info.msg));
			float num = cached.h;
			var tint = new G.Color(1f, 1f, 1f, info.a.visibility);
			row.root.Position = new G.Vector2(0f, posY);
			row.root.Size = new G.Vector2(1024f, num);
			var bg = radio ? BackgroundRadio : Background75;
			row.bg.Texture = bg;
			row.bg.Size = new G.Vector2(bg.GetWidth() - 17, radio ? 15f : num);
			row.bg.Modulate = tint;
			// TextLabel((2,-1,185,num), ColoredText(text, color) + " " + msg, 10, text2 + "_Tahoma"): label padding 0/0/3/3
			string bb = cached.bb;
			if (row.text.Text != bb) row.text.Text = bb;
			var baseColor = UiText.SettingsColor(text2 + "_Tahoma");
			row.text.AddThemeColorOverride(SN.Of("default_color"), new G.Color(baseColor.R, baseColor.G, baseColor.B, 1f));
			row.text.Modulate = tint;
			row.text.Position = new G.Vector2(2f, -1f + 3f);
			row.text.Size = new G.Vector2(185f, System.Math.Max(num - 6f, 1f));
			return num;
		}

		void AddRow()
		{
			var root = new G.Control { MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
			var bg = new G.TextureRect { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize };
			var text = new G.RichTextLabel { MouseFilter = MouseFilterEnum.Ignore, BbcodeEnabled = true, ScrollActive = false, AutowrapMode = G.TextServer.AutowrapMode.Word };
			text.AddThemeFontOverride(SN.Of("normal_font"), UiText.Tahoma);
			text.AddThemeFontSizeOverride(SN.Of("normal_font_size"), 10);
			text.AddThemeConstantOverride(SN.Of("line_separation"), 0);
			text.AddThemeStyleboxOverride(SN.Of("normal"), new G.StyleBoxEmpty());
			root.AddChild(bg); root.AddChild(text);
			m_Group.AddChild(root);
			m_Rows.Add((root, bg, text));
		}
	}
}
