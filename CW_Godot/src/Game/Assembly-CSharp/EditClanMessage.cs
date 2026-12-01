using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class EditClanMessage : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = Convert.ToString(Crypt.ResolveVariable(args, string.Empty, 0));
		string actions = "clans.php?action=post_message&clan_id=" + Main.UserInfo.clanID + "&text=" + text;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			CW.Port.Log.Info("Bad response. Null or empty");
			return;
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (!dictionary.TryGetValue("result", out var value))
		{
			FailedAction();
			CW.Port.Log.Info("TryGetValue fault");
			return;
		}
		switch (Convert.ToInt32(value))
		{
		case 0:
			SuccessAction();
			break;
		case 1001:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1001, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1009:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1009, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1018:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1018, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		default:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1100, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
