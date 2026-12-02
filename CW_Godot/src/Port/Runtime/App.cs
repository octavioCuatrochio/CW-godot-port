using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// The player application (phase 5.4b): Unity Application semantics the game uses. (UnityEngine.Application is gone; phase 5.10-5.12)
	/// for src/Lib and the Port code.
	public static class App
	{
		static int s_TargetFrameRate = -1;   // Unity default: -1 (platform default rate, i.e. unlimited on standalone)
		/// Unity stores the value as set (reads return it, incl. -1); a value <= 0 means no cap (Godot MaxFps 0).
		public static int targetFrameRate { get => s_TargetFrameRate; set { s_TargetFrameRate = value; Godot.Engine.MaxFps = NetPaced ? 0 : System.Math.Max(0, value); } }
		/// dedicated server: the frame cap is kept by GameNet.PaceFrame (serves the network while it waits), not Godot's MaxFps
		static bool s_NetPaced;
		internal static bool NetPaced { get => s_NetPaced; set { s_NetPaced = value; targetFrameRate = s_TargetFrameRate; } }
		/// Unity quits after the current frame (CWBoot).
		public static void Quit() => UnityRuntime.QuitRequested = true;
		/// Standalone player: <exe>_Data next to the executable; the port keeps it under Godot's user dir.
		public static string dataPath { get { var p = Godot.OS.GetUserDataDir() + "/CWClient_Data"; System.IO.Directory.CreateDirectory(p); return p; } }
		/// false: Unity stops updating/rendering while the window is unfocused (CWBoot).
		public static bool runInBackground { get; set; } = true;
		/// Stored only: loading is synchronous in the port (Levels).
		public static ThreadPriority backgroundLoadingPriority { get; set; }
		public static bool isLoadingLevel { get; internal set; }
		public static int loadedLevel { get; internal set; }
		public static string loadedLevelName { get; internal set; } = "";
		/// Unity writes a PNG of the back buffer; path relative to the player's working directory.
		public static void CaptureScreenshot(string filename)
		{
			try
			{
				var img = ImageEffects.ScreenImage();
				if (img == null) return;
				img.Convert(Godot.Image.Format.Rgba8);
				System.IO.File.WriteAllBytes(filename, img.SavePngToBuffer());
			}
			catch { }
		}
		public static AsyncOperation LoadLevelAsync(string name) => SceneManagerShim.LoadLevel(name, false);
		public static AsyncOperation LoadLevelAdditiveAsync(string name) => SceneManagerShim.LoadLevel(name, true);
	}
}
