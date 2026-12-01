using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class GatheringTable : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public override void Draw(CW.UI.UiDraw ui)
	{
		DrawHeaders();
	}

	private void DrawHeaders()
	{
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[0], Language.LeagueRank, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[1], Language.LeagueRatingHeaderLvl, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[2], Language.LeagueRatingHeaderNameNick, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[3], Language.LeagueRatingHeaderLP, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[4], Language.LeagueRatingHeaderWins, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[5], Language.LeagueRatingHeaderDefeats, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(LeagueWindow.I.Rects.GatheringHeaderRects[6], Language.LeagueRatingHeaderLeaves, LeagueWindow.I.Styles.DarkGrayLabel);
	}
}
