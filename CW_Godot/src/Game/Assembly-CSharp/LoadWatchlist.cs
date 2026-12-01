using System;
using System.Collections.Generic;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

internal class LoadWatchlist : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=wl_list", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text) || text == "NULL")
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception message)
		{
			CW.Port.Log.Error(message);
			SuccessAction();
			return;
		}
		Main.Watchlist.Clear();
		if (((object[])dictionary["list"]).Length == 0)
		{
			SuccessAction();
			return;
		}
		Dictionary<string, object>[] array = (Dictionary<string, object>[])dictionary["list"];
		foreach (Dictionary<string, object> dict in array)
		{
			WatchlistItem watchlistItem = new WatchlistItem();
			watchlistItem.Read(dict);
			Main.Watchlist.Add(watchlistItem);
		}
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		FailedAction();
	}
}
