using System;
using System.Reflection;

[Obfuscation(Exclude = true)]
[Flags]
public enum KillStreakEnum
{
	none = 0,
	kill = 1,
	headshot = 2,
	doubleKill = 4,
	trippleKill = 8,
	longShot = 0x10,
	grenade = 0x20,
	rage = 0x40,
	storm = 0x80,
	suicide = 0x100,
	assist = 0x200,
	prokill = 0x400,
	sitkill = 0x800,
	peepkill = 0x1000,
	doubleHeadshot = 0x2000,
	vipkill = 0x4000,
	quadkill = 0x8000,
	legendarykill = 0x10000
}
