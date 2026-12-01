using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class CreepingLine
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private string _message = string.Empty;

	private float _messageLength = -1f;

	private float _messageStartPosition;

	private float _messageEndPosition;

	private bool calculateWidth;

	public static string TempMessage = string.Empty;

	private Color _tempColor;

	public void DrawAt(Rect areaRect, bool editable = false)
	{
		_tempColor = ui.GuiColor;
		if (string.IsNullOrEmpty(_message) && !string.IsNullOrEmpty(Main.UserInfo.ClanMessage))
		{
			_message = Main.UserInfo.ClanMessage;
		}
		if (!calculateWidth)
		{
			if (!string.IsNullOrEmpty(_message))
			{
				_messageLength = ui.CalcWidth(_message, MainGUI.Instance.fontDNC57, 20);
			}
			calculateWidth = true;
		}
		_messageEndPosition = _messageStartPosition + _messageLength;
		if (_messageEndPosition < areaRect.x)
		{
			_messageStartPosition = areaRect.width;
		}
		if (_messageLength > areaRect.width)
		{
			_messageStartPosition -= 100f * CW.Port.GameTime.deltaTime;
		}
		if (editable && areaRect.Contains(ui.MousePosition))
		{
			ui.GuiColor = new Color(1f, 1f, 1f, 0.5f);
		}
		ui.DrawTexture(new Rect(45f, 162f, ClanSystemWindow.I.Textures.MessageArrow.width, ClanSystemWindow.I.Textures.MessageArrow.height), ClanSystemWindow.I.Textures.MessageArrow);
		ui.DrawTexture(new Rect(25f, 191f, 658f, 30f), ClanSystemWindow.I.Textures.MessageBack);
		ui.GuiColor = _tempColor;
		ui.GuiBeginGroup(areaRect);
		ui.Label(new Rect(_messageStartPosition, 0f, _messageLength, areaRect.height), _message, ClanSystemWindow.I.Styles.LeaderMessageLabel);
		if (ui.Button(new Rect(0f, 0f, areaRect.width, areaRect.height), string.Empty, ClanSystemWindow.I.Styles.styleWhiteLabel14) && editable)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.EditClanMessage, Language.ClansEditMessagePopup, string.Empty, () =>
			{
				Main.AddDatabaseRequestCallBack<EditClanMessage>(() =>
				{
					_messageStartPosition = 0f;
					calculateWidth = false;
					_message = TempMessage;
					TempMessage = string.Empty;
				}, () =>
				{
				}, new object[1] { TempMessage });
			}, PopupState.editClanMessage, false, true, _message));
		}
		ui.GuiEndGroup();
	}
}
