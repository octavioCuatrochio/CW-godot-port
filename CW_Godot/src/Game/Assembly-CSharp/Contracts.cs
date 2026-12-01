using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Contracts")]
internal class Contracts : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		Console.print("Contracts", Color.grey);
		HtmlLayer.Request("?action=get_contracts", OnResponse, OnFail, string.Empty, string.Empty);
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
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error"));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error:" + dictionary["error"]));
			return;
		}
		Console.print("Contracts get Finished", Color.green);
		if (dictionary.ContainsKey("user_id") && dictionary.ContainsKey("contracts") && !dictionary.ContainsKey("timer"))
		{
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
