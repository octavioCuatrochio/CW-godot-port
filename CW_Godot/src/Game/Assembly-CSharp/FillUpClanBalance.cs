using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class FillUpClanBalance : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, 0, 0);
		string text2 = (string)Crypt.ResolveVariable(args, 0, 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		HtmlLayer.Request("clans.php?action=transfer&credits=" + text + "&gp=" + text2, OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Clan balance replenished    ", Color.green);
		Main.UserInfo.CR = (int)dictionary["new_cr"];
		Main.UserInfo.GP = (int)dictionary["new_gp"];
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.FundsDeliveryFailed, e.ToString(), PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		base.OnFail(e);
		FailedAction();
	}
}
