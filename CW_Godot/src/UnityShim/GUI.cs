using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace UnityEngine
{
	public enum EventType { MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3, KeyDown = 4, KeyUp = 5, ScrollWheel = 6, Repaint = 7, Layout = 8, DragUpdated = 9, DragPerform = 10, DragExited = 15, Ignore = 11, Used = 12, ValidateCommand = 13, ExecuteCommand = 14, ContextClick = 16 }
	[Flags] public enum EventModifiers { None = 0, Shift = 1, Control = 2, Alt = 4, Command = 8, Numeric = 16, CapsLock = 32, FunctionKey = 64 }

	public class GUIContent
	{
		public string text { get; set; } = "";
		public Texture image { get; set; }
		public string tooltip { get; set; } = "";
		public GUIContent() { }
		public GUIContent(string text) { this.text = text ?? ""; }
		public GUIContent(Texture image) { this.image = image; }
		public GUIContent(string text, Texture image) { this.text = text ?? ""; this.image = image; }
		public GUIContent(string text, string tooltip) { this.text = text ?? ""; this.tooltip = tooltip ?? ""; }
		public GUIContent(Texture image, string tooltip) { this.image = image; this.tooltip = tooltip ?? ""; }
		public GUIContent(string text, Texture image, string tooltip) { this.text = text ?? ""; this.image = image; this.tooltip = tooltip ?? ""; }
		public GUIContent(GUIContent src) { text = src.text; image = src.image; tooltip = src.tooltip; }
		public static GUIContent none => new GUIContent("");
		internal static GUIContent Temp(string t) { s_Temp.text = t ?? ""; s_Temp.image = null; s_Temp.tooltip = ""; return s_Temp; }
		internal static GUIContent Temp(Texture i) { s_Temp.text = ""; s_Temp.image = i; s_Temp.tooltip = ""; return s_Temp; }
		static readonly GUIContent s_Temp = new();
	}

	public class RectOffset
	{
		public int left, right, top, bottom;
		public RectOffset() { }
		public RectOffset(int left, int right, int top, int bottom) { this.left = left; this.right = right; this.top = top; this.bottom = bottom; }
		public int horizontal => left + right;
		public int vertical => top + bottom;
		public Rect Add(Rect r) => new Rect(r.x - left, r.y - top, r.width + horizontal, r.height + vertical);
		public Rect Remove(Rect r) => new Rect(r.x + left, r.y + top, r.width - horizontal, r.height - vertical);
		public override string ToString() => $"RectOffset (l:{left} r:{right} t:{top} b:{bottom})";
	}

	public sealed class GUIStyleState
	{
		public Texture2D background { get; set; }
		public Color textColor { get; set; } = Color.black;
		internal GUIStyleState Clone() => new GUIStyleState { background = background, textColor = textColor };
	}
	public enum ImagePosition { ImageLeft = 0, ImageAbove = 1, ImageOnly = 2, TextOnly = 3 }
	public enum TextClipping { Overflow = 0, Clip = 1 }

	public sealed class GUIStyle
	{
		public string name { get; set; } = "";
		public GUIStyleState normal { get; set; } = new();
		public GUIStyleState hover { get; set; } = new();
		public GUIStyleState active { get; set; } = new();
		public GUIStyleState focused { get; set; } = new();
		public GUIStyleState onNormal { get; set; } = new();
		public GUIStyleState onHover { get; set; } = new();
		public GUIStyleState onActive { get; set; } = new();
		public GUIStyleState onFocused { get; set; } = new();
		public RectOffset border { get; set; } = new();
		public RectOffset margin { get; set; } = new();
		public RectOffset padding { get; set; } = new();
		public RectOffset overflow { get; set; } = new();
		public Font font { get; set; }
		public int fontSize { get; set; }
		public FontStyle fontStyle { get; set; }
		public TextAnchor alignment { get; set; }
		public bool wordWrap { get; set; }
		public bool richText { get; set; } = true;
		public TextClipping clipping { get; set; }
		public ImagePosition imagePosition { get; set; }
		public Vector2 contentOffset { get; set; }
		public float fixedWidth { get; set; }
		public float fixedHeight { get; set; }
		public bool stretchWidth { get; set; } = true;
		public bool stretchHeight { get; set; }
		public Vector2 clipOffset { get; set; }
		public float lineHeight => CW.UI.UiMeasure.LineHeight(this);
		public bool isHeightDependantOnWidth => wordWrap;
		public GUIStyle() { }
		public GUIStyle(GUIStyle o)
		{
			if (o == null) return;
			name = o.name; normal = o.normal.Clone(); hover = o.hover.Clone(); active = o.active.Clone(); focused = o.focused.Clone();
			onNormal = o.onNormal.Clone(); onHover = o.onHover.Clone(); onActive = o.onActive.Clone(); onFocused = o.onFocused.Clone();
			border = new RectOffset(o.border.left, o.border.right, o.border.top, o.border.bottom); margin = new RectOffset(o.margin.left, o.margin.right, o.margin.top, o.margin.bottom);
			padding = new RectOffset(o.padding.left, o.padding.right, o.padding.top, o.padding.bottom); overflow = new RectOffset(o.overflow.left, o.overflow.right, o.overflow.top, o.overflow.bottom);
			font = o.font; fontSize = o.fontSize; fontStyle = o.fontStyle; alignment = o.alignment; wordWrap = o.wordWrap; richText = o.richText; clipping = o.clipping; imagePosition = o.imagePosition;
			contentOffset = o.contentOffset; fixedWidth = o.fixedWidth; fixedHeight = o.fixedHeight; stretchWidth = o.stretchWidth; stretchHeight = o.stretchHeight;
		}
		public static GUIStyle none => s_None ??= new GUIStyle { name = "none" };
		static GUIStyle s_None;
		public static implicit operator GUIStyle(string str) => GUI.skin.GetStyle(str);
		public Vector2 CalcSize(GUIContent content) { var s = CW.UI.UiMeasure.MeasureText(this, content?.text ?? "", -1f); float iw = content?.image != null ? content.image.width : 0, ih = content?.image != null ? content.image.height : 0; return new Vector2((fixedWidth > 0 ? fixedWidth : s.x + iw + padding.horizontal), fixedHeight > 0 ? fixedHeight : Math.Max(s.y, ih) + padding.vertical); }
		public float CalcHeight(GUIContent content, float width) => fixedHeight > 0 ? fixedHeight : CW.UI.UiMeasure.MeasureText(this, content?.text ?? "", wordWrap ? width - padding.horizontal : -1f).y + padding.vertical;
		public void CalcMinMaxWidth(GUIContent content, out float minWidth, out float maxWidth) { minWidth = maxWidth = CalcSize(content).x; }
		public Vector2 GetCursorPixelPosition(Rect position, GUIContent content, int cursorStringIndex) => new Vector2(position.x + padding.left + CW.UI.UiMeasure.MeasureText(this, (content?.text ?? "").Substring(0, Math.Min(cursorStringIndex, content?.text?.Length ?? 0)), -1).x, position.y + padding.top);
		public int GetCursorStringIndex(Rect position, GUIContent content, Vector2 cursorPixelPosition) => content?.text?.Length ?? 0;
		public override string ToString() => $"GUIStyle '{name}'";
	}

	public sealed class GUISettings
	{
		public bool doubleClickSelectsWord { get; set; } = true;
		public bool tripleClickSelectsLine { get; set; } = true;
		public Color cursorColor { get; set; } = Color.white;
		public float cursorFlashSpeed { get; set; } = -1f;
		public Color selectionColor { get; set; } = new Color(0.5f, 0.5f, 1f);
	}

	public sealed class GUISkin : Object
	{
		public Font font { get; set; }
		public GUIStyle box { get; set; } = new() { name = "box" };
		public GUIStyle label { get; set; } = new() { name = "label" };
		public GUIStyle textField { get; set; } = new() { name = "textfield" };
		public GUIStyle textArea { get; set; } = new() { name = "textarea" };
		public GUIStyle button { get; set; } = new() { name = "button", alignment = TextAnchor.MiddleCenter };
		public GUIStyle toggle { get; set; } = new() { name = "toggle" };
		public GUIStyle window { get; set; } = new() { name = "window" };
		public GUIStyle horizontalSlider { get; set; } = new() { name = "horizontalslider" };
		public GUIStyle horizontalSliderThumb { get; set; } = new() { name = "horizontalsliderthumb" };
		public GUIStyle verticalSlider { get; set; } = new() { name = "verticalslider" };
		public GUIStyle verticalSliderThumb { get; set; } = new() { name = "verticalsliderthumb" };
		public GUIStyle horizontalScrollbar { get; set; } = new() { name = "horizontalscrollbar" };
		public GUIStyle horizontalScrollbarThumb { get; set; } = new() { name = "horizontalscrollbarthumb" };
		public GUIStyle horizontalScrollbarLeftButton { get; set; } = new() { name = "horizontalscrollbarleftbutton" };
		public GUIStyle horizontalScrollbarRightButton { get; set; } = new() { name = "horizontalscrollbarrightbutton" };
		public GUIStyle verticalScrollbar { get; set; } = new() { name = "verticalscrollbar" };
		public GUIStyle verticalScrollbarThumb { get; set; } = new() { name = "verticalscrollbarthumb" };
		public GUIStyle verticalScrollbarUpButton { get; set; } = new() { name = "verticalscrollbarupbutton" };
		public GUIStyle verticalScrollbarDownButton { get; set; } = new() { name = "verticalscrollbardownbutton" };
		public GUIStyle scrollView { get; set; } = new() { name = "scrollview" };
		public GUIStyle[] customStyles { get; set; } = Array.Empty<GUIStyle>();
		public GUISettings settings { get; } = new();
		IEnumerable<GUIStyle> All() => new[] { box, label, textField, textArea, button, toggle, window, horizontalSlider, horizontalSliderThumb, verticalSlider, verticalSliderThumb, horizontalScrollbar, horizontalScrollbarThumb, horizontalScrollbarLeftButton, horizontalScrollbarRightButton, verticalScrollbar, verticalScrollbarThumb, verticalScrollbarUpButton, verticalScrollbarDownButton, scrollView }.Concat(customStyles ?? Array.Empty<GUIStyle>());
		public GUIStyle FindStyle(string styleName) => All().FirstOrDefault(s => s != null && string.Equals(s.name, styleName, StringComparison.OrdinalIgnoreCase));
		public GUIStyle GetStyle(string styleName) => FindStyle(styleName) ?? GUIStyle.none;
	}

	/// what the game still uses of GUIUtility: the clipboard (the native UI draws the controls, CW.UI)
	public static class GUIUtility
	{
		public static string systemCopyBuffer { get => G.DisplayServer.ClipboardGet(); set => G.DisplayServer.ClipboardSet(value ?? ""); }
	}
	public enum FocusType { Native = 0, Keyboard = 1, Passive = 2 }
	public sealed class ExitGUIException : Exception { }

	/// GUI state (skin, colour, enabled ...) the game sets and the native UI reads (CW.UI.UiDraw); the IMGUI drawing
	/// calls were replaced by CW.UI.UiDraw (REWRITE 3.7)
	public static class GUI
	{
		/// null = Unity's built-in game skin (CW.UI.BuiltinSkin, read from the original client)
		public static GUISkin skin { get => s_Skin ??= Builtin; set => s_Skin = value ?? Builtin; }
		static GUISkin s_Builtin;
		static GUISkin Builtin => s_Builtin ??= CW.UI.BuiltinSkin.Load();
		static GUISkin s_Skin;
		public static Color color { get; set; } = Color.white;
		public static Color backgroundColor { get; set; } = Color.white;
		public static Color contentColor { get; set; } = Color.white;
		public static bool changed { get; set; }
		public static bool enabled { get; set; } = true;
		public static Matrix4x4 matrix { get; set; } = Matrix4x4.identity;
		public static int depth { get; set; }
		public static string tooltip { get; set; } = "";
	}

	public sealed class GUILayoutOption { internal int type; internal float value; internal GUILayoutOption(int t, float v) { type = t; value = v; } }
	/// the GUILayout option factories (the layout itself is CW.UI.UiLayout)
	public static class GUILayout
	{
		public static GUILayoutOption Width(float w) => new(0, w);
		public static GUILayoutOption Height(float h) => new(1, h);
		public static GUILayoutOption MinWidth(float w) => new(2, w);
		public static GUILayoutOption MinHeight(float h) => new(3, h);
		public static GUILayoutOption MaxWidth(float w) => new(4, w);
		public static GUILayoutOption MaxHeight(float h) => new(5, h);
		public static GUILayoutOption ExpandWidth(bool e) => new(6, e ? 1 : 0);
		public static GUILayoutOption ExpandHeight(bool e) => new(7, e ? 1 : 0);
	}
}
