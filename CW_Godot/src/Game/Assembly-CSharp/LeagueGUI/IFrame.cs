namespace LeagueGUI;

internal interface IFrame
{
	void OnStart();

	void Draw(CW.UI.UiDraw ui);

	void OnUpdate();

	void Clear();
}
