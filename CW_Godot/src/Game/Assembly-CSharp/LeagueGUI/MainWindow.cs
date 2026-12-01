namespace LeagueGUI;

internal class MainWindow : AbstractWindow
{
	private IFrame rulesFrame = new RulesFrame();

	private IFrame ratingFrame = new RatingFrame();

	private IFrame prizeFrame = new PrizesFrame();

	public override void OnStart()
	{
		rulesFrame.OnStart();
		ratingFrame.OnStart();
		prizeFrame.OnStart();
	}

	public override void OnDrawWindow()
	{
		if (LeagueWindow.I.controller.CurrentWindow == this)
		{
			LeagueWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		rulesFrame.Draw(ui);
		ratingFrame.Draw(ui);
		prizeFrame.Draw(ui);
	}

	public override void OnUpdate()
	{
		prizeFrame.OnUpdate();
	}
}
