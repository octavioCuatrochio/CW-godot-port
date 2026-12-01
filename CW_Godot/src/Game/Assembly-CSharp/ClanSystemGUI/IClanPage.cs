namespace ClanSystemGUI;

internal interface IClanPage
{
	void OnStart();

	void Draw(CW.UI.UiDraw ui);

	void OnUpdate();

	void Clear();
}
