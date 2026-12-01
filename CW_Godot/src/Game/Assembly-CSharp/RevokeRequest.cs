using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class RevokeRequest : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)args[0];
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.RevokeRequest, Language.RevokeRequestProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Revoke request", Color.grey);
		HtmlLayer.Request("clans.php?action=revoke_request&clan_id=" + num, OnResponse, OnFail, string.Empty, string.Empty);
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
			FailedAction();
			OnFail(new Exception("Data Server Error"));
		}
		else
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.RevokeRequest, Language.RevokeRequestComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
			Console.print("Create clan Finished", Color.green);
			SuccessAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
