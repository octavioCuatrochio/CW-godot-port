using System;
using System.Collections.Generic;

namespace Assets.Scripts.Game;

internal class SuspectStats : Convertible
{
	private int _kills;

	private int _deaths;

	private int _time;

	private int _totalHits;

	private int _totalAmmo;

	private int _headShots;

	private int _doubleKills;

	private int _doubleHeadShots;

	private int _tripleKills;

	private int _quadKills;

	private int _longShots;

	private int _rageKills;

	private int _stormKills;

	private int _proKills;

	private int _legendaryKills;

	private int _cheatButtons;

	public SuspectStats()
	{
	}

	public SuspectStats(Stats stats)
	{
		_kills = stats.kills;
		_deaths = stats.deaths;
		_time = (int)stats.timeStart;
		_totalHits = stats.totalHits;
		_totalAmmo = stats.totalAmmo;
		_headShots = stats.headShots;
		_doubleKills = stats.doubleKills;
		_doubleHeadShots = stats.doubleHeadShots;
		_tripleKills = stats.tripleKills;
		_quadKills = stats.quadKills;
		_longShots = stats.longShots;
		_rageKills = stats.rageKills;
		_stormKills = stats.stormKills;
		_proKills = stats.proKills;
		_legendaryKills = stats.legendaryKills;
		_cheatButtons = 0;
		for (int i = 0; i < Enum.GetValues(typeof(AimbotButtons)).Length; i++)
		{
			int num = 0;
			foreach (int killCheatButton in stats.KillCheatButtons)
			{
				if ((killCheatButton & (1 << i)) != 0)
				{
					num++;
				}
			}
			if ((float)num * 1f / (float)stats.KillCheatButtons.Count > CVars.AimbotButtonRatio)
			{
				_cheatButtons |= 1 << i;
			}
		}
	}

	public void Convert(Dictionary<string, object> dict, bool set)
	{
		if (_kills > 0)
		{
			JSON.ReadWrite(dict, "kills", ref _kills, set);
		}
		if (_deaths > 0)
		{
			JSON.ReadWrite(dict, "deaths", ref _deaths, set);
		}
		if (_time > 0)
		{
			JSON.ReadWrite(dict, "time", ref _time, set);
		}
		if (_totalHits > 0)
		{
			JSON.ReadWrite(dict, "total_hits", ref _totalHits, set);
		}
		if (_totalAmmo > 0)
		{
			JSON.ReadWrite(dict, "total_ammo", ref _totalAmmo, set);
		}
		if (_headShots > 0)
		{
			JSON.ReadWrite(dict, "head_shots", ref _headShots, set);
		}
		if (_doubleKills > 0)
		{
			JSON.ReadWrite(dict, "double_kills", ref _doubleKills, set);
		}
		if (_doubleHeadShots > 0)
		{
			JSON.ReadWrite(dict, "double_head_shots", ref _doubleHeadShots, set);
		}
		if (_tripleKills > 0)
		{
			JSON.ReadWrite(dict, "triple_kills", ref _tripleKills, set);
		}
		if (_quadKills > 0)
		{
			JSON.ReadWrite(dict, "quad_kills", ref _quadKills, set);
		}
		if (_longShots > 0)
		{
			JSON.ReadWrite(dict, "long_shots", ref _longShots, set);
		}
		if (_rageKills > 0)
		{
			JSON.ReadWrite(dict, "rage_kills", ref _rageKills, set);
		}
		if (_stormKills > 0)
		{
			JSON.ReadWrite(dict, "storm_kills", ref _stormKills, set);
		}
		if (_proKills > 0)
		{
			JSON.ReadWrite(dict, "pro_kills", ref _proKills, set);
		}
		if (Globals.I.LegendaryKill && _legendaryKills > 0)
		{
			JSON.ReadWrite(dict, "legendary_kills", ref _legendaryKills, set);
		}
		if (_cheatButtons > 0)
		{
			JSON.ReadWrite(dict, "cheat_buttons", ref _cheatButtons, set);
		}
	}
}
