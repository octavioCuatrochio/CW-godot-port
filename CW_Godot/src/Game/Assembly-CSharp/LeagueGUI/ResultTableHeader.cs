using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ResultTableHeader
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture2D[] _tex = LeagueWindow.I.Textures.ResultTextures;

	private bool isBear;

	private int _winPoints;

	private bool _winner;

	public float Height => 60f;

	public ResultTableHeader()
	{
	}

	public ResultTableHeader(bool IsBear, ref int winPoints, bool winner)
	{
		isBear = IsBear;
		_winPoints = winPoints;
		_winner = winner;
	}

	public void DrawAt(float x, float y, int index)
	{
		ui.DrawTexture(new Rect(x, y, 780f, 35f), LeagueWindow.I.Textures.LightGray);
		ui.DrawTexture(new Rect(x + 5f, y + 4f, 37f, 28f), (!isBear) ? LeagueWindow.I.Textures.TeamIcon[1] : LeagueWindow.I.Textures.TeamIcon[0]);
		ui.Label(new Rect(x + 25f, y + 12f, 50f, 14f), (!isBear) ? "USEC" : "BEAR", LeagueWindow.I.Styles.WhiteLabel14);
		LeagueWindow.I.Styles.WhiteKorataki34.fontSize = 20;
		ui.Label(new Rect(x + 750f, y + 17f, 0f, 0f), _winPoints.ToString(), LeagueWindow.I.Styles.WhiteKorataki34);
		LeagueWindow.I.Styles.WhiteKorataki34.fontSize = 34;
		if (_winner)
		{
			ui.DrawTexture(new Rect(x + 705f, y + 2f, _tex[5].width, _tex[5].height), _tex[5]);
		}
		ui.Label(new Rect(x + 10f, y + 40f, 100f, 14f), Language.LeagueRank, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 47f, y + 40f, 100f, 14f), Language.LeagueRatingHeaderLvl, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 75f, y + 40f, 100f, 14f), Language.LeagueNickname, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 220f, y + 40f, 100f, 14f), Language.LeagueRatingHeaderLP, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 267f, y + 40f, 100f, 14f), Language.LeagueRatingHeaderWins, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 295f, y + 40f, 100f, 14f), Language.LeagueRatingHeaderDefeats, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 320f, y + 40f, 100f, 14f), Language.LeagueRatingHeaderLeaves, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 420f, y + 40f, 100f, 14f), Language.LeagueKills, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 475f, y + 40f, 100f, 14f), Language.LeagueDeaths, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 530f, y + 40f, 100f, 14f), Language.LeagueAssists, LeagueWindow.I.Styles.DarkGrayLabel);
		ui.Label(new Rect(x + 590f, y + 40f, 100f, 14f), "K/D", LeagueWindow.I.Styles.DarkGrayLabel);
		ui.DrawTexture(new Rect(x + 375f, y + 42f, _tex[0].width, _tex[0].height), _tex[0]);
		ui.DrawTexture(new Rect(x + 630f, y + 32f, _tex[1].width, _tex[1].height), _tex[1]);
		ui.DrawTexture(new Rect(x + 660f, y + 33f, _tex[2].width, _tex[2].height), _tex[2]);
		ui.DrawTexture(new Rect(x + 690f, y + 33f, _tex[3].width, _tex[3].height), _tex[3]);
		ui.DrawTexture(new Rect(x + 720f, y + 34f, _tex[4].width, _tex[4].height), _tex[4]);
	}
}
