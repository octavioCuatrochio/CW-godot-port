using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class MatchStartBar : IFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Timer _countdown = new Timer();

	private CountdownSound _countdownSound = new CountdownSound();

	public void OnStart()
	{
		_countdown.Start();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.Label(LeagueWindow.I.Rects.SearchingRects[5], Language.LeagueMatchStart, LeagueWindow.I.Styles.BrownLabel28);
		LeagueWindow.I.Styles.WhiteLabel20.fontSize = 36;
		int num = CVars.LeagueAllReadyStartTimeout - (int)_countdown.Time;
		if (num <= 0)
		{
			num = 0;
		}
		ui.Label(LeagueWindow.I.Rects.StartTimerRect, MainGUI.Instance.SecondsToStringMS(num), LeagueWindow.I.Styles.WhiteLabel20);
		LeagueWindow.I.Styles.WhiteLabel20.fontSize = 20;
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
