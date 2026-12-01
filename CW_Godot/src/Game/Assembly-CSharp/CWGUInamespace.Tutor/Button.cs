using System;
using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

[Serializable]
internal class Button
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public delegate void execute();

	public execute action = () =>
	{
	};

	private Rect rect = default;

	public UiStyle style = new UiStyle();

	public UiContent content = new UiContent();

	private void SetRect(float x, float y)
	{
		if ((rect.x != x || rect.y != y) && style.normal.background != null)
		{
			rect.Set(x - (float)(style.normal.background.width / 2), y - (float)(style.normal.background.height / 2), style.normal.background.width, style.normal.background.height);
		}
	}

	public void DrawAt(float x, float y)
	{
		SetRect(x, y);
		if (ui.Button(rect, content, style))
		{
			action();
		}
	}
}
