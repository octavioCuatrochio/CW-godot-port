using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ExtendedRatingBar : RatingBar, IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture2D[] t = new Texture2D[3];

	private Texture2D _gp;

	private Texture2D _cr;

	public new float BarWidth => 360f;

	public new float BarHeigth => 94f;

	public new float Width => BarWidth;

	public float Heigth => BarHeigth;

	public ExtendedRatingBar()
	{
	}

	public ExtendedRatingBar(LeagueRatingInfo info)
		: base(info)
	{
		for (int i = 0; i < t.Length; i++)
		{
			t[i] = LeagueWindow.I.LeagueInfo.SeasonPrizes[i].AwardIcon;
		}
		_gp = MainGUI.Instance.gldIcon;
		_cr = MainGUI.Instance.crIcon;
	}

	public new int CompareTo(object obj)
	{
		return 0;
	}

	public new void DrawAt(float x, float y, int index)
	{
		base.DrawAt(x, y, index);
		DrawExtendedBar(x, y + 48f, index);
	}

	private void DrawExtendedBar(float x, float y, int index)
	{
		ui.DrawTexture(new Rect(x, y, base.BarWidth, base.BarHeigth), LeagueWindow.I.Textures.DarkGray);
		if (index < 3)
		{
			ui.DrawTexture(new Rect(x, y, back[index].width, back[index].height), back[index]);
		}
		ui.Label(new Rect(x + 50f, y + 25f, 0f, 0f), Language.LeaguePrizes, LeagueWindow.I.Styles.WhiteLabel14);
		if (index < 3)
		{
			ui.DrawTexture(new Rect(x + 150f, y + 1f, t[index].width, t[index].height), t[index]);
			ui.Label(new Rect(x + 230f, y + 18f, 20f, 14f), "+", LeagueWindow.I.Styles.WhiteLabel14);
			ui.Label(new Rect(x + 230f, y + 19f, 50f, 14f), LeagueWindow.I.LeagueInfo.SeasonPrizes[index].Amount.ToString(), LeagueWindow.I.Styles.GPLabel);
			ui.DrawTexture(new Rect(x + 280f, y + 15f, _gp.width, _gp.height), _gp);
		}
		else if (index < 10)
		{
			string text = Helpers.SeparateNumericString(LeagueWindow.I.LeagueInfo.SeasonPrizes[3].Amount.ToString());
			ui.Label(new Rect(x + 125f, y + 18f, 100f, 14f), text, LeagueWindow.I.Styles.CRLabel);
			ui.DrawTexture(new Rect(x + 230f, y + 14f, _gp.width, _gp.height), _gp);
		}
		else if (index < 100)
		{
			string text2 = Helpers.SeparateNumericString(LeagueWindow.I.LeagueInfo.SeasonPrizes[4].Amount.ToString());
			ui.Label(new Rect(x + 125f, y + 18f, 100f, 14f), text2, LeagueWindow.I.Styles.CRLabel);
			ui.DrawTexture(new Rect(x + 230f, y + 14f, _gp.width, _gp.height), _gp);
		}
		else
		{
			string text3 = Helpers.SeparateNumericString(LeagueWindow.I.LeagueInfo.SeasonPrizes[5].Amount.ToString());
			ui.Label(new Rect(x + 125f, y + 18f, 100f, 14f), text3, LeagueWindow.I.Styles.CRLabel);
			ui.DrawTexture(new Rect(x + 230f, y + 14f, _gp.width, _gp.height), _gp);
		}
	}
}
