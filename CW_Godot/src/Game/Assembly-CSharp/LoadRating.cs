using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/LoadRating")]
internal class LoadRating : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 1, 0);
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 1);
		bool flag = (bool)Crypt.ResolveVariable(args, false, 2);
		bool flag2 = (bool)Crypt.ResolveVariable(args, false, 3);
		bool flag3 = (bool)Crypt.ResolveVariable(args, false, 4);
		bool flag4 = (bool)Crypt.ResolveVariable(args, false, 5);
		CarrierGUI carrierGUI = Forms.Get(typeof(CarrierGUI)) as CarrierGUI;
		carrierGUI.ratingLoading = true;
		carrierGUI.ratingLoaded = false;
		EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRating, Language.CWMainLoadRatingDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("LoadRating", Color.grey);
		string text2 = ((!flag4) ? "getrating" : "getSeasonRating");
		HtmlLayer.Request("?action=" + text2 + "&type=" + num + ((!(text != string.Empty)) ? string.Empty : ("&search=" + CW.Port.WebRequest.EscapeURL(text))) + ((!flag) ? string.Empty : "&friends=1") + ((!flag2) ? string.Empty : "&online=1") + ((!flag3) ? string.Empty : "&hc=1"), OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CarrierGUI carrierGUI = Forms.Get(typeof(CarrierGUI)) as CarrierGUI;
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
		if (!dictionary.ContainsKey("data") || dictionary["data"] == null)
		{
			Main.RatingTable = new Rating[0];
			return;
		}
		if (((object[])dictionary["data"]).Length == 0)
		{
			Main.RatingTable = new Rating[0];
		}
		else
		{
			Main.RatingTable = new Rating[((Dictionary<string, object>[])dictionary["data"]).Length];
			int num = 0;
			Dictionary<string, object>[] array = (Dictionary<string, object>[])dictionary["data"];
			foreach (Dictionary<string, object> dict in array)
			{
				Main.RatingTable[num] = new Rating();
				Main.RatingTable[num].Read(dict);
				if (Main.RatingTable[num].userID == Main.UserInfo.userID)
				{
					Main.UserInfo.ratingPlace = Main.RatingTable[num].place;
					carrierGUI.ratingPlaceCached = Main.RatingTable[num].place;
				}
				num++;
			}
		}
		carrierGUI.ratingLoading = false;
		carrierGUI.ratingLoaded = true;
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.CWMainLoadRatingError, Language.CWMainLoadRatingErrorDesc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		Console.print(GetType().ToString() + " Error, Reload", Color.red);
		Console.exception(e);
		FailedAction();
	}
}
