using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class MatchResultData : Convertible
{
	public float oldXP;

	public float newXP;

	public int gainedCR;

	public int AchievementCR;

	public float XP_player_mult;

	public float XP_map_mult;

	public float CR_map_mult;

	public MatchResultPlayerData playerInfo;

	public bool teamWin;

	public int record;

	public int[] recordValues;

	public MatchResultPlayerData[] players;

	public MatchResultData bestPlayer;

	public MatchResultData worstPlayer;

	public int gameTotalTime;

	public int gameTotalDeaths;

	public int gameTotalKills;

	public int tax;

	public int sp_gained;

	public bool IsNight;

	public int matchEndBonus;

	public float ClanEarnProc;

	public int MpGained;

	public MatchResultData()
	{
	}

	public MatchResultData(ServerNetPlayer player)
	{
		oldXP = (float)player.UserInfo.currentXP;
		newXP = oldXP + player.ObtainedExp;
		AchievementCR = player.Stats.achivCR;
		gainedCR = Math.Max(Godot.Mathf.RoundToInt(player.Stats.obtainedXP * Main.GameModeInfo.incomeCoef), 0);
		if (IsNight && player.UserInfo.skillUnlocked(Skills.car_night))
		{
			gainedCR = Godot.Mathf.RoundToInt((float)gainedCR * 0.8f);
		}
		XP_player_mult = player.ExpMult;
		XP_map_mult = Main.GameModeInfo.expCoef;
		CR_map_mult = Main.GameModeInfo.incomeCoef;
		playerInfo = new MatchResultPlayerData(player);
		matchEndBonus = player.matchExpBonus;
		ClanEarnProc = player.UserInfo.ClanEarnProc;
		if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus3))
		{
			ClanEarnProc *= 1.2f;
		}
		else if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus2))
		{
			ClanEarnProc *= 1.1f;
		}
		else if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus1))
		{
			ClanEarnProc *= 1.05f;
		}
	}

	public MatchResultData(MatchResultData data, ServerNetPlayer player)
	{
		oldXP = (float)player.UserInfo.currentXP;
		newXP = oldXP + player.ObtainedExp;
		AchievementCR = player.Stats.achivCR;
		gainedCR = Math.Max(Godot.Mathf.CeilToInt(player.Stats.obtainedXP * Main.GameModeInfo.incomeCoef), 0);
		if (Peer.ServerGame.is_night && player.UserInfo.skillUnlocked(Skills.car_night))
		{
			gainedCR = Godot.Mathf.CeilToInt((float)gainedCR * 1.3f);
		}
		sp_gained = player.Stats.obtainedSP;
		IsNight = Peer.ServerGame.is_night && (player.UserInfo.skillUnlocked(Skills.car_night) || player.UserInfo.skillUnlocked(Skills.car_night2));
		XP_player_mult = player.ExpMult;
		XP_map_mult = Main.GameModeInfo.expCoef;
		CR_map_mult = Main.GameModeInfo.incomeCoef;
		playerInfo = new MatchResultPlayerData(player);
		teamWin = player.matchResultData.teamWin;
		record = player.matchResultData.record;
		recordValues = player.matchResultData.recordValues;
		bestPlayer = data.bestPlayer;
		worstPlayer = data.worstPlayer;
		players = data.players;
		tax = data.tax;
		matchEndBonus = player.matchExpBonus;
		ClanEarnProc = player.UserInfo.ClanEarnProc;
		MpGained = player.Stats.obtainedMP;
		if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus3))
		{
			ClanEarnProc *= 1.2f;
		}
		else if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus2))
		{
			ClanEarnProc *= 1.1f;
		}
		else if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_bonus1))
		{
			ClanEarnProc *= 1.05f;
		}
		gameTotalTime = data.gameTotalTime;
		gameTotalDeaths = data.gameTotalDeaths;
		gameTotalKills = data.gameTotalKills;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "oldXP", ref oldXP, isWrite);
		JSON.ReadWrite(dict, "newXP", ref newXP, isWrite);
		JSON.ReadWrite(dict, "AchievementCR", ref AchievementCR, isWrite);
		JSON.ReadWrite(dict, "gainedCR", ref gainedCR, isWrite);
		JSON.ReadWrite(dict, "XP_player_mult", ref XP_player_mult, isWrite);
		JSON.ReadWrite(dict, "XP_map_mult", ref XP_map_mult, isWrite);
		JSON.ReadWrite(dict, "CR_map_mult", ref CR_map_mult, isWrite);
		JSON.ReadWrite(dict, "playerInfo", ref playerInfo, isWrite);
		JSON.ReadWrite(dict, "teamWin", ref teamWin, isWrite);
		JSON.ReadWrite(dict, "record", ref record, isWrite);
		JSON.ReadWrite(dict, "recordValues", ref recordValues, isWrite);
		JSON.ReadWrite(dict, "players", ref players, isWrite);
		JSON.ReadWrite(dict, "bestPlayer", ref bestPlayer, isWrite);
		JSON.ReadWrite(dict, "worstPlayer", ref worstPlayer, isWrite);
		JSON.ReadWrite(dict, "gameTotalTime", ref gameTotalTime, isWrite);
		JSON.ReadWrite(dict, "gameTotalDeaths", ref gameTotalDeaths, isWrite);
		JSON.ReadWrite(dict, "gameTotalKills", ref gameTotalKills, isWrite);
		JSON.ReadWrite(dict, "isNight", ref IsNight, isWrite);
		JSON.ReadWrite(dict, "tax", ref tax, isWrite);
		JSON.ReadWrite(dict, "sp_gained", ref sp_gained, isWrite);
		JSON.ReadWrite(dict, "matchEndBonus", ref matchEndBonus, isWrite);
		JSON.ReadWrite(dict, "ClanEarnProc", ref ClanEarnProc, isWrite);
		JSON.ReadWrite(dict, "MpGained", ref MpGained, isWrite);
	}
}
