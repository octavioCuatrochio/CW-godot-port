using System;

[Serializable]
internal class WtasksEngine
{
	public static void Kill(ServerNetPlayer iKiller, AchievementTarget beef, AchievementKillType killType, KillStreakEnum difficult, bool atDeath, bool lastClip, WeaponSpecific weaponType, bool farmDetected = false)
	{
		BaseWeapon currentWeapon = iKiller.Ammo.CurrentWeapon;
		if ((currentWeapon.isPremium && !currentWeapon.forceEnableWtask) || iKiller.UserInfo.weaponsStates[(int)currentWeapon.type].wtaskUnlocked || !currentWeapon.wtask.Kill(beef, killType, difficult, atDeath, lastClip, weaponType))
		{
			return;
		}
		if (!farmDetected)
		{
			for (int i = 0; (float)i < iKiller.wtaskMult; i++)
			{
				iKiller.UserInfo.weaponsStates[(int)currentWeapon.type].wtaskCurrent++;
				if (iKiller.UserInfo.weaponsStates[(int)currentWeapon.type].wtaskCurrent == (float)iKiller.UserInfo.weaponsStates[(int)currentWeapon.type].GetWeapon.wtask.count)
				{
					break;
				}
			}
		}
		iKiller.RaiseWtask((int)currentWeapon.type, (int)iKiller.UserInfo.weaponsStates[(int)currentWeapon.type].wtaskCurrent, farmDetected);
	}
}
