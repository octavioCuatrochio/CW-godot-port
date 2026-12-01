using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class PerformContracts : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		Console.print("Perform contracts. Request sending...", Color.grey);
		HtmlLayer.Request("?action=performContracts&uid=" + Main.UserInfo.userID, OnResponse, OnFail, string.Empty, string.Empty);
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
		OnFail(new Exception("Returns bad result in PerformContracts: " + value2));
	}

	protected override void OnFail(Exception e)
	{
		Console.print(e.ToString(), Color.red);
		FailedAction();
		base.OnFail(e);
	}
}
