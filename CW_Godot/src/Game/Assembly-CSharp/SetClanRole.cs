using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SetClanRole : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = Convert.ToString(Crypt.ResolveVariable(args, string.Empty, 0));
		string text2 = Convert.ToString(Crypt.ResolveVariable(args, string.Empty, 1));
		int num = Convert.ToInt32(Crypt.ResolveVariable(args, string.Empty, 2));
		bool flag = Convert.ToBoolean(Crypt.ResolveVariable(args, string.Empty, 3));
		string actions = string.Empty;
		if (flag)
		{
			if (num == 4)
			{
				actions = "clans.php?action=dismiss_alt_leader&user_id=" + text2 + "&clan_id=" + text;
			}
			if (num == 2)
			{
				actions = "clans.php?action=dismiss_officer&user_id=" + text2 + "&clan_id=" + text;
			}
		}
		else
		{
			if (num == 8)
			{
				actions = "clans.php?action=change_leader&user_id=" + text2 + "&clan_id=" + text;
			}
			if (num == 4)
			{
				actions = "clans.php?action=assign_alt_leader&user_id=" + text2 + "&clan_id=" + text;
			}
			if (num == 2)
			{
				actions = "clans.php?action=assign_officer&user_id=" + text2 + "&clan_id=" + text;
			}
		}
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			CW.Port.Log.Info(ex.ToString());
			OnFail(ex);
			return;
		}
		dictionary.TryGetValue("result", out var value);
		switch (Convert.ToInt32(value))
		{
		case 0:
			SuccessAction();
			break;
		case 1006:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1006, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1007:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1007, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1008:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1008, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1009:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1009, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1010:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1010, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1011:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1011, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1012:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1012, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1013:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1013, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1014:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1014, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1015:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1015, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1016:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1016, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			FailedAction();
			break;
		case 1017:
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.ClansError1017, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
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
