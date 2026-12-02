using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
using CW.Port;
using CW.UI;
	/// Unity Input semantics for the game (phase 5.6): key/mouse state from NativeInput, InputManager axes, mouse position.
	public static class GameInput
	{
		static Vector2 s_MouseDelta, s_MouseDeltaFrame, s_Scroll, s_ScrollFrame;
		static Vector3 s_MousePos;
		static string s_InputString = "", s_InputStringFrame = "";
		public static bool imeIsSelected => false;
		public static string compositionString => "";
		public static IMECompositionMode imeCompositionMode { get; set; }
		public static Vector2 compositionCursorPos { get; set; }
		public static bool multiTouchEnabled { get; set; }
		public static Vector3 acceleration => Vector3.zero;
		public static int touchCount => 0;
		public static bool eatKeyPressOnTextFieldFocus { get; set; } = true;

		// key and mouse-button state: Godot's input system (NativeInput, InputMap actions)
		public static bool GetKey(KeyCode key) => NativeInput.Held(key);
		public static bool GetKeyDown(KeyCode key) => NativeInput.Down(key);
		public static bool GetKeyUp(KeyCode key) => NativeInput.Up(key);
		public static bool GetKey(string name) => GetKey(KeyFromName(name));
		public static bool GetKeyDown(string name) => GetKeyDown(KeyFromName(name));
		public static bool GetKeyUp(string name) => GetKeyUp(KeyFromName(name));
		public static bool GetMouseButton(int button) => GetKey(KeyCode.Mouse0 + button);
		public static bool GetMouseButtonDown(int button) => GetKeyDown(KeyCode.Mouse0 + button);
		public static bool GetMouseButtonUp(int button) => GetKeyUp(KeyCode.Mouse0 + button);
		public static bool anyKey => NativeInput.AnyHeld();
		public static bool anyKeyDown => false;   // not used by the game
		public static string inputString => s_InputStringFrame;
		/// Unity: screen pixels, origin bottom-left
		public static Vector3 mousePosition => s_MousePos;
		public static Vector2 mouseScrollDelta => s_ScrollFrame;
		public static void ResetInputAxes() { s_MouseDeltaFrame = Vector2.zero; }   // not used by the game

		// InputManager axes (ProjectSettings/InputManager.asset)
		// perf: by name (the first axis of that name, as the linear search found), rebuilt if the list grows
		static readonly Dictionary<string, Dictionary<string, string>> s_AxisByName = new();
		static int s_AxisByNameCount = -1;
		static Dictionary<string, string> Axis(string name)
		{
			var axes = ProjectSettingsData.InputAxes;
			if (s_AxisByNameCount != axes.Count)
			{
				s_AxisByName.Clear();
				foreach (var a in axes) if (a.TryGetValue("m_Name", out var n) && n != null) s_AxisByName.TryAdd(n, a);
				s_AxisByNameCount = axes.Count;
			}
			return name != null && s_AxisByName.TryGetValue(name, out var r) ? r : null;
		}
		/// key axes: Unity's smoothed value (sensitivity/gravity/snap, NativeInput); mouse axes as GetAxisRaw
		public static float GetAxis(string axisName)
		{
			var a = Axis(axisName); if (a == null) throw new ArgumentException($"Input Axis {axisName} is not setup.");
			if (a.GetValueOrDefault("type", "0") != "0") return GetAxisRaw(axisName);
			float v = NativeInput.KeyAxis(a);
			return a.GetValueOrDefault("invert", "0") == "1" ? -v : v;
		}
		public static float GetAxisRaw(string axisName)
		{
			var a = Axis(axisName); if (a == null) throw new ArgumentException($"Input Axis {axisName} is not setup.");
			float sens = NativeInput.ParseF(a.GetValueOrDefault("sensitivity", "1"));   // HOTSPOTS H29: memoised parses
			bool inv = a.GetValueOrDefault("invert", "0") == "1";
			int type = NativeInput.ParseI(a.GetValueOrDefault("type", "0")); int axis = NativeInput.ParseI(a.GetValueOrDefault("axis", "0"));
			float v = 0f;
			if (type == 1) v = axis == 0 ? s_MouseDeltaFrame.x : axis == 1 ? s_MouseDeltaFrame.y : s_ScrollFrame.y; // mouse movement: pixels * sensitivity
			else if (type == 0)
			{
				v = NativeInput.KeyAxisRaw(a);   // Godot.Input.GetAxis of the axis' InputMap actions
				return inv ? -v : v;
			}
			v *= sens;
			return inv ? -v : v;
		}
		static bool IsHeld(string btn) => !string.IsNullOrEmpty(btn) && GetKey(KeyFromName(btn));
		public static bool GetButton(string buttonName) { var a = Axis(buttonName); return a != null && (IsHeld(a.GetValueOrDefault("positiveButton")) || IsHeld(a.GetValueOrDefault("altPositiveButton"))); }
		public static bool GetButtonDown(string buttonName) { var a = Axis(buttonName); return a != null && (GetKeyDown(KeyFromName(a.GetValueOrDefault("positiveButton", ""))) || GetKeyDown(KeyFromName(a.GetValueOrDefault("altPositiveButton", "")))); }
		public static bool GetButtonUp(string buttonName) { var a = Axis(buttonName); return a != null && (GetKeyUp(KeyFromName(a.GetValueOrDefault("positiveButton", ""))) || GetKeyUp(KeyFromName(a.GetValueOrDefault("altPositiveButton", "")))); }
		public static string[] GetJoystickNames() => Array.Empty<string>();

		/// Unity key names ("a", "left shift", "mouse 0", "space", "[1]" ...)
		internal static KeyCode KeyFromName(string n)
		{
			if (string.IsNullOrEmpty(n)) return KeyCode.None;
			n = n.Trim().ToLowerInvariant();
			if (n.Length == 1) { char ch = n[0]; if (ch >= 'a' && ch <= 'z') return (KeyCode)ch; if (ch >= '0' && ch <= '9') return KeyCode.Alpha0 + (ch - '0'); return (KeyCode)ch; }
			if (n.StartsWith("mouse ")) return KeyCode.Mouse0 + int.Parse(n.Substring(6));
			if (n.StartsWith("[") && n.EndsWith("]")) { var k = n.Substring(1, n.Length - 2); if (k.Length == 1 && char.IsDigit(k[0])) return KeyCode.Keypad0 + (k[0] - '0'); return k switch { "." => KeyCode.KeypadPeriod, "/" => KeyCode.KeypadDivide, "*" => KeyCode.KeypadMultiply, "-" => KeyCode.KeypadMinus, "+" => KeyCode.KeypadPlus, "enter" => KeyCode.KeypadEnter, "equals" => KeyCode.KeypadEquals, _ => KeyCode.None }; }
			if (n.Length >= 2 && n[0] == 'f' && int.TryParse(n.Substring(1), out int f)) return KeyCode.F1 + (f - 1);
			return n switch
			{
				"space" => KeyCode.Space, "backspace" => KeyCode.Backspace, "tab" => KeyCode.Tab, "return" or "enter" => KeyCode.Return, "escape" => KeyCode.Escape, "delete" => KeyCode.Delete,
				"up" => KeyCode.UpArrow, "down" => KeyCode.DownArrow, "left" => KeyCode.LeftArrow, "right" => KeyCode.RightArrow, "insert" => KeyCode.Insert, "home" => KeyCode.Home, "end" => KeyCode.End,
				"page up" => KeyCode.PageUp, "page down" => KeyCode.PageDown, "left shift" => KeyCode.LeftShift, "right shift" => KeyCode.RightShift, "left ctrl" => KeyCode.LeftControl, "right ctrl" => KeyCode.RightControl,
				"left alt" => KeyCode.LeftAlt, "right alt" => KeyCode.RightAlt, "left cmd" => KeyCode.LeftCommand, "right cmd" => KeyCode.RightCommand, "caps lock" => KeyCode.CapsLock, "numlock" => KeyCode.Numlock, "pause" => KeyCode.Pause,
				_ => KeyCode.None
			};
		}

		// ------------------------------------------------------------ fed by the Godot bridge
		internal static KeyCode FromGodot(G.Key k)
		{
			if (k >= G.Key.A && k <= G.Key.Z) return (KeyCode)((int)KeyCode.A + (k - G.Key.A));
			if (k >= G.Key.Key0 && k <= G.Key.Key9) return (KeyCode)((int)KeyCode.Alpha0 + (k - G.Key.Key0));
			if (k >= G.Key.Kp0 && k <= G.Key.Kp9) return (KeyCode)((int)KeyCode.Keypad0 + (k - G.Key.Kp0));
			if (k >= G.Key.F1 && k <= G.Key.F15) return (KeyCode)((int)KeyCode.F1 + (k - G.Key.F1));
			return k switch
			{
				G.Key.Space => KeyCode.Space, G.Key.Escape => KeyCode.Escape, G.Key.Enter => KeyCode.Return, G.Key.KpEnter => KeyCode.KeypadEnter, G.Key.Tab => KeyCode.Tab, G.Key.Backspace => KeyCode.Backspace,
				G.Key.Delete => KeyCode.Delete, G.Key.Insert => KeyCode.Insert, G.Key.Home => KeyCode.Home, G.Key.End => KeyCode.End, G.Key.Pageup => KeyCode.PageUp, G.Key.Pagedown => KeyCode.PageDown,
				G.Key.Up => KeyCode.UpArrow, G.Key.Down => KeyCode.DownArrow, G.Key.Left => KeyCode.LeftArrow, G.Key.Right => KeyCode.RightArrow,
				G.Key.Shift => KeyCode.LeftShift, G.Key.Ctrl => KeyCode.LeftControl, G.Key.Alt => KeyCode.LeftAlt, G.Key.Capslock => KeyCode.CapsLock, G.Key.Numlock => KeyCode.Numlock, G.Key.Pause => KeyCode.Pause,
				G.Key.Minus => KeyCode.Minus, G.Key.Equal => KeyCode.Equals, G.Key.Bracketleft => KeyCode.LeftBracket, G.Key.Bracketright => KeyCode.RightBracket, G.Key.Backslash => KeyCode.Backslash,
				G.Key.Semicolon => KeyCode.Semicolon, G.Key.Apostrophe => KeyCode.Quote, G.Key.Comma => KeyCode.Comma, G.Key.Period => KeyCode.Period, G.Key.Slash => KeyCode.Slash, G.Key.Quoteleft => KeyCode.BackQuote,
				G.Key.KpPeriod => KeyCode.KeypadPeriod, G.Key.KpDivide => KeyCode.KeypadDivide, G.Key.KpMultiply => KeyCode.KeypadMultiply, G.Key.KpSubtract => KeyCode.KeypadMinus, G.Key.KpAdd => KeyCode.KeypadPlus,
				_ => KeyCode.None
			};
		}
		internal static void HandleGodotEvent(G.InputEvent e)
		{
			switch (e)
			{
				case G.InputEventKey k when !k.Echo || k.Pressed:
				{
					var kc = FromGodot(k.PhysicalKeycode != G.Key.None ? k.PhysicalKeycode : k.Keycode);
					if (k.Location == G.KeyLocation.Right) kc = kc switch { KeyCode.LeftShift => KeyCode.RightShift, KeyCode.LeftControl => KeyCode.RightControl, KeyCode.LeftAlt => KeyCode.RightAlt, _ => kc };
					if (kc != KeyCode.None && !k.Echo) NativeInput.OnEvent(kc, k.Pressed);
					if (k.Pressed && k.Unicode >= 32 && k.Unicode != 127) s_InputString += char.ConvertFromUtf32((int)k.Unicode);
					else if (k.Pressed && kc == KeyCode.Backspace) s_InputString += "\b";
					else if (k.Pressed && (kc == KeyCode.Return || kc == KeyCode.KeypadEnter)) s_InputString += "\n";
					break;
				}
				case G.InputEventMouseButton mb:
				{
					if (mb.ButtonIndex == G.MouseButton.WheelUp && mb.Pressed) { s_Scroll.y += 1f; break; }
					if (mb.ButtonIndex == G.MouseButton.WheelDown && mb.Pressed) { s_Scroll.y -= 1f; break; }
					int idx = mb.ButtonIndex switch { G.MouseButton.Left => 0, G.MouseButton.Right => 1, G.MouseButton.Middle => 2, G.MouseButton.Xbutton1 => 3, G.MouseButton.Xbutton2 => 4, _ => -1 };
					if (idx >= 0) NativeInput.OnEvent(KeyCode.Mouse0 + idx, mb.Pressed);
					SetMouse(mb.Position);
					break;
				}
				case G.InputEventMouseMotion mm:
				{
					// Unity mouse axis delta: pixels, +y up
					s_MouseDelta += new Vector2(mm.ScreenRelative.X, -mm.ScreenRelative.Y);
					SetMouse(mm.Position);
					break;
				}
			}
		}
		static void SetMouse(G.Vector2 p) => s_MousePos = new Vector3(p.X, CW.Port.Display.height - p.Y, 0f);
		/// called at the start of a frame (before Update): publish accumulated input
		internal static void BeginFrame() { NativeInput.UpdateAxes(ProjectSettingsData.InputAxes, CW.Port.GameTime.deltaTime); s_MouseDeltaFrame = s_MouseDelta; s_MouseDelta = Vector2.zero; s_ScrollFrame = s_Scroll; s_Scroll = Vector2.zero; s_InputStringFrame = s_InputString; s_InputString = ""; }
		internal static void EndFrame() { NativeInput.EndFrame(); }
	}
}
