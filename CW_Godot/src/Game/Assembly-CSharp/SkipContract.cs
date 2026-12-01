using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SkipContract : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		object obj = Crypt.ResolveVariable(args, string.Empty, 0);
		object obj2 = Crypt.ResolveVariable(args, string.Empty, 1);
		Console.print("Skip contract. Request sending...", Color.grey);
		HtmlLayer.Request(string.Concat("?action=skipContract&uid=", Main.UserInfo.userID, "&type=", obj, "&id=", obj2), OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			CW.Port.Log.Info(ex.ToString());
			OnFail(ex);
			return;
		}
		dictionary.TryGetValue("result", out var value);
		if (Convert.ToInt32(value) == 0)
		{
			SuccessAction();
			return;
		}
		dictionary.TryGetValue("message", out var value2);
		OnFail(new Exception("Returns bad result in SkipContract: " + value2));
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
