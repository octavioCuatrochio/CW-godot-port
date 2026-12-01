using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/UnlockSkill")]
internal class UnlockSkill : DatabaseEvent
{
	private int skillIndexCached;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		int num2 = (int)Crypt.ResolveVariable(args, -1, 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("UnlockSkill", Color.grey);
		skillIndexCached = num;
		if (num2 == -1)
		{
			HtmlLayer.Request("?action=skillUnlock&skill_index=" + num, OnResponse, OnFail, string.Empty, string.Empty);
		}
		else
		{
			HtmlLayer.Request("?action=skillRent&skill_index=" + num + "&rentOption=" + num2, OnResponse, OnFail, string.Empty, string.Empty);
		}
	}

	protected override void OnResponse(string text, string url)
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
			OnFail(new Exception("Data Server Error\n", ex));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception(string.Concat("Data Server Error:", dictionary["error"], " badResult")));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlock, Language.CWMainSkillUnlockFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Skill Buy Finished", Color.green);
		if (dictionary.ContainsKey("premiumBuy") && (bool)dictionary["premiumBuy"])
		{
			Main.UserInfo.skillsInfos[skillIndexCached].Unlocked = true;
			Main.UserInfo.skillsInfos[skillIndexCached].rentEnd = (int)dictionary["rentEnd"];
			Main.UserInfo.GP = (int)dictionary["new_gp"];
		}
		else
		{
			Main.UserInfo.skillsInfos[skillIndexCached].Unlocked = true;
			Main.UserInfo.CR = (int)dictionary["new_cr"];
			Main.UserInfo.SP = (int)dictionary["new_sp"];
			Main.UserInfo.GP = (int)dictionary["new_gp"];
			if (dictionary.ContainsKey("new_bg"))
			{
				Main.UserInfo.BG = (int)dictionary["new_bg"];
			}
		}
		if (skillIndexCached == 153)
		{
			HtmlLayer.Request("adm.php?q=ladder/skill/win/1", null, null, string.Empty, string.Empty);
		}
		if (skillIndexCached == 154)
		{
			HtmlLayer.Request("adm.php?q=ladder/skill/los/1", null, null, string.Empty, string.Empty);
		}
		for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
		{
			Main.UserInfo.weaponsStates[i].UpdateWeapon();
			if (Utility.IsModableWeapon((int)Main.UserInfo.weaponsStates[i].CurrentWeapon.type))
			{
				int type = (int)Main.UserInfo.weaponsStates[i].CurrentWeapon.type;
				Dictionary<ModType, int> mods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods[type].Mods;
				Main.UserInfo.weaponsStates[type].CurrentWeapon.ApplyModsEffect(mods);
			}
		}
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.UnlockSkill, Language.CWMainSkillUnlockError, Language.CWMainSkillUnlockErrorDesc, PopupState.information, isError: true, Closable: false, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
