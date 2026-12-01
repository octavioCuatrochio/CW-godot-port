using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class UnlockClanSkill : DatabaseEvent
{
	private int skillID;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, "0", 0);
		int num2 = (int)Crypt.ResolveVariable(args, "0", 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		if (num2 == -1)
		{
			HtmlLayer.Request("clans.php?action=buySkill&skill_id=" + num, OnResponse, OnFail, string.Empty, string.Empty);
		}
		else
		{
			HtmlLayer.Request("clans.php?action=rentSkill&skill_id=" + num + "&rent_option=" + num2.ToString(), OnResponse, OnFail, string.Empty, string.Empty);
		}
		skillID = num;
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Clan skill unlocked", Color.green);
		if (dictionary.ContainsKey("rentEnd") && (int)dictionary["rentEnd"] > 0)
		{
			Main.UserInfo.ClanSkillsInfos[skillID].RentEnd = (int)dictionary["rentEnd"];
		}
		Main.UserInfo.ClanSkillsInfos[skillID].IsUnlocked = true;
		for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
		{
			Main.UserInfo.weaponsStates[i].UpdateWeapon();
		}
		SuccessAction();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
		FailedAction();
	}
}
