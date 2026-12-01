using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

internal class GetCurrencyInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		Console.print("Get currency", Color.grey);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info("on responce get currency: " + text);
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
		if (dictionary != null)
		{
			Main.UserInfo.CurrencyInfo.Convert(dictionary, isWrite: false);
			Main.UserInfo.CurrencyInfo.ParsePrices((Dictionary<string, object>)dictionary["prices"]);
			Main.UserInfo.CurrencyInfo.ParseMultipliers((Dictionary<string, object>)dictionary["multiplier"]);
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}

	[Obfuscation(Exclude = true)]
	private void setCurrency(string s)
	{
		CW.Port.Log.Info("string. set currency: " + s);
		OnResponse(s);
	}

	[Obfuscation(Exclude = true)]
	private void setCurrency(object s)
	{
		CW.Port.Log.Info("object. set currency: " + s.ToString());
		OnResponse(s.ToString());
	}
}
