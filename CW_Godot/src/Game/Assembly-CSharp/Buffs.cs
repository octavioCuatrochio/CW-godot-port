using System;

[Flags]
public enum Buffs
{
	none = 1,
	fire = 2,
	immortal = 4,
	health_boost = 8,
	placement = 0x10,
	beacon_user = 0x20,
	is_night = 0x40,
	VIP = 0x80,
	db_load = 0x100,
	db_save = 0x200,
	unblicable = 0x400,
	binocular = 0x800,
	hilighted = 0x1000,
	clanAllProfs = 0x2000,
	tactical_point_4 = 0x4000,
	bruno_helix = 0x8000,
	defender = 0x10000,
	bearBaseHurt = 0x20000,
	usecBaseHurt = 0x40000,
	brokenLeg = 0x80000,
	brokenHand = 0x100000,
	bleed = 0x200000,
	exp_disabled = 0x400000,
	tasks_disabled = 0x800000,
	leader_exp = 0x1000000,
	leader_health = 0x2000000,
	leader_regen = 0x4000000,
	destroyer_add_mag = 0x8000000,
	gunsmith_repair = 0x10000000,
	clan_squad = 0x20000000
}
