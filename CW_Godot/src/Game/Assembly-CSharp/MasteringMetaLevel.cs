using System.Collections.Generic;

internal class MasteringMetaLevel
{
	public int Id;

	public int ExpToUnlock;

	public int GpToUnlock;

	public bool Hidden;

	public List<MasteringMod> Mods;

	public MasteringMetaLevel(Dictionary<string, object> dict, int metaId, int weaponId, bool hidden = false)
	{
		Id = metaId;
		Hidden = hidden;
		Convert(dict, isWrite: false, Id, weaponId);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite, int metaId, int weaponId)
	{
		JSON.ReadWrite(dict, "exp", ref ExpToUnlock, isWrite);
		JSON.ReadWrite(dict, "gp", ref GpToUnlock, isWrite);
		if (dict.ContainsKey("mods"))
		{
			ParseMods(dict["mods"] as Dictionary<string, object>, metaId, weaponId);
		}
	}

	private void ParseMods(Dictionary<string, object> dict, int metaId, int weaponId)
	{
		if (Mods == null)
		{
			Mods = new List<MasteringMod>();
		}
		else
		{
			Mods.Clear();
		}
		for (int i = 1; i < 5; i++)
		{
			string key = i.ToString();
			if (dict.ContainsKey(key))
			{
				if (dict[key] is Dictionary<string, object> dictionary)
				{
					int id = int.Parse(dictionary["mod"].ToString());
					MasteringMod modById = ModsStorage.Instance().GetModById(id);
					if (!modById.WeaponSpecificInfo.ContainsKey(weaponId))
					{
						modById.WeaponSpecificInfo.Add(weaponId, new WeaponSpecificModInfo(dictionary, metaId, i));
					}
					Mods.Add(modById);
				}
			}
			else
			{
				Mods.Add(null);
			}
		}
	}
}
