using System.Collections.Generic;

namespace LeagueGUI;

internal class LeagueWindowController
{
	private IWindow currentWindow;

	public IWindow MainWindow;

	public IWindow ResultWindow;

	public IWindow MatchmakeWindow;

	public IWindow CurrentWindow => currentWindow;

	public LeagueWindowController()
	{
		MainWindow = new MainWindow();
		ResultWindow = new ResultWindow();
		MatchmakeWindow = new MatchmakeWindow();
		currentWindow = MainWindow;
	}

	public void DownloadRankPoints()
	{
		HtmlLayer.Request("adm.php?q=setting/getLeague", (string text, string url) =>
		{
			Dictionary<string, object> dict = ArrayUtility.FromJSON(text, string.Empty);
			int[] obj = null;
			JSON.ReadWrite(dict, "ranks", ref obj, isWrite: false);
			LeagueHelpers.Ranks = obj;
		}, null, string.Empty, string.Empty);
	}

	public void OnStart()
	{
		MainWindow.OnStart();
		MatchmakeWindow.OnStart();
		ResultWindow.OnStart();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (currentWindow != null)
		{
			currentWindow.Draw(ui);
		}
	}

	public void OnUpdate()
	{
		if (currentWindow != null)
		{
			currentWindow.OnUpdate();
		}
	}

	public void SetState(IWindow state)
	{
		currentWindow = state;
		state.OnStart();
	}

	public IWindow GetState()
	{
		return currentWindow;
	}
}
