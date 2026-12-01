using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class BuyMp : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		string actions = "adm.php?q=customization/player/mp/buy/" + num;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info(text);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.ContainsKey("result"))
		{
			if ((int)dictionary["result"] != 0)
			{
				FailedAction();
			}
			else
			{
				SuccessAction();
			}
		}
		else
		{
			FailedAction();
		}
	}
}
