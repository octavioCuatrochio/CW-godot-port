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
		public string Text = "";
		public bool Interactive, On;
		public G.Color Tint = G.Colors.White, BgTint = G.Colors.White;
		G.NinePatchRect m_Bg;
		G.Label m_Label;
		bool m_Pressed, m_Clicked;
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
			MouseFilter = Interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
			var s = Style;
			if (s == null) { m_Bg.Visible = m_Label.Visible = false; return; }
			Hover = Interactive && UiRoot.MouseIn(this);
			if (!Hover) m_Pressed = false;
			bool active = m_Pressed && Hover;
			var st = On ? (active && s.onActive.background != null ? s.onActive : Hover && s.onHover.background != null ? s.onHover : s.onNormal)
			            : (active && s.active.background != null ? s.active : Hover && s.hover.background != null ? s.hover : s.normal);
			var tc = (On ? (active ? s.onActive : Hover ? s.onHover : s.onNormal) : (active ? s.active : Hover ? s.hover : s.normal)).textColor;

			var bg = st.background?.GodotTexture;
			m_Bg.Visible = bg != null;
			if (bg != null)
			{
				m_Bg.Texture = bg;
				m_Bg.Position = new G.Vector2(-s.overflow.left, -s.overflow.top);
				m_Bg.Size = new G.Vector2(Size.X + s.overflow.left + s.overflow.right, Size.Y + s.overflow.top + s.overflow.bottom);
				m_Bg.PatchMarginLeft = s.border.left; m_Bg.PatchMarginRight = s.border.right; m_Bg.PatchMarginTop = s.border.top; m_Bg.PatchMarginBottom = s.border.bottom;
				m_Bg.Modulate = BgTint;
			}
			m_Label.Visible = !string.IsNullOrEmpty(Text) && s.imagePosition != CW.UI.ImagePosition.ImageOnly;
			if (!m_Label.Visible) return;
			var font = UiText.FontOf(s.font ?? CW.UI.UiState.skin.font);
			int fs = s.fontSize > 0 ? s.fontSize : (s.font ?? CW.UI.UiState.skin.font) is { m_NativeSize: > 0 } f ? f.m_NativeSize : 16;
			string text = s.richText ? UiText.Strip(Text) : Text;
			UiText.SetText(m_Label, text);
			var col = new G.Color(tc.r * Tint.R, tc.g * Tint.G, tc.b * Tint.B, tc.a * Tint.A);
			if (s.richText && UiText.FirstColorTag(Text) is { } rc) col = new G.Color(rc.R, rc.G, rc.B, rc.A * Tint.A);   // as the IMGUI path
			UiText.Style(m_Label, font, fs, col);
			UiText.Place(m_Label, s.contentOffset.x, s.contentOffset.y, Size.X, Size.Y, s.alignment, s.wordWrap, s.padding.left, s.padding.right, s.padding.top, s.padding.bottom);
		}
	}
}
