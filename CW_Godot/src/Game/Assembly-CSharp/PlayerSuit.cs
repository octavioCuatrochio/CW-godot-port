using System.Collections.Generic;

internal class PlayerSuit
{
	public Dictionary<int, PlayerWeapon> PlayerWeapons;

	public PlayerSuit(Dictionary<int, PlayerWeapon> weapons)
	{
		PlayerWeapons = weapons;
	}
}
