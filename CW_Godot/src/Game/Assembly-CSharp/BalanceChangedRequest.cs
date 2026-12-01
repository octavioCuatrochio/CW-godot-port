using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BalanceChangedRequest")]
internal class BalanceChangedRequest : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = 0;
		try
		{
			num = int.Parse(args[0].ToString());
		}
		catch (Exception innerException)
		{
			Console.print(new Exception(string.Concat("External params error, value = ", (args.Length <= 0) ? "NULL" : args[0], "\n"), innerException));
			return;
		}
		Console.print("Balance changed: " + num);
		BankGUI bankGUI = Forms.Get(typeof(BankGUI)) as BankGUI;
		bankGUI.Hide();
		HtmlLayer.Request("?action=buy&cur=" + ((!bankGUI.lastBuyGold) ? "1" : "2") + "&amount=" + bankGUI.lastBuy, OnResponse, OnFail, string.Empty, string.Empty);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		EventFactory.Call("HidePopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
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
			OnFail(new Exception("Data Server Error: " + (string)dictionary["message"]));
		}
		else if ((int)dictionary["currency"] == 2)
		{
			Main.UserInfo.GP = (int)dictionary["new_amount"];
		}
		else
		{
			Main.UserInfo.CR = (int)dictionary["new_amount"];
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.FundsDeliveryFailed, e.ToString(), PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
