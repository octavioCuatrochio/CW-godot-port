using System.Collections.Generic;

internal class WeaponModsStorage
{
	private Dictionary<int, WeaponModsInfo> _weapons;

	private static WeaponModsStorage _instance;

	public Dictionary<int, WeaponModsInfo> Weapons => _weapons;

	public static WeaponModsStorage Instance()
	{
		return _instance ?? (_instance = new WeaponModsStorage());
	}

	public void FillStorage(string json)
	{
		_weapons = new Dictionary<int, WeaponModsInfo>();
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(json, string.Empty);
		Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dictionary["data"];
		foreach (KeyValuePair<string, object> item in dictionary2)
		{
			Dictionary<string, object> dictionary3 = (Dictionary<string, object>)item.Value;
			int key = (int)dictionary3["id"];
			Weapons.Add(key, new WeaponModsInfo(dictionary3));
		}
	}

	public WeaponModsInfo GetModsByWeaponId(int id)
	{
		if (Weapons.ContainsKey(id))
		{
			return Weapons[id];
		}
		return null;
	}
}
