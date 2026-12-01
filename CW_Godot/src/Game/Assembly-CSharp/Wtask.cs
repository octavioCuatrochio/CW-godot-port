using System;
using System.Collections.Generic;

[Serializable]
internal class Wtask : Convertible
{
	public int count;

	private AchievementType type;

	private AchievementTarget beef = AchievementTarget.any;

	private AchievementKillType killType = AchievementKillType.kill;

	private KillStreakEnum difficult;

	private WeaponSpecific weaponType = WeaponSpecific.none;

	private bool atDeath;

	private bool lastClip;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite);
		if (type == AchievementType.kill)
		{
			JSON.ReadWrite(dict, "count", ref count, isWrite);
			JSON.ReadWriteEnum(dict, "beef", ref beef, isWrite);
			JSON.ReadWriteEnum(dict, "killType", ref killType, isWrite);
			JSON.ReadWriteEnum(dict, "difficult", ref difficult, isWrite);
			JSON.ReadWriteEnum(dict, "weaponType", ref weaponType, isWrite);
			JSON.ReadWrite(dict, "atDeath", ref atDeath, isWrite);
			JSON.ReadWrite(dict, "lastClip", ref lastClip, isWrite);
		}
	}

	public bool Kill(AchievementTarget iBeef, AchievementKillType iKillType, KillStreakEnum iDifficult, bool iAtDeath, bool iLastClip, WeaponSpecific iWeaponType)
	{
		if (beef != AchievementTarget.any && !BIT.AND((int)beef, (int)iBeef))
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
		if (weaponType != WeaponSpecific.none && !BIT.AND((int)weaponType, (int)iWeaponType))
		{
			return false;
		}
		return true;
	}
}
