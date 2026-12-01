using System;
using System.Collections.Generic;

internal class MasteringSetWeaponInfo : DatabaseEvent
{
	private int _weaponId;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		string actions = "adm.php?q=customization/player/set_weapon_info/" + _weaponId;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (!dictionary.ContainsKey(_weaponId.ToString()))
		{
			throw new Exception("Data not contain weapon id key");
		}
		Main.UserInfo.Mastering.WeaponsStats.Add(_weaponId, new MasteringInfo.MasteringWeaponStats((Dictionary<string, object>)dictionary[_weaponId.ToString()]));
		SuccessAction();
	}
}
