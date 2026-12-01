using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class AcceptRequest : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, "0", 0);
		string text2 = (string)Crypt.ResolveVariable(args, "0", 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.AcceptRequest, Language.AcceptRequestProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Accept request", Color.grey);
		HtmlLayer.Request("clans.php?action=accept_request&clan_id=" + text + "&user_id=" + text2, OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.AcceptRequest, Language.AcceptRequestComplete, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Create clan Finished", Color.green);
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.AcceptRequest, Language.CWMainSkillUnlockErrorDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
		FailedAction();
	}
}
