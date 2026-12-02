using System;
using System.Collections.Generic;

namespace CW.Port
{
	/// The game's own command-line switches (after "--"), plus those in `--cw-args-file PATH` (one argument per line, empty
	/// lines and # comments skipped). The file is for platforms where the game can't be started with arguments: the
	/// Android match server's APK has `--cw-args-file <its folder>/server.args` built in (export preset "Match Server
	/// (Android app)", extra args) and MatchServer/android_run.sh writes the file. Read it instead of
	/// OS.GetCmdlineUserArgs().
	internal static class CmdLine
	{
		static string[] s_Args;

		internal static string[] UserArgs => s_Args ??= Build(Godot.OS.GetCmdlineUserArgs());

		static string[] Build(string[] args)
		{
			var all = new List<string>(args);
			for (int k = 0; k + 1 < args.Length; k++)
			{
				if (args[k] != "--cw-args-file") continue;
				string path = args[k + 1];
				try
				{
					foreach (var raw in System.IO.File.ReadAllLines(path))
					{
						string line = raw.Trim();
						if (line.Length > 0 && !line.StartsWith('#')) all.Add(line);
					}
				}
				catch (Exception e) { Godot.GD.PrintErr("[boot] --cw-args-file " + path + ": " + e.Message); }
			}
			return all.ToArray();
		}
	}
}
