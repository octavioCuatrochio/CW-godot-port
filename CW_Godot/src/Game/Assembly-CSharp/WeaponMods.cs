using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class WeaponMods
{
	public Dictionary<ModType, int> Mods;

	public Dictionary<ModType, int> TemporaryMods;

	public WeaponMods(Dictionary<string, object> mods)
	{
		Mods = new Dictionary<ModType, int>();
		foreach (KeyValuePair<string, object> mod in mods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(int.Parse(mod.Value.ToString()));
			if (modById != null)
			{
				if (Mods.ContainsKey(modById.Type))
				{
					CW.Port.Log.Error(modById.EngShortName);
				}
				else
				{
					Mods.Add(modById.Type, modById.Id);
				}
			}
		}
		if (!Mods.ContainsKey(ModType.camo))
		{
			Mods.Add(ModType.camo, MasteringInfo.BaseCamoIndex);
		}
	}
}
