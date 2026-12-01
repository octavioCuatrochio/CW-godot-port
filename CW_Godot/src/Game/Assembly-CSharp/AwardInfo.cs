using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class AwardInfo
{
	public Texture2D Icon;

	public string Url;

	private string[][] _awardDescriptions;

	public string[] AwardsByLanguage => _awardDescriptions[(int)Language.CurrentLanguage];

	public AwardInfo(Dictionary<string, object> dict)
	{
		JSON.ReadWrite(dict, "url", ref Url, isWrite: false);
		ConvertAwards(dict);
	}

	private void ConvertAwards(Dictionary<string, object> dict)
	{
		if (!(dict["awards"] is object[] array))
		{
			CW.Port.Log.Error("error parsing award data");
			return;
		}
		_awardDescriptions = new string[Language.Languages.Length][];
		for (int i = 0; i < _awardDescriptions.Length; i++)
		{
			_awardDescriptions[i] = new string[array.Length];
		}
		for (int j = 0; j < array.Length; j++)
		{
			object obj = array[j];
			for (int k = 0; k < Language.Languages.Length; k++)
			{
				string key = "description_" + Language.Languages[k].ToLower();
				if (!(obj is Dictionary<string, object> dictionary))
				{
					_awardDescriptions[k][j] = string.Empty;
					CW.Port.Log.Error("error parsing award description");
				}
				else
				{
					string text = dictionary[key] as string;
					_awardDescriptions[k][j] = ((!string.IsNullOrEmpty(text)) ? text : string.Empty);
				}
			}
		}
	}
}
