using System.Collections.Generic;

internal class WeaponModsInfo : Convertible
{
	public int WeaponId;

	public bool OpticAvailable;

	public bool TacticalAvailable;

	public bool SilencerAvailable;

	public bool AmmoTypeAvailable;

	public List<MasteringMetaLevel> MetaLevels;

	public WeaponModsInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "id", ref WeaponId, isWrite);
		JSON.ReadWrite(dict["isAvailable"] as Dictionary<string, object>, "optic", ref OpticAvailable, isWrite);
		JSON.ReadWrite(dict["isAvailable"] as Dictionary<string, object>, "tactical", ref TacticalAvailable, isWrite);
		JSON.ReadWrite(dict["isAvailable"] as Dictionary<string, object>, "silencer", ref SilencerAvailable, isWrite);
		JSON.ReadWrite(dict["isAvailable"] as Dictionary<string, object>, "ammo", ref AmmoTypeAvailable, isWrite);
		ParseMetaLevels(dict["meta"] as Dictionary<string, object>, WeaponId);
	}

	private void ParseMetaLevels(Dictionary<string, object> dict, int weaponId)
	{
		if (MetaLevels == null)
		{
			MetaLevels = new List<MasteringMetaLevel>();
		}
		else
		{
			MetaLevels.Clear();
		}
		int count = dict.Count;
		bool flag = false;
		for (int i = -1; i < count - 1; i++)
		{
			string key = i.ToString();
			if (!dict.ContainsKey(key) && i == 0)
			{
				MetaLevels.Add(new MasteringMetaLevel(new Dictionary<string, object>(), i, weaponId, hidden: true));
				flag = true;
			}
			else
			{
				MetaLevels.Add(new MasteringMetaLevel(dict[key] as Dictionary<string, object>, i, weaponId));
			}
		}
		if (flag)
		{
			int metaId = count - 1;
			string key2 = metaId.ToString();
			MetaLevels.Add(new MasteringMetaLevel(dict[key2] as Dictionary<string, object>, metaId, weaponId));
		}
	}
}
