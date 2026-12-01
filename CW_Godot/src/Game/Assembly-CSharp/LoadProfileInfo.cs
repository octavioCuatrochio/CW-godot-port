using System;
using System.Collections.Generic;
using LeagueGUI;
using CW.Port;
using CW.UI;

internal class LoadProfileInfo : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("adm.php?q=ladder/profileinfo", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception innerException)
		{
			CW.Port.Log.Error(new Exception("JSON:" + text, innerException));
			return;
		}
		LeagueWindow.I.LeagueInfo.ParseUser(dictionary);
		SuccessAction();
	}
}
