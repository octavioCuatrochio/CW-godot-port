using System;
using System.Collections.Generic;
using Assets.Scripts.Game.Foundation;

[Serializable]
internal class UserInfo : OverviewInfo, Convertible, ICloneable
{
	public Int votes = new Int();

	public Int nickChange = new Int();

	public bool nickColorChange;

	public float DeltaExp;

	public float DeltaCr;

	public Float hcCurrentXP = new Float(0f);

	public Int hcWinCount = new Int();

	public Int hcLossCount = new Int();

	public int discount_id = -1;

	public int discount;

	public int friendsAdded;

	public string ClanMessage = string.Empty;

	public int ClanRequestsSended;

	public bool IsClanLeader;

	public bool IsWinner;

	public bool wl_perm;

	private int[] _watchlistUsersId;

	public DailyBonus dailyBonus = new DailyBonus();

	public int[] voteInfo = new int[0];

	public int[] unlockedSets = new int[7] { 1, 0, 0, 0, 0, 0, 0 };

	public UserSettings settings = new UserSettings();

	public ClanSkillInfo[] ClanSkillsInfos;

	public int[] old_achievements;

	public Int sp_available = new Int();

	public Int BG = new Int();

	private bool _profileLoaded;

	public ClanSystemData clanData = new ClanSystemData();

	public CurrencyInfo CurrencyInfo;

	public float CurrentProc;

	public int ClanRequestsLeft;

	public int TotalClanRequests;

	public Int Violation = new Int(1);

	public int CurrentMpExp;

	public MasteringInfo Mastering = new MasteringInfo();

	public bool isSuspected;

	public PersonalBankDiscount PersonaBankDiscount;

	public bool IsProfileTransfered;

	public int SocialNet;

	private Int _intPermission;

	private int _cachedIntPermission;

	private EPermission _cachedPermission;

	public string HashID = string.Empty;

	public EPermission Permission
	{
		get
		{
			if (_cachedIntPermission == _intPermission.Value)
			{
				return _cachedPermission;
			}
			_cachedIntPermission = _intPermission.Value;
			_cachedPermission = (EPermission)_intPermission.Value;
			return _cachedPermission;
		}
	}

	public bool ProfileLoaded => _profileLoaded;

	public Role ClanRole
	{
		get
		{
			return _clanRole switch
			{
				2 => Role.officer, 
				4 => Role.lt, 
				8 => Role.leader, 
				_ => Role.contractor, 
			};
		}
		set
		{
			_clanRole = (int)value;
		}
	}

	public new string sClanRole => _clanRole switch
	{
		2 => Language.ClansOfficer, 
		4 => Language.ClansLieutenant, 
		8 => Language.ClansLeader, 
		_ => Language.ClansContractor, 
	};

	public new int PlayerLevel => _playerLevel;

	public float PercentForNextLevel
	{
		get
		{
			float num = 0f;
			float num2 = 0f;
			if (PlayerLevel == 0)
			{
				num = Globals.I.expTable[PlayerLevel + 1];
				num2 = currentXP.Value;
			}
			else
			{
				num = Globals.I.expTable[PlayerLevel + 1] - Globals.I.expTable[PlayerLevel];
				num2 = currentXP.Value - (float)Globals.I.expTable[PlayerLevel];
			}
			if (num == 0f)
			{
				num = 1f;
			}
			return num2 / num;
		}
	}

	public float PercentForNextMpLevel => (float)CurrentMpExp / (float)((Globals.I.MasteringExpToNextPoint == 0) ? 1 : Globals.I.MasteringExpToNextPoint);

	public string HopsSecretKey { get; set; }

	public string HopsRoulettePrizeKey { get; set; }

	public int currentLevel => getLevel((float)currentXP);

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

	public int totalSPspent
	{
		get
		{
			int num = 0;
			for (int i = 0; i < skillsInfos.Length; i++)
			{
				if (skillsInfos[i].Unlocked)
				{
					num += skillsInfos[i].SP.Value;
				}
			}
			return num;
		}
	}

	public int skillResetGPRefund
	{
		get
		{
			int num = 0;
			for (int i = 0; i < skillsInfos.Length; i++)
			{
				if (skillsInfos[i].type != Skills.efd2 && skillsInfos[i].type != Skills.efd_radius && skillsInfos[i].type != Skills.dam3 && skillsInfos[i].type != Skills.ammo_p && skillsInfos[i].type != Skills.arm_limbs && skillsInfos[i].Unlocked && !skillsInfos[i].rentable)
				{
					num += skillsInfos[i].GP.Value;
				}
			}
			return num / 2;
		}
	}

	public bool Set1Unlocked => true;

	public bool Set2Unlocked => currentLevel >= 10 || unlockedSets[1] == 1;

	public bool Set3Unlocked => currentLevel >= 20 || unlockedSets[2] == 1;

	public bool Set4Unlocked => currentLevel >= 30 || unlockedSets[3] == 1;

	public bool Set5Unlocked => currentLevel >= 40 || unlockedSets[4] == 1;

	public bool Set6Unlocked => currentLevel >= 50 || unlockedSets[5] == 1;

	public int wtaskOpenedCount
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

	public bool[] skillArray
	{
		get
		{
			bool[] array = new bool[skillsInfos.Length];
			for (int i = 0; i < skillsInfos.Length; i++)
			{
				array[i] = skillsInfos[i].Unlocked;
			}
			return array;
		}
	}

	public bool[] clanSkillArray
	{
		get
		{
			bool[] array = new bool[ClanSkillsInfos.Length];
			for (int i = 0; i < ClanSkillsInfos.Length; i++)
			{
				array[i] = ClanSkillsInfos[i].IsUnlocked;
			}
			return array;
		}
	}

	public int contractsCount
	{
		get
		{
			int num = 0;
			num = ((contractsInfo.CurrentEasyCount < contractsInfo.CurrentEasy.task_counter) ? (num + contractsInfo.CurrentEasyIndex) : (num + (contractsInfo.CurrentEasyIndex + 1)));
			num = ((contractsInfo.CurrentNormalCount < contractsInfo.CurrentNormal.task_counter) ? (num + contractsInfo.CurrentNormalIndex) : (num + (contractsInfo.CurrentNormalIndex + 1)));
			if (contractsInfo.CurrentHardCount >= contractsInfo.CurrentHard.task_counter)
			{
				return num + (contractsInfo.CurrentHardIndex + 1);
			}
			return num + contractsInfo.CurrentHardIndex;
		}
	}

	public float KD => (!(deathCount > 0)) ? ((float)(int)killCount) : ((float)(int)killCount / (float)(int)deathCount);

	public float HardcoreKD => (!(hcDeathCount > 0)) ? ((float)(int)hcKillCount) : ((float)(int)hcKillCount / (float)(int)hcDeathCount);

	public UserInfo(bool forceInit = false)
	{
		_intPermission = new Int();
		banned = new Int();
		suits = new SuitInfo[5];
		if (!forceInit)
		{
			return;
		}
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
		if (Globals.I.packages == null)
		{
			packageInfo = new PackagesInfo[7];
		}
		else
		{
			packageInfo = new PackagesInfo[PackagesInfo.GetSize(Globals.I.packages)];
		}
		for (int m = 0; m < packageInfo.Length; m++)
		{
			packageInfo[m] = new PackagesInfo(Globals.I.packages, m);
		}
		if (Globals.I.ClanSkills.Length > 0)
		{
			ClanSkillsInfos = new ClanSkillInfo[Globals.I.ClanSkills.Length];
			for (int n = 0; n < ClanSkillsInfos.Length; n++)
			{
				ClanSkillsInfos[n] = new ClanSkillInfo(Globals.I.ClanSkills[n], n);
			}
		}
		CurrencyInfo = new CurrencyInfo();
		CurrentMpExp = Main.UserInfo.Mastering.CurrentExp;
	}

	public void RefreshPlayerLevel()
	{
		_playerLevel = getLevel((float)currentXP);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "social_id", ref socialID, isWrite);
		JSON.ReadWrite(dict, "username", ref nick, isWrite);
		JSON.ReadWrite(dict, "nickname_color", ref nickColor, isWrite);
		if (!nickColor.StartsWith("#"))
		{
			nickColor = "#" + nickColor;
		}
		JSON.ReadWrite(dict, "currentXP", ref currentXP, isWrite);
		JSON.ReadWrite(dict, "delta_xp", ref DeltaExp, isWrite);
		JSON.ReadWrite(dict, "delta_cr", ref DeltaCr, isWrite);
		if (!isWrite)
		{
			RefreshPlayerLevel();
		}
		JSON.ReadWrite(dict, "killCount", ref killCount, isWrite);
		JSON.ReadWrite(dict, "deathCount", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "winCount", ref winCount, isWrite);
		JSON.ReadWrite(dict, "lossCount", ref lossCount, isWrite);
		JSON.ReadWrite(dict, "hcCurrentXP", ref hcCurrentXP, isWrite);
		JSON.ReadWrite(dict, "hcKillCount", ref hcKillCount, isWrite);
		JSON.ReadWrite(dict, "hcDeathCount", ref hcDeathCount, isWrite);
		JSON.ReadWrite(dict, "hcWinCount", ref hcWinCount, isWrite);
		JSON.ReadWrite(dict, "hcLossCount", ref hcLossCount, isWrite);
		JSON.ReadWrite(dict, "cr", ref CR, isWrite);
		JSON.ReadWrite(dict, "gp", ref GP, isWrite);
		JSON.ReadWrite(dict, "sp", ref SP, isWrite);
		JSON.ReadWrite(dict, "bg", ref BG, isWrite);
		JSON.ReadWrite(dict, "sp_available", ref sp_available, isWrite);
		JSON.ReadWrite(dict, "discount_id", ref discount_id, isWrite);
		JSON.ReadWrite(dict, "discount", ref discount, isWrite);
		if (!Main.IsGameLoaded || this != Main.UserInfo || isWrite)
		{
			JSON.ReadWrite(dict, "suitNameIndex", ref suitNameIndex, isWrite);
		}
		JSON.ReadWrite(dict, "votes", ref votes, isWrite);
		JSON.ReadWrite(dict, "permission", ref _intPermission, isWrite);
		_cachedIntPermission = _intPermission.Value;
		_cachedPermission = (EPermission)_cachedIntPermission;
		if (Permission == EPermission.Moder)
		{
			CVars.g_allowDMSpectate = true;
		}
		JSON.ReadWrite(dict, "repa", ref repa, isWrite);
		banned = new Int();
		if (!isWrite)
		{
			JSON.ReadWrite(dict, "banned", ref banned, isWrite);
		}
		if (!isWrite)
		{
			JSON.ReadWrite(dict, "is_suspect", ref isSuspected, isWrite);
		}
		try
		{
			JSON.ReadWrite(dict, "friendsAdded", ref friendsAdded, isWrite);
		}
		catch (Exception)
		{
		}
		JSON.ReadWrite(dict, "clanTag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "clanID", ref clanID, isWrite);
		JSON.ReadWrite(dict, "renameCount", ref nickChange, isWrite);
		JSON.ReadWrite(dict, "clan_earn", ref ClanEarn, isWrite);
		JSON.ReadWrite(dict, "clan_earn_proc", ref ClanEarnProc, isWrite);
		JSON.ReadWrite(dict, "clan_role", ref _clanRole, isWrite);
		JSON.ReadWrite(dict, "clan_place", ref ClanPlace, isWrite);
		JSON.ReadWrite(dict, "clan_name", ref ClanName, isWrite);
		JSON.ReadWrite(dict, "clan_message", ref ClanMessage, isWrite);
		if (string.IsNullOrEmpty(ClanMessage) && _clanRole > 2)
		{
			ClanMessage = Language.ClansDefaultMessage;
		}
		if (!isWrite)
		{
			CurrentProc = ClanEarnProc;
		}
		JSON.ReadWrite(dict, "clan_requests", ref ClanRequestsSended, isWrite);
		JSON.ReadWrite(dict, "isClanLeader", ref IsClanLeader, isWrite);
		JSON.ReadWrite(dict, "isWinner", ref IsWinner, isWrite);
		JSON.ReadWrite(dict, "wl_perm", ref wl_perm, isWrite);
		JSON.ReadWrite(dict, "wl_list", ref _watchlistUsersId, isWrite);
		if (!isWrite && _watchlistUsersId != null)
		{
			WatchlistUsersId.Clear();
			for (int i = 0; i < _watchlistUsersId.Length; i++)
			{
				WatchlistUsersId.Add(_watchlistUsersId[i]);
			}
		}
		if (Main.UserInfo.socialID == socialID)
		{
			JSON.ReadWrite(dict, "podgon", ref dailyBonus, isWrite);
		}
		try
		{
			JSON.ReadWrite(dict, "voteInfo", ref voteInfo, isWrite);
		}
		catch (Exception e)
		{
			Console.exception(e);
			voteInfo = new int[0];
		}
		if (banned > 0)
		{
			JSON.ReadWrite(dict, "banned_until", ref bannedUntil, isWrite);
			JSON.ReadWrite(dict, "reason", ref bannedReason, isWrite);
		}
		ArrayUtility.AdjustArraySize(ref suits, 5);
		for (int j = 0; j < suits.Length; j++)
		{
			int secondaryIndex = suits[j].secondaryIndex;
			int primaryIndex = suits[j].primaryIndex;
			bool secondaryMod = suits[j].secondaryMod;
			bool primaryMod = suits[j].primaryMod;
			JSON.ReadWrite(dict, "info" + j, ref suits[j], isWrite);
			if (Main.IsGameLoaded && this == Main.UserInfo && !isWrite)
			{
				suits[j].secondaryIndex = secondaryIndex;
				suits[j].primaryIndex = primaryIndex;
				suits[j].secondaryMod = secondaryMod;
				suits[j].primaryMod = primaryMod;
			}
			if (suits[j].secondaryIndex != 127 && !weaponsStates[suits[j].secondaryIndex].Unlocked)
			{
				suits[j].secondaryIndex = 0;
			}
			if (suits[j].primaryIndex != 127 && !weaponsStates[suits[j].primaryIndex].Unlocked)
			{
				suits[j].primaryIndex = 127;
			}
			if (suits[j].secondaryIndex != 127 && weaponsStates[suits[j].secondaryIndex].CurrentWeapon.weaponUseType == WeaponUseType.Primary)
			{
				suits[j].secondaryIndex = 0;
			}
			if (suits[j].primaryIndex != 127 && weaponsStates[suits[j].primaryIndex].CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
			{
				suits[j].primaryIndex = 127;
			}
			for (int k = 0; k < Math.Min(weaponsStates.Length, Globals.I.weapons.Length); k++)
			{
				if (Utility.IsModableWeapon((int)weaponsStates[k].CurrentWeapon.type))
				{
					suits[j].SetWtask(k, state: false);
				}
				else if (!weaponsStates[k].wtaskUnlocked && suits[j].GetWtask(k))
				{
					suits[j].SetWtask(k, state: false);
				}
			}
		}
		iWtaskCount = 0;
		for (int l = 0; l < Math.Min(weaponsStates.Length, Globals.I.weapons.Length); l++)
		{
			if (!weaponsStates[l].CurrentWeapon.isPremium)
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
		JSON.ReadWrite(dict, "unlockedSets", ref unlockedSets, isWrite);
		JSON.ReadWrite(dict, "settings", ref settings, isWrite);
		ConvertAwards(dict, isWrite);
		for (int m = 0; m < unlockedSets.Length; m++)
		{
			if (getLevel((float)currentXP) >= 10 * m)
			{
				unlockedSets[m] = 1;
			}
		}
		ClanRequestLeft();
		SetTotalClanRequest();
		if (dict.TryGetValue("gp_discount", out var value))
		{
			PersonaBankDiscount = new PersonalBankDiscount();
			PersonaBankDiscount.Read((Dictionary<string, object>)value);
		}
		else if (PersonaBankDiscount != null && PersonaBankDiscount.DiscountExists)
		{
			PersonaBankDiscount.CancelDiscount();
		}
		JSON.ReadWrite(dict, "is_imported", ref IsProfileTransfered, isWrite);
		JSON.ReadWrite(dict, "platform", ref SocialNet, isWrite);
	}

	protected void Convert(Dictionary<string, object> dict, bool isWrite, bool WPAK_Needed)
	{
		if (WPAK_Needed)
		{
			ArrayUtility.AdjustArraySize(ref weaponsStates, Globals.I.weapons.Length);
			ArrayUtility.AdjustArraySize(ref skillsInfos, Globals.I.skills.Length);
			ArrayUtility.AdjustArraySize(ref achievementsInfos, Globals.I.achievements.Length);
			ArrayUtility.AdjustArraySize(ref ClanSkillsInfos, Globals.I.ClanSkills.Length);
			JSON.ReadWrite(dict, "skills", ref skillsInfos, isWrite);
			playerClass = GetPlayerClass;
			JSON.ReadWrite(dict, "contracts", ref contractsInfo, isWrite);
			JSON.ReadWrite(dict, "weapons", ref weaponsStates, isWrite);
			JSON.ReadWrite(dict, "clan_skills", ref ClanSkillsInfos, isWrite);
			if (isWrite)
			{
				old_achievements = new int[achievementsInfos.Length];
				for (int i = 0; i < achievementsInfos.Length; i++)
				{
					old_achievements[i] = achievementsInfos[i].current;
				}
				JSON.ReadWrite(dict, "achievements", ref old_achievements, isWrite);
			}
			else if (userID != IDUtil.BotID)
			{
				JSON.ReadWrite(dict, "achievements", ref old_achievements, isWrite);
				for (int j = 0; j < old_achievements.Length; j++)
				{
					achievementsInfos[j].current = old_achievements[j];
				}
			}
		}
		Convert(dict, isWrite);
	}

	public new void Read(Dictionary<string, object> dict, bool WPAK)
	{
		userStats.Read((Dictionary<string, object>)dict["stats"]);
		socialInfo.Read((Dictionary<string, object>)dict["social"]);
		Convert((Dictionary<string, object>)dict["data"], isWrite: false, WPAK);
		_profileLoaded = true;
	}

	public void Write(Dictionary<string, object> dict, bool WPAK)
	{
		Convert(dict, isWrite: true, WPAK);
	}

	public string ToJSON(bool WPAK)
	{
		return ArrayUtility.ToJSON(ToDict(WPAK));
	}

	public Dictionary<string, object> ToDict(bool WPAK)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
		Write(dictionary2, WPAK);
		Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
		userStats.Write(dictionary3);
		if (WPAK)
		{
			dictionary.Add("stats", dictionary3);
		}
		dictionary.Add("data", dictionary2);
		dictionary.Add("class", (int)playerClass);
		return dictionary;
	}

	public Dictionary<string, object> ToServerDict()
	{
		bool flag = true;
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
		old_achievements = new int[achievementsInfos.Length];
		for (int i = 0; i < achievementsInfos.Length; i++)
		{
			old_achievements[i] = achievementsInfos[i].current;
		}
		JSON.ReadWrite(dictionary2, "achievements", ref old_achievements, isWrite: true);
		JSON.ReadWrite(dictionary2, "weapons", ref weaponsStates, isWrite: true);
		JSON.ReadWrite(dictionary2, "contracts", ref contractsInfo, isWrite: true);
		JSON.ReadWrite(dictionary2, "currentXP", ref currentXP, isWrite: true);
		JSON.ReadWrite(dictionary2, "delta_xp", ref DeltaExp, isWrite: true);
		JSON.ReadWrite(dictionary2, "delta_cr", ref DeltaCr, isWrite: true);
		JSON.ReadWrite(dictionary2, "killCount", ref killCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "deathCount", ref deathCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "winCount", ref winCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "lossCount", ref lossCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "hcCurrentXP", ref hcCurrentXP, isWrite: true);
		JSON.ReadWrite(dictionary2, "hcKillCount", ref hcKillCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "hcDeathCount", ref hcDeathCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "hcWinCount", ref hcWinCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "hcLossCount", ref hcLossCount, isWrite: true);
		JSON.ReadWrite(dictionary2, "votes", ref votes, isWrite: true);
		ConvertAwards(dictionary2, isWrite: true);
		dictionary.Add("stats", userStats.LegueSystemConvert());
		dictionary.Add("data", dictionary2);
		dictionary.Add("class", (int)playerClass);
		return dictionary;
	}

	public void FromJSON(string json, bool WPAK)
	{
		Read(ArrayUtility.FromJSON(json, string.Empty), WPAK);
	}

	public float maxXP(float exp)
	{
		return Globals.I.expTable[getLevel(exp) + 1];
	}

	public float minXP(float exp)
	{
		return Globals.I.expTable[getLevel(exp)];
	}

	public int getLevel(float exp)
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

	public int getWeaponLevel(int currentWeaponKill)
	{
		for (int i = 0; i < Globals.I.masteringTable.Length; i++)
		{
			if (currentWeaponKill < Globals.I.masteringTable[i])
			{
				return i - 1;
			}
		}
		return Globals.I.masteringTable.Length - 1;
	}

	public BaseWeapon getWeapon(int type)
	{
		return weaponsStates[type].CurrentWeapon;
	}

	public bool clanSkillUnlocked(Cl_Skills clanSkill)
	{
		if (Peer.HardcoreMode)
		{
			return false;
		}
		if (ClanSkillsInfos != null && clanSkill >= Cl_Skills.cl_efd && (int)clanSkill < ClanSkillsInfos.Length)
		{
			return ClanSkillsInfos[(int)clanSkill].IsUnlocked;
		}
		return false;
	}

	public void ClanRequestLeft()
	{
		if (currentLevel <= 10)
		{
			ClanRequestsLeft = 1 - ClanRequestsSended;
		}
		else
		{
			ClanRequestsLeft = currentLevel / 10 - ClanRequestsSended;
		}
	}

	public void SetTotalClanRequest()
	{
		if (currentLevel <= 10)
		{
			TotalClanRequests = 1;
		}
		else
		{
			TotalClanRequests = currentLevel / 10;
		}
	}

	public object Clone()
	{
		return MemberwiseClone();
	}
}
