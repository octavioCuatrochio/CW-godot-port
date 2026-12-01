using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SendRequest : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)args[0];
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.SendRequest, Language.SendRequestProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Send request", Color.grey);
		HtmlLayer.Request("clans.php?action=send_request&clan_id=" + num, OnResponse, OnFail, string.Empty, string.Empty);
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
		if (dictionary.ContainsKey("error_code") && (int)dictionary["error_code"] == 102)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClansPopupError, "byVacancyFailed", PopupState.clanError, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
		}
		else if ((int)dictionary["result"] != 0)
		{
			FailedAction();
			OnFail(new Exception("Data Server Error"));
		}
		else
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.SendRequest, Language.SendRequestComplete, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			Console.print("Request send success", Color.green);
			SuccessAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ClansPopupError, e.ToString(), PopupState.clanError, isError: false, Closable: true, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
