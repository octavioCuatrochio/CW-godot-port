using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

[Serializable]
public class ScrollList
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Vector2 ScrollPosition = default;

	protected List<IScrollListItem> ItemList;

	public float FillDensity = 10f;

	public Rect OverRect = default;

	public Rect InnerRect = default;

	public int DeltaIndex;

	protected float scrollPosMin;

	public ScrollList()
	{
		ItemList = new List<IScrollListItem>();
	}

	public virtual void Draw(CW.UI.UiDraw ui)
	{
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
		for (int i = (int)(ScrollPosition.y / FillDensity); (float)i < (ScrollPosition.y + OverRect.height) / FillDensity; i++)
		{
			if (i < ItemList.Count)
			{
				ItemList[i].DrawAt(InnerRect.x, FillDensity * (float)i, i + DeltaIndex);
			}
		}
		ui.GuiEndScrollView();
	}

	public virtual void Sort()
	{
		ItemList.Sort();
	}

	public virtual void Remove(IScrollListItem item)
	{
		ItemList.Remove(item);
	}

	public virtual void Add(IScrollListItem item)
	{
		ItemList.Add(item);
	}

	public virtual void Clear()
	{
		ItemList.Clear();
	}
}
