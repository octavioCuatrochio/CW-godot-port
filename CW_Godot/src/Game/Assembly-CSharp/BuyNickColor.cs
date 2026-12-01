using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BuyNick")]
internal class BuyNickColor : DatabaseEvent
{
	private string _nickColor;

	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.BuyNickColor, Language.BuyNickColorProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuyNickColor", Color.grey);
		HtmlLayer.Request("adm.php?q=customization/player/nicknamecolor/" + (_nickColor = (string)args[0]), OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.BuyNickColor, Language.NickDelivered, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("BuyNickColor Finished", Color.green);
		Main.UserInfo.GP -= Globals.I.buyNickColorChangePrice;
		Main.UserInfo.nickColor = "#" + _nickColor;
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
