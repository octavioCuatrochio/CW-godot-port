using System;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class TestListItem : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public float Width => 450f;

	public float Height => 20f;

	public int CompareTo(object obj)
	{
		return 0;
	}

	public void DrawAt(float x, float y, int index)
	{
		ui.DrawTexture(new Rect(x, y, Width, 10f), MainGUI.Instance.red);
		ui.DrawTexture(new Rect(x, y + 10f, Width, 10f), MainGUI.Instance.blue);
	}
}
