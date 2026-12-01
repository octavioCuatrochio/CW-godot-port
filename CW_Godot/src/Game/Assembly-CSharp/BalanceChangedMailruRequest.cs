using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BalanceChangedMailruRequest")]
internal class BalanceChangedMailruRequest : BalanceChangedRequest
{
	private int inv_iterations;

	public override void Initialize(params object[] args)
	{
		BankGUI bankGUI = Forms.Get(typeof(BankGUI)) as BankGUI;
		bankGUI.Hide();
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Request();
	}

	[Obfuscation(Exclude = true)]
	private void Request()
	{
		Console.print("mailru balance checker");
		HtmlLayer.Request("?action=payments_pending", OnResponse, OnFail, string.Empty, string.Empty);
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
			OnFail(new Exception("Data Server Error: " + (string)dictionary["message"]));
		}
		else if ((int)dictionary["payments_pending"] > 0)
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.FundsDelivery, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			Console.print("Refreshing balance SUCCESS", Color.green);
			Main.AddDatabaseRequest<LoadProfile>(new object[0]);
		}
		else if (inv_iterations < 10)
		{
			Console.print("Refreshing balance", Color.cyan);
			CW.Port.Invokes.Invoke(this, "Request", 10f);
			inv_iterations++;
		}
		else
		{
			Console.print("Refreshing balance FAILED, please reload page.", Color.red);
		}
	}
}
