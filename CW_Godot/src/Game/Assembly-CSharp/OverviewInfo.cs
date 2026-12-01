using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class OverviewInfo
{
	public Int winCount = new Int();

	public Int lossCount = new Int();

	public Float currentXP = new Float(0f);

	public string nick = Language.ProfileNotLoaded;

	public string nickColor = "#FFFFFF";

	public Int killCount = new Int();

	public Int deathCount = new Int();

	public Int hcKillCount = new Int();

	public Int hcDeathCount = new Int();

	public Int CR = new Int();

	public Int GP = new Int();

	public Int SP = new Int();

	public Int suitNameIndex = new Int();

	public Int userID = new Int(IDUtil.NoID);

	public string socialID = string.Empty;

	public string socialUsername = string.Empty;

	public string clanTag = string.Empty;

	public int clanID;

	public Float repa = new Float();

	public Int ratingPlace = new Int();

	public Int banned;

	public Int bannedUntil = new Int();

	public string bannedReason = string.Empty;

	public Stats userStats = new Stats();

	public Social socialInfo = new Social();

	public ContractsState contractsInfo = new ContractsState();

	public WeaponInfo[] weaponsStates;

	public CardInfo[] cardsInfos;

	public Dictionary<string, int[]> Awards;

	public PackagesInfo[] packageInfo;

	public float ClanEarn;

	public float ClanEarnProc;

	protected int _clanRole;

	public int ClanPlace;

	public string ClanName = string.Empty;

	public PlayerClass playerClass;

	public PlayerClass pClass;

	public int _playerLevel;

	public int Attempts;

	public bool WonAttempt;

	public SuitInfo[] suits;

	public List<int> WatchlistUsersId = new List<int>();

	public AchievementInfo[] achievementsInfos;

	public SkillInfo[] skillsInfos;

	protected int iWtaskCount;

	public string sClanRole => _clanRole switch
	{
		2 => Language.ClansOfficer, 
		4 => Language.ClansLieutenant, 
		8 => Language.ClansLeader, 
		_ => Language.ClansContractor, 
	};

	public int PlayerLevel => _playerLevel;

	public int CurrentLevel => GetLevel((float)currentXP);

	private PlayerClass GetPlayerClass
	{
		get
		{
			int[] array = new int[7];
			int num = 0;
			for (int i = 0; i < skillsInfos.Length; i++)
			{
				if (skillsInfos[i].Unlocked)
				{
					if (skillsInfos[i].type == Skills.car_expbonus3)
					{
						array[5] += skillsInfos[i].SP.Value;
					}
					else
					{
						array[(int)Utility.convertFromWeaponSpecific(skillsInfos[i].classType)] += skillsInfos[i].SP.Value;
					}
				}
			}
			for (int j = 0; j < array.Length; j++)
			{
				if (array[j] > num)
				{
					num = array[j];
					pClass = (PlayerClass)j;
				}
			}
			return pClass;
		}
	}

	public int WtaskOpenedCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < weaponsStates.Length; i++)
			{
				if (weaponsStates[i].wtaskUnlocked)
				{
					num++;
				}
			}
			return num;
		}
	}

	public int premiumWeapUnlocked
	{
		get
		{
			int num = 0;
			for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
			{
				if (Main.UserInfo.weaponsStates[i].Unlocked && Main.UserInfo.weaponsStates[i].rentEnd == -1 && Main.UserInfo.weaponsStates[i].CurrentWeapon.isPremium)
				{
					num++;
				}
			}
			return num;
		}
	}

	public OverviewInfo(bool forceInit = false)
	{
		suits = new SuitInfo[5];
		if (forceInit)
		{
			for (int i = 0; i < suits.Length; i++)
			{
				suits[i] = new SuitInfo(forceInit: true);
			}
			weaponsStates = new WeaponInfo[Globals.I.weapons.Length];
			for (int j = 0; j < weaponsStates.Length; j++)
			{
				weaponsStates[j] = new WeaponInfo();
				weaponsStates[j].Init(initWithMain: false, j);
			}
			skillsInfos = new SkillInfo[Globals.I.skills.Length];
			for (int k = 0; k < skillsInfos.Length; k++)
			{
				skillsInfos[k] = new SkillInfo(Globals.I.skills[k], k);
			}
			achievementsInfos = new AchievementInfo[Globals.I.achievements.Length];
			for (int l = 0; l < achievementsInfos.Length; l++)
			{
				achievementsInfos[l] = new AchievementInfo(Globals.I.achievements[l], l);
			}
			contractsInfo = new ContractsState(Globals.I.contracts);
			packageInfo = ((Globals.I.packages != null) ? new PackagesInfo[PackagesInfo.GetSize(Globals.I.packages)] : new PackagesInfo[7]);
			for (int m = 0; m < packageInfo.Length; m++)
			{
				packageInfo[m] = new PackagesInfo(Globals.I.packages, m);
			}
		}
	}

	public bool skillUnlocked(Skills skill)
	{
		if (Peer.HardcoreMode)
		{
			if (skill == Skills.car_block || skill == Skills.att3 || skill == Skills.marks || skill == Skills.uniq_p || skill == Skills.uniq_pp || skill == Skills.spec_mp5 || skill == Skills.uniq_rifle || skill == Skills.uniq_shot || skill == Skills.uniq_mg || skill == Skills.uniq_sni)
			{
				return true;
			}
			return false;
		}
		if (skillsInfos != null && skill >= Skills.analyze1 && (int)skill < skillsInfos.Length)
		{
			return skillsInfos[(int)skill].Unlocked;
		}
		return false;
	}

	private void RefreshPlayerLevel()
	{
		_playerLevel = GetLevel((float)currentXP);
	}

	private void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "social_id", ref socialID, isWrite);
		JSON.ReadWrite(dict, "username", ref nick, isWrite);
		nick = nick.Replace("\n", string.Empty);
		JSON.ReadWrite(dict, "perk_states", ref nickColor, isWrite);
		if (!nickColor.StartsWith("#"))
		{
			nickColor = "#" + nickColor;
		}
		JSON.ReadWrite(dict, "currentXP", ref currentXP, isWrite);
		if (!isWrite)
		{
			RefreshPlayerLevel();
		}
		JSON.ReadWrite(dict, "killCount", ref killCount, isWrite);
		JSON.ReadWrite(dict, "deathCount", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "winCount", ref winCount, isWrite);
		JSON.ReadWrite(dict, "lossCount", ref lossCount, isWrite);
		JSON.ReadWrite(dict, "hcKillCount", ref hcKillCount, isWrite);
		JSON.ReadWrite(dict, "hcDeathCount", ref hcDeathCount, isWrite);
		JSON.ReadWrite(dict, "cr", ref CR, isWrite);
		JSON.ReadWrite(dict, "gp", ref GP, isWrite);
		JSON.ReadWrite(dict, "sp", ref SP, isWrite);
		JSON.ReadWrite(dict, "repa", ref repa, isWrite);
		JSON.ReadWrite(dict, "clanTag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "clanID", ref clanID, isWrite);
		JSON.ReadWrite(dict, "clan_earn", ref ClanEarn, isWrite);
		JSON.ReadWrite(dict, "clan_earn_proc", ref ClanEarnProc, isWrite);
		JSON.ReadWrite(dict, "clan_role", ref _clanRole, isWrite);
		JSON.ReadWrite(dict, "clan_place", ref ClanPlace, isWrite);
		JSON.ReadWrite(dict, "clan_name", ref ClanName, isWrite);
		ConvertAwards(dict, isWrite);
		if (banned == null)
		{
			banned = new Int();
		}
		if (bannedUntil == null)
		{
			bannedUntil = new Int();
		}
		JSON.ReadWrite(dict, "banned", ref banned, isWrite);
		JSON.ReadWrite(dict, "banned_until", ref bannedUntil, isWrite);
		JSON.ReadWrite(dict, "reason", ref bannedReason, isWrite);
		ArrayUtility.AdjustArraySize(ref suits, 5);
		for (int i = 0; i < suits.Length; i++)
		{
			int secondaryIndex = suits[i].secondaryIndex;
			int primaryIndex = suits[i].primaryIndex;
			bool secondaryMod = suits[i].secondaryMod;
			bool primaryMod = suits[i].primaryMod;
			JSON.ReadWrite(dict, "info" + i, ref suits[i], isWrite);
			if (Main.IsGameLoaded && this == Main.UserInfo && !isWrite)
			{
				suits[i].secondaryIndex = secondaryIndex;
				suits[i].primaryIndex = primaryIndex;
				suits[i].secondaryMod = secondaryMod;
				suits[i].primaryMod = primaryMod;
			}
			if (suits[i].secondaryIndex != 127 && !weaponsStates[suits[i].secondaryIndex].Unlocked)
			{
				suits[i].secondaryIndex = 0;
			}
			if (suits[i].primaryIndex != 127 && !weaponsStates[suits[i].primaryIndex].Unlocked)
			{
				suits[i].primaryIndex = 127;
			}
			if (suits[i].secondaryIndex != 127 && weaponsStates[suits[i].secondaryIndex].CurrentWeapon.weaponUseType == WeaponUseType.Primary)
			{
				suits[i].secondaryIndex = 0;
			}
			if (suits[i].primaryIndex != 127 && weaponsStates[suits[i].primaryIndex].CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
			{
				suits[i].primaryIndex = 127;
			}
			for (int j = 0; j < Math.Min(weaponsStates.Length, Globals.I.weapons.Length); j++)
			{
				if (Utility.IsModableWeapon((int)weaponsStates[j].CurrentWeapon.type))
				{
					suits[i].SetWtask(j, state: false);
				}
				else if (!weaponsStates[j].wtaskUnlocked && suits[i].GetWtask(j))
				{
					suits[i].SetWtask(j, state: false);
				}
			}
		}
		iWtaskCount = 0;
		for (int k = 0; k < Math.Min(weaponsStates.Length, Globals.I.weapons.Length); k++)
		{
			if (!weaponsStates[k].CurrentWeapon.isPremium)
			{
				iWtaskCount++;
			}
		}
		if (!isWrite)
		{
			if (!suits[(int)suitNameIndex].Unlocked)
			{
				suitNameIndex = 0;
			}
			suits[0].Unlocked = true;
		}
	}

	protected void ConvertAwards(Dictionary<string, object> dict, bool isWrite)
	{
		if (isWrite)
		{
			if (dict.ContainsKey("awards"))
			{
				dict["awards"] = Awards;
			}
			else
			{
				dict.Add("awards", Awards);
			}
		}
		else if (userID != IDUtil.BotID)
		{
			JSON.ConvertDict(dict["awards"], ref Awards, ParseAward);
		}
	}

	private int[] ParseAward(object data)
	{
		if (!(data is string[] array))
		{
			CW.Port.Log.Error("error parsing award");
			return null;
		}
		int[] array2 = new int[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = int.Parse(array[i]);
		}
		return array2;
	}

	private void Convert(Dictionary<string, object> dict, bool isWrite, bool WPAK_Needed)
	{
		if (WPAK_Needed)
		{
			ArrayUtility.AdjustArraySize(ref weaponsStates, Globals.I.weapons.Length);
			ArrayUtility.AdjustArraySize(ref skillsInfos, Globals.I.skills.Length);
			ArrayUtility.AdjustArraySize(ref achievementsInfos, Globals.I.achievements.Length);
			JSON.ReadWrite(dict, "skills", ref skillsInfos, isWrite);
			playerClass = GetPlayerClass;
			JSON.ReadWrite(dict, "contracts", ref contractsInfo, isWrite);
			JSON.ReadWrite(dict, "weapons", ref weaponsStates, isWrite);
			int[] array = new int[0];
			ArrayUtility.AdjustArraySize(ref array, achievementsInfos.Length);
			JSON.ReadWrite(dict, "achievements", ref array, isWrite);
			for (int i = 0; i < array.Length; i++)
			{
				achievementsInfos[i].current = array[i];
			}
		}
		Convert(dict, isWrite);
	}

	public void Read(Dictionary<string, object> dict, bool WPAK)
	{
		userStats.Read((Dictionary<string, object>)dict["stats"]);
		socialInfo.Read((Dictionary<string, object>)dict["social"]);
		Convert((Dictionary<string, object>)dict["data"], isWrite: false, WPAK);
	}

	public static float MaxXp(float exp)
	{
		return Globals.I.expTable[GetLevel(exp) + 1];
	}

	public static float MinXp(float exp)
	{
		return Globals.I.expTable[GetLevel(exp)];
	}

	public static int GetLevel(float exp)
	{
		for (int i = 0; i < Globals.I.expTable.Length; i++)
		{
			if (exp < (float)Globals.I.expTable[i])
			{
				return i - 1;
			}
		}
		return Globals.I.expTable.Length - 1;
	}
}
