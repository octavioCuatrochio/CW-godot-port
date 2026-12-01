using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/DailyBonusRequest")]
internal class DailyBonusRequest : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		Main.UserInfo.dailyBonus.Clear();
		Console.print("GetDailyBonus", Color.grey);
		HtmlLayer.Request("?action=GetDailyBonus", OnResponse, OnFail, string.Empty, string.Empty);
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
		Console.print("GetDailyBonus Finished", Color.green);
		Main.UserInfo.dailyBonus.CR = 0;
		Main.UserInfo.dailyBonus.GP = 0;
		Main.UserInfo.dailyBonus.SP = 0;
		Main.UserInfo.dailyBonus.BG = 0;
		Main.UserInfo.dailyBonus.iIDWeapon = -1;
		Main.UserInfo.dailyBonus.iRentTime = -1;
		if ((int)dictionary["weapon_id"] >= 0)
		{
			Main.UserInfo.dailyBonus.iIDWeapon = (int)dictionary["weapon_id"];
			if ((int)dictionary["rent_time"] > 0)
			{
				Main.UserInfo.dailyBonus.iRentTime = (int)dictionary["rent_time"];
			}
			if (Main.UserInfo.weaponsStates.Length > Main.UserInfo.dailyBonus.WeaponID && Main.UserInfo.dailyBonus.iRentTime > 0 && Main.UserInfo.weaponsStates[Main.UserInfo.dailyBonus.WeaponID].CurrentWeapon.isPremium)
			{
				Main.UserInfo.weaponsStates[Main.UserInfo.dailyBonus.WeaponID].Unlocked = true;
				Main.UserInfo.weaponsStates[Main.UserInfo.dailyBonus.WeaponID].rentEnd = Main.UserInfo.dailyBonus.iRentTime;
				Main.UserInfo.weaponsStates[Main.UserInfo.dailyBonus.WeaponID].UpdateWeapon();
			}
			return;
		}
		if ((int)dictionary["new_cr"] > 0)
		{
			Main.UserInfo.dailyBonus.CR = (int)dictionary["new_cr"] - (int)Main.UserInfo.CR;
			Main.UserInfo.CR = (int)dictionary["new_cr"];
		}
		if ((int)dictionary["new_sp"] > 0)
		{
			Main.UserInfo.dailyBonus.SP = (int)dictionary["new_sp"] - (int)Main.UserInfo.SP;
			Main.UserInfo.SP = (int)dictionary["new_sp"];
		}
		if ((int)dictionary["new_gp"] > 0)
		{
			Main.UserInfo.dailyBonus.GP = (int)dictionary["new_gp"] - (int)Main.UserInfo.GP;
			Main.UserInfo.GP = (int)dictionary["new_gp"];
		}
		if ((int)dictionary["new_bg"] > 0)
		{
			Main.UserInfo.dailyBonus.BG = (int)dictionary["new_bg"] - (int)Main.UserInfo.BG;
			Main.UserInfo.BG = (int)dictionary["new_bg"];
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
