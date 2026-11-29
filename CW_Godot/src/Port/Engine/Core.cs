using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CW.Port
{

	public enum LogType { Error = 0, Assert = 1, Warning = 2, Log = 3, Exception = 4 }

	public enum RuntimePlatform { OSXEditor = 0, OSXPlayer = 1, WindowsPlayer = 2, OSXWebPlayer = 3, OSXDashboardPlayer = 4, WindowsWebPlayer = 5, WindowsEditor = 7, IPhonePlayer = 8, PS3 = 9, XBOX360 = 10, Android = 11, NaCl = 12, LinuxPlayer = 13, FlashPlayer = 15 }
	public enum ThreadPriority { Low = 0, BelowNormal = 1, Normal = 2, High = 4 }
	public enum SystemLanguage { Afrikaans, Arabic, Basque, Belarusian, Bulgarian, Catalan, Chinese, Czech, Danish, Dutch, English, Estonian, Faroese, Finnish, French, German, Greek, Hebrew, Hugarian, Icelandic, Indonesian, Italian, Japanese, Korean, Latvian, Lithuanian, Norwegian, Polish, Portuguese, Romanian, Russian, SerboCroatian, Slovak, Slovenian, Spanish, Swedish, Thai, Turkish, Ukrainian, Vietnamese, Unknown, Hungarian = Hugarian }

	public struct Resolution { public int width; public int height; public int refreshRate; }

	public enum SleepTimeout { NeverSleep = -1, SystemSetting = -2 }

	// ---------------------------------------------------------------- attributes (editor-only in Unity; metadata here)
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)] public sealed class AddComponentMenu : Attribute { public AddComponentMenu(string menuName) { } public AddComponentMenu(string menuName, int order) { } }
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)] public sealed class RequireComponent : Attribute { public Type m_Type0, m_Type1, m_Type2; public RequireComponent(Type t) { m_Type0 = t; } public RequireComponent(Type t, Type t2) { m_Type0 = t; m_Type1 = t2; } public RequireComponent(Type t, Type t2, Type t3) { m_Type0 = t; m_Type1 = t2; m_Type2 = t3; } }
	[AttributeUsage(AttributeTargets.Class)] public sealed class ExecuteInEditMode : Attribute { }
	[AttributeUsage(AttributeTargets.Class)] public sealed class DisallowMultipleComponent : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public sealed class HideInInspector : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
	[AttributeUsage(AttributeTargets.Method)] public sealed class RPC : Attribute { }
	[AttributeUsage(AttributeTargets.Method)] public sealed class ContextMenu : Attribute { public ContextMenu(string name) { } }
	[AttributeUsage(AttributeTargets.Method)] public sealed class ImageEffectOpaque : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public abstract class PropertyAttribute : Attribute { }
	[AttributeUsage(AttributeTargets.Field)] public sealed class RangeAttribute : PropertyAttribute { public readonly float min, max; public RangeAttribute(float min, float max) { this.min = min; this.max = max; } }
	[AttributeUsage(AttributeTargets.Field)] public sealed class MultilineAttribute : PropertyAttribute { public MultilineAttribute() { } public MultilineAttribute(int lines) { } }
	[AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute : PropertyAttribute { public TooltipAttribute(string t) { } }

	// ---------------------------------------------------------------- misc enums used by the game
	public enum FogMode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }
	public enum LightmapsMode { Single = 0, Dual = 1, Directional = 2 }
	public enum AnisotropicFiltering { Disable = 0, Enable = 1, ForceEnable = 2 }
	public enum WrapMode { Once = 1, Loop = 2, PingPong = 4, Default = 0, ClampForever = 8, Clamp = 1 }
	public enum AnimationBlendMode { Blend = 0, Additive = 1 }
	public enum PlayMode { StopSameLayer = 0, StopAll = 4 }
	public enum QueueMode { CompleteOthers = 0, PlayNow = 2 }
	public enum RenderTextureFormat { ARGB32 = 0, Depth = 1, ARGBHalf = 2, RGB565 = 4, ARGB4444 = 5, ARGB1555 = 6, Default = 7, DefaultHDR = 9, RFloat = 14, RHalf = 15 }
	public enum DepthTextureMode { None = 0, Depth = 1, DepthNormals = 2 }

	/// Unity KeyCode, exact numeric values (key binds are stored as these ints).
	public enum KeyCode
	{
		None = 0, Backspace = 8, Delete = 127, Tab = 9, Clear = 12, Return = 13, Pause = 19, Escape = 27, Space = 32,
		Keypad0 = 256, Keypad1 = 257, Keypad2 = 258, Keypad3 = 259, Keypad4 = 260, Keypad5 = 261, Keypad6 = 262, Keypad7 = 263, Keypad8 = 264, Keypad9 = 265,
		KeypadPeriod = 266, KeypadDivide = 267, KeypadMultiply = 268, KeypadMinus = 269, KeypadPlus = 270, KeypadEnter = 271, KeypadEquals = 272,
		UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276, Insert = 277, Home = 278, End = 279, PageUp = 280, PageDown = 281,
		F1 = 282, F2 = 283, F3 = 284, F4 = 285, F5 = 286, F6 = 287, F7 = 288, F8 = 289, F9 = 290, F10 = 291, F11 = 292, F12 = 293, F13 = 294, F14 = 295, F15 = 296,
		Alpha0 = 48, Alpha1 = 49, Alpha2 = 50, Alpha3 = 51, Alpha4 = 52, Alpha5 = 53, Alpha6 = 54, Alpha7 = 55, Alpha8 = 56, Alpha9 = 57,
		Exclaim = 33, DoubleQuote = 34, Hash = 35, Dollar = 36, Ampersand = 38, Quote = 39, LeftParen = 40, RightParen = 41, Asterisk = 42, Plus = 43, Comma = 44, Minus = 45, Period = 46, Slash = 47,
		Colon = 58, Semicolon = 59, Less = 60, Equals = 61, Greater = 62, Question = 63, At = 64, LeftBracket = 91, Backslash = 92, RightBracket = 93, Caret = 94, Underscore = 95, BackQuote = 96,
		A = 97, B = 98, C = 99, D = 100, E = 101, F = 102, G = 103, H = 104, I = 105, J = 106, K = 107, L = 108, M = 109, N = 110, O = 111, P = 112, Q = 113, R = 114, S = 115, T = 116, U = 117, V = 118, W = 119, X = 120, Y = 121, Z = 122,
		Numlock = 300, CapsLock = 301, ScrollLock = 302, RightShift = 303, LeftShift = 304, RightControl = 305, LeftControl = 306, RightAlt = 307, LeftAlt = 308,
		LeftCommand = 310, LeftApple = 310, LeftWindows = 311, RightCommand = 309, RightApple = 309, RightWindows = 312, AltGr = 313, Help = 315, Print = 316, SysReq = 317, Break = 318, Menu = 319,
		Mouse0 = 323, Mouse1 = 324, Mouse2 = 325, Mouse3 = 326, Mouse4 = 327, Mouse5 = 328, Mouse6 = 329,
		JoystickButton0 = 330, JoystickButton1 = 331, JoystickButton2 = 332, JoystickButton3 = 333, JoystickButton4 = 334, JoystickButton5 = 335, JoystickButton6 = 336, JoystickButton7 = 337,
		JoystickButton8 = 338, JoystickButton9 = 339, JoystickButton10 = 340, JoystickButton11 = 341, JoystickButton12 = 342, JoystickButton13 = 343, JoystickButton14 = 344, JoystickButton15 = 345,
		JoystickButton16 = 346, JoystickButton17 = 347, JoystickButton18 = 348, JoystickButton19 = 349
	}
}
