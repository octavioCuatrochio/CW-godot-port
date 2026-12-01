using System;
using System.Collections.Generic;

internal class MasteringMainLoad : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=customization/player/main_load", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("MasteringMainLoad. Responsce is null or empty");
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.TryGetValue("mod_info", out var value))
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value;
			if (dictionary2.TryGetValue("result", out var value2))
			{
				if ((int)value2 != 0)
				{
					throw new Exception("Mod info. Bad result: " + value2);
				}
				ModsStorage.Instance().FillStorage(ArrayUtility.ToJSON(dictionary2));
			}
			if (dictionary.TryGetValue("weapon_info", out var value3))
			{
				Dictionary<string, object> dictionary3 = (Dictionary<string, object>)value3;
				if (dictionary3.TryGetValue("result", out var _))
				{
					if ((int)value2 != 0)
					{
						throw new Exception("Weapon info. Bad result: " + value2);
					}
					WeaponModsStorage.Instance().FillStorage(ArrayUtility.ToJSON(dictionary3));
				}
			}
		}
		if (dictionary.TryGetValue("load", out var value5))
		{
			Dictionary<string, object> dict = (Dictionary<string, object>)value5;
			Main.UserInfo.Mastering.Initialize(ArrayUtility.ToJSON(dict));
		}
		if (dictionary.TryGetValue("load_suits", out var value6))
		{
			Dictionary<string, object> dict2 = (Dictionary<string, object>)value6;
			MasteringSuitsInfo.Instance.Initialize(ArrayUtility.ToJSON(dict2));
		}
		if (dictionary.TryGetValue("rarity_colors", out var value7))
		{
			Dictionary<string, object> dict3 = (Dictionary<string, object>)value7;
			RarityColors.Initialize(ArrayUtility.ToJSON(dict3));
		}
		SuccessAction();
	}
}
