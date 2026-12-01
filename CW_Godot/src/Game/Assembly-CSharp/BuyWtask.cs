using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BuyWtask")]
internal class BuyWtask : DatabaseEvent
{
	public static int unlockWtaskCached;

	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ThePurchaseOfModification, Language.BuyKitProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuyWtask", Color.grey);
		HtmlLayer.Request("?action=buy_wtask&weapon_index=" + unlockWtaskCached, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary;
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
		Main.UserInfo.weaponsStates[unlockWtaskCached].wtaskCurrent = -77f;
		Main.UserInfo.GP = (int)dictionary["new_gp"];
		if (Utility.IsModableWeapon(unlockWtaskCached))
		{
			Main.AddDatabaseRequestCallBack<BuyMasteringWtask>(() =>
			{
				Console.print("BuyWtask Finished", Color.green);
				EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ThePurchaseOfModification, Language.KitDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
			}, () =>
			{
			}, new object[1] { unlockWtaskCached });
		}
		else
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ThePurchaseOfModification, Language.KitDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		}
	}
}
