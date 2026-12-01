using System;
using System.Collections.Generic;

internal class BuyMasteringMod : DatabaseEvent
{
	private int _weaponId = -1;

	private MasteringMod _mod;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		_mod = (MasteringMod)Crypt.ResolveVariable(args, null, 1);
		int num = (int)Crypt.ResolveVariable(args, 0, 2);
		int num2 = (int)Crypt.ResolveVariable(args, 0, 3);
		string actions = "adm.php?q=customization/player/mod/buy/" + _weaponId + "/" + num + "/" + num2;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.ContainsKey("result"))
		{
			throw new Exception("Bad result");
		}
		if (dictionary.ContainsKey(_weaponId.ToString()))
		{
			Main.UserInfo.Mastering.MasteringPoints -= _mod.WeaponSpecificInfo[_weaponId].Mp;
			if (dictionary.TryGetValue(_weaponId.ToString(), out var value))
			{
				Main.UserInfo.Mastering.WeaponsStats[_weaponId].Initialize((Dictionary<string, object>)value);
			}
			SuccessAction();
		}
	}
}
