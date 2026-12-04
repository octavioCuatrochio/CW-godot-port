using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/LoadClanRating")]
internal class LoadClanRating : DatabaseEvent
{
	private float updateRatingTime;

	public override void Initialize(params object[] args)
	{
		if (!(updateRatingTime > (CW.Port.GameTime.realtimeSinceStartup)))
		{
			updateRatingTime = (CW.Port.GameTime.realtimeSinceStartup) + 60f;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRating, Language.CWMainLoadRatingDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
			Console.print("LoadRating", Color.grey);
			HtmlLayer.Request("?action=getClanRating", OnResponse, OnFail, string.Empty, string.Empty);
		}
	}

	protected override void OnResponse(string text)
	{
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
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error"));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRating, Language.CWMainLoadRatingFinishedDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("LoadRating Finished", Color.green);
		if (!dictionary.ContainsKey("data"))
		{
			Main.ClanRatingTable = new ClanRating[0];
			return;
		}
		Main.ClanRatingTable = new ClanRating[((Dictionary<string, object>[])dictionary["data"]).Length];
		int num = 0;
		Dictionary<string, object>[] array = (Dictionary<string, object>[])dictionary["data"];
		foreach (Dictionary<string, object> dict in array)
		{
			Main.ClanRatingTable[num] = new ClanRating();
			Main.ClanRatingTable[num].Read(dict);
			num++;
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRatingError, Language.CWMainLoadRatingErrorDesc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		Console.print(GetType().ToString() + " Error, Reload", Color.red);
		Console.exception(e);
	}
}
