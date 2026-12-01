using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SaveRatio : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, "0", 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Repair, Language.CWMainSave, Language.CWMainSaveDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Save ratio", Color.grey);
		HtmlLayer.Request("clans.php?action=save_ratio&ratio=" + text, OnResponse, OnFail, string.Empty, string.Empty);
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Repair, Language.CWMainSave, Language.CWMainSaveFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Create clan Finished", Color.green);
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSaveError, Language.CWMainSaveErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
