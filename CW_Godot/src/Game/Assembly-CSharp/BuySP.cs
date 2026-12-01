using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/BuySP")]
internal class BuySP : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("BuySP", Color.grey);
		HtmlLayer.Request("?action=buysp", OnResponse, OnFail, string.Empty, string.Empty);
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
			OnFail(new Exception("Data Server Error:" + dictionary["error"]));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Buy SP Finished", Color.green);
		if (dictionary.ContainsKey("new_gp") && dictionary.ContainsKey("new_sp") && dictionary.ContainsKey("new_sp_available"))
		{
			Main.UserInfo.GP = (int)dictionary["new_gp"];
			Main.UserInfo.SP = (int)dictionary["new_sp"];
			Main.UserInfo.sp_available = (int)dictionary["new_sp_available"];
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
