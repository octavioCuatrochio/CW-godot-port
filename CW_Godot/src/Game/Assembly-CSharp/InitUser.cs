using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/Game/Events/InitUser")]
internal class InitUser : DatabaseEvent
{
	private bool JustUpdateSession;

	public static string AuthParams = string.Empty;

	public override void Initialize(params object[] args)
	{
		if (args.Length == 0)
		{
			JustUpdateSession = false;
		}
		else
		{
			JustUpdateSession = true;
		}
		Console.print("InitUser", Color.grey);
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mailru"))
		{
			string actions = "?action=init&platform=mailru&" + Main.AuthData.mailru_request;
			Console.print("InitUser Request");
			HtmlLayer.Request(actions, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ok"))
		{
			HtmlLayer.Request("?action=init&platform=ok&auth_sig=" + Main.AuthData.auth_sig + "&logged_user_id=" + Main.AuthData.logged_user_id + "&session_key=" + Main.AuthData.session_key + "&mid=" + Main.UserInfo.socialID + "&ok_sig=" + Main.AuthData.ok_sig + "&application_key=" + Main.AuthData.app_key + "&session_secret_key=" + Main.AuthData.session_secret_key + "&referer=" + Main.AuthData.referer, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--kg"))
		{
			HtmlLayer.Request("?action=init&platform=kg&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ag"))
		{
			HtmlLayer.Request("?action=init&platform=ag&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mc"))
		{
			HtmlLayer.Request("?action=init&platform=mc&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--yg"))
		{
			HtmlLayer.Request("?action=init_yg&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fb") || SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fb-omega"))
		{
			HtmlLayer.Request("?action=init&platform=fb&auth_key=" + Main.AuthData.authentication_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fr"))
		{
			HtmlLayer.SendCompressed("?action=init_fr", AuthParams, OnResponse, OnFail);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--standalone"))
		{
			bool flag = true;
			string actions2 = "?action=init&platform=standalone&version=" + CVars.Version + "&email=" + CW.Port.WebRequest.EscapeURL(Main.StandaloneMail) + "&password=" + CW.Port.WebRequest.EscapeURL(Main.StandalonePass) + "&savePass=" + (Main.SavePass && flag) + "&passHashed=" + (Main.PassHashed && flag);
			HtmlLayer.Request(actions2, OnResponse, OnFail, string.Empty, string.Empty);
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--vk"))
		{
			HtmlLayer.Request("?action=init&platform=vk&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
		else
		{
			HtmlLayer.Request("?action=init&platform=" + CVars.realm + "&auth_key=" + Main.AuthData.auth_key + "&mid=" + Main.UserInfo.socialID, OnResponse, OnFail, "mid=" + Main.UserInfo.socialID, string.Empty);
		}
	}

	protected override void OnResponse(string text, string url)
	{
		base.OnResponse(text, url);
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
			OnFail(new Exception("DataServer LoginError \n" + text + "\n" + ex));
			return;
		}
		int num = (int)dictionary["result"];
		if (num != 0)
		{
			if (CVars.IsStandaloneRealm)
			{
				StandaloneLoginRequest componentInChildren = SingletoneComponent<Main>.Instance.GetComponentInChildren<StandaloneLoginRequest>();
				if (componentInChildren != null)
				{
					componentInChildren.Failresult = num;
					if (componentInChildren.Failresult == 1006)
					{
						componentInChildren.TimeLeft = (int)dictionary["time_left"];
					}
				}
			}
			string text2 = "DataServer LoginError";
			if (dictionary.TryGetValue("message", out var value))
			{
				text2 += value;
			}
			OnFail(new Exception(text2));
			return;
		}
		Main.CheckVersion(dictionary);
		if (CVars.IsStandaloneRealm)
		{
			CW.Port.Prefs.SetString("Login", Main.StandaloneMail);
			CW.Port.Prefs.SetInt("SavePass", Main.SavePass ? 1 : 0);
			if (Main.SavePass && dictionary.TryGetValue("sessionHash", out var value2))
			{
				CW.Port.Prefs.SetString("Password", value2 as string);
			}
			else
			{
				CW.Port.Prefs.SetString("Password", string.Empty);
			}
			CW.Port.Prefs.Save();
		}
		Console.print("InitUser Finished", Color.green);
		EventFactory.Call("HidePopup", new Popup(WindowsID.InitUser, Language.CWMainLoading, Language.CWMainInitUserDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		string obj = string.Empty;
		JSON.ReadWrite(dictionary, "hash", ref obj, isWrite: false);
		Main.UserInfo.HashID = obj;
		Console.print((int)dictionary["user_id"]);
		Main.UserInfo.userID = (int)dictionary["user_id"];
		Main.AuthData.sharedSecret = (string)dictionary["ss"];
		HtmlLayer.InitServerTime(dictionary);
		if (!JustUpdateSession)
		{
			SuccessAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
		FailedAction();
	}
}
