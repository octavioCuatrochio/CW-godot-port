using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ResetContract")]
internal class ResetContract : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=initContracts", OnResponse, OnFail, string.Empty, string.Empty);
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
		Main.UserInfo.contractsInfo.DeltaTime = (int)dictionary["timer_end"];
		Main.UserInfo.contractsInfo.CurrentEasyIndex = (int)dictionary["current_easy"];
		Main.UserInfo.contractsInfo.CurrentNormalIndex = (int)dictionary["current_normal"];
		Main.UserInfo.contractsInfo.CurrentHardIndex = (int)dictionary["current_hard"];
		Main.UserInfo.contractsInfo.CurrentEasyCount = (int)dictionary["easy_counter"];
		Main.UserInfo.contractsInfo.CurrentNormalCount = (int)dictionary["normal_counter"];
		Main.UserInfo.contractsInfo.CurrentHardCount = (int)dictionary["hard_counter"];
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
	}
}
