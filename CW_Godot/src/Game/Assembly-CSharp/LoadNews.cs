using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/Game/Events/LoadNews")]
internal class LoadNews : DatabaseEvent
{
	public static string news_id_cached = string.Empty;

	public override void Initialize(params object[] args)
	{
		if (!Main.IsGameLoaded)
		{
			HtmlLayer.Request("newsfeed.php?action=get&social_id=" + Main.UserInfo.socialID, OnResponse, OnFail, string.Empty, string.Empty);
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void OnResponse(string text, string url)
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
			OnFail(new Exception("Data Server Error \n url: " + url + "\nJSON = \n" + text + "\n ", ex));
			return;
		}
		if ((int)dictionary["result"] == 2)
		{
			OnFail(new Exception("Data Server Error " + dictionary["error_msg"].ToString()));
			return;
		}
		if ((int)dictionary["result"] == 1)
		{
			string desc = (string)dictionary["text"];
			news_id_cached = (string)dictionary["news_id"];
			if (!PopupGUI.showingDaliyBonus)
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.News, Language.ProjectNews, desc, PopupState.news, isError: false, Closable: true, "MarkNewsRead", string.Empty));
			}
		}
		CW.Port.Invokes.Invoke(this, "UpdateNews", 500f);
	}

	[Obfuscation(Exclude = true)]
	private void UpdateNews()
	{
		Initialize();
	}
}
