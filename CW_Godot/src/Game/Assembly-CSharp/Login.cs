using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using JsonFx.Json;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Login")]
internal class Login : DatabaseEvent
{
	public static string FriendListRaw = string.Empty;

	public override void Initialize(params object[] args)
	{
		if (!LoadProfile.splashScreenOn)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Login, Language.CWMainLoading, Language.CWMainLoginDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		}
		Console.print("Login", Color.grey);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.StandaloneLoginCaption, string.Empty, PopupState.StandaloneLogin, isError: false, Closable: true, "ExitGame", string.Empty));
	}

	protected override void OnResponse(string str)
	{
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ((!string.IsNullOrEmpty(str)) ? ((Dictionary<string, object>)JsonReader.Deserialize(str)) : new Dictionary<string, object>());
		}
		catch (Exception)
		{
			dictionary = new Dictionary<string, object>();
		}
		object value = null;
		if (dictionary.TryGetValue("login", out value))
		{
			str = (string)value;
		}
		if (dictionary.TryGetValue("friends", out value))
		{
			FriendListRaw = (string)value;
		}
		base.OnResponse(str);
		Main.AuthData = new AuthData();
		try
		{
			Main.AuthData.mailru_request = str;
			string[] array = str.Split('&');
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mailru"))
				{
					if (text.Contains("is_app_user"))
					{
						array = text.Split('=');
						Main.AuthData.is_app_user = Convert.ToInt32(array[1]);
					}
					if (text.Contains("session_key"))
					{
						array = text.Split('=');
						Main.AuthData.session_key = array[1];
					}
					if (text.Contains("vid"))
					{
						array = text.Split('=');
						Console.print(array[1]);
						Main.UserInfo.socialID = array[1];
						Main.AuthData.vid = Main.UserInfo.socialID;
					}
					if (text.Contains("oid"))
					{
						array = text.Split('=');
						Main.AuthData.oid = array[1];
					}
					if (text.Contains("app_id"))
					{
						array = text.Split('=');
						Main.AuthData.app_id = Convert.ToInt32(array[1]);
					}
					if (text.Contains("authentication_key"))
					{
						array = text.Split('=');
						Main.AuthData.authentication_key = array[1];
					}
					if (text.Contains("session_expire"))
					{
						array = text.Split('=');
						Main.AuthData.session_expire = Convert.ToInt32(array[1]);
					}
					if (text.Contains("ext_perm"))
					{
						array = text.Split('=');
						Main.AuthData.ext_perm = array[1];
					}
					if (text.Contains("sig"))
					{
						array = text.Split('=');
						Main.AuthData.sig = array[1];
					}
					if (text.Contains("window_id"))
					{
						array = text.Split('=');
						Main.AuthData.window_id = array[1];
					}
					if (text.Contains("partner_id"))
					{
						array = text.Split('=');
						Main.AuthData.partnerID = array[1];
					}
					if (text.Contains("referer_type"))
					{
						array = text.Split('=');
						Main.AuthData.referer_type = array[1];
					}
					if (text.Contains("referer_id"))
					{
						array = text.Split('=');
						Main.AuthData.referer_id = array[1];
					}
					if (text.Contains("view"))
					{
						array = text.Split('=');
						Main.AuthData.view = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ok"))
				{
					if (text.Contains("logged_user_id"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
						Main.AuthData.logged_user_id = array[1];
					}
					if (text.Contains("auth_sig"))
					{
						array = text.Split('=');
						Main.AuthData.auth_sig = array[1];
					}
					if (text.Contains("session_key"))
					{
						array = text.Split('=');
						Main.AuthData.session_key = array[1];
					}
					if (text.Contains("sig"))
					{
						array = text.Split('=');
						Main.AuthData.ok_sig = array[1];
					}
					if (text.Contains("session_secret_key"))
					{
						array = text.Split('=');
						Main.AuthData.session_secret_key = array[1];
					}
					if (text.Contains("application_key"))
					{
						array = text.Split('=');
						Main.AuthData.app_key = array[1];
					}
					if (text.Contains("referer"))
					{
						array = text.Split('=');
						Main.AuthData.referer = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fb") || SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fb-omega"))
				{
					if (text.Contains("signed_request"))
					{
						array = text.Split('=');
						Main.AuthData.authentication_key = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--kg"))
				{
					if (text.Contains("auth_key"))
					{
						array = text.Split('=');
						Main.AuthData.auth_key = array[1];
					}
					if (text.Contains("user_id"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ag"))
				{
					if (text.Contains("user_id"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
					}
					if (text.Contains("api_key"))
					{
						array = text.Split('=');
						Main.AuthData.app_key = array[1];
					}
					if (text.Contains("auth_token"))
					{
						array = text.Split('=');
						Main.AuthData.auth_key = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mc"))
				{
					if (text.Contains("user_id"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
					}
					if (text.Contains("access_token"))
					{
						array = text.Split('=');
						Main.AuthData.auth_key = array[1];
					}
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--yg"))
				{
					if (text.Contains("user_id"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
					}
					if (text.Contains("access_token"))
					{
						array = text.Split('=');
						Main.AuthData.auth_key = array[1];
					}
				}
				else
				{
					if (text.Contains("mid"))
					{
						array = text.Split('=');
						Main.UserInfo.socialID = array[1];
					}
					if (text.Contains("auth_key"))
					{
						array = text.Split('=');
						Main.AuthData.auth_key = array[1];
					}
				}
			}
		}
		catch (Exception e)
		{
			OnFail(e);
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Login, Language.CWMainLoading, Language.CWMainLoginFinishedDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("Login Finished", Color.green);
		Console.print("InitUser start");
		Main.AddDatabaseRequestCallBack<InitUser>(OnInitUserSuccess, OnInitUserFail, new object[0]);
	}

	private void OnInitUserSuccess()
	{
		CW.Port.Log.Info("InitUserComplete");
		if (!WWWUtil.contentIpLoaded)
		{
			Main.AddDatabaseRequest<GetContentIP>(new object[0]);
		}
		if (!Peer.Dedicated)
		{
			Main.AddDatabaseRequestCallBack<PassFriendList>(() =>
			{
				Main.AddDatabaseRequest<LoadProfile>(new object[0]);
			}, () =>
			{
				Main.AddDatabaseRequest<LoadProfile>(new object[0]);
			}, new object[1] { FriendListRaw });
		}
		else
		{
			LoadProfile.ServerInit();
		}
		SuccessAction();
		if (CVars.realm == "fb")
		{
			getGurrency(JsonWriter.Serialize(Globals.I.Bank));
		}
	}

	private void OnInitUserFail()
	{
		Console.print("InitUser failed");
		FailedAction();
	}

	private void getGurrency(string json)
	{
		Console.print("Get currency", Color.grey);
	}

	[Obfuscation(Exclude = true)]
	private void setCurrency(object s)
	{
		parseCurrency(s.ToString());
	}

	private void parseCurrency(string text)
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
			return;
		}
		if (dictionary != null)
		{
			Main.UserInfo.CurrencyInfo.Convert(dictionary, isWrite: false);
			Main.UserInfo.CurrencyInfo.ParsePrices((Dictionary<string, object>)dictionary["prices"]);
			Main.UserInfo.CurrencyInfo.ParseMultipliers((Dictionary<string, object>)dictionary["multiplier"]);
		}
	}

	[Obfuscation(Exclude = true)]
	public void BalanceChanged(object balance)
	{
		Main.Reload();
	}

	[Obfuscation(Exclude = true)]
	public void BalanceChangedMailru(int balance)
	{
		Console.print("SN balance change request");
		Main.AddDatabaseRequest<BalanceChangedMailruRequest>(new object[0]);
	}

	[Obfuscation(Exclude = true)]
	public void LoginFinished(string msg)
	{
		OnResponse(msg);
	}

	[Obfuscation(Exclude = true)]
	public void LoginError(Exception e)
	{
		base.OnFail(e);
	}

	[Obfuscation(Exclude = true)]
	public void WallPostDone()
	{
		Main.AddDatabaseRequest<ClearBonusInfo>(new object[0]);
	}

	[Obfuscation(Exclude = true)]
	public void FriendListStore(string message)
	{
		if (!string.IsNullOrEmpty(message))
		{
			if (CVars.n_httpDebug)
			{
				Console.print(message);
			}
			FriendListRaw = message;
		}
	}

	[Obfuscation(Exclude = true)]
	public void VKUploadScreenshot(string uploadURL)
	{
		CW.Port.Routine.Start(this, UploadScreenshot(uploadURL));
	}

	[Obfuscation(Exclude = true)]
	private async CW.Port.Routine UploadScreenshot(string url)
	{
		CW.Port.WebForm form = new CW.Port.WebForm();
		form.AddBinaryData("file1", Main.capturedPNG, "screenshot.png", "image/png");
		CW.Port.WebRequest request = new CW.Port.WebRequest(url, form);
		await request;
		if (request.error != null)
		{
			CW.Port.Log.Info(request.error);
			return;
		}
		Main.isUploadingScreenshot = false;
		VKSave(request.text);
	}

	[Obfuscation(Exclude = true)]
	private async CW.Port.Routine FBUploadScreenshot(string url)
	{
		CW.Port.WebForm form = new CW.Port.WebForm();
		form.AddBinaryData("source", Main.capturedPNG, "screenshot.png", "image/png");
		CW.Port.WebRequest request = new CW.Port.WebRequest(url, form);
		await request;
		if (request.error != null)
		{
			CW.Port.Log.Info(request.error);
			return;
		}
		Main.isUploadingScreenshot = false;
		VKSave(request.text);
	}

	[Obfuscation(Exclude = true)]
	public void VKSave(string response)
	{
		response = response.Replace("\\\"", "&&&&");
		response = response.Replace("\"", "****");
	}
}
