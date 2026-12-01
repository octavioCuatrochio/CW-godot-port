using System.Reflection;

[Obfuscation(Exclude = true)]
public enum WeaponSpecific
{
	any = 0,
	storm_trooper = 1,
	scout = 4,
	sniper = 8,
	destroyer = 16,
	gunsmith = 32,
	careerist = 64,
	none = int.MinValue
}
