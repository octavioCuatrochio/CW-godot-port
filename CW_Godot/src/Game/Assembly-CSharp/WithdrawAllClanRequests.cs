using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class WithdrawAllClanRequests : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=resetClanRequests", OnResponse, OnFail, string.Empty, string.Empty);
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
			OnFail(new Exception("Data Server Error"));
			if (Peer.Dedicated)
			{
				throw;
			}
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error"));
		}
		else
		{
			SuccessAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		FailedAction();
	}
}
