using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class HallOfFameRequest : DatabaseEvent
{
	private HallOfFameGUI hallOfFame;

	private int move;

	private string aForvard = "&show=left";

	private string aBack = "&show=right";

	public override void Initialize(params object[] args)
	{
		hallOfFame = (HallOfFameGUI)Crypt.ResolveVariable(args, 1, 0);
		move = (int)Crypt.ResolveVariable(args, 0, 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRating, Language.CWMainLoadRatingDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("LoadRating", Color.grey);
		string empty = string.Empty;
		if (move == 1)
		{
			empty = aForvard;
		}
		if (move == 2)
		{
			empty = aBack;
		}
		HtmlLayer.Request("?action=hall_of_fame_unit" + empty, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info(text);
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Main.UserInfo.Permission >= EPermission.Admin)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error"));
			return;
		}
		if (!dictionary.ContainsKey("year") || !dictionary.ContainsKey("unit") || !dictionary.ContainsKey("month"))
		{
			OnFail(new Exception("Data Server Error"));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRating, Language.CWMainLoadRatingFinishedDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("LoadRating Finished", Color.green);
		int y = (int)dictionary["year"];
		int m = (int)dictionary["month"];
		bool lA = (bool)dictionary["leftArrow"];
		bool rA = (bool)dictionary["rightArrow"];
		if (hallOfFame != null)
		{
			hallOfFame.Parse((Dictionary<string, object>[])dictionary["unit"], y, m, lA, rA);
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRatingError, Language.CWMainLoadRatingErrorDesc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		Console.print(GetType().ToString() + " Error, Reload", Color.red);
		Console.exception(e);
	}
}
