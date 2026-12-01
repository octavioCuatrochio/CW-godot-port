using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/UnlockWeapon")]
internal class UnlockWeapon : DatabaseEvent
{
	private int weaponIndexCached;

	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		int num2 = (int)Crypt.ResolveVariable(args, -1, 1);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Unlock, Language.CWMainWeaponUnlock, Language.CWMainWeaponUnlockDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("UnlockWeapon", Color.grey);
		weaponIndexCached = num;
		if (num2 == -1)
		{
			HtmlLayer.Request("?action=weaponUnlock&weapon_index=" + num, OnResponse, OnFail, string.Empty, string.Empty);
		}
		else
		{
			HtmlLayer.Request("?action=premiumWeaponUnlock&weapon_index=" + num + "&rentOption=" + num2, OnResponse, OnFail, string.Empty, string.Empty);
		}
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
		EventFactory.Call("HidePopup", new Popup(WindowsID.Unlock, Language.CWMainWeaponUnlock, Language.CWMainWeaponUnlockFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Weapon Buy Finished", Color.green);
		if (dictionary.ContainsKey("premiumBuy") && (bool)dictionary["premiumBuy"])
		{
			Main.UserInfo.weaponsStates[weaponIndexCached].Unlocked = true;
			Main.UserInfo.weaponsStates[weaponIndexCached].rentEnd = (int)dictionary["rentEnd"];
			Main.UserInfo.GP = (int)dictionary["newGP"];
			return;
		}
		Main.UserInfo.weaponsStates[weaponIndexCached].Unlocked = true;
		int num = Main.UserInfo.weaponsStates[weaponIndexCached].CurrentWeapon.price;
		if (Main.UserInfo.skillUnlocked(Skills.car_weap))
		{
			num = Godot.Mathf.RoundToInt((float)num * 0.8f);
		}
		Main.UserInfo.CR -= num;
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Unlock, Language.CWMainWeaponUnlockError, Language.CWMainWeaponUnlockErrorDesc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		base.OnFail(e);
	}
}
