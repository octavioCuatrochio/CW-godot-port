using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace UnityEngine
{
	public static class Time
	{
		public static float time { get; internal set; }
		public static float deltaTime { get; internal set; } = 0.02f;
		public static float unscaledDeltaTime { get; internal set; }
		public static float unscaledTime { get; internal set; }
		public static float fixedUnscaledTime { get; internal set; }
		public static float fixedUnscaledDeltaTime => fixedDeltaTime;
		public static float realtimeSinceStartup => (float)(System.Diagnostics.Stopwatch.GetTimestamp() - s_Start) / System.Diagnostics.Stopwatch.Frequency;
		public static float timeSinceLevelLoad => time - s_LevelLoad;
		public static float fixedTime { get; internal set; }
		public static float fixedDeltaTime { get; set; } = 0.02f;   // Unity default TimeManager
		public static float maximumDeltaTime { get; set; } = 0.3333333f;
		public static float smoothDeltaTime => deltaTime;
		public static float timeScale { get; set; } = 1f;
		public static int frameCount { get; internal set; }
		public static int renderedFrameCount => frameCount;
		static int s_CaptureFramerate;
		/// Unity: captureFramerate also paces rendering at that rate; 0 = no cap.
		public static int captureFramerate { get => s_CaptureFramerate; set { s_CaptureFramerate = value; Godot.Engine.MaxFps = value > 0 ? value : 0; } }
		internal static bool inFixedTimeStep;
		static readonly long s_Start = System.Diagnostics.Stopwatch.GetTimestamp();
		static float s_LevelLoad;
		internal static void LevelLoaded() => s_LevelLoad = time;
		internal static void Advance(float realDelta)
		{
			unscaledDeltaTime = realDelta;
			// Time.captureFramerate: the player runs at that frame rate and deltaTime is exactly 1/captureFramerate
			unscaledTime += realDelta;
			float d = (captureFramerate > 0 ? 1f / captureFramerate : Math.Min(realDelta, maximumDeltaTime)) * timeScale;
			deltaTime = d; time += d; frameCount++;
		}
	}

	public enum LogType { Error = 0, Assert = 1, Warning = 2, Log = 3, Exception = 4 }
	public static class Debug
	{
		public static bool isDebugBuild => true;

		// Unity captures the stack at the call site. Skip this wrapper method itself so the trace
		// points at the game code that called Debug.Log*, mirroring Unity's behaviour.
		static string CaptureStackTrace() => new StackTrace(1, true).ToString();

		public static void Log(object message) { LogInternal(message?.ToString() ?? "Null", LogType.Log, null); }
		public static void Log(object message, Object context) => Log(message);
		public static void LogWarning(object message) => LogInternal(message?.ToString() ?? "Null", LogType.Warning, null);
		public static void LogWarning(object message, Object context) => LogWarning(message);
		public static void LogError(object message) => LogInternal(message?.ToString() ?? "Null", LogType.Error, null);
		public static void LogError(object message, Object context) => LogError(message);
		public static void LogException(Exception exception) => LogInternal(exception?.ToString() ?? "Null", LogType.Exception, exception);
		public static void LogException(Exception exception, Object context) => LogException(exception);

		static void LogInternal(string condition, LogType type, Exception exception)
		{
			var stackTrace = exception != null ? exception.StackTrace : CaptureStackTrace();
			Application.InvokeLogCallback(condition, stackTrace ?? "", type);
			switch (type)
			{
				case LogType.Error:
				case LogType.Exception:
					Godot.GD.PushError(condition);
					break;
				case LogType.Warning:
					Godot.GD.PushWarning(condition);
					break;
				default:
					Godot.GD.Print(condition);
					break;
			}
		}
		public static void DrawLine(Vector3 start, Vector3 end, Color color = default, float duration = 0f, bool depthTest = true) { }
		public static void DrawRay(Vector3 start, Vector3 dir, Color color = default, float duration = 0f, bool depthTest = true) { }
		public static void Break() { }
	}

	public enum RuntimePlatform { OSXEditor = 0, OSXPlayer = 1, WindowsPlayer = 2, OSXWebPlayer = 3, OSXDashboardPlayer = 4, WindowsWebPlayer = 5, WindowsEditor = 7, IPhonePlayer = 8, PS3 = 9, XBOX360 = 10, Android = 11, NaCl = 12, LinuxPlayer = 13, FlashPlayer = 15 }
	public enum ThreadPriority { Low = 0, BelowNormal = 1, Normal = 2, High = 4 }
	public enum SystemLanguage { Afrikaans, Arabic, Basque, Belarusian, Bulgarian, Catalan, Chinese, Czech, Danish, Dutch, English, Estonian, Faroese, Finnish, French, German, Greek, Hebrew, Hugarian, Icelandic, Indonesian, Italian, Japanese, Korean, Latvian, Lithuanian, Norwegian, Polish, Portuguese, Romanian, Russian, SerboCroatian, Slovak, Slovenian, Spanish, Swedish, Thai, Turkish, Ukrainian, Vietnamese, Unknown, Hungarian = Hugarian }
	public static class Application
	{
		public delegate void LogCallback(string condition, string stackTrace, LogType type);
		public static string dataPath { get { var p = Godot.OS.GetUserDataDir() + "/CWClient_Data"; System.IO.Directory.CreateDirectory(p); return p; } }
		public static string persistentDataPath => Godot.OS.GetUserDataDir();
		public static string temporaryCachePath => Godot.OS.GetUserDataDir() + "/cache";
		public static string streamingAssetsPath => dataPath + "StreamingAssets";
		public static string absoluteURL => "file://" + dataPath;
		public static string srcValue => "";
		public static RuntimePlatform platform => RuntimePlatform.WindowsPlayer;
		public static bool isEditor => false;
		public static bool isWebPlayer => false;
		public static bool isPlaying => true;
		public static bool isLoadingLevel { get; internal set; }
		public static bool runInBackground { get; set; } = true;
		public static bool isPlayer => true;
		public static string unityVersion => "4.1.5f1";
		public static int targetFrameRate { get => Godot.Engine.MaxFps; set => Godot.Engine.MaxFps = Math.Max(0, value); }
		public static ThreadPriority backgroundLoadingPriority { get; set; }
		public static SystemLanguage systemLanguage => SystemLanguage.English;
		public static int loadedLevel { get; internal set; }
		public static string loadedLevelName { get; internal set; } = "";
		public static int levelCount => SceneManagerShim.LevelCount;
		public static bool genuine => true;
		public static bool genuineCheckAvailable => false;
		public static event LogCallback logMessageReceived;
		public static void RegisterLogCallback(LogCallback handler) { logMessageReceived += handler; }
		public static void RegisterLogCallbackThreaded(LogCallback handler) { logMessageReceived += handler; }
		// Invoked by Debug so Log* can raise the event from outside the Application type (events are
		// only +=/-= outside their declaring class).
		internal static void InvokeLogCallback(string condition, string stackTrace, LogType type) {
			var handler = logMessageReceived;
			if (handler != null) handler(condition, stackTrace, type);
		}
		public static void Quit() => UnityRuntime.QuitRequested = true;   // Unity quits after the current frame (CWBoot)
		public static void OpenURL(string url) => Godot.OS.ShellOpen(url);
		public static void ExternalCall(string functionName, params object[] args) { }
		public static void ExternalEval(string script) { }
		public static void CaptureScreenshot(string filename)
		{
			try
			{
				// Unity writes a PNG of the back buffer; path relative to the player's working directory.
				var img = ImageEffects.ScreenImage();
				if (img == null) return;
				img.Convert(Godot.Image.Format.Rgba8);
				System.IO.File.WriteAllBytes(filename, img.SavePngToBuffer());
			}
			catch { }
		}
		public static void LoadLevel(int index) => SceneManagerShim.LoadLevel(index, false);
		public static void LoadLevel(string name) => SceneManagerShim.LoadLevel(name, false);
		public static void LoadLevelAdditive(string name) => SceneManagerShim.LoadLevel(name, true);
		public static void LoadLevelAdditive(int index) => SceneManagerShim.LoadLevel(index, true);
		public static AsyncOperation LoadLevelAsync(string name) => SceneManagerShim.LoadLevel(name, false);
		public static AsyncOperation LoadLevelAsync(int index) => SceneManagerShim.LoadLevel(index, false);
		public static AsyncOperation LoadLevelAdditiveAsync(string name) => SceneManagerShim.LoadLevel(name, true);
		public static AsyncOperation LoadLevelAdditiveAsync(int index) => SceneManagerShim.LoadLevel(index, true);
		public static bool CanStreamedLevelBeLoaded(string levelName) => SceneManagerShim.Exists(levelName);
		public static bool CanStreamedLevelBeLoaded(int index) => index < levelCount;
		public static float GetStreamProgressForLevel(string levelName) => 1f;
		public static float GetStreamProgressForLevel(int index) => 1f;
		public static bool HasProLicense() => true;
	}

	public struct Resolution { public int width; public int height; public int refreshRate; }
	public static class Screen
	{
		/// headless runs have a 64x64 dummy window: CWBoot sets the --resolution value here so IMGUI layout matches a real run
		internal static Godot.Vector2I? HeadlessSize;
		static Godot.Vector2I Size => HeadlessSize ?? (UnityRuntime.GodotRoot != null ? ((Godot.Node)UnityRuntime.GodotRoot).GetViewport().GetVisibleRect().Size is var s ? new Godot.Vector2I((int)s.X, (int)s.Y) : default : new Godot.Vector2I(1024, 768));
		public static int width => Size.X;
		public static int height => Size.Y;
		public static float dpi => Godot.DisplayServer.ScreenGetDpi();
		public static bool fullScreen { get => Godot.DisplayServer.WindowGetMode() == Godot.DisplayServer.WindowMode.Fullscreen; set => Godot.DisplayServer.WindowSetMode(value ? Godot.DisplayServer.WindowMode.Fullscreen : Godot.DisplayServer.WindowMode.Windowed); }
		public static bool lockCursor { get => Godot.Input.MouseMode == Godot.Input.MouseModeEnum.Captured; set => Godot.Input.MouseMode = value ? Godot.Input.MouseModeEnum.Captured : Godot.Input.MouseModeEnum.Visible; }
		public static bool showCursor { get => Godot.Input.MouseMode != Godot.Input.MouseModeEnum.Hidden && Godot.Input.MouseMode != Godot.Input.MouseModeEnum.Captured; set { if (!lockCursor) Godot.Input.MouseMode = value ? Godot.Input.MouseModeEnum.Visible : Godot.Input.MouseModeEnum.Hidden; } }
		public static Resolution currentResolution => new Resolution { width = Godot.DisplayServer.ScreenGetSize().X, height = Godot.DisplayServer.ScreenGetSize().Y, refreshRate = (int)Godot.DisplayServer.ScreenGetRefreshRate() };
		public static Resolution[] resolutions => new[] { currentResolution };
		/// Unity: SleepTimeout.NeverSleep = -1 keeps the display on, SystemSetting = -2 restores the system default.
		public static int sleepTimeout { get => s_SleepTimeout; set { s_SleepTimeout = value; Godot.DisplayServer.ScreenSetKeepOn(value == (int)SleepTimeout.NeverSleep); } }
		static int s_SleepTimeout = (int)SleepTimeout.SystemSetting;
		public static void SetResolution(int width, int height, bool fullscreen, int preferredRefreshRate = 0) { Godot.DisplayServer.WindowSetSize(new Godot.Vector2I(width, height)); fullScreen = fullscreen; }
	}

	public enum SleepTimeout { NeverSleep = -1, SystemSetting = -2 }
	public static class PlayerPrefs
	{
		const string Path = "user://playerprefs.cfg";
		static Godot.ConfigFile s_Cfg;
		static Godot.ConfigFile Cfg { get { if (s_Cfg == null) { s_Cfg = new Godot.ConfigFile(); s_Cfg.Load(Path); } return s_Cfg; } }
		public static void SetInt(string key, int value) => Cfg.SetValue("p", key, value);
		public static int GetInt(string key, int defaultValue = 0) => Cfg.HasSectionKey("p", key) ? (int)Cfg.GetValue("p", key) : defaultValue;
		public static void SetFloat(string key, float value) => Cfg.SetValue("p", key, value);
		public static float GetFloat(string key, float defaultValue = 0f) => Cfg.HasSectionKey("p", key) ? (float)Cfg.GetValue("p", key) : defaultValue;
		public static void SetString(string key, string value) => Cfg.SetValue("p", key, value);
		public static string GetString(string key, string defaultValue = "") => Cfg.HasSectionKey("p", key) ? (string)Cfg.GetValue("p", key) : defaultValue;
		public static bool HasKey(string key) => Cfg.HasSectionKey("p", key);
		public static void DeleteKey(string key) { if (HasKey(key)) Cfg.EraseSectionKey("p", key); }
		public static void DeleteAll() { s_Cfg = new Godot.ConfigFile(); }
		public static void Save() => Cfg.Save(Path);
	}

	public static class SystemInfo
	{
		public static string operatingSystem => Godot.OS.GetName() + " " + Godot.OS.GetVersion();
		public static string processorType => Godot.OS.GetProcessorName();
		public static int processorCount => Godot.OS.GetProcessorCount();
		public static int systemMemorySize => (int)((long)Godot.OS.GetMemoryInfo()["physical"] / (1024 * 1024));
		public static int graphicsMemorySize => 1024;
		public static string graphicsDeviceName => Godot.RenderingServer.GetVideoAdapterName();
		public static string graphicsDeviceVendor => Godot.RenderingServer.GetVideoAdapterVendor();
		public static int graphicsDeviceID => 0;
		public static int graphicsDeviceVendorID => 0;
		public static string graphicsDeviceVersion => Godot.RenderingServer.GetVideoAdapterApiVersion();
		public static int graphicsShaderLevel => 30;
		public static bool supportsImageEffects => true;
		public static bool supportsRenderTextures => true;
		public static bool supportsShadows => true;
		public static string deviceUniqueIdentifier => Godot.OS.GetUniqueId();
		public static string deviceName => Godot.OS.GetName();
		public static string deviceModel => "PC";
		public static bool supportsVertexPrograms => true;
		public static bool supports3DTextures => true;
		public static int supportedRenderTargetCount => 8;
		public static int maxTextureSize => 16384;
		public static int graphicsPixelFillrate => -1;
		public static DeviceType deviceType => DeviceType.Desktop;
		public static bool SupportsRenderTextureFormat(RenderTextureFormat format) => true;
	}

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
	public enum TextAnchor { UpperLeft = 0, UpperCenter = 1, UpperRight = 2, MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5, LowerLeft = 6, LowerCenter = 7, LowerRight = 8 }
	public enum TextAlignment { Left, Center, Right }
	public enum ScaleMode { StretchToFill = 0, ScaleAndCrop = 1, ScaleToFit = 2 }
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
