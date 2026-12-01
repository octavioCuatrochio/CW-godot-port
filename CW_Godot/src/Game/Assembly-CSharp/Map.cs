using System;
using System.Collections.Generic;
using System.Linq;
using CW.Port;
using CW.UI;

[Serializable]
internal class Map : Convertible
{
	private string name;

	public Dictionary<GameMode, GameModeInfo> GameModes;

	private List<GameMode> _availableModes;

	public string Name => name;

	public List<GameMode> Modes
	{
		get
		{
			if (_availableModes != null)
			{
				return _availableModes;
			}
			_availableModes = GameModes.Keys.ToList();
			return _availableModes;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		if (!isWrite)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite);
			if (!dict.ContainsKey("Modes"))
			{
				CW.Port.Log.Error("Can't find modes for map " + name);
				return;
			}
			GameModes = new Dictionary<GameMode, GameModeInfo>();
			Dictionary<string, object> dict2 = (Dictionary<string, object>)dict["Modes"];
			ParseMode(dict2, GameMode.Deathmatch);
			ParseMode(dict2, GameMode.TargetDesignation);
			ParseMode(dict2, GameMode.TeamElimination);
			ParseMode(dict2, GameMode.TacticalConquest);
		}
	}

	private void ParseMode(Dictionary<string, object> dict, GameMode mode)
	{
		GameModeInfo obj = null;
		JSON.ReadWrite(dict, mode.ToString(), ref obj, isWrite: false);
		if (obj != null)
		{
			GameModes.Add(mode, obj);
		}
	}
}
