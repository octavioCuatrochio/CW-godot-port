using System.Collections.Generic;

internal class PlayerWeapon
{
	public Dictionary<ModType, int> WeaponMods;

	public PlayerWeapon(Dictionary<ModType, int> mods)
	{
		WeaponMods = mods;
	}
}
