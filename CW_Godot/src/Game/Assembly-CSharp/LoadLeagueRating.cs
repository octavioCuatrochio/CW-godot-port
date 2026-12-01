using System;
using System.Collections.Generic;
using System.Reflection;
using JsonFx.Json;
using LeagueGUI;
using CW.Port;
using CW.UI;

internal class LoadLeagueRating : DatabaseEvent
{
	[Obfuscation(Exclude = true)]
	private class JsonLeagueRatingData
	{
		public int result;

		public List<LeagueRatingInfo> data = new List<LeagueRatingInfo>();
	}

	private static float _lockTimeout;

	public override void Initialize(params object[] args)
	{
		if (_lockTimeout > CW.Port.GameTime.time)
		{
			SuccessAction();
			return;
		}
		if (LeagueWindow.I.LeagueRatingInfo == null || LeagueWindow.I.LeagueRatingInfo.Length < 1)
		{
			_lockTimeout = CW.Port.GameTime.time + 10f;
		}
		else
		{
			_lockTimeout = CW.Port.GameTime.time + 30f;
		}
		bool flag = (bool)Crypt.ResolveVariable(args, false, 0);
		string actions = "adm.php?q=ladder/rating";
		if (flag)
		{
			actions = "adm.php?q=ladder/selfrating";
		}
		if (LeagueWindow.I.LeagueInfo.Offseason)
		{
			actions = "adm.php?q=ladder/rating/prev";
		}
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		try
		{
			JsonLeagueRatingData jsonLeagueRatingData = JsonReader.Deserialize<JsonLeagueRatingData>(text);
			LeagueWindow.I.LeagueRatingInfo = jsonLeagueRatingData.data.ToArray();
			SuccessAction();
		}
		catch (Exception ex)
		{
			throw ex;
		}
	}
}
