using System;
using System.Linq;

namespace CW.Port
{
	/// Dedicated-server start-up safeguard (LoadProfile.ServerInit): the --map / --mode a match server is started with must
	/// exist in the game's map data (Globals.I.maps, from the backend). Otherwise the server would host map 0 for an
	/// unknown name, or throw in every LateUpdate for a mode the map lacks (Main.GameModeInfo) while clients could still
	/// join it. It logs what is valid and quits with exit code 1 instead.
	internal static class ServerArgsCheck
	{
		internal static bool MapAndModeValid(string mapArg, HostInfo info)
		{
			var maps = Globals.I.maps;
			int idx = string.IsNullOrEmpty(mapArg) ? -1 : Array.FindIndex(maps, m => string.Equals(m.Name, mapArg, StringComparison.OrdinalIgnoreCase));
			string error = null;
			if (idx < 0)
				error = $"unknown map '{mapArg}'. Maps: {string.Join(", ", maps.Select(m => m.Name))}";
			else if (maps[idx].GameModes == null || !maps[idx].GameModes.ContainsKey(info.GameMode))
			{
				var modes = maps[idx].GameModes?.Keys.Select(k => k.ToString()) ?? Enumerable.Empty<string>();
				var withMode = maps.Where(m => m.GameModes != null && m.GameModes.ContainsKey(info.GameMode)).Select(m => m.Name);
				error = $"map '{maps[idx].Name}' has no mode {info.GameMode} (it has: {string.Join(", ", modes)}). Maps with {info.GameMode}: {string.Join(", ", withMode)}";
			}
			if (error == null) return true;
			Log.Error("[server] cannot start: " + error);
			Godot.GD.PrintErr("[server] cannot start: " + error);
			(Godot.Engine.GetMainLoop() as Godot.SceneTree)?.Quit(1);
			return false;
		}
	}
}
