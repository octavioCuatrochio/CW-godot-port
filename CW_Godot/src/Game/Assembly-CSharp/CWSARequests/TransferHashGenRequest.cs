using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CWSARequests;

internal class TransferHashGenRequest : CWSARequest
{
	private static string _cachedUrl;

	public override void Initialize(params object[] args)
	{
		if (string.IsNullOrEmpty(_cachedUrl))
		{
			HtmlLayer.Request("?action=hashGen", OnResponse, OnFail, string.Empty, string.Empty);
			return;
		}
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.TryGetValue("result", out var value))
		{
			if ((int)value == 0 || true)
			{
				_cachedUrl = (string)dictionary["url"];
			}
			else
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.PopupGUI, string.Empty, Language.ProfileAlreadyTransfered, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			}
		}
	}

	protected override void OnFail(Exception e, string url)
	{
		base.OnFail(e, url);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.PopupGUI, string.Empty, Language.ProfileTransferError, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		Main.UserInfo.IsProfileTransfered = false;
	}
}
