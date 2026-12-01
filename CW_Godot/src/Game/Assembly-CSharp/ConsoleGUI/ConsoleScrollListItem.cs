using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace ConsoleGUI;

internal class ConsoleScrollListItem : IScrollListItem, IComparable
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect ButtonRect = default;

	private Rect TextFieldRect = default;

	private LogEntry entry = new LogEntry();

	private float OpenedHeight;

	private float HeaderHeight = 30f;

	public float Width => CW.Port.Display.width - 50;

	public float Height => (!entry.opened) ? HeaderHeight : (HeaderHeight + OpenedHeight);

	public ConsoleScrollListItem(LogEntry entry)
	{
		this.entry = entry;
		ButtonRect = new Rect(0f, 0f, Width, Height);
		TextFieldRect = new Rect(0f, 0f, Width, Height);
		OpenedHeight = 10f + SingletoneForm<Console>.Instance.TextStyle.CalcHeight(new UiContent(entry.text), Width - 100f);
		HeaderHeight = 5f + SingletoneForm<Console>.Instance.HeadersStyle.CalcHeight(new UiContent(entry.header), Width);
	}

	public void DrawAt(float x, float y, int index)
	{
		ButtonRect.Set(5f + x, y, ButtonRect.width, HeaderHeight);
		if (entry.opened)
		{
			TextFieldRect.Set(20f + x, HeaderHeight + y, TextFieldRect.width, OpenedHeight);
			ui.GuiTextField(TextFieldRect, entry.text, SingletoneForm<Console>.Instance.TextStyle);
		}
	}

	public int CompareTo(object obj)
	{
		return 0;
	}
}
