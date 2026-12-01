using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BuyNick")]
internal class BuyNick : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.BuyNick, Language.BuyNickProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuyNick", Color.grey);
		HtmlLayer.Request("?action=buyNickChanges", OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.BuyNick, Language.NickDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("BuyNick Finished", Color.green);
		Main.UserInfo.GP = (int)dictionary["new_gp"];
		++Main.UserInfo.nickChange;
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
