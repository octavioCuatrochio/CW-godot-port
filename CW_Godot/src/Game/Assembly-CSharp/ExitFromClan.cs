using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class ExitFromClan : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, "0", 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.ExitClan, Language.ExitClanProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Exit from clan", Color.grey);
		HtmlLayer.Request("clans.php?action=exit_from_clan&clan_id=" + text, OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.ExitClan, Language.ExitClanComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Exit from clan Finished", Color.green);
		Main.UserInfo.clanID = 0;
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
