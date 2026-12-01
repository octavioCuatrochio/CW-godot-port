using System;
using System.Collections.Generic;
using JsonFx.Json;
using CW.Port;
using CW.UI;

internal class StandaloneKeepaliveRequest : DatabaseEvent
{
	private const string KeepAliveAction = "?action=keepalive";

	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=keepalive", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text, string url)
	{
		Dictionary<string, object> dictionary = FromJSON(text, string.Empty);
		if (!Convert.ToBoolean(dictionary["data"]))   // the server sends "data":1 (an int); (bool) unboxing threw
		{
			OnJsonDataFalse();
		}
	}

	private static Dictionary<string, object> FromJSON(string text, string name = "")
	{
		try
		{
			if (name == string.Empty)
			{
				return (Dictionary<string, object>)JsonReader.Deserialize(text);
			}
			return (Dictionary<string, object>)((Dictionary<string, object>)JsonReader.Deserialize(text))[name];
		}
		catch (Exception)
		{
			CW.Port.Log.Error("StandaloneKeepaliveRequest. parsing json error. NAME = " + ((name != null) ? name : "NULL"));
			return new Dictionary<string, object>();
		}
	}

	private void OnJsonDataFalse()
	{
		HtmlLayer.Cookies.Clear();
		Main.AddDatabaseRequest<InitUser>(new object[1] { true });
	}
}
