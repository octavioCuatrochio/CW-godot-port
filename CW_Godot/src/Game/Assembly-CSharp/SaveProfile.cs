using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/SaveProfile")]
internal class SaveProfile : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Save, Language.CWMainSave, Language.CWMainSaveDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Save", Color.grey);
		string data = Main.UserInfo.ToJSON(WPAK: false);
		HtmlLayer.SendCompressed("?action=save", data, OnResponse, OnFail);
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
		if (!dictionary.ContainsKey("result") || (int)dictionary["result"] != 0)
		{
			OnFail(new Exception("Data Server Error " + dictionary["message"].ToString() + " Responce: " + text));
			return;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Save, Language.CWMainSave, Language.CWMainSaveFinishedDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Save Finished", Color.green);
		Main.UserInfo.settings.graphics.OnProfileChanged(checkQuality: true);
	}

	// The DB write can be unavailable (Record mode blocks writes to the live server; a dropped connection otherwise). Client
	// settings have already been persisted locally by this point, so close the "saving" popup instead of leaving it spinning.
	// This is the overload the web layer actually invokes on failure (RequestFailed is (Exception, string url)).
	protected override void OnFail(Exception e, string url)
	{
		base.OnFail(e, url);
		EventFactory.Call("HidePopup", new Popup(WindowsID.Save, Language.CWMainSave, Language.CWMainSaveFinishedDesc, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		Main.UserInfo.settings.graphics.OnProfileChanged(checkQuality: true);
	}
}
