using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace namespaceMainGUI;

[Serializable]
internal class PackageSet
{
	private Packages p;

	public Rect rectPlus = default;

	public Rect rectSetName = default;

	public Rect rectSetDescription = default;

	public float maxWidth;

	public List<PackageElement> items = new List<PackageElement>();

	public Packages Pack => p;

	public int ID => p.ID;

	public bool IsGP
	{
		get
		{
			if (p.gp_price > 0)
			{
				return true;
			}
			return false;
		}
	}

	public string setname => p.name;

	public string setdescription => p.description;

	public int price
	{
		get
		{
			if (IsGP)
			{
				return p.gp_price;
			}
			return p.cr_price;
		}
	}

	public PackageSet(Packages p)
	{
		this.p = p;
		items.Clear();
		PackageElement packageElement = null;
		maxWidth = 0f;
		for (int i = 0; i < p.items.Length; i++)
		{
			packageElement = new PackageElement(p.items[i]);
			maxWidth += packageElement.Width;
			items.Add(packageElement);
		}
	}

	public void Refresh()
	{
		for (int i = 0; i < items.Count; i++)
		{
			items[i].RecalcSize();
		}
	}
}
