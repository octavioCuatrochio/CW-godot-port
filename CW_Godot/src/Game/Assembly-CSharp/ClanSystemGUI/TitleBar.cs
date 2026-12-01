using System;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class TitleBar : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private string str;

	public float Width => 660f;

	public float Height => 25f;

	public TitleBar(string str)
	{
		this.str = str;
	}

	public int CompareTo(object obj)
	{
		return 0;
	}

	public void DrawAt(float x, float y, int index)
	{
		ui.DrawTexture(new Rect(25f, y + 20f, 660f, 25f), ClanSystemWindow.I.Textures.narrowStripe);
		ui.Label(new Rect(25f, y + 20f, 660f, 25f), str, ClanSystemWindow.I.Styles.styleGrayLabel14);
	}

	public void SetStr(string str)
	{
		this.str = str;
	}
}
