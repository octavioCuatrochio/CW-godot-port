//! Enums of the game used by the weapons and the hit code, generated from the C# sources (values as the C# enum declares them).
#![allow(non_upper_case_globals, dead_code)]

/// `Skills` (Skills.cs)
pub mod skills {
    pub const none: i32 = -1;
    pub const analyze1: i32 = 0;
    pub const analyze2: i32 = 1;
    pub const scan: i32 = 2;
    pub const analyze3: i32 = 3;
    pub const accr_p: i32 = 4;
    pub const mob1: i32 = 5;
    pub const sitspeed: i32 = 6;
    pub const rec_p: i32 = 7;
    pub const rel1: i32 = 8;
    pub const operator_pp: i32 = 9;
    pub const rel_p: i32 = 10;
    pub const mob2: i32 = 11;
    pub const ammo_p: i32 = 12;
    pub const ammo_pp: i32 = 13;
    pub const dam_p: i32 = 14;
    pub const knife: i32 = 15;
    pub const mob3: i32 = 16;
    pub const rec2_p: i32 = 17;
    pub const longb1: i32 = 18;
    pub const mast_p: i32 = 19;
    pub const firerate: i32 = 20;
    pub const mast_scout: i32 = 21;
    pub const uniq_p: i32 = 22;
    pub const silwalk: i32 = 23;
    pub const uniq_pp: i32 = 24;
    pub const hp5_scout: i32 = 25;
    pub const arm_limbs: i32 = 26;
    pub const fall: i32 = 27;
    pub const regen1: i32 = 28;
    pub const regen2: i32 = 29;
    pub const arm1: i32 = 30;
    pub const arm2: i32 = 31;
    pub const arm3: i32 = 32;
    pub const arm4: i32 = 33;
    pub const arm5: i32 = 34;
    pub const rel2: i32 = 35;
    pub const longb2: i32 = 36;
    pub const rec1: i32 = 37;
    pub const hp5_assault: i32 = 38;
    pub const ammo_shot: i32 = 39;
    pub const ammo_rifle: i32 = 40;
    pub const penetr: i32 = 41;
    pub const rel3: i32 = 42;
    pub const operator_storm: i32 = 43;
    pub const dam1: i32 = 44;
    pub const dam2: i32 = 45;
    pub const mob_shot: i32 = 46;
    pub const mob_rifle: i32 = 47;
    pub const stab_rifle: i32 = 48;
    pub const mast_storm: i32 = 49;
    pub const uniq_shot: i32 = 50;
    pub const uniq_rifle: i32 = 51;
    pub const car_hcunlock: i32 = 52;
    pub const rel2_shot: i32 = 53;
    pub const att1: i32 = 54;
    pub const att2: i32 = 55;
    pub const att3: i32 = 56;
    pub const att4: i32 = 57;
    pub const att5: i32 = 58;
    pub const hear1: i32 = 59;
    pub const hear2: i32 = 60;
    pub const hear3: i32 = 61;
    pub const conc: i32 = 62;
    pub const swalk_sniper: i32 = 63;
    pub const accr1: i32 = 64;
    pub const aim_rec: i32 = 65;
    pub const walk_accr: i32 = 66;
    pub const rel_sni2: i32 = 67;
    pub const operator_sni: i32 = 68;
    pub const accr2: i32 = 69;
    pub const marks: i32 = 70;
    pub const accr3: i32 = 71;
    pub const dam3: i32 = 72;
    pub const longb_sn: i32 = 73;
    pub const mast_sni: i32 = 74;
    pub const sit_accr: i32 = 75;
    pub const pro_sn: i32 = 76;
    pub const uniq_sni: i32 = 77;
    pub const hp5: i32 = 78;
    pub const des1: i32 = 79;
    pub const des2: i32 = 80;
    pub const des3: i32 = 81;
    pub const sonar1: i32 = 82;
    pub const sonar2: i32 = 83;
    pub const sonar3: i32 = 84;
    pub const mortar1: i32 = 85;
    pub const mortar2: i32 = 86;
    pub const mortar3: i32 = 87;
    pub const mob_mods: i32 = 88;
    pub const rep1: i32 = 89;
    pub const rep2: i32 = 90;
    pub const rep3: i32 = 91;
    pub const rep4: i32 = 92;
    pub const unbreak: i32 = 93;
    pub const colim_accr: i32 = 94;
    pub const rec_mods: i32 = 95;
    pub const colim_zoom: i32 = 96;
    pub const optics_accr: i32 = 97;
    pub const mob_sil: i32 = 98;
    pub const nodam_sil: i32 = 99;
    pub const accr_sil: i32 = 100;
    pub const apammo: i32 = 101;
    pub const nvg: i32 = 102;
    pub const fragarmor: i32 = 103;
    pub const aimspeed1: i32 = 104;
    pub const aimspeed2: i32 = 105;
    pub const rec2: i32 = 106;
    pub const rel_heavy: i32 = 107;
    pub const sit_rec: i32 = 108;
    pub const rel_mg1: i32 = 109;
    pub const rel_mg2: i32 = 110;
    pub const ammo: i32 = 111;
    pub const rec3: i32 = 112;
    pub const hp10: i32 = 113;
    pub const armor10: i32 = 114;
    pub const frag_id: i32 = 115;
    pub const longb_mg: i32 = 116;
    pub const mob_mg: i32 = 117;
    pub const mob_mg2: i32 = 118;
    pub const operator_mg: i32 = 119;
    pub const stab: i32 = 120;
    pub const mast_dest: i32 = 121;
    pub const uniq_mg: i32 = 122;
    pub const efd: i32 = 123;
    pub const efd2: i32 = 124;
    pub const efd_throw: i32 = 125;
    pub const efd_dam: i32 = 126;
    pub const efd_radius: i32 = 127;
    pub const stopper: i32 = 128;
    pub const stop_ammo: i32 = 129;
    pub const car_block: i32 = 130;
    pub const car_remove: i32 = 131;
    pub const car_suicide: i32 = 132;
    pub const car_streak12: i32 = 133;
    pub const car_streak2: i32 = 134;
    pub const car_night2: i32 = 135;
    pub const car_expbonus1: i32 = 136;
    pub const car_expbonus2: i32 = 137;
    pub const car_expbonus3: i32 = 138;
    pub const car_contr: i32 = 139;
    pub const car_exp2: i32 = 140;
    pub const car_exp3: i32 = 141;
    pub const car_wtask: i32 = 142;
    pub const car_ach: i32 = 143;
    pub const car_usec: i32 = 144;
    pub const car_bear: i32 = 145;
    pub const car_sp: i32 = 146;
    pub const car_health: i32 = 147;
    pub const car_night: i32 = 148;
    pub const car_weap: i32 = 149;
    pub const car_immortal: i32 = 150;
    pub const car_respawn: i32 = 151;
    pub const spec_mp5: i32 = 152;
    pub const lp_gain: i32 = 153;
    pub const lp_protect: i32 = 154;
    pub const last: i32 = 155;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("none", -1), ("analyze1", 0), ("analyze2", 1), ("scan", 2), ("analyze3", 3), ("accr_p", 4), ("mob1", 5), ("sitspeed", 6), ("rec_p", 7), ("rel1", 8), ("operator_pp", 9), ("rel_p", 10), ("mob2", 11), ("ammo_p", 12), ("ammo_pp", 13), ("dam_p", 14), ("knife", 15), ("mob3", 16), ("rec2_p", 17), ("longb1", 18), ("mast_p", 19), ("firerate", 20), ("mast_scout", 21), ("uniq_p", 22), ("silwalk", 23), ("uniq_pp", 24), ("hp5_scout", 25), ("arm_limbs", 26), ("fall", 27), ("regen1", 28), ("regen2", 29), ("arm1", 30), ("arm2", 31), ("arm3", 32), ("arm4", 33), ("arm5", 34), ("rel2", 35), ("longb2", 36), ("rec1", 37), ("hp5_assault", 38), ("ammo_shot", 39), ("ammo_rifle", 40), ("penetr", 41), ("rel3", 42), ("operator_storm", 43), ("dam1", 44), ("dam2", 45), ("mob_shot", 46), ("mob_rifle", 47), ("stab_rifle", 48), ("mast_storm", 49), ("uniq_shot", 50), ("uniq_rifle", 51), ("car_hcunlock", 52), ("rel2_shot", 53), ("att1", 54), ("att2", 55), ("att3", 56), ("att4", 57), ("att5", 58), ("hear1", 59), ("hear2", 60), ("hear3", 61), ("conc", 62), ("swalk_sniper", 63), ("accr1", 64), ("aim_rec", 65), ("walk_accr", 66), ("rel_sni2", 67), ("operator_sni", 68), ("accr2", 69), ("marks", 70), ("accr3", 71), ("dam3", 72), ("longb_sn", 73), ("mast_sni", 74), ("sit_accr", 75), ("pro_sn", 76), ("uniq_sni", 77), ("hp5", 78), ("des1", 79), ("des2", 80), ("des3", 81), ("sonar1", 82), ("sonar2", 83), ("sonar3", 84), ("mortar1", 85), ("mortar2", 86), ("mortar3", 87), ("mob_mods", 88), ("rep1", 89), ("rep2", 90), ("rep3", 91), ("rep4", 92), ("unbreak", 93), ("colim_accr", 94), ("rec_mods", 95), ("colim_zoom", 96), ("optics_accr", 97), ("mob_sil", 98), ("nodam_sil", 99), ("accr_sil", 100), ("apammo", 101), ("nvg", 102), ("fragarmor", 103), ("aimspeed1", 104), ("aimspeed2", 105), ("rec2", 106), ("rel_heavy", 107), ("sit_rec", 108), ("rel_mg1", 109), ("rel_mg2", 110), ("ammo", 111), ("rec3", 112), ("hp10", 113), ("armor10", 114), ("frag_id", 115), ("longb_mg", 116), ("mob_mg", 117), ("mob_mg2", 118), ("operator_mg", 119), ("stab", 120), ("mast_dest", 121), ("uniq_mg", 122), ("efd", 123), ("efd2", 124), ("efd_throw", 125), ("efd_dam", 126), ("efd_radius", 127), ("stopper", 128), ("stop_ammo", 129), ("car_block", 130), ("car_remove", 131), ("car_suicide", 132), ("car_streak12", 133), ("car_streak2", 134), ("car_night2", 135), ("car_expbonus1", 136), ("car_expbonus2", 137), ("car_expbonus3", 138), ("car_contr", 139), ("car_exp2", 140), ("car_exp3", 141), ("car_wtask", 142), ("car_ach", 143), ("car_usec", 144), ("car_bear", 145), ("car_sp", 146), ("car_health", 147), ("car_night", 148), ("car_weap", 149), ("car_immortal", 150), ("car_respawn", 151), ("spec_mp5", 152), ("lp_gain", 153), ("lp_protect", 154), ("last", 155)];
}
/// `Cl_Skills` (Cl_Skills.cs)
pub mod cl_skills {
    pub const cl_efd: i32 = 0;
    pub const cl_dam: i32 = 1;
    pub const cl_armor: i32 = 2;
    pub const cl_lead1: i32 = 3;
    pub const cl_lead2: i32 = 4;
    pub const cl_lead3: i32 = 5;
    pub const cl_bonus1: i32 = 6;
    pub const cl_bonus2: i32 = 7;
    pub const cl_bonus3: i32 = 8;
    pub const cl_scout1: i32 = 9;
    pub const cl_scout2: i32 = 10;
    pub const cl_scout3: i32 = 11;
    pub const cl_storm1: i32 = 12;
    pub const cl_storm2: i32 = 13;
    pub const cl_storm3: i32 = 14;
    pub const cl_sni1: i32 = 15;
    pub const cl_sni2: i32 = 16;
    pub const cl_sni3: i32 = 17;
    pub const cl_dest1: i32 = 18;
    pub const cl_dest2: i32 = 19;
    pub const cl_dest3: i32 = 20;
    pub const cl_weap1: i32 = 21;
    pub const cl_weap2: i32 = 22;
    pub const cl_weap3: i32 = 23;
    pub const cl_train1: i32 = 24;
    pub const cl_train2: i32 = 25;
    pub const cl_train3: i32 = 26;
    pub const cl_train4: i32 = 27;
    pub const cl_win: i32 = 28;
    pub const cl_tc: i32 = 29;
    pub const cl_squad: i32 = 30;
    pub const cl_repair: i32 = 31;
    pub const last: i32 = 32;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("cl_efd", 0), ("cl_dam", 1), ("cl_armor", 2), ("cl_lead1", 3), ("cl_lead2", 4), ("cl_lead3", 5), ("cl_bonus1", 6), ("cl_bonus2", 7), ("cl_bonus3", 8), ("cl_scout1", 9), ("cl_scout2", 10), ("cl_scout3", 11), ("cl_storm1", 12), ("cl_storm2", 13), ("cl_storm3", 14), ("cl_sni1", 15), ("cl_sni2", 16), ("cl_sni3", 17), ("cl_dest1", 18), ("cl_dest2", 19), ("cl_dest3", 20), ("cl_weap1", 21), ("cl_weap2", 22), ("cl_weap3", 23), ("cl_train1", 24), ("cl_train2", 25), ("cl_train3", 26), ("cl_train4", 27), ("cl_win", 28), ("cl_tc", 29), ("cl_squad", 30), ("cl_repair", 31), ("last", 32)];
}
/// `PlayerClass` (PlayerClass.cs)
pub mod player_class {
    pub const none: i32 = 0;
    pub const storm_trooper: i32 = 1;
    pub const scout: i32 = 2;
    pub const sniper: i32 = 3;
    pub const destroyer: i32 = 4;
    pub const gunsmith: i32 = 5;
    pub const careerist: i32 = 6;
    pub const last_class: i32 = 7;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("none", 0), ("storm_trooper", 1), ("scout", 2), ("sniper", 3), ("destroyer", 4), ("gunsmith", 5), ("careerist", 6), ("last_class", 7)];
}
/// `Weapons` (Weapons.cs)
pub mod weapons {
    pub const pm: i32 = 0;
    pub const aps: i32 = 1;
    pub const glock: i32 = 2;
    pub const kedr: i32 = 3;
    pub const mp5k: i32 = 4;
    pub const kac_pdw: i32 = 5;
    pub const IJ52: i32 = 6;
    pub const usp_match: i32 = 7;
    pub const p226: i32 = 8;
    pub const SR3M: i32 = 9;
    pub const Bizon2: i32 = 10;
    pub const SCARL: i32 = 11;
    pub const rpk74: i32 = 12;
    pub const tkpd1: i32 = 13;
    pub const RJ: i32 = 14;
    pub const mp5sd6: i32 = 15;
    pub const wilson: i32 = 16;
    pub const pernach: i32 = 17;
    pub const veresk: i32 = 18;
    pub const hk416c: i32 = 19;
    pub const tkpds: i32 = 20;
    pub const sv98: i32 = 21;
    pub const m14cqb: i32 = 22;
    pub const m14s: i32 = 23;
    pub const val: i32 = 24;
    pub const benelli: i32 = 25;
    pub const mr133: i32 = 26;
    pub const akms: i32 = 27;
    pub const beretta: i32 = 28;
    pub const python: i32 = 29;
    pub const scorpion: i32 = 30;
    pub const saiga: i32 = 31;
    pub const gsh18: i32 = 32;
    pub const rfb: i32 = 33;
    pub const vltor: i32 = 34;
    pub const ksg: i32 = 35;
    pub const pdr: i32 = 36;
    pub const dtsrs: i32 = 37;
    pub const akms_gold: i32 = 38;
    pub const ak105: i32 = 39;
    pub const dtsrs2: i32 = 40;
    pub const vss: i32 = 41;
    pub const usp: i32 = 42;
    pub const pmm: i32 = 43;
    pub const PKP: i32 = 44;
    pub const aek: i32 = 45;
    pub const berettaPre: i32 = 46;
    pub const M40A6: i32 = 47;
    pub const mp5spec: i32 = 48;
    pub const p90: i32 = 49;
    pub const DE: i32 = 50;
    pub const sphinx: i32 = 51;
    pub const p90_prem: i32 = 52;
    pub const g36c: i32 = 53;
    pub const _9a91: i32 = 54;
    pub const ak12: i32 = 55;
    pub const iar: i32 = 56;
    pub const mp7: i32 = 57;
    pub const sks: i32 = 58;
    pub const kriss: i32 = 59;
    pub const mosina: i32 = 60;
    pub const pph: i32 = 61;
    pub const tt: i32 = 62;
    pub const svu: i32 = 63;
    pub const t5000: i32 = 64;
    pub const spas: i32 = 65;
    pub const noveske: i32 = 66;
    pub const glock17: i32 = 67;
    pub const val_mod3: i32 = 68;
    pub const sw: i32 = 69;
    pub const scarh: i32 = 70;
    pub const auga3: i32 = 71;
    pub const rpd: i32 = 72;
    pub const vihlop: i32 = 73;
    pub const saigaFull: i32 = 74;
    pub const ak74: i32 = 75;
    pub const acr: i32 = 76;
    pub const hk417: i32 = 77;
    pub const fnp45t: i32 = 78;
    pub const x95: i32 = 79;
    pub const pecheneg: i32 = 80;
    pub const vityaz: i32 = 81;
    pub const grach: i32 = 82;
    pub const svd: i32 = 83;
    pub const ump: i32 = 84;
    pub const mdr: i32 = 85;
    pub const an94: i32 = 86;
    pub const awm: i32 = 87;
    pub const c1911: i32 = 88;
    pub const uzi: i32 = 89;
    pub const sa58: i32 = 90;
    pub const ij43c: i32 = 91;
    pub const thor: i32 = 92;
    pub const mpx: i32 = 93;
    pub const fseven: i32 = 94;
    pub const hk243: i32 = 95;
    pub const qbu: i32 = 96;
    pub const mdrc: i32 = 97;
    pub const aksu: i32 = 98;
    pub const isr: i32 = 99;
    pub const fabarm: i32 = 100;
    pub const lastWeapon: i32 = 101;
    pub const nonweapons: i32 = 111;
    pub const mortar: i32 = 122;
    /// `Weapons.self` (a Rust keyword)
    pub const self_: i32 = 123;
    pub const knife: i32 = 124;
    pub const headshot: i32 = 125;
    pub const grenade: i32 = 126;
    pub const none: i32 = 127;
    pub const all: i32 = 255;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("pm", 0), ("aps", 1), ("glock", 2), ("kedr", 3), ("mp5k", 4), ("kac_pdw", 5), ("IJ52", 6), ("usp_match", 7), ("p226", 8), ("SR3M", 9), ("Bizon2", 10), ("SCARL", 11), ("rpk74", 12), ("tkpd1", 13), ("RJ", 14), ("mp5sd6", 15), ("wilson", 16), ("pernach", 17), ("veresk", 18), ("hk416c", 19), ("tkpds", 20), ("sv98", 21), ("m14cqb", 22), ("m14s", 23), ("val", 24), ("benelli", 25), ("mr133", 26), ("akms", 27), ("beretta", 28), ("python", 29), ("scorpion", 30), ("saiga", 31), ("gsh18", 32), ("rfb", 33), ("vltor", 34), ("ksg", 35), ("pdr", 36), ("dtsrs", 37), ("akms_gold", 38), ("ak105", 39), ("dtsrs2", 40), ("vss", 41), ("usp", 42), ("pmm", 43), ("PKP", 44), ("aek", 45), ("berettaPre", 46), ("M40A6", 47), ("mp5spec", 48), ("p90", 49), ("DE", 50), ("sphinx", 51), ("p90_prem", 52), ("g36c", 53), ("_9a91", 54), ("ak12", 55), ("iar", 56), ("mp7", 57), ("sks", 58), ("kriss", 59), ("mosina", 60), ("pph", 61), ("tt", 62), ("svu", 63), ("t5000", 64), ("spas", 65), ("noveske", 66), ("glock17", 67), ("val_mod3", 68), ("sw", 69), ("scarh", 70), ("auga3", 71), ("rpd", 72), ("vihlop", 73), ("saigaFull", 74), ("ak74", 75), ("acr", 76), ("hk417", 77), ("fnp45t", 78), ("x95", 79), ("pecheneg", 80), ("vityaz", 81), ("grach", 82), ("svd", 83), ("ump", 84), ("mdr", 85), ("an94", 86), ("awm", 87), ("c1911", 88), ("uzi", 89), ("sa58", 90), ("ij43c", 91), ("thor", 92), ("mpx", 93), ("fseven", 94), ("hk243", 95), ("qbu", 96), ("mdrc", 97), ("aksu", 98), ("isr", 99), ("fabarm", 100), ("lastWeapon", 101), ("nonweapons", 111), ("mortar", 122), ("self", 123), ("knife", 124), ("headshot", 125), ("grenade", 126), ("none", 127), ("all", 255)];
}
/// `WeaponNature` (WeaponNature.cs)
pub mod weapon_nature {
    pub const any: i32 = 0;
    pub const none: i32 = 1;
    pub const knife: i32 = 2;
    pub const grenade: i32 = 4;
    pub const pistol: i32 = 8;
    pub const automatic_pistol: i32 = 16;
    pub const automatic: i32 = 32;
    pub const assault_rifle: i32 = 64;
    pub const sniper_rifle: i32 = 128;
    pub const shotgun: i32 = 256;
    pub const machinegun: i32 = 512;
    pub const mortar: i32 = 1024;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("any", 0), ("none", 1), ("knife", 2), ("grenade", 4), ("pistol", 8), ("automatic_pistol", 16), ("automatic", 32), ("assault_rifle", 64), ("sniper_rifle", 128), ("shotgun", 256), ("machinegun", 512), ("mortar", 1024)];
}
/// `WeaponUseType` (WeaponUseType.cs)
pub mod weapon_use_type {
    pub const none: i32 = -1;
    pub const Primary: i32 = 0;
    pub const Secondary: i32 = 1;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("none", -1), ("Primary", 0), ("Secondary", 1)];
}
/// `WeaponSpecific` (WeaponSpecific.cs)
pub mod weapon_specific {
    pub const any: i32 = 0;
    pub const storm_trooper: i32 = 1;
    pub const scout: i32 = 4;
    pub const sniper: i32 = 8;
    pub const destroyer: i32 = 16;
    pub const gunsmith: i32 = 32;
    pub const careerist: i32 = 64;
    pub const none: i32 = -2147483648;
    /// `Enum.Parse` by name (`value.ToString()`), or a decimal number
    pub fn parse(s: &str) -> Option<i32> { super::parse_enum(s, NAMES) }
    pub const NAMES: &[(&str, i32)] = &[("any", 0), ("storm_trooper", 1), ("scout", 4), ("sniper", 8), ("destroyer", 16), ("gunsmith", 32), ("careerist", 64), ("none", -2147483648)];
}

/// `Enum.Parse(typeof(T), s)`: a name (case-sensitive), or a (signed) number; surrounding white space is ignored
pub fn parse_enum(s: &str, names: &[(&str, i32)]) -> Option<i32> {
    let t = s.trim();
    if let Some((_, v)) = names.iter().find(|(n, _)| *n == t) { return Some(*v); }
    if t.starts_with(|c: char| c.is_ascii_digit() || c == '-' || c == '+') { return t.parse::<i64>().ok().map(|v| v as i32); }
    None
}
