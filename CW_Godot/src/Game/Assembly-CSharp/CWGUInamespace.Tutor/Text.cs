using System;
using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

[Serializable]
internal class Text
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect rect = default;

	public UiStyle style = new UiStyle();

	public UiContent content = new UiContent(string.Empty);

	private float width = 220f;

	private float height;

	private int size;

	public Rect Rect => rect;

	private void SetRect(float x, float y)
	{
		if (x != rect.x || y != rect.y)
		{
			if (height == 0f || content.text.Length != size)
			{
				height = style.CalcHeight(content, width);
				size = content.text.Length;
			}
			rect.Set(x, y, width, height);
		}
	}

	public void DrawAt(float x, float y)
	{
		SetRect(x, y);
		ui.Label(rect, content, style);
	}
}
