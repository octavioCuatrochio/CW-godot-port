using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class CreateClan : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		string text2 = (string)Crypt.ResolveVariable(args, string.Empty, 1);
		string s = (string)Crypt.ResolveVariable(args, string.Empty, 2);
		string s2 = (string)Crypt.ResolveVariable(args, string.Empty, 3);
		string text3 = (string)Crypt.ResolveVariable(args, string.Empty, 4);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.CreateClan, Language.CreateClanProcessing, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Create clan", Color.grey);
		HtmlLayer.Request("clans.php?action=create_clan&clan_tag=" + text + "&clan_color=" + text2 + "&clan_name=" + CW.Port.WebRequest.EscapeURL(s) + "&clan_type=" + text3 + "&clan_url=" + CW.Port.WebRequest.EscapeURL(s2), OnResponse, OnFail, string.Empty, string.Empty);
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
			if (Peer.Dedicated)
			{
				throw ex;
			}
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			FailedAction();
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.CreateClan, Language.CreateClanComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		SuccessAction();
		Console.print("Create clan Finished", Color.green);
		if (dictionary.ContainsKey("new_cr"))
		{
			Main.UserInfo.CR = (int)dictionary["new_cr"];
		}
		if (dictionary.ContainsKey("new_gp"))
		{
			Main.UserInfo.GP = (int)dictionary["new_gp"];
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		FailedAction();
	}
}
