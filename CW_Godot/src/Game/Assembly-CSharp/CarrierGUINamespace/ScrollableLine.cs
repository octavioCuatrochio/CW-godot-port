using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class ScrollableLine
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	protected List<IconContainer> container = new List<IconContainer>();

	public Texture2D contBackgr;

	public float deltaStep = 1f;

	protected float deltaPos;

	protected int startIndex;

	protected Rect lineRect;

	protected float maxContainerWidth;

	public ScrollableLine(Rect rect)
	{
		lineRect = rect;
	}

	public void ClearContainer()
	{
		container.Clear();
		maxContainerWidth = 0f;
		startIndex = 0;
		RecalcDeltaPos();
	}

	public void SetImage(IconContainer item)
	{
		maxContainerWidth += (float)item.Width + deltaPos;
		container.Add(item);
		RecalcDeltaPos();
	}

	private void RecalcDeltaPos()
	{
		if (lineRect.width < maxContainerWidth)
		{
			deltaPos = 70f;
		}
		else
		{
			deltaPos = lineRect.width / 2f - maxContainerWidth / 2f;
		}
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (container.Count > 0 && contBackgr != null)
		{
			ui.DrawTexture(new Rect(lineRect.x, lineRect.y, contBackgr.width, contBackgr.height), contBackgr);
		}
		int i = startIndex;
		int num = 0;
		for (; i < container.Count; i++)
		{
			if ((float)num + lineRect.x + deltaPos > lineRect.x)
			{
				container[i].DrawAt((float)num + lineRect.x + deltaPos, lineRect.y);
			}
			num += container[i].Width;
			if (deltaPos + (float)num > lineRect.width)
			{
				break;
			}
		}
	}

	public void Left()
	{
		if (!(maxContainerWidth <= lineRect.width))
		{
			deltaPos -= deltaStep;
			if (deltaPos < 0f - maxContainerWidth + lineRect.width)
			{
				deltaPos = 0f - maxContainerWidth + lineRect.width;
			}
		}
	}

	public void Right()
	{
		if (!(maxContainerWidth <= lineRect.width))
		{
			deltaPos += deltaStep;
			if (deltaPos > lineRect.width / 2f)
			{
				deltaPos = lineRect.width / 2f;
			}
		}
	}
}
