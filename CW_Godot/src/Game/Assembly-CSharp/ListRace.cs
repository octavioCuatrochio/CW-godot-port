using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class ListRace : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClanListLoading, Language.ClanListLoadingDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Create race list", Color.grey);
		string text = "clans.php?action=list_clans";
		if (args.Length > 0 && args[0] is string)
		{
			string text2 = text;
			text = string.Concat(text2, "&searchTerm=", args[0], "&topType=", args[1]);
		}
		HtmlLayer.Request(text, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text, string url)
	{
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error"));
			if (Peer.Dedicated)
			{
				throw ex;
			}
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error"));
			return;
		}
		try
		{
			Dictionary<string, object>[] array = dictionary["list"] as Dictionary<string, object>[];
			if (array == null)
			{
				array = new Dictionary<string, object>[0];
			}
			Main.UserInfo.clanData.ParseClanInfo(array);
			Main.UserInfo.clanData.ongoing_race = (int)((Dictionary<string, object>)dictionary["race_info"])["ongoing_race"];
			Main.UserInfo.clanData.race_end = (string)((Dictionary<string, object>)dictionary["race_info"])["race_ends"];
			EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ClanListLoading, Language.ClanListLoadingFin, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		}
		catch (Exception ex2)
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ClanListLoading, Language.ClanListLoadingFin, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
			throw ex2;
		}
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClanListLoading, Language.ClanListLoadingErrDesc, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		FailedAction();
	}
}
