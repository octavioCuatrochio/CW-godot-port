using System;
using System.Collections.Generic;

[Serializable]
internal class DetailClanInfo : Convertible
{
	public ClanMemberInfo[] MemberList = new ClanMemberInfo[0];

	public ClanRequestInfo[] RequestList = new ClanRequestInfo[0];

	public int order;

	public int clanID;

	public string clanTag = string.Empty;

	public string clanTagColor = string.Empty;

	public string clanName = string.Empty;

	public float clanExp;

	public float raceExp;

	public int leaderID;

	public string leaderNick = string.Empty;

	public string leaderNickColor = "#FFFFFF";

	public string leaderFName = string.Empty;

	public string leaderLName = string.Empty;

	public Float leaderExp = 0f;

	public float leaderReputation;

	public int leaderClass;

	public int leaderKills;

	public int leaderDeath;

	public int currentMemberCount;

	public int maxMemberCount;

	public int raceWins;

	public int place;

	public bool didRequest;

	public string clanURL = string.Empty;

	public long clanCR;

	public int clanGP;

	public int clanBG;

	public int clanLevel;

	public int leaderLevel;

	public float nextLevelExp;

	public DetailClanInfo()
	{
	}

	public DetailClanInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public void ParseClanMemberList(Dictionary<string, object>[] dict)
	{
		MemberList = new ClanMemberInfo[dict.Length];
		for (int i = 0; i < dict.Length; i++)
		{
			MemberList[i] = new ClanMemberInfo(dict[i]);
		}
	}

	public void ParseRequestList(Dictionary<string, object>[] dict)
	{
		if (dict.Length != 0)
		{
			RequestList = new ClanRequestInfo[dict.Length];
			for (int i = 0; i < dict.Length; i++)
			{
				RequestList[i] = new ClanRequestInfo(dict[i]);
			}
		}
	}

	private int GetClanLevel(float exp)
	{
		if (exp < 0f)
		{
			exp = 0f;
		}
		for (int i = 0; i < Globals.I.clanExpTable.Length; i++)
		{
			if (exp < (float)Globals.I.clanExpTable[i])
			{
				return i - 1;
			}
		}
		return 0;
	}

	private float GetNextLevelExp(float exp)
	{
		int num = Globals.I.clanExpTable.Length;
		if (exp <= 0f)
		{
			return Globals.I.clanExpTable[1];
		}
		for (int i = 0; i < num; i++)
		{
			if (exp < (float)Globals.I.clanExpTable[i])
			{
				return Globals.I.clanExpTable[i];
			}
		}
		return (num > 0) ? Globals.I.clanExpTable[num - 1] : 0;
	}

	private int GetPlayerLevel(float exp)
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

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "order", ref order, isWrite);
		JSON.ReadWrite(dict, "clan_id", ref clanID, isWrite);
		JSON.ReadWrite(dict, "tag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "tag_color", ref clanTagColor, isWrite);
		JSON.ReadWrite(dict, "name", ref clanName, isWrite);
		JSON.ReadWrite(dict, "clan_exp", ref clanExp, isWrite);
		if (!isWrite && clanExp < 0f)
		{
			clanExp = 0f;
		}
		if (!isWrite)
		{
			clanLevel = GetClanLevel(clanExp);
		}
		if (!isWrite)
		{
			nextLevelExp = GetNextLevelExp(clanExp);
		}
		JSON.ReadWrite(dict, "race_exp", ref raceExp, isWrite);
		JSON.ReadWrite(dict, "leader", ref leaderID, isWrite);
		JSON.ReadWrite(dict, "leader_nick", ref leaderNick, isWrite);
		JSON.ReadWrite(dict, "perk_states", ref leaderNickColor, isWrite);
		if (!leaderNickColor.StartsWith("#"))
		{
			leaderNickColor = "#" + leaderNickColor;
		}
		JSON.ReadWrite(dict, "leader_fname", ref leaderFName, isWrite);
		JSON.ReadWrite(dict, "leader_lname", ref leaderLName, isWrite);
		JSON.ReadWrite(dict, "leader_exp", ref leaderExp, isWrite);
		if (!isWrite)
		{
			leaderLevel = GetPlayerLevel(leaderExp.Value);
		}
		JSON.ReadWrite(dict, "leader_reputation", ref leaderReputation, isWrite);
		JSON.ReadWrite(dict, "leader_class", ref leaderClass, isWrite);
		JSON.ReadWrite(dict, "leader_kills", ref leaderKills, isWrite);
		JSON.ReadWrite(dict, "leader_death", ref leaderDeath, isWrite);
		JSON.ReadWrite(dict, "members_count", ref currentMemberCount, isWrite);
		JSON.ReadWrite(dict, "max_users", ref maxMemberCount, isWrite);
		JSON.ReadWrite(dict, "race_wins", ref raceWins, isWrite);
		JSON.ReadWrite(dict, "place", ref place, isWrite);
		JSON.ReadWrite(dict, "did_request", ref didRequest, isWrite);
		JSON.ReadWrite(dict, "clan_url", ref clanURL, isWrite);
		JSON.ReadWrite(dict, "clan_cr", ref clanCR, isWrite);
		JSON.ReadWrite(dict, "clan_gp", ref clanGP, isWrite);
		JSON.ReadWrite(dict, "clan_bg", ref clanBG, isWrite);
	}
}
