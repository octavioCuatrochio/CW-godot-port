using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.UI
{
	public enum TextAnchor { UpperLeft = 0, UpperCenter = 1, UpperRight = 2, MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5, LowerLeft = 6, LowerCenter = 7, LowerRight = 8 }
	public enum TextAlignment { Left, Center, Right }
	public enum ScaleMode { StretchToFill = 0, ScaleAndCrop = 1, ScaleToFit = 2 }
	public enum EventType { MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3, KeyDown = 4, KeyUp = 5, ScrollWheel = 6, Repaint = 7, Layout = 8, DragUpdated = 9, DragPerform = 10, DragExited = 15, Ignore = 11, Used = 12, ValidateCommand = 13, ExecuteCommand = 14, ContextClick = 16 }
	[Flags] public enum EventModifiers { None = 0, Shift = 1, Control = 2, Alt = 4, Command = 8, Numeric = 16, CapsLock = 32, FunctionKey = 64 }

	public class UiContent
	{
		public string text { get; set; } = "";
		public Texture image { get; set; }
		public string tooltip { get; set; } = "";
		public UiContent() { }
		public UiContent(string text) { this.text = text ?? ""; }
		public UiContent(Texture image) { this.image = image; }
		public UiContent(string text, Texture image) { this.text = text ?? ""; this.image = image; }
		public UiContent(string text, string tooltip) { this.text = text ?? ""; this.tooltip = tooltip ?? ""; }
		public UiContent(Texture image, string tooltip) { this.image = image; this.tooltip = tooltip ?? ""; }
		public UiContent(string text, Texture image, string tooltip) { this.text = text ?? ""; this.image = image; this.tooltip = tooltip ?? ""; }
		public UiContent(UiContent src) { text = src.text; image = src.image; tooltip = src.tooltip; }
		public static UiContent none => new UiContent("");
		internal static UiContent Temp(string t) { s_Temp.text = t ?? ""; s_Temp.image = null; s_Temp.tooltip = ""; return s_Temp; }
		internal static UiContent Temp(Texture i) { s_Temp.text = ""; s_Temp.image = i; s_Temp.tooltip = ""; return s_Temp; }
		static readonly UiContent s_Temp = new();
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

	public sealed class UiStyleState
	{
		public Texture2D background { get; set; }
		public Color textColor { get; set; } = Color.black;
		internal UiStyleState Clone() => new UiStyleState { background = background, textColor = textColor };
		internal void CopyFrom(UiStyleState o) { background = o.background; textColor = o.textColor; }
	}
	public enum ImagePosition { ImageLeft = 0, ImageAbove = 1, ImageOnly = 2, TextOnly = 3 }
	public enum TextClipping { Overflow = 0, Clip = 1 }

	public sealed class UiStyle
	{
		public string name { get; set; } = "";
		public UiStyleState normal { get; set; } = new();
		public UiStyleState hover { get; set; } = new();
		public UiStyleState active { get; set; } = new();
		public UiStyleState focused { get; set; } = new();
		public UiStyleState onNormal { get; set; } = new();
		public UiStyleState onHover { get; set; } = new();
		public UiStyleState onActive { get; set; } = new();
		public UiStyleState onFocused { get; set; } = new();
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
		public UiStyle() { }
		public UiStyle(UiStyle o)
		{
			if (o == null) return;
			name = o.name; normal = o.normal.Clone(); hover = o.hover.Clone(); active = o.active.Clone(); focused = o.focused.Clone();
			onNormal = o.onNormal.Clone(); onHover = o.onHover.Clone(); onActive = o.onActive.Clone(); onFocused = o.onFocused.Clone();
			border = new RectOffset(o.border.left, o.border.right, o.border.top, o.border.bottom); margin = new RectOffset(o.margin.left, o.margin.right, o.margin.top, o.margin.bottom);
			padding = new RectOffset(o.padding.left, o.padding.right, o.padding.top, o.padding.bottom); overflow = new RectOffset(o.overflow.left, o.overflow.right, o.overflow.top, o.overflow.bottom);
			font = o.font; fontSize = o.fontSize; fontStyle = o.fontStyle; alignment = o.alignment; wordWrap = o.wordWrap; richText = o.richText; clipping = o.clipping; imagePosition = o.imagePosition;
			contentOffset = o.contentOffset; fixedWidth = o.fixedWidth; fixedHeight = o.fixedHeight; stretchWidth = o.stretchWidth; stretchHeight = o.stretchHeight;
		}
		/// perf (HOTSPOTS H10): the copy constructor's values written into this style's own states and offsets (no new
		/// objects). Only for a style no one else holds: UiStyleBox's private copy.
		internal void CopyFrom(UiStyle o)
		{
			name = o.name; normal.CopyFrom(o.normal); hover.CopyFrom(o.hover); active.CopyFrom(o.active); focused.CopyFrom(o.focused);
			onNormal.CopyFrom(o.onNormal); onHover.CopyFrom(o.onHover); onActive.CopyFrom(o.onActive); onFocused.CopyFrom(o.onFocused);
			static void Off(RectOffset d, RectOffset s) { d.left = s.left; d.right = s.right; d.top = s.top; d.bottom = s.bottom; }
			Off(border, o.border); Off(margin, o.margin); Off(padding, o.padding); Off(overflow, o.overflow);
			font = o.font; fontSize = o.fontSize; fontStyle = o.fontStyle; alignment = o.alignment; wordWrap = o.wordWrap; richText = o.richText; clipping = o.clipping; imagePosition = o.imagePosition;
			contentOffset = o.contentOffset; fixedWidth = o.fixedWidth; fixedHeight = o.fixedHeight; stretchWidth = o.stretchWidth; stretchHeight = o.stretchHeight;
		}
		public static UiStyle none => s_None ??= new UiStyle { name = "none" };
		static UiStyle s_None;
		public static implicit operator UiStyle(string str) => UiState.skin.GetStyle(str);
		public Vector2 CalcSize(UiContent content) { var s = CW.UI.UiMeasure.MeasureText(this, content?.text ?? "", -1f); float iw = content?.image != null ? content.image.width : 0, ih = content?.image != null ? content.image.height : 0; return new Vector2((fixedWidth > 0 ? fixedWidth : s.x + iw + padding.horizontal), fixedHeight > 0 ? fixedHeight : Math.Max(s.y, ih) + padding.vertical); }
		public float CalcHeight(UiContent content, float width) => fixedHeight > 0 ? fixedHeight : CW.UI.UiMeasure.MeasureText(this, content?.text ?? "", wordWrap ? width - padding.horizontal : -1f).y + padding.vertical;
		public void CalcMinMaxWidth(UiContent content, out float minWidth, out float maxWidth) { minWidth = maxWidth = CalcSize(content).x; }
		public Vector2 GetCursorPixelPosition(Rect position, UiContent content, int cursorStringIndex) => new Vector2(position.x + padding.left + CW.UI.UiMeasure.MeasureText(this, (content?.text ?? "").Substring(0, Math.Min(cursorStringIndex, content?.text?.Length ?? 0)), -1).x, position.y + padding.top);
		public override string ToString() => $"UiStyle '{name}'";
	}

	public sealed class UiSkinSettings
	{
		public Color cursorColor { get; set; } = Color.white;
		public Color selectionColor { get; set; } = new Color(0.5f, 0.5f, 1f);
	}

	public sealed class UiSkin : CW.Port.Object
	{
		public Font font { get; set; }
		public UiStyle box { get; set; } = new() { name = "box" };
		public UiStyle label { get; set; } = new() { name = "label" };
		public UiStyle textField { get; set; } = new() { name = "textfield" };
		public UiStyle textArea { get; set; } = new() { name = "textarea" };
		public UiStyle button { get; set; } = new() { name = "button", alignment = TextAnchor.MiddleCenter };
		public UiStyle toggle { get; set; } = new() { name = "toggle" };
		public UiStyle window { get; set; } = new() { name = "window" };
		public UiStyle horizontalSlider { get; set; } = new() { name = "horizontalslider" };
		public UiStyle horizontalSliderThumb { get; set; } = new() { name = "horizontalsliderthumb" };
		public UiStyle verticalSlider { get; set; } = new() { name = "verticalslider" };
		public UiStyle verticalSliderThumb { get; set; } = new() { name = "verticalsliderthumb" };
		public UiStyle horizontalScrollbar { get; set; } = new() { name = "horizontalscrollbar" };
		public UiStyle horizontalScrollbarThumb { get; set; } = new() { name = "horizontalscrollbarthumb" };
		public UiStyle horizontalScrollbarLeftButton { get; set; } = new() { name = "horizontalscrollbarleftbutton" };
		public UiStyle horizontalScrollbarRightButton { get; set; } = new() { name = "horizontalscrollbarrightbutton" };
		public UiStyle verticalScrollbar { get; set; } = new() { name = "verticalscrollbar" };
		public UiStyle verticalScrollbarThumb { get; set; } = new() { name = "verticalscrollbarthumb" };
		public UiStyle verticalScrollbarUpButton { get; set; } = new() { name = "verticalscrollbarupbutton" };
		public UiStyle verticalScrollbarDownButton { get; set; } = new() { name = "verticalscrollbardownbutton" };
		public UiStyle scrollView { get; set; } = new() { name = "scrollview" };
		public UiStyle[] customStyles { get; set; } = Array.Empty<UiStyle>();
		public UiSkinSettings settings { get; } = new();
		IEnumerable<UiStyle> All() => new[] { box, label, textField, textArea, button, toggle, window, horizontalSlider, horizontalSliderThumb, verticalSlider, verticalSliderThumb, horizontalScrollbar, horizontalScrollbarThumb, horizontalScrollbarLeftButton, horizontalScrollbarRightButton, verticalScrollbar, verticalScrollbarThumb, verticalScrollbarUpButton, verticalScrollbarDownButton, scrollView }.Concat(customStyles ?? Array.Empty<UiStyle>());
		public UiStyle FindStyle(string styleName) => All().FirstOrDefault(s => s != null && string.Equals(s.name, styleName, StringComparison.OrdinalIgnoreCase));
		public UiStyle GetStyle(string styleName) => FindStyle(styleName) ?? UiStyle.none;
	}

	/// what the game still uses of UiUtility: the clipboard (the native UI draws the controls, CW.UI)
	public static class UiUtility
	{
		public static string systemCopyBuffer { get => G.DisplayServer.ClipboardGet(); set => G.DisplayServer.ClipboardSet(value ?? ""); }
	}
	public sealed class UiExitException : Exception { }

	/// GUI state (skin, colour, enabled ...) the game sets and the native UI reads (CW.UI.UiDraw); the IMGUI drawing
	/// calls were replaced by CW.UI.UiDraw (REWRITE 3.7)
	public static class UiState
	{
		/// null = Unity's built-in game skin (CW.UI.BuiltinSkin, read from the original client)
		public static UiSkin skin { get => s_Skin ??= Builtin; set => s_Skin = value ?? Builtin; }
		static UiSkin s_Builtin;
		static UiSkin Builtin => s_Builtin ??= CW.UI.BuiltinSkin.Load();
		static UiSkin s_Skin;
		public static Color color { get; set; } = Color.white;
		public static Color backgroundColor { get; set; } = Color.white;
		public static Color contentColor { get; set; } = Color.white;
		public static bool changed { get; set; }
		public static bool enabled { get; set; } = true;
		public static Matrix4x4 matrix { get; set; } = Matrix4x4.identity;
		public static int depth { get; set; }
		public static string tooltip { get; set; } = "";
	}

	public sealed class UiLayoutOption { internal int type; internal float value; internal UiLayoutOption(int t, float v) { type = t; value = v; } }
	/// the UiLayoutOptions option factories (the layout itself is CW.UI.UiLayout)
	public static class UiLayoutOptions
	{
		public static UiLayoutOption Width(float w) => new(0, w);
		public static UiLayoutOption Height(float h) => new(1, h);
	}
}
