using System;
using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

[Serializable]
internal class Rectangle
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect rect = default;

	private Rect rectUp = default;

	private Rect rectDown = default;

	private Rect rectLeft = default;

	private Rect rectRight = default;

	public float borderSize = 1f;

	public Texture2D pix;

	public Rect Rect => rect;

	public void SetRect(Rect rect)
	{
		if (this.rect != rect)
		{
			this.rect = rect;
			rectUp.Set(rect.x, rect.y, rect.width, borderSize);
			rectDown.Set(rect.x, rect.yMax - borderSize, rect.width, borderSize);
			rectLeft.Set(rect.x, rect.y, borderSize, rect.height);
			rectRight.Set(rect.xMax - borderSize, rect.y, borderSize, rect.height);
		}
	}

	public void DrawAt(Rect rect)
	{
		SetRect(rect);
		if (pix != null)
		{
			DrawRect();
		}
	}

	private void DrawRect()
	{
		ui.DrawTexture(rectUp, pix, ScaleMode.StretchToFill);
		ui.DrawTexture(rectDown, pix, ScaleMode.StretchToFill);
		ui.DrawTexture(rectLeft, pix, ScaleMode.StretchToFill);
		ui.DrawTexture(rectRight, pix, ScaleMode.StretchToFill);
	}
}
