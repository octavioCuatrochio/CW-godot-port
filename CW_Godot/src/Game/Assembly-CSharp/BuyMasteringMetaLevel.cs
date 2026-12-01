using System;
using System.Collections.Generic;

internal class BuyMasteringMetaLevel : DatabaseEvent
{
	private int _weaponId = -1;

	private MasteringMetaLevel _metaLevel;

	public override void Initialize(params object[] args)
	{
		_weaponId = (int)Crypt.ResolveVariable(args, -1, 0);
		_metaLevel = (MasteringMetaLevel)Crypt.ResolveVariable(args, null, 1);
		string actions = "adm.php?q=customization/player/meta/buy/" + _weaponId + "/" + _metaLevel.Id;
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
			Main.UserInfo.GP -= _metaLevel.GpToUnlock;
			if (dictionary.TryGetValue(_weaponId.ToString(), out var value))
			{
				Main.UserInfo.Mastering.WeaponsStats[_weaponId].Initialize((Dictionary<string, object>)value);
			}
			SuccessAction();
		}
	}
}
