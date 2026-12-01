using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class PlayersWaitingBar : IFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private CountdownSound _countdownSound = new CountdownSound();

	public void OnStart()
	{
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		LeagueHelpers.Twister();
		int num = CVars.LeagueLoadMapTimeout - (int)SearchFrame.Countdown.Time;
		string text = Language.LeagueWaitingPlayers + " ... [" + MainGUI.Instance.SecondsToStringMS(num) + "]";
		if (num <= 0)
		{
			text = Language.LeagueWaitingPlayers + " ... ";
		}
		ui.Label(LeagueWindow.I.Rects.SearchingRects[0], text, LeagueWindow.I.Styles.BrownLabel28);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[7], Language.LeagueMap, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[8], Language.LeagueMode, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[9], ClientLeagueSystem.Map, LeagueWindow.I.Styles.WhiteLabel14L);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[10], ClientLeagueSystem.Mode, LeagueWindow.I.Styles.WhiteLabel14L);
		_countdownSound.Play(num);
	}

	public void OnUpdate()
	{
	}

	public void Clear()
	{
	}
}
