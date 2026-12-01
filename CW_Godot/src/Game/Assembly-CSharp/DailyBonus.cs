using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/DailyBonus")]
internal class DailyBonus : Convertible
{
	public int CR;

	public int GP;

	public int SP;

	public int BG;

	public int iIDWeapon = -1;

	public int iRentTime;

	public int iRentDays;

	private bool isPermanent;

	public int WeaponID => iIDWeapon;

	public bool IsPermanentWeapon => isPermanent;

	public int RentTime
	{
		get
		{
			if (iRentTime > 0)
			{
				return iRentTime;
			}
			return 0;
		}
	}

	public DailyBonus()
	{
	}

	public DailyBonus(Dictionary<string, object> dict)
	{
	}

	public bool BonusIsWeapon()
	{
		return iIDWeapon >= 0;
	}

	public int GetValue()
	{
		int result = 0;
		if (CR > 0)
		{
			result = CR;
		}
		if (GP > 0)
		{
			result = GP;
		}
		if (SP > 0)
		{
			result = SP;
		}
		if (BG > 0)
		{
			result = BG;
		}
		return result;
	}

	public string GetValueName()
	{
		if (CR > 0)
		{
			return "CR";
		}
		if (GP > 0)
		{
			return "GP";
		}
		if (SP > 0)
		{
			return "SP";
		}
		if (BG > 0)
		{
			return "BG";
		}
		return string.Empty;
	}

	public void Clear()
	{
		CR = 0;
		GP = 0;
		SP = 0;
		BG = 0;
		iRentDays = 0;
		iIDWeapon = -1;
		iRentTime = 0;
	}

	public bool IsWin()
	{
		return CR > 0 || GP > 0 || SP > 0 || WeaponID >= 0;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		CR = 0;
		GP = 0;
		SP = 0;
		BG = 0;
		iRentDays = 0;
		iIDWeapon = -1;
		iRentTime = -1;
		if (isWrite || (int)dict["result"] != 0)
		{
			return;
		}
		if ((int)dict["weapon_id"] >= 0)
		{
			iIDWeapon = (int)dict["weapon_id"];
			if ((int)dict["rent_time"] > 0)
			{
				iRentTime = (int)dict["rent_time"];
				if (Main.UserInfo.weaponsStates.Length > WeaponID && iRentTime > 0 && Main.UserInfo.weaponsStates[WeaponID].CurrentWeapon.isPremium)
				{
					iRentDays = (((iRentTime - HtmlLayer.serverUtc) / 86400 <= 0) ? 1 : ((iRentTime - HtmlLayer.serverUtc) / 86400));
					Main.UserInfo.weaponsStates[WeaponID].Unlocked = true;
					Main.UserInfo.weaponsStates[WeaponID].rentEnd = iRentTime;
					Main.UserInfo.weaponsStates[WeaponID].UpdateWeapon();
				}
			}
			else if ((int)dict["rent_time"] == -1)
			{
				Main.UserInfo.weaponsStates[WeaponID].Unlocked = true;
				Main.UserInfo.weaponsStates[WeaponID].UpdateWeapon();
				isPermanent = true;
			}
		}
		else
		{
			if ((int)dict["new_cr"] >= 0 && (int)dict["win_cr"] > 0)
			{
				CR = (int)dict["win_cr"];
				Main.UserInfo.CR = (int)dict["new_cr"];
			}
			if ((int)dict["new_sp"] >= 0 && (int)dict["win_sp"] > 0)
			{
				SP = (int)dict["win_sp"];
				Main.UserInfo.SP = (int)dict["new_sp"];
			}
			if ((int)dict["new_gp"] >= 0 && (int)dict["win_gp"] > 0)
			{
				GP = (int)dict["win_gp"];
				Main.UserInfo.GP = (int)dict["new_gp"];
			}
		}
		if (IsWin())
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Podgon, Language.DailyBonus, string.Empty, PopupState.dailyBonus, isError: false, Closable: true, string.Empty, string.Empty));
		}
	}
}
