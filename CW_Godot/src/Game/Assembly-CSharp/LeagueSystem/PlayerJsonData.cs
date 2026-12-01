using System;

namespace LeagueSystem;

[Serializable]
internal class PlayerJsonData
{
	public string uid = string.Empty;

	public int wins;

	public int loss;

	public int leav;

	public int lp;

	public int lp_delta;

	public int team;

	public bool accept;

	public string player_class = string.Empty;

	public string curr_xp = string.Empty;

	public string social_id = string.Empty;

	public int clan_id = 4;

	public string user_name = string.Empty;

	public string tag = string.Empty;

	public string first_name = string.Empty;

	public string last_name = string.Empty;

	public int level;

	public float disconnect_time = -1f;

	public PlayerStatus status;

	public int isWinner;

	public int kills;

	public int deaths;

	public int timeOnline;

	public int timeHardcore;

	public int totalAmmo;

	public int totalDamage;

	public int headShots;

	public int doubleKills;

	public int doubleHeadShots;

	public int tripleKills;

	public int longShots;

	public int grenadeKills;

	public int suicides;

	public int rageKills;

	public int stormKills;

	public int proKills;

	public int legendaryKills;

	public int assists;

	public int teamKills;

	public int bearKills;

	public int usecKills;

	public int knifeKills;

	public int favGun;

	public int armstreaksEarned;

	public int armstreaksUsed;

	public int totalHits;

	public float delta_exp;

	public void SetRemoteData(RemoteMatchendPlayerData data)
	{
		wins = data.wins;
		lp = data.lp;
		lp_delta = data.lp_delta;
		loss = data.loss;
		leav = data.leav;
	}

	public void SetPlayerStats(Stats playerStats)
	{
		delta_exp = playerStats.obtainedXP;
		isWinner = playerStats.IsWinner;
		kills = playerStats.kills;
		deaths = playerStats.deaths;
		timeOnline = playerStats.timeOnline;
		timeHardcore = playerStats.timeHardcore;
		totalAmmo = playerStats.totalAmmo;
		totalDamage = playerStats.totalDamage;
		headShots = playerStats.headShots;
		doubleKills = playerStats.doubleKills;
		doubleHeadShots = playerStats.doubleHeadShots;
		tripleKills = playerStats.tripleKills;
		longShots = playerStats.longShots;
		grenadeKills = playerStats.grenadeKills;
		suicides = playerStats.suicides;
		rageKills = playerStats.rageKills;
		stormKills = playerStats.stormKills;
		proKills = playerStats.proKills;
		if (Globals.I.LegendaryKill)
		{
			legendaryKills = playerStats.legendaryKills;
		}
		assists = playerStats.assists;
		teamKills = playerStats.teamKills;
		bearKills = playerStats.bearKills;
		usecKills = playerStats.usecKills;
		knifeKills = playerStats.knifeKills;
		favGun = playerStats.favGun;
		armstreaksEarned = playerStats.armstreaksEarned;
		armstreaksUsed = playerStats.armstreaksUsed;
		totalHits = playerStats.totalHits;
	}
}
