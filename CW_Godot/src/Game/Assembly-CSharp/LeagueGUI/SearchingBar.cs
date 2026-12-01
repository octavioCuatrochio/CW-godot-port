using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class SearchingBar : IFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public void OnStart()
	{
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		LeagueHelpers.Twister();
		ui.Label(LeagueWindow.I.Rects.SearchingRects[0], Language.LeagueSearching + " ... [" + MainGUI.Instance.SecondsToStringMSS((int)LeagueWindow.Timer.Time) + "]", LeagueWindow.I.Styles.BrownLabel28);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[1], Language.LeagueInQueue, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[2], Language.LeaguePlaying, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[3], ClientLeagueSystem.PlayersInQueue.ToString(), LeagueWindow.I.Styles.WhiteLabel14L);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[4], ClientLeagueSystem.PlayersInMatches.ToString(), LeagueWindow.I.Styles.WhiteLabel14L);
	}

	public void OnUpdate()
	{
	}

	public void Clear()
	{
	}
}
