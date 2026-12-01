using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
internal class AchievementInfo : Convertible
{
	public AchievementType type;

	public int count = 1;

	public int prize;

	private int _index;

	private ELanguage _cachedlanguage;

	private string _cachedName;

	private string _cachedDescription;

	public int current;

	private AchievementTarget target = AchievementTarget.any;

	private AchievementKillType killType = AchievementKillType.kill;

	public KillStreakEnum difficult;

	private WeaponSpecific weaponSpecific = WeaponSpecific.none;

	public WeaponNature weaponNature = WeaponNature.none;

	private int[] weaponsId;

	private bool hasOptic;

	private bool hasLTP;

	private bool hasKolimator;

	private bool hasGrip;

	private bool hasSS;

	private bool hasCompensator;

	private bool hasSlug;

	private WeaponSpecific enemyWeaponSpecific = WeaponSpecific.none;

	private bool atDeath;

	private bool lastClip;

	private GameMode mode = GameMode.none;

	private MatchResultInfo matchResult = MatchResultInfo.none;

	private bool noDeaths;

	private WeaponBlockUnlocked block = WeaponBlockUnlocked.none;

	private UnlockClassified classifier;

	public string name
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedName;
		}
	}

	public string description
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedDescription;
		}
	}

	public bool Complete => current >= count;

	public AchievementInfo()
	{
	}

	public AchievementInfo(Dictionary<string, object> dict, int index)
	{
		_index = index;
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite: false);
		JSON.ReadWrite(dict, "prize", ref prize, isWrite: false);
		if (type == AchievementType.kill)
		{
			JSON.ReadWriteEnum(dict, "target", ref target, isWrite: false);
			JSON.ReadWriteEnum(dict, "killType", ref killType, isWrite: false);
			JSON.ReadWriteEnum(dict, "difficult", ref difficult, isWrite: false);
			JSON.ReadWriteEnum(dict, "weaponType", ref weaponSpecific, isWrite: false);
			JSON.ReadWriteEnum(dict, "weaponNature", ref weaponNature, isWrite: false);
			JSON.ReadWrite(dict, "weaponsId", ref weaponsId, isWrite: false);
			JSON.ReadWrite(dict, "hasOptic", ref hasOptic, isWrite: false);
			JSON.ReadWrite(dict, "hasLTP", ref hasLTP, isWrite: false);
			JSON.ReadWrite(dict, "hasKolimator", ref hasKolimator, isWrite: false);
			JSON.ReadWrite(dict, "hasGrip", ref hasGrip, isWrite: false);
			JSON.ReadWrite(dict, "hasSS", ref hasSS, isWrite: false);
			JSON.ReadWrite(dict, "hasCompensator", ref hasCompensator, isWrite: false);
			JSON.ReadWrite(dict, "hasSlug", ref hasSlug, isWrite: false);
			JSON.ReadWriteEnum(dict, "enemyWeaponType", ref enemyWeaponSpecific, isWrite: false);
			JSON.ReadWrite(dict, "atDeath", ref atDeath, isWrite: false);
			JSON.ReadWrite(dict, "lastClip", ref lastClip, isWrite: false);
			JSON.ReadWrite(dict, "count", ref count, isWrite: false);
		}
		else if (type == AchievementType.matchResult)
		{
			JSON.ReadWriteEnum(dict, "GameMode", ref mode, isWrite: false);
			JSON.ReadWriteEnum(dict, "MatchResultInfo", ref matchResult, isWrite: false);
			JSON.ReadWrite(dict, "count", ref count, isWrite: false);
		}
		else if (type == AchievementType.wtaskComplete)
		{
			JSON.ReadWrite(dict, "count", ref count, isWrite: false);
		}
		else if (type == AchievementType.armoryUnlock)
		{
			JSON.ReadWriteEnum(dict, "WeaponBlockUnlocked", ref block, isWrite: false);
			JSON.ReadWriteEnum(dict, "UnlockClassified", ref classifier, isWrite: false);
			JSON.ReadWrite(dict, "count", ref count, isWrite: false);
		}
		else if (type == AchievementType.onlineTime)
		{
			JSON.ReadWrite(dict, "timeNeeded_Seconds", ref count, isWrite: false);
		}
		else if (type == AchievementType.sonarDetection)
		{
			JSON.ReadWrite(dict, "count", ref count, isWrite: false);
		}
	}

	private void RecacheStringsIfNeeded()
	{
		if (string.IsNullOrEmpty(_cachedName) || string.IsNullOrEmpty(_cachedDescription) || _cachedlanguage != Language.CurrentLanguage)
		{
			_cachedName = Globals.I.achievements[_index]["name"] as string;
			_cachedDescription = Globals.I.achievements[_index]["description"] as string;
			_cachedlanguage = Language.CurrentLanguage;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "current", ref current, isWrite);
	}

	public bool Kill(WeaponNature weaponNature, BaseWeapon killerWeapon, BaseWeapon iEnemyWeapon, AchievementTarget iBeef, AchievementKillType iKillType, KillStreakEnum iDifficult, bool iAtDeath, bool iLastClip)
	{
		bool flag = this.weaponNature == WeaponNature.none || BIT.AND((int)this.weaponNature, (int)weaponNature);
		if (weaponNature == WeaponNature.knife && !flag)
		{
			return false;
		}
		if (weaponNature == WeaponNature.grenade && !flag)
		{
			return false;
		}
		if (this.weaponNature != WeaponNature.none && !flag)
		{
			return false;
		}
		if (killerWeapon != null)
		{
			if (weaponSpecific != WeaponSpecific.none && !BIT.AND((int)weaponSpecific, (int)killerWeapon.weaponSpecific))
			{
				return false;
			}
			if (weaponsId != null && !weaponsId.Where((int id) => id == (int)killerWeapon.type).Any())
			{
				return false;
			}
			if (hasOptic && !killerWeapon.Optic)
			{
				return false;
			}
			if (hasLTP && !killerWeapon.LTP)
			{
				return false;
			}
			if (hasKolimator && !killerWeapon.Kolimator)
			{
				return false;
			}
			if (hasGrip && !killerWeapon.Grip)
			{
				return false;
			}
			if (hasSS && !killerWeapon.SS)
			{
				return false;
			}
			if (hasCompensator && !killerWeapon.Compensator)
			{
				return false;
			}
			if (hasSlug && !killerWeapon.Slug)
			{
				return false;
			}
		}
		if (iEnemyWeapon != null && enemyWeaponSpecific != WeaponSpecific.none && !BIT.AND((int)enemyWeaponSpecific, (int)iEnemyWeapon.weaponSpecific))
		{
			return false;
		}
		if (target != AchievementTarget.any && !BIT.AND((int)target, (int)iBeef))
		{
			return false;
		}
		if (killType != AchievementKillType.kill && !BIT.AND((int)killType, (int)iKillType))
		{
			return false;
		}
		if (difficult != KillStreakEnum.none && !BIT.AND((int)difficult, (int)iDifficult))
		{
			return false;
		}
		if (atDeath && !iAtDeath)
		{
			return false;
		}
		if (lastClip && !iLastClip)
		{
			return false;
		}
		return true;
	}

	public bool MatchResult(GameMode iMode, MatchResultInfo iMatchResult, bool iNoDeaths)
	{
		if (mode != GameMode.none && mode != iMode)
		{
			return false;
		}
		if (matchResult != MatchResultInfo.none && !BIT.AND((int)matchResult, (int)iMatchResult))
		{
			return false;
		}
		return !noDeaths || iNoDeaths;
	}

	public bool WtaskComplete(int iWtaskOpenedCount)
	{
		return count == 0 || iWtaskOpenedCount >= count;
	}

	public bool ArmoryUnlock(WeaponBlockUnlocked iBlock, UserInfo info)
	{
		if (block != WeaponBlockUnlocked.none && iBlock < block)
		{
			return false;
		}
		if (classifier != UnlockClassified.none)
		{
			int num = (int)block;
			if (classifier == UnlockClassified.pistols)
			{
				bool flag = true;
				int num2 = 0;
				for (int i = 0; i < info.weaponsStates.Length; i++)
				{
					WeaponInfo weaponInfo = info.weaponsStates[i];
					if (weaponInfo.GetWeapon.armoryBlock == num && weaponInfo.GetWeapon.weaponUseType == WeaponUseType.Secondary && !info.weaponsStates[i].Unlocked)
					{
						flag = false;
						break;
					}
					num2++;
				}
				if (count != 0 && count != num2)
				{
					return false;
				}
				if (!flag)
				{
					return false;
				}
			}
			if (classifier == UnlockClassified.automatic)
			{
				bool flag2 = true;
				int num3 = 0;
				for (int j = 0; j < info.weaponsStates.Length; j++)
				{
					WeaponInfo weaponInfo2 = info.weaponsStates[j];
					if (weaponInfo2.GetWeapon.armoryBlock == num && weaponInfo2.GetWeapon.weaponUseType == WeaponUseType.Primary && !info.weaponsStates[j].Unlocked)
					{
						flag2 = false;
						break;
					}
					num3++;
				}
				if (count != 0 && count != num3)
				{
					return false;
				}
				if (!flag2)
				{
					return false;
				}
			}
		}
		else
		{
			int num4 = 0;
			if (count != 0 && num4 < count)
			{
				return false;
			}
			int num5 = (int)block;
			num4 = 0;
			bool flag3 = true;
			for (int k = 0; k < info.weaponsStates.Length; k++)
			{
				WeaponInfo weaponInfo3 = info.weaponsStates[k];
				if (weaponInfo3.GetWeapon.armoryBlock == num5 && weaponInfo3.GetWeapon.weaponUseType == WeaponUseType.Secondary && !info.weaponsStates[k].Unlocked)
				{
					flag3 = false;
					break;
				}
				num4++;
			}
			if (count != 0 && count != num4)
			{
				return false;
			}
			if (!flag3)
			{
				return false;
			}
			flag3 = true;
			num4 = 0;
			for (int l = 0; l < info.weaponsStates.Length; l++)
			{
				WeaponInfo weaponInfo4 = info.weaponsStates[l];
				if (weaponInfo4.GetWeapon.armoryBlock == num5 && weaponInfo4.GetWeapon.weaponUseType == WeaponUseType.Primary && !info.weaponsStates[l].Unlocked)
				{
					flag3 = false;
					break;
				}
				num4++;
			}
			if (count != 0 && count != num4)
			{
				return false;
			}
			if (!flag3)
			{
				return false;
			}
		}
		return true;
	}

	public bool OnlineTime(int ITimeSeconds)
	{
		if (count != 0 && ITimeSeconds < count)
		{
			return false;
		}
		return true;
	}
}
