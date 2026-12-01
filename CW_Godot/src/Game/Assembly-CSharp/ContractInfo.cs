using System;
using System.Collections.Generic;

[Serializable]
internal class ContractInfo : Convertible
{
	public ContractTaskType DIFFCLTY;

	public ContractType task_type;

	public Maps MAP = Maps.none;

	public GameMode game_mode = GameMode.none;

	public WeaponNature weapon_type;

	public WeaponSpecific victim_class;

	public int victimLVL;

	public KillStreakEnum kill_type;

	public int task_counter = 1;

	public int prizeCR;

	public int prizeSP;

	public int prizeGP;

	private int _index;

	private string _name;

	private ELanguage _cachedLanguage;

	private string _cachedDescription;

	public ContractKillType killType = ContractKillType.kill;

	private int WEAPON_ID = -1;

	public int id;

	public int imgidx;

	public int current;

	public int task_order;

	public int contractEndTime;

	public string description
	{
		get
		{
			if (!string.IsNullOrEmpty(_cachedDescription) && _cachedLanguage == Language.CurrentLanguage)
			{
				return _cachedDescription;
			}
			_cachedDescription = ((Dictionary<string, object>[])Globals.I.contracts[_name])[_index]["description"] as string;
			_cachedLanguage = Language.CurrentLanguage;
			return _cachedDescription;
		}
	}

	public ContractInfo()
	{
	}

	public ContractInfo(Dictionary<string, object> dict, string name, int index)
	{
		_index = index;
		_name = name;
		JSON.ReadWrite(dict, "id", ref id, isWrite: false);
		JSON.ReadWriteEnum(dict, "difficulty", ref DIFFCLTY, isWrite: false);
		JSON.ReadWrite(dict, "task_order", ref task_order, isWrite: false);
		JSON.ReadWrite(dict, "task_counter", ref task_counter, isWrite: false);
		JSON.ReadWriteEnum(dict, "task_type", ref task_type, isWrite: false);
		JSON.ReadWriteEnum(dict, "kill_type", ref kill_type, isWrite: false);
		JSON.ReadWrite(dict, "victim_lvl", ref victimLVL, isWrite: false);
		JSON.ReadWriteEnum(dict, "victim_class", ref victim_class, isWrite: false);
		JSON.ReadWriteEnum(dict, "weapon_type", ref weapon_type, isWrite: false);
		JSON.ReadWriteEnum(dict, "game_mode", ref game_mode, isWrite: false);
		JSON.ReadWrite(dict, "prize_cr", ref prizeCR, isWrite: false);
		JSON.ReadWrite(dict, "prize_gp", ref prizeGP, isWrite: false);
		JSON.ReadWrite(dict, "prize_sp", ref prizeSP, isWrite: false);
		JSON.ReadWrite(dict, "imgidx", ref imgidx, isWrite: false);
		JSON.ReadWrite(dict, "weapon_id", ref WEAPON_ID, isWrite: false);
		JSON.ReadWriteEnum(dict, "task_map", ref MAP, isWrite: false);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "current", ref current, isWrite);
		JSON.ReadWrite(dict, "task_order", ref task_order, isWrite);
		JSON.ReadWrite(dict, "contractEndTime", ref contractEndTime, isWrite);
	}

	private bool IsSameMap(Maps map)
	{
		if (MAP == Maps.old_sawmill)
		{
			return map == Maps.old_sawmill || map == Maps.old_sawmill2;
		}
		if (MAP == Maps.evac)
		{
			return map == Maps.evac || map == Maps.evac2;
		}
		return false;
	}

	public bool Kill(WeaponNature weaponNature, ServerNetPlayer player, ServerNetPlayer target, AchievementTarget iBeef, AchievementKillType iKillType, KillStreakEnum iDifficult, Maps map, GameMode mode, int victimLvl, PlayerClass victimClass)
	{
		BaseWeapon baseWeapon = null;
		if (player.IsAlive)
		{
			baseWeapon = player.Ammo.CurrentWeapon;
		}
		KillStreakEnum killStreakEnum = KillStreakEnum.none;
		int num = (int)(kill_type - 1);
		if (kill_type != KillStreakEnum.none)
		{
			killStreakEnum = (KillStreakEnum)(1 << num);
		}
		if (MAP != Maps.none && MAP != map && !IsSameMap(map))
		{
			return false;
		}
		if (game_mode != GameMode.any && game_mode != mode)
		{
			return false;
		}
		if (victimLVL > victimLvl)
		{
			return false;
		}
		if (victim_class != WeaponSpecific.any && Utility.TranslatePlayerClass(victimClass) != (int)victim_class)
		{
			return false;
		}
		if (weapon_type != WeaponNature.any && weapon_type != weaponNature)
		{
			return false;
		}
		if (WEAPON_ID != -1 && baseWeapon != null && WEAPON_ID != (int)baseWeapon.type)
		{
			return false;
		}
		if (WEAPON_ID != -1 && (weaponNature == WeaponNature.knife || weaponNature == WeaponNature.grenade))
		{
			return false;
		}
		switch (killStreakEnum)
		{
		case KillStreakEnum.kill:
			return true;
		case KillStreakEnum.headshot:
			if (iKillType == AchievementKillType.headshot)
			{
				return true;
			}
			break;
		}
		if (killStreakEnum == KillStreakEnum.headshot && iDifficult == KillStreakEnum.doubleHeadshot)
		{
			return true;
		}
		if (killStreakEnum != KillStreakEnum.kill && !BIT.AND((int)killStreakEnum, (int)iDifficult))
		{
			return false;
		}
		return true;
	}

	public bool DisarmExplode(Maps map)
	{
		if (MAP != Maps.none && MAP != map && !IsSameMap(map))
		{
			return false;
		}
		return true;
	}

	public bool MatchResult(ServerNetPlayer player, GameMode mode, MatchResultInfo matchResult, Maps map)
	{
		if (MAP != Maps.none && MAP != map && !IsSameMap(map))
		{
			return false;
		}
		if (game_mode != GameMode.any && game_mode != mode)
		{
			return false;
		}
		if (task_type == ContractType.WinMatch)
		{
			if (Main.IsTeamGame)
			{
				if (!BIT.AND((int)matchResult, 16))
				{
					return false;
				}
			}
			else if (!BIT.AND((int)matchResult, 4))
			{
				return false;
			}
		}
		return true;
	}
}
