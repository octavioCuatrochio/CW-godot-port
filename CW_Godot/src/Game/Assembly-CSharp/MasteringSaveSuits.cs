using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class MasteringSaveSuits : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		object obj = Crypt.ResolveVariable(args, -1, 0);
		string data = (string)Crypt.ResolveVariable(args, string.Empty, 1);
		object obj2 = Crypt.ResolveVariable(args, -1, 2);
		string actions = string.Concat("adm.php?q=customization/player/save_suits/", obj2, "/", obj);
		HtmlLayer.SendCompressed(actions, data, OnResponse, OnFail);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		try
		{
			Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
			if (dictionary.ContainsKey("result") && (int)dictionary["result"] == 0)
			{
				SuccessAction();
			}
			else
			{
				FailedAction();
			}
		}
		catch (Exception message)
		{
			CW.Port.Log.Info(message);
			FailedAction();
		}
	}
}
