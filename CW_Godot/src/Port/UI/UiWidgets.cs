using System;
using G = Godot;
using URect = UnityEngine.Rect;
using UVec2 = UnityEngine.Vector2;

namespace CW.UI
{
	/// GUI.VerticalScrollbar/HorizontalScrollbar/HorizontalSlider as a native control: track and thumb drawn with their
	/// GUIStyles (UiStyleBox), dragging = the shim's GUIRoot.Scrollbar/Slider maths (thumb centred on the cursor).
	public partial class UiBar : G.Control
	{
		public UnityEngine.GUIStyle Track, Thumb;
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
			return Math.Max(len * UnityEngine.Mathf.Clamp01(Size2 / Math.Abs(range)), 10f);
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
				float t = UnityEngine.Mathf.Clamp01(pos / Math.Max(len - tl, 1e-5f));
				Value = Start + (End - Start) * t;
			}
			else
			{
				float range = End - Start; if (Math.Abs(range) < 1e-6f) range = 1f;
				float t = UnityEngine.Mathf.Clamp01(pos / Math.Max(len - tl, 1e-5f));
				Value = Start + t * (range - Size2);
			}
		}

		public bool Dragging => m_Drag;

		public override void _Process(double delta)
		{
			float len = Horizontal ? Size.X : Size.Y, tl = ThumbLen(len);
			float t;
			if (IsSlider) t = Math.Abs(End - Start) < 1e-9f ? 0 : (Value - Start) / (End - Start);
			else { float range = End - Start; if (Math.Abs(range) < 1e-6f) range = 1f; t = UnityEngine.Mathf.Clamp01((Value - Start) / (range - Size2 == 0 ? 1 : range - Size2)); }
			m_Track.Style = Track; m_Track.Position = G.Vector2.Zero; m_Track.Size = Size; m_Track.Tint = m_Track.BgTint = Tint;
			m_Thumb.Style = Thumb; m_Thumb.Tint = m_Thumb.BgTint = Tint;
			if (Horizontal) { m_Thumb.Position = new G.Vector2((len - tl) * t, 0); m_Thumb.Size = new G.Vector2(tl, IsSlider && Thumb.fixedHeight > 0 ? Thumb.fixedHeight : Size.Y); }
			else { m_Thumb.Position = new G.Vector2(0, (len - tl) * t); m_Thumb.Size = new G.Vector2(IsSlider && Thumb.fixedWidth > 0 ? Thumb.fixedWidth : Size.X, tl); }
		}
	}

	public sealed partial class UiDraw
	{
		/// GUI.Toggle(rect, value, content, style): the style drawn "on" when value; a click flips it
		internal bool GuiToggle(URect r, bool value, UnityEngine.GUIContent content, UnityEngine.GUIStyle style)
		{
			var b = StyleBox(r, content?.text, style, true);
			b.On = value;
			ContentImage(r, content, style);
			return b.TakeClick() ? !value : value;
		}
		internal bool GuiToggle(URect r, bool value, string text, UnityEngine.GUIStyle style) => GuiToggle(r, value, new UnityEngine.GUIContent(text), style);
		internal bool GuiToggle(URect r, bool value, string text) => GuiToggle(r, value, new UnityEngine.GUIContent(text), UnityEngine.GUI.skin.toggle);

		internal void GuiDrawTexture(URect r, UnityEngine.Texture t) => DrawTexture(r, t);
		internal void GuiDrawTexture(URect r, UnityEngine.Texture t, UnityEngine.ScaleMode m, bool alphaBlend = true) => DrawTexture(r, t, m, alphaBlend);
		internal void GuiLabel(URect r, string text) => Label(r, text);
		internal void GuiLabel(URect r, string text, UnityEngine.GUIStyle s) => Label(r, text, s);
		internal void GuiLabel(URect r, UnityEngine.GUIContent c, UnityEngine.GUIStyle s) => Label(r, c, s);
		internal bool GuiButton(URect r, string text) => Button(r, text);
		internal bool GuiButton(URect r, string text, UnityEngine.GUIStyle s) => Button(r, text, s);
		internal bool GuiButton(URect r, UnityEngine.GUIContent c, UnityEngine.GUIStyle s) => Button(r, c, s);

		/// GUI.HorizontalSlider(rect, value, left, right[, slider, thumb])
		internal float GuiHorizontalSlider(URect r, float value, float left, float right) => GuiHorizontalSlider(r, value, left, right, UnityEngine.GUI.skin.horizontalSlider, UnityEngine.GUI.skin.horizontalSliderThumb);
		internal float GuiHorizontalSlider(URect r, float value, float left, float right, UnityEngine.GUIStyle slider, UnityEngine.GUIStyle thumb)
		{
			var b = Next<UiBar>();
			b.Track = slider == null ? null : new UnityEngine.GUIStyle(slider); b.Thumb = thumb == null ? null : new UnityEngine.GUIStyle(thumb); b.Horizontal = true; b.IsSlider = true; b.Start = left; b.End = right;
			b.Position = new G.Vector2(r.x, r.y); b.Size = new G.Vector2(r.width, r.height); b.Tint = C(GuiColor);
			b.MouseFilter = Disabled ? G.Control.MouseFilterEnum.Ignore : G.Control.MouseFilterEnum.Stop;
			if (!b.Dragging) b.Value = value;
			return b.Value;
		}

		// ------------------------------------------------------------------ text input
		/// GUI.TextField/TextArea/PasswordField: a LineEdit/TextEdit in the GUIStyle (background 9-slice, padding, font,
		/// normal text colour; caret/selection = skin settings). The node keeps focus and caret between frames; while it
		/// is not being edited it shows the text the game passes.
		G.Control TextInput(URect r, string text, int maxLength, UnityEngine.GUIStyle style, bool multiline, bool password, char mask)
		{
			text ??= "";
			G.Control n = multiline ? Next<G.TextEdit>() : Next<G.LineEdit>();
			// GUI.SetNextControlName / GUI.FocusControl
			if (m_NextName != null) { n.SetMeta("ctl", m_NextName); m_NextName = null; }
			if (s_Focus != null && n.HasMeta("ctl") && (string)n.GetMeta("ctl") == s_Focus) { if (!n.HasFocus()) n.GrabFocus(); s_Focus = null; }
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
				n.AddThemeStyleboxOverride("normal", sb); n.AddThemeStyleboxOverride("focus", sb); n.AddThemeStyleboxOverride("read_only", sb);
				n.AddThemeFontOverride("font", UiText.FontOf(style.font ?? UnityEngine.GUI.skin.font));
				int fs = style.fontSize > 0 ? style.fontSize : (style.font ?? UnityEngine.GUI.skin.font) is { m_NativeSize: > 0 } f ? f.m_NativeSize : 16;
				n.AddThemeFontSizeOverride("font_size", fs);
				var tc = style.normal.textColor;
				n.AddThemeColorOverride("font_color", new G.Color(tc.r * GuiColor.r, tc.g * GuiColor.g, tc.b * GuiColor.b, tc.a * GuiColor.a));
			}
			n.AddThemeColorOverride("background_color", new G.Color(0, 0, 0, 0));   // only the style background is drawn
			var st = UnityEngine.GUI.skin.settings;
			n.AddThemeColorOverride("caret_color", new G.Color(st.cursorColor.r, st.cursorColor.g, st.cursorColor.b, st.cursorColor.a));
			n.AddThemeColorOverride("selection_color", new G.Color(st.selectionColor.r, st.selectionColor.g, st.selectionColor.b, st.selectionColor.a));
			if (n is G.LineEdit le)
			{
				le.Secret = password; le.SecretCharacter = mask.ToString(); le.MaxLength = Math.Max(0, maxLength);
				if (style != null) le.Alignment = (G.HorizontalAlignment)((int)style.alignment % 3);
				le.Editable = !Disabled && UnityEngine.GUI.enabled;
				if (!le.HasFocus() && le.Text != text) le.Text = text;
				return le;
			}
			var te = (G.TextEdit)n;
			te.WrapMode = style != null && style.wordWrap ? G.TextEdit.LineWrappingMode.Boundary : G.TextEdit.LineWrappingMode.None;
			te.Editable = !Disabled && UnityEngine.GUI.enabled;
			if (!te.HasFocus() && te.Text != text) te.Text = text;
			if (maxLength >= 0 && te.Text.Length > maxLength) te.Text = te.Text[..maxLength];
			return te;
		}
		static string TextOf(G.Control n) => n is G.LineEdit le ? le.Text : ((G.TextEdit)n).Text;

		internal string GuiTextField(URect r, string text) => TextOf(TextInput(r, text, -1, UnityEngine.GUI.skin.textField, false, false, '*'));
		internal string GuiTextField(URect r, string text, int maxLength) => TextOf(TextInput(r, text, maxLength, UnityEngine.GUI.skin.textField, false, false, '*'));
		internal string GuiTextField(URect r, string text, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, -1, s, false, false, '*'));
		internal string GuiTextField(URect r, string text, int maxLength, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, maxLength, s, false, false, '*'));
		internal string GuiTextArea(URect r, string text) => TextOf(TextInput(r, text, -1, UnityEngine.GUI.skin.textArea, true, false, '*'));
		internal string GuiTextArea(URect r, string text, int maxLength, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, maxLength, s, true, false, '*'));
		internal string GuiTextArea(URect r, string text, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, -1, s, true, false, '*'));
		internal string GuiPasswordField(URect r, string text, char mask) => TextOf(TextInput(r, text, -1, UnityEngine.GUI.skin.textField, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, int maxLength) => TextOf(TextInput(r, text, maxLength, UnityEngine.GUI.skin.textField, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, -1, s, false, true, mask));
		internal string GuiPasswordField(URect r, string text, char mask, int maxLength, UnityEngine.GUIStyle s) => TextOf(TextInput(r, text, maxLength, s, false, true, mask));

		string m_NextName;
		static string s_Focus;
		/// GUI.SetNextControlName: names the next text field
		internal void SetNextControlName(string name) => m_NextName = name;
		/// GUI.FocusControl: the named field takes keyboard focus when it is drawn ("" = none)
		internal void FocusControl(string name)
		{
			if (string.IsNullOrEmpty(name)) { s_Focus = null; G.Control f = m_Root.GetViewport()?.GuiGetFocusOwner(); f?.ReleaseFocus(); return; }
			s_Focus = name;
		}

		// ------------------------------------------------------------------ scroll views
		/// GUI.BeginScrollView (GUIRoot.BeginScrollView rules): bars of 15 px (or the style's fixed size) when the view is
		/// larger, the wheel over the view scrolls Event.delta.y * 20 (Godot wheel = -3/+3), scroll clamped; the content
		/// is a clip group offset by -scroll.
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, bool alwaysShowHorizontal = false, bool alwaysShowVertical = false)
			=> GuiBeginScrollView(position, scrollPosition, viewRect, alwaysShowHorizontal, alwaysShowVertical, UnityEngine.GUI.skin.horizontalScrollbar, UnityEngine.GUI.skin.verticalScrollbar);
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, UnityEngine.GUIStyle horizontalScrollbar, UnityEngine.GUIStyle verticalScrollbar)
			=> GuiBeginScrollView(position, scrollPosition, viewRect, false, false, horizontalScrollbar, verticalScrollbar);
		internal UVec2 GuiBeginScrollView(URect position, UVec2 scrollPosition, URect viewRect, bool alwaysShowHorizontal, bool alwaysShowVertical, UnityEngine.GUIStyle horizontalScrollbar, UnityEngine.GUIStyle verticalScrollbar)
		{
			var skin = UnityEngine.GUI.skin;
			UnityEngine.GUIStyle hs = horizontalScrollbar, vs = verticalScrollbar;
			UVec2 scroll = scrollPosition; URect view = viewRect; bool alwaysH = alwaysShowHorizontal, alwaysV = alwaysShowVertical;
			bool needH = alwaysH || view.width > position.width, needV = alwaysV || view.height > position.height;
			float hh = needH ? (hs.fixedHeight > 0 ? hs.fixedHeight : 15) : 0, vw = needV ? (vs.fixedWidth > 0 ? vs.fixedWidth : 15) : 0;
			var clip = new URect(position.x, position.y, position.width - vw, position.height - hh);
			StyleBox(position, null, skin.scrollView, false);
			if (needV) scroll.y = Bar(new URect(position.xMax - vw, position.y, vw, clip.height), scroll.y, clip.height, 0, view.height, vs, skin.verticalScrollbarThumb, false);
			if (needH) scroll.x = Bar(new URect(position.x, position.yMax - hh, clip.width, hh), scroll.x, clip.width, 0, view.width, hs, skin.horizontalScrollbarThumb, true);
			if (UiRoot.WheelDeltaThisFrame != 0f && MouseOver(position))
				scroll.y = UnityEngine.Mathf.Clamp(scroll.y + UiRoot.WheelDeltaThisFrame * 20f, 0, Math.Max(0, view.height - clip.height));
			scroll.x = UnityEngine.Mathf.Clamp(scroll.x, 0, Math.Max(0, view.width - clip.width));
			scroll.y = UnityEngine.Mathf.Clamp(scroll.y, 0, Math.Max(0, view.height - clip.height));
			var saved = GuiColor; var acc = m_Accum;
			PushGroup(clip);
			m_Stack.Peek().SavedColor = saved; m_Accum = acc;
			var content = Next<G.Control>();
			content.ClipContents = false; content.Modulate = G.Colors.White; content.Rotation = 0f;
			content.Position = new G.Vector2(view.x - scroll.x, view.y - scroll.y); content.Size = new G.Vector2(view.width, view.height);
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

		float Bar(URect r, float value, float size, float start, float end, UnityEngine.GUIStyle bg, UnityEngine.GUIStyle thumb, bool horiz)
		{
			var b = Next<UiBar>();
			b.Track = bg == null ? null : new UnityEngine.GUIStyle(bg); b.Thumb = thumb == null ? null : new UnityEngine.GUIStyle(thumb); b.Horizontal = horiz; b.IsSlider = false; b.Size2 = size; b.Start = start; b.End = end;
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
