using System;
using System.IO;

namespace CW.Port
{
	/// The folder the game is installed into, chosen in the launcher before anything is downloaded (like a normal game's
	/// install folder) and kept in user://launcher.json as "installDir":
	///   <dir>/cdn         the original CDN files the launcher downloads (LocalContent.CdnRoot)
	///   <dir>/converted   what the in-game converter makes of them (UnityLoader.ConvertedRoot, ConvertedMarker.Root)
	/// Dev/test overrides keep working: CW_CDN_DIR and CW_CONVERTED_ROOT win over it.
	internal static class InstallDir
	{
		const string ConfigPath = "user://launcher.json";
		/// measured on a full install (2026-12-01): converted data ~3.4 GB, plus the 1.0 GB of downloads while converting
		internal const long InstalledBytes = 3_500_000_000, PeakBytes = 4_500_000_000;

		static string s_Dir; static bool s_Loaded;

		/// the chosen folder (absolute), or null before the player chose one
		internal static string Dir
		{
			get
			{
				if (!s_Loaded) { s_Loaded = true; s_Dir = Read(); }
				return s_Dir;
			}
		}
		internal static string Cdn => Dir == null ? null : Path.Combine(Dir, "cdn");
		internal static string Converted => Dir == null ? null : Path.Combine(Dir, "converted");

		/// where a game would usually go: %LOCALAPPDATA%\Programs on Windows, ~/Games elsewhere
		internal static string Suggested
		{
			get
			{
				string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				return OperatingSystem.IsWindows()
					? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Contract Wars")
					: Path.Combine(home, "Games", "Contract Wars");
			}
		}

		/// choose (and create) the install folder; everything that cached a data root picks the new one up. The launcher
		/// saves it with its own settings (Launcher.SaveConfig).
		internal static void Set(string dir)
		{
			s_Dir = Path.GetFullPath(dir); s_Loaded = true;
			Directory.CreateDirectory(s_Dir);
			LocalContent.ResetCdnRoot();
			UnityLoader.ResetConvertedRoot();
			CW.Port.Bundles.ConvertedMarker.Reset();
		}

		/// free bytes on the drive that holds `dir` (its nearest existing parent), or -1 when unknown
		internal static long FreeBytes(string dir)
		{
			try
			{
				string p = Path.GetFullPath(dir);
				while (!Directory.Exists(p) && Path.GetDirectoryName(p) is string up && up != p) p = up;
				return new DriveInfo(p).AvailableFreeSpace;
			}
			catch { return -1; }
		}

		static string Read()
		{
			try
			{
				if (!Godot.FileAccess.FileExists(ConfigPath)) return null;
				var o = System.Text.Json.Nodes.JsonNode.Parse(Godot.FileAccess.GetFileAsString(ConfigPath)) as System.Text.Json.Nodes.JsonObject;
				return o?["installDir"] is System.Text.Json.Nodes.JsonNode n && (string)n is { Length: > 0 } d ? Path.GetFullPath(d) : null;
			}
			catch { return null; }
		}
	}
}
