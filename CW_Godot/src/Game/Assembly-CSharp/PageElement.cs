using System;
using CW.Port;
using CW.UI;

[Serializable]
public class PageElement
{
	public Rect rect = new Rect(0f, 0f, 64f, 64f);

	public bool whByTexture = true;

	public Color color = Color.white;

	private Color cacheColor = Color.white;

	public virtual Rect Rect
	{
		get
		{
			return rect;
		}
		set
		{
			rect = value;
		}
	}

	public virtual float Width
	{
		get
		{
			return rect.width;
		}
		set
		{
			rect.width = value;
		}
	}

	public virtual float Height
	{
		get
		{
			return rect.height;
		}
		set
		{
			rect.height = value;
		}
	}

	public virtual void PreDraw()
	{
		cacheColor = UiState.color;
	}

	public virtual void Draw(Vector2 mousePosition, bool enabled)
	{
		UiState.color *= color;
	}

	public virtual void AfterDraw()
	{
		UiState.color = cacheColor;
	}

	public virtual void Paint(Vector2 mousePosition, bool enabled)
	{
		PreDraw();
		Draw(mousePosition, enabled);
		AfterDraw();
	}
}
