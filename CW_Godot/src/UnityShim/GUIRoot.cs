using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using G = Godot;

namespace UnityEngine
{
	/// IMGUI engine: runs OnGUI for every event (Unity order: Layout, then the event, Repaint last each frame)
	/// and renders the recorded Repaint commands in a full-screen Godot Control.
	internal static class GUIRoot
	{
		internal static G.Control Canvas;
		internal static Vector2 MouseScreen => Canvas != null ? new Vector2(Canvas.GetLocalMousePosition().X, Canvas.GetLocalMousePosition().Y) : Vector2.zero;
		internal static string NextControlName = "";
		internal static string FocusedName = "";
		static readonly Dictionary<int, string> s_Names = new();
		static string s_FocusRequest;
		internal static void FocusName(string n) { s_FocusRequest = n; }

		// ------------------------------------------------------------ command buffer
		abstract class Cmd { public Matrix4x4 m; public Rect clip; }
		sealed class TexCmd : Cmd { public Rect r; public Texture tex; public Rect uv; public Color col; }
		sealed class TextCmd : Cmd { public Rect r; public string text; public GUIStyle style; public Color col; }
		sealed class SliceCmd : Cmd { public Rect r; public Texture tex; public RectOffset border; public Color col; }
		static readonly List<Cmd> s_Cmds = new();
		static readonly List<Cmd> s_Frame = new();

		// clip stack: rects in GUI space (before matrix); content inside groups is offset
		struct Clip { public Rect rect; public Vector2 offset; }
		static readonly Stack<Clip> s_Clip = new();
		internal static Vector2 ClipOrigin => s_Clip.Count > 0 ? s_Clip.Peek().offset : Vector2.zero;
		static Rect CurClip => s_Clip.Count > 0 ? s_Clip.Peek().rect : new Rect(-1e6f, -1e6f, 2e6f, 2e6f);
		internal static void PushClip(Rect r, Vector2 scroll)
		{
			Vector2 o = ClipOrigin; Rect abs = new Rect(r.x + o.x, r.y + o.y, r.width, r.height);
			Rect c = Intersect(CurClip, abs);
			s_Clip.Push(new Clip { rect = c, offset = new Vector2(abs.x - scroll.x, abs.y - scroll.y) });
			var ev = Event.current; ev.mousePosition -= new Vector2(r.x - scroll.x, r.y - scroll.y);
		}
		internal static void PopClip()
		{
			if (s_Clip.Count == 0) return;
			var top = s_Clip.Pop(); Vector2 o = ClipOrigin;
			Event.current.mousePosition += top.offset - o;
		}
		static Rect Intersect(Rect a, Rect b) { float x0 = Math.Max(a.xMin, b.xMin), y0 = Math.Max(a.yMin, b.yMin), x1 = Math.Min(a.xMax, b.xMax), y1 = Math.Min(a.yMax, b.yMax); return new Rect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0)); }
		static Rect Abs(Rect r) { var o = ClipOrigin; return new Rect(r.x + o.x, r.y + o.y, r.width, r.height); }
		static bool MouseOver(Rect r) => r.Contains(Event.current.mousePosition) && CurClip.Contains(Event.current.mousePosition + ClipOrigin);

		internal static void DrawTex(Rect r, Texture t, Rect uv, Color col) => s_Cmds.Add(new TexCmd { r = Abs(r), tex = t, uv = uv, col = col, m = GUI.matrix, clip = CurClip });
		static void DrawSliced(Rect r, Texture t, RectOffset b, Color col) => s_Cmds.Add(new SliceCmd { r = Abs(r), tex = t, border = b, col = col, m = GUI.matrix, clip = CurClip });
		// Unity draws immediately, with the style as it is at the call. Commands render later (_Draw) and the game mutates shared
		// skin styles before every call (MainGUI.Button/TextLabel set alignment/font/size on skin.button/label), so snapshot
		// the text-relevant fields now; the font fallback (GUI.skin.font) is resolved now too.
		static void DrawText(Rect r, string text, GUIStyle s, Color col)
		{
			var snap = new GUIStyle { name = s.name, font = s.font ?? GUI.skin?.font, fontSize = s.fontSize, fontStyle = s.fontStyle, alignment = s.alignment,
				wordWrap = s.wordWrap, richText = s.richText, clipping = s.clipping, imagePosition = s.imagePosition };
			s_Cmds.Add(new TextCmd { r = Abs(r), text = text, style = snap, col = col, m = GUI.matrix, clip = CurClip });
		}

		// ------------------------------------------------------------ style drawing
		internal static void DrawStyle(GUIStyle s, Rect position, GUIContent content, bool isHover, bool isActive, bool on, bool hasKeyboardFocus)
		{
			if (s == null) return;
			GUIStyleState st = on ? (isActive && s.onActive.background != null ? s.onActive : hasKeyboardFocus && s.onFocused.background != null ? s.onFocused : isHover && s.onHover.background != null ? s.onHover : s.onNormal)
			                      : (isActive && s.active.background != null ? s.active : hasKeyboardFocus && s.focused.background != null ? s.focused : isHover && s.hover.background != null ? s.hover : s.normal);
			// text color follows the same state choice even without backgrounds (Unity behaviour)
			Color tc = (on ? (isActive ? s.onActive : isHover ? s.onHover : s.onNormal) : (isActive ? s.active : isHover ? s.hover : s.normal)).textColor;
			Color bgCol = GUI.color * GUI.backgroundColor;
			if (st.background != null) DrawSliced(s.overflow.Add(position), st.background, s.border, bgCol);
			if (content == null) return;
			Rect inner = s.padding.Remove(position); inner.x += s.contentOffset.x; inner.y += s.contentOffset.y;
			Color cc = GUI.color * GUI.contentColor;
			if (content.image != null && s.imagePosition != ImagePosition.TextOnly)
			{
				float iw = content.image.width, ih = content.image.height;
				float sc = Math.Min(1f, Math.Min(inner.width / Math.Max(iw, 1), inner.height / Math.Max(ih, 1))); iw *= sc; ih *= sc;
				Vector2 p = Align(inner, new Vector2(iw, ih), s.alignment);
				if (s.imagePosition == ImagePosition.ImageLeft && !string.IsNullOrEmpty(content.text)) p.x = inner.x;
				DrawTex(new Rect(p.x, p.y, iw, ih), content.image, new Rect(0, 0, 1, 1), cc);
				if (s.imagePosition == ImagePosition.ImageLeft) { inner.xMin += iw; }
			}
			if (!string.IsNullOrEmpty(content.text) && s.imagePosition != ImagePosition.ImageOnly)
				DrawText(inner, content.text, s, new Color(tc.r * cc.r, tc.g * cc.g, tc.b * cc.b, tc.a * cc.a));
		}
		static Vector2 Align(Rect r, Vector2 size, TextAnchor a)
		{
			int h = (int)a % 3, v = (int)a / 3;
			return new Vector2(h == 0 ? r.x : h == 1 ? r.x + (r.width - size.x) * 0.5f : r.xMax - size.x, v == 0 ? r.y : v == 1 ? r.y + (r.height - size.y) * 0.5f : r.yMax - size.y);
		}

		// ------------------------------------------------------------ fonts / text
		static readonly Dictionary<Font, G.Font> s_Fonts = new();
		static G.Font s_Default;
		internal static G.Font GodotFont(GUIStyle s)
		{
			var f = s?.font ?? GUI.skin.font;
			if (f?.m_Godot != null) return f.m_Godot;
			return s_Default ??= G.ThemeDB.FallbackFont;
		}
		internal static int FontSize(GUIStyle s)
		{
			if (s != null && s.fontSize > 0) return s.fontSize;
			var f = s?.font ?? GUI.skin.font; return f != null && f.m_NativeSize > 0 ? f.m_NativeSize : 16;
		}
		internal static float LineHeight(GUIStyle s) => GodotFont(s).GetHeight(FontSize(s));
		static readonly Regex s_Tags = new(@"</?(b|i|color|size)(=[^>]*)?>", RegexOptions.IgnoreCase);
		internal static string Strip(GUIStyle s, string t) => s != null && s.richText ? s_Tags.Replace(t, "") : t;
		internal static Vector2 MeasureText(GUIStyle s, string text, float wrapWidth)
		{
			var f = GodotFont(s); int fs = FontSize(s); text = Strip(s, text ?? "");
			if (wrapWidth > 0 && s != null && s.wordWrap) { var v = f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, wrapWidth, fs, -1, G.TextServer.LineBreakFlag.WordBound | G.TextServer.LineBreakFlag.Mandatory); return new Vector2(v.X, v.Y); }
			var sz = f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, -1, fs); return new Vector2(sz.X, sz.Y);
		}

		// ------------------------------------------------------------ control behaviours
		internal static bool ButtonBehaviour(int id, Rect r, GUIContent content, GUIStyle style, bool on, out bool held)
		{
			var e = Event.current; held = false;
			if (!string.IsNullOrEmpty(NextControlName)) { s_Names[id] = NextControlName; NextControlName = ""; }
			switch (e.type)
			{
				case EventType.MouseDown:
					if (GUI.enabled && MouseOver(r) && e.button == 0) { GUIUtility.hotControl = id; e.Use(); }
					break;
				case EventType.MouseDrag:
					if (GUIUtility.hotControl == id) e.Use();
					break;
				case EventType.MouseUp:
					if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); if (MouseOver(r)) { GUI.changed = true; return true; } }
					break;
				case EventType.Repaint:
					DrawStyle(style, r, content, GUI.enabled && MouseOver(r) && (GUIUtility.hotControl == 0 || GUIUtility.hotControl == id), GUIUtility.hotControl == id, on, GUIUtility.keyboardControl == id);
					break;
			}
			held = GUIUtility.hotControl == id && MouseOver(r);
			return false;
		}
		internal static float Slider(Rect r, float value, float start, float end, GUIStyle slider, GUIStyle thumb, bool horiz)
		{
			int id = GUIUtility.GetControlID(FocusType.Native, r); var e = Event.current;
			float size = horiz ? (thumb.fixedWidth > 0 ? thumb.fixedWidth : 12) : (thumb.fixedHeight > 0 ? thumb.fixedHeight : 12);
			float len = (horiz ? r.width : r.height) - size;
			float t = Math.Abs(end - start) < 1e-9f ? 0 : (value - start) / (end - start);
			if (e.type == EventType.MouseDown && MouseOver(r) && GUI.enabled) { GUIUtility.hotControl = id; e.Use(); }
			if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && GUIUtility.hotControl == id)
			{
				float p = horiz ? e.mousePosition.x - r.x - size / 2 : e.mousePosition.y - r.y - size / 2;
				t = Mathf.Clamp01(p / Math.Max(len, 1e-5f)); value = start + (end - start) * t; GUI.changed = true; e.Use();
			}
			if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
			if (e.type == EventType.Repaint)
			{
				DrawStyle(slider, r, null, false, false, false, false);
				var tr = horiz ? new Rect(r.x + len * t, r.y, size, thumb.fixedHeight > 0 ? thumb.fixedHeight : r.height) : new Rect(r.x, r.y + len * t, thumb.fixedWidth > 0 ? thumb.fixedWidth : r.width, size);
				DrawStyle(thumb, tr, null, MouseOver(tr), GUIUtility.hotControl == id, false, false);
			}
			return value;
		}
		internal static float Scrollbar(Rect r, float value, float size, float start, float end, GUIStyle bg, GUIStyle thumb, bool horiz)
		{
			int id = GUIUtility.GetControlID(FocusType.Passive, r); var e = Event.current;
			float range = end - start; if (Math.Abs(range) < 1e-6f) range = 1f;
			float len = horiz ? r.width : r.height; float thumbLen = Math.Max(len * Mathf.Clamp01(size / Math.Abs(range)), 10f);
			float t = Mathf.Clamp01((value - start) / (range - size == 0 ? 1 : range - size));
			if (e.type == EventType.MouseDown && MouseOver(r)) { GUIUtility.hotControl = id; e.Use(); }
			if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && GUIUtility.hotControl == id)
			{
				float p = horiz ? e.mousePosition.x - r.x - thumbLen / 2 : e.mousePosition.y - r.y - thumbLen / 2;
				t = Mathf.Clamp01(p / Math.Max(len - thumbLen, 1e-5f)); value = start + t * (range - size); GUI.changed = true; e.Use();
			}
			if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
			if (e.type == EventType.Repaint)
			{
				DrawStyle(bg, r, null, false, false, false, false);
				var tr = horiz ? new Rect(r.x + (len - thumbLen) * t, r.y, thumbLen, r.height) : new Rect(r.x, r.y + (len - thumbLen) * t, r.width, thumbLen);
				DrawStyle(thumb, tr, null, false, GUIUtility.hotControl == id, false, false);
			}
			return value;
		}
		internal static string TextField(Rect r, string text, int maxLength, GUIStyle style, bool multiline, bool password, char mask = '*')
		{
			text ??= "";
			int id = GUIUtility.GetControlID(FocusType.Keyboard, r); var e = Event.current;
			if (!string.IsNullOrEmpty(NextControlName)) { s_Names[id] = NextControlName; NextControlName = ""; }
			if (s_FocusRequest != null && s_Names.TryGetValue(id, out var nm) && nm == s_FocusRequest) { GUIUtility.keyboardControl = id; s_FocusRequest = null; }
			if (GUIUtility.keyboardControl == id) FocusedName = s_Names.TryGetValue(id, out var fn) ? fn : "";
			switch (e.type)
			{
				case EventType.MouseDown:
					if (MouseOver(r) && GUI.enabled) { GUIUtility.keyboardControl = id; e.Use(); }
					break;
				case EventType.KeyDown:
					if (GUIUtility.keyboardControl != id || !GUI.enabled) break;
					if (e.keyCode == KeyCode.Backspace) { if (text.Length > 0) text = text.Substring(0, text.Length - 1); GUI.changed = true; e.Use(); }
					else if (e.control && e.keyCode == KeyCode.V) { text += GUIUtility.systemCopyBuffer; GUI.changed = true; e.Use(); }
					else if (e.control && e.keyCode == KeyCode.C) { GUIUtility.systemCopyBuffer = text; e.Use(); }
					else if (e.character == '\n') { if (multiline) { text += "\n"; GUI.changed = true; e.Use(); } }
					else if (e.character >= ' ') { text += e.character; GUI.changed = true; e.Use(); }
					if (maxLength >= 0 && text.Length > maxLength) text = text.Substring(0, maxLength);
					break;
				case EventType.Repaint:
					string shown = password ? new string(mask, text.Length) : text;
					bool focus = GUIUtility.keyboardControl == id;
					if (focus && (int)(Time.realtimeSinceStartup * 2) % 2 == 0) shown += "|";
					DrawStyle(style, r, GUIContent.Temp(shown), MouseOver(r), false, false, focus);
					break;
			}
			return text;
		}
		struct ScrollState { public Rect pos, view; public Vector2 scroll; public bool h, v; }
		static readonly Stack<ScrollState> s_Scroll = new();
		internal static Vector2 BeginScrollView(Rect position, Vector2 scroll, Rect view, bool alwaysH, bool alwaysV, GUIStyle hs, GUIStyle vs, GUIStyle bg)
		{
			bool needH = alwaysH || view.width > position.width, needV = alwaysV || view.height > position.height;
			float hh = needH ? (hs.fixedHeight > 0 ? hs.fixedHeight : 15) : 0, vw = needV ? (vs.fixedWidth > 0 ? vs.fixedWidth : 15) : 0;
			Rect clip = new Rect(position.x, position.y, position.width - vw, position.height - hh);
			if (Event.current.type == EventType.Repaint) DrawStyle(bg, position, null, false, false, false, false);
			if (needV) scroll.y = Scrollbar(new Rect(position.xMax - vw, position.y, vw, clip.height), scroll.y, clip.height, 0, view.height, vs, GUI.skin.verticalScrollbarThumb, false);
			if (needH) scroll.x = Scrollbar(new Rect(position.x, position.yMax - hh, clip.width, hh), scroll.x, clip.width, 0, view.width, hs, GUI.skin.horizontalScrollbarThumb, true);
			if (Event.current.type == EventType.ScrollWheel && MouseOver(position)) { scroll.y = Mathf.Clamp(scroll.y + Event.current.delta.y * 20f, 0, Math.Max(0, view.height - clip.height)); Event.current.Use(); }
			scroll.x = Mathf.Clamp(scroll.x, 0, Math.Max(0, view.width - clip.width)); scroll.y = Mathf.Clamp(scroll.y, 0, Math.Max(0, view.height - clip.height));
			s_Scroll.Push(new ScrollState { pos = position, view = view, scroll = scroll });
			PushClip(clip, scroll - new Vector2(view.x, view.y));
			return scroll;
		}
		internal static void EndScrollView(bool wheel) { PopClip(); if (s_Scroll.Count > 0) s_Scroll.Pop(); }

		// ------------------------------------------------------------ frame driver
		internal static List<MonoBehaviour> GuiBehaviours() => UnityRuntime.Behaviours.Where(b => b && b.isActiveAndEnabled && !b.gameObject.m_IsPrefabAsset && UnityRuntime.Method(b.GetType(), "OnGUI") != null).ToList();
		static void RunOnGUI(Event e)
		{
			var list = GuiBehaviours();
			// Unity draws lower GUI.depth on top: run highest depth first. Depth is set inside OnGUI; use previous frame's.
			foreach (var mb in list.OrderByDescending(b => s_Depth.TryGetValue(b, out var d) ? d : 0))
			{
				// Unity: useGUILayout = false means no Layout event for this MonoBehaviour (GUILayout controls inside it are not
				// laid out; Main sets it false at startup)
				if (e.type == EventType.Layout && !mb.useGUILayout) continue;
				Event.current = e; s_Clip.Clear(); GUI.matrix = Matrix4x4.identity; GUI.color = Color.white; GUI.backgroundColor = Color.white; GUI.contentColor = Color.white; GUI.enabled = true; GUI.depth = 0; GUI.changed = false;
				GUILayout.Begin();
				e.mousePosition = (Vector2)GUI.matrix.inverse.MultiplyPoint3x4(e.m_ScreenMouse);
				GUIUtility.ResetIds();
				if (CW.CWBoot.DebugMode && s_Seen.Add(mb)) Debug.Log($"[cw-debug] first OnGUI {mb.GetType().Name} enabled={mb.m_Enabled} t={Time.time:F2}");
				try { UnityRuntime.Method(mb.GetType(), "OnGUI").Invoke(mb, null); }
				catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is ExitGUIException) { }
				catch (System.Reflection.TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
				s_Depth[mb] = GUI.depth;
				if (e.type == EventType.Used && e.rawType != EventType.Repaint) break;
			}
		}
		static readonly Dictionary<MonoBehaviour, int> s_Depth = new();
		static readonly HashSet<MonoBehaviour> s_Seen = new();
		/// GUI.matrix changes inside OnGUI must also remap mouse coordinates: done lazily via MouseFor()
		internal static void ProcessFrame()
		{
			while (Input.s_GuiEvents.Count > 0)
			{
				var e = Input.s_GuiEvents.Dequeue(); e.rawType = e.type;
				RunOnGUI(new Event { type = EventType.Layout, m_ScreenMouse = e.m_ScreenMouse, mousePosition = e.m_ScreenMouse });
				RunOnGUI(e);
			}
			s_Cmds.Clear();
			var mouse = MouseScreen;
			RunOnGUI(new Event { type = EventType.Layout, m_ScreenMouse = mouse, rawType = EventType.Layout });
			RunOnGUI(new Event { type = EventType.Repaint, m_ScreenMouse = mouse, rawType = EventType.Repaint });
			s_Frame.Clear(); s_Frame.AddRange(s_Cmds);
			Canvas?.QueueRedraw();
		}

		// ------------------------------------------------------------ rendering in Godot
		internal static void Render(G.Control c)
		{
			foreach (var cmd in s_Frame)
			{
				var m = cmd.m;
				c.DrawSetTransformMatrix(new G.Transform2D(new G.Vector2(m.m00, m.m10), new G.Vector2(m.m01, m.m11), new G.Vector2(m.m03, m.m13)));
				switch (cmd)
				{
					case TexCmd t: DrawClippedTex(c, t.r, t.tex, t.uv, t.col, t.clip); break;
					case SliceCmd s: DrawSlicedTex(c, s.r, s.tex, s.border, s.col, s.clip); break;
					case TextCmd x: DrawTextCmd(c, x); break;
				}
			}
			c.DrawSetTransformMatrix(G.Transform2D.Identity);
		}
		static void DrawClippedTex(G.Control c, Rect r, Texture tex, Rect uv, Color col, Rect clip)
		{
			var gt = tex?.GodotTexture; if (gt == null || r.width == 0 || r.height == 0) return;
			Rect cr = Intersect(r, clip); if (cr.width <= 0 || cr.height <= 0) return;
			// Unity texCoords: origin bottom-left. Godot texture rects: top-left.
			float u0 = uv.x + (cr.x - r.x) / r.width * uv.width, u1 = uv.x + (cr.xMax - r.x) / r.width * uv.width;
			float v0 = uv.y + (1f - (cr.yMax - r.y) / r.height) * uv.height, v1 = uv.y + (1f - (cr.y - r.y) / r.height) * uv.height;
			float tw = gt.GetWidth(), th = gt.GetHeight();
			var src = new G.Rect2(u0 * tw, (1f - v1) * th, (u1 - u0) * tw, (v1 - v0) * th);
			c.DrawTextureRectRegion(gt, new G.Rect2(cr.x, cr.y, cr.width, cr.height), src, col.ToGodot());
		}
		static void DrawSlicedTex(G.Control c, Rect r, Texture tex, RectOffset b, Color col, Rect clip)
		{
			var gt = tex?.GodotTexture; if (gt == null) return;
			if (b == null || (b.left == 0 && b.right == 0 && b.top == 0 && b.bottom == 0)) { DrawClippedTex(c, r, tex, new Rect(0, 0, 1, 1), col, clip); return; }
			float tw = gt.GetWidth(), th = gt.GetHeight();
			float[] xs = { r.x, r.x + b.left, r.xMax - b.right, r.xMax }, ys = { r.y, r.y + b.top, r.yMax - b.bottom, r.yMax };
			float[] us = { 0, b.left / tw, 1 - b.right / tw, 1 }, vs = { 1, 1 - b.top / th, b.bottom / th, 0 };
			for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
			{
				var cell = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]); if (cell.width <= 0 || cell.height <= 0) continue;
				DrawClippedTex(c, cell, tex, new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]), col, clip);
			}
		}
		static readonly Regex s_Rich = new(@"<(/?)(b|i|color|size)(?:=([^>]*))?>", RegexOptions.IgnoreCase);
		static void DrawTextCmd(G.Control c, TextCmd x)
		{
			var s = x.style; var f = GodotFont(s); int fs = FontSize(s);
			string text = Strip(s, x.text);
			Rect r = x.r;
			bool wrap = s.wordWrap;
			var size = wrap ? f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, r.width, fs, -1, G.TextServer.LineBreakFlag.WordBound | G.TextServer.LineBreakFlag.Mandatory) : f.GetMultilineStringSize(text, G.HorizontalAlignment.Left, -1, fs);
			var p = Align(r, new Vector2(size.X, size.Y), s.alignment);
			var ha = (int)s.alignment % 3 == 0 ? G.HorizontalAlignment.Left : (int)s.alignment % 3 == 1 ? G.HorizontalAlignment.Center : G.HorizontalAlignment.Right;
			float ascent = f.GetAscent(fs);
			Color col = x.col;
			var m = s_Rich.Match(x.text);
			if (s.richText && m.Success)
			{
				var cm = Regex.Match(x.text, @"<color=([^>]*)>", RegexOptions.IgnoreCase);
				if (cm.Success && TryParseColor(cm.Groups[1].Value, out var cc)) col = new Color(cc.r, cc.g, cc.b, cc.a * x.col.a);
			}
			if (s.clipping == TextClipping.Clip || x.clip.width < 1e5f)
			{
				// vertical clip to the active group; horizontal overflow is clipped by drawing width
				if (p.y > x.clip.yMax || p.y + size.Y < x.clip.y) return;
			}
			if (wrap) c.DrawMultilineString(f, new G.Vector2(r.x, p.y + ascent), text, ha, r.width, fs, -1, col.ToGodot());
			else c.DrawMultilineString(f, new G.Vector2(ha == G.HorizontalAlignment.Left ? p.x : r.x, p.y + ascent), text, ha, ha == G.HorizontalAlignment.Left ? -1 : r.width, fs, -1, col.ToGodot());
		}
		static bool TryParseColor(string v, out Color c)
		{
			c = Color.white; v = v.Trim('"', '\'');
			if (v.StartsWith("#")) { var h = v.Substring(1); if (h.Length == 6) h += "ff"; if (h.Length == 8 && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out uint u)) { c = new Color((u >> 24 & 255) / 255f, (u >> 16 & 255) / 255f, (u >> 8 & 255) / 255f, (u & 255) / 255f); return true; } return false; }
			switch (v.ToLowerInvariant()) { case "red": c = Color.red; return true; case "green": c = new Color(0, 0.5f, 0); return true; case "blue": c = Color.blue; return true; case "white": c = Color.white; return true; case "black": c = Color.black; return true; case "yellow": c = new Color(1, 1, 0); return true; case "orange": c = new Color(1, 0.65f, 0); return true; case "grey": case "gray": c = new Color(0.5f, 0.5f, 0.5f); return true; }
			return false;
		}
	}

	internal sealed partial class GUICanvas : G.Control
	{
		public override void _Draw() => GUIRoot.Render(this);
	}

	// ---------------------------------------------------------------- GUILayout (compact; the game uses it in a few panels)
	public sealed class GUILayoutOption { internal int type; internal float value; internal GUILayoutOption(int t, float v) { type = t; value = v; } }
	public static class GUILayout
	{
		class Group { public Rect rect; public bool horizontal; public float cursor; }
		static readonly Stack<Group> s_Groups = new();
		internal static void Begin() { s_Groups.Clear(); s_Groups.Push(new Group { rect = new Rect(0, 0, Screen.width, Screen.height) }); }
		static Rect Next(GUIStyle style, GUIContent content, GUILayoutOption[] opts)
		{
			var g = s_Groups.Count > 0 ? s_Groups.Peek() : new Group { rect = new Rect(0, 0, Screen.width, Screen.height) };
			Vector2 sz = style != null && content != null ? style.CalcSize(content) : new Vector2(0, 0);
			float w = g.horizontal ? sz.x : g.rect.width, h = sz.y;
			foreach (var o in opts ?? Array.Empty<GUILayoutOption>()) { if (o.type == 0) w = o.value; else if (o.type == 1) h = o.value; else if (o.type == 2) w = Math.Max(w, o.value); else if (o.type == 3) h = Math.Max(h, o.value); else if (o.type == 4) w = Math.Min(w, o.value); else if (o.type == 5) h = Math.Min(h, o.value); }
			Rect r = g.horizontal ? new Rect(g.rect.x + g.cursor, g.rect.y, w, h) : new Rect(g.rect.x, g.rect.y + g.cursor, w, h);
			g.cursor += (g.horizontal ? w : h) + (style?.margin?.vertical ?? 0) * 0.5f;
			return r;
		}
		public static GUILayoutOption Width(float w) => new(0, w);
		public static GUILayoutOption Height(float h) => new(1, h);
		public static GUILayoutOption MinWidth(float w) => new(2, w);
		public static GUILayoutOption MinHeight(float h) => new(3, h);
		public static GUILayoutOption MaxWidth(float w) => new(4, w);
		public static GUILayoutOption MaxHeight(float h) => new(5, h);
		public static GUILayoutOption ExpandWidth(bool e) => new(6, e ? 1 : 0);
		public static GUILayoutOption ExpandHeight(bool e) => new(7, e ? 1 : 0);
		public static void Label(string text, params GUILayoutOption[] o) => GUI.Label(Next(GUI.skin.label, GUIContent.Temp(text), o), text);
		public static void Label(string text, GUIStyle style, params GUILayoutOption[] o) => GUI.Label(Next(style, GUIContent.Temp(text), o), text, style);
		public static void Label(Texture image, params GUILayoutOption[] o) => GUI.Label(Next(GUI.skin.label, GUIContent.Temp(image), o), image);
		public static void Label(GUIContent c, params GUILayoutOption[] o) => GUI.Label(Next(GUI.skin.label, c, o), c);
		public static void Label(GUIContent c, GUIStyle style, params GUILayoutOption[] o) => GUI.Label(Next(style, c, o), c, style);
		public static void Box(string text, params GUILayoutOption[] o) => GUI.Box(Next(GUI.skin.box, GUIContent.Temp(text), o), text);
		public static void Box(string text, GUIStyle style, params GUILayoutOption[] o) => GUI.Box(Next(style, GUIContent.Temp(text), o), text, style);
		public static bool Button(string text, params GUILayoutOption[] o) => GUI.Button(Next(GUI.skin.button, GUIContent.Temp(text), o), text);
		public static bool Button(string text, GUIStyle style, params GUILayoutOption[] o) => GUI.Button(Next(style, GUIContent.Temp(text), o), text, style);
		public static bool Button(Texture image, params GUILayoutOption[] o) => GUI.Button(Next(GUI.skin.button, GUIContent.Temp(image), o), image);
		public static bool Button(Texture image, GUIStyle style, params GUILayoutOption[] o) => GUI.Button(Next(style, GUIContent.Temp(image), o), image, style);
		public static bool Toggle(bool v, string text, params GUILayoutOption[] o) => GUI.Toggle(Next(GUI.skin.toggle, GUIContent.Temp(text), o), v, text);
		public static bool Toggle(bool v, string text, GUIStyle style, params GUILayoutOption[] o) => GUI.Toggle(Next(style, GUIContent.Temp(text), o), v, text, style);
		public static string TextField(string text, params GUILayoutOption[] o) => GUI.TextField(Next(GUI.skin.textField, GUIContent.Temp(text), o), text);
		public static string TextField(string text, int maxLength, params GUILayoutOption[] o) => GUI.TextField(Next(GUI.skin.textField, GUIContent.Temp(text), o), text, maxLength);
		public static string TextField(string text, GUIStyle style, params GUILayoutOption[] o) => GUI.TextField(Next(style, GUIContent.Temp(text), o), text, style);
		public static string TextArea(string text, params GUILayoutOption[] o) => GUI.TextArea(Next(GUI.skin.textArea, GUIContent.Temp(text), o), text);
		public static float HorizontalSlider(float v, float l, float r, params GUILayoutOption[] o) => GUI.HorizontalSlider(Next(GUI.skin.horizontalSlider, GUIContent.Temp(""), o), v, l, r);
		public static int Toolbar(int sel, string[] texts, params GUILayoutOption[] o) => GUI.Toolbar(Next(GUI.skin.button, GUIContent.Temp(texts.FirstOrDefault() ?? ""), o), sel, texts);
		public static void Space(float pixels) { if (s_Groups.Count > 0) s_Groups.Peek().cursor += pixels; }
		public static void FlexibleSpace() { }
		public static void BeginHorizontal(params GUILayoutOption[] o) => Push(true, null);
		public static void BeginHorizontal(GUIStyle style, params GUILayoutOption[] o) => Push(true, style);
		public static void BeginHorizontal(string text, GUIStyle style, params GUILayoutOption[] o) => Push(true, style);
		public static void EndHorizontal() => Pop();
		public static void BeginVertical(params GUILayoutOption[] o) => Push(false, null);
		public static void BeginVertical(GUIStyle style, params GUILayoutOption[] o) => Push(false, style);
		public static void BeginVertical(string text, GUIStyle style, params GUILayoutOption[] o) => Push(false, style);
		public static void EndVertical() => Pop();
		public static void BeginArea(Rect screenRect) { s_Groups.Push(new Group { rect = screenRect }); }
		public static void BeginArea(Rect screenRect, string text) => BeginArea(screenRect);
		public static void BeginArea(Rect screenRect, GUIStyle style) => BeginArea(screenRect);
		public static void BeginArea(Rect screenRect, string text, GUIStyle style) => BeginArea(screenRect);
		public static void EndArea() { if (s_Groups.Count > 1) s_Groups.Pop(); }
		public static Vector2 BeginScrollView(Vector2 scrollPosition, params GUILayoutOption[] o) { Push(false, null); return scrollPosition; }
		public static Vector2 BeginScrollView(Vector2 scrollPosition, GUIStyle style, params GUILayoutOption[] o) { Push(false, style); return scrollPosition; }
		public static Vector2 BeginScrollView(Vector2 scrollPosition, bool alwaysShowHorizontal, bool alwaysShowVertical, params GUILayoutOption[] o) { Push(false, null); return scrollPosition; }
		public static void EndScrollView() => Pop();
		public static Rect Window(int id, Rect screenRect, GUI.WindowFunction func, string text, params GUILayoutOption[] o) => GUI.Window(id, screenRect, func, text);
		static void Push(bool horiz, GUIStyle style)
		{
			var parent = s_Groups.Count > 0 ? s_Groups.Peek() : new Group { rect = new Rect(0, 0, Screen.width, Screen.height) };
			Rect r = parent.horizontal ? new Rect(parent.rect.x + parent.cursor, parent.rect.y, parent.rect.width - parent.cursor, parent.rect.height) : new Rect(parent.rect.x, parent.rect.y + parent.cursor, parent.rect.width, parent.rect.height - parent.cursor);
			s_Groups.Push(new Group { rect = r, horizontal = horiz });
		}
		static void Pop()
		{
			if (s_Groups.Count <= 1) return;
			var g = s_Groups.Pop(); var p = s_Groups.Peek();
			p.cursor += g.horizontal ? (p.horizontal ? g.cursor : 22f) : (p.horizontal ? 100f : g.cursor);
		}
	}
}
