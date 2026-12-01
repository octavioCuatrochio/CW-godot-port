using System.Collections.Generic;

internal class ClanMemberInfo : Convertible
{
	public int order;

	public int memberUserID;

	public string memberSocialID = string.Empty;

	public float currentExp;

	public int Level;

	public float memberClass;

	public string memberNick = string.Empty;

	public string memberNickColor = "#FFFFFF";

	public string memberFName = string.Empty;

	public string memberLName = string.Empty;

	public float earnExp;

	public float earnProc;

	public int killCount;

	public int deathCount;

	public float reputation;

	public int proKills;

	public int achievements;

	public int contracts;

	public int role;

	public string Role => role switch
	{
		2 => "<color=#ffffff><size=13>" + Language.ClansOfficer + "</size></color>", 
		4 => "<color=#ffc600><size=13>" + Language.ClansLieutenant + "</size></color>", 
		8 => "<color=#ffc600><size=13>" + Language.ClansLeader + "</size></color>", 
		_ => "<color=#808080><size=13>" + Language.ClansContractor + "</size></color>", 
	};

	public ClanMemberInfo()
	{
	}

	public ClanMemberInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public ClanMemberInfo(ClanRequestInfo request)
	{
		memberUserID = request.userID;
		memberSocialID = request.socialID;
		currentExp = request.currentExp.Value;
		Level = request.level;
		memberClass = request.currentClass;
		memberNick = request.userNick;
		memberNickColor = request.userNickColor;
		memberFName = request.userFName;
		memberLName = request.userLName;
		earnExp = 0f;
		earnProc = 0f;
		killCount = request.killCount;
		deathCount = request.deathCount;
		reputation = request.reputation;
		proKills = request.prokills;
		achievements = request.achievements;
		contracts = request.contracts;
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
		JSON.ReadWrite(dict, "user_id", ref memberUserID, isWrite);
		JSON.ReadWrite(dict, "social_id", ref memberSocialID, isWrite);
		JSON.ReadWrite(dict, "curr_xp", ref currentExp, isWrite);
		if (!isWrite)
		{
			Level = GetPlayerLevel(currentExp);
		}
		JSON.ReadWrite(dict, "class", ref memberClass, isWrite);
		JSON.ReadWrite(dict, "user_name", ref memberNick, isWrite);
		JSON.ReadWrite(dict, "perk_states", ref memberNickColor, isWrite);
		if (!memberNickColor.StartsWith("#"))
		{
			memberNickColor = "#" + memberNickColor;
		}
		JSON.ReadWrite(dict, "first_name", ref memberFName, isWrite);
		JSON.ReadWrite(dict, "last_name", ref memberLName, isWrite);
		JSON.ReadWrite(dict, "earn", ref earnExp, isWrite);
		JSON.ReadWrite(dict, "earn_proc", ref earnProc, isWrite);
		JSON.ReadWrite(dict, "kill_count", ref killCount, isWrite);
		JSON.ReadWrite(dict, "death_count", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "repa", ref reputation, isWrite);
		JSON.ReadWrite(dict, "prokills", ref proKills, isWrite);
		JSON.ReadWrite(dict, "achievements", ref achievements, isWrite);
		JSON.ReadWrite(dict, "contracts", ref contracts, isWrite);
		JSON.ReadWrite(dict, "clan_role", ref role, isWrite);
	}
}
