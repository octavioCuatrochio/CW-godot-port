using System;
using CW.Port;
using CW.UI;

internal class AchievementsEngine
{
	public static int OpenedCount(OverviewInfo info)
	{
		int num = 0;
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			if (info.achievementsInfos[i].count == info.achievementsInfos[i].current)
			{
				num++;
			}
		}
		return num;
	}

	public static int Closest(OverviewInfo info)
	{
		float num = 0f;
		float num2 = 0f;
		int result = -1;
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			num2 = (float)info.achievementsInfos[i].current / (float)info.achievementsInfos[i].count;
			if (num2 > num && num2 != 1f)
			{
				num = num2;
				result = i;
			}
		}
		return result;
	}

	public static float Proc(OverviewInfo info, int achIdx)
	{
		if (Globals.I.achievements.Length > achIdx)
		{
			return (float)info.achievementsInfos[achIdx].current / (float)info.achievementsInfos[achIdx].count;
		}
		return 0f;
	}

	public static void Kill(ServerNetPlayer player, ServerNetPlayer target, AchievementTarget achivTarget, AchievementKillType killType, KillStreakEnum difficult, WeaponNature weaponNature, bool atDeath, bool lastClip, bool farmDetected = false)
	{
		if (player.IsDeadOrSpectactor || target.IsDeadOrSpectactor)
		{
			return;
		}
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type != AchievementType.kill)
			{
				continue;
			}
			try
			{
				if (achievementInfo.current >= achievementInfo.count || !achievementInfo.Kill(weaponNature, player.Ammo.CurrentWeapon, target.Ammo.CurrentWeapon, achivTarget, killType, difficult, atDeath, lastClip))
				{
					continue;
				}
				if (!farmDetected)
				{
					achievementInfo.current = Mathf.Min((int)((float)achievementInfo.current + player.achievementsMult), achievementInfo.count);
					int money = 0;
					if (achievementInfo.current == achievementInfo.count)
					{
						money = achievementInfo.prize;
					}
					player.RaiseAchievement(i, achievementInfo.current, money);
				}
				else
				{
					int money2 = 0;
					player.RaiseAchievement(i, achievementInfo.current, money2, farmDetected);
				}
			}
			catch (Exception e)
			{
				Console.exception(e);
				break;
			}
		}
	}

	public static void MatchResult(ServerNetPlayer player, GameMode mode, MatchResultInfo matchResult, bool noDeaths)
	{
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type == AchievementType.matchResult && player.UserInfo.achievementsInfos[i].current < achievementInfo.count && achievementInfo.MatchResult(mode, matchResult, noDeaths))
			{
				int money = 0;
				player.UserInfo.achievementsInfos[i].current = Mathf.Min((int)((float)player.UserInfo.achievementsInfos[i].current + player.achievementsMult), achievementInfo.count);
				if (player.UserInfo.achievementsInfos[i].current > achievementInfo.count)
				{
					player.UserInfo.achievementsInfos[i].current = achievementInfo.count;
				}
				if (player.UserInfo.achievementsInfos[i].current == achievementInfo.count)
				{
					break;
				}
				if (player.UserInfo.achievementsInfos[i].current == achievementInfo.count)
				{
					money = achievementInfo.prize;
				}
				player.RaiseAchievement(i, player.UserInfo.achievementsInfos[i].current, money);
			}
		}
	}

	public static void WtaskComplete(ServerNetPlayer player)
	{
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type == AchievementType.wtaskComplete && player.UserInfo.achievementsInfos[i].current < achievementInfo.count && achievementInfo.WtaskComplete(player.UserInfo.wtaskOpenedCount))
			{
				player.UserInfo.achievementsInfos[i].current = achievementInfo.count;
				int prize = achievementInfo.prize;
				player.RaiseAchievement(i, achievementInfo.count, prize);
			}
		}
	}

	public static void ArmoryUnlock(ServerNetPlayer player)
	{
		for (int i = 0; i < Globals.I.achievements.Length; i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type == AchievementType.armoryUnlock && player.UserInfo.achievementsInfos[i].current < achievementInfo.count && achievementInfo.ArmoryUnlock((WeaponBlockUnlocked)(player.UserInfo.currentLevel / 10), player.UserInfo))
			{
				int money = 0;
				player.UserInfo.achievementsInfos[i].current++;
				if (player.UserInfo.achievementsInfos[i].current == achievementInfo.count)
				{
					break;
				}
				if (player.UserInfo.achievementsInfos[i].current == achievementInfo.count)
				{
					money = achievementInfo.prize;
				}
				player.RaiseAchievement(i, achievementInfo.count, money);
			}
		}
	}

	public static void OnlineTime(ServerNetPlayer player, int totalSeconds)
	{
		for (int i = 0; i < Mathf.Min(Globals.I.achievements.Length, Globals.I.achievements.Length); i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type == AchievementType.onlineTime && player.UserInfo.achievementsInfos[i].current < achievementInfo.count && achievementInfo.OnlineTime(totalSeconds))
			{
				int prize = achievementInfo.prize;
				player.UserInfo.achievementsInfos[i].current = achievementInfo.count;
				player.RaiseAchievement(i, achievementInfo.count, prize);
			}
		}
	}

	public static void SonarDetect(ServerNetPlayer player)
	{
		for (int i = 0; i < Mathf.Min(Globals.I.achievements.Length, Globals.I.achievements.Length); i++)
		{
			AchievementInfo achievementInfo = player.UserInfo.achievementsInfos[i];
			if (achievementInfo.type != AchievementType.sonarDetection)
			{
				continue;
			}
			int money = 0;
			if (player.UserInfo.achievementsInfos[i].current < achievementInfo.count)
			{
				player.UserInfo.achievementsInfos[i].current = Mathf.Min((int)((float)player.UserInfo.achievementsInfos[i].current + player.achievementsMult), achievementInfo.count);
				if (player.UserInfo.achievementsInfos[i].current > achievementInfo.count)
				{
					player.UserInfo.achievementsInfos[i].current = achievementInfo.count;
				}
				if (player.UserInfo.achievementsInfos[i].current == achievementInfo.count)
				{
					money = achievementInfo.prize;
				}
				player.RaiseAchievement(i, player.UserInfo.achievementsInfos[i].current, money);
			}
		}
	}
}
