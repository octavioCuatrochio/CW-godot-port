using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace UnityEngine
{
	public enum EventType { MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3, KeyDown = 4, KeyUp = 5, ScrollWheel = 6, Repaint = 7, Layout = 8, DragUpdated = 9, DragPerform = 10, DragExited = 15, Ignore = 11, Used = 12, ValidateCommand = 13, ExecuteCommand = 14, ContextClick = 16 }
	[Flags] public enum EventModifiers { None = 0, Shift = 1, Control = 2, Alt = 4, Command = 8, Numeric = 16, CapsLock = 32, FunctionKey = 64 }

	public sealed class Event
	{
		public EventType type { get; set; }
		public EventType rawType { get; internal set; }
		public Vector2 mousePosition { get; set; }
		public Vector2 delta { get; set; }
		public int button { get; set; }
		public EventModifiers modifiers { get; set; }
		public int clickCount { get; set; }
		public char character { get; set; }
		public string commandName { get; set; } = "";
		public KeyCode keyCode { get; set; }
		public bool shift => (modifiers & EventModifiers.Shift) != 0;
		public bool control => (modifiers & EventModifiers.Control) != 0;
		public bool alt => (modifiers & EventModifiers.Alt) != 0;
		public bool command => (modifiers & EventModifiers.Command) != 0;
		public bool capsLock => (modifiers & EventModifiers.CapsLock) != 0;
		public bool numeric => (modifiers & EventModifiers.Numeric) != 0;
		public bool functionKey => (modifiers & EventModifiers.FunctionKey) != 0;
		public bool isKey => type == EventType.KeyDown || type == EventType.KeyUp;
		public bool isMouse => type is EventType.MouseDown or EventType.MouseUp or EventType.MouseMove or EventType.MouseDrag;
		public static Event current { get; set; } = new Event { type = EventType.Layout };
		public void Use() { type = EventType.Used; }
		public EventType GetTypeForControl(int controlID) => type;
		public static Event KeyboardEvent(string key) => new Event { type = EventType.KeyDown, keyCode = Input.KeyFromName(key) };
		internal Vector2 m_ScreenMouse; // unscaled screen position (top-left origin)
		static EventModifiers Mods() { var m = EventModifiers.None; if (G.Input.IsKeyPressed(G.Key.Shift)) m |= EventModifiers.Shift; if (G.Input.IsKeyPressed(G.Key.Ctrl)) m |= EventModifiers.Control; if (G.Input.IsKeyPressed(G.Key.Alt)) m |= EventModifiers.Alt; return m; }
		internal static Event FromKey(G.InputEventKey k, KeyCode kc) => new Event { type = k.Pressed ? EventType.KeyDown : EventType.KeyUp, keyCode = kc, character = k.Pressed && k.Unicode >= 32 ? (char)k.Unicode : kc == KeyCode.Return || kc == KeyCode.KeypadEnter ? '\n' : '\0', modifiers = Mods(), m_ScreenMouse = GUIRoot.MouseScreen };
		internal static Event FromMouse(EventType t, int button, G.Vector2 pos, int clicks, G.Vector2 delta = default) => new Event { type = t, button = button, clickCount = clicks, m_ScreenMouse = new Vector2(pos.X, pos.Y), delta = new Vector2(delta.X, delta.Y), modifiers = Mods() };
		internal static Event Scroll(float dy) => new Event { type = EventType.ScrollWheel, delta = new Vector2(0, dy), m_ScreenMouse = GUIRoot.MouseScreen };
	}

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
		public float lineHeight => GUIRoot.LineHeight(this);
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
		public Vector2 CalcSize(GUIContent content) { var s = GUIRoot.MeasureText(this, content?.text ?? "", -1f); float iw = content?.image != null ? content.image.width : 0, ih = content?.image != null ? content.image.height : 0; return new Vector2((fixedWidth > 0 ? fixedWidth : s.x + iw + padding.horizontal), fixedHeight > 0 ? fixedHeight : Math.Max(s.y, ih) + padding.vertical); }
		public float CalcHeight(GUIContent content, float width) => fixedHeight > 0 ? fixedHeight : GUIRoot.MeasureText(this, content?.text ?? "", wordWrap ? width - padding.horizontal : -1f).y + padding.vertical;
		public void CalcMinMaxWidth(GUIContent content, out float minWidth, out float maxWidth) { minWidth = maxWidth = CalcSize(content).x; }
		public Vector2 GetCursorPixelPosition(Rect position, GUIContent content, int cursorStringIndex) => new Vector2(position.x + padding.left + GUIRoot.MeasureText(this, (content?.text ?? "").Substring(0, Math.Min(cursorStringIndex, content?.text?.Length ?? 0)), -1).x, position.y + padding.top);
		public int GetCursorStringIndex(Rect position, GUIContent content, Vector2 cursorPixelPosition) => content?.text?.Length ?? 0;
		public void Draw(Rect position, bool isHover, bool isActive, bool on, bool hasKeyboardFocus) => GUIRoot.DrawStyle(this, position, GUIContent.none, isHover, isActive, on, hasKeyboardFocus);
		public void Draw(Rect position, string text, bool isHover, bool isActive, bool on, bool hasKeyboardFocus) => GUIRoot.DrawStyle(this, position, GUIContent.Temp(text), isHover, isActive, on, hasKeyboardFocus);
		public void Draw(Rect position, Texture image, bool isHover, bool isActive, bool on, bool hasKeyboardFocus) => GUIRoot.DrawStyle(this, position, GUIContent.Temp(image), isHover, isActive, on, hasKeyboardFocus);
		public void Draw(Rect position, GUIContent content, bool isHover, bool isActive, bool on, bool hasKeyboardFocus) => GUIRoot.DrawStyle(this, position, content, isHover, isActive, on, hasKeyboardFocus);
		public void Draw(Rect position, GUIContent content, int controlID, bool on = false) => GUIRoot.DrawStyle(this, position, content, position.Contains(Event.current.mousePosition), GUIUtility.hotControl == controlID, on, GUIUtility.keyboardControl == controlID);
		public void DrawCursor(Rect position, GUIContent content, int controlID, int character) { }
		public void DrawWithTextSelection(Rect position, GUIContent content, int controlID, int firstSelectedCharacter, int lastSelectedCharacter) => Draw(position, content, controlID);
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

	public static class GUIUtility
	{
		static int s_NextId = 1;
		public static int hotControl { get; set; }
		public static int keyboardControl { get; set; }
		public static string systemCopyBuffer { get => G.DisplayServer.ClipboardGet(); set => G.DisplayServer.ClipboardSet(value ?? ""); }
		internal static void ResetIds() { s_NextId = 1; }
		public static int GetControlID(FocusType focus) => s_NextId++;
		public static int GetControlID(FocusType focus, Rect position) => s_NextId++;
		public static int GetControlID(int hint, FocusType focus) => s_NextId++;
		public static int GetControlID(int hint, FocusType focus, Rect position) => s_NextId++;
		public static int GetControlID(GUIContent contents, FocusType focus) => s_NextId++;
		public static int GetControlID(GUIContent contents, FocusType focus, Rect position) => s_NextId++;
		public static object GetStateObject(Type t, int controlID) => Activator.CreateInstance(t);
		public static object QueryStateObject(Type t, int controlID) => null;
		public static void ExitGUI() => throw new ExitGUIException();
		public static Vector2 GUIToScreenPoint(Vector2 guiPoint) => GUI.matrix.MultiplyPoint3x4(guiPoint + GUIRoot.ClipOrigin);
		public static Vector2 ScreenToGUIPoint(Vector2 screenPoint) => (Vector2)GUI.matrix.inverse.MultiplyPoint3x4(screenPoint) - GUIRoot.ClipOrigin;
		public static void RotateAroundPivot(float angle, Vector2 pivotPoint) { Matrix4x4 m = GUI.matrix; GUI.matrix = Matrix4x4.identity; Vector2 p = GUIToScreenPointRaw(pivotPoint, m); GUI.matrix = Matrix4x4.TRS(p, Quaternion.Euler(0, 0, angle), Vector3.one) * Matrix4x4.TRS(-p, Quaternion.identity, Vector3.one) * m; }
		public static void ScaleAroundPivot(Vector2 scale, Vector2 pivotPoint) { Matrix4x4 m = GUI.matrix; Vector2 p = GUIToScreenPointRaw(pivotPoint, m); GUI.matrix = Matrix4x4.TRS(p, Quaternion.identity, new Vector3(scale.x, scale.y, 1)) * Matrix4x4.TRS(-p, Quaternion.identity, Vector3.one) * m; }
		static Vector2 GUIToScreenPointRaw(Vector2 p, Matrix4x4 m) => m.MultiplyPoint3x4(p + GUIRoot.ClipOrigin);
	}
	public enum FocusType { Native = 0, Keyboard = 1, Passive = 2 }
	public sealed class ExitGUIException : Exception { }

	public static class GUI
	{
		public delegate void WindowFunction(int id);
		public static GUISkin skin { get => s_Skin ??= new GUISkin(); set => s_Skin = value ?? new GUISkin(); }
		static GUISkin s_Skin;
		public static Color color { get; set; } = Color.white;
		public static Color backgroundColor { get; set; } = Color.white;
		public static Color contentColor { get; set; } = Color.white;
		public static bool changed { get; set; }
		public static bool enabled { get; set; } = true;
		public static Matrix4x4 matrix { get; set; } = Matrix4x4.identity;
		public static int depth { get; set; }
		public static string tooltip { get; set; } = "";
		internal static bool s_Bar;

		public static void Label(Rect position, string text) => Label(position, GUIContent.Temp(text), skin.label);
		public static void Label(Rect position, Texture image) => Label(position, GUIContent.Temp(image), skin.label);
		public static void Label(Rect position, GUIContent content) => Label(position, content, skin.label);
		public static void Label(Rect position, string text, GUIStyle style) => Label(position, GUIContent.Temp(text), style);
		public static void Label(Rect position, Texture image, GUIStyle style) => Label(position, GUIContent.Temp(image), style);
		public static void Label(Rect position, GUIContent content, GUIStyle style) { if (Event.current.type == EventType.Repaint) GUIRoot.DrawStyle(style, position, content, false, false, false, false); }
		public static void Box(Rect position, string text) => Box(position, GUIContent.Temp(text), skin.box);
		public static void Box(Rect position, Texture image) => Box(position, GUIContent.Temp(image), skin.box);
		public static void Box(Rect position, GUIContent content) => Box(position, content, skin.box);
		public static void Box(Rect position, string text, GUIStyle style) => Box(position, GUIContent.Temp(text), style);
		public static void Box(Rect position, Texture image, GUIStyle style) => Box(position, GUIContent.Temp(image), style);
		public static void Box(Rect position, GUIContent content, GUIStyle style) { GUIUtility.GetControlID(FocusType.Passive); if (Event.current.type == EventType.Repaint) GUIRoot.DrawStyle(style, position, content, false, false, false, false); }

		public static void DrawTexture(Rect position, Texture image) => DrawTexture(position, image, ScaleMode.StretchToFill, true, 0f);
		public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode) => DrawTexture(position, image, scaleMode, true, 0f);
		public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend) => DrawTexture(position, image, scaleMode, alphaBlend, 0f);
		public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend, float imageAspect)
		{
			if (Event.current.type != EventType.Repaint || image == null) return;
			if (imageAspect == 0f) imageAspect = image.height > 0 ? (float)image.width / image.height : 1f;
			Rect r = position; Rect uv = new Rect(0, 0, 1, 1); float da = position.width / Math.Max(position.height, 1e-5f);
			switch (scaleMode)
			{
				case ScaleMode.ScaleToFit: if (da > imageAspect) { float w = position.height * imageAspect; r = new Rect(position.x + (position.width - w) * 0.5f, position.y, w, position.height); } else { float h = position.width / imageAspect; r = new Rect(position.x, position.y + (position.height - h) * 0.5f, position.width, h); } break;
				case ScaleMode.ScaleAndCrop: if (da > imageAspect) { float sv = imageAspect / da; uv = new Rect(0, (1 - sv) * 0.5f, 1, sv); } else { float su = da / imageAspect; uv = new Rect((1 - su) * 0.5f, 0, su, 1); } break;
			}
			GUIRoot.DrawTex(r, image, uv, color);
		}
		public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords) => DrawTextureWithTexCoords(position, image, texCoords, true);
		public static void DrawTextureWithTexCoords(Rect position, Texture image, Rect texCoords, bool alphaBlend) { if (Event.current.type == EventType.Repaint && image != null) GUIRoot.DrawTex(position, image, texCoords, color); }

		public static bool Button(Rect position, string text) => Button(position, GUIContent.Temp(text), skin.button);
		public static bool Button(Rect position, Texture image) => Button(position, GUIContent.Temp(image), skin.button);
		public static bool Button(Rect position, GUIContent content) => Button(position, content, skin.button);
		public static bool Button(Rect position, string text, GUIStyle style) => Button(position, GUIContent.Temp(text), style);
		public static bool Button(Rect position, Texture image, GUIStyle style) => Button(position, GUIContent.Temp(image), style);
		public static bool Button(Rect position, GUIContent content, GUIStyle style) { int id = GUIUtility.GetControlID(FocusType.Native, position); return GUIRoot.ButtonBehaviour(id, position, content, style, false, out _); }
		public static bool RepeatButton(Rect position, string text) => RepeatButton(position, GUIContent.Temp(text), skin.button);
		public static bool RepeatButton(Rect position, Texture image) => RepeatButton(position, GUIContent.Temp(image), skin.button);
		public static bool RepeatButton(Rect position, GUIContent content) => RepeatButton(position, content, skin.button);
		public static bool RepeatButton(Rect position, string text, GUIStyle style) => RepeatButton(position, GUIContent.Temp(text), style);
		public static bool RepeatButton(Rect position, Texture image, GUIStyle style) => RepeatButton(position, GUIContent.Temp(image), style);
		public static bool RepeatButton(Rect position, GUIContent content, GUIStyle style) { int id = GUIUtility.GetControlID(FocusType.Native, position); GUIRoot.ButtonBehaviour(id, position, content, style, false, out bool held); return held; }
		public static bool Toggle(Rect position, bool value, string text) => Toggle(position, value, GUIContent.Temp(text), skin.toggle);
		public static bool Toggle(Rect position, bool value, Texture image) => Toggle(position, value, GUIContent.Temp(image), skin.toggle);
		public static bool Toggle(Rect position, bool value, GUIContent content) => Toggle(position, value, content, skin.toggle);
		public static bool Toggle(Rect position, bool value, string text, GUIStyle style) => Toggle(position, value, GUIContent.Temp(text), style);
		public static bool Toggle(Rect position, bool value, Texture image, GUIStyle style) => Toggle(position, value, GUIContent.Temp(image), style);
		public static bool Toggle(Rect position, bool value, GUIContent content, GUIStyle style) { int id = GUIUtility.GetControlID(FocusType.Native, position); if (GUIRoot.ButtonBehaviour(id, position, content, style, value, out _)) { changed = true; return !value; } return value; }
		public static int Toolbar(Rect position, int selected, string[] texts) => Toolbar(position, selected, texts.Select(t => new GUIContent(t)).ToArray(), skin.button);
		public static int Toolbar(Rect position, int selected, Texture[] images) => Toolbar(position, selected, images.Select(t => new GUIContent(t)).ToArray(), skin.button);
		public static int Toolbar(Rect position, int selected, GUIContent[] content) => Toolbar(position, selected, content, skin.button);
		public static int Toolbar(Rect position, int selected, string[] texts, GUIStyle style) => Toolbar(position, selected, texts.Select(t => new GUIContent(t)).ToArray(), style);
		public static int Toolbar(Rect position, int selected, Texture[] images, GUIStyle style) => Toolbar(position, selected, images.Select(t => new GUIContent(t)).ToArray(), style);
		public static int Toolbar(Rect position, int selected, GUIContent[] contents, GUIStyle style) => SelectionGrid(position, selected, contents, contents.Length, style);
		public static int SelectionGrid(Rect position, int selected, string[] texts, int xCount) => SelectionGrid(position, selected, texts.Select(t => new GUIContent(t)).ToArray(), xCount, skin.button);
		public static int SelectionGrid(Rect position, int selected, Texture[] images, int xCount) => SelectionGrid(position, selected, images.Select(t => new GUIContent(t)).ToArray(), xCount, skin.button);
		public static int SelectionGrid(Rect position, int selected, GUIContent[] content, int xCount) => SelectionGrid(position, selected, content, xCount, skin.button);
		public static int SelectionGrid(Rect position, int selected, string[] texts, int xCount, GUIStyle style) => SelectionGrid(position, selected, texts.Select(t => new GUIContent(t)).ToArray(), xCount, style);
		public static int SelectionGrid(Rect position, int selected, Texture[] images, int xCount, GUIStyle style) => SelectionGrid(position, selected, images.Select(t => new GUIContent(t)).ToArray(), xCount, style);
		public static int SelectionGrid(Rect position, int selected, GUIContent[] contents, int xCount, GUIStyle style)
		{
			if (contents.Length == 0) return selected;
			int rows = (contents.Length + xCount - 1) / xCount; float w = (position.width - style.margin.horizontal * (xCount - 1)) / xCount, h = (position.height - style.margin.vertical * (rows - 1)) / rows;
			for (int i = 0; i < contents.Length; i++)
			{
				var r = new Rect(position.x + (i % xCount) * (w + style.margin.horizontal), position.y + (i / xCount) * (h + style.margin.vertical), w, h);
				int id = GUIUtility.GetControlID(FocusType.Native, r);
				if (GUIRoot.ButtonBehaviour(id, r, contents[i], style, i == selected, out _)) { selected = i; changed = true; }
			}
			return selected;
		}
		public static float HorizontalSlider(Rect position, float value, float leftValue, float rightValue) => HorizontalSlider(position, value, leftValue, rightValue, skin.horizontalSlider, skin.horizontalSliderThumb);
		public static float HorizontalSlider(Rect position, float value, float leftValue, float rightValue, GUIStyle slider, GUIStyle thumb) => GUIRoot.Slider(position, value, leftValue, rightValue, slider, thumb, true);
		public static float VerticalSlider(Rect position, float value, float topValue, float bottomValue) => VerticalSlider(position, value, topValue, bottomValue, skin.verticalSlider, skin.verticalSliderThumb);
		public static float VerticalSlider(Rect position, float value, float topValue, float bottomValue, GUIStyle slider, GUIStyle thumb) => GUIRoot.Slider(position, value, topValue, bottomValue, slider, thumb, false);
		public static float HorizontalScrollbar(Rect position, float value, float size, float leftValue, float rightValue) => HorizontalScrollbar(position, value, size, leftValue, rightValue, skin.horizontalScrollbar);
		public static float HorizontalScrollbar(Rect position, float value, float size, float leftValue, float rightValue, GUIStyle style) => GUIRoot.Scrollbar(position, value, size, leftValue, rightValue, style, skin.horizontalScrollbarThumb, true);
		public static float VerticalScrollbar(Rect position, float value, float size, float topValue, float bottomValue) => VerticalScrollbar(position, value, size, topValue, bottomValue, skin.verticalScrollbar);
		public static float VerticalScrollbar(Rect position, float value, float size, float topValue, float bottomValue, GUIStyle style) => GUIRoot.Scrollbar(position, value, size, topValue, bottomValue, style, skin.verticalScrollbarThumb, false);
		public static string TextField(Rect position, string text) => TextField(position, text, -1, skin.textField);
		public static string TextField(Rect position, string text, int maxLength) => TextField(position, text, maxLength, skin.textField);
		public static string TextField(Rect position, string text, GUIStyle style) => TextField(position, text, -1, style);
		public static string TextField(Rect position, string text, int maxLength, GUIStyle style) => GUIRoot.TextField(position, text, maxLength, style, false, false);
		public static string PasswordField(Rect position, string password, char maskChar) => PasswordField(position, password, maskChar, -1, skin.textField);
		public static string PasswordField(Rect position, string password, char maskChar, int maxLength) => PasswordField(position, password, maskChar, maxLength, skin.textField);
		public static string PasswordField(Rect position, string password, char maskChar, GUIStyle style) => PasswordField(position, password, maskChar, -1, style);
		public static string PasswordField(Rect position, string password, char maskChar, int maxLength, GUIStyle style) => GUIRoot.TextField(position, password, maxLength, style, false, true, maskChar);
		public static string TextArea(Rect position, string text) => TextArea(position, text, -1, skin.textArea);
		public static string TextArea(Rect position, string text, int maxLength) => TextArea(position, text, maxLength, skin.textArea);
		public static string TextArea(Rect position, string text, GUIStyle style) => TextArea(position, text, -1, style);
		public static string TextArea(Rect position, string text, int maxLength, GUIStyle style) => GUIRoot.TextField(position, text, maxLength, style, true, false);
		public static void SetNextControlName(string name) => GUIRoot.NextControlName = name;
		public static string GetNameOfFocusedControl() => GUIRoot.FocusedName;
		public static void FocusControl(string name) => GUIRoot.FocusName(name);
		public static void FocusWindow(int windowID) { }
		public static void BringWindowToFront(int windowID) { }
		public static void BringWindowToBack(int windowID) { }
		public static void UnfocusWindow() { }
		public static void DragWindow() { }
		public static void DragWindow(Rect position) { }

		public static void BeginGroup(Rect position) => BeginGroup(position, GUIContent.none, GUIStyle.none);
		public static void BeginGroup(Rect position, string text) => BeginGroup(position, GUIContent.Temp(text), GUIStyle.none);
		public static void BeginGroup(Rect position, Texture image) => BeginGroup(position, GUIContent.Temp(image), GUIStyle.none);
		public static void BeginGroup(Rect position, GUIContent content) => BeginGroup(position, content, GUIStyle.none);
		public static void BeginGroup(Rect position, GUIStyle style) => BeginGroup(position, GUIContent.none, style);
		public static void BeginGroup(Rect position, string text, GUIStyle style) => BeginGroup(position, GUIContent.Temp(text), style);
		public static void BeginGroup(Rect position, Texture image, GUIStyle style) => BeginGroup(position, GUIContent.Temp(image), style);
		public static void BeginGroup(Rect position, GUIContent content, GUIStyle style) { if (Event.current.type == EventType.Repaint && (style != GUIStyle.none || content.text != "" || content.image != null)) GUIRoot.DrawStyle(style, position, content, false, false, false, false); GUIRoot.PushClip(position, Vector2.zero); }
		public static void EndGroup() => GUIRoot.PopClip();
		public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect) => BeginScrollView(position, scrollPosition, viewRect, false, false, skin.horizontalScrollbar, skin.verticalScrollbar, skin.scrollView);
		public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect, bool alwaysShowHorizontal, bool alwaysShowVertical) => BeginScrollView(position, scrollPosition, viewRect, alwaysShowHorizontal, alwaysShowVertical, skin.horizontalScrollbar, skin.verticalScrollbar, skin.scrollView);
		public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect, GUIStyle horizontalScrollbar, GUIStyle verticalScrollbar) => BeginScrollView(position, scrollPosition, viewRect, false, false, horizontalScrollbar, verticalScrollbar, skin.scrollView);
		public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, Rect viewRect, bool alwaysShowHorizontal, bool alwaysShowVertical, GUIStyle horizontalScrollbar, GUIStyle verticalScrollbar) => BeginScrollView(position, scrollPosition, viewRect, alwaysShowHorizontal, alwaysShowVertical, horizontalScrollbar, verticalScrollbar, skin.scrollView);
		static Vector2 BeginScrollView(Rect position, Vector2 scroll, Rect view, bool alwaysH, bool alwaysV, GUIStyle hs, GUIStyle vs, GUIStyle bg) => GUIRoot.BeginScrollView(position, scroll, view, alwaysH, alwaysV, hs, vs, bg);
		public static void EndScrollView() => GUIRoot.EndScrollView(true);
		public static void EndScrollView(bool handleScrollWheel) => GUIRoot.EndScrollView(handleScrollWheel);
		public static void ScrollTo(Rect position) { }
		public static Rect Window(int id, Rect clientRect, WindowFunction func, string text) => Window(id, clientRect, func, GUIContent.Temp(text), skin.window);
		public static Rect Window(int id, Rect clientRect, WindowFunction func, Texture image) => Window(id, clientRect, func, GUIContent.Temp(image), skin.window);
		public static Rect Window(int id, Rect clientRect, WindowFunction func, GUIContent content) => Window(id, clientRect, func, content, skin.window);
		public static Rect Window(int id, Rect clientRect, WindowFunction func, string text, GUIStyle style) => Window(id, clientRect, func, GUIContent.Temp(text), style);
		public static Rect Window(int id, Rect clientRect, WindowFunction func, Texture image, GUIStyle style) => Window(id, clientRect, func, GUIContent.Temp(image), style);
		public static Rect Window(int id, Rect clientRect, WindowFunction func, GUIContent title, GUIStyle style)
		{
			if (Event.current.type == EventType.Repaint) GUIRoot.DrawStyle(style, clientRect, title, false, false, false, false);
			GUIRoot.PushClip(clientRect, Vector2.zero); try { func(id); } finally { GUIRoot.PopClip(); }
			return clientRect;
		}
		public static Rect ModalWindow(int id, Rect clientRect, WindowFunction func, string text) => Window(id, clientRect, func, text);
		public static Rect ModalWindow(int id, Rect clientRect, WindowFunction func, GUIContent content, GUIStyle style) => Window(id, clientRect, func, content, style);
	}
}
