using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class RulesBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public float BarWidth => 370f;

	public float BarHeigth => 2000f;

	public float Width => BarWidth;

	public float Height => BarHeigth;

	public int CompareTo(object obj)
	{
		return 0;
	}

	public void DrawAt(float x, float y, int index)
	{
		DrawBar(x, y);
	}

	private void DrawBar(float x, float y)
	{
		ui.Label(new Rect(5f, 5f, BarWidth - 15f, BarHeigth), LeagueWindow.I.LeagueInfo.Rules, LeagueWindow.I.Styles.WhiteLabel15);
	}
}
