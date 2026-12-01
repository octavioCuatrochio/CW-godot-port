using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BuySet")]
internal class BuySet : DatabaseEvent
{
	public static int setIndexCached;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.BuySet, Language.BuyKitProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuySet", Color.grey);
		setIndexCached = num;
		HtmlLayer.Request("?action=buyset&set_index=" + num, OnResponse, OnFail, string.Empty, string.Empty);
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
			if (Peer.Dedicated)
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.BuySet, Language.KitDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("BuySet Finished", Color.green);
		Main.UserInfo.unlockedSets[setIndexCached] = 1;
		Main.UserInfo.GP = (int)dictionary["new_gp"];
	}
}
