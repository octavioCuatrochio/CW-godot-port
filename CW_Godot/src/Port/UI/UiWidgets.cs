using CW.Port;
using CW.UI;
using System;
using G = Godot;
using URect = CW.Port.Rect;
using UVec2 = CW.Port.Vector2;

namespace CW.UI
{
	/// UiState.VerticalScrollbar/HorizontalScrollbar/HorizontalSlider as a native control: track and thumb drawn with their
	/// GUIStyles (UiStyleBox), dragging = the shim's GUIRoot.Scrollbar/Slider maths (thumb centred on the cursor).
	public partial class UiBar : G.Control
	{
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		public CW.UI.UiStyle Track, Thumb;
		public bool Horizontal, IsSlider;
		public float Value, Size2, Start, End;
		public G.Color Tint = G.Colors.White;
		UiStyleBox m_Track, m_Thumb;
		bool m_Drag;

		public override void _Ready()
		{
			MouseFilter = MouseFilterEnum.Stop;
			m_Track = new UiStyleBox(); m_Thumb = new UiStyleBox();
			AddChild(m_Track); AddChild(m_Thumb);
		}

		float ThumbLen(float len)
		{
			if (IsSlider) return Horizontal ? (Thumb.fixedWidth > 0 ? Thumb.fixedWidth : 12) : (Thumb.fixedHeight > 0 ? Thumb.fixedHeight : 12);
			float range = End - Start; if (Math.Abs(range) < 1e-6f) range = 1f;
			return Math.Max(len * CW.Port.Mathf.Clamp01(Size2 / Math.Abs(range)), 10f);
		}

		public override void _GuiInput(G.InputEvent e)
		{
			if (e is G.InputEventMouseButton { ButtonIndex: G.MouseButton.Left } mb) { m_Drag = mb.Pressed; AcceptEvent(); if (mb.Pressed) DragTo(mb.Position); }
			else if (e is G.InputEventMouseMotion mm && m_Drag) { DragTo(mm.Position); AcceptEvent(); }
		}

		void DragTo(G.Vector2 p)
		{
			float len = Horizontal ? Size.X : Size.Y, tl = ThumbLen(len);
			float pos = (Horizontal ? p.X : p.Y) - tl / 2;
			if (IsSlider)
			{
				float t = CW.Port.Mathf.Clamp01(pos / Math.Max(len - tl, 1e-5f));
				Value = Start + (End - Start) * t;
			}
			else
			{
				float range = End - Start; if (Math.Abs(range) < 1e-6f) range = 1f;
				float t = CW.Port.Mathf.Clamp01(pos / Math.Max(len - tl, 1e-5f));
				Value = Start + t * (range - Size2);
			}
		}

		public bool Dragging => m_Drag;

		public override void _Process(double delta)
		{
			float len = Horizontal ? Size.X : Size.Y, tl = ThumbLen(len);
			float t;
			if (IsSlider) t = Math.Abs(End - Start) < 1e-9f ? 0 : (Value - Start) / (End - Start);
			else { float range = End - Start; if (Math.Abs(range) < 1e-6f) range = 1f; t = CW.Port.Mathf.Clamp01((Value - Start) / (range - Size2 == 0 ? 1 : range - Size2)); }
			m_Track.Style = Track; m_Track.Position = G.Vector2.Zero; m_Track.Size = Size; m_Track.Tint = m_Track.BgTint = Tint;
			m_Thumb.Style = Thumb; m_Thumb.Tint = m_Thumb.BgTint = Tint;
			if (Horizontal) { m_Thumb.Position = new G.Vector2((len - tl) * t, 0); m_Thumb.Size = new G.Vector2(tl, IsSlider && Thumb.fixedHeight > 0 ? Thumb.fixedHeight : Size.Y); }
			else { m_Thumb.Position = new G.Vector2(0, (len - tl) * t); m_Thumb.Size = new G.Vector2(IsSlider && Thumb.fixedWidth > 0 ? Thumb.fixedWidth : Size.X, tl); }
		}
	}

	public sealed partial class UiDraw
	{
		/// UiState.Toggle(rect, value, content, style): the style drawn "on" when value; a click flips it
		internal bool GuiToggle(URect r, bool value, CW.UI.UiContent content, CW.UI.UiStyle style)
		{
			var b = StyleBox(r, content?.text, style, true);
			b.On = value;
			ContentImage(r, content, style);
			return b.TakeClick() ? !value : value;
		}
		internal bool GuiToggle(URect r, bool value, string text, CW.UI.UiStyle style) => GuiToggle(r, value, new CW.UI.UiContent(text), style);
		internal bool GuiToggle(URect r, bool value, string text) => GuiToggle(r, value, new CW.UI.UiContent(text), CW.UI.UiState.skin.toggle);

		internal void GuiDrawTexture(URect r, CW.Port.Texture t) => DrawTexture(r, t);
		internal void GuiDrawTexture(URect r, CW.Port.Texture t, CW.UI.ScaleMode m, bool alphaBlend = true) => DrawTexture(r, t, m, alphaBlend);
		internal void GuiLabel(URect r, string text) => Label(r, text);
		internal void GuiLabel(URect r, string text, CW.UI.UiStyle s) => Label(r, text, s);
		internal void GuiLabel(URect r, CW.UI.UiContent c, CW.UI.UiStyle s) => Label(r, c, s);
		internal bool GuiButton(URect r, string text) => Button(r, text);
		internal bool GuiButton(URect r, string text, CW.UI.UiStyle s) => Button(r, text, s);
		internal bool GuiButton(URect r, CW.UI.UiContent c, CW.UI.UiStyle s) => Button(r, c, s);

		/// UiState.HorizontalSlider(rect, value, left, right[, slider, thumb])
		internal float GuiHorizontalSlider(URect r, float value, float left, float right) => GuiHorizontalSlider(r, value, left, right, CW.UI.UiState.skin.horizontalSlider, CW.UI.UiState.skin.horizontalSliderThumb);
		internal float GuiHorizontalSlider(URect r, float value, float left, float right, CW.UI.UiStyle slider, CW.UI.UiStyle thumb)
		{
			var b = Next<UiBar>();
			b.Track = slider == null ? null : new CW.UI.UiStyle(slider); b.Thumb = thumb == null ? null : new CW.UI.UiStyle(thumb); b.Horizontal = true; b.IsSlider = true; b.Start = left; b.End = right;
			b.Position = new G.Vector2(r.x, r.y); b.Size = new G.Vector2(r.width, r.height); b.Tint = C(GuiColor);
			b.MouseFilter = Disabled ? G.Control.MouseFilterEnum.Ignore : G.Control.MouseFilterEnum.Stop;
			if (!b.Dragging) b.Value = value;
			return b.Value;
		}

		// ------------------------------------------------------------------ text input
		/// UiState.TextField/TextArea/PasswordField: a LineEdit/TextEdit in the UiStyle (background 9-slice, padding, font,
		/// normal text colour; caret/selection = skin settings). The node keeps focus and caret between frames; while it
		/// is not being edited it shows the text the game passes.
		G.Control TextInput(URect r, string text, int maxLength, CW.UI.UiStyle style, bool multiline, bool password, char mask)
		{
			text ??= "";
			G.Control n = multiline ? Next<G.TextEdit>() : Next<G.LineEdit>();
			// UiState.SetNextControlName / UiState.FocusControl
			if (m_NextName != null) { n.SetMeta(SN.Of("ctl"), m_NextName); m_NextName = null; }
			if (s_Focus != null && n.HasMeta(SN.Of("ctl")) && (string)n.GetMeta(SN.Of("ctl")) == s_Focus) { if (!n.HasFocus()) n.GrabFocus(); s_Focus = null; }
			n.MouseFilter = G.Control.MouseFilterEnum.Stop;
			n.Position = new G.Vector2(r.x, r.y); n.Size = new G.Vector2(r.width, r.height);
			if (style != null)
			{
				var sb = new G.StyleBoxTexture
				{
					Texture = style.normal.background?.GodotTexture,
					TextureMarginLeft = style.border.left, TextureMarginRight = style.border.right, TextureMarginTop = style.border.top, TextureMarginBottom = style.border.bottom,
					ContentMarginLeft = style.padding.left, ContentMarginRight = style.padding.right, ContentMarginTop = style.padding.top, ContentMarginBottom = style.padding.bottom,
				};
				n.AddThemeStyleboxOverride(SN.Of("normal"), sb); n.AddThemeStyleboxOverride(SN.Of("focus"), sb); n.AddThemeStyleboxOverride(SN.Of("read_only"), sb);
				n.AddThemeFontOverride(SN.Of("font"), UiText.FontOf(style.font ?? CW.UI.UiState.skin.font));
				int fs = style.fontSize > 0 ? style.fontSize : (style.font ?? CW.UI.UiState.skin.font) is { m_NativeSize: > 0 } f ? f.m_NativeSize : 16;
				n.AddThemeFontSizeOverride(SN.Of("font_size"), fs);
				var tc = style.normal.textColor;
				n.AddThemeColorOverride(SN.Of("font_color"), new G.Color(tc.r * GuiColor.r, tc.g * GuiColor.g, tc.b * GuiColor.b, tc.a * GuiColor.a));
			}
			n.AddThemeColorOverride(SN.Of("background_color"), new G.Color(0, 0, 0, 0));   // only the style background is drawn
			var st = CW.UI.UiState.skin.settings;
			n.AddThemeColorOverride(SN.Of("caret_color"), new G.Color(st.cursorColor.r, st.cursorColor.g, st.cursorColor.b, st.cursorColor.a));
			n.AddThemeColorOverride(SN.Of("selection_color"), new G.Color(st.selectionColor.r, st.selectionColor.g, st.selectionColor.b, st.selectionColor.a));
			if (n is G.LineEdit le)
			{
				le.Secret = password; le.SecretCharacter = mask.ToString(); le.MaxLength = Math.Max(0, maxLength);
				if (style != null) le.Alignment = (G.HorizontalAlignment)((int)style.alignment % 3);
				le.Editable = !Disabled && CW.UI.UiState.enabled;
				if (!le.HasFocus() && le.Text != text) le.Text = text;
				return le;
			}
			var te = (G.TextEdit)n;
			te.WrapMode = style != null && style.wordWrap ? G.TextEdit.LineWrappingMode.Boundary : G.TextEdit.LineWrappingMode.None;
			te.Editable = !Disabled && CW.UI.UiState.enabled;
			if (!te.HasFocus() && te.Text != text) te.Text = text;
			if (maxLength >= 0 && te.Text.Length > maxLength) te.Text = te.Text[..maxLength];
			return te;
		}
		static string TextOf(G.Control n) => n is G.LineEdit le ? le.Text : ((G.TextEdit)n).Text;

		internal string GuiTextField(URect r, string text) => TextOf(TextInput(r, text, -1, CW.UI.UiState.skin.textField, false, false, '*'));
		internal string GuiTextField(URect r, string text, int maxLength) => TextOf(TextInput(r, text, maxLength, CW.UI.UiState.skin.textField, false, false, '*'));
		internal string GuiTextField(URect r, string text, CW.UI.UiStyle s) => TextOf(TextInput(r, text, -1, s, false, false, '*'));
		internal string GuiTextField(URect r, string text, int maxLength, CW.UI.UiStyle s) => TextOf(TextInput(r, text, maxLength, s, false, false, '*'));
		internal string GuiTextArea(URect r, string text) => TextOf(TextInput(r, text, -1, CW.UI.UiState.skin.textArea, true, false, '*'));
		internal string GuiTextArea(URect r, string text, int maxLength, CW.UI.UiStyle s) => TextOf(TextInput(r, text, maxLength, s, true, false, '*'));
		internal string GuiTextArea(URect r, string text, CW.UI.UiStyle s) => TextOf(TextInput(r, text, -1, s, true, false, '*'));
		internal string GuiPasswordField(URect r, string text, char mask) => TextOf(TextInput(r, text, -1, CW.UI.UiState.skin.textField, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, int maxLength) => TextOf(TextInput(r, text, maxLength, CW.UI.UiState.skin.textField, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, CW.UI.UiStyle s) => TextOf(TextInput(r, text, -1, s, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, int maxLength, CW.UI.UiStyle s) => TextOf(TextInput(r, text, maxLength, s, false, true, mask));

		string m_NextName;
		static string s_Focus;
		/// UiState.SetNextControlName: names the next text field
		internal void SetNextControlName(string name) => m_NextName = name;
		/// UiState.FocusControl: the named field takes keyboard focus when it is drawn ("" = none)
		internal void FocusControl(string name)
		{
			if (string.IsNullOrEmpty(name)) { s_Focus = null; G.Control f = m_Root.GetViewport()?.GuiGetFocusOwner(); f?.ReleaseFocus(); return; }
			s_Focus = name;
		}

		// ------------------------------------------------------------------ scroll views
		/// UiState.BeginScrollView (GUIRoot.BeginScrollView rules): bars of 15 px (or the style's fixed size) when the view is
		/// larger, the wheel over the view scrolls Event.delta.y * 20 (Godot wheel = -3/+3), scroll clamped; the content
		/// is a clip group offset by -scroll.
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, bool alwaysShowHorizontal = false, bool alwaysShowVertical = false)
			=> GuiBeginScrollView(position, scrollPosition, viewRect, alwaysShowHorizontal, alwaysShowVertical, CW.UI.UiState.skin.horizontalScrollbar, CW.UI.UiState.skin.verticalScrollbar);
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, CW.UI.UiStyle horizontalScrollbar, CW.UI.UiStyle verticalScrollbar)
			=> GuiBeginScrollView(position, scrollPosition, viewRect, false, false, horizontalScrollbar, verticalScrollbar);
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, bool alwaysShowHorizontal, bool alwaysShowVertical, CW.UI.UiStyle horizontalScrollbar, CW.UI.UiStyle verticalScrollbar)
		{
			var skin = CW.UI.UiState.skin;
			CW.UI.UiStyle hs = horizontalScrollbar, vs = verticalScrollbar;
			UVec2 scroll = scrollPosition; URect view = viewRect; bool alwaysH = alwaysShowHorizontal, alwaysV = alwaysShowVertical;
			bool needH = alwaysH || view.width > position.width, needV = alwaysV || view.height > position.height;
			float hh = needH ? (hs.fixedHeight > 0 ? hs.fixedHeight : 15) : 0, vw = needV ? (vs.fixedWidth > 0 ? vs.fixedWidth : 15) : 0;
			var clip = new URect(position.x, position.y, position.width - vw, position.height - hh);
			StyleBox(position, null, skin.scrollView, false);
			if (needV) scroll.y = Bar(new URect(position.xMax - vw, position.y, vw, clip.height), scroll.y, clip.height, 0, view.height, vs, skin.verticalScrollbarThumb, false);
			if (needH) scroll.x = Bar(new URect(position.x, position.yMax - hh, clip.width, hh), scroll.x, clip.width, 0, view.width, hs, skin.horizontalScrollbarThumb, true);
			if (UiRoot.WheelDeltaThisFrame != 0f && MouseOver(position))
				scroll.y = CW.Port.Mathf.Clamp(scroll.y + UiRoot.WheelDeltaThisFrame * 20f, 0, Math.Max(0, view.height - clip.height));
			scroll.x = CW.Port.Mathf.Clamp(scroll.x, 0, Math.Max(0, view.width - clip.width));
			scroll.y = CW.Port.Mathf.Clamp(scroll.y, 0, Math.Max(0, view.height - clip.height));
			var saved = GuiColor; var acc = m_Accum;
			PushGroup(clip);
			m_Stack.Peek().SavedColor = saved; m_Accum = acc;
			var content = Next<G.Control>();
			SetClip(content, false); SetModulate(content, G.Colors.White); SetRotation(content, 0f);
			SetRect(content, new G.Vector2(view.x - scroll.x, view.y - scroll.y), new G.Vector2(view.width, view.height));
			m_Stack.Push(new Group { Node = content, SavedColor = GuiColor });
			m_Touched.Add(content);
			return scroll;
		}

		internal void GuiEndScrollView()
		{
			var c = GuiColor; var a = m_Accum;
			PopGroup(); PopGroup();
			GuiColor = c; m_Accum = a;
		}

		float Bar(URect r, float value, float size, float start, float end, CW.UI.UiStyle bg, CW.UI.UiStyle thumb, bool horiz)
		{
			var b = Next<UiBar>();
			b.Track = bg == null ? null : new CW.UI.UiStyle(bg); b.Thumb = thumb == null ? null : new CW.UI.UiStyle(thumb); b.Horizontal = horiz; b.IsSlider = false; b.Size2 = size; b.Start = start; b.End = end;
			b.Position = new G.Vector2(r.x, r.y); b.Size = new G.Vector2(r.width, r.height); b.Tint = C(GuiColor);
			if (!b.Dragging) b.Value = value;
			return b.Value;
		}

		bool MouseOver(URect r)
		{
			var g = m_Stack.Peek().Node;
			var local = g.GetGlobalTransformWithCanvas().AffineInverse() * UiRoot.MouseScreen;
			return local.X >= r.x && local.X <= r.xMax && local.Y >= r.y && local.Y <= r.yMax;
		}
	}
}
