using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class GetAttempts : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=getAttempts", OnResponse, OnFail, string.Empty, string.Empty);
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
		}
		else
		{
			Main.UserInfo.Attempts = (int)dictionary["attempts"];
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
		FailedAction();
	}
}
