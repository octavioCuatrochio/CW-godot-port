using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class BuyAttempt : DatabaseEvent
{
	private string attemptsCount = string.Empty;

	public override void Initialize(params object[] args)
	{
		attemptsCount = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		Console.print("Buy attempts. Request sending...", Color.grey);
		HtmlLayer.Request("?action=buyRoulette&count=" + attemptsCount, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception(Language.DataBaseFailure));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception(Language.DataBaseFailure));
			return;
		}
		Main.UserInfo.Attempts += Convert.ToInt32(attemptsCount);
		Main.UserInfo.GP -= Globals.I.RouletteInfo.AttemptCost * Convert.ToInt32(attemptsCount);
		SuccessAction();
		Console.print("Attempt added", Color.green);
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
		FailedAction();
	}
}
