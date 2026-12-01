using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ResetSkills")]
internal class ResetSkills : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 1, 0);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("ResetSkills", Color.grey);
		if (num == 1)
		{
			HtmlLayer.Request("?action=reset_skills", OnResponse, OnFail, string.Empty, string.Empty);
		}
		else
		{
			HtmlLayer.Request("?action=reset_skillscr", OnResponse, OnFail, string.Empty, string.Empty);
		}
	}

	protected override void OnResponse(string text)
	{
		if (CVars.n_httpDebug)
		{
			MonoBehaviour.print(text);
		}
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
		Console.print("Skill Buy Finished", Color.green);
		if (dictionary.ContainsKey("user_id"))
		{
			if (dictionary.ContainsKey("new_sp"))
			{
				Main.UserInfo.SP = (int)dictionary["new_sp"];
			}
			if (dictionary.ContainsKey("new_gp"))
			{
				Main.UserInfo.GP = (int)dictionary["new_gp"];
			}
			if (dictionary.ContainsKey("new_cr"))
			{
				Main.UserInfo.CR = (int)dictionary["new_cr"];
			}
		}
		for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
		{
			Main.UserInfo.weaponsStates[i].UpdateWeapon();
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
