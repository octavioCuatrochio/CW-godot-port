using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class LoadModInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=customization/client/mod", OnResponse, OnFail, string.Empty, string.Empty);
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
			ModsStorage.Instance().FillStorage(text);
		}
		SuccessAction();
	}
}
