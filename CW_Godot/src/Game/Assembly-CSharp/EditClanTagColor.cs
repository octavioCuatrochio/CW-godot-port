using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class EditClanTagColor : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = Convert.ToString(Crypt.ResolveVariable(args, "0", 0));
		string text2 = Convert.ToString(Crypt.ResolveVariable(args, "0", 1));
		string text3 = Convert.ToString(Crypt.ResolveVariable(args, string.Empty, 2));
		string actions = "clans.php?action=set_color&user_id=" + text + "&clan_id=" + text2 + "&color=" + text3;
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
		case 1010:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1010, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1019:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1019, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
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
