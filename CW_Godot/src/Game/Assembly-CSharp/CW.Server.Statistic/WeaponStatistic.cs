using System.Collections.Generic;

namespace CW.Server.Statistic;

internal class WeaponStatistic
{
	private Weapon _bestWeapon;

	private Dictionary<int, Weapon> _data = new Dictionary<int, Weapon>();

	public Weapon BestWeapon => _bestWeapon;

	public WeaponStatistic()
	{
		_bestWeapon = new Weapon();
		_bestWeapon.WeaponID = -1;
		_bestWeapon.WeaponKills = 0;
	}

	public void GatherStatistic(int weaponID)
	{
		if (_data.TryGetValue(weaponID, out var value))
		{
			value.WeaponKills++;
			if (_bestWeapon.WeaponKills < value.WeaponKills)
			{
				_bestWeapon = value;
			}
		}
		else
		{
			_data.Add(weaponID, CreateWeapon(weaponID));
		}
	}

	private Weapon CreateWeapon(int weaponID)
	{
		Weapon weapon = new Weapon();
		weapon.WeaponID = weaponID;
		weapon.WeaponKills = 1;
		return weapon;
	}

	public void Clear()
	{
		_data.Clear();
		_bestWeapon = new Weapon();
		_bestWeapon.WeaponID = -1;
		_bestWeapon.WeaponKills = 0;
	}
}
