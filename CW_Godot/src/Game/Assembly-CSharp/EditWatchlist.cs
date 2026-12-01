using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class EditWatchlist : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = Crypt.ResolveVariable(args, "0", 0).ToString();
		string text2 = ((!Convert.ToBoolean(Crypt.ResolveVariable(args, "0", 1))) ? "?action=wl_add" : "?action=wl_remove") + "&user_id=" + text;
		HtmlLayer.Request(text2, OnResponse, OnFail, string.Empty, string.Empty);
		CW.Port.Log.Info(text2);
	}

	protected override void OnResponse(string text)
	{
		if (string.IsNullOrEmpty(text) || text == "NULL")
		{
			throw new Exception("String is null or empty");
		}
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		dictionary.TryGetValue("result", out var value);
		if (Convert.ToInt32(value) == 0)
		{
			SuccessAction();
			return;
		}
		if (Convert.ToInt32(value) == 1002)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Favorite, Language.AddToFavorites, "1002", () =>
			{
			}, PopupState.favorite, false, true));
			return;
		}
		if (Convert.ToInt32(value) == 1001)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Favorite, Language.AddToFavorites, "1001", () =>
			{
			}, PopupState.favorite, false, true));
			return;
		}
		FailedAction();
		if (value == null)
		{
			return;
		}
		throw new Exception(value.ToString());
	}

	protected override void OnFail(Exception e)
	{
		FailedAction();
	}
}
