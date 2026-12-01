using System;
using System.Reflection;

[Serializable]
[Obfuscation(Exclude = true)]
internal class LeagueRatingInfo
{
	public int uid;

	public int lp;

	public int wins;

	public int loss;

	public int leav;

	public string rank = "D";

	public int place;

	public int player_class;

	public int curr_xp;

	public string social_id = string.Empty;

	public int clan_id;

	public string user_name = string.Empty;

	public string tag = string.Empty;

	public string first_name = string.Empty;

	public string last_name = string.Empty;

	public int level;

	public bool online;

	public string lastOnline = string.Empty;

	public string onlineData = string.Empty;

	public int onlineType;
}
