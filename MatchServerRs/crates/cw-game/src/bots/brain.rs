//! `BotBrain` (BotBrain.cs): life cycle, loadout, perception, memory. [`super::decide`] is BotBrain.Decide.cs,
//! [`super::motor`] BotBrain.Motor.cs.
use super::decide::Mode;
use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use cw_bots::{BotSkill, PathRequest};
use cw_dotnet::random::Random;
use cw_math::Vector3;
use cw_net::Transport;
use indexmap::IndexMap;
use std::time::Instant;

/// `RadioEnum` (the members the bots use)
pub mod radio {
    pub const BEAR_CONTACT: i32 = 15;
    pub const BEAR_NEEDHELP: i32 = 20;
    pub const BEAR_EMPTY1: i32 = 22;
    pub const BEAR_GRENADE: i32 = 24;
    pub const BEAR_GRENADE2: i32 = 25;
    pub const BEAR_KILLCONFIRMED1: i32 = 26;
    pub const BEAR_KILLCONFIRMED2: i32 = 27;
    pub const BEAR_COVERME1: i32 = 32;
}

/// `ReacquireWindow`: s after losing sight of an acquired enemy in which re-seeing him is instant
pub const REACQUIRE_WINDOW: f32 = 4.0;

/// `BotBrain.Role`
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Role { Rifler, Smg, Sniper, Shotgun, Gunner }

/// `BotBrain.WeaponDef`
#[derive(Clone, Copy, Debug)]
pub struct WeaponDef { pub index: i32, pub nature: i32, pub primary: bool, pub secondary: bool }

/// `BotBrain.Contact`
#[derive(Clone, Debug)]
pub struct Contact {
    pub p: PlayerKey,
    pub last_pos: Vector3,
    pub last_seen: f32,
    pub last_info: f32,
    pub spot: f32,
    pub visible: bool,
    pub acquired: bool,
    pub acquired_at: f32,
    pub visible_fraction: f32,
    pub head_visible: bool,
    pub chest_visible: bool,
    pub searched: f32,
    pub threatened_me_at: f32,
}
impl Contact {
    fn new(p: PlayerKey, pos: Vector3) -> Self {
        Self { p, last_pos: pos, last_seen: -99.0, last_info: -99.0, spot: 0.0, visible: false, acquired: false, acquired_at: -99.0, visible_fraction: 0.0,
            head_visible: false, chest_visible: false, searched: -99.0, threatened_me_at: -99.0 }
    }
}

/// one bot's mind
pub struct BotBrain {
    pub player: PlayerKey,
    pub skill: BotSkill,
    pub(super) rng: Random,
    #[allow(dead_code)]
    pub(super) phase: f32,
    pub(super) role: Role,
    // life cycle
    pub(super) team_chosen: bool,
    pub(super) spawn_at: f32,
    pub(super) was_alive: bool,
    pub(super) alive_since: f32,
    // memory
    pub(crate) contacts: IndexMap<PlayerKey, Contact>,
    pub(super) target: Option<PlayerKey>,
    pub(super) next_perceive: f32,
    pub(super) next_decide: f32,
    pub(super) last_shot_heard_from: IndexMap<PlayerKey, f32>,
    pub(super) noise_pos: Vector3,
    pub(super) noise_time: f32,
    pub(super) noise_strength: f32,
    pub(super) under_fire_until: f32,
    pub(super) last_damage_taken: f32,
    pub(super) last_damage_from: Vector3,
    pub last_hit_confirmed: f32,
    pub(super) kills: i32,
    pub(super) grenade_danger: Vector3,
    pub(super) grenade_danger_until: f32,
    // decide
    pub(super) mode: Mode,
    pub(super) mode_since: f32,
    pub(super) goal: Vector3,
    pub(super) has_goal: bool,
    pub(super) walk_quietly: bool,
    pub(super) want_crouch: bool,
    pub(super) look_at: Option<Vector3>,
    pub(super) cover_from: Vector3,
    pub(super) hold_until: f32,
    pub(super) next_grenade_try: f32,
    pub(super) roam_picked_at: f32,
    pub(super) hold_target: Option<PlayerKey>,
    pub(super) hold_crouch: bool,
    pub(super) objective_interact: bool,
    pub(super) guard_spot: Vector3,
    pub(super) guard_spot_for: Vector3,
    pub(super) guard_spot_until: f32,
    pub(super) tc_point: Option<usize>,
    pub(super) tc_point_until: f32,
    pub(super) tc_spot: Vector3,
    pub(super) tc_defender: bool,
    pub(super) tc_role_set: bool,
    pub(super) strafe_sign: f32,
    pub(super) strafe_until: f32,
    pub(super) engage_move_decided_at: f32,
    pub(super) engage_stand: bool,
    pub(super) engage_strafe: bool,
    pub(super) closing_in: bool,
    pub(super) next_crouch_decision: f32,
    pub(super) crouch_decided_for: Option<PlayerKey>,
    // motor: view
    pub(super) yaw: f32,
    pub(super) pitch: f32,
    pub(super) yaw_vel: f32,
    pub(super) pitch_vel: f32,
    pub(super) track_start: f32,
    pub(super) aim_off_yaw: f32,
    pub(super) aim_off_pitch: f32,
    pub(super) aim_off_yaw_t: f32,
    pub(super) aim_off_pitch_t: f32,
    pub(super) next_aim_jitter: f32,
    pub(super) recoil_pitch: f32,
    pub(super) recoil_yaw: f32,
    pub(super) aim_head: bool,
    pub(super) turn_toward: Vector3,
    pub(super) turn_until: f32,
    pub(super) glance_until: f32,
    pub(super) next_glance: f32,
    pub(super) glance_at: Vector3,
    // motor: navigation
    pub(super) path: Vec<Vector3>,
    pub(super) path_req: Option<PathRequest>,
    pub(super) path_req_goal: Vector3,
    pub(super) path_idx: usize,
    pub(super) repath_at: f32,
    pub(super) stuck_time: f32,
    pub(super) last_progress_check: f32,
    pub(super) last_progress_pos: Vector3,
    pub(super) jump_pulse_until: f32,
    pub(super) sidestep_until: f32,
    pub(super) sidestep_sign: f32,
    pub(super) blocked_count: i32,
    pub(super) arrived_at: f32,
    pub(super) arrived_goal: Vector3,
    pub(super) direct_until: f32,
    // motor: the command
    pub(super) cmd: cw_wire::serializables::PlayerCmd,
    pub(super) cmd_number: i32,
    pub(super) cmd_acc: f32,
    pub(super) last_motor_usec: u64,
    pub(super) prev_buttons: i32,
    pub(super) want_reload: bool,
    pub(super) want_primary: bool,
    pub(super) want_secondary: bool,
    pub(super) next_reload_try: f32,
    pub(super) next_mode_switch: f32,
    pub(super) next_aim_call: f32,
    pub(super) aim_state: bool,
    pub(super) burst_left: i32,
    pub(super) next_shot_at: f32,
    pub(super) last_clips: i32,
    pub(super) last_weapon: Option<usize>,
    pub(super) single_pressed_last: bool,
    pub(super) grenade_stage: i32,
    pub(super) grenade_stage_at: f32,
    pub(super) grenade_yaw: f32,
    pub(super) grenade_pitch: f32,
    pub(super) firing_until: f32,
    pub(super) pulse_key: i32,
    pub(super) pulse_at: f32,
    pub(super) stall_since: f32,
    pub(super) last_shot_at: f32,
}

impl BotBrain {
    pub fn new(player: PlayerKey, skill: BotSkill, seed: i32) -> Self {
        let mut rng = Random::new(seed);
        let phase = rng.next_double() as f32;
        let mut b = Self {
            player, skill, rng, phase, role: Role::Rifler,
            team_chosen: false, spawn_at: -1.0, was_alive: false, alive_since: 0.0,
            contacts: IndexMap::new(), target: None, next_perceive: 0.0, next_decide: 0.0, last_shot_heard_from: IndexMap::new(),
            noise_pos: Vector3::ZERO, noise_time: -99.0, noise_strength: 0.0, under_fire_until: -1.0, last_damage_taken: -99.0, last_damage_from: Vector3::ZERO,
            last_hit_confirmed: -99.0, kills: 0, grenade_danger: Vector3::ZERO, grenade_danger_until: -1.0,
            mode: Mode::Roam, mode_since: 0.0, goal: Vector3::ZERO, has_goal: false, walk_quietly: false, want_crouch: false, look_at: None,
            cover_from: Vector3::ZERO, hold_until: 0.0, next_grenade_try: 0.0, roam_picked_at: -99.0, hold_target: None, hold_crouch: false,
            objective_interact: false, guard_spot: Vector3::ZERO, guard_spot_for: Vector3::ZERO, guard_spot_until: 0.0,
            tc_point: None, tc_point_until: 0.0, tc_spot: Vector3::ZERO, tc_defender: false, tc_role_set: false,
            strafe_sign: 1.0, strafe_until: 0.0, engage_move_decided_at: -99.0, engage_stand: false, engage_strafe: false, closing_in: false,
            next_crouch_decision: 0.0, crouch_decided_for: None,
            yaw: 0.0, pitch: 0.0, yaw_vel: 0.0, pitch_vel: 0.0, track_start: 0.0, aim_off_yaw: 0.0, aim_off_pitch: 0.0, aim_off_yaw_t: 0.0,
            aim_off_pitch_t: 0.0, next_aim_jitter: 0.0, recoil_pitch: 0.0, recoil_yaw: 0.0, aim_head: false, turn_toward: Vector3::ZERO,
            turn_until: -1.0, glance_until: -1.0, next_glance: 0.0, glance_at: Vector3::ZERO,
            path: Vec::new(), path_req: None, path_req_goal: Vector3::ZERO, path_idx: 0, repath_at: 0.0, stuck_time: 0.0, last_progress_check: 0.0,
            last_progress_pos: Vector3::ZERO, jump_pulse_until: 0.0, sidestep_until: 0.0, sidestep_sign: 1.0, blocked_count: 0,
            arrived_at: -99.0, arrived_goal: Vector3::ZERO, direct_until: 0.0,
            cmd: Default::default(), cmd_number: 0, cmd_acc: 0.0, last_motor_usec: 0, prev_buttons: 0, want_reload: false, want_primary: false,
            want_secondary: false, next_reload_try: 0.0, next_mode_switch: 0.0, next_aim_call: 0.0, aim_state: false, burst_left: 0, next_shot_at: 0.0,
            last_clips: -1, last_weapon: None, single_pressed_last: false, grenade_stage: 0, grenade_stage_at: 0.0, grenade_yaw: 0.0, grenade_pitch: 0.0,
            firing_until: 0.0, pulse_key: 0, pulse_at: 0.0, stall_since: -1.0, last_shot_at: -99.0,
        };
        b.role = b.pick_role();
        b
    }

    /// `R()`
    pub(super) fn r(&mut self) -> f32 { self.rng.next_double() as f32 }
    /// `R(a, b)`
    pub(super) fn rr(&mut self, a: f32, b: f32) -> f32 { a + (b - a) * self.rng.next_double() as f32 }
    /// `Gauss()`
    pub(super) fn gauss(&mut self) -> f32 {
        let u1 = 1.0 - self.rng.next_double();
        let u2 = self.rng.next_double();
        ((-2.0 * u1.ln()).sqrt() * (2.0 * std::f64::consts::PI * u2).cos()) as f32
    }

    pub fn mode_name(&self) -> &'static str { super::decide::MODE_NAMES[self.mode as usize] }

    fn pick_role(&mut self) -> Role {
        let mut r = self.r();
        let sniper = if self.skill.level >= 2 { 0.14 } else { 0.06 };
        if r < sniper { return Role::Sniper; }
        r -= sniper;
        if r < 0.2 { return Role::Smg; }
        if r < 0.3 { return Role::Shotgun; }
        if r < 0.38 { return Role::Gunner; }
        Role::Rifler
    }

    /// `ContactOf(p)`
    pub(super) fn contact_of(&mut self, p: PlayerKey, pos: Vector3) -> &mut Contact { self.contacts.entry(p).or_insert_with(|| Contact::new(p, pos)) }

    /// `PickWeapon(cat, ok)`: reservoir sample
    fn pick_weapon(&mut self, cat: &[WeaponDef], ok: impl Fn(&WeaponDef) -> bool) -> Option<i32> {
        let mut n = 0; let mut pick = -1;
        for w in cat { if ok(w) { n += 1; if self.rng.next_max(n) == 0 { pick = w.index; } } }
        if pick < 0 { None } else { Some(pick) }
    }
}

pub(super) fn flat(v: Vector3) -> Vector3 { Vector3::new(v.x, 0.0, v.z) }

/// `Truthy(o)` on a JSON value (`_ => true` takes null too)
fn truthy(v: &serde_json::Value) -> bool {
    use serde_json::Value as J;
    match v {
        J::Bool(b) => *b,
        J::Number(n) => n.as_f64().map(|f| f != 0.0).unwrap_or(true),
        J::String(s) => s == "1" || s.eq_ignore_ascii_case("true"),
        _ => true,
    }
}

/// `ParseEnum<T>(d, key)`: missing or null is `default(T)` (0); a string by name (ignoring case) or number; else `Convert.ToInt32`
fn parse_enum_of(d: &serde_json::Value, key: &str, names: &[(&str, i32)]) -> i32 {
    match d.get(key) {
        None | Some(serde_json::Value::Null) => 0,
        Some(serde_json::Value::String(s)) => {
            let t = s.trim();
            if let Some((_, v)) = names.iter().find(|(n, _)| n.eq_ignore_ascii_case(t)) { return *v; }
            crate::enums::parse_enum(t, &[]).or_else(|| s.parse::<i32>().ok()).unwrap_or(0)
        }
        Some(v) => crate::weapon::convert_to_int32(v).unwrap_or(0),
    }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    // ------------------------------------------------------------------ what a brain reads of a player
    pub(crate) fn bot_pos(&self, k: PlayerKey) -> Vector3 { self.player_position(k) }
    pub(crate) fn has_controller(&self, k: PlayerKey) -> bool { self.objs.contains_key(&k) }
    /// `EyeOf(p)` (and `Eye`: `Controller.rootCamera.position`)
    pub(crate) fn bot_eye_of(&mut self, k: PlayerKey) -> Vector3 {
        if let Some(o) = self.objs.get_mut(&k) { if let Some(c) = o.obj.root_camera { return o.obj.rig.position(c); } }
        self.player_position(k) + Vector3::UP * 0.7
    }
    /// `BaseNetPlayer.Euler`
    pub(crate) fn bot_euler_of(&self, k: PlayerKey) -> Vector3 { self.objs.get(&k).map(|o| o.mover.state.euler).unwrap_or(Vector3::ZERO) }
    pub(crate) fn bot_is_moving(&self, k: PlayerKey) -> bool {
        match (self.objs.get(&k), self.scene.as_ref()) { (Some(o), Some(s)) => o.mover.is_moving(&s.physics), _ => false }
    }
    pub(crate) fn bot_is_walk(&self, k: PlayerKey) -> bool { self.objs.get(&k).map(|o| o.mover.state.is_walk).unwrap_or(false) }
    pub(crate) fn bot_is_seat(&self, k: PlayerKey) -> bool { self.objs.get(&k).map(|o| o.mover.state.is_seat).unwrap_or(false) }
    /// `Clear(a, b)`: `!Physics.Linecast(a, b, level_layers)`
    pub(crate) fn bot_clear(&self, a: Vector3, b: Vector3) -> bool {
        let Some(s) = self.scene.as_ref() else { return true };
        let h = s.physics.bridge.linecast(a, b, s.physics.level_layers);
        if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; println!("[clear] {} {} {} -> {} {} {} hit {} {} {}", f(a.x), f(a.y), f(a.z), f(b.x), f(b.y), f(b.z), if h.is_some() {"True"} else {"False"}, h.as_ref().map(|h| f(h.distance)).unwrap_or("-1".into()), h.as_ref().and_then(|h| h.collider).and_then(|c| s.physics.colliders.get(&c)).map(|c| c.name.clone()).unwrap_or("-".into())); if let Some(c) = h.as_ref().and_then(|h| h.collider) { println!("[clearhit] layer {} id {:?}", s.physics.bridge.layer_of(c), c); } } // TEMP-CMDLOG
        h.is_none()
    }
    /// `BotNav.Closest(p)` (its one-time check line is printed)
    pub(crate) fn bot_closest(&mut self, p: Vector3) -> Vector3 {
        let mut log = Vec::new();
        let r = self.bots.nav.closest(p, &mut log);
        for l in log { self.print(l); }
        r
    }
    /// `IsEnemy(o)`
    pub(crate) fn bot_is_enemy(&self, b: &BotBrain, o: PlayerKey) -> bool {
        if o == b.player || self.players[o].is_spectactor() { return false; }
        !self.is_team(b.player, o)
    }
    fn bot_nick(&self, k: PlayerKey) -> String { self.players[k].player_info.nick.clone() }

    // ------------------------------------------------------------------ life cycle
    /// `Tick(game)`: (perceive, decide, motor) ms
    pub(crate) fn brain_tick(&mut self, b: &mut BotBrain) -> (f64, f64, f64) {
        let k = b.player;
        if !self.players[k].active || !self.players[k].is_bot { return (0.0, 0.0, 0.0); }
        if !b.team_chosen { self.brain_choose_team(b); }
        if self.players[k].is_spectactor() { return (0.0, 0.0, 0.0); }
        if !self.players[k].is_alive() {
            if b.was_alive { self.brain_on_died(b); }
            self.brain_try_spawn(b);
            return (0.0, 0.0, 0.0);
        }
        if !b.was_alive { self.brain_on_spawned(b); }
        if !self.has_controller(k) || self.slot_of(k).is_none() { return (0.0, 0.0, 0.0); }
        let now = self.bot_now();
        let t0 = Instant::now();
        if now >= b.next_perceive { b.next_perceive = now + 0.1; self.brain_perceive(b, now); }
        let t1 = Instant::now();
        if now >= b.next_decide { b.next_decide = now + 0.2; self.brain_decide(b, now); }
        let t2 = Instant::now();
        self.brain_motor(b, now);
        let t3 = Instant::now();
        let ms = |a: Instant, z: Instant| (z - a).as_secs_f64() * 1000.0;
        (ms(t0, t1), ms(t1, t2), ms(t2, t3))
    }

    fn brain_choose_team(&mut self, b: &mut BotBrain) {
        let mut ty = 0;
        if self.g().is_team_game() {
            let (mut bears, mut usecs) = (0, 0);
            for o in self.g().server_net_players.clone() {
                if o == b.player || self.players[o].is_spectactor() { continue; }
                if self.players[o].is_bear() { bears += 1; } else { usecs += 1; }
            }
            ty = if bears < usecs { 0 } else if usecs < bears { 1 } else { b.rng.next_max(2) };
        }
        self.choose_team_from_client_base(b.player, ty);
        b.team_chosen = true;
        b.spawn_at = self.bot_now() + b.rr(0.8, 2.0);
        if self.bots.settings.debug {
            let n = self.bot_nick(b.player);
            // `(PlayerType)type`: bear 0, usec 1
            self.bot_debug(&format!("{n} team {}", if ty == 0 { "bear" } else { "usec" }));
        }
    }

    fn brain_try_spawn(&mut self, b: &mut BotBrain) {
        let now = self.bot_now();
        if b.spawn_at < 0.0 { b.spawn_at = now + b.rr(0.8, 2.2); }
        if now < b.spawn_at || !self.players[b.player].can_spawn { return; }
        if self.g().is_rouned_game() { return; }
        self.brain_choose_loadout(b);
        b.spawn_at = now + 0.5;
        if self.is_tactical_conquest() {
            let pts: Vec<(Vector3, i32, i32)> = self.tactical_points().iter().map(|t| (t.pos, t.point_state, t.number_of_point)).collect();
            let bear = self.players[b.player].is_bear();
            let mut best = None; let mut best_score = f32::MAX;
            for &(pos, st, n) in &pts {
                if tp_is_enemy(st, bear) != 1 { continue; }
                let mut d = 500.0f32;
                for &(p2, st2, _) in &pts { if tp_is_enemy(st2, bear) != 1 { d = d.min((p2 - pos).magnitude()); } }
                let score = d + b.rr(0.0, 15.0);
                if score < best_score { best_score = score; best = Some(n); }
            }
            if let Some(n) = best { self.base_server_spawn(b.player, Some(n)); return; }
        }
        self.base_server_spawn(b.player, None);
    }

    fn brain_on_spawned(&mut self, b: &mut BotBrain) {
        b.was_alive = true;
        b.alive_since = self.bot_now();
        b.spawn_at = -1.0;
        self.brain_reset_life(b);
        if self.bots.settings.debug {
            let p = self.bot_pos(b.player);
            let (pr, se) = self.slot_of(b.player).map(|s| { let a = &self.player_pool.items[s].ammo; (a.c_primary, a.c_secondary) }).unwrap_or((None, None));
            let name = |w: Option<usize>| w.map(|w| weapon_type_name(self.weapon_pool.items[w].type_)).unwrap_or("-".into());
            let line = format!("{} spawned at {} with {}/{}", self.bot_nick(b.player), unity_v3(p), name(pr), name(se));
            self.bot_debug(&line);
        }
    }

    fn brain_on_died(&mut self, b: &mut BotBrain) {
        b.was_alive = false;
        b.spawn_at = self.bot_now() + b.rr(1.0, 2.5);
        b.path.clear();
        b.target = None;
    }

    /// `Status()`
    pub(crate) fn bot_status(&self, k: PlayerKey) -> String {
        let Some(b) = self.bots.brain_of(k) else { return format!("{} gone", self.players[k].player_info.nick) };
        let p = &self.players[k];
        let f0 = |v: f32| cw_dotnet::fmt::f32_custom_fixed(v, 0);
        let st = if p.is_alive() {
            let q = self.player_position(k);
            format!("{} hp {} at ({},{},{})", b.mode_name(), f0(p.player_info.health), f0(q.x), f0(q.y), f0(q.z))
        } else { "dead".into() };
        let w = self.slot_of(k).and_then(|s| self.player_pool.items[s].ammo.current_weapon());
        let ammo = w.map(|w| { let w = &self.weapon_pool.items[w]; format!("{}/{}", w.state.clips, w.state.bag_size) }).unwrap_or("-".into());
        let (kills, deaths, hits, total) = p.stats.as_ref().map(|s| (s.kills.to_string(), s.deaths.to_string(), s.total_hits.to_string(), s.total_ammo.to_string())).unwrap_or_default();
        format!("{} [{} {}] {} k/d {}/{} hits {}/{} ammo {} path {} nav {}", p.player_info.nick, cw_bots::BotSettings::difficulty_name(b.skill.level),
            if p.is_spectactor() { "spec" } else if p.is_bear() { "bear" } else { "usec" }, st, kills, deaths, hits, total, ammo, b.path.len(), if self.bots.nav.ready() { "y" } else { "n" })
    }

    // ------------------------------------------------------------------ loadout
    /// `Catalog()`
    fn bot_catalog(&mut self) -> Vec<WeaponDef> {
        if let Some(c) = &self.bots.catalog { return c.clone(); }
        use crate::enums::weapon_nature as wn;
        let mut list = Vec::new();
        for (i, d) in self.globals.weapons.iter().enumerate() {
            if d.is_null() { continue; }
            if let Some(v) = d.get("isVisible") { if !truthy(v) { continue; } }
            if let Some(v) = d.get("isSocial") { if truthy(v) { continue; } }
            let use_ = parse_enum_of(d, "weaponUseType", crate::enums::weapon_use_type::NAMES);
            let nat = parse_enum_of(d, "weaponNature", crate::enums::weapon_nature::NAMES);
            if nat == wn::knife || nat == wn::grenade || nat == wn::mortar || nat == wn::none || nat == wn::any { continue; }
            list.push(WeaponDef { index: i as i32, nature: nat, primary: use_ == crate::enums::weapon_use_type::Primary, secondary: use_ == crate::enums::weapon_use_type::Secondary });
        }
        self.print(format!("[bots] weapon catalogue: {} usable weapons", list.len()));
        self.bots.catalog = Some(list.clone());
        list
    }

    fn brain_choose_loadout(&mut self, b: &mut BotBrain) {
        use crate::enums::weapon_nature as wn;
        let cat = self.bot_catalog();
        if cat.is_empty() { return; }
        let want = match b.role { Role::Smg => wn::automatic, Role::Sniper => wn::sniper_rifle, Role::Shotgun => wn::shotgun, Role::Gunner => wn::machinegun, Role::Rifler => wn::assault_rifle };
        let primary = b.pick_weapon(&cat, |w| w.primary && w.nature == want)
            .or_else(|| b.pick_weapon(&cat, |w| w.primary && w.nature == wn::assault_rifle))
            .or_else(|| b.pick_weapon(&cat, |w| w.primary)).unwrap_or(127);
        let secondary = b.pick_weapon(&cat, |w| w.secondary && (w.nature == wn::pistol || w.nature == wn::automatic_pistol))
            .or_else(|| b.pick_weapon(&cat, |w| w.secondary)).unwrap_or(0);
        let kit = b.rng.next_range(0, 5);
        self.set_bot_loadout(b.player, primary, secondary, kit);
    }

    // ------------------------------------------------------------------ perception
    fn brain_perceive(&mut self, b: &mut BotBrain, now: f32) {
        let eye = self.bot_eye_of(b.player);
        let view = super::motor::view_dir(b.yaw, b.pitch);
        let night = self.g().flow.is_night;
        let max_sight = if night { 70.0 } else { 220.0 };
        for o in self.g().server_net_players.clone() {
            if !self.bot_is_enemy(b, o) { continue; }
            let opos = self.bot_pos(o);
            b.contact_of(o, opos);
            if !self.players[o].is_alive() || !self.has_controller(o) {
                let c = &mut b.contacts[&o]; c.visible = false; c.acquired = false; c.spot = 0.0; continue;
            }
            let oe = self.bot_eye_of(o);
            let to = oe - eye;
            let dist = to.magnitude();
            b.contacts[&o].visible = false;
            if dist < max_sight {
                let cos = Vector3::dot(view, to / dist.max(0.01));
                let fov_cos = if dist < 4.0 { -0.2 } else { 0.62 };
                if cos > fov_cos {
                    let chest = oe - Vector3::UP * 0.45; let legs = opos - Vector3::UP * 0.5;
                    let h = self.bot_clear(eye, oe); let ch = self.bot_clear(eye, chest); let lg = !h && !ch && self.bot_clear(eye, legs);
                    let speed = self.bot_velocity(o).magnitude();
                    let seat = self.bot_is_seat(o);
                    let heard = b.last_shot_heard_from.get(&o).copied().unwrap_or(0.0);
                    let (spot_time, reaction) = (b.skill.spot_time, b.skill.reaction_time);
                    let c = &mut b.contacts[&o];
                    c.head_visible = h; c.chest_visible = ch;
                    c.visible_fraction = (if h { 0.4 } else { 0.0 }) + (if ch { 0.45 } else { 0.0 }) + (if lg { 0.15 } else { 0.0 });
                    if c.visible_fraction > 0.0 {
                        c.visible = true;
                        let mut rate = 1.0 / spot_time.max(0.05);
                        rate *= (30.0 / dist.max(1.0)).clamp(0.2, 3.0);
                        rate *= 0.35 + 0.65 * ((cos - fov_cos) / (1.0 - fov_cos)).clamp(0.0, 1.0) * 1.4;
                        rate *= if speed > 2.5 { 1.6 } else if speed > 0.5 { 1.2 } else if seat { 0.6 } else { 0.85 };
                        if now - c.threatened_me_at < 1.5 || now - heard < 1.0 { rate *= 3.0; }
                        if now - c.last_seen < REACQUIRE_WINDOW { rate *= 6.0; }
                        if night { rate *= 0.6; }
                        rate *= 0.5 + c.visible_fraction;
                        c.spot = (c.spot + rate * 0.1).min(1.0);
                        let mut acquired_now = false;
                        if c.spot >= 1.0 && !c.acquired {
                            c.acquired = true;
                            c.acquired_at = if now - c.last_seen < REACQUIRE_WINDOW { now - reaction } else { now };
                            acquired_now = true;
                        }
                        if c.acquired { c.last_seen = now; c.last_info = now; c.last_pos = opos; }
                        if acquired_now { self.brain_on_acquired(b, o, dist); }
                    }
                }
            }
            let c = &mut b.contacts[&o];
            if !c.visible {
                c.spot = (c.spot - if now - c.last_seen < REACQUIRE_WINDOW { 0.04 } else { 0.15 }).max(0.0);
                if c.acquired && now - c.last_seen > 0.6 { c.acquired = false; }
            }
            let visible = c.visible;
            if cw_dotnet::dbg::cmdlog() && self.players[o].player_info.player_id == 5 && self.players[b.player].player_info.player_id == 1 { use cw_dotnet::fmt::f32_to_string as f; let cv = match (self.objs.get(&o), self.scene.as_ref()) { (Some(ob), Some(sc)) => sc.physics.bridge.controller(ob.mover.controller).map(|c| c.velocity).unwrap_or_default(), _ => Default::default() }; let _ = cv; println!("[gate] {} {} {} {} {} {}", self.bots.tick, if visible {"True"} else {"False"}, if self.bot_is_moving(o) {"True"} else {"False"}, if self.bot_is_walk(o) {"True"} else {"False"}, if self.bot_is_seat(o) {"True"} else {"False"}, f(dist)); } // TEMP-CMDLOG
            if !visible && self.bot_is_moving(o) && !self.bot_is_walk(o) && !self.bot_is_seat(o) && dist < 16.0 * b.skill.hearing_range {
                if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; let vv = self.bot_velocity(o); println!("[hear] {} {} {} {} {} {} {} {}", self.bots.tick, self.players[b.player].player_info.player_id, self.players[o].player_info.player_id, f(vv.x), f(vv.y), f(vv.z), f(b.contacts[&o].last_info), f(now)); } // TEMP-CMDLOG
                if self.bot_velocity(o).magnitude() > 2.6 && now - b.contacts[&o].last_info > 0.4 { self.brain_heard(b, o, opos, dist * 0.12, now); }
            }
        }
        // teammates' callouts (delayed: someone has to say it)
        let team_game = self.is_team_game();
        for co in self.bots.callouts.clone() {
            if co.from == b.player || !self.bot_is_enemy(b, co.enemy) { continue; }
            if self.players[co.from].is_bear() != self.players[b.player].is_bear() || !team_game { continue; }
            if now - co.time < 0.8 { continue; }
            let ep = self.bot_pos(co.enemy);
            let c = b.contact_of(co.enemy, ep);
            if co.time > c.last_info && !c.visible { c.last_pos = co.pos; c.last_info = co.time; }
        }
        self.brain_detect_grenades(b, now);
    }

    /// `Heard(c, pos, error, now)`
    pub(super) fn brain_heard(&mut self, b: &mut BotBrain, o: PlayerKey, pos: Vector3, error: f32, now: f32) {
        let (gx, gz) = (b.gauss(), b.gauss());
        let off = Vector3::new(gx, 0.0, gz) * error;
        let me = self.bot_pos(b.player);
        let c = &mut b.contacts[&o];
        c.last_pos = pos + off;
        c.last_info = now;
        let lp = c.last_pos;
        if now - b.noise_time > 2.0 || (pos - me).sqr_magnitude() < (b.noise_pos - me).sqr_magnitude() { b.noise_pos = lp; b.noise_time = now; b.noise_strength = 1.0; }
    }

    /// `HearShot(shooter, pos, radius)`
    pub(crate) fn brain_hear_shot(&mut self, b: &mut BotBrain, shooter: PlayerKey, pos: Vector3, radius: f32) {
        if shooter == b.player || !self.players[b.player].is_alive() || !self.has_controller(b.player) { return; }
        let me = self.bot_pos(b.player);
        let dist = (pos - me).magnitude();
        let r = radius * b.skill.hearing_range;
        if dist > r { return; }
        let now = self.bot_now();
        if self.bot_is_enemy(b, shooter) {
            b.last_shot_heard_from.insert(shooter, now);
            let sp = self.bot_pos(shooter);
            b.contact_of(shooter, sp);
            if !b.contacts[&shooter].visible { self.brain_heard(b, shooter, pos, (dist * 0.1).max(1.0), now); }
            if self.has_controller(shooter) && dist < 60.0 {
                let sv = super::motor::view_dir_of_euler(self.bot_euler_of(shooter));
                let to_me = (self.bot_eye_of(b.player) - self.bot_eye_of(shooter)).normalized();
                if Vector3::dot(sv, to_me) > 0.985 { b.contacts[&shooter].threatened_me_at = now; }
            }
        } else if self.is_team_game() && dist < 40.0 && now - b.noise_time > 3.0 {
            b.noise_pos = pos; b.noise_time = now; b.noise_strength = 0.6;
        }
    }

    /// `TookDamage(attacker, damage)`
    pub(crate) fn brain_took_damage(&mut self, b: &mut BotBrain, attacker: PlayerKey, _damage: f32) {
        let now = self.bot_now();
        b.last_damage_taken = now;
        b.under_fire_until = now + 1.5;
        if !self.bot_is_enemy(b, attacker) { return; }
        let ap = self.bot_pos(attacker);
        b.contact_of(attacker, ap).threatened_me_at = now;
        b.last_damage_from = ap;
        if !b.contacts[&attacker].visible {
            let me = self.bot_pos(b.player);
            self.brain_heard(b, attacker, ap, 1.5f32.max((ap - me).magnitude() * 0.08), now);
            b.turn_toward = b.contacts[&attacker].last_pos; b.turn_until = now + 0.8;
        }
    }

    /// `SawDeath(victim, killer)`
    pub(crate) fn brain_saw_death(&mut self, b: &mut BotBrain, victim: PlayerKey, killer: Option<PlayerKey>) {
        let now = self.bot_now();
        if victim == b.player {
            if let Some(kk) = killer { if self.bot_is_enemy(b, kk) { let kp = self.bot_pos(kk); let c = b.contact_of(kk, kp); c.last_info = now; c.last_pos = kp; } }
            return;
        }
        if let Some(vc) = b.contacts.get_mut(&victim) { vc.acquired = false; vc.visible = false; vc.spot = 0.0; vc.last_info = -99.0; if b.target == Some(victim) { b.target = None; } }
        if killer == Some(b.player) && self.bot_is_enemy(b, victim) {
            b.kills += 1;
            if b.r() < 0.35 * b.skill.teamwork { let r = if b.r() < 0.5 { radio::BEAR_KILLCONFIRMED1 } else { radio::BEAR_KILLCONFIRMED2 }; self.bot_radio(b.player, r, 6.0); }
        } else if self.is_team_game() && !self.bot_is_enemy(b, victim) && killer.map(|kk| self.bot_is_enemy(b, kk)).unwrap_or(false) && self.players[b.player].is_alive() {
            let kk = killer.unwrap();
            let vp = self.bot_pos(victim);
            let d = (vp - self.bot_pos(b.player)).magnitude();
            if d < 45.0 {
                let kp = self.bot_pos(kk);
                let c = b.contact_of(kk, kp);
                if !c.visible && now - c.last_info > 1.0 { c.last_pos = vp + (kp - vp).normalized() * 6.0; c.last_info = now; }
                b.noise_pos = vp; b.noise_time = now; b.noise_strength = 1.0;
            }
        }
    }

    fn brain_on_acquired(&mut self, b: &mut BotBrain, o: PlayerKey, dist: f32) {
        if self.bots.settings.debug {
            let line = format!("{} spotted {} at {} m", self.bot_nick(b.player), self.bot_nick(o), cw_dotnet::fmt::f32_custom_fixed(dist, 0));
            self.bot_debug(&line);
        }
        if self.is_team_game() {
            let p = self.bot_pos(o);
            self.bot_report(b.player, o, p);
            if b.r() < 0.4 * b.skill.teamwork { self.bot_radio(b.player, radio::BEAR_CONTACT, 5.0); }
        }
    }

    /// `DetectGrenades(game, now)`
    fn brain_detect_grenades(&mut self, b: &mut BotBrain, now: f32) {
        let me = self.bot_pos(b.player);
        for e in self.server_entities() {
            if self.entity_state(e).type_ != crate::entities::entity_type::GRENADE { continue; }
            let gp = self.entity_position(e);
            let d = (gp - me).magnitude();
            if d > 9.0 { continue; }
            let eye = self.bot_eye_of(b.player);
            if d < 4.0 || self.bot_clear(eye, gp + Vector3::UP * 0.2) {
                b.grenade_danger = gp; b.grenade_danger_until = now + 2.2;
                if b.r() < 0.3 * b.skill.teamwork { self.bot_radio(b.player, radio::BEAR_GRENADE, 3.0); }
            }
        }
    }
}

/// `TacticalPoint.isEnemy(player)`: 0 neutral, 1 ours, -1 theirs
pub(super) fn tp_is_enemy(point_state: i32, is_bear: bool) -> i32 {
    use crate::tactical_conquest::point_state as ps;
    if point_state == ps::NEUTRAL { return 0; }
    if (point_state == ps::BEAR_HOME_BASE || point_state == ps::BEAR_CAPTURED) && is_bear { return 1; }
    if (point_state == ps::USEC_HOME_BASE || point_state == ps::USEC_CAPTURED) && !is_bear { return 1; }
    -1
}

/// `Weapons.ToString()`
pub(super) fn weapon_type_name(t: i32) -> String { crate::enums::weapons::NAMES.iter().find(|(_, v)| *v == t).map(|(n, _)| n.to_string()).unwrap_or_else(|| t.to_string()) }

/// `Vector3.ToString()` (Vectors.cs:156: `({0:F1}, {1:F1}, {2:F1})`)
pub(super) fn unity_v3(v: Vector3) -> String {
    let f = |x: f32| cw_dotnet::fmt::f32_custom_fixed(x, 1);
    format!("({}, {}, {})", f(v.x), f(v.y), f(v.z))
}

impl BotBrain {
    /// the oracle's state.jsonl `bot` object (`BotBrain.OracleView`): mode, target, goal, path length and index, the
    /// target contact's last known position
    pub(crate) fn oracle_view(&self) -> (String, Option<PlayerKey>, Option<Vector3>, usize, usize, Vector3) {
        let last = self.target.and_then(|t| self.contacts.get(&t)).map(|c| c.last_pos).unwrap_or(Vector3::ZERO);
        (format!("{:?}", self.mode), self.target, self.has_goal.then_some(self.goal), self.path.len(), self.path_idx, last)
    }
}
