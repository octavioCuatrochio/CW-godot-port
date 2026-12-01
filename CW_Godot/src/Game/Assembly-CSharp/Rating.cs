using System;
using System.Collections.Generic;

[Serializable]
internal class Rating : Convertible
{
	public int place;

	public int level;

	public int userID;

	public string name;

	public string clanTag;

	public string first_name;

	public string last_name;

	public string nameColor = "#FFFFFF";

	public float exp;

	public int kills;

	public int deaths;

	public float kd;

	public Float repa;

	public string kd_string;

	public bool online;

	public string lastOnline;

	public string onlineData;

	public int onlineType;

	public string ip = string.Empty;

	public int port = -1;

	public int class_int;

	public int SeasonReward;

	public int SocialNet;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "place", ref place, isWrite);
		JSON.ReadWrite(dict, "level", ref level, isWrite);
		JSON.ReadWrite(dict, "user_id", ref userID, isWrite);
		JSON.ReadWrite(dict, "clanTag", ref clanTag, isWrite);
		JSON.ReadWrite(dict, "exp", ref exp, isWrite);
		JSON.ReadWrite(dict, "kills", ref kills, isWrite);
		JSON.ReadWrite(dict, "deaths", ref deaths, isWrite);
		JSON.ReadWrite(dict, "kd", ref kd, isWrite);
		JSON.ReadWrite(dict, "repa", ref repa, isWrite);
		kd_string = $"{kd:0.00}";
		JSON.ReadWrite(dict, "online", ref online, isWrite);
		JSON.ReadWrite(dict, "lastOnline", ref lastOnline, isWrite);
		JSON.ReadWrite(dict, "onlineData", ref onlineData, isWrite);
		JSON.ReadWrite(dict, "onlineType", ref onlineType, isWrite);
		JSON.ReadWrite(dict, "ip", ref ip, isWrite);
		JSON.ReadWrite(dict, "port", ref port, isWrite);
		JSON.ReadWrite(dict, "class", ref class_int, isWrite);
		if (class_int >= 7)
		{
			class_int = 0;
		}
		dict.TryGetValue("name", out var value);
		dict.TryGetValue("perk_states", out var value2);
		dict.TryGetValue("first_name", out var value3);
		dict.TryGetValue("last_name", out var value4);
		if (value != null)
		{
			name = value.ToString();
		}
		if (value2 != null)
		{
			nameColor = value2.ToString();
			if (!nameColor.StartsWith("#"))
			{
				nameColor = "#" + nameColor;
			}
		}
		if (value3 != null)
		{
			first_name = value3.ToString();
		}
		if (value4 != null)
		{
			last_name = value4.ToString();
		}
		JSON.ReadWrite(dict, "platform", ref SocialNet, isWrite);
		JSON.ReadWrite(dict, "season_reward", ref SeasonReward, isWrite);
	}
}
