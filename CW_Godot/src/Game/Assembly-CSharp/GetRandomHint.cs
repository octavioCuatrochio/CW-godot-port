using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/GetRandomHint")]
internal class GetRandomHint : DatabaseEvent
{
	public static string Hint = string.Empty;

	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("getrandomhint.php?", GetRandomHintFinished, null, string.Empty, string.Empty);
	}

	public void GetRandomHintFinished(string text, string url)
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
		if ((int)dictionary["result"] == 0)
		{
			Hint = (string)dictionary["hint_text"];
		}
	}
}
