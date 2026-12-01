using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/HoneyPot")]
internal class HoneyPot : DatabaseEvent
{
	private bool honeyPotRecorded;

	private ViolationType type = ViolationType.None;

	public override void Initialize(params object[] args)
	{
		if (!honeyPotRecorded)
		{
			string text = (string)args[0];
			if (args.Length > 1)
			{
				type = (ViolationType)(int)args[1];
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			string text2 = text.Trim();
			Main.UserInfo.Violation.Value |= (int)type;
			string data = Main.UserInfo.Violation.Value.ToString();
			HtmlLayer.SendCompressed("?action=honeypot&user_id=" + Main.UserInfo.userID, data, OnResponse, OnFail);
		}
	}

	protected override void OnResponse(string text)
	{
		Main.UserInfo.Violation.Value |= (int)type;
		MonoBehaviour.print(text);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.BANNED, string.Empty, string.Empty, PopupState.banned, isError: false, Closable: false, string.Empty, string.Empty));
		honeyPotRecorded = true;
		Main.UserInfo.banned = 1;
	}

	protected override void OnFail(Exception e, string url)
	{
		Main.UserInfo.Violation.Value |= (int)type;
		Main.UserInfo.Violation.Value |= 4;
	}
}
