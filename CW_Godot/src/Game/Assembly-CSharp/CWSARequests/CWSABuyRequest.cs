using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CWSARequests;

internal class CWSABuyRequest : CWSARequest
{
	public override void Initialize(params object[] args)
	{
		bool flag = (bool)args[0];
		int num = (int)args[1];
		if (num < 1)
		{
			CW.Port.Log.Error("WrongPackageNumber");
			return;
		}
		string text = ((!flag) ? "cr_" : "gp_");
		string text2 = Language.CurrentLanguage switch
		{
			ELanguage.EN => "En", 
			ELanguage.RU => "Ru", 
			_ => "En", 
		};
		string actions = "?action=buyGP&sku=" + text + num + "&lang=" + text2;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		string text2 = (string)dictionary["url"];
		if (!text2.Contains("https://"))
		{
			text2 = "https://" + text2;
		}
		Godot.OS.ShellOpen(text2);
	}

	private async CW.Port.Routine OnApplicationFocus(bool focus)
	{
		if (focus)
		{
			await CW.Port.Wait.Seconds(1f);
			Main.AddDatabaseRequest<CWSAUpdateBalanceRequest>(new object[0]);
		}
	}
}
