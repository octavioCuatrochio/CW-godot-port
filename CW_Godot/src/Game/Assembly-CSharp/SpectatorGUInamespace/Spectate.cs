namespace SpectatorGUInamespace;

internal interface Spectate
{
	void next();

	void OnConnected();

	void Enable();

	void Disable();

	void Draw(CW.UI.UiDraw ui);
}
