using System;
using System.Collections.Generic;
using LeagueGUI;
using CW.Port;
using CW.UI;

internal class LeagueInfo
{
	internal class SeasonPrize
	{
		public int Currency;

		public int Amount;

		public string AwardLink;

		public Texture2D AwardIcon;

		public bool IsGp => Currency > 1;
	}

	internal class AdInfo
	{
		public string Title;

		public string Description;

		public string AdLink;

		public bool Active;

		public Texture2D AdBanner;
	}

	public int SeasonType;

	public string SeasonName;

	public string SeasonDescription;

	public int SeasonOpenDate;

	public int SeasonCloseDate;

	public int SeasonUsersCount;

	public int SeasonMatchesCount;

	public int SeasonStatus;

	public List<SeasonPrize> SeasonPrizes = new List<SeasonPrize>();

	public AdInfo[] Ads;

	public bool Offseason;

	public int NextSeasonStart;

	public int UserId;

	public int UserLp;

	public string UserRank;

	public int UserLastReset;

	public int UserPLace;

	public int UserWins;

	public int UserLoss;

	public int UserLeave;

	public string Rules;

	public float AdShowTime;

	public int WinPoint;

	public int LosePoint;

	public int LeavePoint;

	public void ParseSeason(Dictionary<string, object> dictionary)
	{
		dictionary.TryGetValue("offseason", out var value);
		dictionary.TryGetValue("next_season_start", out var value2);
		if (Convert.ToBoolean(value))
		{
			Offseason = Convert.ToBoolean(value);
			NextSeasonStart = Convert.ToInt32(value2);
		}
		SeasonType = (int)dictionary["type"];
		SeasonName = (string)dictionary["name"];
		SeasonDescription = (string)dictionary["description"];
		SeasonOpenDate = (int)dictionary["date_open"];
		SeasonCloseDate = (int)dictionary["date_close"];
		SeasonUsersCount = (int)dictionary["users_count"];
		SeasonMatchesCount = (int)dictionary["matches_count"];
		SeasonStatus = (int)dictionary["status"];
		SeasonPrizes.Clear();
		foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)dictionary["prizes"])
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)item.Value;
			SeasonPrizes.Add(new SeasonPrize
			{
				Currency = (int)dictionary2["cur"],
				Amount = (int)dictionary2["sum"],
				AwardLink = (string)dictionary2["award"]
			});
		}
	}

	public void ParseAds(Dictionary<string, object>[] dictionary)
	{
		LeagueWindow.I.LeagueInfo.Ads = new AdInfo[dictionary.Length];
		int num = 0;
		foreach (Dictionary<string, object> dictionary2 in dictionary)
		{
			LeagueWindow.I.LeagueInfo.Ads[num] = new AdInfo
			{
				Title = (string)dictionary2["title"],
				Description = (string)dictionary2["description"],
				AdLink = (string)dictionary2["picture"],
				Active = (bool)dictionary2["status"]
			};
			num++;
		}
	}

	public void ParseUser(Dictionary<string, object> dictionary)
	{
		UserId = (int)dictionary["uid"];
		UserLp = (int)dictionary["lp"];
		UserRank = (string)dictionary["rank"];
		UserLastReset = (int)dictionary["last_reset"];
		UserPLace = (int)dictionary["place"];
		UserWins = (int)dictionary["wins"];
		UserLoss = (int)dictionary["loss"];
		UserLeave = (int)dictionary["leav"];
	}

	public void ParseRules(Dictionary<string, object> dictionary)
	{
		Rules = (string)dictionary["rules"];
	}
}
