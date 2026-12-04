//! `UserInfo` (UserInfo.cs, with the fields of `OverviewInfo.cs`) and what it converts: `SuitInfo`, `WeaponInfo`, `SkillInfo`,
//! `ClanSkillInfo`, `ContractsState`, `UserSettings` (+ `UserGraphics`, `UserBinds`), `Social`, `Stats` (the profile's `stats`),
//! the awards, and `MasteringInfo` (MasteringInfo.cs, the join fields). `Read(dict, WPAK: true)` and `ToJSON(WPAK: true)` run
//! the C#'s `Convert` with the same key order, casts and exception handling (`convert.rs`), so `ProfileToJson` gives the
//! bytes the Godot server's `idsave` sent.
use crate::convert::{adjust_size, adjust_size_struct, Convertible, Cv};
use crate::enums::{skills, weapon_specific, player_class};
use crate::enums2 as e2;
use crate::globals::Globals;
use crate::jsonfx::{self, Dict, Jv};
use crate::player::Stats;
use indexmap::IndexMap;
use serde_json::Value;

/// `EPermission` (EPermission.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord, Default)]
pub enum EPermission { #[default] Player = 0, Tester = 1, Moder = 2, Admin = 3 }
impl EPermission {
    pub fn from_i32(v: i32) -> Option<Self> { match v { 0 => Some(Self::Player), 1 => Some(Self::Tester), 2 => Some(Self::Moder), 3 => Some(Self::Admin), _ => None } }
}

/// what `Convert` reads from statics: `Globals.I` tables, `HtmlLayer.serverUtc`, `Peer.HardcoreMode`, `Main.UserInfo.socialID`
pub struct ConvCtx<'a> {
    pub g: &'a Globals,
    /// `HtmlLayer.serverUtc` (unix seconds)
    pub server_utc: i32,
    /// `Main.UserInfo.socialID`: the match server has no account of its own (remastered: no login), so its `Main.UserInfo` is a
    /// fresh `UserInfo` and the id is `string.Empty`
    pub main_social_id: &'a str,
    /// `Language.ClansDefaultMessage`
    pub clans_default_message: &'a str,
}

// ====================================================================== the small Convertibles
/// `SuitInfo` (SuitInfo.cs)
#[derive(Clone, Debug)]
pub struct SuitInfo { chosen_secondary: i32, chosen_primary: i32, wtask_states: Option<Vec<bool>>, pub unlocked: bool, pub suit_name: String }
impl Default for SuitInfo {
    /// `new SuitInfo()`: `_wtaskStates` null, `SuitName = Language.SUITE`
    fn default() -> Self { Self { chosen_secondary: 127, chosen_primary: 127, wtask_states: None, unlocked: false, suit_name: SUITE.into() } }
}
/// `Language.SUITE` (BaseLanguage.cs; the same text in every language file the server can run with is not guaranteed: it is only
/// written back when the profile has no `suitName`)
const SUITE: &str = "SET";
impl SuitInfo {
    /// `new SuitInfo(forceInit: true)`
    pub fn force_init(n_weapons: usize) -> Self { Self { wtask_states: Some(vec![false; n_weapons]), ..Default::default() } }
    /// the `secondaryIndex` getter
    pub fn secondary_index(&mut self) -> i32 { if self.chosen_secondary == -1 { self.chosen_secondary = 127; } if self.chosen_secondary != 127 { self.chosen_secondary } else { 0 } }
    pub fn set_secondary_index(&mut self, v: i32) { self.chosen_secondary = if v == -1 { 127 } else { v }; }
    pub fn primary_index(&mut self) -> i32 { if self.chosen_primary == -1 { self.chosen_primary = 127; } self.chosen_primary }
    pub fn set_primary_index(&mut self, v: i32) { self.chosen_primary = if v == -1 { 127 } else { v }; }
    /// `GetWtask(index)`
    pub fn get_wtask(&self, i: usize) -> bool { self.wtask_states.as_ref().and_then(|w| w.get(i).copied()).unwrap_or(false) }
    /// `SetWtask(index, state)` (`_wtaskStates.Length >= index`: the C#'s off-by-one throws at `Length`; the GUI weapon update has
    /// no effect on the server's data)
    pub fn set_wtask(&mut self, i: usize, state: bool) -> Result<(), String> {
        let w = self.wtask_states.as_mut().ok_or("NullReferenceException")?;
        if w.len() >= i { *w.get_mut(i).ok_or("IndexOutOfRangeException")? = state; }
        Ok(())
    }
}
impl Convertible for SuitInfo {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.bool(d, "unlocked", &mut self.unlocked);
        cv.string(d, "suitName", &mut self.suit_name);
        cv.int_cls(d, "chosenPistol", &mut self.chosen_secondary);
        cv.int_cls(d, "chosenGun", &mut self.chosen_primary);
        if self.chosen_secondary == -1 { self.chosen_secondary = 127; }
        if self.chosen_primary == -1 { self.chosen_primary = 127; }
        adjust_size_struct(&mut self.wtask_states, cv.ctx.g.weapons.len());
        cv.bool_arr(d, "WtaskStates", &mut self.wtask_states);
        Ok(())
    }
}

/// `WeaponInfo` (WeaponInfo.cs)
#[derive(Clone, Debug, Default)]
pub struct WeaponInfo { pub unlocked: bool, pub wtask_current: f32, pub rent_end: i32, pub repair_info: f32, pub market_amount: i32, pub cached_index: usize }
impl WeaponInfo {
    /// `new WeaponInfo()` + `Init(_, index)` (`rentEnd = -1`)
    pub fn new(index: usize) -> Self { Self { rent_end: -1, cached_index: index, ..Default::default() } }
}
impl Convertible for WeaponInfo {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        if !cv.write && self.rent_end == 0 && self.cached_index == 0 && !self.unlocked { /* a `new T()` made by AdjustArray: rentEnd -1 */ }
        cv.bool(d, "unlocked", &mut self.unlocked);
        cv.float(d, "wtaskCurrent", &mut self.wtask_current);
        cv.float(d, "repair_info", &mut self.repair_info);
        cv.int(d, "rentEnd", &mut self.rent_end);
        if !cv.write { cv.int(d, "market_amount", &mut self.market_amount); }
        Ok(())
    }
}

/// `SkillInfo` (SkillInfo.cs): the table part (`type`, `class`, `SP`) and the profile part (`unlocked`, `rentEnd`)
#[derive(Clone, Debug, Default)]
pub struct SkillInfo { pub type_: i32, pub class_type: i32, pub sp: i32, unlocked: bool, pub rent_end: i32 }
impl SkillInfo {
    /// `new SkillInfo(Globals.I.skills[k], k)`
    pub fn from_table(d: &SkillDef) -> Self { Self { type_: d.type_, class_type: d.class_type, sp: d.sp, unlocked: false, rent_end: 0 } }
    /// the `Unlocked` getter: an expired rent clears the flag
    pub fn unlocked(&mut self, server_utc: i32) -> bool {
        if self.rent_end != 0 && self.rent_end.wrapping_sub(server_utc) < 0 { self.unlocked = false; }
        self.unlocked
    }
}
impl Convertible for SkillInfo {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        let mut obj = self.unlocked;
        cv.bool(d, "unlocked", &mut obj);
        cv.int(d, "rentEnd", &mut self.rent_end);
        self.unlocked = obj;
        Ok(())
    }
}
/// `new SkillInfo()` for an item past the table (AdjustArray's `new T()`): `classType = none`
fn _skill_default_class() -> i32 { weapon_specific::none }

/// `ClanSkillInfo` (ClanSkillInfo.cs)
#[derive(Clone, Debug, Default)]
pub struct ClanSkillInfo { is_unlocked: bool, pub rent_end: i32 }
impl ClanSkillInfo {
    pub fn is_unlocked(&mut self, server_utc: i32) -> bool {
        if self.rent_end != 0 && self.rent_end.wrapping_sub(server_utc) < 0 { self.is_unlocked = false; }
        self.is_unlocked
    }
}
impl Convertible for ClanSkillInfo {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.bool(d, "unlocked", &mut self.is_unlocked);
        cv.int(d, "rentEnd", &mut self.rent_end);
        Ok(())
    }
}

/// `ContractsState` (ContractsState.cs): the profile part (the contract tables are `Globals.contracts`)
#[derive(Clone, Debug)]
pub struct ContractsState { pub easy_index: i32, pub normal_index: i32, pub hard_index: i32, pub easy_counter: i32, pub normal_counter: i32, pub hard_counter: i32, pub timer_end: i32 }
impl Default for ContractsState { fn default() -> Self { Self { easy_index: 0, normal_index: 0, hard_index: 0, easy_counter: -1, normal_counter: -1, hard_counter: -1, timer_end: -1 } } }
impl ContractsState {
    /// `getCurrentCount(index)`
    pub fn current_count(&self, i: i32) -> i32 { match i { 0 => self.easy_counter, 1 => self.normal_counter, 2 => self.hard_counter, _ => 0 } }
}
impl Convertible for ContractsState {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.int(d, "current_easy", &mut self.easy_index);
        cv.int(d, "current_normal", &mut self.normal_index);
        cv.int(d, "current_hard", &mut self.hard_index);
        cv.int(d, "easy_counter", &mut self.easy_counter);
        cv.int(d, "normal_counter", &mut self.normal_counter);
        cv.int(d, "hard_counter", &mut self.hard_counter);
        cv.int(d, "timer_end", &mut self.timer_end);
        Ok(())
    }
}

/// `UserGraphics` (UserGraphics.cs)
#[derive(Clone, Debug)]
pub struct UserGraphics {
    level: i32, shadow_cascades: i32, pixel_light_count: i32, anisotropic_filtering: i32, shadow_distance: f32, small_distance: f32,
    models_lq: bool, character_lq: bool, soft_particles: bool, post_effects: bool, texture_quality: i32, shadow_quality: i32, physics: i32,
    lighting: i32, b_showing_contract_progress: bool, b_allways_show_hp: bool, b_allways_show_def: bool, autorespawn: bool,
    hide_interface: bool, enable_full_screen_in_battle: bool, secondary_equiped: bool, weather_effects: bool, favorites: bool,
    b_show_simple_contract_progress: bool, b_max_queued_frames: bool, radio_loudness: f32, pro_kill_take_screen: bool,
    quad_kill_take_screen: bool, level_up_take_screen: bool, achievement_take_screen: bool,
}
impl Default for UserGraphics {
    fn default() -> Self {
        Self { level: e2::quality_level_user::High, shadow_cascades: 4, pixel_light_count: 4, anisotropic_filtering: e2::anisotropic_filtering::Enable,
               shadow_distance: 30.0, small_distance: 1.0, models_lq: false, character_lq: false, soft_particles: false, post_effects: false, texture_quality: 0,
               shadow_quality: 0, physics: 0, lighting: 0, b_showing_contract_progress: true, b_allways_show_hp: false, b_allways_show_def: false,
               autorespawn: false, hide_interface: false, enable_full_screen_in_battle: false, secondary_equiped: false, weather_effects: true,
               favorites: false, b_show_simple_contract_progress: true, b_max_queued_frames: false, radio_loudness: 1.0, pro_kill_take_screen: false,
               quad_kill_take_screen: false, level_up_take_screen: false, achievement_take_screen: false }
    }
}
impl Convertible for UserGraphics {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.enum_(d, "level", &mut self.level, e2::quality_level_user::parse);
        cv.int(d, "shadowCascades", &mut self.shadow_cascades);
        cv.int(d, "pixelLightCount", &mut self.pixel_light_count);
        cv.enum_(d, "anisotropicFiltering", &mut self.anisotropic_filtering, e2::anisotropic_filtering::parse);
        cv.float(d, "shadowDistance", &mut self.shadow_distance);
        cv.float(d, "smallDistance", &mut self.small_distance);
        cv.bool(d, "modelsLQ", &mut self.models_lq);
        cv.bool(d, "characterLQ", &mut self.character_lq);
        cv.bool(d, "softParticles", &mut self.soft_particles);
        cv.bool(d, "postEffects", &mut self.post_effects);
        if cv.write && (self.texture_quality > 3 || self.texture_quality < 0) { self.texture_quality = 0; }
        let mut q = self.texture_quality;
        cv.enum_(d, "textureQuality", &mut q, e2::quality::parse);
        self.texture_quality = q;
        if !cv.write && (self.texture_quality > 3 || self.texture_quality < 0) { self.texture_quality = 0; }
        cv.enum_(d, "shadowQuality", &mut self.shadow_quality, e2::simple_quality::parse);
        cv.enum_(d, "physics", &mut self.physics, e2::simple_quality::parse);
        cv.enum_(d, "lighting", &mut self.lighting, e2::quality::parse);
        cv.bool(d, "bShowingContractProgress", &mut self.b_showing_contract_progress);
        cv.bool(d, "bAllwaysShowHP", &mut self.b_allways_show_hp);
        cv.bool(d, "bAllwaysShowDef", &mut self.b_allways_show_def);
        cv.bool(d, "autorespawn", &mut self.autorespawn);
        cv.bool(d, "hideInterface", &mut self.hide_interface);
        cv.bool(d, "enableFullScreenInBattle", &mut self.enable_full_screen_in_battle);
        cv.bool(d, "secondaryEquiped", &mut self.secondary_equiped);
        cv.bool(d, "weatherEffects", &mut self.weather_effects);
        cv.bool(d, "favorites", &mut self.favorites);
        cv.bool(d, "bShowSimpleContractProgress", &mut self.b_show_simple_contract_progress);
        cv.bool(d, "bIsTurnOnMaxQueuedFrames", &mut self.b_max_queued_frames);
        cv.float(d, "radioLoudness", &mut self.radio_loudness);
        cv.bool(d, "pro_kill_take_screen", &mut self.pro_kill_take_screen);
        cv.bool(d, "quad_kill_take_screen", &mut self.quad_kill_take_screen);
        cv.bool(d, "level_up_take_screen", &mut self.level_up_take_screen);
        cv.bool(d, "achievement_take_screen", &mut self.achievement_take_screen);
        // iMaxQueuedFrames: client only
        Ok(())
    }
}

/// `UserBinds` (UserBinds.cs): `KeyCode` fields (written as `int`, read with `Enum.Parse(typeof(KeyCode), value.ToString())`)
#[derive(Clone, Debug)]
pub struct UserBinds { keys: Vec<(&'static str, i32)>, sens: f32, invert_mouse: bool }
impl Default for UserBinds {
    fn default() -> Self {
        use e2::key_code as kc;
        // field defaults (UserBinds.cs:9-67), in the order Convert reads them
        let keys = vec![("left", kc::A), ("right", kc::D), ("up", kc::W), ("down", kc::S), ("sit", kc::C), ("walk", kc::LeftShift), ("interaction", kc::F),
            ("knife", kc::V), ("pistol", kc::Alpha1), ("weapon", kc::Alpha2), ("support", kc::Alpha3), ("mortar", kc::Alpha4), ("thermalVision", kc::B),
            ("hide_interface", kc::K), ("flashlight", kc::L), ("toggle", kc::Mouse2), ("reload", kc::R), ("burst", kc::Z), ("fire", kc::Mouse0),
            ("aim", kc::Mouse1), ("jump", kc::Space), ("grenade", kc::G), ("menu", kc::F10), ("statistics", kc::Tab), ("fullscreen", kc::F12),
            ("teamChoose", kc::M), ("talkAll", kc::Y), ("talkTeam", kc::T), ("radio", kc::Q), ("screenshot", kc::F5)];
        Self { keys, sens: 1.0, invert_mouse: false }
    }
}
impl Convertible for UserBinds {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        for (name, v) in self.keys.iter_mut() {
            // ReadWrite(ref KeyCode): `(KeyCode)(int)Enum.Parse(typeof(KeyCode), value.ToString())`
            cv.enum_(d, name, v, e2::key_code::parse);
        }
        cv.float(d, "sens", &mut self.sens);
        cv.bool(d, "invertMouse", &mut self.invert_mouse);
        Ok(())
    }
}

/// `UserSettings` (UserSettings.cs)
#[derive(Clone, Debug)]
pub struct UserSettings {
    graphics: Option<UserGraphics>, res_w: i32, res_h: i32, full_screen_on_start: bool, disable_shadows: bool, disable_blur: bool, radar_alpha: f32,
    fov: f32, global_loudness: f32, sound_loudness: f32, music_loudness: f32, binds: Option<UserBinds>, loader_settings: i32,
}
impl Default for UserSettings {
    fn default() -> Self {
        Self { graphics: Some(UserGraphics::default()), res_w: 0, res_h: 0, full_screen_on_start: false, disable_shadows: false, disable_blur: false, radar_alpha: 1.0,
               fov: 60.0, global_loudness: 1.0, sound_loudness: 1.0, music_loudness: 1.0, binds: Some(UserBinds::default()), loader_settings: 0 }
    }
}
impl Convertible for UserSettings {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        if cv.write {
            let mut r = Dict::new();
            let (mut w, mut h) = (self.res_w, self.res_h);
            cv.int(&mut r, "width", &mut w);
            cv.int(&mut r, "height", &mut h);
            if d.contains_key("res") { return Err("ArgumentException: res".into()); }
            d.insert("res".into(), Jv::Obj(r));
        } else {
            // `(Dictionary<string, object>)dict["res"]`: a missing key or another type leaves Convert
            let mut r = match d.get("res") { Some(Jv::Obj(r)) => r.clone(), Some(Jv::Null) => return Err("NullReferenceException: res".into()), Some(_) => return Err("InvalidCastException: res".into()), None => return Err("KeyNotFoundException: res".into()) };
            let (mut w, mut h) = (self.res_w, self.res_h);
            cv.int(&mut r, "width", &mut w);
            cv.int(&mut r, "height", &mut h);
            self.res_w = w; self.res_h = h;
        }
        cv.bool(d, "fullScreenOnStart", &mut self.full_screen_on_start);
        cv.obj(d, "gr", &mut self.graphics);
        cv.bool(d, "disableShadows", &mut self.disable_shadows);
        cv.bool(d, "disableBlur", &mut self.disable_blur);
        cv.float(d, "radarAlpha", &mut self.radar_alpha);
        cv.float(d, "fov", &mut self.fov);
        cv.float(d, "globalLoudness", &mut self.global_loudness);
        cv.float(d, "soundLoudness", &mut self.sound_loudness);
        cv.float(d, "musicLoudness", &mut self.music_loudness);
        cv.obj(d, "binds", &mut self.binds);
        cv.enum_(d, "loaderSettings", &mut self.loader_settings, e2::loader_settings::parse);
        Ok(())
    }
}

/// `Stats` as `Convertible` (Stats.Convert, the profile's `stats`)
impl Convertible for Stats {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.int_cls(d, "killDelta", &mut self.kill_delta);
        cv.float(d, "delta_exp", &mut self.obtained_xp);
        cv.int(d, "timeOnline", &mut self.time_online);
        cv.int(d, "timeHardcore", &mut self.time_hardcore);
        cv.int(d, "totalAmmo", &mut self.total_ammo);
        cv.int(d, "totalDamage", &mut self.total_damage);
        cv.int(d, "headShots", &mut self.head_shots);
        cv.int(d, "doubleKills", &mut self.double_kills);
        cv.int(d, "doubleHeadShots", &mut self.double_head_shots);
        cv.int(d, "tripleKills", &mut self.triple_kills);
        cv.int(d, "longShots", &mut self.long_shots);
        cv.int(d, "grenadeKills", &mut self.grenade_kills);
        cv.int(d, "suicides", &mut self.suicides);
        cv.int(d, "rageKills", &mut self.rage_kills);
        cv.int(d, "stormKills", &mut self.storm_kills);
        cv.int(d, "proKills", &mut self.pro_kills);
        if cv.ctx.g.legendary_kill { cv.int(d, "legendaryKills", &mut self.legendary_kills); }
        cv.int(d, "assists", &mut self.assists);
        cv.int(d, "teamKills", &mut self.team_kills);
        cv.int(d, "bearKills", &mut self.bear_kills);
        cv.int(d, "usecKills", &mut self.usec_kills);
        cv.int(d, "knifeKills", &mut self.knife_kills);
        cv.int(d, "favGun", &mut self.fav_gun);
        let mut wk = Some(std::mem::take(&mut self.weapon_kills));
        adjust_size_struct(&mut wk, cv.ctx.g.weapons.len());
        cv.int_arr(d, "weaponKills", &mut wk);
        self.weapon_kills = wk.unwrap_or_default();
        cv.int(d, "creditsSpent", &mut self.credits_spent);
        cv.int(d, "armstreaksEarned", &mut self.armstreaks_earned);
        cv.int(d, "armstreaksUsed", &mut self.armstreaks_used);
        cv.int(d, "totalHits", &mut self.total_hits);
        cv.int(d, "matches_started", &mut self.matches_started);
        cv.int(d, "matches_ended", &mut self.matches_ended);
        Ok(())
    }
}

/// `Social` (Social.cs): read only (`ToDict` does not write it); its own try/catch swallows everything
#[derive(Clone, Debug, Default)]
pub struct Social { pub first_name: String, pub last_name: String, pub photo: Option<String>, pub photo_med: Option<String>, pub photo_big: Option<String> }
impl Convertible for Social {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.string(d, "first_name", &mut self.first_name);
        cv.string(d, "last_name", &mut self.last_name);
        cv.string_opt(d, "photo", &mut self.photo);
        cv.string_opt(d, "photo_medium", &mut self.photo_med);
        cv.string_opt(d, "photo_big", &mut self.photo_big);
        if self.photo.as_deref() == Some("https://vk.com/images/deactivated_cn.png") { self.photo = Some(String::new()); }
        Ok(())
    }
}

/// `Stats.AddDelta(i)` (Stats.cs): the match's counters into the profile's
pub fn stats_add_delta(s: &mut Stats, i: &Stats, legendary: bool, n_weapons: usize) {
    s.time_online += i.time_online; s.time_hardcore += i.time_hardcore; s.total_damage += i.total_damage; s.total_ammo += i.total_ammo;
    s.head_shots += i.head_shots; s.double_kills += i.double_kills; s.double_head_shots += i.double_head_shots; s.triple_kills += i.triple_kills;
    s.long_shots += i.long_shots; s.grenade_kills += i.grenade_kills; s.suicides += i.suicides; s.rage_kills += i.rage_kills; s.storm_kills += i.storm_kills;
    s.pro_kills += i.pro_kills;
    if legendary { s.legendary_kills += i.legendary_kills; }
    s.assists += i.assists; s.team_kills += i.team_kills; s.usec_kills += i.usec_kills; s.bear_kills += i.bear_kills; s.knife_kills += i.knife_kills;
    s.fav_gun += i.fav_gun;
    let mut wk = Some(std::mem::take(&mut s.weapon_kills));
    adjust_size_struct(&mut wk, n_weapons);
    s.weapon_kills = wk.unwrap_or_default();
    for j in 0..s.weapon_kills.len().min(i.weapon_kills.len()) { s.weapon_kills[j] += i.weapon_kills[j]; }
    s.credits_spent += i.credits_spent; s.armstreaks_earned += i.armstreaks_earned; s.armstreaks_used += i.armstreaks_used; s.total_hits += i.total_hits;
    s.matches_started += i.matches_started; s.matches_ended += i.matches_ended;
    s.kill_cheat_buttons.extend_from_slice(&i.kill_cheat_buttons);
}

// ====================================================================== the table parts (Globals)
/// one `Globals.I.skills` entry as `new SkillInfo(dict, k)` reads it
#[derive(Clone, Debug)]
pub struct SkillDef { pub type_: i32, pub class_type: i32, pub sp: i32, pub raw: Value }

/// `MasteringInfo` (MasteringInfo.cs): the join fields
#[derive(Clone, Debug, Default)]
pub struct Mastering {
    pub mastering_points: i32,
    pub current_exp: i32,
    /// `Camouflages` (`Dictionary<int,int>`, keys 0..=4 start at 0): slot -> camo index
    pub camouflages: Vec<(i32, i32)>,
    pub text: String,
}
impl Mastering {
    /// `MasteringInfo.Initialize(json)`: the fields read at join (`mp`, `mp_exp`, `wear_states.wearing.camos`). A `JsonReader` failure is
    /// an exception in the C# (the caller logs it).
    pub fn initialize(&mut self, json: &str) -> Result<(), String> {
        let d: Value = serde_json::from_str(json).map_err(|e| format!("mastering json: {e}"))?;
        self.text = json.to_string();
        self.camouflages = (0..5).map(|i| (i, 0)).collect();
        if let Some(v) = d.get("mp") { self.mastering_points = v.as_str().ok_or("mp: not a string")?.parse().map_err(|_| "mp: bad int")?; }
        if let Some(v) = d.get("mp_exp") { self.current_exp = v.as_str().ok_or("mp_exp: not a string")?.parse().map_err(|_| "mp_exp: bad int")?; }
        if let Some(camos) = d.get("wear_states").and_then(|w| w.get("wearing")).and_then(|w| w.get("camos")).and_then(|c| c.as_object()) {
            for (k, v) in camos {
                let slot: i32 = k.split('_').nth(1).ok_or("camo key")?.parse().map_err(|_| "camo key int")?;
                let val: i32 = match v { Value::String(s) => s.parse().map_err(|_| "camo val")?, o => o.to_string().parse().map_err(|_| "camo val")? };
                if let Some(e) = self.camouflages.iter_mut().find(|(s, _)| *s == slot) { e.1 = val; }
            }
        }
        Ok(())
    }
    /// `ArrayUtility.ToJSON(UserInfo.Mastering.Camouflages)`: `{"0":0,"1":0,...}`
    pub fn camouflages_json(&self) -> String {
        let mut o = String::from("{");
        for (i, (k, v)) in self.camouflages.iter().enumerate() { if i > 0 { o.push(','); } o.push_str(&format!("\"{k}\":{v}")); }
        o.push('}');
        o
    }
}

// ====================================================================== UserInfo
#[derive(Clone, Debug)]
pub struct UserInfo {
    pub user_id: i32,
    pub social_id: String,
    pub nick: String,
    pub nick_color: String,
    pub current_xp: f32,
    pub delta_exp: f32,
    pub delta_cr: f32,
    pub kill_count: i32, pub death_count: i32, pub win_count: i32, pub loss_count: i32,
    pub hc_current_xp: f32,
    pub hc_kill_count: i32, pub hc_death_count: i32, pub hc_win_count: i32, pub hc_loss_count: i32,
    pub cr: i32, pub gp: i32, pub sp: i32, pub bg: i32, pub sp_available: i32,
    pub discount_id: i32, pub discount: i32,
    pub suit_name_index: i32,
    pub votes: i32,
    /// `_intPermission`
    pub int_permission: i32,
    pub permission: EPermission,
    pub repa: f32,
    pub banned: i32,
    pub banned_until: i32,
    pub banned_reason: String,
    pub is_suspected: bool,
    pub friends_added: i32,
    pub clan_tag: String,
    pub clan_id: i32,
    /// `nickChange` ("renameCount")
    pub nick_change: i32,
    pub clan_earn: f32,
    pub clan_earn_proc: f32,
    /// `_clanRole` (`clan_role`)
    pub clan_role: i32,
    pub clan_place: i32,
    pub clan_name: String,
    pub clan_message: String,
    pub clan_requests_sended: i32,
    pub is_clan_leader: bool,
    pub is_winner: bool,
    pub wl_perm: bool,
    watchlist: Option<Vec<i32>>,
    vote_info: Option<Vec<i32>>,
    pub suits: Vec<Option<SuitInfo>>,
    unlocked_sets: Option<Vec<i32>>,
    settings: Option<UserSettings>,
    /// `Awards` (`Dictionary<string, int[]>`, null until read)
    pub awards: Option<IndexMap<String, Option<Vec<i32>>>>,
    pub is_profile_transfered: bool,
    pub social_net: i32,
    // ---- WPAK
    pub skills_infos: Option<Vec<Option<SkillInfo>>>,
    pub clan_skills_infos: Option<Vec<Option<ClanSkillInfo>>>,
    pub weapons_states: Option<Vec<Option<WeaponInfo>>>,
    pub contracts_info: Option<ContractsState>,
    /// `achievementsInfos[i].current`
    pub achievements_current: Vec<i32>,
    old_achievements: Option<Vec<i32>>,
    pub player_class: i32,
    p_class: i32,
    // ---- the rest
    pub user_stats: Stats,
    pub social: Option<Social>,
    pub profile_loaded: bool,
    pub current_mp_exp: i32,
    pub mastering: Mastering,
    /// the `HtmlLayer.serverUtc` the rent checks of `Unlocked` use (set by the server before reading the flags)
    pub server_utc: i32,
}

impl UserInfo {
    /// `new UserInfo()` (no forceInit): what `OnPoolDespawn` leaves
    pub fn new() -> Self {
        Self {
            user_id: crate::cvars::NO_ID, social_id: String::new(), nick: String::new(), nick_color: "#FFFFFF".into(), current_xp: 0.0, delta_exp: 0.0, delta_cr: 0.0,
            kill_count: 0, death_count: 0, win_count: 0, loss_count: 0, hc_current_xp: 0.0, hc_kill_count: 0, hc_death_count: 0, hc_win_count: 0, hc_loss_count: 0,
            cr: 0, gp: 0, sp: 0, bg: 0, sp_available: 0, discount_id: -1, discount: 0, suit_name_index: 0, votes: 0, int_permission: 0, permission: EPermission::Player,
            repa: 0.0, banned: 0, banned_until: 0, banned_reason: String::new(), is_suspected: false, friends_added: 0, clan_tag: String::new(), clan_id: 0,
            nick_change: 0, clan_earn: 0.0, clan_earn_proc: 0.0, clan_role: 0, clan_place: 0, clan_name: String::new(), clan_message: String::new(),
            clan_requests_sended: 0, is_clan_leader: false, is_winner: false, wl_perm: false, watchlist: None, vote_info: Some(Vec::new()),
            suits: vec![None, None, None, None, None], unlocked_sets: Some(vec![1, 0, 0, 0, 0, 0, 0]), settings: Some(UserSettings::default()), awards: None,
            is_profile_transfered: false, social_net: 0, skills_infos: None, clan_skills_infos: None, weapons_states: None, contracts_info: Some(ContractsState::default()),
            achievements_current: Vec::new(), old_achievements: None, player_class: 0, p_class: 0, user_stats: Stats::default(), social: Some(Social::default()),
            profile_loaded: false, current_mp_exp: 0, mastering: Mastering::default(), server_utc: 0,
        }
    }

    /// `new UserInfo(forceInit: true)` (`OnPoolSpawn`): the suits, weapons, skills, achievements, contracts and clan skills from the
    /// tables; `CurrentMpExp = Main.UserInfo.Mastering.CurrentExp` (0: the server has no account)
    pub fn force_init(g: &Globals) -> Self {
        let mut u = Self::new();
        u.nick = g.profile_not_loaded.clone();
        let n = g.weapons.len();
        u.suits = (0..5).map(|_| Some(SuitInfo::force_init(n))).collect();
        u.weapons_states = Some((0..n).map(|j| Some(WeaponInfo::new(j))).collect());
        u.skills_infos = Some(g.skills.iter().map(|d| Some(SkillInfo::from_table(d))).collect());
        u.achievements_current = vec![0; g.achievements.len()];
        if !g.clan_skills.is_empty() { u.clan_skills_infos = Some(g.clan_skills.iter().map(|_| Some(ClanSkillInfo::default())).collect()); }
        u
    }

    /// `UserInfo.currentLevel` (`getLevel(currentXP)`)
    pub fn current_level(&self, g: &Globals) -> i32 { g.get_level(self.current_xp) }
    /// `ClanRole` (2 officer, 4 lt, 8 leader, anything else contractor = 1)
    pub fn clan_role(&self) -> i32 { match self.clan_role { 2 => 2, 4 => 4, 8 => 8, _ => 1 } }
    /// `skillsInfos[i].Unlocked` (`ServerNetPlayer.UnlockSkill`; out of range is an IndexOutOfRange in the C#, false here)
    pub fn skill_unlocked(&self, i: usize) -> bool {
        self.skills_infos.as_ref().and_then(|s| s.get(i)).and_then(|s| s.as_ref())
            .map(|s| s.unlocked && !(s.rent_end != 0 && s.rent_end.wrapping_sub(self.server_utc) < 0)).unwrap_or(false)
    }
    /// `UserInfo.clanSkillUnlocked(clanSkill)` without the hardcore check (callers add it)
    pub fn clan_skill_unlocked(&self, i: usize) -> bool {
        self.clan_skills_infos.as_ref().and_then(|s| s.get(i)).and_then(|s| s.as_ref())
            .map(|s| s.is_unlocked && !(s.rent_end != 0 && s.rent_end.wrapping_sub(self.server_utc) < 0)).unwrap_or(false)
    }
    /// `skillArray`
    pub fn skill_array(&self) -> Vec<bool> { (0..self.skills_infos.as_ref().map(|s| s.len()).unwrap_or(0)).map(|i| self.skill_unlocked(i)).collect() }
    /// `clanSkillArray`
    pub fn clan_skill_array(&self) -> Vec<bool> { (0..self.clan_skills_infos.as_ref().map(|s| s.len()).unwrap_or(0)).map(|i| self.clan_skill_unlocked(i)).collect() }
    /// `UserInfo.minXP(exp)`
    pub fn min_xp(&self, g: &Globals, exp: f32) -> f32 { g.exp_table.get(g.get_level(exp).max(0) as usize).copied().unwrap_or(0) as f32 }

    /// `GetPlayerClass` (UserInfo.cs): SP per class over the unlocked skills; the class with the most (strictly), else the last one
    fn get_player_class(&mut self) -> i32 {
        let mut arr = [0i32; 7];
        let utc = self.server_utc;
        if let Some(sk) = self.skills_infos.as_mut() {
            for s in sk.iter_mut().flatten() {
                if s.unlocked(utc) {
                    if s.type_ == skills::car_expbonus3 { arr[5] += s.sp; }
                    else { let c = convert_from_weapon_specific(s.class_type); if let Some(a) = arr.get_mut(c as usize) { *a += s.sp; } }
                }
            }
        }
        let mut num = 0;
        for (j, v) in arr.iter().enumerate() { if *v > num { num = *v; self.p_class = j as i32; } }
        self.p_class
    }

    /// `Weapons[i].Unlocked` (`unlocked || CurrentWeapon.unlockBySkill`; the server's GUI weapon never gets `unlockBySkill`)
    fn weapon_unlocked(&self, i: usize) -> Result<bool, String> {
        let w = self.weapons_states.as_ref().ok_or("NullReferenceException")?.get(i).ok_or("IndexOutOfRangeException")?.as_ref().ok_or("NullReferenceException")?;
        Ok(w.unlocked)
    }

    /// `UserInfo.Convert(dict, isWrite)`
    fn convert_main(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        let ctx = cv.ctx;
        let g = ctx.g;
        cv.string(d, "social_id", &mut self.social_id);
        cv.string(d, "username", &mut self.nick);
        cv.string(d, "nickname_color", &mut self.nick_color);
        if !self.nick_color.starts_with('#') { self.nick_color = format!("#{}", self.nick_color); }
        cv.float(d, "currentXP", &mut self.current_xp);
        cv.float(d, "delta_xp", &mut self.delta_exp);
        cv.float(d, "delta_cr", &mut self.delta_cr);
        cv.int_cls(d, "killCount", &mut self.kill_count);
        cv.int_cls(d, "deathCount", &mut self.death_count);
        cv.int_cls(d, "winCount", &mut self.win_count);
        cv.int_cls(d, "lossCount", &mut self.loss_count);
        cv.float(d, "hcCurrentXP", &mut self.hc_current_xp);
        cv.int_cls(d, "hcKillCount", &mut self.hc_kill_count);
        cv.int_cls(d, "hcDeathCount", &mut self.hc_death_count);
        cv.int_cls(d, "hcWinCount", &mut self.hc_win_count);
        cv.int_cls(d, "hcLossCount", &mut self.hc_loss_count);
        cv.int_cls(d, "cr", &mut self.cr);
        cv.int_cls(d, "gp", &mut self.gp);
        cv.int_cls(d, "sp", &mut self.sp);
        cv.int_cls(d, "bg", &mut self.bg);
        cv.int_cls(d, "sp_available", &mut self.sp_available);
        cv.int(d, "discount_id", &mut self.discount_id);
        cv.int(d, "discount", &mut self.discount);
        // `!Main.IsGameLoaded || this != Main.UserInfo || isWrite`: always true for a player's UserInfo
        cv.int_cls(d, "suitNameIndex", &mut self.suit_name_index);
        cv.int_cls(d, "votes", &mut self.votes);
        cv.int_cls(d, "permission", &mut self.int_permission);
        self.permission = EPermission::from_i32(self.int_permission).unwrap_or(EPermission::Player);
        // `Permission == Moder`: `CVars.g_allowDMSpectate = true` (a server-wide static; DM spectating is not used by the server)
        cv.float(d, "repa", &mut self.repa);
        self.banned = 0;
        if !cv.write { cv.int_cls(d, "banned", &mut self.banned); }
        if !cv.write { cv.bool(d, "is_suspect", &mut self.is_suspected); }
        cv.int(d, "friendsAdded", &mut self.friends_added);
        cv.string(d, "clanTag", &mut self.clan_tag);
        cv.int(d, "clanID", &mut self.clan_id);
        cv.int_cls(d, "renameCount", &mut self.nick_change);
        cv.float(d, "clan_earn", &mut self.clan_earn);
        cv.float(d, "clan_earn_proc", &mut self.clan_earn_proc);
        cv.int(d, "clan_role", &mut self.clan_role);
        cv.int(d, "clan_place", &mut self.clan_place);
        cv.string(d, "clan_name", &mut self.clan_name);
        cv.string(d, "clan_message", &mut self.clan_message);
        if self.clan_message.is_empty() && self.clan_role > 2 { self.clan_message = ctx.clans_default_message.to_string(); }
        cv.int(d, "clan_requests", &mut self.clan_requests_sended);
        cv.bool(d, "isClanLeader", &mut self.is_clan_leader);
        cv.bool(d, "isWinner", &mut self.is_winner);
        cv.bool(d, "wl_perm", &mut self.wl_perm);
        cv.int_arr(d, "wl_list", &mut self.watchlist);
        if ctx.main_social_id == self.social_id {
            // ReadWrite(ref dailyBonus): DailyBonus.Convert writes nothing and reads only into Main.UserInfo (the server's own)
            if cv.write { if d.contains_key("podgon") { cv.log.push("Object Name: podgon (ArgumentException)".into()); } else { d.insert("podgon".into(), Jv::Obj(Dict::new())); } }
            else if let Some(x) = d.get("podgon") {
                match x {
                    Jv::Obj(p) => match p.get("result") { Some(Jv::Int(_)) => {} Some(_) => cv.log.push("Object Name: podgon (InvalidCastException)".into()), None => cv.log.push("Object Name: podgon (KeyNotFoundException)".into()) },
                    _ => cv.log.push("Object Name: podgon (InvalidCastException)".into()),
                }
            }
        }
        {
            let before = cv.log.len();
            cv.int_arr(d, "voteInfo", &mut self.vote_info);
            // the try/catch around voteInfo: Console.exception and `voteInfo = new int[0]` (ReadWrite already catches; nothing reaches it)
            let _ = before;
        }
        if self.banned > 0 {
            cv.int_cls(d, "banned_until", &mut self.banned_until);
            cv.string(d, "reason", &mut self.banned_reason);
        }
        // AdjustArraySize(ref suits, 5)
        if self.suits.len() != 5 { self.suits.resize_with(5, || None); }
        let n_weapons = g.weapons.len();
        for j in 0..self.suits.len() {
            let mut slot = self.suits[j].take();
            cv.obj(d, &format!("info{j}"), &mut slot);
            self.suits[j] = slot;
            let mut s = self.suits[j].take().ok_or("NullReferenceException: suits")?;
            let r = (|| -> Result<(), String> {
                let si = s.secondary_index();
                if si != 127 && !self.weapons_states_unlocked(si)? { s.set_secondary_index(0); }
                let pi = s.primary_index();
                if pi != 127 && !self.weapons_states_unlocked(pi)? { s.set_primary_index(127); }
                let si = s.secondary_index();
                if si != 127 && g.weapon_use_type(si)? == crate::enums::weapon_use_type::Primary { s.set_secondary_index(0); }
                let pi = s.primary_index();
                if pi != 127 && g.weapon_use_type(pi)? == crate::enums::weapon_use_type::Secondary { s.set_primary_index(127); }
                Ok(())
            })();
            self.suits[j] = Some(s);
            r?;
            let nw = self.weapons_states.as_ref().map(|w| w.len()).unwrap_or(0).min(n_weapons);
            for k in 0..nw {
                // Utility.IsModableWeapon(type) is false on the dedicated server
                let unlocked = self.wtask_unlocked(k, g)?;
                let s = self.suits[j].as_mut().unwrap();
                if !unlocked && s.get_wtask(k) { s.set_wtask(k, false)?; }
            }
        }
        if !cv.write {
            let idx = self.suit_name_index;
            let ok = usize::try_from(idx).ok().and_then(|i| self.suits.get(i)).ok_or("IndexOutOfRangeException: suitNameIndex")?.as_ref().ok_or("NullReferenceException")?.unlocked;
            if !ok { self.suit_name_index = 0; }
            self.suits[0].as_mut().ok_or("NullReferenceException")?.unlocked = true;
        }
        cv.int_arr(d, "unlockedSets", &mut self.unlocked_sets);
        cv.obj(d, "settings", &mut self.settings);
        self.convert_awards(d, cv)?;
        let lvl = g.get_level(self.current_xp);
        let us = self.unlocked_sets.as_mut().ok_or("NullReferenceException: unlockedSets")?;
        for (m, v) in us.iter_mut().enumerate() { if lvl >= 10 * m as i32 { *v = 1; } }
        // ClanRequestLeft / SetTotalClanRequest / gp_discount: client-side fields, not saved
        cv.bool(d, "is_imported", &mut self.is_profile_transfered);
        cv.int(d, "platform", &mut self.social_net);
        Ok(())
    }

    fn weapons_states_unlocked(&self, i: i32) -> Result<bool, String> {
        let i = usize::try_from(i).map_err(|_| "IndexOutOfRangeException".to_string())?;
        self.weapon_unlocked(i)
    }
    /// `weaponsStates[k].wtaskUnlocked` (`wtaskCurrent >= CurrentWeapon.wtask.count || wtaskCurrent == -77`)
    fn wtask_unlocked(&self, k: usize, g: &Globals) -> Result<bool, String> {
        let w = self.weapons_states.as_ref().and_then(|w| w.get(k)).and_then(|w| w.as_ref()).ok_or("NullReferenceException")?;
        let count = g.weapon_meta.get(k).map(|m| m.wtask_count).unwrap_or(0);
        Ok(w.wtask_current >= count as f32 || w.wtask_current == -77.0)
    }

    /// `OverviewInfo.ConvertAwards`: written as the dictionary (null when never read); read with `JSON.ConvertDict(dict["awards"], ..)`
    fn convert_awards(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        if cv.write {
            let v = match &self.awards {
                None => Jv::Null,
                Some(a) => Jv::Obj(a.iter().map(|(k, v)| (k.clone(), v.as_ref().map(|x| Jv::int_array(x)).unwrap_or(Jv::Null))).collect()),
            };
            d.insert("awards".into(), v); // `dict["awards"] = Awards` or `Add`: either way the key holds it
            return Ok(());
        }
        if self.user_id == crate::cvars::BOT_ID { return Ok(()); }
        let x = d.get("awards").ok_or("KeyNotFoundException: awards")?.clone();
        let parse = |v: &Jv, log: &mut Vec<String>| -> Result<Option<Vec<i32>>, String> {
            match v {
                Jv::Arr(crate::jsonfx::ArrT::Str, items) => {
                    let mut out = Vec::new();
                    for i in items { let s = if let Jv::Str(s) = i { s.as_str() } else { "" }; out.push(jsonfx::parse_int32(s)?); }
                    Ok(Some(out))
                }
                _ => { log.push("error parsing award".into()); Ok(None) }
            }
        };
        match &x {
            // `obj is object[]`: any array of a reference type (array covariance: `string[]`, `Dictionary[]`, `object[]`)
            Jv::Arr(t, items) if !matches!(t, crate::jsonfx::ArrT::Bool | crate::jsonfx::ArrT::Int | crate::jsonfx::ArrT::Long | crate::jsonfx::ArrT::Decimal | crate::jsonfx::ArrT::Double | crate::jsonfx::ArrT::Single) => {
                let mut m = IndexMap::new();
                for (i, it) in items.iter().enumerate() { m.insert(i.to_string(), parse(it, &mut cv.log)?); }
                self.awards = Some(m);
            }
            Jv::Obj(o) => {
                let mut m = IndexMap::new();
                for (k, v) in o { m.insert(k.clone(), parse(v, &mut cv.log)?); }
                self.awards = Some(m);
            }
            _ => cv.log.push("Can't Convert Dict".into()),
        }
        Ok(())
    }

    /// `UserInfo.Convert(dict, isWrite, WPAK_Needed: true)`
    fn convert_wpak(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        let g = cv.ctx.g;
        adjust_size(&mut self.weapons_states, g.weapons.len());
        adjust_size(&mut self.skills_infos, g.skills.len());
        self.achievements_current.resize(g.achievements.len(), 0);
        adjust_size(&mut self.clan_skills_infos, g.clan_skills.len());
        self.server_utc = cv.ctx.server_utc;
        cv.obj_arr(d, "skills", &mut self.skills_infos);
        self.player_class = self.get_player_class();
        cv.obj(d, "contracts", &mut self.contracts_info);
        cv.obj_arr(d, "weapons", &mut self.weapons_states);
        cv.obj_arr(d, "clan_skills", &mut self.clan_skills_infos);
        if cv.write {
            self.old_achievements = Some(self.achievements_current.clone());
            cv.int_arr(d, "achievements", &mut self.old_achievements);
        } else if self.user_id != crate::cvars::BOT_ID {
            cv.int_arr(d, "achievements", &mut self.old_achievements);
            let old = self.old_achievements.as_ref().ok_or("NullReferenceException: old_achievements")?;
            for (j, v) in old.iter().enumerate() { *self.achievements_current.get_mut(j).ok_or("IndexOutOfRangeException: achievementsInfos")? = *v; }
        }
        self.convert_main(d, cv)
    }

    /// `UserInfo.Read(dict, WPAK: true)` (`userStats.Read(dict["stats"])`, `socialInfo.Read(dict["social"])`, then the data;
    /// `_profileLoaded = true` only when nothing threw). Returns the exceptions `ReadWrite` logged.
    pub fn read_dict(&mut self, dict: &Dict, ctx: &ConvCtx) -> Result<Vec<String>, String> {
        let mut cv = Cv::new(false, ctx);
        let mut st = match dict.get("stats") { Some(Jv::Obj(s)) => s.clone(), Some(_) => return Err("InvalidCastException: stats".into()), None => return Err("KeyNotFoundException: stats".into()) };
        self.user_stats.convert(&mut st, &mut cv)?;
        let mut so = match dict.get("social") { Some(Jv::Obj(s)) => s.clone(), Some(Jv::Null) => return Err("NullReferenceException: social".into()), Some(_) => return Err("InvalidCastException: social".into()), None => return Err("KeyNotFoundException: social".into()) };
        let social = self.social.get_or_insert_with(Social::default);
        if social.convert(&mut so, &mut cv).is_err() { *social = Social::default(); }
        let mut data = match dict.get("data") { Some(Jv::Obj(s)) => s.clone(), Some(Jv::Null) => return Err("NullReferenceException: data".into()), Some(_) => return Err("InvalidCastException: data".into()), None => return Err("KeyNotFoundException: data".into()) };
        self.convert_wpak(&mut data, &mut cv)?;
        self.profile_loaded = true;
        Ok(cv.log)
    }

    /// `UserInfo.Read` from text (`ArrayUtility.FromJSON` then `Read`)
    pub fn read(&mut self, text: &str, ctx: &ConvCtx) -> Result<Vec<String>, String> {
        let d = jsonfx::from_json(text)?;
        self.read_dict(&d, ctx)
    }

    /// `UserInfo.ToDict(WPAK: true)`: `{"stats":..,"data":..,"class":playerClass}` (the data is written first)
    pub fn to_dict(&mut self, ctx: &ConvCtx) -> Result<(Dict, Vec<String>), String> {
        let mut cv = Cv::new(true, ctx);
        let mut data = Dict::new();
        self.convert_wpak(&mut data, &mut cv)?;
        let mut st = Dict::new();
        self.user_stats.convert(&mut st, &mut cv)?;
        let mut out = Dict::new();
        out.insert("stats".into(), Jv::Obj(st));
        out.insert("data".into(), Jv::Obj(data));
        out.insert("class".into(), Jv::Int(self.player_class));
        Ok((out, cv.log))
    }

    /// `UserInfo.ToJSON(WPAK: true)`
    pub fn to_json(&mut self, ctx: &ConvCtx) -> Result<String, String> {
        let (d, _) = self.to_dict(ctx)?;
        jsonfx::serialize(&Jv::Obj(d))
    }
}
impl Default for UserInfo { fn default() -> Self { Self::new() } }

/// `Utility.convertFromWeaponSpecific(weaponSpecific)` (Utility.cs:246; destroyer and gunsmith are crossed as in the C#)
pub fn convert_from_weapon_specific(w: i32) -> i32 {
    match w {
        weapon_specific::scout => player_class::scout,
        weapon_specific::storm_trooper => player_class::storm_trooper,
        weapon_specific::sniper => player_class::sniper,
        weapon_specific::destroyer => player_class::gunsmith,
        weapon_specific::gunsmith => player_class::destroyer,
        weapon_specific::careerist => player_class::careerist,
        128 => player_class::sniper,
        _ => player_class::none,
    }
}

/// `Main.UserInfo.socialID` on the match server: it has no account (remastered design: `X-Server-Key`, no login), so its
/// `Main.UserInfo` is a fresh `UserInfo` with `socialID = string.Empty`
pub const MAIN_SOCIAL_ID: &str = "";
