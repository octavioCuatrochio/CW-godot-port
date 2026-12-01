using System.Collections.Generic;

namespace Samples;

internal class SpawnEngine
{
	private item selectedItem;

	private List<item> list = new List<item>();

	public int SelectedID
	{
		get
		{
			if (selectedItem != null)
			{
				return selectedItem.GetID();
			}
			return -1;
		}
	}

	public void Add(item it)
	{
		if (!list.Contains(it))
		{
			it.Set(this);
			list.Add(it);
		}
	}

	public void Clear()
	{
		selectedItem = null;
		list.Clear();
	}

	public void DeleteByID(int ID)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].GetID() == ID)
			{
				list.RemoveAt(i);
			}
		}
	}

	public void ClickByID(int ID)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].GetID() == ID)
			{
				list[i].OnClick();
			}
		}
	}

	public void OnClick(item it)
	{
		selectedItem = it;
		for (int i = 0; i < list.Count; i++)
		{
			if (it != list[i])
			{
				list[i].Reset();
			}
		}
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		for (int i = 0; i < list.Count; i++)
		{
			list[i].Draw(ui);
		}
	}
}
