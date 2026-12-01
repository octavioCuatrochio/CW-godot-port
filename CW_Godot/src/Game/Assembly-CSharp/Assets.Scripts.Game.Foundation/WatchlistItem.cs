using System.Collections.Generic;

namespace Assets.Scripts.Game.Foundation;

internal class WatchlistItem : Convertible
{
	public int UserId;

	public int PlayerLevel;

	public int PlayerClass;

	public int PlayerExp;

	public int PlayerKills;

	public int PlayerDeaths;

	public int PlayerReputation;

	public float Kd;

	public bool Canvote;

	public bool IsOnline;

	public string ClanTag;

	public string PlayerNickname;

	public string PlayerFirstname;

	public string PlayerLastname;

	public int OnlineType;

	public string Ip;

	public int Port;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "user_id", ref UserId, isWrite);
		JSON.ReadWrite(dict, "level", ref PlayerLevel, isWrite);
		JSON.ReadWrite(dict, "class", ref PlayerClass, isWrite);
		JSON.ReadWrite(dict, "exp", ref PlayerExp, isWrite);
		JSON.ReadWrite(dict, "kills", ref PlayerKills, isWrite);
		JSON.ReadWrite(dict, "deaths", ref PlayerDeaths, isWrite);
		JSON.ReadWrite(dict, "kd", ref Kd, isWrite);
		JSON.ReadWrite(dict, "repa", ref PlayerReputation, isWrite);
		JSON.ReadWrite(dict, "canvote", ref Canvote, isWrite);
		JSON.ReadWrite(dict, "online", ref IsOnline, isWrite);
		JSON.ReadWrite(dict, "onlineType", ref OnlineType, isWrite);
		JSON.ReadWrite(dict, "ip", ref Ip, isWrite);
		JSON.ReadWrite(dict, "port", ref Port, isWrite);
		JSON.ReadWrite(dict, "clanTag", ref ClanTag, isWrite);
		dict.TryGetValue("name", out var value);
		dict.TryGetValue("first_name", out var value2);
		dict.TryGetValue("last_name", out var value3);
		if (value != null)
		{
			PlayerNickname = value.ToString();
		}
		if (value2 != null)
		{
			PlayerFirstname = value2.ToString();
		}
		if (value3 != null)
		{
			PlayerLastname = value3.ToString();
		}
	}
}
