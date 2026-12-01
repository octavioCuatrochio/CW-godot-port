using System;
using System.Collections.Generic;

[Serializable]
internal class MatchResultPlayerData : Convertible
{
	public int userID;

	public string socialID;

	public Float reputation;

	public string nick;

	public string nickColor = "#ffffff";

	public string clanTag;

	public bool isBear;

	public bool spectactor;

	public int level;

	public int killCount;

	public int deathCount;

	public int expa;

	public string kd_string;

	public Social socialInfo;

	public MatchResultPlayerData()
	{
	}

	public MatchResultPlayerData(ServerNetPlayer player)
	{
		userID = player.UserInfo.userID;
		socialID = player.UserInfo.socialID;
		reputation = new Float((float)player.UserInfo.repa);
		nick = player.UserInfo.nick;
		nickColor = player.UserInfo.nickColor;
		clanTag = player.UserInfo.clanTag;
		spectactor = player.playerInfo.playerType == PlayerType.spectactor;
		isBear = player.playerInfo.playerType == PlayerType.bear;
		level = player.playerInfo.level;
		killCount = player.Stats.kills;
		deathCount = player.Stats.deaths;
		expa = player.playerInfo.points;
		kd_string = $"{((deathCount == 0) ? ((float)killCount) : ((float)killCount / (float)deathCount)):0.00}";
		socialInfo = player.UserInfo.socialInfo;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "userID", ref userID, isWrite);
		JSON.ReadWrite(dict, "socialID", ref socialID, isWrite);
		JSON.ReadWrite(dict, "reputation", ref reputation, isWrite);
		JSON.ReadWrite(dict, "nick", ref nick, isWrite);
		JSON.ReadWrite(dict, "nickColor", ref nickColor, isWrite);
		JSON.ReadWrite(dict, "clanTag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "spectactor", ref spectactor, isWrite);
		JSON.ReadWrite(dict, "isBear", ref isBear, isWrite);
		JSON.ReadWrite(dict, "level", ref level, isWrite);
		JSON.ReadWrite(dict, "killCount", ref killCount, isWrite);
		JSON.ReadWrite(dict, "deathCount", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "expa", ref expa, isWrite);
		JSON.ReadWrite(dict, "kd_string", ref kd_string, isWrite);
		JSON.ReadWrite(dict, "socialInfo", ref socialInfo, isWrite);
	}
}
