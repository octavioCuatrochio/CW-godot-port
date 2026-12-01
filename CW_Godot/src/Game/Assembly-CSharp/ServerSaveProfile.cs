using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ServerSaveProfile")]
internal class ServerSaveProfile : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Save, Language.CWMainSave, Language.CWMainSaveDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Save", Color.grey);
		CW.Port.Log.Info("SERVER SAVE");
		string data = Main.UserInfo.ToJSON(WPAK: true);
		string text = "?action=idsave&user_id=" + Main.UserInfo.userID;
		if (CVars.IsStandaloneRealm)
		{
			text += "&platform=standalone";
		}
		HtmlLayer.SendCompressed(text, data, OnResponse, OnFail);
	}

	protected override void OnResponse(string text)
	{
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
		if ((int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error " + dictionary["message"].ToString()));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Save, Language.CWMainSave, Language.CWMainSaveFinishedDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		if (CVars.n_httpDebug)
		{
			Console.print("Save Finished", Color.green);
		}
		Main.UserInfo.settings.graphics.OnProfileChanged();
	}
}
