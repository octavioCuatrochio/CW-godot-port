using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Popup
{
	public delegate void SomeAction();

	public int windowID = -1;

	public string title = string.Empty;

	public string desc = string.Empty;

	public bool closable;

	public string closeMethod = string.Empty;

	public PopupState popupState = PopupState.information;

	public string progressName = string.Empty;

	public bool error;

	public bool alreadyClicked;

	public Alpha popupA = new Alpha();

	public Rect rect;

	public SomeAction action = () =>
	{
	};

	public object[] args;

	public bool IsQuickGamePopup => popupState == PopupState.quickGame;

	public Popup()
	{
	}

	public Popup(WindowsID ID, string Title, string Desc, SomeAction action, PopupState pState = PopupState.information, bool isError = false, bool Closable = true, params object[] args)
	{
		windowID = (int)ID;
		title = Title;
		desc = Desc;
		popupState = pState;
		closable = Closable;
		closeMethod = string.Empty;
		progressName = string.Empty;
		error = isError;
		this.action = action;
		this.args = args;
	}

	public Popup(WindowsID ID, string Title, string Desc, PopupState pState = PopupState.information, bool isError = false, bool Closable = true, string CloseMethod = "", string inc = "")
	{
		windowID = (int)ID;
		title = Title;
		desc = Desc;
		popupState = pState;
		closable = Closable;
		closeMethod = CloseMethod;
		progressName = inc;
		error = isError;
	}

	public Popup(Popup i)
	{
		windowID = i.windowID;
		title = i.title;
		desc = i.desc;
		popupState = i.popupState;
		closable = i.closable;
		closeMethod = i.closeMethod;
		progressName = i.progressName;
		error = i.error;
	}

	public void Show(float time = 0.5f)
	{
		popupA.Show(time, 0f);
	}

	public void Once(float fade = 0.5f, float stay = 0.5f)
	{
		popupA.OnceLong(fade, stay);
	}

	public void Hide(Popup popup, float time = 0.5f, float delay = 0.5f)
	{
		popupA.Hide(time, delay);
		if (popup != null)
		{
			desc = popup.desc;
			popupState = popup.popupState;
			closable = popup.closable;
			closable = false;
			closeMethod = popup.closeMethod;
			progressName = popup.progressName;
		}
	}
}
