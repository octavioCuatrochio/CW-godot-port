using System;
using System.Collections.Generic;
using LeagueSystem;
using CW.Port;
using CW.UI;

[Serializable]
internal class Stats : Convertible
{
	public Int killDelta = new Int();

	public int timeOnline;

	public int timeHardcore;

	public int totalDamage;

	public int totalAmmo;

	public int headShots;

	public int doubleKills;

	public int doubleHeadShots;

	public int tripleKills;

	public int quadKills;

	public int longShots;

	public int grenadeKills;

	public int suicides;

	public int rageKills;

	public int stormKills;

	public int proKills;

	public int legendaryKills;

	public int assists;

	public int teamKills;

	public int usecKills;

	public int bearKills;

	public int knifeKills;

	public int sitkills;

	public int peepkills;

	public int vipkills;

	public int favGun;

	public int[] weaponKills = new int[0];

	public int creditsSpent;

	public int armstreaksEarned;

	public int armstreaksUsed;

	public int totalHits;

	public int matchesStarted;

	public int matchesEnded;

	public int wins;

	public int loses;

	public int kills;

	public int deaths;

	public int IsWinner;

	public float timeStart = -1f;

	public int timerOnline;

	public int achivCR;

	public float obtainedXP;

	public int obtainedSP;

	public int obtainedCR;

	public int obtainedMP;

	public int teamKillBuffer;

	public eTimer doubleKillTimer = new eTimer();

	public eTimer doubleHeadshotsTimer = new eTimer();

	public eTimer tripleKillTimer = new eTimer();

	public eTimer quadKillTimer = new eTimer();

	public int ongoingKills;

	private KillStreakEnum killStreak;

	private bool _receivedMortarEarlier;

	private bool _receivedSonarEarlier;

	public Dictionary<string, float> MasteringWeaponStats = new Dictionary<string, float>();

	public List<int> KillCheatButtons = new List<int>();

	public int[] StreaksArray => new int[16]
	{
		kills, headShots, doubleKills, tripleKills, longShots, grenadeKills, rageKills, stormKills, suicides, assists,
		proKills, sitkills, peepkills, doubleHeadShots, vipkills, quadKills
	};

	public int StreaksIndexes
	{
		get
		{
			KillStreakEnum killStreakEnum = KillStreakEnum.none;
			if (kills > 0)
			{
				killStreakEnum |= KillStreakEnum.kill;
			}
			if (headShots > 0)
			{
				killStreakEnum |= KillStreakEnum.headshot;
			}
			if (doubleKills > 0)
			{
				killStreakEnum |= KillStreakEnum.doubleKill;
			}
			if (tripleKills > 0)
			{
				killStreakEnum |= KillStreakEnum.trippleKill;
			}
			if (quadKills > 0)
			{
				killStreakEnum |= KillStreakEnum.quadkill;
			}
			if (longShots > 0)
			{
				killStreakEnum |= KillStreakEnum.longShot;
			}
			if (grenadeKills > 0)
			{
				killStreakEnum |= KillStreakEnum.grenade;
			}
			if (rageKills > 0)
			{
				killStreakEnum |= KillStreakEnum.rage;
			}
			if (stormKills > 0)
			{
				killStreakEnum |= KillStreakEnum.storm;
			}
			if (suicides > 0)
			{
				killStreakEnum |= KillStreakEnum.suicide;
			}
			if (proKills > 0)
			{
				killStreakEnum |= KillStreakEnum.prokill;
			}
			if (assists > 0)
			{
				killStreakEnum |= KillStreakEnum.assist;
			}
			if (vipkills > 0)
			{
				killStreakEnum |= KillStreakEnum.vipkill;
			}
			if (doubleHeadShots > 0)
			{
				killStreakEnum |= KillStreakEnum.doubleHeadshot;
			}
			for (int i = 0; i < Peer.ServerGame.ServerNetPlayers.Count; i++)
			{
				ServerNetPlayer serverNetPlayer = Peer.ServerGame.ServerNetPlayers[i];
				if (serverNetPlayer.Stats.kills > kills && kills != 0)
				{
					killStreakEnum--;
					break;
				}
				if (serverNetPlayer.Stats.headShots > headShots && headShots != 0)
				{
					killStreakEnum -= 2;
					break;
				}
				if (serverNetPlayer.Stats.doubleKills > doubleKills && doubleKills != 0)
				{
					killStreakEnum -= 4;
					break;
				}
				if (serverNetPlayer.Stats.tripleKills > tripleKills && tripleKills != 0)
				{
					killStreakEnum -= 8;
					break;
				}
				if (serverNetPlayer.Stats.quadKills > quadKills && quadKills != 0)
				{
					killStreakEnum -= 32768;
					break;
				}
				if (serverNetPlayer.Stats.longShots > longShots && longShots != 0)
				{
					killStreakEnum -= 16;
					break;
				}
				if (serverNetPlayer.Stats.grenadeKills > grenadeKills && grenadeKills != 0)
				{
					killStreakEnum -= 32;
					break;
				}
				if (serverNetPlayer.Stats.rageKills > doubleKills && doubleKills != 0)
				{
					killStreakEnum -= 64;
					break;
				}
				if (serverNetPlayer.Stats.stormKills > stormKills && stormKills != 0)
				{
					killStreakEnum -= 128;
					break;
				}
				if (serverNetPlayer.Stats.suicides > suicides && suicides != 0)
				{
					killStreakEnum -= 256;
					break;
				}
				if (serverNetPlayer.Stats.proKills > proKills && proKills != 0)
				{
					killStreakEnum -= 1024;
					break;
				}
				if (serverNetPlayer.Stats.assists > assists && assists != 0)
				{
					killStreakEnum -= 512;
					break;
				}
				if (serverNetPlayer.Stats.vipkills > vipkills && vipkills != 0)
				{
					killStreakEnum -= 16384;
					break;
				}
				if (serverNetPlayer.Stats.doubleHeadShots > doubleHeadShots && doubleHeadShots != 0)
				{
					killStreakEnum -= 8192;
					break;
				}
			}
			return (int)killStreakEnum;
		}
	}

	public string timeOnlineStr
	{
		get
		{
			int num = timeOnline / 3600;
			int num2 = (timeOnline - num * 3600) / 60;
			return num + " " + Language.H + " " + num2 + " " + Language.M;
		}
	}

	public string timeHardcoreStr => timeHardcore / 3600 + " " + Language.H + " " + (timeHardcore - timeHardcore / 3600 * 3600) / 60 + " " + Language.M;

	public Stats()
	{
	}

	public Stats(bool forceInit)
	{
		if (forceInit)
		{
			weaponKills = new int[Globals.I.weapons.Length];
			if (Peer.ServerGame != null)
			{
				timeStart = Peer.ServerGame.ServerTime;
			}
		}
	}

	public void AddDelta(Stats i)
	{
		timeOnline += i.timeOnline;
		timeHardcore += i.timeHardcore;
		totalDamage += i.totalDamage;
		totalAmmo += i.totalAmmo;
		headShots += i.headShots;
		doubleKills += i.doubleKills;
		doubleHeadShots += i.doubleHeadShots;
		tripleKills += i.tripleKills;
		longShots += i.longShots;
		grenadeKills += i.grenadeKills;
		suicides += i.suicides;
		rageKills += i.rageKills;
		stormKills += i.stormKills;
		proKills += i.proKills;
		if (Globals.I.LegendaryKill)
		{
			legendaryKills += i.legendaryKills;
		}
		assists += i.assists;
		teamKills += i.teamKills;
		usecKills += i.usecKills;
		bearKills += i.bearKills;
		knifeKills += i.knifeKills;
		favGun += i.favGun;
		ArrayUtility.AdjustArraySize(ref weaponKills, Globals.I.weapons.Length);
		for (int j = 0; j < Math.Min(weaponKills.Length, i.weaponKills.Length); j++)
		{
			weaponKills[j] += i.weaponKills[j];
		}
		creditsSpent += i.creditsSpent;
		armstreaksEarned += i.armstreaksEarned;
		armstreaksUsed += i.armstreaksUsed;
		totalHits += i.totalHits;
		matchesStarted += i.matchesStarted;
		matchesEnded += i.matchesEnded;
		KillCheatButtons.AddRange(i.KillCheatButtons);
	}

	public void Convert(Dictionary<string, object> dict, bool set)
	{
		JSON.ReadWrite(dict, "killDelta", ref killDelta, set);
		JSON.ReadWrite(dict, "delta_exp", ref obtainedXP, set);
		JSON.ReadWrite(dict, "timeOnline", ref timeOnline, set);
		JSON.ReadWrite(dict, "timeHardcore", ref timeHardcore, set);
		JSON.ReadWrite(dict, "totalAmmo", ref totalAmmo, set);
		JSON.ReadWrite(dict, "totalDamage", ref totalDamage, set);
		JSON.ReadWrite(dict, "headShots", ref headShots, set);
		JSON.ReadWrite(dict, "doubleKills", ref doubleKills, set);
		JSON.ReadWrite(dict, "doubleHeadShots", ref doubleHeadShots, set);
		JSON.ReadWrite(dict, "tripleKills", ref tripleKills, set);
		JSON.ReadWrite(dict, "longShots", ref longShots, set);
		JSON.ReadWrite(dict, "grenadeKills", ref grenadeKills, set);
		JSON.ReadWrite(dict, "suicides", ref suicides, set);
		JSON.ReadWrite(dict, "rageKills", ref rageKills, set);
		JSON.ReadWrite(dict, "stormKills", ref stormKills, set);
		JSON.ReadWrite(dict, "proKills", ref proKills, set);
		if (Globals.I.LegendaryKill)
		{
			JSON.ReadWrite(dict, "legendaryKills", ref legendaryKills, set);
		}
		JSON.ReadWrite(dict, "assists", ref assists, set);
		JSON.ReadWrite(dict, "teamKills", ref teamKills, set);
		JSON.ReadWrite(dict, "bearKills", ref bearKills, set);
		JSON.ReadWrite(dict, "usecKills", ref usecKills, set);
		JSON.ReadWrite(dict, "knifeKills", ref knifeKills, set);
		JSON.ReadWrite(dict, "favGun", ref favGun, set);
		ArrayUtility.AdjustArraySize(ref weaponKills, Globals.I.weapons.Length);
		JSON.ReadWrite(dict, "weaponKills", ref weaponKills, set);
		JSON.ReadWrite(dict, "creditsSpent", ref creditsSpent, set);
		JSON.ReadWrite(dict, "armstreaksEarned", ref armstreaksEarned, set);
		JSON.ReadWrite(dict, "armstreaksUsed", ref armstreaksUsed, set);
		JSON.ReadWrite(dict, "totalHits", ref totalHits, set);
		JSON.ReadWrite(dict, "matches_started", ref matchesStarted, set);
		JSON.ReadWrite(dict, "matches_ended", ref matchesEnded, set);
	}

	public Dictionary<string, object> LegueSystemConvert()
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		bool isWrite = true;
		JSON.ReadWrite(dictionary, "isWinner", ref IsWinner, isWrite);
		JSON.ReadWrite(dictionary, "kills", ref kills, isWrite);
		JSON.ReadWrite(dictionary, "deaths", ref deaths, isWrite);
		JSON.ReadWrite(dictionary, "timeOnline", ref timeOnline, isWrite);
		JSON.ReadWrite(dictionary, "timeHardcore", ref timeHardcore, isWrite);
		JSON.ReadWrite(dictionary, "totalAmmo", ref totalAmmo, isWrite);
		JSON.ReadWrite(dictionary, "totalDamage", ref totalDamage, isWrite);
		JSON.ReadWrite(dictionary, "headShots", ref headShots, isWrite);
		JSON.ReadWrite(dictionary, "doubleKills", ref doubleKills, isWrite);
		JSON.ReadWrite(dictionary, "doubleHeadShots", ref doubleHeadShots, isWrite);
		JSON.ReadWrite(dictionary, "tripleKills", ref tripleKills, isWrite);
		JSON.ReadWrite(dictionary, "longShots", ref longShots, isWrite);
		JSON.ReadWrite(dictionary, "grenadeKills", ref grenadeKills, isWrite);
		JSON.ReadWrite(dictionary, "suicides", ref suicides, isWrite);
		JSON.ReadWrite(dictionary, "rageKills", ref rageKills, isWrite);
		JSON.ReadWrite(dictionary, "stormKills", ref stormKills, isWrite);
		JSON.ReadWrite(dictionary, "proKills", ref proKills, isWrite);
		if (Globals.I.LegendaryKill)
		{
			JSON.ReadWrite(dictionary, "legendaryKills", ref legendaryKills, isWrite);
		}
		JSON.ReadWrite(dictionary, "assists", ref assists, isWrite);
		JSON.ReadWrite(dictionary, "teamKills", ref teamKills, isWrite);
		JSON.ReadWrite(dictionary, "bearKills", ref bearKills, isWrite);
		JSON.ReadWrite(dictionary, "usecKills", ref usecKills, isWrite);
		JSON.ReadWrite(dictionary, "knifeKills", ref knifeKills, isWrite);
		JSON.ReadWrite(dictionary, "favGun", ref favGun, isWrite);
		JSON.ReadWrite(dictionary, "armstreaksEarned", ref armstreaksEarned, isWrite);
		JSON.ReadWrite(dictionary, "armstreaksUsed", ref armstreaksUsed, isWrite);
		JSON.ReadWrite(dictionary, "totalHits", ref totalHits, isWrite);
		return dictionary;
	}

	public void StartStreak()
	{
		killStreak = KillStreakEnum.none;
	}

	public void EndStreak(ServerNetPlayer player)
	{
		if (NowEndStreak() != KillStreakEnum.none)
		{
			player.KillStreak(NowEndStreak());
		}
	}

	public KillStreakEnum NowEndStreak()
	{
		KillStreakEnum killStreakEnum = killStreak;
		if (BIT.AND((int)killStreakEnum, 1) && killStreakEnum != KillStreakEnum.kill)
		{
			killStreakEnum--;
		}
		if (BIT.AND((int)killStreakEnum, 2) && killStreakEnum != KillStreakEnum.headshot)
		{
			killStreakEnum -= 2;
		}
		if (BIT.AND((int)killStreakEnum, 32) && killStreakEnum != KillStreakEnum.grenade)
		{
			killStreakEnum -= 32;
		}
		return killStreakEnum;
	}

	public void Suicide(ServerNetPlayer target)
	{
		Kill(target);
		if (!target.playerInfo.skillUnlocked(Skills.car_suicide) && !Peer.HardcoreMode)
		{
			target.Exp(-10f, 0f);
		}
		suicides++;
		killStreak |= KillStreakEnum.suicide;
	}

	public void GrenadeKill(ServerNetPlayer player, ServerNetPlayer target)
	{
		if (!player.IsTeam(target))
		{
			grenadeKills++;
			killStreak |= KillStreakEnum.grenade;
		}
		foreach (ServerNetPlayer serverNetPlayer in Peer.ServerGame.ServerNetPlayers)
		{
			if (serverNetPlayer != player && serverNetPlayer.IsAlive && serverNetPlayer.playerInfo.skillUnlocked(Skills.mast_dest))
			{
				serverNetPlayer.Exp(5f, 0f);
			}
		}
		SafeKill(player, HeadShot: false, LongShot: false, target, WeaponNature.grenade);
	}

	public void ExternKill(ServerNetPlayer player, bool HeadShot, bool LongShot, ServerNetPlayer target)
	{
		tripleKillTimer.Stop();
		doubleKillTimer.Stop();
		doubleHeadshotsTimer.Stop();
		quadKillTimer.Stop();
		if (!(player == null))
		{
			SafeKill(player, HeadShot: false, LongShot: false, target, WeaponNature.mortar);
		}
	}

	public void SafeKill(ServerNetPlayer killer, bool HeadShot, bool LongShot, ServerNetPlayer target, WeaponNature nature, BaseWeapon weapon = null)
	{
		try
		{
			Kill(killer, HeadShot, LongShot, target, nature, weapon);
		}
		catch (Exception exception)
		{
			CW.Port.Log.Exception(exception);
		}
	}

	public void Kill(ServerNetPlayer killer, bool HeadShot, bool LongShot, ServerNetPlayer target, WeaponNature nature, BaseWeapon weapon = null)
	{
		if ((killer.UserInfo.clanID != 0 || target.UserInfo.clanID != 0) && killer.UserInfo.clanID == target.UserInfo.clanID && !ServerLeagueSystem.Enabled)
		{
			if (killer.IsTeam(target))
			{
				teamKillBuffer++;
				ServerNetPlayer serverNetPlayer = killer;
				float exp;
				if (Peer.HardcoreMode)
				{
					exp = ((!target.IsVip) ? (-50f) : ((0f - CVars.g_vipassistexp) * 2f));
				}
				else
				{
					exp = -10f;
				}
				serverNetPlayer.Exp(exp, 0f);
			}
			if (teamKillBuffer >= 5)
			{
				teamKills += teamKillBuffer;
			}
			Kill(target);
			return;
		}
		int num = 0;
		foreach (int value in Enum.GetValues(typeof(AimbotButtons)))
		{
			if ((killer.CheatButtons & (1 << num)) != 0)
			{
				KillCheatButtons.Add(killer.CheatButtons);
			}
			num++;
		}
		float num2 = 1f;
		Kill(target);
		bool flag = false;
		bool flag2 = false;
		if (Main.IsTeamGame)
		{
			flag = target.IsAssist(killer);
			if (killer.IsTeam(target))
			{
				flag2 = true;
			}
			if (flag2)
			{
				flag = false;
			}
			if (flag2)
			{
				teamKillBuffer++;
			}
			if (teamKillBuffer >= 5)
			{
				teamKills += teamKillBuffer;
			}
			if (target.IsBear && !flag2)
			{
				bearKills++;
				if (Main.IsTeamElimination)
				{
					Peer.ServerGame.BearWins(bearWins: false);
				}
			}
			if (!target.IsBear && !flag2)
			{
				usecKills++;
				if (Main.IsTeamElimination)
				{
					Peer.ServerGame.BearWins(bearWins: true);
				}
			}
		}
		if (flag2)
		{
			killer.Exp((!Peer.HardcoreMode) ? (-10) : (-50), 0f);
			return;
		}
		float num3 = 1f;
		if (killer.playerInfo.skillUnlocked(Skills.car_streak12))
		{
			num3 = 1.5f;
		}
		if (killer.playerInfo.skillUnlocked(Skills.mast_p) && nature == WeaponNature.pistol)
		{
			num2 *= 2f;
		}
		if (killer.playerInfo.skillUnlocked(Skills.mast_scout) && nature == WeaponNature.knife)
		{
			num2 *= 3f;
		}
		if (killer.playerInfo.skillUnlocked(Skills.mast_storm) && target.playerInfo.playerClass == PlayerClass.storm_trooper)
		{
			num2 *= 1.5f;
		}
		if (killer.Ammo != null && killer.playerInfo.clanSkillUnlocked(Cl_Skills.cl_sni1) && killer.playerInfo.playerClass == PlayerClass.sniper && killer.Ammo.CurrentWeapon.weaponNature == WeaponNature.sniper_rifle)
		{
			num2 *= 1.3f;
		}
		if (killer.playerInfo.clanSkillUnlocked(Cl_Skills.cl_train2) && target.UserInfo.clanID != 0 && target.UserInfo.clanID != killer.UserInfo.clanID)
		{
			num2 *= 1.1f;
		}
		ongoingKills++;
		kills++;
		if (nature == WeaponNature.knife)
		{
			knifeKills++;
		}
		if (CVars.g_radio)
		{
			if (killer.IsBear && Main.IsTargetDesignation)
			{
				System.Random random = new System.Random();
				int num4 = random.Next(3);
				if (num4 == 0)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed1, IsBear: true);
					Peer.ServerGame.Chat(killer, Language.StatsOneDone, ChatInfo.radio_message_at_hit);
				}
				if (num4 == 1)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed2, IsBear: true);
					Peer.ServerGame.Chat(killer, Language.StatsMinusOne, ChatInfo.radio_message_at_hit);
				}
				if (num4 == 2)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed3, IsBear: true);
					Peer.ServerGame.Chat(killer, Language.StatsThisOneDone, ChatInfo.radio_message_at_hit);
				}
			}
			else if (!killer.IsBear && Main.IsTargetDesignation)
			{
				System.Random random2 = new System.Random();
				int num5 = random2.Next(3);
				if (num5 == 0)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed1, IsBear: false);
					Peer.ServerGame.Chat(killer, Language.StatsOneDone, ChatInfo.radio_message_at_hit);
				}
				if (num5 == 1)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed2, IsBear: false);
					Peer.ServerGame.Chat(killer, Language.StatsMinusOne, ChatInfo.radio_message_at_hit);
				}
				if (num5 == 2)
				{
					Peer.ServerGame.Radio(RadioEnum.bear_killconfirmed3, IsBear: false);
					Peer.ServerGame.Chat(killer, Language.StatsThisOneDone, ChatInfo.radio_message_at_hit);
				}
			}
		}
		float num6 = 0f;
		if (target.IsVip)
		{
			killStreak |= KillStreakEnum.vipkill;
		}
		bool flag3 = weapon == null;
		Weapons type = ((!flag3) ? weapon.type : Weapons.none);
		bool isModable = !flag3 && weapon.IsModable;
		if (flag)
		{
			num6 = ((!target.IsVip) ? CVars.g_assistexp : CVars.g_vipassistexp);
			num6 = Godot.Mathf.CeilToInt(num6 * num2);
			float exp2 = killer.Exp(num6, killer.GetKillBonus(target));
			target.TransferAssistKill(killer);
			AddExpToWeapon(killer, type, isModable, exp2);
		}
		else if (target.IsVip)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.notify_message, Language.killedVIP);
			num6 = CVars.g_vipassistexp;
			if (killer.Ammo != null && killer.playerInfo.clanSkillUnlocked(Cl_Skills.cl_sni1) && killer.playerInfo.playerClass == PlayerClass.sniper && killer.Ammo.CurrentWeapon.weaponNature == WeaponNature.sniper_rifle)
			{
				num6 *= 1.3f;
			}
			float exp3 = killer.Exp(num6, killer.GetKillBonus(target));
			AddExpToWeapon(killer, type, isModable, exp3);
		}
		else
		{
			if (LongShot)
			{
				longShots++;
				killStreak |= KillStreakEnum.longShot;
				float num7 = 1f;
				if (killer.playerInfo.skillUnlocked(Skills.mast_sni))
				{
					num7 = 2f;
				}
				num6 = Godot.Mathf.CeilToInt(15f * num2 * num7);
				float exp4 = killer.Exp(num6, killer.GetKillBonus(target));
				AddExpToWeapon(killer, type, isModable, exp4);
			}
			else if (HeadShot)
			{
				headShots++;
				killStreak |= KillStreakEnum.headshot;
				num6 = Godot.Mathf.CeilToInt(10f * num2);
				float exp5 = killer.Exp(num6, killer.GetKillBonus(target));
				AddExpToWeapon(killer, type, isModable, exp5);
			}
			else
			{
				killStreak |= KillStreakEnum.kill;
				num6 = Godot.Mathf.CeilToInt(5f * num2);
				float exp6 = killer.Exp(num6, killer.GetKillBonus(target));
				AddExpToWeapon(killer, type, isModable, exp6);
			}
			if (killer.IsVip)
			{
				Peer.ServerGame.VIPMakeKill(num6);
			}
		}
		num6 = 0f;
		if (tripleKillTimer.Elapsed > CVars.g_killDelay)
		{
			tripleKillTimer.Stop();
		}
		if (quadKillTimer.Elapsed > CVars.g_killDelay)
		{
			quadKillTimer.Stop();
		}
		if (doubleKillTimer.Elapsed > CVars.g_killDelay)
		{
			doubleKillTimer.Stop();
		}
		if (doubleHeadshotsTimer.Elapsed > CVars.g_killDelay)
		{
			doubleHeadshotsTimer.Stop();
		}
		if (tripleKillTimer.Enabled)
		{
			doubleKillTimer.Stop();
			doubleHeadshotsTimer.Stop();
			tripleKillTimer.Stop();
			quadKillTimer.Start();
			tripleKills++;
			killStreak |= KillStreakEnum.trippleKill;
			if (BIT.AND((int)killStreak, 4))
			{
				killStreak -= 4;
			}
			num6 = 10f * num3;
			float exp7 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeTripleKill);
			}
			AddExpToWeapon(killer, type, isModable, exp7);
		}
		else if (quadKillTimer.Enabled)
		{
			tripleKillTimer.Stop();
			quadKillTimer.Stop();
			quadKills++;
			killStreak |= KillStreakEnum.quadkill;
			num6 = 20f * num3;
			float exp8 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeQuadKill);
			}
			AddExpToWeapon(killer, type, isModable, exp8);
		}
		else if (doubleHeadshotsTimer.Enabled && HeadShot)
		{
			doubleKillTimer.Stop();
			doubleHeadshotsTimer.Stop();
			tripleKillTimer.Start();
			doubleHeadShots++;
			killStreak |= KillStreakEnum.doubleHeadshot;
			if (!BIT.AND((int)killStreak, 8))
			{
				killStreak |= KillStreakEnum.doubleKill;
			}
			num6 = 15f * num3;
			float exp9 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeDoubleHeadshot);
			}
			AddExpToWeapon(killer, type, isModable, exp9);
		}
		else if (doubleKillTimer.Enabled)
		{
			doubleKillTimer.Stop();
			doubleHeadshotsTimer.Stop();
			tripleKillTimer.Start();
			doubleKills++;
			killStreak |= KillStreakEnum.doubleKill;
			num6 = 5f * num3;
			float exp10 = killer.Exp(num6, 0f);
			AddExpToWeapon(killer, type, isModable, exp10);
		}
		else
		{
			doubleKillTimer.Start();
			if (HeadShot)
			{
				doubleHeadshotsTimer.Start();
			}
		}
		num6 = 0f;
		if (ongoingKills == 5)
		{
			rageKills++;
			killStreak |= KillStreakEnum.rage;
			num6 = 15f * num3;
			float exp11 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeRageKill);
			}
			AddExpToWeapon(killer, type, isModable, exp11);
		}
		if (killer.UnlockClanSkill(Cl_Skills.cl_weap1) && killer.PlayerClass == PlayerClass.gunsmith && ongoingKills == 3)
		{
			_receivedSonarEarlier = true;
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerRecieveSonar);
			killer.ArmStreak(ArmstreakEnum.sonar);
		}
		else if (!_receivedSonarEarlier && ongoingKills == 4)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerRecieveSonar);
			killer.ArmStreak(ArmstreakEnum.sonar);
		}
		if (killer.UnlockClanSkill(Cl_Skills.cl_weap1) && killer.PlayerClass == PlayerClass.gunsmith && ongoingKills == 5)
		{
			_receivedMortarEarlier = true;
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerRecieveMortar);
			killer.ArmStreak(ArmstreakEnum.mortar);
		}
		else if (!_receivedMortarEarlier && ongoingKills == 6)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerRecieveMortar);
			killer.ArmStreak(ArmstreakEnum.mortar);
		}
		if (ongoingKills == 10)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerMakeStormKill);
			stormKills++;
			killStreak |= KillStreakEnum.storm;
			num6 = 40f * num3;
			float exp12 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeStormKill);
			}
			AddExpToWeapon(killer, type, isModable, exp12);
		}
		if (ongoingKills == 20)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerMakeProKill);
			proKills++;
			killStreak |= KillStreakEnum.prokill;
			num6 = 100f * num3;
			float exp13 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeProKill);
			}
			AddExpToWeapon(killer, type, isModable, exp13);
		}
		if (ongoingKills == 40 && Globals.I.LegendaryKill)
		{
			Peer.ServerGame.EventMessage(killer.Nick, ChatInfo.gameflow_message, Language.PlayerMakeLegendaryKill);
			legendaryKills++;
			killStreak |= KillStreakEnum.legendarykill;
			num6 = 500f * num3;
			float exp14 = killer.Exp(num6, 0f);
			if (Peer.HardcoreMode)
			{
				killer.EventMessage(string.Empty, ChatInfo.gameflow_message, Language.YouMadeProKill);
			}
			AddExpToWeapon(killer, type, isModable, exp14);
		}
	}

	public void Kill(ServerNetPlayer target)
	{
		target.Stats.doubleKillTimer.Stop();
		target.Stats.doubleHeadshotsTimer.Stop();
		target.Stats.tripleKillTimer.Stop();
		target.Stats.quadKillTimer.Stop();
		target.Stats.ongoingKills = 0;
		target.Stats.deaths++;
		if (Peer.HardcoreMode)
		{
			target.Exp(-2.5f, 0f);
		}
	}

	public void AddExpToWeapon(ServerNetPlayer player, Weapons type, bool isModable, float exp)
	{
		int num = Godot.Mathf.CeilToInt(exp);
		num *= player.WeaponExpMult;
		player.UserInfo.CurrentMpExp += num;
		player.ToClient("MasteringExpFromServer", num);
		if (player.UserInfo.CurrentMpExp >= Globals.I.MasteringExpToNextPoint)
		{
			player.Stats.obtainedMP++;
			player.UserInfo.CurrentMpExp -= Globals.I.MasteringExpToNextPoint;
			player.ToClient("MpFromServer", player.UserInfo.CurrentMpExp);
		}
		Dictionary<string, float> masteringWeaponStats = player.Stats.MasteringWeaponStats;
		if (!masteringWeaponStats.ContainsKey("general_exp"))
		{
			masteringWeaponStats.Add("general_exp", 0f);
		}
		Dictionary<string, float> dictionary2;
		Dictionary<string, float> dictionary = (dictionary2 = masteringWeaponStats);
		string key2;
		string key = (key2 = "general_exp");
		float num2 = dictionary2[key2];
		dictionary[key] = num2 + (float)num;
		if (type != Weapons.none && isModable)
		{
			int num3 = (int)type;
			string text = num3.ToString();
			if (!masteringWeaponStats.ContainsKey(text))
			{
				masteringWeaponStats.Add(text, 0f);
			}
			Dictionary<string, float> dictionary4;
			Dictionary<string, float> dictionary3 = (dictionary4 = masteringWeaponStats);
			string key3 = (key2 = text);
			num2 = dictionary4[key2];
			dictionary3[key3] = num2 + (float)num;
		}
	}
}
