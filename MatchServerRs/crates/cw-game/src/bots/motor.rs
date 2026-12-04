//! `BotBrain.Motor` (BotBrain.Motor.cs): aim, movement, firing, the command.
//!
//! The game's view: euler (x = pitch - 90, y = yaw); a shot leaves along `Quaternion.Euler(euler.x + 90, euler.y, 0) *
//! forward`. Here pitch is in degrees, + = down, 0 = level.
use super::brain::{flat, radio, unity_v3, BotBrain};
use super::decide::Mode;
use super::NoFire;
use crate::movement::ukey;
use crate::weapon::equiped;
use crate::world::{BackendApi, World};
use cw_math::{mathf, Quaternion, Vector2, Vector3};
use cw_net::Transport;

/// `ViewDir(yaw, pitch)`
pub(crate) fn view_dir(yaw: f32, pitch: f32) -> Vector3 { Quaternion::euler(pitch, yaw, 0.0) * Vector3::FORWARD }
/// `ViewDirOfEuler(e)`
pub(crate) fn view_dir_of_euler(e: Vector3) -> Vector3 { Quaternion::euler(e.x + 90.0, e.y, e.z) * Vector3::FORWARD }
/// `Feet`
pub(crate) fn feet(pos: Vector3) -> Vector3 { pos - Vector3::UP * (crate::movement::PX_CAPSULEHEIGHT * 0.5) }

fn rad2deg(x: f64) -> f32 { (x as f32) * mathf::RAD2DEG }

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `DirToAngles(d)`: the inverse of `ViewDir`, its sign convention solved once against the quaternion math
    pub(crate) fn bot_dir_to_angles(&mut self, d: Vector3) -> (f32, f32) {
        if self.bots.conv < 0 { let (c, line) = solve_convention(); self.bots.conv = c; self.print(line); }
        let d = d.normalized();
        let a = rad2deg((d.x as f64).atan2(d.z as f64));
        let p = rad2deg((d.y.clamp(-1.0, 1.0) as f64).asin());
        let c = self.bots.conv;
        (if c & 1 != 0 { -a } else { a }, if c & 2 != 0 { -p } else { p })
    }

    // ------------------------------------------------------------------ aim model
    /// `AimPoint(c)`: where his head / chest was `PerceptionLag` ago
    fn brain_aim_point(&mut self, b: &BotBrain, t: crate::player::PlayerKey) -> (Vector3, f32) {
        let c = &b.contacts[&t];
        let (hv, cv) = (c.head_visible, c.chest_visible);
        let opos = self.bot_pos(t);
        let head = self.bot_past_position(t, b.skill.perception_lag) + (self.bot_eye_of(t) - opos);
        let mut head_ = b.aim_head && hv;
        if !hv && !cv { return (opos - Vector3::UP * 0.35, 0.18); }
        if !head_ && !cv { head_ = true; }
        let r = if head_ { 0.11 } else { 0.22 };
        (if head_ { head + Vector3::UP * 0.05 } else { head - Vector3::UP * 0.45 }, r)
    }

    fn brain_update_aim(&mut self, b: &mut BotBrain, now: f32) -> (f32, f32, bool) {
        let mut tracking = false;
        let eye = self.bot_eye_of(b.player);
        let (mut yaw_t, mut pitch_t) = (b.yaw, b.pitch);
        if b.grenade_stage > 0 { return (b.grenade_yaw, b.grenade_pitch, false); }
        let tgt = b.target.filter(|t| b.contacts[t].visible && self.players[*t].is_alive());
        if let Some(t) = tgt {
            if now - b.contacts[&t].acquired_at >= b.skill.reaction_time * 0.55 {
                let (ap, _) = self.brain_aim_point(b, t);
                (yaw_t, pitch_t) = self.bot_dir_to_angles(ap - eye);
                tracking = true;
            }
        } else if now < b.turn_until { (yaw_t, pitch_t) = self.bot_dir_to_angles(b.turn_toward + Vector3::UP * 0.6 - eye); }
        else if now < b.glance_until { (yaw_t, pitch_t) = self.bot_dir_to_angles(b.glance_at - eye); }
        else if let Some(l) = b.look_at { (yaw_t, pitch_t) = self.bot_dir_to_angles(l - eye); }
        else {
            let ahead = self.brain_look_ahead_point(b, eye);
            let mut d = ahead - eye; d.y = 0.0;
            if d.sqr_magnitude() > 0.25 { yaw_t = self.bot_dir_to_angles(d).0; }
            pitch_t = 0.0;
            self.brain_maybe_glance(b, now);
        }
        if !tracking && now >= b.next_aim_jitter { b.aim_off_yaw_t = 0.0; b.aim_off_pitch_t = 0.0; }
        (yaw_t, pitch_t, tracking)
    }

    fn brain_maybe_glance(&mut self, b: &mut BotBrain, now: f32) {
        if now < b.next_glance { return; }
        b.next_glance = now + b.rr(1.2, 3.5) / (0.3 + b.skill.check_corners);
        let me = self.bot_pos(b.player);
        let mut best = None; let mut bs = f32::MIN;
        for c in b.contacts.values() {
            if self.players[c.p].is_alive() && now - c.last_info < 20.0 { let s = 3.0 - (now - c.last_info) * 0.1; if s > bs { bs = s; best = Some(c.last_pos); } }
        }
        for h in self.bots.hotspots.clone() {
            let d = (h.pos - me).magnitude(); if !(5.0..=60.0).contains(&d) { continue; }
            let s = h.weight * super::decay(now - h.time) - d * 0.02 + b.rr(0.0, 0.5);
            if s > bs { bs = s; best = Some(h.pos); }
        }
        if let Some(p) = best { if b.r() < b.skill.check_corners + 0.15 { b.glance_at = p + Vector3::UP * 0.7; b.glance_until = now + b.rr(0.4, 0.9); } }
    }

    fn brain_look_ahead_point(&self, b: &BotBrain, eye: Vector3) -> Vector3 {
        if !b.path.is_empty() {
            let mut i = (b.path_idx + 1).min(b.path.len() - 1);
            let me = self.bot_pos(b.player);
            for k in b.path_idx..b.path.len() { if flat(b.path[k] - me).magnitude() > 3.0 { i = k; break; } i = k; }
            return b.path[i] + Vector3::UP * 1.5;
        }
        if b.has_goal { return b.goal + Vector3::UP * 1.5; }
        eye + view_dir(b.yaw, 0.0) * 10.0
    }

    fn brain_spring(&mut self, b: &mut BotBrain, yaw_t: f32, pitch_t: f32, dt: f32, tracking: bool, now: f32) {
        if tracking {
            let t = now - b.track_start;
            let mut err = b.skill.aim_error_floor + (b.skill.aim_error - b.skill.aim_error_floor) * ((-t / 0.7) as f64).exp() as f32;
            let tk = b.target.unwrap();
            let tv = self.bot_velocity(tk);
            let dist = (self.bot_pos(tk) - self.bot_pos(b.player)).magnitude().max(1.0);
            let ang_speed = flat(tv).magnitude() / dist * mathf::RAD2DEG;
            err *= 1.0 + ang_speed * 0.03;
            if self.bot_is_moving(b.player) { err *= 1.35; }
            if now >= b.next_aim_jitter {
                b.next_aim_jitter = now + b.rr(0.25, 0.55);
                b.aim_off_yaw_t = b.gauss() * err * 0.7;
                b.aim_off_pitch_t = b.gauss() * err * 0.5;
            }
        }
        let k = (dt * 5.0).min(1.0);
        b.aim_off_yaw += (b.aim_off_yaw_t - b.aim_off_yaw) * k;
        b.aim_off_pitch += (b.aim_off_pitch_t - b.aim_off_pitch) * k;
        let mut omega = b.skill.aim_stiffness / 4.0;
        if !tracking { omega *= 0.6; }
        let ey = mathf::delta_angle(b.yaw, yaw_t + b.aim_off_yaw);
        let ep = (pitch_t + b.aim_off_pitch) - b.pitch;
        let ay = omega * omega * ey - 2.0 * omega * b.yaw_vel;
        let ap = omega * omega * ep - 2.0 * omega * b.pitch_vel;
        b.yaw_vel += ay * dt; b.pitch_vel += ap * dt;
        let max = b.skill.turn_speed;
        let sp = ((b.yaw_vel * b.yaw_vel + b.pitch_vel * b.pitch_vel) as f64).sqrt() as f32;
        if sp > max { b.yaw_vel *= max / sp; b.pitch_vel *= max / sp; }
        b.yaw = mathf::repeat(b.yaw + b.yaw_vel * dt, 360.0);
        b.pitch = (b.pitch + b.pitch_vel * dt).clamp(-85.0, 85.0);
        let decay = ((-dt * (1.5 + 9.0 * b.skill.recoil_control)) as f64).exp() as f32;
        b.recoil_pitch *= decay; b.recoil_yaw *= decay;
    }

    // ------------------------------------------------------------------ navigation
    fn brain_path_direction(&mut self, b: &mut BotBrain, now: f32) -> Vector3 {
        if !b.has_goal { return Vector3::ZERO; }
        let me = self.bot_pos(b.player);
        let ft = feet(me);
        if now >= b.repath_at && b.path_req.is_none() {
            b.repath_at = now + if b.mode == Mode::Seek || b.mode == Mode::Engage { 1.0 } else { 3.0 };
            let dest = self.bot_closest(b.goal);
            let tick = self.bots.tick;
            b.path_req = Some(self.bots.nav.path_async(ft, dest, tick));
            b.path_req_goal = b.goal;
        }
        if b.path_req.as_ref().map(|r| r.done(self.bots.tick)).unwrap_or(false) {
            let r = b.path_req.take().unwrap();
            if (b.path_req_goal - b.goal).sqr_magnitude() > 1e-6 { b.repath_at = now; }
            else if r.found() { b.path.clear(); b.path.extend(r.result.iter().copied()); b.path_idx = 0; }
            else { b.path.clear(); }
        }
        let mut wp = b.goal;
        if !b.path.is_empty() {
            while b.path_idx < b.path.len() - 1 && flat(b.path[b.path_idx] - me).magnitude() < 0.8 { b.path_idx += 1; }
            wp = b.path[b.path_idx];
            if wp.y - ft.y > 0.3 && flat(wp - me).magnitude() < 1.6 { b.jump_pulse_until = now + 0.1; }
            if b.path_idx == b.path.len() - 1 && flat(wp - me).magnitude() < 0.9 {
                let left = flat(b.goal - me).magnitude();
                if left > 2.5 && left < 25.0 && now >= b.direct_until + 6.0 {
                    b.direct_until = now + 5.0; b.path.clear();
                    if self.bots.settings.debug { let line = format!("{} last {} m off the mesh", self.players[b.player].player_info.nick, cw_dotnet::fmt::f32_custom_fixed(left, 0)); self.bot_debug(&line); }
                } else { brain_arrived(b, now); return Vector3::ZERO; }
            }
        }
        if now < b.direct_until && b.path.is_empty() {
            b.repath_at = b.repath_at.max(b.direct_until);
            let mut dir = flat(b.goal - me);
            if dir.magnitude() < 1.2 { b.direct_until = 0.0; brain_arrived(b, now); return Vector3::ZERO; }
            dir = dir.normalized();
            let lo = ft + Vector3::UP * 0.3; let hi = ft + Vector3::UP * 1.3;
            if !self.bot_clear(lo, lo + dir * 0.8) && self.bot_clear(hi, hi + dir * 0.8) { b.jump_pulse_until = now + 0.1; }
            return dir;
        }
        if now >= b.direct_until && b.direct_until > 0.0 && b.path.is_empty() && flat(b.goal - me).magnitude() > 2.5 && self.bots.nav.ready() { b.direct_until = 0.0; brain_arrived(b, now); return Vector3::ZERO; }
        else if b.path.is_empty() {
            // no path (no mesh yet, or none found): straight at the goal, feeling along walls
            wp = b.goal;
            if flat(wp - me).magnitude() < 1.2 { brain_arrived(b, now); return Vector3::ZERO; }
            let dir = flat(wp - me).normalized();
            if !self.bot_clear(me, me + dir * 1.2) {
                let side = Vector3::new(dir.z, 0.0, -dir.x) * b.sidestep_sign;
                if !self.bot_clear(me, me + side * 1.2) { b.sidestep_sign = -b.sidestep_sign; }
                return (side * 0.8 + dir * 0.2).normalized();
            }
        }
        flat(wp - me).normalized()
    }

    fn brain_check_stuck(&mut self, b: &mut BotBrain, now: f32, wants_to_move: bool) {
        if now - b.last_progress_check < 0.25 { return; }
        let me = self.bot_pos(b.player);
        let moved = flat(me - b.last_progress_pos).magnitude();
        b.last_progress_check = now; b.last_progress_pos = me;
        if !wants_to_move || moved > 0.35 { b.stuck_time = 0.0; return; }
        b.stuck_time += 0.25;
        if b.stuck_time >= 0.5 && b.stuck_time < 0.8 { b.jump_pulse_until = now + 0.1; }
        if b.stuck_time >= 1.25 { b.sidestep_until = now + 0.6; b.sidestep_sign = if b.r() < 0.5 { -1.0 } else { 1.0 }; b.repath_at = now; }
        if b.stuck_time >= 3.0 {
            b.has_goal = false; b.path.clear(); b.stuck_time = 0.0; b.roam_picked_at = -99.0;
            brain_arrived(b, now);
            let ft = feet(me);
            let off = self.bots.nav.disable_links_near(ft);
            let nick = self.players[b.player].player_info.nick.clone();
            if off > 0 { self.bot_debug(&format!("{nick}: {off} jump link(s) near {} turned off", unity_v3(ft))); }
            b.blocked_count += 1;
            b.tc_spot = Vector3::ZERO; b.guard_spot_until = 0.0;
            if b.blocked_count >= 2 { b.tc_point_until = 0.0; b.blocked_count = 0; }
            self.bot_debug(&format!("{nick} stuck at {}, new goal", unity_v3(me)));
        }
    }

    // ------------------------------------------------------------------ the command
    pub(super) fn brain_motor(&mut self, b: &mut BotBrain, now: f32) {
        use crate::enums::weapon_nature as wn;
        let k = b.player;
        let t = self.wall_usec;
        let dt = if b.last_motor_usec == 0 { 1.0 / crate::movement::G_TICKRATE as f32 } else { (t.saturating_sub(b.last_motor_usec) as f32 / 1e6).min(0.1) };
        b.last_motor_usec = t;
        let Some(s) = self.slot_of(k) else { return };
        let w = self.brain_weapon(b);
        let hc = self.info.hardcore;

        // --- eyes
        let (yaw_t, pitch_t, tracking) = self.brain_update_aim(b, now);
        self.brain_spring(b, yaw_t, pitch_t, dt, tracking, now);

        // --- recoil bookkeeping (a shot happened when the magazine went down)
        if let Some(wi) = w {
            if Some(wi) == b.last_weapon && b.last_clips >= 0 && self.weapon_pool.items[wi].state.clips < b.last_clips {
                let is_aim = self.player_pool.items[s].ammo.is_aim();
                let recoil = self.weapon_pool.items[wi].recoil(self.players[k].player_info.buffs, self.hc());
                let kick = (0.35 + recoil * 1.3) * (if is_aim { 0.6 } else { 1.0 }) * (if self.bot_is_seat(k) { 0.75 } else { 1.0 });
                b.recoil_pitch -= kick * (1.0 - 0.5 * b.skill.recoil_control);
                b.recoil_yaw += b.gauss() * kick * 0.25 * (1.0 - b.skill.recoil_control);
                b.firing_until = now + 0.25;
            }
        }
        b.last_clips = w.map(|w| self.weapon_pool.items[w].state.clips).unwrap_or(-1); b.last_weapon = w;

        // --- legs
        let mut buttons = 0;
        let mut move_dir = Vector3::ZERO;
        let mut fire = false;
        let me = self.bot_pos(k);
        let dist = b.target.map(|t| (self.bot_pos(t) - me).magnitude()).unwrap_or(0.0);
        if let (Mode::Engage, Some(tk)) = (b.mode, b.target) {
            if b.closing_in && b.has_goal { move_dir = self.brain_path_direction(b, now); }
            else {
                let stand_still = b.engage_stand && (now < b.firing_until || ready_to_shoot(b, now)) && dist > 7.0;
                if !stand_still && b.engage_strafe && now < b.strafe_until {
                    let to = flat(self.bot_pos(tk) - me).normalized();
                    let mut side = Vector3::new(to.z, 0.0, -to.x) * b.strafe_sign;
                    if !self.bots.nav.on_mesh(feet(me) + side * 1.5, 1.0) || !self.bot_clear(me, me + side * 1.2) { b.strafe_sign = -b.strafe_sign; side = side * -1.0; }
                    move_dir = side;
                }
            }
        } else { move_dir = self.brain_path_direction(b, now); }
        if now < b.sidestep_until && move_dir.sqr_magnitude() > 0.01 { move_dir = (move_dir + Vector3::new(move_dir.z, 0.0, -move_dir.x) * b.sidestep_sign * 1.5).normalized(); }
        move_dir = self.brain_avoid_teammates(b, move_dir);
        self.brain_check_stuck(b, now, move_dir.sqr_magnitude() > 0.01);
        if move_dir.sqr_magnitude() > 0.01 { buttons |= move_keys(b, move_dir); }
        if now < b.jump_pulse_until { buttons |= ukey::JUMP; }

        // walk / crouch
        let walk_now = b.walk_quietly && b.mode != Mode::Engage && b.mode != Mode::Dodge && b.mode != Mode::Cover;
        let crouch_now = b.want_crouch && (b.mode == Mode::Engage || b.mode == Mode::Hold || b.mode == Mode::Objective) && move_dir.sqr_magnitude() < 0.01;
        buttons |= self.brain_stance_keys(b, walk_now, crouch_now);

        // --- weapon handling
        let weapon_equiped = self.player_pool.items[s].ammo.weapon_equiped();
        if b.grenade_stage > 0 { buttons |= grenade_keys(b, now); }
        else if let (true, Some(wi)) = (weapon_equiped, w) {
            let clips = self.weapon_pool.items[wi].state.clips;
            let tvis = b.target.map(|t| b.contacts[&t].visible).unwrap_or(false);
            let return_fire = (b.mode == Mode::Cover || b.mode == Mode::Dodge) && tvis && clips > 0 && !self.brain_reloading(b);
            if b.mode != Mode::Engage && !return_fire && tvis && ready_to_shoot(b, now) { self.brain_count_fire(b, now, NoFire::NotEngage); self.bots.no_fire_mode_ticks[b.mode as usize] += 1; }
            if return_fire { fire = self.brain_want_fire(b, now, dist); }
            if b.mode == Mode::Engage && b.target.is_some() {
                if clips == 0 && !self.brain_reloading(b) {
                    let a = &self.player_pool.items[s].ammo;
                    let have_pistol = a.c_secondary.map(|p| !self.weapon_pool.items[p].empty()).unwrap_or(false) && a.state.equiped == equiped::PRIMARY;
                    if have_pistol && dist < 18.0 { b.want_secondary = true; }
                    else { b.want_reload = true; if self.is_team_game() && b.r() < 0.3 * b.skill.teamwork { self.bot_radio(k, radio::BEAR_EMPTY1, 6.0); } }
                }
                fire = self.brain_want_fire(b, now, dist);
                let sec_empty = self.player_pool.items[s].ammo.c_secondary.map(|p| self.weapon_pool.items[p].empty()).unwrap_or(true);
                if self.weapon_pool.items[wi].empty() && sec_empty && dist < 2.2 && now - b.alive_since > 1.0 { buttons |= key_pulse(b, ukey::KNIFE, now); }
            }
            let wp = &self.weapon_pool.items[wi];
            if wp.auto && wp.state.single_shot && now >= b.next_mode_switch && wp.weapon_nature != wn::sniper_rifle { buttons |= ukey::AUTO; b.next_mode_switch = now + 1.0; }
        }
        if fire {
            let wi = w.unwrap();
            let wp = &self.weapon_pool.items[wi];
            let semi = wp.state.single_shot || !wp.auto || wp.is_abakan();
            if semi {
                if !b.single_pressed_last && now >= b.next_shot_at {
                    buttons |= ukey::FIRE; b.single_pressed_last = true;
                    let rpm_gap = 60.0 / wp.firerate(hc).max(30.0);
                    let r = b.rr(0.11, 0.2);
                    b.next_shot_at = now + rpm_gap.max(r + (1.0 - b.skill.fire_discipline) * 0.05);
                } else { b.single_pressed_last = false; }
            } else { buttons |= ukey::FIRE; }
        } else { b.single_pressed_last = false; }

        // ADS
        let mut want_aim = false;
        if let Some(wi) = w {
            if b.mode == Mode::Engage && b.target.is_some() && !self.brain_reloading(b) && b.grenade_stage == 0 {
                let n = self.weapon_pool.items[wi].weapon_nature;
                want_aim = n == wn::sniper_rifle || ((n == wn::assault_rifle || n == wn::machinegun) && dist > 16.0 && move_dir.sqr_magnitude() < 0.01) || (dist > 30.0 && n != wn::shotgun);
            }
        }
        if b.want_reload { want_aim = false; }
        if (want_aim != b.aim_state || now >= b.next_aim_call) && self.player_pool.items[s].ammo.weapon_equiped() {
            b.next_aim_call = now + 0.5;
            b.aim_state = want_aim;
            self.ammo_auto_change_aim_mode(s, want_aim);
        }

        // reload / switch
        let (eq, has_primary) = { let a = &self.player_pool.items[s].ammo; (a.state.equiped, a.c_primary.is_some()) };
        if b.want_secondary && eq != equiped::SECONDARY { buttons |= key_pulse(b, ukey::SECONDARY_WEAPON, now); }
        else if b.want_primary && eq != equiped::PRIMARY && has_primary { buttons |= key_pulse(b, ukey::PRIMARY_WEAPON, now); }
        if b.want_secondary && eq == equiped::SECONDARY { b.want_secondary = false; }
        if b.want_primary && (eq == equiped::PRIMARY || !has_primary) { b.want_primary = false; }
        if let Some(wi) = w {
            if b.want_reload && now >= b.next_reload_try && b.grenade_stage == 0 {
                b.next_reload_try = now + 0.6;
                let (clips, mag, bag) = { let wp = &self.weapon_pool.items[wi]; (wp.state.clips, wp.mag_size, wp.state.bag_size) };
                if clips >= mag || bag <= 0 || self.brain_reloading(b) { b.want_reload = false; }
                else if !self.player_pool.items[s].ammo.is_aim() {
                    if self.reload_scheme() != crate::globals::RELOAD_OLD_SYNCHRONOUS { self.ammo_server_reload(k, s); }
                    else { buttons |= ukey::RELOAD; }
                    b.want_reload = false;
                }
            }
        }
        // objectives: hold "interaction" in the zone
        if b.objective_interact && b.mode == Mode::Objective && self.players[k].player_info.buffs & 16 != 0 { buttons = ukey::INTERACTION; }

        // --- out
        let out_pitch = (b.pitch + b.recoil_pitch).clamp(-85.0, 85.0);
        let out_yaw = b.yaw + b.recoil_yaw;
        b.cmd.buttons = buttons;
        b.cmd.cheat_buttons = 0;
        b.cmd.half_ping = 0.0;
        b.cmd.euler = Vector3::new(mathf::repeat(out_pitch - 90.0, 360.0), mathf::repeat(out_yaw, 360.0), 0.0);
        b.cmd_acc += dt * crate::movement::G_TICKRATE as f32;
        let count = (b.cmd_acc as i32).min(4);
        b.cmd_acc -= (b.cmd_acc as i32) as f32;
        for i in 0..count {
            b.cmd_number += 1;
            b.cmd.number = b.cmd_number;
            if cw_dotnet::dbg::cmdlog() { let nick = self.players[k].player_info.nick.clone(); self.print(format!("[cmd] {} {} {} {} {} {} dt {}", self.time.frame_count, nick, b.cmd.number, b.cmd.buttons, cw_dotnet::fmt::f32_to_string(b.cmd.euler.x), cw_dotnet::fmt::f32_to_string(b.cmd.euler.y), cw_dotnet::fmt::f32_to_string(dt))); } // TEMP-CMDLOG
            self.players[k].uc.push(&b.cmd);
            if i == 0 { b.cmd.buttons &= !(ukey::JUMP | ukey::AUTO); }
        }
        b.prev_buttons = buttons;
    }

    /// `StanceKeys(walk, crouch)`: the server's own binds (`UserBinds`: `holdWalk = true`, `holdSit` false)
    fn brain_stance_keys(&self, b: &BotBrain, walk: bool, crouch: bool) -> i32 {
        let mut r = 0;
        let (is_seat, sit_time) = self.objs.get(&b.player).map(|o| (o.mover.state.is_seat, o.mover.state.sit_time)).unwrap_or((false, 0.0));
        let (hold_walk, hold_sit) = (true, false);
        if hold_walk { if walk { r |= ukey::WALK; } }
        else if walk != self.bot_is_walk(b.player) && b.prev_buttons & ukey::WALK == 0 { r |= ukey::WALK; }
        if hold_sit { if crouch { r |= ukey::SIT; } }
        else if crouch != is_seat && b.prev_buttons & ukey::SIT == 0 && sit_time <= 0.0 { r |= ukey::SIT; }
        r
    }

    // ------------------------------------------------------------------ trigger discipline
    fn brain_count_fire(&mut self, b: &mut BotBrain, now: f32, why: NoFire) {
        self.bots.no_fire_ticks[why as usize] += 1;
        if why == NoFire::Fired { b.stall_since = -1.0; return; }
        if b.stall_since < 0.0 { b.stall_since = now; }
        else if now - b.stall_since > 1.0 { self.bots.long_stalls += 1; self.bots.stall_reason[why as usize] += 1; b.stall_since = now; }
    }

    fn brain_want_fire(&mut self, b: &mut BotBrain, now: f32, dist: f32) -> bool {
        let (r, why) = self.brain_want_fire_why(b, now, dist);
        if b.target.map(|t| b.contacts[&t].visible).unwrap_or(false) { self.brain_count_fire(b, now, why); }
        r
    }

    fn brain_want_fire_why(&mut self, b: &mut BotBrain, now: f32, dist: f32) -> (bool, NoFire) {
        if !ready_to_shoot(b, now) { return (false, NoFire::Reaction); }
        if self.brain_reloading(b) { return (false, NoFire::Reloading); }
        let Some(wi) = self.brain_weapon(b).filter(|&w| self.weapon_pool.items[w].state.clips > 0) else { return (false, NoFire::Empty) };
        let tk = b.target.unwrap();
        let eye = self.bot_eye_of(b.player);
        let (ap, radius) = self.brain_aim_point(b, tk);
        let to = ap - eye;
        let d = to.magnitude().max(0.5);
        let view = view_dir(b.yaw + b.recoil_yaw, b.pitch + b.recoil_pitch);
        let off = rad2deg((Vector3::dot(view, to / d).clamp(-1.0, 1.0) as f64).acos());
        let part_deg = rad2deg(((radius / d) as f64).atan());
        let tolerance = part_deg * (1.6 + (1.0 - b.skill.fire_discipline) * 4.0) + 0.4;
        if off > tolerance { return (false, NoFire::AimOff); }
        let c = self.weapon_ctx(b.player);
        let spread = self.weapon_pool.items[wi].current_accuracy(&c);
        let allowed = part_deg * (5.5 - 4.0 * b.skill.fire_discipline) + if dist < 8.0 { 6.0 } else { 0.0 };
        if spread > allowed && now - b.last_shot_at < 0.25 + 0.35 * b.skill.fire_discipline { return (false, NoFire::Spread); }
        if b.mode == Mode::Engage && dist > 10.0 && self.bot_is_moving(b.player) && b.engage_stand && !b.closing_in && now - b.last_shot_at > 0.1 { return (false, NoFire::Sliding); }
        if self.is_team_game() && self.brain_teammate_in_line(b, eye, to / d, d) { return (false, NoFire::Teammate); }
        b.last_shot_at = now;
        (true, NoFire::Fired)
    }

    fn brain_teammate_in_line(&self, b: &BotBrain, eye: Vector3, dir: Vector3, range: f32) -> bool {
        for &o in &self.g().server_net_players {
            if o == b.player || !self.players[o].is_alive() || self.players[o].is_spectactor() || self.bot_is_enemy(b, o) { continue; }
            let rel = self.bot_pos(o) - eye;
            let along = Vector3::dot(rel, dir);
            if along < 0.0 || along > range { continue; }
            let mut perp = rel - dir * along;
            perp.y = (perp.y.abs() - 0.8).max(0.0);
            if perp.magnitude() < 0.6 { return true; }
        }
        false
    }

    fn brain_avoid_teammates(&self, b: &BotBrain, dir: Vector3) -> Vector3 {
        if dir.sqr_magnitude() < 0.01 { return dir; }
        let me = self.bot_pos(b.player);
        for &o in &self.g().server_net_players {
            if o == b.player || !self.players[o].is_alive() || self.players[o].is_spectactor() { continue; }
            let rel = flat(self.bot_pos(o) - me);
            let d = rel.magnitude();
            if d > 1.6 || d < 0.01 { continue; }
            if Vector3::dot(rel / d, dir) > 0.5 { return (dir + Vector3::new(-rel.z, 0.0, rel.x).normalized() * 0.8).normalized(); }
        }
        dir
    }
}

/// `SolveConvention()`
fn solve_convention() -> (i32, String) {
    let probes = [Vector3::new(1.0, 0.3, 0.2), Vector3::new(-0.4, -0.5, 1.0), Vector3::new(0.2, 0.1, -1.0)];
    let mut best = 0; let mut best_err = f32::MAX;
    for conv in 0..4 {
        let mut err = 0.0f32;
        for pr in probes {
            let d = pr.normalized();
            let a = rad2deg((d.x as f64).atan2(d.z as f64)); let p = rad2deg((d.y as f64).asin());
            let back = view_dir(if conv & 1 != 0 { -a } else { a }, if conv & 2 != 0 { -p } else { p });
            err += (back - d).magnitude();
        }
        if err < best_err { best_err = err; best = conv; }
    }
    (best, format!("[bots] view convention {best} (residual {})", cw_dotnet::fmt::f32_custom_fixed(best_err, 4)))
}

/// `Arrived(now)`
fn brain_arrived(b: &mut BotBrain, now: f32) { b.arrived_at = now; b.arrived_goal = b.goal; b.has_goal = false; b.path.clear(); }

/// `ReadyToShoot(now)`
fn ready_to_shoot(b: &BotBrain, now: f32) -> bool {
    b.target.map(|t| { let c = &b.contacts[&t]; c.visible && now - c.acquired_at >= b.skill.reaction_time }).unwrap_or(false)
}

/// `KeyPulse(k)`: down on one command, up on the next
fn key_pulse(b: &mut BotBrain, k: i32, now: f32) -> i32 {
    if b.pulse_key == k && now - b.pulse_at < 0.15 { return 0; }
    if b.pulse_key == k && now - b.pulse_at < 0.4 { return 0; }
    b.pulse_key = k; b.pulse_at = now;
    k
}

/// `MoveKeys(dir)`: the movement keys whose direction (`BaseMoveController.Move`'s formula) best matches `dir`
fn move_keys(b: &BotBrain, dir: Vector3) -> i32 {
    let mut best = 0; let mut best_dot = 0.5f32;
    let q = Quaternion::euler(270.0, mathf::repeat(b.yaw + b.recoil_yaw, 360.0), 0.0);
    for f in -1..=1 {
        for s in -1..=1 {
            if f == 0 && s == 0 { continue; }
            let v = Vector2::new(s as f32, f as f32).normalized();
            let mut world = q * Vector3::new(-v.x, -v.y, 0.0);
            world.y = 0.0;
            let d = Vector3::dot(world.normalized(), dir);
            if d > best_dot {
                best_dot = d;
                best = (if f > 0 { ukey::UP } else if f < 0 { ukey::DOWN } else { 0 }) | (if s > 0 { ukey::RIGHT } else if s < 0 { ukey::LEFT } else { 0 });
            }
        }
    }
    if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; println!("[keys] dir {} {} {} yaw {} {} -> {} {}", f(dir.x), f(dir.y), f(dir.z), f(b.yaw), f(b.recoil_yaw), best, f(best_dot)); } // TEMP-CMDLOG
    best
}

/// `GrenadeKeys(now)`
fn grenade_keys(b: &mut BotBrain, now: f32) -> i32 {
    let err = mathf::delta_angle(b.yaw, b.grenade_yaw).abs() + (b.pitch - b.grenade_pitch).abs();
    match b.grenade_stage {
        1 => { if err < 2.5 { b.grenade_stage = 2; b.grenade_stage_at = now; } else if now - b.grenade_stage_at > 2.0 { b.grenade_stage = 0; } 0 }
        2 => { if now - b.grenade_stage_at > 0.3 { b.grenade_stage = 3; b.grenade_stage_at = now; return 0; } ukey::GRENADE }
        3 => { if now - b.grenade_stage_at > 1.1 { b.grenade_stage = 0; } 0 }
        _ => 0,
    }
}

