using System.Collections.Generic;

internal class Suit
{
	public int Id;

	public Dictionary<int, WeaponMods> CurrentWeaponsMods;

	public Suit(int id, Dictionary<string, object> suitDictionary)
	{
		Id = id;
		CurrentWeaponsMods = new Dictionary<int, WeaponMods>();
		foreach (KeyValuePair<string, object> item in suitDictionary)
		{
			CurrentWeaponsMods.Add(int.Parse(item.Key), new WeaponMods((Dictionary<string, object>)item.Value));
		}
	}
}
