using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.UI
{
	/// UiState.Label / UiState.Box / UiState.Button with a UiStyle (GUIRoot.DrawStyle): state background 9-sliced with the style
	/// border (overflow added), text inside the padding (+ contentOffset) with the style's font, size, alignment, wrap;
	/// the text colour follows the state even without a background (Unity). As a button (Interactive): hover = cursor
	/// inside, active while pressed, click = release inside.
	public partial class UiStyleBox : G.Control, IImguiClick
	{
		public CW.UI.UiStyle Style;
		internal CW.UI.UiStyle m_OwnStyle;   // UiDraw.StyleBox's per-node copy (HOTSPOTS H10)
		public string Text = "";
		public bool Interactive, On;
		public G.Color Tint = G.Colors.White, BgTint = G.Colors.White;
		G.NinePatchRect m_Bg;
		G.Label m_Label;
		bool m_Pressed, m_Clicked;
		string m_RichSrc, m_RichStripped; G.Color? m_RichColor;
		// last values written to the child nodes (HOTSPOTS H11); visibility: -1 unknown, 0 hidden, 1 shown
		int m_BgVis = -1, m_LabelVis = -1, m_MouseFilter = -1; G.Texture2D m_BgTex; G.Vector2 m_BgPos, m_BgSize; bool m_BgGeomSet, m_BgMarginSet, m_BgModSet;
		(int, int, int, int) m_BgMargin; G.Color m_BgMod;
		static void SetVisible(G.CanvasItem n, ref int last, bool v) { int iv = v ? 1 : 0; if (last != iv) { n.Visible = v; last = iv; } }
		public bool Hover { get; private set; }

		public bool TakeClick() { bool c = m_Clicked; m_Clicked = false; return c; }

		public override void _Ready()
		{
			m_Bg = new G.NinePatchRect { MouseFilter = MouseFilterEnum.Ignore };
			m_Label = new G.Label { MouseFilter = MouseFilterEnum.Ignore };
			AddChild(m_Bg); AddChild(m_Label);
		}

		public override void _GuiInput(G.InputEvent e)
		{
			// presses and releases are routed by UiRoot (IMGUI order), not by Godot
			if (Interactive && e is G.InputEventMouseButton { ButtonIndex: G.MouseButton.Left }) AcceptEvent();
		}

		bool IImguiClick.CanClick => Interactive;
		void IImguiClick.Press() => m_Pressed = true;
		void IImguiClick.Release(bool inside) { if (m_Pressed && inside) m_Clicked = true; m_Pressed = false; }

		// perf: a hidden node's _Process computes the same state every frame (not hovered, not pressed, unchanged fields:
		// only UiDraw changes them, and it shows the node when it does), so after one pass while hidden it stops processing
		// until it is visible again (Godot sends VisibilityChanged down to visible children when an ancestor is shown)
		public override void _Notification(int what)
		{
			if (what == NotificationVisibilityChanged && !IsProcessing() && IsVisibleInTree()) SetProcess(true);
		}
		public override void _Process(double delta)
		{
			Step();
			if (!IsVisibleInTree()) SetProcess(false);
		}
		void Step()
		{
			var mf = Interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
			if (m_MouseFilter != (int)mf) { MouseFilter = mf; m_MouseFilter = (int)mf; }
			var s = Style;
			if (s == null) { SetVisible(m_Bg, ref m_BgVis, false); SetVisible(m_Label, ref m_LabelVis, false); return; }
			Hover = Interactive && UiRoot.MouseIn(this);
			if (!Hover) m_Pressed = false;
			bool active = m_Pressed && Hover;
			var st = On ? (active && s.onActive.background != null ? s.onActive : Hover && s.onHover.background != null ? s.onHover : s.onNormal)
			            : (active && s.active.background != null ? s.active : Hover && s.hover.background != null ? s.hover : s.normal);
			var tc = (On ? (active ? s.onActive : Hover ? s.onHover : s.onNormal) : (active ? s.active : Hover ? s.hover : s.normal)).textColor;

			var bg = st.background?.GodotTexture;
			// perf (HOTSPOTS H11): each setter is an engine call; written only when the value differs from the last write
			// (nothing else writes these child nodes)
			SetVisible(m_Bg, ref m_BgVis, bg != null);
			if (bg != null)
			{
				if (!ReferenceEquals(m_BgTex, bg)) { m_Bg.Texture = bg; m_BgTex = bg; }
				var pos = new G.Vector2(-s.overflow.left, -s.overflow.top);
				var size = new G.Vector2(Size.X + s.overflow.left + s.overflow.right, Size.Y + s.overflow.top + s.overflow.bottom);
				if (!m_BgGeomSet || pos != m_BgPos || size != m_BgSize) { m_Bg.Position = pos; m_Bg.Size = size; m_BgPos = pos; m_BgSize = size; m_BgGeomSet = true; }
				var mg = (s.border.left, s.border.right, s.border.top, s.border.bottom);
				if (!m_BgMarginSet || mg != m_BgMargin) { m_Bg.PatchMarginLeft = mg.Item1; m_Bg.PatchMarginRight = mg.Item2; m_Bg.PatchMarginTop = mg.Item3; m_Bg.PatchMarginBottom = mg.Item4; m_BgMargin = mg; m_BgMarginSet = true; }
				if (!m_BgModSet || BgTint != m_BgMod) { m_Bg.Modulate = BgTint; m_BgMod = BgTint; m_BgModSet = true; }
			}
			SetVisible(m_Label, ref m_LabelVis, !string.IsNullOrEmpty(Text) && s.imagePosition != CW.UI.ImagePosition.ImageOnly);
			if (m_LabelVis != 1) return;
			var font = UiText.FontOf(s.font ?? CW.UI.UiState.skin.font);
			int fs = s.fontSize > 0 ? s.fontSize : (s.font ?? CW.UI.UiState.skin.font) is { m_NativeSize: > 0 } f ? f.m_NativeSize : 16;
			// perf (HOTSPOTS H11): the stripped text and its first colour tag are pure functions of Text, kept until it changes
			if (!ReferenceEquals(m_RichSrc, Text) && m_RichSrc != Text) { m_RichSrc = Text; m_RichStripped = UiText.Strip(Text); m_RichColor = UiText.FirstColorTag(Text); }
			string text = s.richText ? m_RichStripped : Text;
			UiText.SetText(m_Label, text);
			var col = new G.Color(tc.r * Tint.R, tc.g * Tint.G, tc.b * Tint.B, tc.a * Tint.A);
			if (s.richText && m_RichColor is { } rc) col = new G.Color(rc.R, rc.G, rc.B, rc.A * Tint.A);   // as the IMGUI path
			UiText.Style(m_Label, font, fs, col);
			UiText.Place(m_Label, s.contentOffset.x, s.contentOffset.y, Size.X, Size.Y, s.alignment, s.wordWrap, s.padding.left, s.padding.right, s.padding.top, s.padding.bottom);
		}
	}
}
