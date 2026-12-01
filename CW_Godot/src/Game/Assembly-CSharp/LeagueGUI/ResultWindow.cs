namespace LeagueGUI;

internal class ResultWindow : AbstractWindow
{
	private IFrame header = new ResultHeaderFrame();

	private IFrame body = new ResultBodyFrame();

	public override void OnStart()
	{
		header.OnStart();
		body.OnStart();
		SearchFrame.Accepted = false;
	}

	public override void OnDrawWindow()
	{
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		header.Draw(ui);
		body.Draw(ui);
	}
}
