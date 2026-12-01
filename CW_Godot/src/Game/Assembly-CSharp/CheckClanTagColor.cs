using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class CheckClanTagColor : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		int num = 3;
		HtmlLayer.Request("clans.php?action=check&needle=" + text + "&haystack_type=" + num, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary = null;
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
			return;
		}
		if ((int)dictionary["result"] == 0)
		{
			SuccessAction();
		}
		else if ((int)dictionary["result"] == 1)
		{
			FailedAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
		FailedAction();
	}
}
