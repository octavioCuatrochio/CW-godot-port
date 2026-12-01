using System;
using System.Collections.Generic;

internal class MasteringSetWtaskInfo : DatabaseEvent
{
	private int _weaponId;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		string actions = "adm.php?q=customization/player/set_wtask_info/" + _weaponId;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.ContainsKey("result") && (int)dictionary["result"] == 0)
		{
			Main.UserInfo.Mastering.WeaponsStats[_weaponId].UnlockWtaskMeta();
			SuccessAction();
			return;
		}
		throw new Exception("Bad result");
	}
}
