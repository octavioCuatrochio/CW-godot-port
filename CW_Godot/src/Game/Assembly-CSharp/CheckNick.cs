using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/CheckNick")]
internal class CheckNick : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, "Player", 0);
		text = text.Replace("\n", string.Empty);
		HtmlLayer.Request("checknick.php?nick=" + CW.Port.WebRequest.EscapeURL(text), OnResponse, OnFail, string.Empty, string.Empty);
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
			EventFactory.Call("NickAvailable", false);
		}
		else if ((int)dictionary["result"] == 1)
		{
			EventFactory.Call("NickAvailable", true);
		}
	}
}
