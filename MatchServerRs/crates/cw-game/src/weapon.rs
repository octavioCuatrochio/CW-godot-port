//! `BaseWeapon` / `ServerWeapon` (BaseWeapon.cs, ServerWeapon.cs) and `Invoker` (Invoker.cs).
//!
//! The dedicated server never fills `ModsStorage` / `WeaponModsStorage` (`LoadProfile`'s `MasteringMainLoad` runs only when
//! `!Peer.Dedicated`, LoadProfile.cs:213), so `Utility.IsModableWeapon` is always false (Utility.cs:142-150) and
//! `ModsStorage.GetModById` returns null: the mastering branches (`ApplyModsEffect`, `GetMod`) never run here, and
//! `Utility.StringToMods` skips every id (the port's `mod == null` skip, Utility.cs:205).
//!
//! A `BaseWeapon` is a `server_weapon` pool item: the fields `OnPoolDespawn` (BaseWeapon.cs:828-1000) does not reset keep the
//! last user's values (`currentAccuracy`, `reloadTime`, `AbakanFirstShot`, ...), and the private fields have their field
//! initializers until the first despawn (`minRecoil` 0.13 / `maxRecoil` 1 vs 0.2 / 1.3 after it). See `crate::pool`.
use crate::enums::{cl_skills, player_class, skills, weapon_nature, weapon_specific, weapon_use_type, weapons};
use crate::player::ETimer;
use cw_wire::serializables::{InvokerState, InvokerStateKey, WeaponState};
use serde_json::Value;

/// `Peer.Info.Hardcore` with the hardcore `CVars` the weapon getters add (`g_hardcoreAccuracyIncrease` / `RecoilIncrease` /
/// `MobilityIncrease` / `DamageCoef`, after `CVars.Convert` of the globals)
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Hc { pub on: bool, pub accuracy: f32, pub recoil: f32, pub mobility: f32, pub damage: f32 }
impl Hc {
    pub const OFF: Hc = Hc { on: false, accuracy: G_HARDCORE_ACCURACY_INCREASE, recoil: G_HARDCORE_RECOIL_INCREASE, mobility: G_HARDCORE_MOBILITY_INCREASE, damage: G_HARDCORE_DAMAGE_COEF };
    pub fn new(on: bool, c: &crate::cvars::CVars) -> Self {
        Hc { on, accuracy: c.g_hardcore_accuracy_increase, recoil: c.g_hardcore_recoil_increase, mobility: c.g_hardcore_mobility_increase, damage: c.g_hardcore_damage_coef }
    }
}
/// `CVars.g_hardcoreDamageCoef` (CVars.cs:157)
pub const G_HARDCORE_DAMAGE_COEF: f32 = 1.5;
/// `CVars.g_hardcoreAccuracyIncrease` (CVars.cs:160)
pub const G_HARDCORE_ACCURACY_INCREASE: f32 = 0.0;
/// `CVars.g_hardcoreMobilityIncrease` (CVars.cs:163)
pub const G_HARDCORE_MOBILITY_INCREASE: f32 = 0.0;
/// `CVars.g_hardcoreRecoilIncrease` (CVars.cs:166)
pub const G_HARDCORE_RECOIL_INCREASE: f32 = 0.0;
/// `CVars.g_shotsToDamageWeapon` (CVars.cs:288)
pub const G_SHOTS_TO_DAMAGE_WEAPON: i32 = 20;
/// `CVars.g_DamageWeaponReducer` (CVars.cs:290): the initial value of the static `World.g_damage_weapon_reducer`
pub const G_DAMAGE_WEAPON_REDUCER: f32 = 1.0;

/// `FireType` (FireType.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum FireType { Fire, Reload, NoFire }

/// `First100Accuracy` (First100Accuracy.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum First100Accuracy { #[default] None, Ready, NeedReload }

/// `WeaponEquipedState` (WeaponEquipedState.cs)
pub mod equiped {
    pub const NONE: i32 = 0;
    pub const PRIMARY: i32 = 1;
    pub const SECONDARY: i32 = 2;
    pub const MARKER: i32 = 3;
    pub const VISOR: i32 = 4;
}

// ================================================================================================ Invoker
/// `Invoker` (Invoker.cs): named delayed calls on a `ClassArray<InvokerStateKey>(16)`. `Tick` belongs to the owner (it calls
/// the owner's methods by name): see [`Invoker::decrement`] and [`Invoker::next_due`].
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Invoker { pub state: InvokerState }

impl Invoker {
    /// `Invoke(name, time, cancel)`
    pub fn invoke(&mut self, name: &str, time: f32) { self.state.add_key(InvokerStateKey { name: name.to_string(), elapsed: time }); }
    /// `IsInvoking(name)`
    pub fn is_invoking(&self, name: &str) -> bool { self.state.keys.iter().any(|k| k.name == name) }
    /// `InvokeTime(name)`
    pub fn invoke_time(&self, name: &str) -> f32 { self.state.keys.iter().find(|k| k.name == name).map(|k| k.elapsed).unwrap_or(-1.0) }
    /// `CancelInvoke()`
    pub fn cancel_all(&mut self) { self.state.keys.clear(); }
    /// `CancelInvoke(name)`: every key with that name
    pub fn cancel(&mut self, name: &str) { self.state.keys.retain(|k| k.name != name); }
    /// `Clear()`
    pub fn clear(&mut self) { self.state.clear(); }
    /// The first loop of `Tick`: every key's `elapsed -= dt`
    pub fn decrement(&mut self, dt: f32) { for k in self.state.keys.iter_mut() { k.elapsed -= dt; } }
    /// The second loop of `Tick`: it scans from index 0, calls the first key with `elapsed < 0`, `RemoveAt(j)` (whatever is at `j`
    /// after the call: `ClassArray.RemoveAt` of a missing index removes nothing), then restarts at 0 (`j = -1`). Keys before `j`
    /// were not due and nothing the called methods add is due (`Invoke` times are >= 0), so "the first due key from 0" is the
    /// same walk.
    pub fn next_due(&self) -> Option<(usize, String)> {
        self.state.keys.iter().position(|k| k.elapsed < 0.0).map(|j| (j, self.state.keys[j].name.clone()))
    }
    /// `state.keys.RemoveAt(j)`
    pub fn remove_at(&mut self, j: usize) { if j < self.state.keys.len() { self.state.keys.remove(j); } }
}

// ================================================================================================ JSON
/// `Convert.ToInt32(object)` of a JsonFx value: an integer, a double (banker's rounding, overflow throws), a bool, a string
/// (`int.Parse`), null (0). `None` = the conversion throws (the caller logs and keeps the old value).
pub fn convert_to_int32(v: &Value) -> Option<i32> {
    match v {
        Value::Null => Some(0),
        Value::Bool(b) => Some(*b as i32),
        Value::Number(n) => {
            if let Some(i) = n.as_i64() { return i32::try_from(i).ok(); }
            let f = n.as_f64()?;
            let r = f.round_ties_even();
            if r >= i32::MIN as f64 && r <= i32::MAX as f64 { Some(r as i32) } else { None }
        }
        Value::String(s) => s.trim().parse::<i32>().ok(),
        _ => None,
    }
}
/// `Convert.ToSingle(object)`
pub fn convert_to_single(v: &Value) -> Option<f32> {
    match v {
        Value::Null => Some(0.0),
        Value::Bool(b) => Some(if *b { 1.0 } else { 0.0 }),
        Value::Number(n) => n.as_f64().map(|f| f as f32),
        Value::String(s) => s.trim().parse::<f32>().ok(),
        _ => None,
    }
}
/// `object.ToString()` of a JsonFx value, as `Enum.Parse` sees it
fn to_string_cs(v: &Value) -> Option<String> {
    match v {
        Value::Null => None,
        Value::String(s) => Some(s.clone()),
        Value::Bool(b) => Some(if *b { "True".into() } else { "False".into() }),
        Value::Number(n) => Some(n.to_string()),
        _ => Some(String::new()),
    }
}

/// `JSON.ReadWrite(dict, name, ref field, isWrite: false)` for the reader side: a missing key keeps the field, a failed conversion
/// is logged (`Console.exception("Object Name: " + name)`) and keeps the field.
pub(crate) struct Reader<'a> { pub d: &'a serde_json::Map<String, Value>, pub errors: Vec<String> }
impl<'a> Reader<'a> {
    pub fn int(&mut self, name: &str, f: &mut i32) {
        if let Some(v) = self.d.get(name) { match convert_to_int32(v) { Some(x) => *f = x, None => self.errors.push(format!("Object Name: {name}")) } }
    }
    pub fn float(&mut self, name: &str, f: &mut f32) {
        if let Some(v) = self.d.get(name) { match convert_to_single(v) { Some(x) => *f = x, None => self.errors.push(format!("Object Name: {name}")) } }
    }
    /// `obj = (bool)value`: only a boxed bool unboxes
    pub fn bool(&mut self, name: &str, f: &mut bool) {
        if let Some(v) = self.d.get(name) { match v.as_bool() { Some(x) => *f = x, None => self.errors.push(format!("Object Name: {name}")) } }
    }
    /// `ReadWriteEnum`: `Enum.Parse(typeof(T), value.ToString())`
    pub fn enum_(&mut self, name: &str, f: &mut i32, parse: fn(&str) -> Option<i32>) {
        if let Some(v) = self.d.get(name) {
            match to_string_cs(v).and_then(|s| parse(&s)) { Some(x) => *f = x, None => self.errors.push(format!("Object Name: {name}")) }
        }
    }
}

// ================================================================================================ BaseWeapon
/// What `BaseWeapon` reads from its player (`player.Ammo`, `player.Controller`, `player.playerInfo`, `Peer.HardcoreMode`)
#[derive(Clone, Copy, Debug, Default)]
pub struct WeaponCtx {
    /// `player.Ammo.IsAim` (`state.isAim || _isStartAim`)
    pub is_aim: bool,
    pub is_moving: bool,
    pub is_seat: bool,
    pub is_walk: bool,
    pub is_grounded: bool,
    pub hardcore: bool,
    /// `hardcore` with the hardcore `CVars`
    pub hc: Hc,
    /// `player.playerInfo.buffs`
    pub buffs: i32,
    /// `player.Ammo.ReloadSpeedMult` / `AccuracyMult`
    pub reload_speed_mult: f32,
    pub accuracy_mult: f32,
    /// `player.Ammo.CurrentWeapon.weaponNature` / `.isBolt`
    pub current_nature: i32,
    pub current_is_bolt: bool,
    /// wall-clock seconds (`eTimer`)
    pub now: f32,
    /// the static `CVars.g_DamageWeaponReducer` now (halved by the clan buff 0x10000000)
    pub damage_weapon_reducer: f32,
}

/// What `LoadTable` reads from its player for the skills (`player.playerInfo`)
#[derive(Clone, Debug, Default)]
pub struct SkillCtx {
    pub skills_infos: Vec<bool>,
    pub clan_skills_infos: Vec<bool>,
    pub clan_tag: String,
    pub player_class: i32,
    pub hardcore: bool,
    /// `Peer.Info != null` (always on a running server)
    pub has_info: bool,
}

impl SkillCtx {
    /// `PlayerInfo.skillUnlocked` (PlayerInfo.cs:336-351). The C# indexes `skillsInfos[(int)skill]` (an out-of-range index throws);
    /// the arrays are sized by `Globals.skills`, so every `Skills` value is in range in practice.
    pub fn skill_unlocked(&self, skill: i32) -> bool {
        if self.skills_infos.is_empty() { return false; }
        if self.hardcore {
            use skills::*;
            return self.has_info && [car_block, att3, marks, uniq_p, uniq_pp, spec_mp5, uniq_rifle, uniq_shot, uniq_mg, uniq_sni].contains(&skill);
        }
        self.skills_infos.get(skill as usize).copied().unwrap_or(false)
    }
    /// `PlayerInfo.clanSkillUnlocked` (PlayerInfo.cs:353-360)
    pub fn clan_skill_unlocked(&self, s: i32) -> bool {
        if self.hardcore || self.clan_skills_infos.is_empty() { return false; }
        self.clan_skills_infos.get(s as usize).copied().unwrap_or(false)
    }
}

#[derive(Clone, Debug)]
pub struct BaseWeapon {
    pub lod: bool,
    pub type_: i32,
    pub weapon_nature: i32,
    pub auto: bool,
    pub weapon_use_type: i32,
    pub pompovik: bool,
    pub durability: i32,
    pub distance_reducer_e1: f32,
    pub distance_reducer_e2: f32,
    pub is_premium: bool,
    pub is_donate: bool,
    pub is_social: bool,
    pub weapon_specific: i32,
    pub state: WeaponState,
    pub g: Invoker,
    pub burst: bool,
    pub duplet: bool,
    pub can_duplet: bool,
    pub is_bolt: bool,
    pub is_belt: bool,
    pub double_magazine: bool,
    pub first_reload: bool,
    pub use_shotgun_reload: bool,
    stab: bool,
    pub stab_now: ETimer,
    pub caseshot: i32,
    pub hear_radius: f32,
    pub skill_req: i32,
    pub unlock_by_skill: bool,
    pub mag_size: i32,
    pub bag_size: i32,
    repair_coef: f32,
    pub accuracy_hit_fade: f32,
    accuracy_fade: ETimer,
    accuracy_fader: f32,
    first100_accuracy: bool,
    first100_accuracy_now: First100Accuracy,
    recoil_seat_mult: f32,
    aim_recoil_mult: f32,
    seat_accuracy_mult: f32,
    walk_accuracy_mult: f32,
    pub world_aim_fov: f32,
    tdp: f32, typ: f32, tda: f32, tya: f32,
    out_idle_mult: f32, idle_out_mult: f32, idle_aim_mult: f32, aim_idle_mult: f32,
    aimp: f32, aima: f32,
    has_optic: bool, has_ltp: bool, has_kolimator: bool, has_grip: bool, has_ss: bool, has_compensator: bool, has_slug: bool, has_flashlight: bool,
    mod_has_optic: bool, mod_has_ltp: bool, mod_has_kolimator: bool, mod_has_grip: bool, mod_has_ss: bool, mod_has_compensator: bool, mod_has_slug: bool, mod_has_flashlight: bool,
    is_modable: bool,
    pub abakan_first_shot: bool,
    min_recoil: f32,
    max_recoil: f32,
    current_accuracy: f32,
    temp_damage_reduce_distance_min: f32,
    temp_damage_reduce_distance_max: f32,
    pub damage_reduce_distance_min: f32,
    pub damage_reduce_distance_max: f32,
    pub damage_reduce_distance_min_skill_bonus: f32,
    pub damage_reduce_distance_max_skill_bonus: f32,
    pub damage_reduce_distance_min_mod_bonus: f32,
    pub damage_reduce_distance_max_mod_bonus: f32,
    base_accuracy_proc: f32, base_recoil_proc: f32, base_damage_proc: f32, base_firerate_proc: f32, base_mobility_proc: f32, base_reload_speed_proc: f32, base_pierce_proc: f32,
    mod_accuracy_proc_bonus: f32, mod_recoil_proc_bonus: f32, mod_damage_proc_bonus: f32, mod_firerate_proc_bonus: f32, mod_mobility_proc_bonus: f32, mod_reload_speed_proc_bonus: f32, mod_pierce_proc_bonus: f32,
    skill_accuracy_proc_bonus: f32, skill_recoil_proc_bonus: f32, skill_damage_proc_bonus: f32, skill_firerate_proc_bonus: f32, skill_mobility_proc_bonus: f32, skill_reload_speed_proc_bonus: f32, skill_pierce_proc_bonus: f32,
    scatter: f32,
    pub enable_belt_time: f32,
    reload_time: f32,
    /// `ShotGroupingProc` (auto-property, only set by `ApplyModsEffect`)
    pub shot_grouping_proc: f32,
}

impl Default for BaseWeapon { fn default() -> Self { Self::new() } }

impl BaseWeapon {
    /// A pool item as the scene holds it: the field initializers (BaseWeapon.cs:1-260) plus the `server_weapon` items' serialized
    /// values (`durability` 1, the rest equal to the initializers).
    pub fn new() -> Self {
        Self {
            lod: false, type_: weapons::none, weapon_nature: weapon_nature::none, auto: false, weapon_use_type: weapon_use_type::none, pompovik: false,
            durability: 1, distance_reducer_e1: 1.0, distance_reducer_e2: 1.0, is_premium: false, is_donate: false, is_social: false,
            weapon_specific: weapon_specific::none, state: WeaponState::default(), g: Invoker::default(), burst: false, duplet: false,
            can_duplet: false, is_bolt: false, is_belt: false, double_magazine: false, first_reload: true, use_shotgun_reload: false, stab: false,
            stab_now: ETimer::default(), caseshot: 1, hear_radius: -1.0, skill_req: -1, unlock_by_skill: false, mag_size: 0, bag_size: 0,
            repair_coef: 1.0, accuracy_hit_fade: 1.0, accuracy_fade: ETimer::default(), accuracy_fader: 1.0, first100_accuracy: false,
            first100_accuracy_now: First100Accuracy::None, recoil_seat_mult: 1.0, aim_recoil_mult: 1.0, seat_accuracy_mult: 1.0,
            walk_accuracy_mult: 1.0, world_aim_fov: 5.0, tdp: 0.3, typ: 0.4, tda: 0.4, tya: 0.4, out_idle_mult: 1.0, idle_out_mult: 1.0,
            idle_aim_mult: 1.0, aim_idle_mult: 1.0, aimp: 0.2, aima: 0.2,
            has_optic: false, has_ltp: false, has_kolimator: false, has_grip: false, has_ss: false, has_compensator: false, has_slug: false, has_flashlight: false,
            mod_has_optic: false, mod_has_ltp: false, mod_has_kolimator: false, mod_has_grip: false, mod_has_ss: false, mod_has_compensator: false, mod_has_slug: false, mod_has_flashlight: false,
            is_modable: false, abakan_first_shot: true, min_recoil: 0.13, max_recoil: 1.0, current_accuracy: 0.0,
            temp_damage_reduce_distance_min: 0.0, temp_damage_reduce_distance_max: 0.0,
            damage_reduce_distance_min: 1000.0, damage_reduce_distance_max: 10000.0,
            damage_reduce_distance_min_skill_bonus: 0.0, damage_reduce_distance_max_skill_bonus: 0.0,
            damage_reduce_distance_min_mod_bonus: 0.0, damage_reduce_distance_max_mod_bonus: 0.0,
            base_accuracy_proc: 0.0, base_recoil_proc: 0.0, base_damage_proc: 0.0, base_firerate_proc: 0.0, base_mobility_proc: 0.0, base_reload_speed_proc: 0.0, base_pierce_proc: 75.0,
            mod_accuracy_proc_bonus: 0.0, mod_recoil_proc_bonus: 0.0, mod_damage_proc_bonus: 0.0, mod_firerate_proc_bonus: 0.0, mod_mobility_proc_bonus: 0.0, mod_reload_speed_proc_bonus: 0.0, mod_pierce_proc_bonus: 0.0,
            skill_accuracy_proc_bonus: 0.0, skill_recoil_proc_bonus: 0.0, skill_damage_proc_bonus: 0.0, skill_firerate_proc_bonus: 0.0, skill_mobility_proc_bonus: 0.0, skill_reload_speed_proc_bonus: 0.0, skill_pierce_proc_bonus: 0.0,
            scatter: 50.0, enable_belt_time: 0.0, reload_time: 0.0, shot_grouping_proc: 0.0,
        }
    }

    /// `OnPoolDespawn` (BaseWeapon.cs:828-1000): the fields it resets (the others keep the last user's values)
    pub fn on_pool_despawn(&mut self) {
        self.first_reload = true;
        self.lod = false;
        self.type_ = weapons::none;
        self.weapon_nature = weapon_nature::none;
        self.auto = false;
        self.weapon_use_type = weapon_use_type::none;
        self.pompovik = false;
        self.durability = 1;
        self.distance_reducer_e1 = 1.0;
        self.distance_reducer_e2 = 1.0;
        self.is_premium = false;
        self.is_donate = false;
        self.is_social = false;
        self.weapon_specific = weapon_specific::none;
        self.state = WeaponState::default();
        self.g = Invoker::default();
        self.burst = false;
        self.duplet = false;
        self.can_duplet = false;
        self.is_bolt = false;
        self.stab = false;
        self.stab_now = ETimer::default();
        self.caseshot = 1;
        self.hear_radius = -1.0;
        self.skill_req = -1;
        self.unlock_by_skill = false;
        self.mag_size = 0;
        self.bag_size = 0;
        self.repair_coef = 1.0;
        self.accuracy_hit_fade = 1.0;
        self.accuracy_fade = ETimer::default();
        self.accuracy_fader = 1.0;
        self.first100_accuracy = false;
        self.first100_accuracy_now = First100Accuracy::None;
        self.recoil_seat_mult = 1.0;
        self.aim_recoil_mult = 1.0;
        self.seat_accuracy_mult = 1.0;
        self.walk_accuracy_mult = 1.0;
        self.world_aim_fov = 5.0;
        self.tdp = 0.3; self.typ = 0.4; self.tda = 0.4; self.tya = 0.4;
        self.out_idle_mult = 1.0; self.idle_out_mult = 1.0; self.idle_aim_mult = 1.0; self.aim_idle_mult = 1.0;
        self.aimp = 0.2; self.aima = 0.2;
        self.has_optic = false; self.has_ltp = false; self.has_kolimator = false; self.has_grip = false;
        self.has_ss = false; self.has_compensator = false; self.has_slug = false; self.has_flashlight = false;
        self.mod_has_optic = false; self.mod_has_ltp = false; self.mod_has_kolimator = false; self.mod_has_grip = false;
        self.mod_has_ss = false; self.mod_has_compensator = false; self.mod_has_slug = false; self.mod_has_flashlight = false;
        self.min_recoil = 0.2;
        self.max_recoil = 1.3;
        self.base_accuracy_proc = 0.0; self.base_recoil_proc = 0.0; self.base_damage_proc = 0.0; self.base_firerate_proc = 0.0;
        self.base_mobility_proc = 0.0; self.base_reload_speed_proc = 0.0; self.base_pierce_proc = 75.0;
        self.damage_reduce_distance_min = 1000.0;
        self.damage_reduce_distance_max = 10000.0;
        self.mod_accuracy_proc_bonus = 0.0; self.mod_recoil_proc_bonus = 0.0; self.mod_damage_proc_bonus = 0.0; self.mod_firerate_proc_bonus = 0.0;
        self.mod_mobility_proc_bonus = 0.0; self.mod_reload_speed_proc_bonus = 0.0; self.mod_pierce_proc_bonus = 0.0;
        self.skill_accuracy_proc_bonus = 0.0; self.skill_recoil_proc_bonus = 0.0; self.skill_damage_proc_bonus = 0.0; self.skill_firerate_proc_bonus = 0.0;
        self.skill_mobility_proc_bonus = 0.0; self.skill_reload_speed_proc_bonus = 0.0; self.skill_pierce_proc_bonus = 0.0;
        self.damage_reduce_distance_min_skill_bonus = 0.0;
        self.damage_reduce_distance_max_skill_bonus = 0.0;
        self.use_shotgun_reload = false;
        self.scatter = 50.0;
    }

    // ------------------------------------------------------------------------------------------ properties
    pub fn is_abakan(&self) -> bool { self.type_ == weapons::an94 }
    fn max_accuracy(&self) -> f32 { if self.weapon_nature == weapon_nature::shotgun && !self.slug() { 2.0 } else { 3.5 } }
    fn min_accuracy(&self) -> f32 { 0.04 }
    pub fn is_mod(&self) -> bool { self.state.is_mod }
    pub fn empty(&self) -> bool { self.state.clips == 0 && self.state.bag_size == 0 }
    pub fn is_undestructable(&self) -> bool { self.is_premium || self.is_social || self.is_donate || self.type_ == weapons::pm || self.state.repair_info == -77.0 }
    pub fn damaged(&self) -> bool { if self.is_undestructable() { return false; } self.state.repair_info >= self.durability as f32 }
    pub fn always_group(&self) -> bool { self.g.is_invoking("PostFire") || self.g.is_invoking("PostReload") }
    fn tds(&self) -> f32 { if self.weapon_use_type == weapon_use_type::Secondary { self.tdp + self.tdp * (1.0 - self.base_mobility_proc / 100.0) } else { self.tda + self.tda * (1.0 - self.base_mobility_proc / 100.0) } }
    fn tys(&self) -> f32 { if self.weapon_use_type == weapon_use_type::Secondary { self.typ + self.typ * (1.0 - self.base_mobility_proc / 100.0) } else { self.tya + self.tya * (1.0 - self.base_mobility_proc / 100.0) } }
    fn aims(&self) -> f32 { if self.weapon_use_type == weapon_use_type::Secondary { self.aimp + self.aimp * (1.0 - self.base_mobility_proc / 100.0) } else { self.aima + self.aima * (1.0 - self.base_mobility_proc / 100.0) } }
    pub fn out_idle(&self) -> f32 { self.tds() * self.out_idle_mult }
    pub fn idle_out(&self) -> f32 { self.tys() * self.idle_out_mult }
    pub fn idle_aim_time(&self) -> f32 { self.aims() * self.idle_aim_mult }
    pub fn aim_idle_time(&self) -> f32 { self.aims() * self.aim_idle_mult }
    /// `Optic` / `Hybrid` (the non-modable branch)
    pub fn optic(&self) -> bool { if !self.is_mod() { self.has_optic } else { self.mod_has_optic } }
    pub fn ltp(&self) -> bool { if !self.is_mod() { self.has_ltp } else { self.mod_has_ltp } }
    pub fn kolimator(&self) -> bool { if !self.is_mod() { self.has_kolimator } else { self.mod_has_kolimator } }
    pub fn ss(&self) -> bool { if !self.is_mod() { self.has_ss } else { self.mod_has_ss } }
    /// `FlashHider`: the non-modable branch returns the silencer flag
    pub fn flash_hider(&self) -> bool { self.ss() }
    pub fn slug(&self) -> bool { if !self.is_mod() { self.has_slug } else { self.mod_has_slug } }
    pub fn grip(&self) -> bool { if !self.is_mod() { self.has_grip } else { self.mod_has_grip } }
    pub fn compensator(&self) -> bool { if !self.is_mod() { self.has_compensator } else { self.mod_has_compensator } }
    pub fn is_primary(&self) -> bool { self.weapon_use_type == weapon_use_type::Primary }
    pub fn is_secondary(&self) -> bool { self.weapon_use_type == weapon_use_type::Secondary }
    pub fn is_modable(&self) -> bool { self.is_modable }
    /// `HearRadius`
    pub fn hear_radius_prop(&self) -> f32 { if !self.is_mod() || !self.mod_has_ss { self.hear_radius } else { self.hear_radius / 3.0 } }

    pub fn fire_delay(&self, hc: bool) -> f32 { ((60.0 / self.firerate(hc) * 1000.0) as i32) as f32 / 1000.0 }
    /// `SpeedReducer` (`speedReducer`)
    pub fn speed_reducer(&self, hc: Hc) -> f32 { (100.0 - self.mobility(hc)) * 1.2 / 100.0 }
    pub fn damage_reduce_distance_min_p(&self) -> f32 { self.damage_reduce_distance_min + self.damage_reduce_distance_min_skill_bonus + self.damage_reduce_distance_min_mod_bonus }
    pub fn damage_reduce_distance_max_p(&self) -> f32 { self.damage_reduce_distance_max + self.damage_reduce_distance_max_skill_bonus + self.damage_reduce_distance_max_mod_bonus }
    pub fn accuracy_proc(&self, hc: Hc) -> f32 {
        let mut num = 1.0 - self.state.repair_info / self.durability as f32;
        if self.is_undestructable() { num = 1.0; }
        let v = (self.base_accuracy_proc + self.mod_accuracy_proc_bonus + self.skill_accuracy_proc_bonus + if !hc.on { 0.0 } else { hc.accuracy }).min(100.0) * num;
        20.0f32.max(v)
    }
    pub fn recoil_proc(&self, hc: Hc) -> f32 { (self.base_recoil_proc + self.mod_recoil_proc_bonus + self.skill_recoil_proc_bonus + if !hc.on { 0.0 } else { hc.recoil }).max(1.0) }
    pub fn damage_proc(&self) -> f32 { (self.base_damage_proc + self.mod_damage_proc_bonus + self.skill_damage_proc_bonus).max(1.0) }
    pub fn firerate_proc(&self) -> f32 { (self.base_firerate_proc + self.mod_firerate_proc_bonus + self.skill_firerate_proc_bonus).max(1.0) }
    pub fn mobility_proc(&self, hc: Hc) -> f32 { (self.base_mobility_proc + self.mod_mobility_proc_bonus + self.skill_mobility_proc_bonus + if !hc.on { 0.0 } else { hc.mobility }).max(1.0) }
    pub fn reload_speed_proc(&self) -> f32 { (self.base_reload_speed_proc + self.mod_reload_speed_proc_bonus + self.skill_reload_speed_proc_bonus).max(1.0) }
    pub fn pierce_proc(&self) -> f32 { (self.base_pierce_proc + self.mod_pierce_proc_bonus + self.skill_pierce_proc_bonus).max(1.0).min(100.0) }
    pub fn accuracy(&self, hc: Hc) -> f32 { self.max_accuracy() + (self.min_accuracy() - self.max_accuracy()) * self.accuracy_proc(hc) / 100.0 }
    pub fn recoil(&self, buffs: i32, hc: Hc) -> f32 { if buffs & 1048576 != 0 && self.is_primary() { (self.recoil_proc(hc) + 50.0) / 100.0 } else { self.recoil_proc(hc) / 100.0 } }
    pub fn damage(&self, hc: Hc) -> f32 { if hc.on { self.damage_proc() * hc.damage } else { self.damage_proc() } }
    pub fn firerate(&self, _hc: bool) -> f32 { 40.0 + 1160.0 * self.firerate_proc() / 100.0 }
    pub fn mobility(&self, hc: Hc) -> f32 { 60.0 + -60.0 * self.mobility_proc(hc) / 100.0 }
    /// `reloadSpeed` (`ReloadTime`)
    pub fn reload_speed(&self, reload_speed_mult: f32) -> f32 {
        if self.reload_time > 0.0 {
            if self.double_magazine {
                return if !self.first_reload { (8.0 + -7.0 * self.reload_speed_proc() / 100.0) * reload_speed_mult } else { self.reload_time };
            }
            return (self.reload_time + (1.0 - self.reload_time) * self.reload_speed_proc() / 100.0) * reload_speed_mult;
        }
        (8.0 + -7.0 * self.reload_speed_proc() / 100.0) * reload_speed_mult
    }
    pub fn pierce_reducer(&self) -> f32 { (1.0 - self.pierce_proc() / 100.0).max(0.01) }

    /// `CurrentAccuracy` (BaseWeapon.cs:584-640)
    pub fn current_accuracy(&self, c: &WeaponCtx) -> f32 {
        let mut num = 1.0f32;
        if c.is_moving { num *= self.max_accuracy(); }
        if c.is_aim { num *= 0.5; }
        if c.hardcore && !c.is_aim { num += 2.0; }
        if !c.hardcore && !c.is_aim && c.current_nature == weapon_nature::sniper_rifle { num += 3.0; }
        if c.is_seat { num *= 0.65f32.min(self.seat_accuracy_mult); }
        else if c.is_walk { num *= 0.75f32.min(self.walk_accuracy_mult); }
        if !c.is_grounded && !c.current_is_bolt { num *= 5.0; }
        if self.weapon_nature == weapon_nature::shotgun && !self.slug() { num *= self.scatter; }
        if self.first100_accuracy && self.first100_accuracy_now != First100Accuracy::NeedReload && self.weapon_nature != weapon_nature::shotgun { return 0.0; }
        if c.current_is_bolt && c.is_aim && c.is_moving {
            return ((self.accuracy(c.hc) + self.current_accuracy) * num).min(self.max_accuracy()) * self.accuracy_hit_fade;
        }
        if c.is_moving { return num.min(self.max_accuracy()) * self.accuracy_hit_fade; }
        ((self.accuracy(c.hc) + self.current_accuracy) * num).min(self.max_accuracy()) * self.accuracy_hit_fade
    }

    /// `recoilAdder(IsAim, IsSeat, IsWalk)`
    fn recoil_adder(&self, c: &WeaponCtx) -> f32 {
        let mut num = 1.0f32;
        if c.is_aim { num = num / 2.0 * self.aim_recoil_mult; }
        if c.is_seat { num = num / 1.5 * self.recoil_seat_mult; } else if c.is_walk { num /= 1.5; }
        self.min_recoil + self.recoil(c.buffs, c.hc) * (self.max_recoil - self.min_recoil) * num
    }

    /// `getDistanceReducer(distance)`
    pub fn get_distance_reducer(&self, distance: f32) -> f32 {
        let (mn, mx) = (self.damage_reduce_distance_min_p(), self.damage_reduce_distance_max_p());
        if distance <= mn { return self.distance_reducer_e1; }
        if distance >= mx { return self.distance_reducer_e2; }
        if mn != mx { return self.distance_reducer_e1 + (distance - mn) * (self.distance_reducer_e2 - self.distance_reducer_e1) / (mx - mn); }
        1.0
    }

    // ------------------------------------------------------------------------------------------ LoadTable
    /// `Init(player, index)`: `LoadTable(Globals.I.weapons[index])` in a try block (`"BaseWeapon error, index=" + index` and the
    /// exception are printed). Returns the lines the C# prints.
    pub fn init(&mut self, table: &[Value], index: i32, sk: &SkillCtx) -> Vec<String> {
        let mut out = Vec::new();
        let dict = if index >= 0 { table.get(index as usize) } else { None };
        let r = match dict {
            None => Err(format!("System.IndexOutOfRangeException: Index was outside the bounds of the array.")),
            Some(Value::Object(d)) => self.load_table(d, sk, &mut out),
            // a null entry: `dict` is null and the first `TryGetValue` throws
            Some(_) => Err("System.NullReferenceException: Object reference not set to an instance of an object.".into()),
        };
        if let Err(e) = r {
            out.push(format!("BaseWeapon error, index={index}"));
            out.push(e);
        }
        out
    }

    /// `LoadTable(dict)` with `player != null` (BaseWeapon.cs:1026-1203); `out` collects the per-field conversion exceptions.
    /// `Err` is an exception that leaves `LoadTable` (the missing `Wtask` key).
    fn load_table(&mut self, d: &serde_json::Map<String, Value>, sk: &SkillCtx, out: &mut Vec<String>) -> Result<(), String> {
        let mut r = Reader { d, errors: Vec::new() };
        r.enum_("type", &mut self.type_, weapons::parse);
        // InterfaceName, ModInterfaceName: strings the server does not read
        r.enum_("weaponUseType", &mut self.weapon_use_type, weapon_use_type::parse);
        r.enum_("weaponNature", &mut self.weapon_nature, weapon_nature::parse);
        // Name, ShortName, Info, price, IndestructiblePrice, UnitRepairCost, GridPosition, isVisible: not read by the server
        r.bool("isBolt", &mut self.is_bolt);
        r.bool("isBelt", &mut self.is_belt);
        r.bool("DoubleMagazine", &mut self.double_magazine);
        r.bool("UseShotGunReload", &mut self.use_shotgun_reload);
        r.bool("canDuplet", &mut self.can_duplet);
        r.int("durability", &mut self.durability);
        r.bool("isPremium", &mut self.is_premium);
        r.bool("isDonate", &mut self.is_donate);
        // `CVars.realm != "kg"` (the server's realm is the default "standalone")
        r.bool("isSocial", &mut self.is_social);
        // `wtask.Read((Dictionary<string, object>)dict["Wtask"])`: a missing key throws out of LoadTable
        match d.get("Wtask") {
            Some(Value::Object(_)) => {}
            Some(Value::Null) => { out.append(&mut r.errors); return Err("System.NullReferenceException: Object reference not set to an instance of an object.".into()); }
            Some(_) => { out.append(&mut r.errors); return Err("System.InvalidCastException: Specified cast is not valid.".into()); }
            None => { out.append(&mut r.errors); return Err("System.Collections.Generic.KeyNotFoundException: The given key 'Wtask' was not present in the dictionary.".into()); }
        }
        r.enum_("weaponType", &mut self.weapon_specific, weapon_specific::parse);
        r.int("shotgunBullets", &mut self.caseshot);
        r.bool("pompovik", &mut self.pompovik);
        r.bool("autoMode", &mut self.auto);
        r.bool("hasOptic", &mut self.has_optic);
        r.bool("hasLTP", &mut self.has_ltp);
        r.bool("hasKolimator", &mut self.has_kolimator);
        r.bool("hasGrip", &mut self.has_grip);
        r.bool("hasSS", &mut self.has_ss);
        r.bool("hasCompensator", &mut self.has_compensator);
        r.bool("hasSlug", &mut self.has_slug);
        r.bool("hasFlashlight", &mut self.has_flashlight);
        r.bool("modHasOptic", &mut self.mod_has_optic);
        r.bool("modHasLTP", &mut self.mod_has_ltp);
        r.bool("modHasKolimator", &mut self.mod_has_kolimator);
        r.bool("modHasGrip", &mut self.mod_has_grip);
        r.bool("modHasSS", &mut self.mod_has_ss);
        r.bool("modHasCompensator", &mut self.mod_has_compensator);
        r.bool("modHasSlug", &mut self.mod_has_slug);
        r.bool("modHasFlashlight", &mut self.mod_has_flashlight);
        r.float("scatter", &mut self.scatter);
        r.float("accuracyProc", &mut self.base_accuracy_proc);
        r.float("recoilProc", &mut self.base_recoil_proc);
        r.float("damageProc", &mut self.base_damage_proc);
        r.float("firerateProc", &mut self.base_firerate_proc);
        r.int("magSize", &mut self.mag_size);
        r.float("mobilityProc", &mut self.base_mobility_proc);
        r.float("reloadSpeedProc", &mut self.base_reload_speed_proc);
        r.int("bagSize", &mut self.bag_size);
        r.float("accuracyFader", &mut self.accuracy_fader);
        r.float("pierceProc", &mut self.base_pierce_proc);
        r.float("IdleAimMult", &mut self.idle_aim_mult);
        r.float("AimIdleMult", &mut self.aim_idle_mult);
        r.float("OutIdleMult", &mut self.out_idle_mult);
        r.float("IdleOutMult", &mut self.idle_out_mult);
        r.float("hearRadius", &mut self.hear_radius);
        // focalDistance, aimFov: client only
        r.float("worldAimFov", &mut self.world_aim_fov);
        // sensMult: client only
        r.float("damageReduceDistanceMin", &mut self.damage_reduce_distance_min);
        r.float("damageReduceDistanceMax", &mut self.damage_reduce_distance_max);
        r.float("distanceReducerE2", &mut self.distance_reducer_e2);
        // hideAmmoCount: client only
        r.float("enableBeltTime", &mut self.enable_belt_time);
        r.float("reloadTime", &mut self.reload_time);
        r.bool("isModdable", &mut self.is_modable);
        if d.contains_key("skillReq") {
            r.int("skillReq", &mut self.skill_req);
            self.skill_req -= 1;
        }
        out.append(&mut r.errors);
        self.temp_damage_reduce_distance_min = self.damage_reduce_distance_min;
        self.temp_damage_reduce_distance_max = self.damage_reduce_distance_max;
        self.skill_accuracy_proc_bonus = 0.0;
        self.skill_recoil_proc_bonus = 0.0;
        self.skill_damage_proc_bonus = 0.0;
        self.skill_firerate_proc_bonus = 0.0;
        self.skill_mobility_proc_bonus = 0.0;
        self.skill_reload_speed_proc_bonus = 0.0;
        self.skill_pierce_proc_bonus = 0.0;
        self.damage_reduce_distance_min_skill_bonus = 0.0;
        self.damage_reduce_distance_max_skill_bonus = 0.0;
        self.repair_coef = 1.0;
        self.recoil_seat_mult = 1.0;
        self.aim_recoil_mult = 1.0;
        self.seat_accuracy_mult = 1.0;
        self.walk_accuracy_mult = 1.0;
        self.aima = 0.2;
        self.out_idle_mult = 1.0;
        self.applay_wtask_mods_effect();
        // player != null: `Utility.IsModableWeapon(type)` is false on the server (no ApplyModsEffect)
        for i in 0..sk.skills_infos.len() {
            if sk.skill_unlocked(i as i32) { self.parse_skill(i as i32); }
        }
        if !sk.clan_tag.is_empty() {
            for m in 0..sk.clan_skills_infos.len() {
                if sk.clan_skill_unlocked(m as i32) { self.parse_clan_skill(m as i32, sk.player_class); }
            }
        }
        // SetUiModsEffects: UI only
        Ok(())
    }

    /// `ApplayWtaskModsEffect` (BaseWeapon.cs:1540-1580), the non-modable weapon branch
    fn applay_wtask_mods_effect(&mut self) {
        self.mod_accuracy_proc_bonus = 0.0;
        self.mod_recoil_proc_bonus = 0.0;
        self.mod_damage_proc_bonus = 0.0;
        self.mod_pierce_proc_bonus = 0.0;
        self.mod_mobility_proc_bonus = 0.0;
        if self.is_mod() {
            if self.mod_has_optic { self.mod_accuracy_proc_bonus += 7.0; self.mod_mobility_proc_bonus += -6.0; self.mod_recoil_proc_bonus += -4.0; }
            if self.mod_has_ltp { self.mod_accuracy_proc_bonus += 4.0; self.mod_mobility_proc_bonus += -2.0; self.mod_recoil_proc_bonus += -3.0; }
            if self.mod_has_kolimator { self.mod_accuracy_proc_bonus += 5.0; self.mod_mobility_proc_bonus += -4.0; self.mod_recoil_proc_bonus += -3.0; }
            if self.mod_has_ss && !self.has_ss {
                self.mod_damage_proc_bonus += 0.0 - self.base_damage_proc * 0.15;
                self.mod_mobility_proc_bonus += -3.0;
                self.mod_recoil_proc_bonus += -2.0;
            }
        }
    }

    /// `ParseSkill(skill)` (BaseWeapon.cs:1204-1443)
    fn parse_skill(&mut self, skill: i32) {
        use skills::*;
        let (p, s) = (self.is_primary(), self.is_secondary());
        let mods_any = self.optic() || self.ltp() || self.kolimator() || self.ss() || self.optic() || self.flash_hider();
        if self.skill_req != -1 && self.skill_req == skill { self.unlock_by_skill = true; }
        if skill == rec2 && p { self.skill_recoil_proc_bonus -= 3.0; }
        if skill == rel_mg1 {
            if p { self.repair_coef *= 0.7; }
            if s { self.repair_coef *= 0.7; }
        }
        if skill == rel_heavy && p && self.base_mobility_proc + self.mod_mobility_proc_bonus < 46.0 { self.skill_reload_speed_proc_bonus += 8.0; }
        if skill == ammo && p {
            if self.weapon_nature == weapon_nature::shotgun { self.bag_size += 30; } else { self.bag_size += self.mag_size * 2; }
            self.state.bag_size = self.bag_size;
        }
        if skill == sit_rec && p { self.recoil_seat_mult *= 0.6; }
        if skill == rec3 && p { self.skill_recoil_proc_bonus -= 8.0; }
        // `MobilityProc` here: `Peer.HardcoreMode` adds g_hardcoreMobilityIncrease (0); the skills are not parsed in hardcore
        if skill == operator_mg && p && self.mobility_proc(Hc::OFF) < 46.0 { self.skill_mobility_proc_bonus += 8.0; }
        if skill == stab && p { self.stab = true; }
        if skill == accr1 && p { self.skill_accuracy_proc_bonus += 3.0; }
        if skill == aim_rec && p { self.aim_recoil_mult = 0.8; }
        if skill == sit_accr && p { self.seat_accuracy_mult = 2.0 / 3.0; }
        if skill == walk_accr && p { self.walk_accuracy_mult = 2.0 / 3.0; }
        if skill == accr2 && p { self.skill_accuracy_proc_bonus += 5.0; }
        if skill == conc && p { self.skill_accuracy_proc_bonus += 3.0; }
        if skill == operator_sni && p { self.aima *= 0.6; }
        if skill == pro_sn && p { self.first100_accuracy = true; }
        if skill == accr3 && p { self.skill_accuracy_proc_bonus += 9.0; }
        if skill == colim_zoom && self.kolimator() { self.world_aim_fov += 5.0; }
        if skill == mob_mods && mods_any { self.skill_mobility_proc_bonus += 1.0; }
        if skill == colim_accr && self.kolimator() { self.skill_accuracy_proc_bonus += 3.0; }
        if skill == rec_mods && mods_any { self.skill_recoil_proc_bonus -= 2.0; }
        if skill == optics_accr && self.optic() { self.skill_accuracy_proc_bonus += 3.0; }
        if skill == mob_sil && self.ss() { self.skill_mobility_proc_bonus += 2.0; }
        if skill == accr_sil && self.ss() { self.skill_accuracy_proc_bonus += 3.0; }
        if skill == nodam_sil {
            // `Utility.IsModableWeapon((int)type) && SS` is false on the server
            if self.mod_has_ss && self.is_mod() && !self.has_ss { self.skill_damage_proc_bonus += self.base_damage_proc * 0.15; }
        }
        if skill == apammo && p { self.skill_pierce_proc_bonus += 20.0; }
        if skill == accr_p && s { self.skill_accuracy_proc_bonus += 5.0; }
        if skill == mob1 && p { self.skill_mobility_proc_bonus += 3.0; }
        if skill == rec_p && s { self.skill_recoil_proc_bonus -= 10.0; }
        if skill == rel1 && p { self.skill_reload_speed_proc_bonus += 5.0; }
        if skill == ammo_p && s { self.bag_size += self.mag_size * 2; self.state.bag_size = self.bag_size; }
        if skill == rel_p && s { self.skill_reload_speed_proc_bonus += 10.0; }
        if skill == operator_pp && (p || s) { self.out_idle_mult *= 0.6; self.idle_out_mult *= 0.6; }
        if skill == mob2 && p { self.skill_mobility_proc_bonus += 6.0; }
        if skill == rec2_p && s { self.skill_recoil_proc_bonus -= 15.0; }
        if skill == longb1 && p { self.damage_reduce_distance_min_skill_bonus += 10.0; self.damage_reduce_distance_max_skill_bonus += 10.0; }
        if skill == firerate && p && !self.pompovik && !self.is_bolt { self.skill_firerate_proc_bonus += 5.0; }
        if skill == dam_p && s { self.skill_damage_proc_bonus += 10.0; }
        if skill == mob3 && p { self.skill_mobility_proc_bonus += 8.0; }
        if skill == rel2 && p { self.skill_reload_speed_proc_bonus += 5.0; }
        if skill == operator_storm && !self.is_mod() { self.world_aim_fov += 5.0; }
        if skill == longb2 && p { self.damage_reduce_distance_max_skill_bonus += 15.0; self.damage_reduce_distance_min_skill_bonus += 15.0; }
        if skill == rec1 && p { self.skill_recoil_proc_bonus -= 3.0; }
        if skill == penetr {
            if p { self.skill_pierce_proc_bonus += 8.0; }
            if s { self.skill_pierce_proc_bonus += 5.0; }
        }
        if skill == rel3 && p { self.skill_reload_speed_proc_bonus += 7.0; }
        if skill == dam1 && p { self.skill_damage_proc_bonus += 4.0; }
        if skill == dam2 && p { self.skill_damage_proc_bonus += 6.0; }
        if skill == dam3 && p { self.skill_damage_proc_bonus += 10.0; }
    }

    /// `ParseClanSkill(clanSkill, playerClass)` (BaseWeapon.cs:1444-1483)
    fn parse_clan_skill(&mut self, c: i32, pc: i32) {
        if c == cl_skills::cl_dam { self.skill_damage_proc_bonus += 4.0; }
        if c == cl_skills::cl_train3 { self.skill_mobility_proc_bonus += 4.0; }
        if c == cl_skills::cl_sni1 && pc == player_class::sniper { self.skill_mobility_proc_bonus += 7.0; }
        if c == cl_skills::cl_storm1 && pc == player_class::storm_trooper {
            self.skill_pierce_proc_bonus += 7.0;
            if self.is_primary() {
                if self.weapon_nature == weapon_nature::shotgun { self.bag_size += 16; } else { self.bag_size += self.mag_size; }
                self.state.bag_size = self.bag_size;
            }
        }
        if c == cl_skills::cl_weap1 && pc == player_class::gunsmith { self.skill_damage_proc_bonus += 10.0; }
        if c == cl_skills::cl_scout1 && pc == player_class::scout { self.skill_accuracy_proc_bonus += 10.0; }
    }

    /// `AfterInit(repair_info)`
    pub fn after_init(&mut self, repair_info: f32, now: f32) {
        self.state.clips = self.mag_size;
        self.state.bag_size = self.bag_size;
        self.state.single_shot = !self.auto;
        self.accuracy_fade.start(now);
        self.state.repair_info = repair_info;
    }

    // ------------------------------------------------------------------------------------------ frame
    /// `Tick(dt)` (BaseWeapon.cs:1694-1716): the accuracy fades, then `G.Tick(dt)` (`PostFire` / `PostReload`) and
    /// `state.G.Clone(G.state)`
    pub fn tick(&mut self, dt: f32, c: &WeaponCtx) {
        if self.accuracy_hit_fade > 1.0 { self.accuracy_hit_fade -= self.accuracy_fader * dt / 2.0; } else { self.accuracy_hit_fade = 1.0; }
        if self.accuracy_fade.elapsed(c.now) > 0.15 {
            self.current_accuracy -= self.accuracy_fader * dt;
            if self.current_accuracy < self.min_accuracy() { self.current_accuracy = self.min_accuracy(); }
            self.stab_now.stop();
        }
        self.g.decrement(dt);
        while let Some((j, name)) = self.g.next_due() {
            match name.as_str() {
                "PostFire" => self.post_fire(c),
                "PostReload" => self.post_reload(c.hardcore),
                // `Type.GetMethod` finds nothing: `method.Invoke` throws a NullReferenceException out of Tick
                _ => return,
            }
            self.g.remove_at(j);
        }
        self.state.g = self.g.state.clone();
    }

    /// `Recover()`
    pub fn recover(&mut self) { self.g.state = self.state.g.clone(); }

    /// `Fire()` (BaseWeapon.cs:1725-1768); `ServerWeapon.OnFire` copies `state.repair_info` to the profile: the caller does it
    /// when `fired_repair` is set (it is set whenever `OnFire` ran)
    pub fn fire(&mut self, c: &WeaponCtx) -> (FireType, bool) {
        if self.always_group() { return (FireType::NoFire, false); }
        if self.damaged() { return (FireType::NoFire, false); }
        self.g.cancel("PostFire");
        let num = if self.is_bolt && !self.state.need_reload && c.is_aim { 0.1 }
            else if self.use_shotgun_reload { 2.0 }
            else if !self.is_bolt || !self.is_modable || c.is_aim { 1.0 } else { 1.6 };
        self.g.invoke("PostFire", self.fire_delay(c.hardcore) * num);
        self.broken_gun_fire(c.damage_weapon_reducer);
        // OnFire (ServerWeapon: UserInfo.weaponsStates[type].repair_info = state.repair_info)
        if self.is_bolt && self.state.need_reload { return (self.bolt_reload(c), true); }
        self.state.clips -= 1;
        if self.duplet && self.state.clips > 0 { self.state.clips -= 1; }
        if self.is_abakan() && self.state.clips > 0 && (self.abakan_first_shot || self.state.single_shot) { self.state.clips -= 1; }
        if self.first100_accuracy && self.first100_accuracy_now == First100Accuracy::None { self.first100_accuracy_now = First100Accuracy::Ready; }
        (FireType::Fire, true)
    }

    fn bolt_reload(&mut self, c: &WeaponCtx) -> FireType {
        if c.is_aim { return FireType::Reload; }
        self.state.need_reload = !self.state.need_reload;
        FireType::Reload
    }

    /// `BrokenGunFire()`
    fn broken_gun_fire(&mut self, reducer: f32) {
        if !self.is_undestructable() {
            self.state.repair_info += self.repair_coef / G_SHOTS_TO_DAMAGE_WEAPON as f32 * reducer;
            if self.state.repair_info >= self.durability as f32 { self.state.repair_info = self.durability as f32; }
        }
        if self.weapon_nature == weapon_nature::shotgun && self.state.clips >= 2 && self.duplet && !self.is_undestructable() {
            self.state.repair_info += 1.0 / G_SHOTS_TO_DAMAGE_WEAPON as f32;
            if !(self.state.repair_info <= self.durability as f32) { self.state.repair_info = self.durability as f32; }
        }
    }

    /// `PostFire()`
    fn post_fire(&mut self, c: &WeaponCtx) {
        if self.is_bolt && c.is_aim { self.state.need_reload = !self.state.need_reload; }
    }

    /// `Reload()`
    pub fn reload(&mut self, reload_speed_mult: f32) -> bool {
        if self.always_group() { return false; }
        self.server_reload(reload_speed_mult)
    }
    /// `ServerReload()`
    pub fn server_reload(&mut self, reload_speed_mult: f32) -> bool {
        if self.state.clips == self.mag_size { return false; }
        if self.state.bag_size == 0 { return false; }
        if self.damaged() { return false; }
        self.g.invoke("PostReload", self.reload_speed(reload_speed_mult));
        self.state.need_reload = false;
        true
    }

    /// `PostReload()` (BaseWeapon.cs:1863-1898)
    fn post_reload(&mut self, hc: bool) {
        if self.double_magazine { self.first_reload = !self.first_reload; }
        if self.mag_size - self.state.clips >= self.state.bag_size {
            self.state.clips += self.state.bag_size;
            self.state.bag_size = 0;
        } else {
            if hc { self.state.bag_size -= self.mag_size; } else { self.state.bag_size -= self.mag_size - self.state.clips; }
            if self.state.bag_size < 0 { self.state.bag_size = 0; }
            if self.state.bag_size < self.mag_size { self.state.clips = self.state.bag_size; }
            self.state.clips = self.mag_size;
        }
        if self.first100_accuracy && self.first100_accuracy_now == First100Accuracy::NeedReload { self.first100_accuracy_now = First100Accuracy::None; }
    }

    pub fn cancel_post_reload(&mut self) { self.g.cancel("PostReload"); }

    /// `PompovikReload()`
    pub fn pompovik_reload(&self) -> bool {
        if self.always_group() { return false; }
        if self.state.clips == self.mag_size { return false; }
        if self.state.bag_size == 0 { return false; }
        if self.damaged() { return false; }
        true
    }
    /// `ReloadStart()`
    pub fn reload_start(&mut self) -> bool {
        if self.state.clips == self.mag_size { return false; }
        if self.state.bag_size == 0 { return false; }
        self.state.bag_size -= 1;
        self.state.clips += 1;
        true
    }
    /// `CanInsertClip(time)`
    pub fn can_insert_clip(&mut self) -> bool {
        if self.state.clips == self.mag_size { return false; }
        if self.state.bag_size == 0 { return false; }
        self.state.need_reload = false;
        true
    }
    /// `InsertClip()`
    pub fn insert_clip(&mut self) -> bool {
        if self.state.clips == self.mag_size { return false; }
        if self.state.bag_size == 0 { return false; }
        self.state.bag_size -= 1;
        self.state.clips += 1;
        true
    }

    /// `AddAccuracy()` (BaseWeapon.cs:1980-2012)
    pub fn add_accuracy(&mut self, c: &WeaponCtx) {
        if self.first100_accuracy && self.first100_accuracy_now == First100Accuracy::Ready { self.first100_accuracy_now = First100Accuracy::NeedReload; }
        if self.stab_now.elapsed(c.now) > 0.0 {
            self.current_accuracy -= self.recoil_adder(c) * c.accuracy_mult / 6.0;
            let num = (0.0 - self.min_accuracy()) * (if !c.is_aim { 7 } else { 2 }) as f32;
            if self.current_accuracy < num { self.current_accuracy = num; }
        } else {
            if !self.is_abakan() || !self.abakan_first_shot {
                self.current_accuracy += self.recoil_adder(c) * c.accuracy_mult;
            }
            if self.stab && self.current_accuracy > self.max_accuracy() / 1.5 { self.stab_now.start(c.now); }
            if self.current_accuracy > self.max_accuracy() { self.current_accuracy = self.max_accuracy(); }
        }
        self.accuracy_fade.start(c.now);
    }

    /// `Cancel()`
    pub fn cancel(&mut self) { self.g.cancel_all(); }
}
