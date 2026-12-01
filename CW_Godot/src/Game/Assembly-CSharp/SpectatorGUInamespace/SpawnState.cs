namespace SpectatorGUInamespace;

internal interface SpawnState
{
	void Draw(CW.UI.UiDraw ui);

	void OnUpdate();

	void OnConnected();

	void Spawn();
}
