using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class LoadClanTransaction : DatabaseEvent
{
	private ClanTransactionData downloadInfo = new ClanTransactionData();

	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, 0, 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.ClanTransactionLoading, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		HtmlLayer.Request("clans.php?action=get_transactions&clan_id=" + text, OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.BankBuy, Language.ProcessingRequest, Language.ClanTransactionLoading, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Clan transaction history loaded", Color.green);
		if (dictionary.ContainsKey("data"))
		{
			Main.UserInfo.clanData.ParseClanTransaction((Dictionary<string, object>[])dictionary["data"]);
		}
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.BankBuy, Language.ClanTransactionLoadingFailed, e.ToString(), PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
		FailedAction();
	}
}
