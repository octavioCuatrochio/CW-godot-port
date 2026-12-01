using System;
using System.Collections.Generic;

[Serializable]
internal class ClanRequestInfo : Convertible
{
	public int place;

	public int userID;

	public string socialID = string.Empty;

	public Float currentExp = new Float(0f);

	public int currentClass;

	public string userNick = string.Empty;

	public string userNickColor = "#FFFFFF";

	public string userFName = string.Empty;

	public string userLName = string.Empty;

	public int killCount;

	public int deathCount;

	public int reputation;

	public int prokills;

	public int achievements;

	public int contracts;

	public int level;

	public ClanRequestInfo()
	{
	}

	public ClanRequestInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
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
		JSON.ReadWrite(dict, "place", ref place, isWrite);
		JSON.ReadWrite(dict, "user_id", ref userID, isWrite);
		JSON.ReadWrite(dict, "social_id", ref socialID, isWrite);
		JSON.ReadWrite(dict, "curr_xp", ref currentExp, isWrite);
		level = GetPlayerLevel(currentExp.Value);
		JSON.ReadWrite(dict, "class", ref currentClass, isWrite);
		JSON.ReadWrite(dict, "user_name", ref userNick, isWrite);
		JSON.ReadWrite(dict, "perk_states", ref userNickColor, isWrite);
		if (!userNickColor.StartsWith("#"))
		{
			userNickColor = "#" + userNickColor;
		}
		JSON.ReadWrite(dict, "first_name", ref userFName, isWrite);
		JSON.ReadWrite(dict, "last_name", ref userLName, isWrite);
		JSON.ReadWrite(dict, "kill_count", ref killCount, isWrite);
		JSON.ReadWrite(dict, "death_count", ref deathCount, isWrite);
		JSON.ReadWrite(dict, "repa", ref reputation, isWrite);
		JSON.ReadWrite(dict, "prokills", ref prokills, isWrite);
		JSON.ReadWrite(dict, "achievements", ref achievements, isWrite);
		JSON.ReadWrite(dict, "contracts", ref contracts, isWrite);
	}
}
