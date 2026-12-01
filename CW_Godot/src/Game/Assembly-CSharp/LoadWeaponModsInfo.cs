using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class LoadWeaponModsInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string actions = "adm.php?q=customization/client/weapon/";
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception innerException)
		{
			CW.Port.Log.Error(new Exception("JSON:" + text, innerException));
			return;
		}
		if (dictionary.TryGetValue("result", out var value))
		{
			if ((int)value != 0)
			{
				throw new Exception("Bad result: " + value);
			}
			WeaponModsStorage.Instance().FillStorage(text);
		}
		SuccessAction();
	}
}
