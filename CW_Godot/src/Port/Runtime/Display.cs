using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// The game window (phase 5.7): Unity Screen semantics on Godot's window/DisplayServer.
	public static class Display
	{
		/// headless runs have a 64x64 dummy window: CWBoot sets the --resolution value here so IMGUI layout matches a real run
		internal static Godot.Vector2I? HeadlessSize;
		/// no display (dedicated servers): nothing is rendered, so render-only work (camera sync and callbacks, LOD, lights,
		/// terrain grass) is skipped, as on the original game's graphics-less server build where cameras never render
		internal static readonly bool Headless = Godot.DisplayServer.GetName() == "headless";
		// perf: read from Godot once per frame (Unity's Screen size also only changes between frames)
		// perf: the visible rect only changes with the viewport's size_changed signal (Viewport::_set_size emits it for the
		// size and the 2D override); without one there is no engine call per read (the game reads Screen.width ~320 places).
		// After a change the first read of a frame takes the new size, as before (the value stays fixed within a frame).
		static int s_SizeFrame = -1; static Godot.Vector2I s_Size; static bool s_SizeDirty = true; static Godot.Viewport s_Hooked;
		static Godot.Vector2I Size
		{
			get
			{
				if (HeadlessSize is { } h) return h;
				if (UnityRuntime.GodotRoot == null) return new Godot.Vector2I(1024, 768);
				if (s_Hooked == null)
				{
					s_Hooked = ((Godot.Node)UnityRuntime.GodotRoot).GetViewport();
					s_Hooked.SizeChanged += () => s_SizeDirty = true;
					s_SizeDirty = true;
				}
				if (s_SizeDirty)
				{
					int f = (int)Godot.Engine.GetProcessFrames();
					if (f != s_SizeFrame) { var s = s_Hooked.GetVisibleRect().Size; s_Size = new Godot.Vector2I((int)s.X, (int)s.Y); s_SizeFrame = f; s_SizeDirty = false; }
				}
				return s_Size;
			}
		}
		public static int width => Size.X;
		public static int height => Size.Y;
		public static float dpi => Godot.DisplayServer.ScreenGetDpi();
		public static bool fullScreen { get => Godot.DisplayServer.WindowGetMode() == Godot.DisplayServer.WindowMode.Fullscreen; set => Godot.DisplayServer.WindowSetMode(value ? Godot.DisplayServer.WindowMode.Fullscreen : Godot.DisplayServer.WindowMode.Windowed); }
		public static bool lockCursor { get => Godot.Input.MouseMode == Godot.Input.MouseModeEnum.Captured; set => Godot.Input.MouseMode = value ? Godot.Input.MouseModeEnum.Captured : Godot.Input.MouseModeEnum.Visible; }
		public static bool showCursor { get => Godot.Input.MouseMode != Godot.Input.MouseModeEnum.Hidden && Godot.Input.MouseMode != Godot.Input.MouseModeEnum.Captured; set { if (!lockCursor) Godot.Input.MouseMode = value ? Godot.Input.MouseModeEnum.Visible : Godot.Input.MouseModeEnum.Hidden; } }
		public static Resolution currentResolution => new Resolution { width = Godot.DisplayServer.ScreenGetSize().X, height = Godot.DisplayServer.ScreenGetSize().Y, refreshRate = (int)Godot.DisplayServer.ScreenGetRefreshRate() };
		public static Resolution[] resolutions => DisplayModes.Get(currentResolution);   // the OS mode list, like Unity (Port/Runtime/DisplayModes.cs)
		/// Unity: SleepTimeout.NeverSleep = -1 keeps the display on, SystemSetting = -2 restores the system default.
		public static int sleepTimeout { get => s_SleepTimeout; set { s_SleepTimeout = value; Godot.DisplayServer.ScreenSetKeepOn(value == (int)SleepTimeout.NeverSleep); } }
		static int s_SleepTimeout = (int)SleepTimeout.SystemSetting;
		public static void SetResolution(int width, int height, bool fullscreen, int preferredRefreshRate = 0) { Godot.DisplayServer.WindowSetSize(new Godot.Vector2I(width, height)); fullScreen = fullscreen; }
	}
}
