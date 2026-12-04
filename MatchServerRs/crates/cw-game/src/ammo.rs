//! `BaseAmmunitions` / `ServerAmmunitions` (BaseAmmunitions.cs, ServerAmmunitions.cs), the weapon input of `BaseNetPlayer`
//! (`UpdateInput`, `ChangeAim`, `UpdateFireInput`, `UpdateReload`, `SendAdditionalReload`), `ServerNetPlayer.PlayerHit` / `Kill`
//! and the kill counting of `Stats` (`StartStreak`, `EndStreak`, `Kill`, `SafeKill`, `Suicide`).
//!
//! The ammunition component is part of the `server_player` pool item ([`PlayerSlot`]): `OnPoolDespawn` (BaseAmmunitions.cs:96-131)
//! resets only some fields (`GrenadeTimer`, `grenadeTime`, `lastSupport`, `tmpWeapon`, `ForcedChangeAimMode`, ... keep the last
//! user's values), and the `DamageX` components of the hit bones live there too.
//!
//! The entities `GrenadeLaunch`, `OnMortarStrike` and `OnSupportFire` spawn (`server_grenade` / `server_marker`) are entities.rs.
//! Not here yet: `Stats.Exp` and its callers (HOOK(phase 11): experience, kill streak RPCs' experience, weapon mastering),
//! `BestWeaponStatistic`, Wtasks / Achievements / Contracts (Phase 11), `BotManager` callbacks (Phase 12), the Target
//! Designation `StopBeacon` in `Kill` is target_designation.rs.
use crate::enums::{skills, weapon_nature, weapons};
use crate::lang::Str;
use crate::globals::{MODE_DEATHMATCH, MODE_TEAM_ELIMINATION, RELOAD_OLD_SYNCHRONOUS};
use crate::movement::{buffs, ukey};
use crate::player::{DamageByWeapon, PlayerKey};
use crate::weapon::{equiped, BaseWeapon, FireType, Invoker, SkillCtx, WeaponCtx};
use crate::world::{BackendApi, World};
use cw_anim::hitbody::{HitBone, MATERIAL_NAME};
use cw_math::{Quaternion, Vector3};
use cw_net::Transport;
use cw_wire::serializables::AmmoState;
use cw_wire::Arg;

/// `CVars.g_grenadeTimeout` (CVars.cs:232)
pub const G_GRENADE_TIMEOUT: f32 = 1.5;
/// `CVars.pl_marker_idle_to_out` (CVars.cs:331)
pub const PL_MARKER_IDLE_TO_OUT: f32 = 0.8;
/// `CVars.pl_marker_out_to_idle` (CVars.cs:334)
pub const PL_MARKER_OUT_TO_IDLE: f32 = 0.8;
/// `CVars.pl_marker_idle_to_charge` (CVars.cs:337)
pub const PL_MARKER_IDLE_TO_CHARGE: f32 = 1.5;
/// `CVars.pl_marker_charge_to_out` (CVars.cs:340)
pub const PL_MARKER_CHARGE_TO_OUT: f32 = 0.8;
/// `CVars.p_interpolateTime` (CVars.cs:358)
pub const P_INTERPOLATE_TIME: f32 = 0.2;
/// `CVars.g_friendlyfire` (CVars.cs:175)
pub const G_FRIENDLYFIRE: bool = false;
/// `CVars.f_bigrigs` (CVars.cs:296; only the `bigrigs` console function sets it)
pub const F_BIGRIGS: bool = false;
/// `CVars.IsAimTest` (CVars.cs:68)
pub const IS_AIM_TEST: bool = false;
/// `Main.UserInfo.settings.binds.holdAim`: the server's own settings keep the default (UserBinds.cs:73)
pub const HOLD_AIM: bool = false;
/// the `server_weapon` / `server_player` pools of `server_add` (16 / 32 items)
pub const SERVER_WEAPON_POOL_SIZE: usize = 16;
pub const SERVER_PLAYER_POOL_SIZE: usize = 32;

/// `ArmstreakEnum` (ArmstreakEnum.cs)
pub mod armstreak { pub const NONE: i32 = -1; pub const MORTAR: i32 = 0; pub const SONAR: i32 = 1; pub const GRENADE: i32 = 2; }
/// `KillStreakEnum` (KillStreakEnum.cs)
pub mod kill_streak {
    pub const NONE: i32 = 0; pub const KILL: i32 = 1; pub const HEADSHOT: i32 = 2; pub const DOUBLE_KILL: i32 = 4; pub const TRIPPLE_KILL: i32 = 8;
    pub const LONG_SHOT: i32 = 0x10; pub const GRENADE: i32 = 0x20; pub const RAGE: i32 = 0x40; pub const STORM: i32 = 0x80; pub const SUICIDE: i32 = 0x100;
    pub const ASSIST: i32 = 0x200; pub const PROKILL: i32 = 0x400; pub const DOUBLE_HEADSHOT: i32 = 0x2000; pub const VIPKILL: i32 = 0x4000;
    pub const QUADKILL: i32 = 0x8000; pub const LEGENDARYKILL: i32 = 0x10000;
}

/// The `BaseAmmunitions` / `ServerAmmunitions` component of a `server_player` pool item
#[derive(Clone, Debug)]
pub struct Ammo {
    /// `cPrimary` / `cSecondary` / `tmpWeapon`: `server_weapon` pool indices
    pub c_primary: Option<usize>,
    pub c_secondary: Option<usize>,
    pub tmp_weapon: Option<usize>,
    pub state: AmmoState,
    pub g: Invoker,
    pub support_time: f32,
    pub grenade_time: f32,
    pub attacker_delay: f32,
    pub throw_power_mult: f32,
    pub reload_speed_mult: f32,
    pub accuracy_mult: f32,
    pub ap_ammo: f32,
    pub aim_bonus_mult: f32,
    pub knife_delay: f32,
    pub lod: bool,
    pub use_binocular: bool,
    pub can_use_binocular: bool,
    pub grenade_timer: f32,
    pub last_support: i32,
    pub reload_started: bool,
    pub move_delta: Vector3,
    pub are_transforms_set: bool,
    pub is_move_delta_set: bool,
    pub is_start_aim: bool,
    pub forced_change_aim_mode: bool,
    pub cached_equiped_state: i32,
    pub attack_angles: [f32; 3],
    /// `offset`: the port's Godot-space value (ServerAmmunitions.cs:13, added at runtime)
    pub offset: Vector3,
}

impl Ammo {
    /// the scene's pool item (the prefab's serialized values + the field initializers)
    pub fn new() -> Self {
        let mut state = AmmoState::default();
        state.primary_index = 127;
        state.secondary_index = 127;
        Self {
            c_primary: None, c_secondary: None, tmp_weapon: None, state, g: Invoker::default(), support_time: -1.0, grenade_time: 0.0,
            attacker_delay: 0.0, throw_power_mult: 1.0, reload_speed_mult: 1.0, accuracy_mult: 1.0, ap_ammo: 0.0, aim_bonus_mult: 1.0,
            knife_delay: 0.9, lod: false, use_binocular: false, can_use_binocular: false, grenade_timer: G_GRENADE_TIMEOUT,
            last_support: armstreak::NONE, reload_started: false, move_delta: Vector3::ZERO, are_transforms_set: false, is_move_delta_set: false,
            is_start_aim: false, forced_change_aim_mode: false, cached_equiped_state: equiped::NONE, attack_angles: [0.0, -25.0, 25.0],
            offset: Vector3::new(0.04, 0.0, 0.0),
        }
    }
    /// `OnPoolDespawn` for an item `Pool.Expand` adds (a clone of a free item: no weapons to despawn)
    pub fn reset_on_pool_despawn_pub(&mut self) { self.reset_on_pool_despawn(); }
    /// `ServerAmmunitions.OnPoolDespawn` + `BaseAmmunitions.OnPoolDespawn` after the weapons went back to their pool
    fn reset_on_pool_despawn(&mut self) {
        self.attack_angles = [0.0, -25.0, 25.0];
        self.c_primary = None;
        self.c_secondary = None;
        self.can_use_binocular = false;
        self.use_binocular = false;
        self.state = AmmoState::default();
        self.state.primary_index = 127;
        self.state.secondary_index = 127;
        self.g.clear();
        self.support_time = -1.0;
        self.attacker_delay = 0.0;
        self.throw_power_mult = 1.0;
        self.reload_speed_mult = 1.0;
        self.accuracy_mult = 1.0;
        self.ap_ammo = 0.0;
        self.aim_bonus_mult = 1.0;
        self.knife_delay = 0.9;
        self.lod = false;
    }
    pub fn current_weapon(&self) -> Option<usize> {
        if self.state.equiped == equiped::PRIMARY { return self.c_primary; }
        self.c_secondary
    }
    pub fn weapon_equiped(&self) -> bool { self.state.equiped == equiped::PRIMARY || self.state.equiped == equiped::SECONDARY }
    pub fn is_aim(&self) -> bool { self.state.is_aim || self.is_start_aim }
    /// `ThrowPower` / `HoldTime` / `GrenadeTime`
    pub fn hold_time(&self, now: f32) -> f32 { now - self.support_time }
    /// `ThrowPower`: `Min(now - supportTime, 2) / 2 + 0.3`
    pub fn throw_power(&self, now: f32) -> f32 { cw_math::mathf::min(now - self.support_time, 2.0) / 2.0 + 0.3 }
    pub fn grenade_time_since(&self, now: f32) -> f32 { now - self.grenade_time }
}

/// `DamageX` (DamageX.cs) of one hit bone
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct DamageX { pub x: f32, pub armor: bool }

/// one `server_player` pool item: the ammunition component and the bones' `DamageX`
#[derive(Clone, Debug)]
pub struct PlayerSlot {
    pub ammo: Ammo,
    pub dx: [DamageX; 11],
    /// `DamageX.player` (set at spawn, never cleared)
    pub dx_player: Option<PlayerKey>,
    /// the pooled `server_player` GameObject itself while it is despawned: the next `Spawn()` of this item reactivates it
    /// with the bone transforms, `Animation` states and `AnimationsThird` sums it had (only `HitBody.OnPoolDespawn`
    /// clears its history); `None` before the item's first spawn
    pub obj: PooledObject,
    /// the controller state the pooled object keeps (`MoveController::pool_keep`)
    pub mover_kept: Option<crate::movement::KeptMover>,
}

/// `PlayerSlot.obj`. A copy of a slot (`Pool.Expand` builds new items from the prefab) starts without an object.
#[derive(Default)]
pub struct PooledObject(pub Option<cw_anim::player::PlayerObject>);
impl Clone for PooledObject { fn clone(&self) -> Self { Self(None) } }
impl std::fmt::Debug for PooledObject { fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result { write!(f, "PooledObject({})", if self.0.is_some() { "kept" } else { "none" }) } }

impl PlayerSlot {
    pub fn new(prefab_x: &[f32; 11]) -> Self {
        Self { ammo: Ammo::new(), dx: prefab_x.map(|x| DamageX { x, armor: false }), dx_player: None, obj: PooledObject(None), mover_kept: None }
    }
}

/// `eRaycastHit` of a shot
#[derive(Clone, Debug)]
struct ShotHit {
    distance: f32,
    /// `point` (read only by the `a_grenade` admin test)
    point: Vector3,
    kind: HitKind,
}
#[derive(Clone, Debug)]
enum HitKind {
    /// a player's hit capsule (`MaterialName` "blood", `transform` the bone): pool slot and bone
    Bone { slot: usize, bone: HitBone },
    /// a level collider: `MaterialName`, `transform.tag`
    Level { material: String, tag: String },
}

/// `List.Sort(new eRaycastSorter())`: `a.distance.CompareTo(b.distance)`
fn float_compare_to(a: f32, b: f32) -> i32 {
    if a < b { -1 } else if a > b { 1 } else if a == b { 0 } else if a.is_nan() { if b.is_nan() { 0 } else { -1 } } else { 1 }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    // ================================================================== access
    pub(crate) fn slot_of(&self, k: PlayerKey) -> Option<usize> { self.objs.get(&k).map(|o| o.slot) }
    fn am(&mut self, s: usize) -> &mut Ammo { &mut self.player_pool.items[s].ammo }
    fn amr(&self, s: usize) -> &Ammo { &self.player_pool.items[s].ammo }
    fn wp(&mut self, w: usize) -> &mut BaseWeapon { &mut self.weapon_pool.items[w] }
    fn wpr(&self, w: usize) -> &BaseWeapon { &self.weapon_pool.items[w] }
    /// `CurrentWeapon` (null only before `PrepareWeapon`)
    fn cw(&self, s: usize) -> Option<usize> { self.amr(s).current_weapon() }
    pub(crate) fn reload_scheme(&self) -> i32 { self.globals.reload_scheme }
    /// `Peer.Info.Hardcore` with the hardcore `CVars`
    pub(crate) fn hc(&self) -> crate::weapon::Hc { crate::weapon::Hc::new(self.info.hardcore, &self.globals.cvars) }
    pub(crate) fn is_team_game(&self) -> bool { self.game.as_ref().map(|g| g.mode != MODE_DEATHMATCH).unwrap_or(false) }
    /// `BaseNetPlayer.IsTeam(BaseNetPlayer)`
    pub(crate) fn is_team(&self, a: PlayerKey, b: PlayerKey) -> bool { self.is_team_game() && self.players[a].is_bear() == self.players[b].is_bear() }
    /// `BaseNetPlayer.Immortal`
    pub(crate) fn immortal(&self, k: PlayerKey) -> bool {
        let p = &self.players[k];
        p.immortal_timer.enabled() && p.immortal_timer.elapsed(self.now_f()) < p.immortality_time
    }

    /// what `BaseWeapon` reads from the player and its controller
    pub(crate) fn weapon_ctx(&self, k: PlayerKey) -> WeaponCtx {
        let now = self.now_f();
        let mut c = WeaponCtx { hardcore: self.info.hardcore, hc: self.hc(), buffs: self.players[k].player_info.buffs, now, reload_speed_mult: 1.0, accuracy_mult: 1.0, damage_weapon_reducer: self.g_damage_weapon_reducer, ..Default::default() };
        let Some(o) = self.objs.get(&k) else { return c };
        if let Some(scene) = self.scene.as_ref() {
            c.is_moving = o.mover.is_moving(&scene.physics);
            c.is_grounded = o.mover.is_grounded(&scene.physics);
        }
        c.is_seat = o.mover.state.is_seat;
        c.is_walk = o.mover.state.is_walk;
        let a = self.amr(o.slot);
        c.is_aim = a.is_aim();
        c.reload_speed_mult = a.reload_speed_mult;
        c.accuracy_mult = a.accuracy_mult;
        if let Some(w) = a.current_weapon() { let w = self.wpr(w); c.current_nature = w.weapon_nature; c.current_is_bolt = w.is_bolt; }
        c
    }

    pub(crate) fn skill_ctx(&self, k: PlayerKey) -> SkillCtx {
        let p = &self.players[k];
        SkillCtx { skills_infos: p.player_info.skills_infos.clone(), clan_skills_infos: p.player_info.clan_skills_infos.clone(), clan_tag: p.player_info.clan_tag.clone(),
            player_class: p.player_info.player_class, hardcore: self.info.hardcore, has_info: true }
    }
    /// `playerInfo.skillUnlocked(skill)`
    pub(crate) fn pi_skill(&self, k: PlayerKey, skill: i32) -> bool { self.skill_ctx(k).skill_unlocked(skill) }
    /// `UserInfo.skillUnlocked(skill)`
    pub(crate) fn ui_skill(&self, k: PlayerKey, skill: i32) -> bool { self.players[k].user_info.as_ref().map(|u| u.skill_unlocked(skill as usize)).unwrap_or(false) }

    /// `Ammo.SpeedReducer` (BaseAmmunitions.cs:114-133); 1 without an object
    pub(crate) fn ammo_speed_reducer(&self, k: PlayerKey) -> f32 {
        let Some(s) = self.slot_of(k) else { return 1.0 };
        let a = self.amr(s);
        let mut num = 1.0f32;
        if a.state.is_aim { num = 0.5; }
        if a.state.is_aim && a.state.equiped == equiped::PRIMARY { num *= a.aim_bonus_mult; }
        let Some(w) = a.current_weapon() else { return 1.0 };
        let w = self.wpr(w);
        if w.weapon_nature == weapon_nature::shotgun { return 1.0; }
        w.speed_reducer(self.hc()) * num
    }

    /// `AnimationsThird.Play*` on the player's object
    fn third_play(&mut self, k: PlayerKey, f: impl FnOnce(&cw_anim::third::AnimationsThird, &mut cw_anim::anim::Animation, &cw_anim::third::ThirdState)) {
        let Some(st) = self.third_state(k) else { return };
        let Some(o) = self.objs.get_mut(&k) else { return };
        let obj = &mut o.obj;
        f(&obj.third, &mut obj.anim, &st);
    }

    // ================================================================== spawn / despawn
    /// `ammo.Init(this)` + `ammo.AfterInit()` + `CheckBinoculars()` (BaseNetPlayer.SpawnPlayerObject): `PrepareWeapon` spawns the
    /// `server_weapon` items (`LoadTable`, `AfterInit(repair_info)`), `TakeWeapon` equips the primary if any, `OutIdle`.
    pub(crate) fn ammo_init(&mut self, k: PlayerKey, s: usize) {
        let now = self.now_f();
        self.am(s).g.clear();
        // PrepareWeapon
        let sk = self.skill_ctx(k);
        let (sec_mod, sec_mods, sec_idx, sec_rep) = { let a = &self.amr(s).state; (a.secondary_mod, a.secondary_state.mods.clone(), a.secondary_index, a.secondary_state.repair_info) };
        if let Some(w) = self.weapon_spawn() {
            self.am(s).c_secondary = Some(w);
            let table = std::mem::take(&mut self.globals.weapons);
            let out = { let wp = self.wp(w); wp.lod = true; wp.state.is_mod = sec_mod; wp.state.mods = sec_mods; wp.init(&table, sec_idx, &sk) };
            self.globals.weapons = table;
            for l in out { self.print(l); }
            self.wp(w).after_init(sec_rep, now);
        }
        let (pri_mod, pri_mods, pri_idx, pri_rep) = { let a = &self.amr(s).state; (a.primary_mod, a.primary_state.mods.clone(), a.primary_index, a.primary_state.repair_info) };
        if pri_idx != 127 {
            if let Some(w) = self.weapon_spawn() {
                self.am(s).c_primary = Some(w);
                let table = std::mem::take(&mut self.globals.weapons);
                let out = { let wp = self.wp(w); wp.lod = true; wp.state.is_mod = pri_mod; wp.state.mods = pri_mods; wp.init(&table, pri_idx, &sk) };
                self.globals.weapons = table;
                for l in out { self.print(l); }
                self.wp(w).after_init(pri_rep, now);
            }
        }
        // TakeWeapon
        let a = self.am(s);
        if a.c_secondary.is_some() { a.state.equiped = equiped::SECONDARY; }
        if a.c_primary.is_some() { a.state.equiped = equiped::PRIMARY; }
        a.are_transforms_set = false;
        a.is_move_delta_set = false;
        a.is_start_aim = false;
        // AfterInit
        self.ammo_out_idle(s);
        // CheckBinoculars
        let pc = self.players[k].player_info.player_class;
        if pc == crate::enums::player_class::scout && self.skill_ctx(k).clan_skill_unlocked(crate::enums::cl_skills::cl_scout2) { self.am(s).can_use_binocular = true; }
    }

    /// `PoolManager.Instance["server_weapon"].Spawn()`
    fn weapon_spawn(&mut self) -> Option<usize> {
        match self.weapon_pool.spawn(BaseWeapon::on_pool_despawn) {
            Ok(i) => Some(i),
            Err(e) => { self.print(format!("[cw] exception: {e}")); None }
        }
    }

    /// the `server_player` item goes back to its pool: `BaseAmmunitions.OnPoolDespawn` (the weapons go back first)
    pub(crate) fn player_slot_despawn(&mut self, s: usize) {
        let (p, sec) = (self.amr(s).c_primary, self.amr(s).c_secondary);
        if let Some(w) = p { self.weapon_pool.despawn(w, BaseWeapon::on_pool_despawn); }
        if let Some(w) = sec { self.weapon_pool.despawn(w, BaseWeapon::on_pool_despawn); }
        self.player_pool.despawn(s, |it| it.ammo.reset_on_pool_despawn());
    }

    // ================================================================== Tick / LateUpdate
    /// `ammo.Tick(dt)` (BaseAmmunitions.cs:166-180)
    pub(crate) fn ammo_tick(&mut self, k: PlayerKey, dt: f32) {
        let Some(s) = self.slot_of(k) else { return };
        if let Some(w) = self.amr(s).c_primary {
            let c = self.weapon_ctx(k);
            self.wp(w).tick(dt, &c);
            let st = self.wpr(w).state.clone();
            self.am(s).state.primary_state = st;
        }
        if let Some(w) = self.amr(s).c_secondary {
            let c = self.weapon_ctx(k);
            self.wp(w).tick(dt, &c);
            let st = self.wpr(w).state.clone();
            self.am(s).state.secondary_state = st;
        }
        // G.Tick(dt)
        self.am(s).g.decrement(dt);
        loop {
            // the component is despawned by a call (G.Clear, mono = null): the loop ends
            if self.slot_of(k) != Some(s) { return; }
            let Some((j, name)) = self.amr(s).g.next_due() else { break };
            if !self.ammo_call(k, s, &name) { return; }
            if self.slot_of(k) != Some(s) { return; }
            self.am(s).g.remove_at(j);
        }
        let g = self.amr(s).g.state.clone();
        self.am(s).state.g = g;
    }

    /// the method an ammunition `Invoke` calls by name (`Type.GetMethod(name)` on `ServerAmmunitions`). false: no such method
    /// (`method.Invoke` on null throws out of Tick)
    fn ammo_call(&mut self, k: PlayerKey, s: usize, name: &str) -> bool {
        match name {
            "AfterAimIdle" | "AfterIdleOut" | "AfterOutIdle" | "SupportLight" | "AfterSupport" => {}
            "AfterIdleAim" => self.am(s).state.is_aim = true,
            "OutIdle" | "AfterGrenade" | "AfterKnife" | "AfterToggleIdleOut" => self.ammo_out_idle(s),
            "IdleOut" => self.ammo_idle_out(s),
            "Toggle" => self.ammo_toggle(k, s),
            "Reload" => self.ammo_reload(k, s),
            "AfterReload" | "AfterReloadEnd" => { if self.reload_scheme() != RELOAD_OLD_SYNCHRONOUS { self.am(s).state.server_reload_start = false; } }
            "AfterReloadStart" => self.ammo_after_reload_start(k, s),
            "InsertClip" => self.ammo_insert_clip(k, s),
            "GrenadeLaunch" => self.grenade_launch(k, s),
            "KnifeAttack" => self.single_attack(k, s, weapon_nature::knife),
            "MortarStrike" => self.ammo_mortar_strike(k, s),
            "Support" => self.ammo_support(k, s),
            "SupportOutIdle" => self.ammo_support_out_idle(s),
            "Binoculars" => self.ammo_binoculars(k, s),
            "AfterBinocularsIdleOut" => {
                let a = self.am(s);
                a.state.pre_support_equiped = a.state.equiped;
                a.state.equiped = equiped::VISOR;
                a.use_binocular = true;
                self.ammo_out_idle(s);
            }
            _ => { self.print(format!("[cw] exception: Invoker: no method {name}")); return false; }
        }
        true
    }

    /// `ammo.CallLateUpdate()`: the weapons' (empty on the server), then the stale `tmpWeapon` (BaseAmmunitions.cs:182-196)
    pub(crate) fn ammo_call_late_update(&mut self, k: PlayerKey) {
        let Some(s) = self.slot_of(k) else { return };
        if let Some(t) = self.amr(s).tmp_weapon {
            if Some(t) != self.cw(s) {
                // `(bool)tmpWeapon` is true for a despawned pool item: it may belong to another player by now
                self.wp(t).cancel_post_reload();
                self.am(s).tmp_weapon = None;
            }
        }
    }

    // ================================================================== state machine
    fn ammo_always_group(&self, s: usize) -> bool {
        let a = self.amr(s);
        let g = &a.g;
        ["AfterAimIdle", "AfterIdleAim", "OutIdle", "IdleOut", "AfterIdleOut", "AfterOutIdle", "Toggle", "AfterToggleIdleOut", "Reload", "AfterReload",
         "AfterReloadStart", "AfterReloadEnd", "AfterGrenade", "AfterKnife", "Support", "MortarStrike", "SupportOutIdle", "AfterSupport"].iter().any(|n| g.is_invoking(n))
            || (a.weapon_equiped() && a.current_weapon().map(|w| self.wpr(w).always_group()).unwrap_or(false))
    }
    fn ammo_breakable_group(&self, s: usize) -> bool {
        let g = &self.amr(s).g;
        ["AfterAimIdle", "AfterIdleAim", "OutIdle", "IdleOut", "AfterIdleOut", "AfterOutIdle", "Toggle", "AfterToggleIdleOut", "AfterGrenade", "AfterKnife",
         "Support", "MortarStrike", "SupportOutIdle", "AfterSupport"].iter().any(|n| g.is_invoking(n))
    }

    /// `IdleOut()`
    fn ammo_idle_out(&mut self, s: usize) {
        let t = if self.amr(s).weapon_equiped() { self.cw(s).map(|w| self.wpr(w).idle_out()).unwrap_or(1.0) } else { self.globals.cvars.pl_marker_idle_to_out };
        self.am(s).g.invoke("AfterIdleOut", t);
    }
    /// `OutIdle()`
    fn ammo_out_idle(&mut self, s: usize) {
        let t = if !self.amr(s).weapon_equiped() { self.globals.cvars.pl_marker_out_to_idle } else { self.cw(s).map(|w| self.wpr(w).out_idle()).unwrap_or(0.0) };
        self.am(s).g.invoke("AfterOutIdle", t);
    }
    /// `Cancel()`
    fn ammo_cancel(&mut self, s: usize) {
        self.am(s).use_binocular = false;
        self.am(s).g.cancel_all();
        if let Some(w) = self.amr(s).c_secondary { self.wp(w).cancel(); }
        if let Some(w) = self.amr(s).c_primary { self.wp(w).cancel(); }
    }
    fn right_click_hide(&mut self, k: PlayerKey) { let now = self.now_f(); self.players[k].right_click.hide(0.5, 0.0, now); }


    /// `SetMoveDelta()`: `StringToMods` of the current weapon's mods (the server has no mod table: ids are skipped, a token that
    /// is not a number logs "Cant parse"), no optic so `MoveDelta` stays; `_isMoveDeltaSet = true`
    fn ammo_set_move_delta(&mut self, s: usize) {
        let mods = {
            let a = self.amr(s);
            let primary = a.current_weapon().map(|w| self.wpr(w).is_primary()).unwrap_or(false);
            if !primary { a.state.secondary_state.mods.clone() } else { a.state.primary_state.mods.clone() }
        };
        for l in string_to_mods_log(&mods) { self.print(l); }
        self.am(s).is_move_delta_set = true;
    }

    // ================================================================== aim
    /// `ChangeAimMode(changeByInput)`
    pub(crate) fn ammo_change_aim_mode(&mut self, s: usize, change_by_input: bool) {
        if self.amr(s).forced_change_aim_mode && change_by_input && HOLD_AIM { return; }
        if !change_by_input && HOLD_AIM { self.am(s).forced_change_aim_mode = true; }
        if self.ammo_always_group(s) || self.amr(s).g.is_invoking("InsertClip") { return; }
        // the aim curves (`aimGNAME`, `aimWeapGNAME`) read `CurrentWeapon.AimIdleTime`
        let Some(w) = self.cw(s) else { self.print("[cw] exception: ChangeAimMode: NullReferenceException"); return };
        let (modable, aim_idle, idle_aim) = { let w = self.wpr(w); (w.is_modable(), w.aim_idle_time(), w.idle_aim_time()) };
        if modable {
            let is_aim_test = self.globals.cvars.is_aim_test;
            let a = self.am(s);
            if a.state.is_aim {
                a.g.invoke("AfterAimIdle", aim_idle);
                a.state.is_aim = false;
                a.is_start_aim = false;
                return;
            }
            // SetTransforms: a ClientNetPlayer only
            if !is_aim_test && !a.is_move_delta_set { self.ammo_set_move_delta(s); }
            let a = self.am(s);
            a.g.invoke("AfterIdleAim", idle_aim);
            a.is_start_aim = true;
        } else {
            let a = self.am(s);
            if a.state.is_aim {
                a.g.invoke("AfterAimIdle", aim_idle);
                a.state.is_aim = false;
            } else {
                a.g.invoke("AfterIdleAim", idle_aim);
            }
        }
    }

    /// `AutoChangeAimMode(isAim)` (`ServerNetPlayer.Recieve`: the client's aim bit)
    pub(crate) fn ammo_auto_change_aim_mode(&mut self, s: usize, is_aim: bool) {
        if self.ammo_always_group(s) || self.amr(s).g.is_invoking("InsertClip") { return; }
        let Some(w) = self.cw(s) else { self.print("[cw] exception: AutoChangeAimMode: NullReferenceException"); return };
        let (modable, aim_idle, idle_aim) = { let w = self.wpr(w); (w.is_modable(), w.aim_idle_time(), w.idle_aim_time()) };
        if modable {
            if is_aim {
                if !self.amr(s).state.is_aim {
                    if !self.globals.cvars.is_aim_test && !self.amr(s).is_move_delta_set { self.ammo_set_move_delta(s); }
                    self.am(s).g.invoke("AfterIdleAim", idle_aim);
                }
            } else if self.amr(s).state.is_aim {
                let a = self.am(s);
                a.g.invoke("AfterAimIdle", aim_idle);
                a.state.is_aim = false;
            }
        } else if is_aim {
            if !self.amr(s).state.is_aim { self.am(s).g.invoke("AfterIdleAim", idle_aim); }
        } else if self.amr(s).state.is_aim {
            let a = self.am(s);
            a.g.invoke("AfterAimIdle", aim_idle);
            a.state.is_aim = false;
        }
    }

    /// `BreakReload()`
    pub(crate) fn ammo_break_reload(&mut self, s: usize) { self.am(s).g.cancel("AfterReload"); }

    /// `rightClick.Hide(0.5f, 0f); ChangeAimMode(); G.Invoke(name, CurrentWeapon.AimIdleTime * 1.05f)`
    fn ammo_unaim_then(&mut self, k: PlayerKey, s: usize, name: &str) {
        self.right_click_hide(k);
        self.ammo_change_aim_mode(s, false);
        let t = self.cw(s).map(|w| self.wpr(w).aim_idle_time()).unwrap_or(0.0) * 1.05;
        self.am(s).g.invoke(name, t);
    }

    // ================================================================== weapon switching
    /// `ServerAmmunitions.Toggle()`
    fn ammo_toggle(&mut self, k: PlayerKey, s: usize) {
        if self.ammo_breakable_group(s) || self.amr(s).state.support_ready || self.amr(s).use_binocular { return; }
        if !self.amr(s).weapon_equiped() {
            let a = self.am(s);
            a.state.equiped = a.state.pre_support_equiped;
            if a.state.equiped == equiped::NONE { a.state.equiped = equiped::SECONDARY; }
            a.last_support = armstreak::NONE;
            self.ammo_cancel(s);
            self.ammo_out_idle(s);
            return;
        }
        let a = self.amr(s);
        if (a.state.equiped == equiped::SECONDARY && a.c_primary.is_none()) || (a.state.equiped == equiped::PRIMARY && a.c_secondary.is_none()) { return; }
        self.ammo_cancel(s);
        if self.amr(s).state.is_aim { self.ammo_unaim_then(k, s, "Toggle"); return; }
        self.ammo_idle_out(s);
        let t = self.cw(s).map(|w| self.wpr(w).idle_out()).unwrap_or(0.0);
        self.am(s).g.invoke("AfterToggleIdleOut", t);
        if self.amr(s).weapon_equiped() {
            let oi = self.cw(s).map(|w| self.wpr(w).out_idle()).unwrap_or(0.0);
            self.third_play(k, |th, anim, st| th.play_idle_out(anim, st, oi));
        }
    }

    /// `ToggleTo(newState)` (BaseAmmunitions; the server's `AfterToggleIdleOut` does not restore `_cachedEquipedState`: `equiped`
    /// stays `none` until the client's `playerState` sets it)
    fn ammo_toggle_to(&mut self, k: PlayerKey, s: usize, new_state: i32) {
        let Some(w) = self.cw(s) else { self.print("[cw] exception: ToggleTo: NullReferenceException"); return };
        let (bolt, need_reload) = { let w = self.wpr(w); (w.is_bolt, w.state.need_reload) };
        if bolt && self.amr(s).is_aim() && need_reload {
            self.right_click_hide(k);
            self.ammo_change_aim_mode(s, false);
            return;
        }
        let a = self.amr(s);
        if !self.ammo_breakable_group(s) && !a.state.support_ready && !a.use_binocular && !a.g.is_invoking("Toggle") && a.state.equiped != new_state
            && (new_state != equiped::SECONDARY || a.c_secondary.is_some()) && (new_state != equiped::PRIMARY || a.c_primary.is_some())
        {
            self.ammo_cancel(s);
            if self.amr(s).state.is_aim { self.ammo_unaim_then(k, s, "Toggle"); return; }
            self.ammo_idle_out(s);
            let t = self.cw(s).map(|w| self.wpr(w).idle_out()).unwrap_or(0.0);
            let a = self.am(s);
            a.g.invoke("AfterToggleIdleOut", t);
            a.cached_equiped_state = new_state;
            a.state.equiped = equiped::NONE;
            a.is_move_delta_set = false;
            a.are_transforms_set = false;
        }
    }

    /// `ServerAmmunitions.Binoculars()`
    fn ammo_binoculars(&mut self, k: PlayerKey, s: usize) {
        let a = self.amr(s);
        if self.ammo_breakable_group(s) || !a.can_use_binocular || a.state.support_ready || a.state.equiped == equiped::MARKER { return; }
        if a.use_binocular {
            let a = self.am(s);
            a.state.equiped = a.state.pre_support_equiped;
            if a.state.equiped == equiped::NONE { a.state.equiped = equiped::SECONDARY; }
            a.use_binocular = false;
            self.ammo_out_idle(s);
        } else if a.state.is_aim {
            self.ammo_unaim_then(k, s, "Binoculars");
        } else {
            self.ammo_idle_out(s);
            let t = self.cw(s).map(|w| self.wpr(w).idle_out()).unwrap_or(0.0);
            self.am(s).g.invoke("AfterBinocularsIdleOut", t);
        }
    }

    // ================================================================== support (mortar / sonar)
    /// `MortarStrike()` / `Support()`
    fn ammo_support_start(&mut self, k: PlayerKey, s: usize, mortar: bool) {
        let has = if mortar { self.players[k].player_info.has_mortar } else { self.players[k].player_info.has_sonar };
        let a = self.amr(s);
        if self.ammo_breakable_group(s) || a.state.support_ready || a.state.equiped == equiped::MARKER || !has { return; }
        self.am(s).state.support_ready = false;
        self.ammo_cancel(s);
        if self.amr(s).state.is_aim { self.ammo_unaim_then(k, s, if mortar { "MortarStrike" } else { "Support" }); return; }
        self.am(s).last_support = if mortar { armstreak::MORTAR } else { armstreak::SONAR };
        self.ammo_idle_out(s);
        let t = self.globals.cvars.pl_marker_out_to_idle;
        self.am(s).g.invoke("SupportOutIdle", t);
    }
    fn ammo_mortar_strike(&mut self, k: PlayerKey, s: usize) { self.ammo_support_start(k, s, true); }
    fn ammo_support(&mut self, k: PlayerKey, s: usize) { self.ammo_support_start(k, s, false); }

    /// `SupportOutIdle()`
    fn ammo_support_out_idle(&mut self, s: usize) {
        let a = self.am(s);
        a.state.pre_support_equiped = a.state.equiped;
        if a.state.pre_support_equiped == equiped::MARKER || a.state.pre_support_equiped == equiped::NONE { a.state.pre_support_equiped = equiped::SECONDARY; }
        a.state.equiped = equiped::MARKER;
        self.ammo_out_idle(s);
    }

    /// `SupportAim()`
    fn ammo_support_aim(&mut self, s: usize) {
        let now = self.now_f();
        let idle_to_charge = self.globals.cvars.pl_marker_idle_to_charge;
        let a = self.am(s);
        if !a.state.support_ready {
            a.state.support_ready = true;
            a.g.invoke("SupportLight", idle_to_charge * 0.4);
            a.support_time = now;
        }
    }

    /// `SupportFire()`: `OnMortarStrike` / `OnSupportFire` spawn the `server_marker` entity and use up the streak
    fn ammo_support_fire(&mut self, k: PlayerKey, s: usize) {
        if !self.amr(s).state.support_ready { return; }
        let a = self.am(s);
        a.state.support_ready = false;
        a.state.equiped = a.state.pre_support_equiped;
        if a.state.equiped == equiped::NONE || a.state.equiped == equiped::MARKER { a.state.equiped = equiped::SECONDARY; }
        self.ammo_cancel(s);
        let charge_to_out = self.globals.cvars.pl_marker_charge_to_out;
        let a = self.am(s);
        a.g.invoke("OutIdle", charge_to_out);
        a.g.invoke("AfterSupport", charge_to_out);
        let last = a.last_support;
        if self.players[k].player_info.has_mortar && last == armstreak::MORTAR {
            let power = self.amr(s).throw_power(self.now_f());
            self.marker_launch(k, crate::entities::entity_type::MORTAR, power);
            self.players[k].player_info.has_mortar = false;
        }
        if self.players[k].player_info.has_sonar && last == armstreak::SONAR {
            let power = self.amr(s).throw_power(self.now_f());
            self.marker_launch(k, crate::entities::entity_type::SONAR, power);
            self.players[k].player_info.has_sonar = false;
        }
    }

    // ================================================================== grenade / knife
    /// `ServerAmmunitions.Grenade()` (unlike the base it does not reset `GrenadeTimer`)
    fn ammo_grenade(&mut self, k: PlayerKey, s: usize) {
        let a = self.amr(s);
        if self.ammo_breakable_group(s) || a.state.support_ready || a.use_binocular || a.g.is_invoking("AfterAimIdle") || a.state.grenade_count == 0 { return; }
        let a = self.am(s);
        a.state.grenade_count -= 1;
        a.state.is_aim = false;
        a.is_start_aim = false;
        self.ammo_cancel(s);
        self.am(s).g.invoke("AfterGrenade", 0.85);
        // OnGrenade
        self.third_play(k, |th, anim, st| th.play_grenade(anim, st, 0.4));
        self.am(s).g.invoke("GrenadeLaunch", 0.0);
        let now = self.now_f();
        self.am(s).grenade_time = now;
    }

    /// `ServerAmmunitions.Knife()` -> `BaseAmmunitions.Knife()`, then `PlayKnife(KnifeDelay)`
    fn ammo_knife(&mut self, k: PlayerKey, s: usize) {
        let a = self.amr(s);
        if self.ammo_breakable_group(s) || a.state.support_ready || a.use_binocular { return; }
        self.ammo_cancel(s);
        let a = self.am(s);
        a.state.is_aim = false;
        a.is_start_aim = false;
        let d = a.knife_delay;
        a.g.invoke("KnifeAttack", d / 3.0);
        a.g.invoke("AfterKnife", d);
        self.third_play(k, |th, anim, st| th.play_knife(anim, st, d));
    }

    // ================================================================== reload
    /// `CurrentWeapon.ReloadTime` (`reloadSpeed`)
    fn reload_time(&self, s: usize, w: usize) -> f32 { self.wpr(w).reload_speed(self.amr(s).reload_speed_mult) }

    /// the reload start shared by `Reload` and `ServerReload`: pump / shotgun / magazine
    fn ammo_start_reload(&mut self, k: PlayerKey, s: usize, w: usize, server: bool) {
        let (pomp, sg) = { let w = self.wpr(w); (w.pompovik, w.use_shotgun_reload) };
        let rt = self.reload_time(s, w);
        if pomp || sg {
            if self.wpr(w).pompovik_reload() {
                self.third_play(k, |th, anim, st| th.play_reload(anim, st, rt));
                self.am(s).g.invoke("AfterReloadStart", if pomp { 1.0 } else { 2.3 });
            }
        } else {
            let mult = self.amr(s).reload_speed_mult;
            let ok = if server { self.wp(w).server_reload(mult) } else { self.wp(w).reload(mult) };
            if ok {
                self.third_play(k, |th, anim, st| th.play_reload(anim, st, rt));
                let a = self.am(s);
                a.g.invoke("AfterReload", rt);
                a.tmp_weapon = Some(w);
            }
        }
    }

    /// `Reload()`
    fn ammo_reload(&mut self, k: PlayerKey, s: usize) {
        // UpdateAllInterface (a ServerAmmunitions with a non-Old scheme): the client's
        if self.ammo_always_group(s) { return; }
        if !self.amr(s).weapon_equiped() { return; }
        let Some(w) = self.cw(s) else { return };
        if self.wpr(w).empty() || self.wpr(w).state.clips == self.wpr(w).mag_size { return; }
        if self.amr(s).state.is_aim { self.ammo_unaim_then(k, s, "Reload"); return; }
        self.ammo_cancel(s);
        self.ammo_start_reload(k, s, w, false);
    }

    /// `ServerReload()` (the `ServerReload` RPC)
    pub(crate) fn ammo_server_reload(&mut self, k: PlayerKey, s: usize) {
        if !self.amr(s).weapon_equiped() { return; }
        let Some(w) = self.cw(s) else { return };
        if self.wpr(w).empty() || self.wpr(w).state.clips == self.wpr(w).mag_size { return; }
        if self.amr(s).state.is_aim {
            self.right_click_hide(k);
            self.ammo_change_aim_mode(s, false);
            return;
        }
        self.ammo_start_reload(k, s, w, true);
        if self.reload_scheme() != RELOAD_OLD_SYNCHRONOUS { self.am(s).state.server_reload_start = true; }
    }

    /// `AfterReloadStart()`
    fn ammo_after_reload_start(&mut self, _k: PlayerKey, s: usize) {
        if self.reload_scheme() != RELOAD_OLD_SYNCHRONOUS { self.am(s).state.server_reload_start = false; }
        let Some(w) = self.cw(s) else { self.print("[cw] exception: AfterReloadStart: NullReferenceException"); return };
        self.wp(w).reload_start();
        let rt = self.reload_time(s, w);
        if self.wp(w).can_insert_clip() {
            self.am(s).g.invoke("InsertClip", rt / 4.0);
        } else {
            // ReloadEnd(): nothing on the server
            let sg = self.wpr(w).use_shotgun_reload;
            self.am(s).g.invoke("AfterReloadEnd", if !sg { 1.0 } else { 2.0 });
        }
    }

    /// `InsertClip()`
    fn ammo_insert_clip(&mut self, _k: PlayerKey, s: usize) {
        let Some(w) = self.cw(s) else { self.print("[cw] exception: InsertClip: NullReferenceException"); return };
        self.wp(w).insert_clip();
        let rt = self.reload_time(s, w);
        if self.wp(w).can_insert_clip() {
            self.am(s).g.invoke("InsertClip", rt / 4.0);
            return;
        }
        // `string.Concat(this, " ReloadEnd")`: the component's name is the pool item's ("server_player")
        self.print("server_player ReloadEnd");
        self.am(s).g.invoke("AfterReloadEnd", 1.0);
    }

    // ================================================================== input
    /// `BaseNetPlayer.UpdateInput()`
    pub(crate) fn player_update_input(&mut self, k: PlayerKey) {
        let Some(s) = self.slot_of(k) else { return };
        let dt = self.time.delta_time();
        self.am(s).grenade_timer -= dt;
        if self.amr(s).state.equiped != equiped::VISOR { self.item_in_hands_toggle(k, s); }
        let inp = self.players[k].u_input.clone();
        if inp.get_key_up(ukey::CLAN_SPECIAL_ABILITY) {
            self.ammo_binoculars(k, s);
            // SwitchOptic(): the client's
        }
        if inp.get_key_down(ukey::PRIMARY_WEAPON) { self.ammo_toggle_to(k, s, equiped::PRIMARY); }
        if inp.get_key_down(ukey::SECONDARY_WEAPON) { self.ammo_toggle_to(k, s, equiped::SECONDARY); }
        if self.amr(s).weapon_equiped() {
            self.update_equiped_weapon(k, s);
        } else if self.amr(s).state.equiped == equiped::MARKER {
            if inp.get_key_down(ukey::FIRE) { self.ammo_support_aim(s); }
            let now = self.now_f();
            if inp.get_key_up(ukey::FIRE) && self.amr(s).hold_time(now) > 0.25 { self.ammo_support_fire(k, s); }
        }
    }

    /// `ItemInHandsToggle()`
    fn item_in_hands_toggle(&mut self, k: PlayerKey, s: usize) {
        let inp = self.players[k].u_input.clone();
        if inp.get_key_down(ukey::SONAR) { self.ammo_support(k, s); }
        if inp.get_key_down(ukey::MORTAR) { self.ammo_mortar_strike(k, s); }
        if inp.get_key_down(ukey::KNIFE) { self.ammo_knife(k, s); }
        if inp.get_key_up(ukey::GRENADE) && self.amr(s).grenade_timer <= 0.0 { self.ammo_grenade(k, s); }
        if inp.get_key(ukey::TOGGLE) {
            let to = if self.amr(s).state.equiped == equiped::SECONDARY { equiped::PRIMARY } else { equiped::SECONDARY };
            self.ammo_toggle_to(k, s, to);
        }
    }

    /// `UpdateEquipedWeapon()`
    fn update_equiped_weapon(&mut self, k: PlayerKey, s: usize) {
        self.change_aim(k, s);
        let inp = self.players[k].u_input.clone();
        if inp.get_key_down(ukey::AUTO) { self.switch_fire_mode(s); }
        if !inp.get_key(ukey::RADIO) { self.update_fire_input(k, s); }
        self.update_reload(k, s);
    }

    /// `BaseNetPlayer.ChangeAim()` (`holdAim` is the server's own setting: false)
    fn change_aim(&mut self, k: PlayerKey, s: usize) {
        let hold_aim = HOLD_AIM;
        let inp = self.players[k].u_input.clone();
        let now = self.now_f();
        if self.amr(s).is_aim() {
            if !self.players[k].get_time {
                self.players[k].c_time = now;
                self.players[k].get_time = true;
            }
            if self.pi_skill(k, skills::conc) && self.amr(s).state.equiped == equiped::PRIMARY && self.players[k].c_time + 0.2 < now {
                let p = &mut self.players[k];
                if inp.get_key(ukey::AIM) {
                    if !p.right_click.visible(now) { p.right_click.show(0.5, 0.0, now); }
                } else {
                    p.right_click.hide(0.5, 0.0, now);
                }
                if (inp.get_key_up(ukey::AIM) && self.players[k].right_click.visibility_clean(now) < 0.5) || (hold_aim && !inp.get_key(ukey::AIM)) {
                    self.ammo_change_aim_mode(s, true);
                }
            } else if inp.get_key_down(ukey::AIM) || (hold_aim && !inp.get_key(ukey::AIM)) {
                self.ammo_change_aim_mode(s, true);
            }
        } else {
            if inp.get_key_down(ukey::AIM) && hold_aim { self.am(s).forced_change_aim_mode = false; }
            if inp.get_key_down(ukey::AIM) || (hold_aim && inp.get_key(ukey::AIM)) {
                self.ammo_change_aim_mode(s, true);
                self.players[k].get_time = false;
            }
        }
    }

    /// `SwitchFireMode()`
    fn switch_fire_mode(&mut self, s: usize) {
        let Some(w) = self.cw(s) else { return };
        let w = self.wp(w);
        if w.weapon_nature == weapon_nature::shotgun && w.can_duplet { w.duplet = !w.duplet; }
        else if w.auto { w.state.single_shot = !w.state.single_shot; }
    }

    /// `UpdateFireInput()` (`_shotTimer` is a `GameTime` timer)
    fn update_fire_input(&mut self, k: PlayerKey, s: usize) {
        let Some(w) = self.cw(s) else { return };
        let inp = self.players[k].u_input.clone();
        let t = self.time.time;
        let (abakan, single) = { let w = self.wpr(w); (w.is_abakan(), w.state.single_shot) };
        if abakan {
            let first = self.wpr(w).abakan_first_shot;
            if single || (first && !self.players[k].shot_timer.is_started()) {
                if inp.get_key_down(ukey::FIRE) {
                    self.ammo_fire(k, s);
                    if !self.wpr(w).state.single_shot {
                        self.players[k].shot_timer.start(t);
                        self.wp(w).abakan_first_shot = false;
                    }
                }
            } else if self.players[k].shot_timer.is_started() {
                if inp.get_key(ukey::FIRE) && self.players[k].shot_timer.time(t) > 0.15 {
                    self.ammo_fire(k, s);
                } else if inp.get_key_up(ukey::FIRE) {
                    self.players[k].shot_timer.stop();
                    self.wp(w).abakan_first_shot = true;
                }
            }
        } else if single {
            if inp.get_key_down(ukey::FIRE) { self.ammo_fire(k, s); }
        } else if inp.get_key(ukey::FIRE) {
            self.ammo_fire(k, s);
        }
    }

    /// `UpdateReload()` + `SendAdditionalReload()`
    fn update_reload(&mut self, k: PlayerKey, s: usize) {
        let now = self.now_f();
        let t = self.time.time;
        if self.players[k].u_input.get_key_down(ukey::RELOAD) && self.amr(s).grenade_time_since(now) > 1.3 {
            // a non-Old scheme: only a ClientNetPlayer sends ServerReload
            if self.reload_scheme() == RELOAD_OLD_SYNCHRONOUS {
                self.players[k].reload_start_time = t;
                self.ammo_reload(k, s);
            }
        }
        // SendAdditionalReload
        let rst = self.players[k].reload_start_time;
        if rst < 0.0 { return; }
        if rst + 0.75 < t {
            self.ammo_reload(k, s);
            let p = &mut self.players[k];
            p.reload_start_time = -1.0;
            p.send_one = false;
            p.send_two = false;
        } else if rst + 0.5 < t && !self.players[k].send_two {
            self.ammo_reload(k, s);
            self.players[k].send_two = true;
        } else if rst + 0.25 < t && !self.players[k].send_one {
            self.ammo_reload(k, s);
            self.players[k].send_one = true;
        }
    }

    // ================================================================== fire
    /// `BaseAmmunitions.Fire()`
    fn ammo_fire(&mut self, k: PlayerKey, s: usize) {
        let a = self.amr(s);
        if a.use_binocular || !a.weapon_equiped() || !self.players[k].is_alive() { return; }
        // AdvanceSound: the client's
        if self.ammo_always_group(s) || (self.reload_scheme() != RELOAD_OLD_SYNCHRONOUS && self.amr(s).state.block_fire_by_server) { return; }
        let Some(w) = self.cw(s) else { return };
        if self.amr(s).g.is_invoking("InsertClip") {
            let sg = self.wpr(w).use_shotgun_reload;
            let a = self.am(s);
            a.g.cancel("InsertClip");
            // OnFirePlayReloadEnd, ReloadEnd: nothing on the server
            a.g.invoke("AfterReloadEnd", if !sg { 1.0 } else { 2.0 });
            return;
        }
        if self.wpr(w).state.clips <= 0 {
            if self.reload_scheme() == RELOAD_OLD_SYNCHRONOUS { self.ammo_reload(k, s); }
            if self.wpr(w).use_shotgun_reload { self.wp(w).state.need_reload = false; }
            return;
        }
        self.am(s).reload_started = false;
        let flag = self.wpr(w).state.clips >= 2;
        let c = self.weapon_ctx(k);
        let (ft, on_fire) = self.wp(w).fire(&c);
        if on_fire {
            // ServerWeapon.OnFire: `UserInfo.weaponsStates[(int)type].repair_info = state.repair_info`
            let (ty, rep) = { let x = self.wpr(w); (x.type_, x.state.repair_info) };
            let slot = self.players[k].user_info.as_mut().and_then(|u| u.weapons_states.as_mut()).and_then(|v| v.get_mut(ty as usize)).and_then(|x| x.as_mut());
            match slot {
                Some(x) => x.repair_info = rep,
                None => { self.print("[cw] exception: OnFire: NullReferenceException (weaponsStates)"); return; }
            }
        }
        match ft {
            FireType::NoFire => return,
            FireType::Reload => {
                // OnFireReload: nothing on the server
                if self.wpr(w).use_shotgun_reload && self.wpr(w).state.clips <= 0 { self.wp(w).state.need_reload = false; }
                return;
            }
            _ => {}
        }
        // ServerAmmunitions.OnFire
        let now = self.now_f();
        if now - self.amr(s).attacker_delay > 0.3 {
            self.am(s).attacker_delay = now;
            let ss = self.wpr(w).ss();
            self.add_attacker(k, ss);
        }
        let nature = self.wpr(w).weapon_nature;
        let ab = { let w = self.wpr(w); w.is_abakan() && (w.abakan_first_shot || (w.state.single_shot && w.state.clips > 1)) };
        if ab {
            for _ in 0..2 { self.single_attack(k, s, nature); }
        } else if !self.wpr(w).slug() {
            let mut j = 0;
            while j < self.wpr(w).caseshot { self.single_attack(k, s, nature); j += 1; }
        }
        if self.wpr(w).weapon_nature == weapon_nature::shotgun && self.wpr(w).duplet && flag {
            let mut j = 0;
            while j < self.wpr(w).caseshot { self.single_attack(k, s, nature); j += 1; }
        }
        if self.wpr(w).weapon_nature == weapon_nature::shotgun && self.wpr(w).slug() { self.single_attack(k, s, nature); }
        let c = self.weapon_ctx(k);
        self.wp(w).add_accuracy(&c);
    }

    /// `BaseServerGame.AddAttacker(attacker, hasSS)` (the inner loop's team test is true for every enemy: it never adds)
    pub(crate) fn add_attacker(&mut self, attacker: PlayerKey, has_ss: bool) {
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        let team = self.is_team_game();
        let pos = |w: &Self, k: PlayerKey| w.objs.get(&k).map(|o| o.mover.state.pos).unwrap_or(cvars_h_v3infinity());
        let radius = match self.slot_of(attacker) {
            Some(s) if self.amr(s).weapon_equiped() => self.cw(s).map(|w| self.wpr(w).hear_radius).unwrap_or(30.0),
            _ => 30.0,
        };
        let aid = self.players[attacker].id();
        let a_bear = self.players[attacker].is_bear();
        for &k in &keys {
            if k == attacker || self.players[k].is_dead_or_spectactor() || self.players[attacker].is_dead_or_spectactor()
                || !((pos(self, attacker) - pos(self, k)).magnitude() < radius) { continue; }
            let add = |w: &mut Self, k: PlayerKey| {
                if !has_ss || w.ui_skill(k, skills::hear3) { w.to_client(k, "AddAttackerFromServer", vec![Arg::Int(aid)]); }
            };
            if team {
                if a_bear ^ !self.players[k].is_bear() { continue; }
                add(self, k);
                for &k2 in &keys {
                    if k == k2 || (a_bear ^ self.players[k].is_bear()) { continue; }
                    add(self, k2);
                }
            } else {
                add(self, k);
            }
        }
    }

    /// `ServerAmmunitions.SingleAttack(nature, weapon)`
    fn single_attack(&mut self, k: PlayerKey, s: usize, nature: i32) {
        // BaseAmmunitions.SingleAttack
        let rs = self.amr(s).state.random_seed.wrapping_add(100);
        self.am(s).state.random_seed = rs;
        let shot_weapon = if self.amr(s).weapon_equiped() { self.cw(s) } else { None };
        self.bot_on_shot(k, nature, shot_weapon);
        self.urandom.init_state(rs);
        let Some(w) = self.cw(s) else { self.print("[cw] exception: SingleAttack: NullReferenceException"); return };
        let hcc = self.hc();
        let mut f = 0.0f32;
        if self.amr(s).weapon_equiped() {
            let c = self.weapon_ctx(k);
            f = self.wpr(w).current_accuracy(&c) * (std::f32::consts::PI / 180.0);
        }
        // `Utility.IsModableWeapon` is false on the server (no mod table): `num` stays 1
        let num = 1.0f32;
        let x = self.urandom.inside_unit_circle().x * cw_math::mathf::sin(f) * num;
        let y = self.urandom.inside_unit_circle().y * cw_math::mathf::sin(f) * num;
        let vector = Vector3::new(x, y, cw_math::mathf::cos(f));
        let (is_aim, modable, move_delta, offset, angles) = { let a = self.amr(s); (a.state.is_aim, self.wpr(w).is_modable(), a.move_delta, a.offset, a.attack_angles) };
        let Some(o) = self.objs.get_mut(&k) else { return };
        let Some(cam) = o.obj.root_camera else { self.print("[cw] exception: SingleAttack: rootCamera is null"); return };
        let mut origin = o.obj.rig.position(cam);
        if is_aim && modable {
            let lp = o.obj.rig.local_position(cam);
            let p = Vector3::new(lp.x - move_delta.x + offset.x, lp.y - move_delta.y + offset.y, lp.z - move_delta.z + offset.z);
            origin = o.obj.rig.transform_point(cam, p);
        }
        let euler = o.mover.state.euler;
        let vn = vector.normalized();
        let mut dir = Quaternion::euler(euler.x + 90.0, euler.y, euler.z) * vn;
        if let Some(st) = self.players[k].stats.as_mut() { st.total_ammo += 1; }
        let (num2, num3) = if nature == weapon_nature::knife { (1.5f32, 3usize) } else { (200.0f32, 1usize) };
        let mut list: Vec<ShotHit> = Vec::new();
        let latency = self.players[k].player_info.packet_latency;
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for i in 0..num3 {
            if i != 0 { dir = Quaternion::euler(euler.x + 90.0, euler.y + angles[i], euler.z) * vn; }
            // BaseServerGame.RaycastAll
            let ray = cw_anim::capsule::Ray { origin, direction: dir };
            for &pk in &keys {
                if !self.players[pk].is_alive() { continue; }
                let time = self.server_time() - latency - self.globals.cvars.p_interpolate_time;
                let Some(po) = self.objs.get(&pk) else { continue };
                let mut hs = Vec::new();
                po.obj.hit.raycast_all(&ray, time, &mut hs);
                for h in hs { list.push(ShotHit { distance: h.distance, point: h.point, kind: HitKind::Bone { slot: po.slot, bone: h.bone } }); }
            }
        }
        if let Some(scene) = self.scene.as_ref() {
            for h in scene.physics.bridge.raycast_all(origin, dir, num2, scene.physics.level_layers) {
                let (material, tag) = h.collider.and_then(|c| scene.physics.colliders.get(&c)).map(|lc| (lc.material_name.clone(), lc.tag.clone())).unwrap_or_default();
                list.push(ShotHit { distance: h.distance, point: h.point, kind: HitKind::Level { material, tag } });
            }
        }
        if nature == weapon_nature::knife { list.retain(|h| !(h.distance >= num2)); }
        if list.is_empty() { return; }
        // `List.Sort(new eRaycastSorter())`: .NET's introsort (unstable: the order of equal distances is the C#'s)
        cw_dotnet::sort::sort_by(&mut list, |a, b| float_compare_to(a.distance, b.distance));
        let ap = self.amr(s).ap_ammo;
        let mut num4 = if nature == weapon_nature::knife { 1000.0f32 } else {
            let w = self.wpr(w);
            let mut n = w.damage(hcc) + ap;
            if w.weapon_nature == weapon_nature::shotgun && !w.slug() { n = w.damage(hcc) / w.caseshot as f32 + ap; }
            else if w.weapon_nature == weapon_nature::shotgun && w.slug() { n = w.damage(hcc) + ap; }
            n
        };
        let num5 = num4;
        self.stats_start_streak(k);
        let killer_id = self.players[k].id();
        for l in 0..list.len() {
            let hit = list[l].clone();
            if l == 0 && self.a_grenade && self.players[k].user_info.as_ref().map(|u| u.permission >= crate::userinfo::EPermission::Admin).unwrap_or(false) {
                let p0 = list[0].point;
                self.game_explosion(p0);
                self.grenade_explosion(Some(k), p0);
            }
            let num6 = self.wpr(w).get_distance_reducer(hit.distance);
            num4 *= num6;
            match hit.kind {
                HitKind::Bone { slot, bone } => {
                    let bi = bone.index();
                    let Some(v) = self.player_pool.items[slot].dx_player else { continue };
                    if v == k { continue; }
                    let dx = self.player_pool.items[slot].dx[bi];
                    let same = self.players[v].is_bear() == self.players[k].is_bear();
                    let hcm = self.info.hardcore;
                    let mut flag = false;
                    if same && !self.globals.cvars.g_friendlyfire && self.is_team_game() && !hcm { flag = true; }
                    if same && hcm && (SERVER_LEAGUE_ENABLED || self.globals.disable_hardcore_friendly_fire) { flag = true; }
                    let mut num8 = 0.0f32;
                    if !flag {
                        let (mut num10, armor) = (0.0f32, self.players[v].player_info.armor);
                        if dx.armor && armor > 0.0 {
                            let num9 = num4 * self.wpr(w).pierce_reducer();
                            num8 = num9 / 2.0;
                            if num8 > armor { num10 = num8 - armor; num8 = armor; }
                            if dx.x < 10.0 { num4 = num4 - num9 + num10; }
                        }
                    }
                    if dx.x != 10.0 { num4 *= dx.x; }
                    if !flag && dx.x >= 10.0 && dx.armor {
                        self.player_pool.items[slot].dx[bi].armor = false;
                        if num4 < 60.0 { num4 = 0.0; }
                    }
                    let num12 = num4;
                    if self.players[v].is_bear() && self.ui_skill(k, skills::car_bear) { num4 *= 1.1; }
                    if !self.players[v].is_bear() && self.ui_skill(k, skills::car_usec) { num4 *= 1.1; }
                    if flag { num4 = 0.0; }
                    if dx.x == 10.0 { num4 *= dx.x; }
                    if hcm && !self.immortal(v) {
                        if (dx.x == 0.6 || dx.x == 0.8) && num4 > 60.0 { self.players[v].player_info.buffs |= buffs::BROKEN_LEG; }
                        if (dx.x == 0.5 || dx.x == 0.7) && num4 > 50.0 { self.players[v].player_info.buffs |= buffs::BROKEN_HAND; }
                    }
                    let vh = self.players[v].player_info.health;
                    if let Some(st) = self.players[k].stats.as_mut() { st.total_damage += num4.min(vh) as i32; st.total_hits += 1; }
                    if self.player_hit(v, num4, num8, k, Some(w)) {
                        let mut flag2 = false;
                        let mut flag3 = false;
                        let wtype = self.wpr(w).type_;
                        let num13 = if nature == weapon_nature::knife { 124 } else { wtype };
                        if dx.x == 10.0 { flag2 = true; num4 *= dx.x; }
                        let (bone_pos, bone_name) = match self.objs.get_mut(&v) {
                            Some(vo) => { let n = vo.obj.hit.nodes[bi]; (vo.obj.rig.position(n), vo.obj.rig.nodes[n].name.clone()) }
                            None => (Vector3::ZERO, String::new()),
                        };
                        let magnitude = (origin - bone_pos).magnitude();
                        if magnitude > 15.0 && flag2 { flag3 = true; }
                        let mut num14 = num4;
                        if !self.globals.cvars.f_bigrigs && flag2 { num14 /= dx.x; }
                        if self.wpr(w).weapon_nature == weapon_nature::shotgun { num14 = self.wpr(w).damage(hcc); }
                        use crate::enums2::{achievement_kill_type as akt, achievement_target as at};
                        let mut beef = at::any;
                        if self.players[v].player_info.health < 10.0 { beef |= at::almostDead; }
                        if self.top1_in_match() == Some(v) { beef |= at::firstInMatch; }
                        let mut kill_type = akt::kill;
                        if flag2 { kill_type = akt::headshot; }
                        if flag3 { kill_type = akt::longshot; }
                        let at_death = self.players[k].player_info.health < 10.0;
                        let last_clip = self.wpr(w).state.clips == 0;
                        let mut farm = false;
                        let depth = self.mode_info_int("farmCountermeasuresDepth");
                        if depth > 0 {
                            let vid = self.players[v].player_info.player_id;
                            let vl = &mut self.players[k].victim_list;
                            if vl.len() > 5 { vl.clear(); }
                            if vl.contains(&vid) { farm = true; }
                            if !vl.contains(&vid) { vl.push_back(vid); }
                            if vl.len() as i32 > depth { vl.pop_front(); }
                        }
                        self.stats_safe_kill(k, flag2, flag3, v, nature, Some(w));
                        let lvl = self.players[k].user_info.as_ref().map(|u| u.current_level(&self.globals)).unwrap_or(0);
                        if !self.is_team(v, k) && (self.can_farm_tasks || lvl < 10) {
                            let streak = self.stats_now_end_streak(k);
                            if nature != weapon_nature::knife {
                                let ws = self.wpr(w).weapon_specific;
                                if let Err(e) = self.wtasks_kill(k, beef, kill_type, streak, at_death, last_clip, ws, farm) { self.print(format!("[cw] exception: SingleAttack: {e}")); return; }
                            }
                            self.achievements_kill(k, v, beef, kill_type, streak, nature, at_death, last_clip, farm);
                            let (map, mode) = (self.info.map_index, self.info.game_mode);
                            if let Err(e) = self.contracts_kill(k, v, kill_type, streak, nature, map, mode, farm) { self.print(format!("[cw] exception: SingleAttack: {e}")); return; }
                        }
                        let vid = self.players[v].id();
                        if nature == weapon_nature::knife {
                            self.player_kill(v, k, num13, flag2, vid, &bone_name, dir, 0);
                        } else {
                            let wk = self.players[k].user_info.as_ref().and_then(|u| u.user_stats.weapon_kills.get(num13 as usize).copied()).unwrap_or(0);
                            self.player_kill(v, k, num13, flag2, vid, &bone_name, dir * num14 / 100.0, wk);
                        }
                        if nature != weapon_nature::knife {
                            let ok = self.players[k].stats.as_mut().and_then(|st| st.weapon_kills.get_mut(wtype as usize)).map(|c| *c += 1).is_some();
                            if !ok { self.print("[cw] exception: SingleAttack: IndexOutOfRangeException (weaponKills)"); return; }
                        }
                    }
                    if nature != weapon_nature::knife {
                        num4 = num12 * 0.5;
                        if num4 <= 0.0 { break; }
                    } else {
                        num4 = 0.0;
                    }
                }
                HitKind::Level { material, tag } => {
                    // `GetComponent<DamageX>()` of a level collider is null
                    if material.contains(MATERIAL_NAME) { continue; }
                    let mut num15 = 0.0f32;
                    if nature != weapon_nature::knife { num15 = self.wpr(w).pierce_proc(); } else { num4 = 0.0; }
                    if tag.contains("piercesLight") { num4 = if !(num15 >= 15.0) { 0.0 } else { num4 - 0.2 * num5 }; }
                    if tag.contains("piercesMedium") { num4 = if !(num15 >= 30.0) { 0.0 } else { num4 - 0.5 * num5 }; }
                    if tag.contains("piercesHeavy") { num4 = if !(num15 >= 60.0) { 0.0 } else { num4 - 0.7 * num5 }; }
                    if tag.contains("Untagged") { num4 = 0.0; }
                    if num4 <= 0.0 { break; }
                }
            }
        }
        let _ = killer_id;
        self.stats_end_streak(k);
    }

    // ================================================================== PlayerHit / Kill
    /// `ServerNetPlayer.PlayerHit(damage, armor_damage, player, weapon)`: true when the target's health fell under 1
    pub(crate) fn player_hit(&mut self, t: PlayerKey, damage: f32, armor_damage: f32, attacker: PlayerKey, weapon: Option<usize>) -> bool {
        if self.players[t].is_dead_or_spectactor() { return false; }
        if self.is_team_game() && !self.is_team(t, attacker) {
            let flag = weapon.is_some();
            let (wtype, wmod) = weapon.map(|w| (self.wpr(w).type_, self.wpr(w).is_modable())).unwrap_or((weapons::none, false));
            let p = &mut self.players[t];
            if t != attacker { p.last_hitted = Some(attacker); }
            if p.assist_data.len() > 10 { p.assist_data.clear(); }
            match p.assist_data.iter().position(|(a, _)| *a == attacker) {
                None => p.assist_data.push((attacker, DamageByWeapon { damage, type_: if !flag { weapons::none } else { wtype }, is_modable: flag && wmod })),
                Some(i) => p.assist_data[i].1.damage += damage,
            }
            p.total_taken_damage += damage;
        } else if t != attacker {
            self.players[t].last_hitted = Some(attacker);
        }
        if !self.immortal(t) {
            let pi = &mut self.players[t].player_info;
            pi.armor -= armor_damage;
            pi.health -= damage;
        }
        let mut num = 1.3 + damage.min(200.0) * 4.0 / 100.0;
        if self.pi_skill(attacker, skills::stop_ammo) { num *= 2.0; }
        if self.pi_skill(t, skills::stopper) { num /= 2.0; }
        num = num.min(4.5);
        self.third_play(t, |th, anim, st| th.play_hit(anim, st));
        let (aid, tid, h, a) = (self.players[attacker].id(), self.players[t].id(), self.players[t].player_info.health, self.players[t].player_info.armor);
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for pk in keys { self.to_client(pk, "PlayHit", vec![Arg::Int(aid), Arg::Int(tid), Arg::Float(h), Arg::Float(a), Arg::Float(num)]); }
        self.bot_on_damaged(t, attacker, damage);
        self.players[t].player_info.health < 1.0
    }

    /// `ServerNetPlayer.Kill(killer, method, headShot, killedId, boneToBeWild, boneForce, weaponKills)`
    #[allow(clippy::too_many_arguments)]
    pub(crate) fn player_kill(&mut self, t: PlayerKey, killer: PlayerKey, method: i32, head_shot: bool, killed_id: i32, bone: &str, force: Vector3, weapon_kills: i32) {
        let num = self.players[killer].id();
        // killer.BestWeaponStatistic.GatherStatistic(method): Phase 11
        self.bot_on_killed(t, killer);
        if self.is_target_designation() && self.game.as_ref().map(|g| g.state) == Some(crate::world::MatchState::RoundGoing) {
            // Placement.StopBeacon(this, !IsTeam(isBearPlacement)) (a null placement would throw: there is one while the round goes)
            let difuse = self.players[t].is_bear() != self.is_bear_placement();
            self.stop_beacon(t, difuse);
        }
        self.despawn_player_object(t);
        self.kill_player(t);
        self.to_client(t, "KillFromServer", vec![Arg::Str(bone.to_string()), Arg::Vec3(force)]);
        // BaseServerGame.KillInfo
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for pk in keys {
            self.to_client(pk, "KillInfoFromServer", vec![Arg::Int(num), Arg::Int(method), Arg::Bool(head_shot), Arg::Int(killed_id), Arg::Str(bone.to_string()), Arg::Vec3(force), Arg::Int(weapon_kills)]);
        }
    }

    /// `PlayerHit(damage, armor, self)` and, when it kills, `Stats.Suicide(self)` + `Kill(self, 123, false, ID, "legs", zero)`
    /// (`ServerMoveController`: the zone and fall damage). Returns whether the player died.
    pub fn self_damage(&mut self, k: PlayerKey, damage: f32, armor: f32) -> bool {
        if !self.player_hit(k, damage, armor, k, None) { return false; }
        self.stats_suicide(k, k);
        let id = self.players[k].id();
        self.player_kill(k, k, 123, false, id, "legs", Vector3::ZERO, 0);
        true
    }

    // ================================================================== skills at spawn
    /// the `DamageX` of a hit bone of the player's object
    fn dx_mut(&mut self, k: PlayerKey, b: HitBone) -> Option<&mut DamageX> {
        let s = self.slot_of(k)?;
        Some(&mut self.player_pool.items[s].dx[b.index()])
    }

    /// `ParseSkill(skill)` (BaseNetPlayer.cs)
    fn parse_skill(&mut self, k: PlayerKey, skill: i32) {
        use skills::*;
        let s = self.slot_of(k);
        if skill == efd || skill == efd2 { if let Some(s) = s { self.player_pool.items[s].ammo.state.grenade_count += 1; } }
        if skill == fragarmor { self.players[k].explosive_damage_mult *= 0.55; }
        if skill == efd_dam { self.players[k].grenade_damage_mult *= 1.5; }
        if skill == efd_throw { if let Some(s) = s { self.player_pool.items[s].ammo.throw_power_mult *= 1.5; } }
        if skill == efd_radius { self.players[k].grenade_explosion_radius_mult *= 1.5; }
        if skill == hp10 { self.players[k].player_info.health += 10.0; }
        if let Some(s) = s {
            let a = &mut self.player_pool.items[s].ammo;
            if skill == aimspeed1 { a.aim_bonus_mult *= 1.2; }
            if skill == aimspeed2 { a.aim_bonus_mult *= 1.45; }
        }
        if skill == armor10 {
            self.players[k].player_info.armor += 20.0;
            if let Some(d) = self.dx_mut(k, HitBone::Spine1) { d.armor = true; }
        }
        let p = &mut self.players[k];
        if skill == hp5 { p.player_info.health += 5.0; }
        if skill == des1 { p.plant_mult *= 1.5; }
        if skill == des2 { p.difuse_mult *= 1.5; }
        if skill == car_exp2 && p.last_exp_mult != car_exp3 {
            p.last_exp_mult = car_exp2;
            p.exp_mult *= 2;
        }
        if skill == car_exp3 {
            if p.last_exp_mult == car_exp2 { p.exp_mult /= 2; }
            p.exp_mult *= 3;
            p.last_exp_mult = car_exp3;
        }
        if skill == car_wtask { p.wtask_mult *= 2.0; }
        if skill == car_ach { p.achievements_mult *= 2.0; }
        if skill == car_immortal { p.immortality_time = 3.5; }
        if skill == car_expbonus1 { p.weapon_exp_mult *= 2; }
        if skill == sitspeed { if let Some(o) = self.objs.get_mut(&k) { o.mover.seat_bonus_mult += 0.25; } }
        if skill == arm_limbs {
            for b in [HitBone::LCalf, HitBone::LThigh, HitBone::RCalf, HitBone::RThigh, HitBone::LUpperArm, HitBone::LForearm, HitBone::RUpperArm, HitBone::RForearm] {
                if let Some(d) = self.dx_mut(k, b) { d.x *= 0.8; }
            }
        }
        let p = &mut self.players[k];
        if skill == hp5_scout { p.player_info.health += 10.0; }
        if skill == knife { if let Some(s) = s { self.player_pool.items[s].ammo.knife_delay *= 0.75; } }
        let p = &mut self.players[k];
        if skill == hp5_assault { p.player_info.health += 5.0; }
        let armor = |w: &mut Self, v: f32, bones: &[HitBone]| {
            w.players[k].player_info.armor = v;
            for &b in bones { if let Some(d) = w.dx_mut(k, b) { d.armor = true; } }
        };
        if skill == arm1 { armor(self, 20.0, &[HitBone::Spine1]); }
        if skill == arm2 { armor(self, 40.0, &[]); }
        if skill == arm3 { armor(self, 60.0, &[HitBone::Pelvis]); }
        if skill == arm4 { armor(self, 80.0, &[HitBone::RUpperArm, HitBone::LUpperArm]); }
        if skill == arm5 { armor(self, 130.0, &[HitBone::Head]); }
    }

    /// `ParseClanSkill(clanSkill)`
    fn parse_clan_skill(&mut self, k: PlayerKey, c: i32) {
        use crate::enums::{cl_skills::*, player_class};
        if self.players[k].player_info.clan_tag.chars().count() < 1 { return; }
        let pc = self.players[k].player_info.player_class;
        if c == cl_efd { if let Some(s) = self.slot_of(k) { self.player_pool.items[s].ammo.state.grenade_count += 1; } }
        if c == cl_armor {
            self.players[k].player_info.armor += 20.0;
            if let Some(d) = self.dx_mut(k, HitBone::Spine1) { d.armor = true; }
        }
        if (c == cl_dest1 || c == cl_dest2) && pc == player_class::destroyer {
            self.players[k].player_info.armor += 20.0;
            if let Some(d) = self.dx_mut(k, HitBone::Spine1) { d.armor = true; }
            self.players[k].player_info.health += 15.0;
        }
        let p = &mut self.players[k];
        if c == cl_sni2 && pc == player_class::sniper { p.has_anti_flare_lens = true; }
        if c == cl_weap2 && pc == player_class::gunsmith { p.plant_mult *= 2.0; p.difuse_mult *= 2.0; }
        if c == cl_train1 { p.player_info.health += 5.0; }
    }

    /// the skills part of `BaseNetPlayer.SpawnPlayerObject`: `ParseSkill` / `ParseClanSkill` per unlocked flag, or
    /// `EnableHardCoreSkills()` in hardcore
    pub(crate) fn apply_spawn_skills(&mut self, k: PlayerKey) {
        self.players[k].last_exp_mult = skills::none;
        if !self.info.hardcore {
            let si = self.players[k].player_info.skills_infos.clone();
            for (i, on) in si.iter().enumerate() { if *on { self.parse_skill(k, i as i32); } }
            let ci = self.players[k].player_info.clan_skills_infos.clone();
            for (j, on) in ci.iter().enumerate() { if *on { self.parse_clan_skill(k, j as i32); } }
        } else {
            if let Some(s) = self.slot_of(k) { self.player_pool.items[s].ammo.state.grenade_count += 1; }
            self.players[k].player_info.armor = 50.0;
            if let Some(d) = self.dx_mut(k, HitBone::Spine1) { d.armor = true; }
        }
    }

    // ================================================================== Stats (kill counting)
    /// `Stats.StartStreak()`
    pub(crate) fn stats_start_streak(&mut self, k: PlayerKey) { if let Some(st) = self.players[k].stats.as_mut() { st.kill_streak = kill_streak::NONE; } }
    /// `Stats.NowEndStreak()`
    pub(crate) fn stats_now_end_streak(&self, k: PlayerKey) -> i32 {
        let mut e = self.players[k].stats.as_ref().map(|s| s.kill_streak).unwrap_or(0);
        if e & 1 != 0 && e != kill_streak::KILL { e -= 1; }
        if e & 2 != 0 && e != kill_streak::HEADSHOT { e -= 2; }
        if e & 32 != 0 && e != kill_streak::GRENADE { e -= 32; }
        e
    }
    /// `Stats.EndStreak(player)`
    pub(crate) fn stats_end_streak(&mut self, k: PlayerKey) {
        let e = self.stats_now_end_streak(k);
        if e != kill_streak::NONE { self.to_client(k, "KillStreakFromServer", vec![Arg::Int(e)]); }
    }
    /// `Stats.Kill(target)`: the target's death (hardcore: `target.Exp(-2.5)`)
    pub(crate) fn stats_kill_target(&mut self, t: PlayerKey) {
        if let Some(st) = self.players[t].stats.as_mut() {
            st.double_kill_timer.stop();
            st.double_headshots_timer.stop();
            st.triple_kill_timer.stop();
            st.quad_kill_timer.stop();
            st.ongoing_kills = 0;
            st.deaths += 1;
        }
        if self.info.hardcore { self.exp(t, -2.5, 0.0, true); }
    }
    /// `owner.Stats.Suicide(target)`: `target.Exp(-10)` without `car_suicide` outside hardcore
    pub(crate) fn stats_suicide(&mut self, owner: PlayerKey, target: PlayerKey) {
        self.stats_kill_target(target);
        if !self.pi_skill(target, skills::car_suicide) && !self.info.hardcore { self.exp(target, -10.0, 0.0, true); }
        if let Some(st) = self.players[owner].stats.as_mut() {
            st.suicides += 1;
            st.kill_streak |= kill_streak::SUICIDE;
        }
    }

    /// `killer.EventMessage(string.Empty, gameflow, text)` (ServerNetPlayer: to this player only)
    fn own_event(&mut self, k: PlayerKey, ru: &str, en: &str) {
        let m = if self.lang == crate::lang::Lang::En { en } else { ru };
        self.to_client(k, "GameEventMessageFromServer", vec![Arg::Str(String::new()), Arg::Int(CHAT_GAMEFLOW), Arg::Str(m.to_string())]);
    }
    /// `Peer.ServerGame.EventMessage(killer.Nick, info, text)`
    fn game_event(&mut self, k: PlayerKey, info: i32, ru: &str, en: &str) {
        let m = if self.lang == crate::lang::Lang::En { en } else { ru };
        let nick = self.players[k].nick();
        self.event_message(&nick, info, m);
    }
    /// `float exp = killer.Exp(num6, bonus); AddExpToWeapon(killer, type, isModable, exp)`
    fn kill_exp(&mut self, k: PlayerKey, exp: f32, bonus: f32, wtype: i32, wmod: bool) {
        let e = self.exp(k, exp, bonus, true);
        self.add_exp_to_weapon(k, wtype, wmod, e);
    }

    /// `killer.Stats.SafeKill(killer, ...)`: `Stats.Kill` in a try (an exception is logged and ends it)
    #[allow(clippy::too_many_arguments)]
    pub(crate) fn stats_safe_kill(&mut self, killer: PlayerKey, head_shot: bool, long_shot: bool, target: PlayerKey, nature: i32, weapon: Option<usize>) {
        if let Err(e) = self.stats_kill(killer, head_shot, long_shot, target, nature, weapon) { self.print(format!("[cw] exception: Stats.Kill: {e}")); }
    }

    /// `Stats.Kill(killer, HeadShot, LongShot, target, nature, weapon)` (Stats.cs:493-872)
    #[allow(clippy::too_many_arguments)]
    fn stats_kill(&mut self, killer: PlayerKey, head_shot: bool, long_shot: bool, target: PlayerKey, nature: i32, weapon: Option<usize>) -> Result<(), String> {
        const NRE: &str = "NullReferenceException";
        macro_rules! st { () => { self.players[killer].stats.as_mut().ok_or(NRE)? } }
        let _ = st!();
        let clan = |w: &Self, k: PlayerKey| w.players[k].user_info.as_ref().map(|u| u.clan_id).ok_or(NRE);
        let (kc, tc) = (clan(self, killer)?, clan(self, target)?);
        let hcm = self.info.hardcore;
        let t_vip = self.players[target].player_info.buffs & 128 != 0;
        if (kc != 0 || tc != 0) && kc == tc && !SERVER_LEAGUE_ENABLED {
            if self.is_team(killer, target) {
                st!().team_kill_buffer += 1;
                let exp = if hcm { if !t_vip { -50.0 } else { -self.globals.cvars.g_vipassistexp * 2.0 } } else { -10.0 };
                self.exp(killer, exp, 0.0, true);
            }
            let st = st!();
            if st.team_kill_buffer >= 5 { st.team_kills += st.team_kill_buffer; }
            self.stats_kill_target(target);
            return Ok(());
        }
        let cb = self.players[killer].cheat_buttons;
        for num in 0..AIMBOT_BUTTONS_COUNT {
            if cb & (1 << num) != 0 { st!().kill_cheat_buttons.push(cb); }
        }
        let mut num2 = 1.0f32;
        self.stats_kill_target(target);
        let mut flag = false;
        let mut flag2 = false;
        if self.is_team_game() {
            flag = self.is_assist(target, killer);
            if self.is_team(killer, target) { flag2 = true; }
            if flag2 { flag = false; }
            let te = self.game.as_ref().map(|g| g.mode == MODE_TEAM_ELIMINATION).unwrap_or(false);
            let t_bear = self.players[target].is_bear();
            let st = st!();
            if flag2 { st.team_kill_buffer += 1; }
            if st.team_kill_buffer >= 5 { st.team_kills += st.team_kill_buffer; }
            if t_bear && !flag2 { st.bear_kills += 1; if te { self.bear_wins(false); } }
            let st = st!();
            if !t_bear && !flag2 { st.usec_kills += 1; if te { self.bear_wins(true); } }
        }
        if flag2 {
            self.exp(killer, if !hcm { -10.0 } else { -50.0 }, 0.0, true);
            return Ok(());
        }
        let num3 = if self.pi_skill(killer, skills::car_streak12) { 1.5f32 } else { 1.0 };
        if self.pi_skill(killer, skills::mast_p) && nature == weapon_nature::pistol { num2 *= 2.0; }
        if self.pi_skill(killer, skills::mast_scout) && nature == weapon_nature::knife { num2 *= 3.0; }
        if self.pi_skill(killer, skills::mast_storm) && self.players[target].player_info.player_class == crate::enums::player_class::storm_trooper { num2 *= 1.5; }
        // `killer.Ammo != null && cl_sni1 && sniper && killer.Ammo.CurrentWeapon.weaponNature == sniper_rifle` (CurrentWeapon null throws)
        let sni1 = |w: &Self| -> Result<bool, String> {
            let Some(s) = w.slot_of(killer) else { return Ok(false) };
            if !(w.pi_clan_skill(killer, crate::enums::cl_skills::cl_sni1) && w.players[killer].player_info.player_class == crate::enums::player_class::sniper) { return Ok(false); }
            let cwp = w.cw(s).ok_or(NRE)?;
            Ok(w.wpr(cwp).weapon_nature == weapon_nature::sniper_rifle)
        };
        if sni1(self)? { num2 *= 1.3; }
        if self.pi_clan_skill(killer, crate::enums::cl_skills::cl_train2) && tc != 0 && tc != kc { num2 *= 1.1; }
        {
            let st = st!();
            st.ongoing_kills += 1;
            st.kills += 1;
            if nature == weapon_nature::knife { st.knife_kills += 1; }
        }
        // `CVars.g_radio` (CVars.cs:121 false; the recorded globals set it true): the Target Designation kill-confirmed radio
        // to the killer's team, `new System.Random().Next(3)` (unseeded: any seed has the same distribution)
        if self.globals.cvars.g_radio && self.is_target_designation() {
            let bear = self.players[killer].is_bear();
            let n = cw_dotnet::random::Random::new(self.wall_usec as i32).next_max(3);
            let (radio, msg) = match n { 0 => (RADIO_BEAR_KILLCONFIRMED1, Str::StatsOneDone), 1 => (RADIO_BEAR_KILLCONFIRMED1 + 1, Str::StatsMinusOne), _ => (RADIO_BEAR_KILLCONFIRMED1 + 2, Str::StatsThisOneDone) };
            self.game_radio_team(radio, bear);
            let text = self.s(msg).to_string();
            self.game_chat(killer, &text, crate::cvars::CHAT_RADIO_AT_HIT);
        }
        if t_vip { st!().kill_streak |= kill_streak::VIPKILL; }
        let (wtype, wmod) = match weapon { Some(w) => (self.wpr(w).type_, self.wpr(w).is_modable()), None => (weapons::none, false) };
        let bonus = self.get_kill_bonus(killer, target) as f32;
        if flag {
            let num6 = ((if !t_vip { self.globals.cvars.g_assistexp } else { self.globals.cvars.g_vipassistexp }) * num2).ceil();
            let e = self.exp(killer, num6, bonus, true);
            self.transfer_assist_kill(target, killer);
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        } else if t_vip {
            self.game_event(killer, CHAT_NOTIFY, "убил VIP", "killed VIP");
            let mut num6 = self.globals.cvars.g_vipassistexp;
            if sni1(self)? { num6 *= 1.3; }
            self.kill_exp(killer, num6, bonus, wtype, wmod);
        } else {
            let num6;
            if long_shot {
                { let st = st!(); st.long_shots += 1; st.kill_streak |= kill_streak::LONG_SHOT; }
                let num7 = if self.pi_skill(killer, skills::mast_sni) { 2.0 } else { 1.0 };
                num6 = (15.0 * num2 * num7).ceil();
            } else if head_shot {
                { let st = st!(); st.head_shots += 1; st.kill_streak |= kill_streak::HEADSHOT; }
                num6 = (10.0 * num2).ceil();
            } else {
                st!().kill_streak |= kill_streak::KILL;
                num6 = (5.0 * num2).ceil();
            }
            self.kill_exp(killer, num6, bonus, wtype, wmod);
            if self.players[killer].player_info.buffs & 128 != 0 { self.vip_make_kill(num6); }
        }
        let now = self.now_f();
        {
            let st = st!();
            if st.triple_kill_timer.elapsed(now) > self.globals.cvars.g_kill_delay { st.triple_kill_timer.stop(); }
            if st.quad_kill_timer.elapsed(now) > self.globals.cvars.g_kill_delay { st.quad_kill_timer.stop(); }
            if st.double_kill_timer.elapsed(now) > self.globals.cvars.g_kill_delay { st.double_kill_timer.stop(); }
            if st.double_headshots_timer.elapsed(now) > self.globals.cvars.g_kill_delay { st.double_headshots_timer.stop(); }
        }
        let st = st!();
        if st.triple_kill_timer.enabled() {
            st.double_kill_timer.stop();
            st.double_headshots_timer.stop();
            st.triple_kill_timer.stop();
            st.quad_kill_timer.start(now);
            st.triple_kills += 1;
            st.kill_streak |= kill_streak::TRIPPLE_KILL;
            if st.kill_streak & 4 != 0 { st.kill_streak -= 4; }
            let e = self.exp(killer, 10.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали TripleKill", "You've made TripleKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        } else if st.quad_kill_timer.enabled() {
            st.triple_kill_timer.stop();
            st.quad_kill_timer.stop();
            st.quad_kills += 1;
            st.kill_streak |= kill_streak::QUADKILL;
            let e = self.exp(killer, 20.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали QuadKill", "You've made QuadKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        } else if st.double_headshots_timer.enabled() && head_shot {
            st.double_kill_timer.stop();
            st.double_headshots_timer.stop();
            st.triple_kill_timer.start(now);
            st.double_head_shots += 1;
            st.kill_streak |= kill_streak::DOUBLE_HEADSHOT;
            if st.kill_streak & 8 == 0 { st.kill_streak |= kill_streak::DOUBLE_KILL; }
            let e = self.exp(killer, 15.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали DoubleHeadshot", "You've made DoubleHeadshot"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        } else if st.double_kill_timer.enabled() {
            st.double_kill_timer.stop();
            st.double_headshots_timer.stop();
            st.triple_kill_timer.start(now);
            st.double_kills += 1;
            st.kill_streak |= kill_streak::DOUBLE_KILL;
            self.kill_exp(killer, 5.0 * num3, 0.0, wtype, wmod);
        } else {
            st.double_kill_timer.start(now);
            if head_shot { st.double_headshots_timer.start(now); }
        }
        if st!().ongoing_kills == 5 {
            { let st = st!(); st.rage_kills += 1; st.kill_streak |= kill_streak::RAGE; }
            let e = self.exp(killer, 15.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали RageKill", "You've made RageKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        }
        let weap1 = self.players[killer].user_info.as_ref().map(|u| u.clan_skill_unlocked(crate::enums::cl_skills::cl_weap1 as usize)).unwrap_or(false) && !hcm;
        let gunsmith = self.players[killer].player_info.player_class == crate::enums::player_class::gunsmith;
        let ongoing = st!().ongoing_kills;
        if weap1 && gunsmith && ongoing == 3 {
            st!().received_sonar_earlier = true;
            self.game_event(killer, CHAT_GAMEFLOW, "получил сонар", "got sonar");
            self.player_arm_streak(killer, armstreak::SONAR);
        } else if !st!().received_sonar_earlier && ongoing == 4 {
            self.game_event(killer, CHAT_GAMEFLOW, "получил сонар", "got sonar");
            self.player_arm_streak(killer, armstreak::SONAR);
        }
        if weap1 && gunsmith && ongoing == 5 {
            st!().received_mortar_earlier = true;
            self.game_event(killer, CHAT_GAMEFLOW, "получил минометный удар", "got mortar strike");
            self.player_arm_streak(killer, armstreak::MORTAR);
        } else if !st!().received_mortar_earlier && ongoing == 6 {
            self.game_event(killer, CHAT_GAMEFLOW, "получил минометный удар", "got mortar strike");
            self.player_arm_streak(killer, armstreak::MORTAR);
        }
        if ongoing == 10 {
            self.game_event(killer, CHAT_GAMEFLOW, "сделал stormkill", "did stormkill");
            { let st = st!(); st.storm_kills += 1; st.kill_streak |= kill_streak::STORM; }
            let e = self.exp(killer, 40.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали StormKill", "You've made StormKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        }
        if ongoing == 20 {
            self.game_event(killer, CHAT_GAMEFLOW, "сделал prokill", "did prokill");
            { let st = st!(); st.pro_kills += 1; st.kill_streak |= kill_streak::PROKILL; }
            let e = self.exp(killer, 100.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали ProKill", "You've made ProKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        }
        if ongoing == 40 && self.globals.legendary_kill {
            self.game_event(killer, CHAT_GAMEFLOW, "сделал legendarykill", "did legendarykill");
            { let st = st!(); st.legendary_kills += 1; st.kill_streak |= kill_streak::LEGENDARYKILL; }
            let e = self.exp(killer, 500.0 * num3, 0.0, true);
            if hcm { self.own_event(killer, "Вы сделали ProKill", "You've made ProKill"); }
            self.add_exp_to_weapon(killer, wtype, wmod, e);
        }
        Ok(())
    }

    /// `ServerNetPlayer.ArmStreak(armStreak)`
    pub(crate) fn player_arm_streak(&mut self, k: PlayerKey, a: i32) {
        if let Some(st) = self.players[k].stats.as_mut() { st.armstreaks_earned += 1; }
        if a == armstreak::MORTAR { self.players[k].player_info.has_mortar = true; }
        if a == armstreak::SONAR { self.players[k].player_info.has_sonar = true; }
        if a == armstreak::GRENADE { if let Some(s) = self.slot_of(k) { self.am(s).state.grenade_count += 1; } }
        self.to_client(k, "ArmStreakFromServer", vec![Arg::Int(a)]);
    }

    /// `AnimationsThird`'s view of the player (`ThirdState`)
    pub(crate) fn third_state(&self, k: PlayerKey) -> Option<cw_anim::third::ThirdState> {
        let scene = self.scene.as_ref()?;
        let o = self.objs.get(&k)?;
        let p = &self.players[k];
        let weapon_secondary = self.amr(o.slot).current_weapon().map(|w| self.wpr(w).weapon_use_type == crate::enums::weapon_use_type::Secondary);
        Some(cw_anim::third::ThirdState {
            delta_time: self.time.delta_time(), time: self.time.time, euler: o.mover.state.euler, is_seat: o.mover.state.is_seat, is_walk: o.mover.state.is_walk,
            is_grounded: o.mover.is_grounded(&scene.physics), speed_mult: o.mover.speed_mult(p.boots, &self.globals.cvars), weapon_secondary,
            buff_524288: p.player_info.buffs & 524288 != 0, is_player: false, is_entity_player: false, entity_ground_distance: None,
        })
    }
}

/// `ServerLeagueSystem.Enabled` (LeagueSystem/ServerLeagueSystem.cs:15)
pub const SERVER_LEAGUE_ENABLED: bool = false;
/// `Enum.GetValues(typeof(AimbotButtons)).Length` (AimbotButtons.cs: 8 values)
pub const AIMBOT_BUTTONS_COUNT: i32 = 8;
/// `CVars.g_killDelay` (CVars.cs:412)
pub const G_KILL_DELAY: f32 = 2.0;
/// `RadioEnum.bear_killconfirmed1` (RadioEnum.cs: the 27th member = 26; `bear_killconfirmed2` / `3` follow)
pub const RADIO_BEAR_KILLCONFIRMED1: i32 = 26;
/// `ChatInfo.gameflow_message` / `notify_message` (ChatInfo.cs)
pub const CHAT_GAMEFLOW: i32 = 4;
pub const CHAT_NOTIFY: i32 = 6;

/// `CVars.h_v3infinity`
fn cvars_h_v3infinity() -> Vector3 { crate::movement::H_V3INFINITY }

/// `Utility.StringToMods(modsStr)` on the server: the log lines ("Cant parse X" per token that is not an int; ids are skipped)
pub fn string_to_mods_log(mods: &str) -> Vec<String> {
    let mut out = Vec::new();
    let t = mods.trim();
    if t.is_empty() { return out; }
    for text in t.split(' ') {
        if text.trim().parse::<i32>().is_err() { out.push(format!("Cant parse {text}")); }
    }
    out
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn string_to_mods_logs_non_numbers() {
        assert_eq!(string_to_mods_log(" 12 x  3 "), vec!["Cant parse x".to_string(), "Cant parse ".to_string()]);
        assert!(string_to_mods_log("").is_empty());
    }
}
