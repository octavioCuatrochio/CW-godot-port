using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/TakeOwnership")]
internal class TakeOwnership : LoadProfile
{
	public override void Initialize(params object[] args)
	{
		int num = (int)args[0];
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.CWMainLoad, Language.CWMainLoadDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Load", Color.grey);
		WeaponInfo[] weaponsStates = Main.UserInfo.weaponsStates;
		foreach (WeaponInfo weaponInfo in weaponsStates)
		{
			PoolManager.Despawn(weaponInfo.CurrentWeapon.gameObject);
		}
		UserInfo userInfo = new UserInfo(forceInit: true);
		userInfo.userID = num;
		Main.UserInfo = userInfo;
		HtmlLayer.Request("?action=own&user_id=" + num, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text, string url)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.MainBlocker, Language.CWMainLoading, Language.CWMainGlobalInfoLoadingFinished, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Dictionary<string, object> dict;
		try
		{
			dict = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error\n" + text));
			return;
		}
		Main.UserInfo.Read(dict, WPAK: true);
	}
}
