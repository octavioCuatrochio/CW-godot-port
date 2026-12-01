using System;
using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

[Serializable]
internal class Arrow : item
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D arrow;

	private Rect rect = default;

	public Rect Rect => rect;

	public void SetRect(Rect rect)
	{
		if ((this.rect.x != rect.x || this.rect.y != rect.y) && arrow != null)
		{
			this.rect.Set(rect.x, rect.y, arrow.width, arrow.height);
		}
	}

	public void DrawAt(Rect rect)
	{
		SetRect(rect);
		if (arrow != null)
		{
			ui.DrawTexture(this.rect, arrow);
		}
	}
}
