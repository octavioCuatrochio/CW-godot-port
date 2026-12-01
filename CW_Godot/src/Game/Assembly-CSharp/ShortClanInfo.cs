using System;
using System.Collections.Generic;

[Serializable]
internal class ShortClanInfo : Convertible
{
	public DetailClanInfo DetailInfo;

	public int order;

	public int clanID;

	public int membersCount;

	public string tag = string.Empty;

	public string tagColor = "#ffffff";

	public string name = string.Empty;

	public string leaderNick = string.Empty;

	public string leaderNickColor = "#FFFFFF";

	public string leaderFname = string.Empty;

	public string leaderLname = string.Empty;

	public Float clanExp = new Float(0f);

	public Float raceExp = new Float(0f);

	public float leaderExp;

	public int clanLevel;

	public int clanLeaderLevel;

	public bool didRequest;

	public bool banned;

	public int racePlace;

	public int SocialNet;

	public ShortClanInfo()
	{
	}

	public ShortClanInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public void ReloadAdditionInfo(DatabaseEvent.SomeAction success, DatabaseEvent.SomeAction failed, bool forceReload = false)
	{
		if (DetailInfo == null || forceReload)
		{
			DetailInfo = new DetailClanInfo();
			Main.AddDatabaseRequestCallBack<LoadDetailInfo>(success, failed, new object[1] { this });
		}
		else
		{
			success();
		}
	}

	public void ParseDetailClanInfo(Dictionary<string, object> dict)
	{
		DetailInfo = new DetailClanInfo(dict);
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
		return Globals.I.clanExpTable.Length - 1;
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
		JSON.ReadWrite(dict, "tag", ref tag, isWrite);
		JSON.ReadWrite(dict, "tag_color", ref tagColor, isWrite);
		JSON.ReadWrite(dict, "name", ref name, isWrite);
		JSON.ReadWrite(dict, "clan_exp", ref clanExp, isWrite);
		if (!isWrite && clanExp < 0f)
		{
			clanExp = 0f;
		}
		if (!isWrite)
		{
			clanLevel = GetClanLevel(clanExp.Value);
		}
		JSON.ReadWrite(dict, "race_exp", ref raceExp, isWrite);
		JSON.ReadWrite(dict, "leader_nick", ref leaderNick, isWrite);
		JSON.ReadWrite(dict, "perk_states", ref leaderNickColor, isWrite);
		if (!leaderNickColor.StartsWith("#"))
		{
			leaderNickColor = "#" + leaderNickColor;
		}
		JSON.ReadWrite(dict, "leader_exp", ref leaderExp, isWrite);
		if (!isWrite)
		{
			clanLeaderLevel = GetPlayerLevel(leaderExp);
		}
		JSON.ReadWrite(dict, "leader_fname", ref leaderFname, isWrite);
		JSON.ReadWrite(dict, "leader_lname", ref leaderLname, isWrite);
		JSON.ReadWrite(dict, "members_count", ref membersCount, isWrite);
		JSON.ReadWrite(dict, "banned", ref banned, isWrite);
		JSON.ReadWrite(dict, "did_request", ref didRequest, isWrite);
		JSON.ReadWrite(dict, "platform", ref SocialNet, isWrite);
	}
}
