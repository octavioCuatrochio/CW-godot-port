using System;
using CW.Port;
using CW.UI;

[Serializable]
public class PageTexture : PageElement
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture texture;

	public ScaleMode scaleMode;

	public bool alphaBlend = true;

	public float imageAspect;

	public override Rect Rect
	{
		get
		{
			return new Rect(rect.x, rect.y, Width, Height);
		}
		set
		{
			rect = value;
		}
	}

	public override float Width
	{
		get
		{
			if (whByTexture && (bool)texture)
			{
				return texture.width;
			}
			return rect.width;
		}
		set
		{
			rect.width = value;
		}
	}

	public override float Height
	{
		get
		{
			if (whByTexture && (bool)texture)
			{
				return texture.height;
			}
			return rect.height;
		}
		set
		{
			rect.height = value;
		}
	}

	public override void Draw(Vector2 mousePosition, bool enabled)
	{
		base.Draw(mousePosition, enabled);
		if ((bool)texture)
		{
			ui.DrawTexture(Rect, texture, scaleMode, alphaBlend, imageAspect);
		}
	}
}
