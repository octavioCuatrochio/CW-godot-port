using System.Reflection;

[Obfuscation(Exclude = true)]
public enum WeaponNature
{
	any = 0,
	none = 1,
	knife = 2,
	grenade = 4,
	pistol = 8,
	automatic_pistol = 0x10,
	automatic = 0x20,
	assault_rifle = 0x40,
	sniper_rifle = 0x80,
	shotgun = 0x100,
	machinegun = 0x200,
	mortar = 0x400
}
