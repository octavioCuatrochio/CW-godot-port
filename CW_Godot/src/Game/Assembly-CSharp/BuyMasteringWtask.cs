using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class BuyMasteringWtask : DatabaseEvent
{
	private int _weaponId;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		string actions = "adm.php?q=customization/player/wtask/unlock/" + _weaponId;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		CW.Port.Log.Info(text);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.ContainsKey("result") && (int)dictionary["result"] != 0)
		{
			throw new Exception("Bad result: " + dictionary["result"]);
		}
		if (dictionary.ContainsKey(_weaponId.ToString()))
		{
			Dictionary<string, object> dict = (Dictionary<string, object>)dictionary[_weaponId.ToString()];
			Main.UserInfo.Mastering.WeaponsStats[_weaponId].Initialize(dict);
			SuccessAction();
		}
	}
}
