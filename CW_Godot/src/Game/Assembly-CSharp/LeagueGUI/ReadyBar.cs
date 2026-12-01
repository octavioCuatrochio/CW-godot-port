using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ReadyBar : IFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private float _prevTime;

	private float _waitTime = 16f;

	private Texture2D _green;

	private Texture2D _red;

	public void OnStart()
	{
		Audio.Play(LeagueWindow.I.MatchFound);
		_green = LeagueWindow.I.Textures.OnlineSpot[0];
		_red = LeagueWindow.I.Textures.OnlineSpot[1];
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.Label(LeagueWindow.I.Rects.SearchingRects[5], Language.LeagueGameReady, LeagueWindow.I.Styles.BrownLabel28);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[1], Language.LeagueInQueue, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[2], Language.LeaguePlaying, LeagueWindow.I.Styles.BrownLabelR);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[3], ClientLeagueSystem.PlayersInQueue.ToString(), LeagueWindow.I.Styles.WhiteLabel14L);
		ui.Label(LeagueWindow.I.Rects.SearchingRects[4], ClientLeagueSystem.PlayersInMatches.ToString(), LeagueWindow.I.Styles.WhiteLabel14L);
		if (!SearchFrame.Accepted)
		{
			return;
		}
		ui.GuiBeginGroup(new Rect((800 - 20 * ClientLeagueSystem.PlayersTotal) / 2, 20f, 20 * ClientLeagueSystem.PlayersTotal, _red.height));
		for (int i = 0; i < ClientLeagueSystem.PlayersTotal; i++)
		{
			if (i >= ClientLeagueSystem.PlayersTotal - ClientLeagueSystem.PlayersExpected)
			{
				ui.DrawTexture(new Rect(0 + 20 * i, 0f, _red.width, _red.height), _red);
			}
			else
			{
				ui.DrawTexture(new Rect(0 + 20 * i, 0f, _green.width, _green.height), _green);
			}
		}
		ui.GuiEndGroup();
	}

	public void OnUpdate()
	{
	}

	public void Clear()
	{
	}
}
