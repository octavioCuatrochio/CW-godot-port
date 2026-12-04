//! `BotBrain.Decide` (BotBrain.Decide.cs): what to do.
use super::brain::{flat, radio, tp_is_enemy, unity_v3, BotBrain};
use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use cw_math::Vector3;
use cw_net::Transport;

/// `BotBrain.Mode`
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Mode { Roam = 0, Engage = 1, Seek = 2, Investigate = 3, Hold = 4, Cover = 5, Objective = 6, Dodge = 7 }
pub const MODE_NAMES: [&str; 8] = ["Roam", "Engage", "Seek", "Investigate", "Hold", "Cover", "Objective", "Dodge"];

/// `ZoneBounds(tp)` as (min, max)
type Bounds = (Vector3, Vector3);
fn b_center(b: &Bounds) -> Vector3 { (b.0 + b.1) * 0.5 }

impl<T: Transport, B: BackendApi> World<T, B> {
    pub(super) fn brain_set_mode(&mut self, b: &mut BotBrain, m: Mode, now: f32) {
        if m == b.mode { return; }
        if self.bots.settings.debug {
            let line = format!("{}: {} -> {}", self.players[b.player].player_info.nick, MODE_NAMES[b.mode as usize], MODE_NAMES[m as usize]);
            self.bot_debug(&line);
        }
        b.mode = m; b.mode_since = now;
    }

    /// `ResetLife()`
    pub(super) fn brain_reset_life(&mut self, b: &mut BotBrain) {
        b.mode = Mode::Roam; b.mode_since = self.bot_now(); b.has_goal = false; b.target = None; b.look_at = None;
        b.path.clear(); b.stuck_time = 0.0; b.want_crouch = false; b.walk_quietly = false;
        for c in b.contacts.values_mut() { c.acquired = false; c.visible = false; c.spot = 0.0; }
        b.yaw = self.bot_euler_of(b.player).y; b.pitch = 0.0; b.yaw_vel = 0.0; b.pitch_vel = 0.0;
        b.aim_off_yaw = 0.0; b.aim_off_pitch = 0.0; b.recoil_pitch = 0.0;
        b.burst_left = 0; b.next_shot_at = 0.0;
        b.roam_picked_at = -99.0;
        b.tc_point = None; b.tc_role_set = false; b.tc_spot = Vector3::ZERO; b.guard_spot_until = 0.0;
    }

    /// `HealthFrac`
    pub(super) fn brain_health_frac(&self, b: &BotBrain) -> f32 {
        (self.players[b.player].player_info.health / self.globals.cvars.g_base_health_amount.max(1.0)).clamp(0.0, 1.0)
    }

    /// `Weapon`: `Player.Ammo?.CurrentWeapon`
    pub(super) fn brain_weapon(&self, b: &BotBrain) -> Option<usize> { self.slot_of(b.player).and_then(|s| self.player_pool.items[s].ammo.current_weapon()) }

    /// `Reloading`: one of the reload's timed steps is pending (clears a stale `ServerReloadStart`)
    pub(super) fn brain_reloading(&mut self, b: &BotBrain) -> bool {
        let Some(s) = self.slot_of(b.player) else { return false };
        let scheme = self.reload_scheme();
        let a = &mut self.player_pool.items[s].ammo;
        let pending = a.g.is_invoking("AfterReload") || a.g.is_invoking("AfterReloadStart") || a.g.is_invoking("InsertClip");
        if !pending && a.state.server_reload_start && scheme != crate::globals::RELOAD_OLD_SYNCHRONOUS { a.state.server_reload_start = false; }
        pending
    }

    /// `Decide(game, now)`
    pub(super) fn brain_decide(&mut self, b: &mut BotBrain, now: f32) {
        let me = self.bot_pos(b.player);

        // 0. a grenade at my feet beats everything
        if now < b.grenade_danger_until {
            self.brain_set_mode(b, Mode::Dodge, now);
            let mut away = me - b.grenade_danger; away.y = 0.0;
            if away.sqr_magnitude() < 0.01 { let (x, z) = (b.rr(-1.0, 1.0), b.rr(-1.0, 1.0)); away = Vector3::new(x, 0.0, z); }
            let g = self.bot_closest(me + away.normalized() * 8.0);
            self.brain_set_goal(b, g, now);
            b.walk_quietly = false; b.want_crouch = false;
            return;
        }

        // 1. the best visible threat
        let mut best: Option<PlayerKey> = None; let mut best_score = f32::MIN;
        let mut visible_enemies = 0;
        let eye = self.bot_eye_of(b.player);
        let keys: Vec<PlayerKey> = b.contacts.keys().copied().collect();
        for ck in keys {
            let c = &b.contacts[&ck];
            if !c.acquired || !c.visible || !self.players[c.p].is_alive() { continue; }
            visible_enemies += 1;
            let p = c.p;
            let d = (self.bot_pos(p) - me).magnitude();
            let mut score = 100.0 / d.max(1.0);
            let his_view = super::motor::view_dir_of_euler(self.bot_euler_of(p));
            let his_eye = self.bot_eye_of(p);
            if Vector3::dot(his_view, (eye - his_eye).normalized()) > 0.95 { score += 8.0; }
            if now - b.contacts[&ck].threatened_me_at < 2.0 { score += 10.0; }
            score += (1.0 - (self.players[p].player_info.health / 100.0).clamp(0.0, 1.0)) * 5.0;
            if b.target == Some(ck) { score += 6.0; }
            if score > best_score { best_score = score; best = Some(ck); }
        }
        if best.is_some() && b.target != best {
            let bk = best.unwrap();
            if let Some(t) = b.target { if b.contacts[&t].visible { let rt = b.skill.reaction_time; let c = &mut b.contacts[&bk]; c.acquired_at = c.acquired_at.max(now - rt * 0.5); } }
            b.target = best;
            b.track_start = now;
            b.burst_left = 0;
        } else if best.is_none() {
            if let Some(t) = b.target { if !b.contacts[&t].acquired || !self.players[t].is_alive() { b.target = None; } }
        }

        let w = self.brain_weapon(b);
        let clips = w.map(|w| self.weapon_pool.items[w].state.clips).unwrap_or(0);
        let mag = w.map(|w| self.weapon_pool.items[w].mag_size.max(1)).unwrap_or(1);

        if let Some(t) = b.target {
            self.brain_set_mode(b, Mode::Engage, now);
            let dist = (self.bot_pos(t) - me).magnitude();
            let hf = self.brain_health_frac(b);
            let outgunned = (visible_enemies >= 2 && hf < 0.6) || (hf < 0.3 && dist > 8.0);
            let cond = (outgunned && b.r() < 0.6) || (self.brain_reloading(b) && dist > 6.0);
            if cond && self.brain_find_cover(b, t, now) { self.brain_set_mode(b, Mode::Cover, now); return; }
            self.brain_plan_engage_movement(b, dist, now);
            return;
        }

        // 2. reload in a quiet moment
        if let Some(wi) = w {
            if (clips as f32) < mag as f32 * 0.45 && !self.weapon_pool.items[wi].empty() && !self.brain_reloading(b) && now - last_enemy_seen_any(b) > 1.5 { b.want_reload = true; }
        }
        // pistol out after a fight: back to the primary
        if let Some(s) = self.slot_of(b.player) {
            let a = &self.player_pool.items[s].ammo;
            if a.state.equiped == crate::weapon::equiped::SECONDARY && a.c_primary.map(|p| !self.weapon_pool.items[p].empty()).unwrap_or(false) && now - last_enemy_seen_any(b) > 2.0 { b.want_primary = true; }
        }

        // 3. finished taking cover / holding: re-evaluate
        if b.mode == Mode::Cover && (self.brain_reloading(b) || (b.has_goal && now - b.mode_since < 4.0)) {
            b.look_at = Some(b.cover_from + Vector3::UP * 1.5);
            return;
        }
        if b.mode == Mode::Hold && now < b.hold_until { brain_hold_angle(b); return; }

        // 4. somebody I know about: chase him, or hold the angle he'll come from
        let mut recent: Option<PlayerKey> = None; let mut recent_score = f32::MIN;
        for (ck, c) in b.contacts.iter() {
            if !self.players[c.p].is_alive() || !self.bot_is_enemy(b, c.p) { continue; }
            let age = now - c.last_info;
            if age > 12.0 || c.searched > c.last_info { continue; }
            let s = -age * 2.0 - (c.last_pos - me).magnitude() * 0.05;
            if s > recent_score { recent_score = s; recent = Some(*ck); }
        }
        let objective_mode = self.is_tactical_conquest() || (self.is_target_designation() && self.placement().is_some());
        if let Some(r) = recent { if objective_mode && (b.contacts[&r].last_pos - me).magnitude() > 18.0 + 25.0 * b.skill.aggression { recent = None; } }
        if let Some(r) = recent {
            let last_pos = b.contacts[&r].last_pos;
            let d = (last_pos - me).magnitude();
            if self.brain_try_grenade(b, r, now) { return; }
            let hf = self.brain_health_frac(b);
            let ag = b.skill.aggression * if hf < 0.5 { 0.5 } else { 1.0 };
            let hold = b.r() > ag && now - b.contacts[&r].last_seen < 4.0 && b.mode != Mode::Seek && d > 6.0;
            if hold && b.mode != Mode::Hold {
                self.brain_set_mode(b, Mode::Hold, now);
                b.hold_until = now + b.rr(1.5, 4.5) * (1.3 - b.skill.aggression);
                b.hold_target = Some(r);
                b.hold_crouch = b.skill.level >= 1 && b.r() < 0.5;
                brain_hold_angle(b);
                return;
            }
            if d < 2.5 || recently_arrived_at(b, last_pos, now) {
                b.contacts[&r].searched = now;
                if self.bots.settings.debug {
                    let line = format!("{} searched {}'s last spot", self.players[b.player].player_info.nick, self.players[r].player_info.nick);
                    self.bot_debug(&line);
                }
                self.brain_set_mode(b, Mode::Roam, now); b.has_goal = false;
                self.brain_roam(b, now);
                return;
            }
            self.brain_set_mode(b, Mode::Seek, now);
            self.brain_set_goal(b, last_pos, now);
            b.walk_quietly = d < 18.0 && b.skill.level >= 1 && b.r() < 0.4 + 0.5 * b.skill.check_corners;
            b.want_crouch = false;
            b.look_at = Some(last_pos + Vector3::UP * 0.7);
            return;
        }

        // 5. a fresh noise (a shot, a teammate dying)
        if now - b.noise_time < 8.0 && (b.noise_pos - me).magnitude() > 3.0 && !recently_arrived_at(b, b.noise_pos, now) && (!objective_mode || (b.noise_pos - me).magnitude() < 20.0) {
            self.brain_set_mode(b, Mode::Investigate, now);
            let np = b.noise_pos;
            self.brain_set_goal(b, np, now);
            b.walk_quietly = (np - me).magnitude() < 20.0 && b.r() < b.skill.check_corners;
            b.want_crouch = false;
            b.look_at = Some(np + Vector3::UP * 0.7);
            return;
        }

        // 6. the objective, or hunt
        if b.mode != Mode::Objective { b.look_at = None; b.want_crouch = false; }
        if let Some((obj, interact)) = self.brain_objective_goal(b, now) {
            self.brain_set_mode(b, Mode::Objective, now);
            self.brain_set_goal(b, obj, now);
            b.objective_interact = interact;
            b.walk_quietly = false;
            return;
        }
        b.objective_interact = false;
        self.brain_roam(b, now);
    }

    // ------------------------------------------------------------------ roaming
    fn brain_roam(&mut self, b: &mut BotBrain, now: f32) {
        if b.mode != Mode::Roam { self.brain_set_mode(b, Mode::Roam, now); b.has_goal = false; }
        b.walk_quietly = false; b.want_crouch = false; b.look_at = None;
        let me = self.bot_pos(b.player);
        let arrived = b.has_goal && flat(b.goal - me).magnitude() < 2.5;
        if b.has_goal && !arrived && now - b.roam_picked_at < 25.0 { return; }
        let team_game = self.is_team_game();
        let my_bear = self.players[b.player].is_bear();
        // teammates' goals (the other brains: this one is out of its slot)
        let mates: Vec<Vector3> = self.bots.brains.iter().flatten()
            .filter(|o| o.has_goal && team_game && self.players[o.player].is_bear() == my_bear).map(|o| o.goal).collect();
        let mut pick = me; let mut best_score = f32::MIN;
        let teamwork = b.skill.teamwork;
        let nick = self.players[b.player].player_info.nick.clone(); // TEMP-CMDLOG
        let mut consider = |b: &mut BotBrain, p: Vector3, weight: f32| {
            let d = (p - me).magnitude();
            if d < 6.0 { return; }
            let mut s = weight + b.rr(0.0, 1.2) - d / 120.0;
            for g in &mates { if (*g - p).sqr_magnitude() < 400.0 { s -= 0.8 * teamwork; } }
            if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; println!("[roam] {} p {} {} {} w {} s {}", nick, f(p.x), f(p.y), f(p.z), f(weight), f(s)); } // TEMP-CMDLOG
            if s > best_score { best_score = s; pick = p; }
        };
        for h in self.bots.hotspots.clone() { consider(b, h.pos, (h.weight * super::decay(now - h.time)).min(3.0) * (0.4 + b.skill.aggression)); }
        let n = self.bots.nav.spots().len();
        if n > 0 { for _ in 0..10 { let i = b.rng.next_max(n as i32) as usize; let sp = self.bots.nav.spots()[i]; consider(b, sp, 0.3); } }
        for (is_bear, pos) in self.bot_spawn_points() { if !team_game || is_bear != my_bear { consider(b, pos, 0.5); } }
        if best_score == f32::MIN {
            let (x, z) = (b.rr(-20.0, 20.0), b.rr(-20.0, 20.0));
            pick = me + Vector3::new(x, 0.0, z);
        }
        self.brain_set_goal(b, pick, now);
        b.roam_picked_at = now;
    }

    /// `SpawnPoints()`: every active `SpawnPoint` of the level (scanned once per map)
    fn bot_spawn_points(&mut self) -> Vec<(bool, Vector3)> {
        if self.bots.spawn_points.is_none() {
            // `FindObjectsOfType(typeof(SpawnPoint))`: active objects only
            self.bots.spawn_points = Some(self.level.spawn_points.iter().filter(|s| s.active).map(|s| (s.is_bear, s.pos)).collect());
        }
        self.bots.spawn_points.clone().unwrap()
    }

    // ------------------------------------------------------------------ objectives
    fn brain_objective_goal(&mut self, b: &mut BotBrain, now: f32) -> Option<(Vector3, bool)> {
        let me = self.bot_pos(b.player);
        if self.is_tactical_conquest() { return self.brain_conquest_goal(b, me, now).map(|p| (p, false)); }
        let round_going = self.game.as_ref().map(|g| g.state) == Some(crate::world::MatchState::RoundGoing);
        if self.is_target_designation() && round_going {
            let (site, st) = { let pl = self.placement()?; (pl.pos, pl.state) };
            use crate::target_designation::placement_state as pst;
            let attacker = self.players[b.player].is_bear() == self.is_bear_placement();
            let d = (site - me).magnitude();
            let my_job = (attacker && (st == pst::READY || st == pst::PLACING)) || (!attacker && (st == pst::WAITING_BOMBER || st == pst::DEPLACING));
            if my_job {
                if self.players[b.player].player_info.buffs & 16 != 0 {
                    b.look_at = Some(site + flat(me - site).normalized() * 10.0 + Vector3::UP * 1.5);
                    return Some((me, true));
                }
                let pos = if d < 3.0 { let (x, z) = (b.gauss(), b.gauss()); site + Vector3::new(x, 0.0, z) * 1.5 } else { site };
                return Some((pos, false));
            }
            if st != pst::NONE && st != pst::BOMBED {
                if b.guard_spot_for != site || now > b.guard_spot_until {
                    b.guard_spot_for = site; b.guard_spot_until = now + b.rr(10.0, 20.0);
                    let ang = b.rr(0.0, 6.283); let r = b.rr(6.0, 14.0);
                    b.guard_spot = self.bot_closest(site + Vector3::new(ang.cos() * r, 0.0, ang.sin() * r));
                }
                if (b.guard_spot - me).magnitude() < 2.0 { b.look_at = Some(site + Vector3::UP * 1.0); b.want_crouch = b.r() < 0.4; return Some((me, false)); }
                return Some((b.guard_spot, false));
            }
        }
        None
    }

    // ------------------------------------------------------------------ tactical conquest
    fn brain_conquest_goal(&mut self, b: &mut BotBrain, me: Vector3, now: f32) -> Option<Vector3> {
        if !b.tc_role_set { b.tc_role_set = true; b.tc_defender = b.r() > 0.45 + b.skill.aggression * 0.4; }
        let bear = self.players[b.player].is_bear();
        let state_of = |w: &Self, i: usize| w.tactical_points()[i].point_state;
        let mine = b.tc_point.map(|i| tp_is_enemy(state_of(self, i), bear) == 1).unwrap_or(false);
        let rechoose = match b.tc_point {
            None => true,
            Some(i) => now > b.tc_point_until || (mine && !b.tc_defender) || (!mine && b.tc_defender && tp_is_enemy(state_of(self, i), bear) != 1 && now - b.mode_since > 3.0),
        };
        if rechoose { self.brain_choose_conquest_point(b, me, now); }
        let i = b.tc_point?;
        let tp_pos = self.tactical_points()[i].pos;
        let in_zone = self.bot_in_zone(i, me);
        if !in_zone {
            if b.tc_spot == Vector3::ZERO { b.tc_spot = self.brain_zone_spot(b, i); }
            return Some(b.tc_spot);
        }
        if b.tc_spot == Vector3::ZERO || (b.tc_spot - tp_pos).sqr_magnitude() > 64.0 { b.tc_spot = self.brain_zone_spot(b, i); }
        if flat(b.tc_spot - me).magnitude() > 1.0 { return Some(b.tc_spot); }
        let mut threat = None; let mut td = f32::MAX;
        for (j, tp) in self.tactical_points().iter().enumerate() {
            if j != i && tp_is_enemy(tp.point_state, bear) != 1 { let x = (tp.pos - me).magnitude(); if x < td { td = x; threat = Some(tp.pos); } }
        }
        if let Some(tpos) = threat { if now >= b.glance_until { b.look_at = Some(tpos + Vector3::UP * 1.5); } }
        b.want_crouch = if b.skill.level >= 1 && b.r() < 0.04 { !b.want_crouch } else { b.want_crouch };
        Some(me)
    }

    /// `ZoneBounds(tp)`: the first trigger collider's `bounds`, else 6 x 4 x 6 m round the point
    fn bot_zone_bounds(&self, i: usize) -> Bounds {
        let tp = &self.tactical_points()[i];
        if let (Some(&(go, _)), Some(s)) = (tp.trigger_colliders.first(), self.scene.as_ref()) {
            if let Some(&(pos, size)) = s.physics.trigger_bounds.get(&go) { return (pos, pos + size); }
        }
        let ext = Vector3::new(3.0, 2.0, 3.0);
        (tp.pos - ext, tp.pos + ext)
    }

    fn bot_in_zone(&self, i: usize, p: Vector3) -> bool {
        let (mn, mx) = self.bot_zone_bounds(i);
        p.x > mn.x + 0.3 && p.x < mx.x - 0.3 && p.z > mn.z + 0.3 && p.z < mx.z - 0.3 && p.y > mn.y - 2.0 && p.y < mx.y + 1.0
    }

    fn brain_zone_spot(&mut self, b: &mut BotBrain, i: usize) -> Vector3 {
        let bb = self.bot_zone_bounds(i);
        for _ in 0..12 {
            let (x, z) = (b.rr(bb.0.x, bb.1.x), b.rr(bb.0.z, bb.1.z));
            let q = Vector3::new(x, b_center(&bb).y, z);
            let m = self.bot_closest(q);
            if self.bot_in_zone(i, m + Vector3::UP * 0.9) { return m; }
        }
        self.tactical_points()[i].pos
    }

    fn brain_choose_conquest_point(&mut self, b: &mut BotBrain, me: Vector3, now: f32) {
        let bear = self.players[b.player].is_bear();
        let pts: Vec<(Vector3, i32, i32, bool, i32)> = self.tactical_points().iter().map(|t| (t.pos, t.point_state, t.players_needed, t.in_action(), t.number_of_point)).collect();
        let going_to: Vec<Option<usize>> = self.bots.brains.iter().flatten()
            .filter(|o| self.players[o.player].is_alive() && self.players[o.player].is_bear() == bear).map(|o| o.tc_point).collect();
        let mut best = None; let mut best_score = f32::MAX;
        for (i, &(pos, st, needed, in_action, _)) in pts.iter().enumerate() {
            use crate::tactical_conquest::point_state as ps;
            if st == ps::BEAR_HOME_BASE || st == ps::USEC_HOME_BASE { continue; }
            let rel = tp_is_enemy(st, bear);
            if if b.tc_defender { rel != 1 } else { rel == 1 } { continue; }
            let mut score = (pos - me).magnitude();
            let going = going_to.iter().filter(|g| **g == Some(i)).count() as i32;
            score += 0.max(going - needed.max(1)) as f32 * 40.0 * b.skill.teamwork;
            if !b.tc_defender && rel == 0 { score -= 15.0; }
            if !b.tc_defender && in_action { score -= 20.0; }
            if b.tc_defender { score -= if in_action { 60.0 } else { 0.0 }; }
            score += b.rr(0.0, 20.0);
            if score < best_score { best_score = score; best = Some(i); }
        }
        if best.is_none() && b.tc_defender { b.tc_defender = false; self.brain_choose_conquest_point(b, me, now); return; }
        if best != b.tc_point {
            b.tc_spot = Vector3::ZERO;
            if self.bots.settings.debug {
                if let Some(i) = best {
                    let (pos, st, _, _, num) = pts[i];
                    let feet = super::motor::feet(self.bot_pos(b.player));
                    let dest = self.bot_closest(pos);
                    let mut dbg = Vec::new();
                    self.bots.nav.path(feet, dest, &mut dbg);
                    let end = dbg.last().copied().unwrap_or(me);
                    let zb = self.bot_zone_bounds(i);
                    let mesh = self.bot_closest(pos);
                    let line = format!("{} {} point {} ({}) at {}, zone {}..{}, mesh {}, path end {} ({} pts) from {}", self.players[b.player].player_info.nick,
                        if b.tc_defender { "defends" } else { "attacks" }, num, crate::tactical_conquest::point_state_name(st), unity_v3(pos), unity_v3(zb.0), unity_v3(zb.1),
                        unity_v3(mesh), unity_v3(end), dbg.len(), unity_v3(me));
                    self.bot_debug(&line);
                }
            }
        }
        b.tc_point = best;
        b.tc_point_until = now + b.rr(15.0, 30.0);
    }

    // ------------------------------------------------------------------ cover
    /// `FindCover(threat, now)`
    fn brain_find_cover(&mut self, b: &mut BotBrain, threat: PlayerKey, now: f32) -> bool {
        let me = self.bot_pos(b.player);
        let te = self.bot_eye_of(threat);
        let tpos = self.bot_pos(threat);
        let mut best = Vector3::ZERO; let mut best_score = f32::MAX; let mut found = false;
        for k in 0..16 {
            let ang = k as f32 * std::f32::consts::PI * 2.0 / 16.0 + b.rr(-0.2, 0.2);
            let r = b.rr(2.5, 10.0);
            let c = self.bot_closest(me + Vector3::new(ang.cos() * r, 0.0, ang.sin() * r));
            if self.bots.nav.ready() && (c - me).magnitude() > 14.0 { continue; }
            let chest = c + Vector3::UP * 1.2;
            if self.bot_clear(te, chest) { continue; }
            if self.bot_clear(te, c + Vector3::UP * 1.6) { continue; }
            let toward = Vector3::dot(flat(c - me).normalized(), flat(tpos - me).normalized());
            let score = (c - me).magnitude() + toward.max(0.0) * 6.0;
            if score < best_score { best_score = score; best = c; found = true; }
        }
        if !found { return false; }
        b.cover_from = tpos;
        self.brain_set_goal(b, best, now);
        b.walk_quietly = false;
        b.want_crouch = false;
        if b.r() < 0.4 * b.skill.teamwork { let r = if self.brain_reloading(b) { radio::BEAR_COVERME1 } else { radio::BEAR_NEEDHELP }; self.bot_radio(b.player, r, 6.0); }
        if let Some(w) = self.brain_weapon(b) { let w = &self.weapon_pool.items[w]; if (w.state.clips as f32) < w.mag_size as f32 * 0.5 { b.want_reload = true; } }
        true
    }

    // ------------------------------------------------------------------ grenades
    fn brain_try_grenade(&mut self, b: &mut BotBrain, ck: PlayerKey, now: f32) -> bool {
        let Some(s) = self.slot_of(b.player) else { return false };
        if now < b.next_grenade_try || self.player_pool.items[s].ammo.state.grenade_count <= 0 { return false; }
        b.next_grenade_try = now + 3.0;
        if b.skill.level == 0 && b.r() < 0.6 { return false; }
        let (last_seen, last_pos) = (b.contacts[&ck].last_seen, b.contacts[&ck].last_pos);
        let age = now - last_seen;
        if !(1.2..=6.0).contains(&age) { return false; }
        let to = last_pos - self.bot_pos(b.player);
        let d = flat(to).magnitude();
        if !(8.0..=32.0).contains(&d) { return false; }
        let eye = self.bot_eye_of(b.player);
        if self.bot_clear(eye, last_pos + Vector3::UP * 0.8) { return false; }
        if self.is_team_game() {
            for o in self.g().server_net_players.clone() {
                if o != b.player && self.players[o].is_alive() && !self.bot_is_enemy(b, o) && (self.bot_pos(o) - last_pos).magnitude() < 7.0 { return false; }
            }
        }
        let Some((gy, gp)) = self.brain_grenade_angles(b, last_pos) else { return false };
        b.grenade_yaw = gy; b.grenade_pitch = gp; b.grenade_stage = 1; b.grenade_stage_at = now;
        if self.bots.settings.debug {
            let line = format!("{} grenades {} at {} m", self.players[b.player].player_info.nick, self.players[ck].player_info.nick, cw_dotnet::fmt::f32_custom_fixed(d, 0));
            self.bot_debug(&line);
        }
        if b.r() < 0.5 * b.skill.teamwork { self.bot_radio(b.player, radio::BEAR_GRENADE2, 3.0); }
        true
    }

    /// `GrenadeAngles(at)`: a lob at 20 m/s * throwPowerMult, gravity 9.81, under the fuse, its first metres clear
    fn brain_grenade_angles(&mut self, b: &mut BotBrain, at: Vector3) -> Option<(f32, f32)> {
        let from = self.bot_eye_of(b.player);
        let to = at + Vector3::UP * 0.3 - from;
        let x = flat(to).magnitude(); let y = to.y;
        let tpm = self.slot_of(b.player).map(|s| self.player_pool.items[s].ammo.throw_power_mult).unwrap_or(1.0);
        let v = 20.0 * tpm.max(0.1); let g = 9.81f32;
        let disc = v * v * v * v - g * (g * x * x + 2.0 * y * v * v);
        if disc < 0.0 { return None; }
        let sq = (disc as f64).sqrt() as f32;
        let low = ((v * v - sq) as f64).atan2((g * x) as f64) as f32;
        let high = ((v * v + sq) as f64).atan2((g * x) as f64) as f32;
        let flat_dir = flat(to).normalized();
        let _ = self.bot_dir_to_angles(flat_dir);
        for a in [low, high] {
            let t = x / (v * (a as f64).cos() as f32);
            if t > 2.6 { continue; }
            let dir = flat_dir * (a as f64).cos() as f32 + Vector3::UP * (a as f64).sin() as f32;
            let mut ok = true; let mut prev = from;
            for i in 1..=8 {
                let ti = t * i as f32 / 8.0;
                let pnt = from + dir * v * ti + Vector3::UP * (-0.5 * g * ti * ti);
                if i <= 5 && !self.bot_clear(prev, pnt) { ok = false; break; }
                prev = pnt;
            }
            if !ok { continue; }
            return Some(self.bot_dir_to_angles(dir));
        }
        None
    }

    // ------------------------------------------------------------------ combat movement
    fn brain_plan_engage_movement(&mut self, b: &mut BotBrain, dist: f32, now: f32) {
        use crate::enums::weapon_nature as wn;
        let nature = self.brain_weapon(b).map(|w| self.weapon_pool.items[w].weapon_nature).unwrap_or(wn::assault_rifle);
        b.has_goal = false; b.path.clear();
        b.look_at = None;
        b.walk_quietly = false;
        let ideal = match nature { wn::shotgun => 6.0, wn::automatic | wn::automatic_pistol | wn::pistol => 12.0, wn::sniper_rifle => 40.0, wn::machinegun => 22.0, _ => 18.0 };
        let t = b.target.unwrap();
        if dist > ideal * 2.2 && b.r() < b.skill.aggression && nature != wn::sniper_rifle {
            let tp = self.bot_pos(t);
            self.brain_set_goal(b, tp, now);
            b.closing_in = true;
        } else { b.closing_in = false; }
        if now >= b.next_crouch_decision || b.target != b.crouch_decided_for {
            b.next_crouch_decision = now + b.rr(1.5, 3.0);
            b.crouch_decided_for = b.target;
            let thr = b.contacts[&t].threatened_me_at;
            b.want_crouch = dist > 22.0 && b.r() < b.skill.counter_strafe * 0.6 && thr < now - 1.0;
        }
        if now - b.engage_move_decided_at > b.rr(0.35, 0.8) {
            b.engage_move_decided_at = now;
            b.engage_stand = b.r() < b.skill.counter_strafe;
            b.engage_strafe = dist < 8.0 || b.r() < b.skill.strafe_in_fight;
            if b.r() < 0.6 { b.strafe_sign = -b.strafe_sign; }
            b.strafe_until = now + b.rr(0.2, 0.55);
        }
    }

    /// `SetGoal(g, now)`
    pub(super) fn brain_set_goal(&mut self, b: &mut BotBrain, g: Vector3, now: f32) {
        if b.has_goal && (g - b.goal).sqr_magnitude() < 4.0 && !b.path.is_empty() { return; }
        b.goal = g; b.has_goal = true; b.repath_at = now;
    }
}

fn last_enemy_seen_any(b: &BotBrain) -> f32 {
    let mut t = -99.0f32;
    for c in b.contacts.values() { if c.last_seen > t { t = c.last_seen; } }
    t
}

/// `HoldAngle(now)`
fn brain_hold_angle(b: &mut BotBrain) {
    b.has_goal = false; b.path.clear();
    b.want_crouch = b.hold_crouch;
    b.walk_quietly = true;
    if let Some(h) = b.hold_target { b.look_at = Some(b.contacts[&h].last_pos + Vector3::UP * 0.7); }
}

/// `RecentlyArrivedAt(g, now)`
pub(super) fn recently_arrived_at(b: &BotBrain, g: Vector3, now: f32) -> bool { now - b.arrived_at < 4.0 && (b.arrived_goal - g).sqr_magnitude() < 16.0 }
