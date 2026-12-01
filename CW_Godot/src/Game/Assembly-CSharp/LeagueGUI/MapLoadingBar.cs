using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class MapLoadingBar : IFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private CountdownSound _countdownSound = new CountdownSound();

	public void OnStart()
	{
		Audio.Play(LeagueWindow.I.MatchFound);
		SearchFrame.Accepted = true;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		LeagueHelpers.Twister();
		int num = (int)(Loader.Progress("GameData") * 100f);
		int num2 = CVars.LeagueLoadMapTimeout - (int)SearchFrame.Countdown.Time;
		string text = Language.LeagueMapLoading + " ... [" + num + "%] [" + MainGUI.Instance.SecondsToStringMS(num2) + "]";
		if (num2 <= 0)
		{
			text = Language.LeagueMapLoading + " ... [" + num + "%] " + Language.LeagueGameStarted;
		}
		ui.Label(LeagueWindow.I.Rects.SearchingRects[0], text, LeagueWindow.I.Styles.BrownLabel28);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[7], Language.LeagueMap, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[8], Language.LeagueMode, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[9], ClientLeagueSystem.Map, LeagueWindow.I.Styles.WhiteLabel14L);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[10], ClientLeagueSystem.Mode, LeagueWindow.I.Styles.WhiteLabel14L);
		_countdownSound.Play(num2);
	}

	public void OnUpdate()
	{
	}

	public void Clear()
	{
	}
}
