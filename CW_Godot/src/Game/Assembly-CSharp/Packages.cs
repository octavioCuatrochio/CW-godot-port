using System;
using System.Collections.Generic;

[Serializable]
internal class Packages : Convertible
{
	private string _cachedName;

	private string _cachedDescription;

	public int gp_price;

	public int cr_price;

	public int set;

	public int ID = -1;

	public PackageItem[] items;

	private ELanguage _cachedlanguage;

	public string name
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedName;
		}
	}

	public string description
	{
		get
		{
			RecacheStringsIfNeeded();
			return _cachedDescription;
		}
	}

	public Packages()
	{
	}

	public Packages(Dictionary<string, object> dict, int ID)
	{
		this.ID = ID;
		gp_price = 0;
		cr_price = 0;
		JSON.ReadWrite(dict, "price_gp", ref gp_price, isWrite: false);
		JSON.ReadWrite(dict, "price_cr", ref cr_price, isWrite: false);
		JSON.ReadWrite(dict, "set", ref set, isWrite: false);
		items = new PackageItem[((Dictionary<string, object>[])dict["items"]).Length];
		for (int i = 0; i < items.Length; i++)
		{
			items[i] = new PackageItem(((Dictionary<string, object>[])dict["items"])[i]);
		}
	}

	private void RecacheStringsIfNeeded()
	{
		if (string.IsNullOrEmpty(_cachedName) || _cachedDescription == null || _cachedlanguage != Language.CurrentLanguage)
		{
			_cachedName = Globals.I.packages[ID]["name"] as string;
			if (Globals.I.packages[ID].TryGetValue("description", out var value))
			{
				_cachedDescription = value as string;
			}
			else
			{
				_cachedDescription = string.Empty;
			}
			_cachedlanguage = Language.CurrentLanguage;
		}
	}

	public void Unlock()
	{
		for (int i = 0; i < items.Length; i++)
		{
			items[i].Unlock();
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
	}
}
