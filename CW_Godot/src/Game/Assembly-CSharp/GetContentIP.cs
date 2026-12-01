using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/Game/Events/GetContentIP")]
internal class GetContentIP : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		Console.print("GetContentIP", Color.grey);
		HtmlLayer.Request("getcontentinfo.php?", OnResponse, OnFail, string.Empty, string.Empty);
	}

	[Obfuscation(Exclude = true)]
	protected override void OnResponse(string text, string url)
	{
		base.OnResponse(text);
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
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error"));
			return;
		}
		WWWUtil.mirror = dictionary["server"] as string;
		Console.print("GetContentIP Finished", Color.green);
		WWWUtil.contentIpLoaded = true;
	}

	[Obfuscation(Exclude = true)]
	protected override void OnFail(Exception e)
	{
		Console.print(string.Concat(GetType(), " Error, Reload"), Color.red);
		Console.exception(e);
	}
}
