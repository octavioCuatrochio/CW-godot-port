using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal interface IWindow
{
	void SetRect(Rect rect);

	void OnDrawWindow();

	void OnStart();

	void Draw(CW.UI.UiDraw ui);

	void OnUpdate();

	void OnReadyGame();

	void OnJoinGame();

	void OnWaitingPlayers();

	void OnCancelGame();

	void OnMapLoading();

	void OnMatchStarting();
}
