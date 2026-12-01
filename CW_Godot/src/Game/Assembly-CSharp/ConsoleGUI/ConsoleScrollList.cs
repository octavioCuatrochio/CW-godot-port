using System;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

namespace ConsoleGUI;

[Serializable]
public class ConsoleScrollList : ScrollList
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private float CurentPos;

	private float lastScrollPos;

	private float lastPos;

	private int beginDrawIndex;

	private bool refresh;

	public ConsoleScrollList()
	{
		OverRect.Set(0f, 0f, CW.Port.Display.width - 30, 350f);
		FillDensity = 35f;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		OverRect.Set(0f, 0f, CW.Port.Display.width - 30, 350f);
		InnerRect.Set(InnerRect.x, InnerRect.y, InnerRect.width, FillDensity * (float)ItemList.Count);
		if (InnerRect.height < OverRect.height)
		{
			InnerRect.Set(InnerRect.x, InnerRect.y, InnerRect.width, OverRect.height);
		}
		ScrollPosition = ui.GuiBeginScrollView(OverRect, ScrollPosition, InnerRect, alwaysShowHorizontal: false, alwaysShowVertical: false);
		if (ScrollPosition.y < scrollPosMin)
		{
			ScrollPosition.y = scrollPosMin;
		}
		if (refresh)
		{
			CurentPos = 0f;
		}
		else
		{
			CurentPos = lastPos;
		}
		for (int i = beginDrawIndex; i < ItemList.Count; i++)
		{
			if (CurentPos > ScrollPosition.y)
			{
				ItemList[i].DrawAt(InnerRect.x, CurentPos, i + DeltaIndex);
				CW.Port.Log.Info(i);
				if (refresh)
				{
					refresh = false;
					beginDrawIndex = i;
					lastPos = CurentPos;
				}
			}
			if (CurentPos > ScrollPosition.y + OverRect.height)
			{
				break;
			}
			CurentPos += ItemList[i].Height;
		}
		ui.GuiEndScrollView();
	}
}
