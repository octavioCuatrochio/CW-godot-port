using System;
using System.Collections.Generic;
using LeagueGUI;
using CW.Port;
using CW.UI;

internal class LoadLeagueInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=ladder/info", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception innerException)
		{
			CW.Port.Log.Error(new Exception("JSON:" + text, innerException));
			return;
		}
		dictionary.TryGetValue("result", out var value);
		if (value != null && (int)value != 0)
		{
			throw new Exception("Bad responce, result is: " + value);
		}
		Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dictionary["data"];
		LeagueWindow.I.LeagueInfo = new LeagueInfo();
		LeagueWindow.I.LeagueInfo.ParseSeason((Dictionary<string, object>)dictionary2["season"]);
		LeagueWindow.I.LeagueInfo.ParseUser((Dictionary<string, object>)dictionary2["user"]);
		LeagueWindow.I.LeagueInfo.ParseRules(dictionary2);
		if (!LeagueWindow.I.LeagueInfo.Offseason)
		{
			LeagueWindow.I.LeagueInfo.ParseAds((Dictionary<string, object>[])dictionary2["ads"]);
			if (dictionary2.TryGetValue("ads_settings", out var value2))
			{
				Dictionary<string, object> dictionary3 = (Dictionary<string, object>)value2;
				if (dictionary3.TryGetValue("show_interval", out var value3))
				{
					LeagueWindow.I.LeagueInfo.AdShowTime = Convert.ToSingle(value3);
				}
			}
			if (dictionary2.TryGetValue("lp_delta", out var value4))
			{
				Dictionary<string, object> dictionary4 = (Dictionary<string, object>)value4;
				if (dictionary4.TryGetValue("win", out var value5))
				{
					LeagueWindow.I.LeagueInfo.WinPoint = Convert.ToInt32(value5);
				}
				if (dictionary4.TryGetValue("los", out var value6))
				{
					LeagueWindow.I.LeagueInfo.LosePoint = Convert.ToInt32(value6);
				}
			}
		}
		SuccessAction();
	}
}
