using CW.Port;
using CW.UI;
using System;
using G = Godot;

namespace CW.UI
{
	/// MainGUI.Button as a Godot control. The two ways the original draws it are kept:
	///  - not hovered (or disabled): PictureSized(idle, size) + TextLabel(rect, text, size, colour, anchor) = label padding
	///    0/0/3/3, word wrap;
	///  - hovered: UiState.Button with skin.button = background over (pressed: selected, none if null), 9-slice border
	///    6/6/6/4, padding 6/6/3/3, no wrap.
	/// size = over's size (64x64 without one) x scale. Click = release over the button (UiState.Button); plays the click sound,
	/// toggles Selected when a selected texture and a state are used; entering plays the hover sound.
	public partial class UiButton : G.Control, IImguiClick
	{
		public G.Texture2D Idle, Over, SelectedTex;
		public string Text = "";
		public int TextSize = 24;
		public string TextColor = "#ffffff";
		public CW.UI.TextAnchor Anchor = CW.UI.TextAnchor.MiddleCenter;
		public G.Vector2? Scale;
		public bool Disabled;
		/// ButtonState.Selected when the caller passes a state (null = no state)
		public bool? Selected;
		public CW.Port.AudioClip HoverSound, ClickSound;
		public G.Color Tint = G.Colors.White;
		public event Action Clicked;
		/// false when UiDraw keeps the ButtonState (it toggles Selected itself)
		public bool AutoToggle = true;
		bool m_Clicked;

		/// the click since the last call (UiDraw.Button)
		public bool TakeClick() { bool c = m_Clicked; m_Clicked = false; return c; }

		G.NinePatchRect m_Bg;
		G.Label m_Label;
		bool m_Pressed, m_WasHover;

		public bool Hover { get; private set; }

		public override void _Ready()
		{
			MouseFilter = MouseFilterEnum.Stop;
			m_Bg = new G.NinePatchRect { MouseFilter = MouseFilterEnum.Ignore };
			m_Label = new G.Label { MouseFilter = MouseFilterEnum.Ignore };
			m_Label.AddThemeStyleboxOverride(SN.Of("normal"), new G.StyleBoxEmpty());   // padding applied by the label rect
			AddChild(m_Bg); AddChild(m_Label);
		}

		public G.Vector2 ButtonSize
		{
			get
			{
				var size = Over != null ? Over.GetSize() : new G.Vector2(64f, 64f);
				if (Scale is { } s) size *= s;
				return size;
			}
		}

		public override void _GuiInput(G.InputEvent e)
		{
			if (CW.Dev.DevFlags.UiDebug == "3" && e is G.InputEventMouseButton dbg) G.GD.Print($"[uibtn] {Text} pressed={dbg.Pressed} hover={Hover} disabled={Disabled} m_Pressed={m_Pressed} rect={GetGlobalRect()}");
			// presses and releases are routed by UiRoot (IMGUI order: the first-drawn button under the mouse), not by Godot
			if (e is G.InputEventMouseButton { ButtonIndex: G.MouseButton.Left }) AcceptEvent();
		}

		bool IImguiClick.CanClick => !Disabled;
		void IImguiClick.Press() => m_Pressed = true;
		void IImguiClick.Release(bool inside)
		{
			if (!m_Pressed) return;
			m_Pressed = false;
			if (!inside) return;
			Audio.Play(CW.Port.Vector3.zero, ClickSound ?? MainGUI.Instance.clickSoundPrefab, -1f, -1f);
			if (AutoToggle && SelectedTex != null && Selected.HasValue) Selected = !Selected.Value;
			m_Clicked = true;
			Clicked?.Invoke();
		}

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
			var over = Over; var sel = SelectedTex;
			if (Disabled) { if (over != null) over = Idle; if (sel != null) sel = Idle; }
			Size = ButtonSize;
			bool isSelected = sel != null && Selected == true;
			Hover = !Disabled && UiRoot.MouseIn(this);
			if (Hover && !m_WasHover && !m_Pressed) Audio.Play(CW.Port.Vector3.zero, HoverSound ?? MainGUI.Instance.hoverSoundPrefab, -1f, -1f);
			m_WasHover = Hover;
			if (!Hover) m_Pressed = false;

			G.Texture2D bg; bool styled = Hover;
			if (styled) bg = isSelected ? sel : m_Pressed ? sel : over;
			else bg = isSelected ? sel : Idle;
			m_Bg.Visible = bg != null;
			m_Bg.Texture = bg;
			m_Bg.Size = Size;
			m_Bg.Modulate = Tint;
			int l = styled ? 6 : 0, t = styled ? 6 : 0, r = styled ? 6 : 0, b = styled ? 4 : 0;
			m_Bg.PatchMarginLeft = l; m_Bg.PatchMarginTop = t; m_Bg.PatchMarginRight = r; m_Bg.PatchMarginBottom = b;

			m_Label.Visible = !string.IsNullOrEmpty(Text);
			if (!m_Label.Visible) return;
			// text rect = the button rect minus the style padding (label 0/0/3/3, button 6/6/3/3)
			float px = styled ? 6f : 0f;
			UiText.Set(m_Label, Text, TextSize, TextColor, Tint);
			UiText.Place(m_Label, 0f, 0f, Size.X, Size.Y, Anchor, !styled, px, px, 3f, 3f);
		}
	}
}
