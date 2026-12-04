//! Server-side bots: `BotManager` (BotManager.cs) and the bot parts of `ServerNetPlayer` / `BaseServerGame`
//! (`SpawnBotPlayer`, `InitBot`, `SetBotLoadout`, `BotRemove`). The brain is in [`brain`], [`decide`] and [`motor`].
//!
//! A bot is an ordinary server player whose `PlayerCmd`s come from its brain instead of the network. The brains are kept
//! in slots: while one ticks it is taken out of its slot (the C# `b != this` loops skip it the same way).
//!
//! Not ported: the parallel sight precompute (`PrecomputeSight`, `CW_BOT_PARALLEL`: a speed-up whose answers equal the
//! serial casts the brain makes anyway) and `BotNav.Dump` (`CW_BOT_NAVDUMP`, a debug plot file).
pub mod brain;
pub mod decide;
pub mod motor;

use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use brain::BotBrain;
use cw_bots::{BotNav, BotSettings, BotSkill};
use cw_dotnet::random::Random;
use cw_math::Vector3;
use cw_net::Transport;
use indexmap::IndexMap;
use std::time::Instant;

/// `BotManager.Hotspot`
#[derive(Clone, Copy, Debug)]
pub struct Hotspot { pub pos: Vector3, pub time: f32, pub weight: f32 }
/// `BotManager.Callout`
#[derive(Clone, Copy, Debug)]
pub struct Callout { pub enemy: PlayerKey, pub pos: Vector3, pub time: f32, pub from: PlayerKey }
/// `BotManager.Track`: a ring of recent positions
#[derive(Clone, Debug)]
pub struct Track { pub pos: [Vector3; 48], pub t: [f32; 48], pub head: i32 }
impl Default for Track { fn default() -> Self { Self { pos: [Vector3::ZERO; 48], t: [0.0; 48], head: -1 } } }

/// `BotBrain.NoFire`
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum NoFire { Fired, NotEngage, Reaction, Reloading, Empty, AimOff, Spread, Sliding, Teammate }
pub const NO_FIRE_COUNT: usize = 9;
pub const NO_FIRE_NAMES: [&str; NO_FIRE_COUNT] = ["Fired", "NotEngage", "Reaction", "Reloading", "Empty", "AimOff", "Spread", "Sliding", "Teammate"];

/// `BotManager` (statics) + `BotBrain`'s static stats
pub struct BotManager {
    pub settings: BotSettings,
    pub nav: BotNav,
    /// the last bot_tick's whole time in ms (--cw-perf slow-step lines)
    pub last_tick_ms: f64,
    /// `Bots` (a slot is empty while its brain ticks)
    pub brains: Vec<Option<BotBrain>>,
    pub hotspots: Vec<Hotspot>,
    pub callouts: Vec<Callout>,
    pub tracks: IndexMap<PlayerKey, Track>,
    pub last_radio: [f32; 3],
    next_quota_check: f32,
    next_status: f32,
    next_cost_log: f32,
    cost_sum: f64, cost_max: f64, cost_n: i32,
    phase_max: [f64; 3],
    game_seen: bool,
    name_cursor: i32,
    maps_listed: bool,
    /// `s_Rng` (BotManager) and `BotSkill.s_Rng`
    pub rng: Random,
    pub skill_rng: Random,
    rng_seeded: bool,
    /// `BotBrain.s_Weapons` (the catalogue, built once)
    pub catalog: Option<Vec<brain::WeaponDef>>,
    /// `BotBrain.s_SpawnPoints` (active spawn points; scanned once per map)
    pub spawn_points: Option<Vec<(bool, Vector3)>>,
    /// `BotBrain.s_Conv` (the view convention, solved once)
    pub conv: i32,
    /// the bot tick count (path answers arrive on the next one)
    pub tick: u64,
    /// players a bot removal took away while their brain was out of its slot
    removed: Vec<PlayerKey>,
    pub no_fire_ticks: [i64; NO_FIRE_COUNT],
    pub no_fire_mode_ticks: [i64; 8],
    pub long_stalls: i64,
    pub stall_reason: [i64; NO_FIRE_COUNT],
}

impl Default for BotManager {
    fn default() -> Self {
        Self { settings: BotSettings::default(), nav: BotNav::default(), last_tick_ms: 0.0, brains: Vec::new(), hotspots: Vec::new(), callouts: Vec::new(), tracks: IndexMap::new(),
            last_radio: [0.0; 3], next_quota_check: 0.0, next_status: 0.0, next_cost_log: 0.0, cost_sum: 0.0, cost_max: 0.0, cost_n: 0, phase_max: [0.0; 3],
            game_seen: false, name_cursor: -1, maps_listed: false, rng: Random::new(0), skill_rng: Random::new(0), rng_seeded: false, catalog: None,
            spawn_points: None, conv: -1, tick: 0, removed: Vec::new(), no_fire_ticks: [0; NO_FIRE_COUNT], no_fire_mode_ticks: [0; 8], long_stalls: 0,
            stall_reason: [0; NO_FIRE_COUNT] }
    }
}

impl BotManager {
    pub fn count(&self) -> usize { self.brains.len() }
    pub fn brain_of(&self, k: PlayerKey) -> Option<&BotBrain> { self.brains.iter().flatten().find(|b| b.player == k) }
}

/// `BotManager.Decay(age)`
pub fn decay(age: f32) -> f32 { (-(age as f64) / 90.0).exp() as f32 }

/// the call signs (BotManager.s_Names)
const NAMES: [&str; 52] = [
    "Anvil", "Badger", "Basalt", "Bishop", "Bolt", "Brick", "Cinder", "Cobalt", "Corvid", "Dagger", "Drift", "Echo",
    "Falcon", "Flint", "Frost", "Gale", "Granite", "Grizzly", "Halyard", "Harrier", "Hatchet", "Husky", "Iron",
    "Jackal", "Kestrel", "Kodiak", "Lancer", "Lynx", "Mako", "Marlin", "Mason", "Mortar", "Nomad", "Onyx", "Osprey",
    "Pike", "Quarry", "Raven", "Ridge", "Rook", "Saber", "Shale", "Sparrow", "Steel", "Talon", "Thorn", "Tundra",
    "Viper", "Walrus", "Wolfhound", "Yeti", "Zephyr",
];

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `BotManager.Now` (`GameTime.time`)
    pub(crate) fn bot_now(&self) -> f32 { self.time.time }

    /// run `f` on every brain, each taken out of its slot while `f` runs
    pub(crate) fn for_each_brain(&mut self, mut f: impl FnMut(&mut Self, &mut BotBrain)) {
        let mut i = 0;
        while i < self.bots.brains.len() {
            if let Some(mut b) = self.bots.brains[i].take() {
                f(self, &mut b);
                self.put_back(i, b);
            }
            i += 1;
        }
    }

    fn put_back(&mut self, i: usize, b: BotBrain) {
        if let Some(at) = self.bots.removed.iter().position(|&k| k == b.player) {
            self.bots.removed.remove(at);
            if i < self.bots.brains.len() && self.bots.brains[i].is_none() { self.bots.brains.remove(i); }
            return;
        }
        if i < self.bots.brains.len() && self.bots.brains[i].is_none() { self.bots.brains[i] = Some(b); }
    }

    pub(crate) fn bot_debug(&mut self, msg: &str) { if self.bots.settings.debug { self.print(format!("[bots] {msg}")); } }

    // ------------------------------------------------------------------ tick
    /// `BotManager.Tick(game)` (BaseServerGame.OnFixedUpdate, after UpdateMatch)
    pub(crate) fn bot_tick(&mut self) {
        let t_all = Instant::now();
        self.bot_tick_inner();
        self.bots.last_tick_ms = t_all.elapsed().as_secs_f64() * 1000.0;
    }
    fn bot_tick_inner(&mut self) {
        if self.game.is_none() { return; }
        let args = self.user_args.clone();
        if let Some(l) = self.bots.settings.parse_command_line(&args) { self.print(l); }
        if !self.bots.rng_seeded {
            self.bots.rng_seeded = true;
            let seed = self.bots.settings.seed.unwrap_or_else(|| std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|d| d.subsec_nanos() as i32 ^ d.as_secs() as i32).unwrap_or(1));
            self.bots.rng = Random::new(seed);
            self.bots.skill_rng = Random::new(seed.wrapping_add(1));
        }
        if !self.bots.game_seen { self.bot_on_new_game(); }
        // the bake's deferred callback (the map itself syncs in the frame's physics steps, World::godot_physics_steps)
        let tp = Instant::now();
        let t_sync = tp.elapsed();
        self.bot_nav_poll();
        let t_poll = tp.elapsed() - t_sync;
        self.bots.tick += 1;
        let now = self.bot_now();
        if now >= self.bots.next_quota_check {
            self.bots.next_quota_check = now + 1.0;
            let tq = Instant::now();
            if self.bots.count() > 0 || self.bots.settings.quota > 0 {
                self.bot_nav_ensure();
                // oracle clock: the bake's callback in the same tick (BotNav.sync_bake)
                if self.bots.nav.sync_bake { self.bot_nav_poll(); }
            }
            let t_ens = tq.elapsed();
            self.bot_maintain_quota();
            let t_quota = tq.elapsed() - t_ens;
            self.bot_prune(now);
            if self.perf_on && tq.elapsed().as_millis() >= 50 {
                self.print(format!("[perf] slow bot housekeeping: ensure {:.1} quota {:.1} ms", t_ens.as_secs_f64() * 1e3, t_quota.as_secs_f64() * 1e3));
            }
            if self.bots.settings.debug {
                for k in self.bots.brains.iter().flatten().map(|b| (b.player, b.mode_name())).collect::<Vec<_>>() {
                    if self.players[k.0].is_alive() {
                        let q = self.player_position(k.0);
                        let nick = self.players[k.0].player_info.nick.clone();
                        self.bots.nav.trail.push((nick, now, q.x, q.y, q.z, k.1.to_string()));
                    }
                }
            }
            if self.bots.settings.debug && now >= self.bots.next_status && self.bots.count() > 0 {
                self.bots.next_status = now + 10.0;
                let keys: Vec<PlayerKey> = self.bots.brains.iter().flatten().map(|b| b.player).collect();
                for k in keys { let s = self.bot_status(k); self.print(format!("[bots] status {s}")); }
            }
        }
        if self.perf_on && (t_sync + t_poll).as_millis() >= 50 {
            self.print(format!("[perf] slow bot nav: sync {:.1} poll {:.1} ms", t_sync.as_secs_f64() * 1e3, t_poll.as_secs_f64() * 1e3));
        }
        if self.bots.count() == 0 { return; }
        let t0 = Instant::now();
        self.bot_record_tracks(now);
        let n = self.bots.brains.len();
        let mut i = 0;
        while i < n.min(self.bots.brains.len()) {
            if let Some(mut b) = self.bots.brains[i].take() {
                let (p0, p1, p2) = self.brain_tick(&mut b);
                for (j, v) in [p0, p1, p2].into_iter().enumerate() { if v > self.bots.phase_max[j] { self.bots.phase_max[j] = v; } }
                self.put_back(i, b);
            }
            i += 1;
        }
        let ms = t0.elapsed().as_secs_f64() * 1000.0;
        self.bots.cost_sum += ms; self.bots.cost_n += 1; if ms > self.bots.cost_max { self.bots.cost_max = ms; }
        if now >= self.bots.next_cost_log {
            let avg = self.bots.cost_sum / self.bots.cost_n.max(1) as f64;
            if self.bots.settings.debug || avg > 2.0 || self.bots.cost_max > 15.0 {
                let m = &self.bots;
                let line = format!("[bots] {} bots cost {:.2} ms/tick avg, {:.1} ms max over {} ticks; per bot-phase max: perceive {:.1} decide {:.1} motor {:.1} ms; paths {}; closest {}",
                    m.count(), avg, m.cost_max, m.cost_n, m.phase_max[0], m.phase_max[1], m.phase_max[2], m.nav.path_count, m.nav.closest_count);
                self.print(line);
            }
            if self.bots.settings.debug {
                let tot: i64 = self.bots.no_fire_ticks.iter().sum();
                let mut s = format!("[bots] fire: {tot} ticks with a visible enemy:");
                for k in 0..NO_FIRE_COUNT { let v = self.bots.no_fire_ticks[k]; if v > 0 { s += &format!(" {} {:.0}%", NO_FIRE_NAMES[k], v as f64 * 100.0 / tot.max(1) as f64); } }
                s += " | not-engage by mode:";
                for k in 0..8 { let v = self.bots.no_fire_mode_ticks[k]; if v > 0 { s += &format!(" {} {}", decide::MODE_NAMES[k], v); } }
                s += &format!(" | stalls >1 s: {}", self.bots.long_stalls);
                for k in 0..NO_FIRE_COUNT { let v = self.bots.stall_reason[k]; if v > 0 { s += &format!(" {} {}", NO_FIRE_NAMES[k], v); } }
                self.print(s);
                self.bots.no_fire_ticks = [0; NO_FIRE_COUNT]; self.bots.no_fire_mode_ticks = [0; 8]; self.bots.stall_reason = [0; NO_FIRE_COUNT]; self.bots.long_stalls = 0;
            }
            let m = &mut self.bots;
            m.phase_max = [0.0; 3]; m.nav.path_count = 0; m.nav.closest_count = 0;
            m.next_cost_log = now + 10.0; m.cost_sum = 0.0; m.cost_n = 0; m.cost_max = 0.0;
        }
    }

    fn bot_on_new_game(&mut self) {
        self.bots.game_seen = true;
        self.bots.brains.clear(); self.bots.hotspots.clear(); self.bots.callouts.clear(); self.bots.tracks.clear();
        self.bots.next_quota_check = self.bot_now() + 3.0;
        if self.bots.settings.debug && !self.bots.maps_listed {
            self.bots.maps_listed = true;
            let lines: Vec<String> = self.globals.maps.iter().map(|m| format!("[bots] map {}: {}", m.name, m.mode_list().iter().map(|x| x.to_string()).collect::<Vec<_>>().join(","))).collect();
            for l in lines { self.print(l); }
        }
    }

    /// `BotNav.Ensure(Main.HostInfo.MapName)`
    fn bot_nav_ensure(&mut self) {
        let level = self.level.map_name.clone();
        let real = (self.wall_usec as f64 / 1e6) as f32;
        let Some(scene) = self.scene.as_ref() else { return };
        let mask = scene.physics.physics_layers as u32;
        let cols = &scene.physics.nav_colliders;
        let log = self.bots.nav.ensure(&level, real, || cols.clone(), mask, crate::movement::PX_CAPSULEHEIGHT, crate::movement::PX_CAPSULERADIUS);
        for l in log { if l.contains("no static collision") { self.print(format!("[cw] warning: {l}")); } else { self.print(l); } }
    }

    fn bot_nav_poll(&mut self) {
        let Some(scene) = self.scene.as_ref() else { return };
        let phys = &scene.physics;
        let mask = phys.physics_layers;
        let lc = |a: Vector3, b: Vector3, m: i32| phys.bridge.linecast(a, b, m).is_some();
        let log = self.bots.nav.poll(&lc, mask);
        for l in log { self.print(l); }
    }

    /// `HumanCount(game)`
    fn bot_human_count(&self) -> i32 {
        let g = self.game.as_ref().unwrap();
        g.server_net_players.iter().chain(g.load_net_players.iter()).filter(|&&k| !self.players[k].is_bot).count() as i32
    }

    /// `MaintainQuota(game)`
    fn bot_maintain_quota(&mut self) {
        if self.peer.is_closing { return; }
        let humans = self.bot_human_count();
        let max = self.info.max_players();
        let s = &self.bots.settings;
        let mut want = if s.fill_mode { s.quota - humans } else { s.quota };
        if s.join_after_player && humans == 0 { want = 0; }
        want = want.clamp(0, 0.max(max - humans));
        let n = self.bots.count() as i32;
        // one at a time, like players trickling in and out
        if n < want { self.bot_add(None); } else if n > want { self.bot_kick_one(true); }
    }

    /// `MakeRoomForHuman()` (Peer's connection check, a human joining a full server)
    pub(crate) fn bot_make_room_for_human(&mut self) -> bool {
        if self.bots.count() == 0 { return false; }
        self.bot_kick_one(true);
        true
    }

    fn bot_kick_one(&mut self, prefer_dead: bool) {
        if self.bots.count() == 0 { return; }
        let mut pick = None;
        if prefer_dead { pick = self.bots.brains.iter().flatten().find(|b| !self.players[b.player].is_alive()).map(|b| b.player); }
        let pick = pick.or_else(|| self.bots.brains.iter().rev().flatten().next().map(|b| b.player));
        let Some(k) = pick else { return };
        self.bot_remove(k, "kicked");
        self.bots.brains.retain(|b| b.as_ref().map(|b| b.player != k).unwrap_or(true));
    }

    pub(crate) fn bot_kick_all(&mut self) { while self.bots.count() > 0 { self.bot_kick_one(false); } }

    /// `AddBot(game, difficulty)`
    pub(crate) fn bot_add(&mut self, difficulty: Option<i32>) -> Option<PlayerKey> {
        let k = self.spawn_bot_player()?;
        let d = difficulty.unwrap_or(self.bots.settings.difficulty);
        let skill = BotSkill::make(d, &mut self.bots.skill_rng);
        let nick = self.bot_next_name();
        let r = &mut self.bots.rng;
        let level = match skill.level { 0 => r.next_range(3, 15), 1 => r.next_range(12, 30), 2 => r.next_range(25, 45), _ => r.next_range(40, 60) };
        let kit = r.next_range(0, 5);
        if let Err(e) = self.init_bot(k, &nick, level, kit) {
            self.print(format!("[cw] warning: [bots] init failed: {e}"));
            self.bot_remove(k, "init");
            return None;
        }
        let seed = self.bots.rng.next();
        let level_name = cw_bots::BotSettings::difficulty_name(skill.level);
        let brain = BotBrain::new(k, skill, seed);
        self.bots.brains.push(Some(brain));
        self.print(format!("[bots] {nick} joined ({level_name})"));
        Some(k)
    }

    /// `OnBotRemoved(p)`
    fn bot_on_removed(&mut self, k: PlayerKey) {
        let before = self.bots.brains.len();
        self.bots.brains.retain(|b| b.as_ref().map(|b| b.player != k).unwrap_or(true));
        if self.bots.brains.len() == before { self.bots.removed.push(k); }
        self.bots.tracks.shift_remove(&k);
    }

    /// `NextName()`
    fn bot_next_name(&mut self) -> String {
        let n = NAMES.len() as i32;
        if self.bots.name_cursor < 0 { self.bots.name_cursor = self.bots.rng.next_max(n); }
        for k in 0..n {
            let name = format!("BOT {}", NAMES[((self.bots.name_cursor + k) % n) as usize]);
            let used = self.bots.brains.iter().flatten().any(|b| self.players[b.player].player_info.nick == name);
            if !used { self.bots.name_cursor = (self.bots.name_cursor + k + 1) % n; return name; }
        }
        format!("BOT {}", self.bots.rng.next_range(100, 999))
    }

    // ------------------------------------------------------------------ position history
    fn bot_record_tracks(&mut self, now: f32) {
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys {
            if !self.players[k].is_alive() || !self.objs.contains_key(&k) { continue; }
            let pos = self.player_position(k);
            let t = self.bots.tracks.entry(k).or_default();
            t.head = (t.head + 1) % 48;
            t.pos[t.head as usize] = pos; t.t[t.head as usize] = now;
        }
    }

    /// `PastPosition(p, lag)`
    pub(crate) fn bot_past_position(&self, k: PlayerKey, lag: f32) -> Vector3 {
        let Some(t) = self.bots.tracks.get(&k).filter(|t| t.head >= 0) else { return self.player_position(k) };
        let want = self.bot_now() - lag;
        let mut i = t.head as usize;
        for kk in 0..48 {
            let j = ((t.head - kk + 48) % 48) as usize;
            if t.t[j] == 0.0 { break; }
            i = j;
            if t.t[j] <= want { break; }
        }
        t.pos[i]
    }

    /// `Velocity(p)`: over the last ~0.2 s
    pub(crate) fn bot_velocity(&self, k: PlayerKey) -> Vector3 {
        let Some(t) = self.bots.tracks.get(&k).filter(|t| t.head >= 0) else { return Vector3::ZERO };
        let j = ((t.head - 10 + 48) % 48) as usize;
        let h = t.head as usize;
        let dt = t.t[h] - t.t[j];
        if dt <= 0.01 || t.t[j] == 0.0 { return Vector3::ZERO; }
        let v = (t.pos[h] - t.pos[j]) / dt;
        if v.magnitude() > 15.0 { Vector3::ZERO } else { v }
    }

    // ------------------------------------------------------------------ events
    /// `OnShot(shooter, nature, weapon)` (ServerAmmunitions.SingleAttack)
    pub(crate) fn bot_on_shot(&mut self, shooter: PlayerKey, nature: i32, weapon: Option<usize>) {
        if self.bots.count() == 0 { return; }
        if nature == crate::enums::weapon_nature::knife { return; }
        let pos = self.player_position(shooter);
        let mut radius = 70.0f32;
        if let Some(w) = weapon {
            let wp = &self.weapon_pool.items[w];
            if wp.hear_radius > 0.0 { radius = wp.hear_radius.max(25.0); }
            if wp.ss() { radius *= 0.35; }
        }
        self.bot_add_hotspot(pos, 0.3);
        self.for_each_brain(|w, b| w.brain_hear_shot(b, shooter, pos, radius));
    }

    /// `OnDamaged(victim, attacker, damage)`
    pub(crate) fn bot_on_damaged(&mut self, victim: PlayerKey, attacker: PlayerKey, damage: f32) {
        if victim == attacker { return; }
        let p = self.player_position(victim);
        self.bot_add_hotspot(p, 0.6);
        let now = self.bot_now();
        if self.players[victim].is_bot {
            let i = self.bots.brains.iter().position(|b| b.as_ref().map(|b| b.player == victim).unwrap_or(false));
            if let Some(i) = i { if let Some(mut b) = self.bots.brains[i].take() { self.brain_took_damage(&mut b, attacker, damage); self.put_back(i, b); } }
        }
        for b in self.bots.brains.iter_mut().flatten() { if b.player == attacker { b.last_hit_confirmed = now; } }
    }

    /// `OnKilled(victim, killer, headShot)`
    pub(crate) fn bot_on_killed(&mut self, victim: PlayerKey, killer: PlayerKey) {
        let p = self.player_position(victim);
        self.bot_add_hotspot(p, 1.0);
        self.for_each_brain(|w, b| w.brain_saw_death(b, victim, Some(killer)));
        self.bots.callouts.retain(|c| c.enemy != victim);
    }

    /// `AddHotspot(pos, w)`
    pub(crate) fn bot_add_hotspot(&mut self, pos: Vector3, w: f32) {
        let now = self.bot_now();
        for h in self.bots.hotspots.iter_mut() {
            if (h.pos - pos).sqr_magnitude() < 36.0 {
                h.weight = (h.weight * decay(now - h.time) + w).min(6.0);
                h.time = now;
                h.pos = Vector3::lerp(h.pos, pos, 0.2);
                return;
            }
        }
        self.bots.hotspots.push(Hotspot { pos, time: now, weight: w });
        if self.bots.hotspots.len() > 128 { self.bots.hotspots.remove(0); }
    }

    /// `Report(from, enemy, pos)`: a callout for the teammates
    pub(crate) fn bot_report(&mut self, from: PlayerKey, enemy: PlayerKey, pos: Vector3) {
        let now = self.bot_now();
        let bear = self.players[from].is_bear();
        for i in 0..self.bots.callouts.len() {
            let c = self.bots.callouts[i];
            if c.enemy == enemy && self.players[c.from].is_bear() == bear { self.bots.callouts[i] = Callout { enemy, pos, time: now, from }; return; }
        }
        self.bots.callouts.push(Callout { enemy, pos, time: now, from });
    }

    fn bot_prune(&mut self, now: f32) {
        let players = &self.players;
        self.bots.callouts.retain(|c| !(now - c.time > 20.0 || !players.get(c.enemy).map(|p| p.active && p.is_alive()).unwrap_or(false)));
        self.bots.hotspots.retain(|h| !(h.weight * decay(now - h.time) < 0.05));
    }

    /// `Radio(from, radio, minGap)`: the team radio, throttled per team
    pub(crate) fn bot_radio(&mut self, from: PlayerKey, radio: i32, min_gap: f32) {
        let team_game = self.game.as_ref().map(|g| g.is_team_game()).unwrap_or(false);
        if !self.bots.settings.chatter || !team_game { return; }
        let bear = self.players[from].is_bear();
        let team = if bear { 0 } else { 1 };
        let now = self.bot_now();
        if now - self.bots.last_radio[team] < min_gap { return; }
        self.bots.last_radio[team] = now;
        self.game_radio_team(radio, bear);
    }

    /// `BotManager.AdminCommand(line)`
    pub(crate) fn bot_admin_command(&mut self, line: &str) -> String {
        let a: Vec<&str> = line.trim().split(' ').filter(|s| !s.is_empty()).collect();
        let arg = a.get(1).copied();
        if self.game.is_none() { return "no game".into(); }
        let cmd = a.first().map(|s| s.to_lowercase()).unwrap_or_default();
        match cmd.as_str() {
            "bot_add" => {
                let d = arg.map(cw_bots::BotSettings::parse_difficulty);
                let Some(k) = self.bot_add(d) else { return "server full".into() };
                let humans = if self.bots.settings.fill_mode { self.bot_human_count() } else { 0 };
                self.bots.settings.quota = self.bots.settings.quota.max(self.bots.count() as i32 + humans);
                format!("{} added; bot_quota {}", self.players[k].player_info.nick, self.bots.settings.quota)
            }
            "bot_remove" => {
                if arg == Some("all") { self.bots.settings.quota = 0; self.bot_kick_all(); return "all bots removed; bot_quota 0".into(); }
                self.bot_kick_one(true);
                self.bots.settings.quota = 0.max(self.bots.settings.quota - 1);
                format!("bot removed; bot_quota {}", self.bots.settings.quota)
            }
            "bot_quota" => {
                if let Some(q) = arg.and_then(|v| v.parse::<i32>().ok()) { self.bots.settings.quota = q.max(0); }
                format!("bot_quota {}", self.bots.settings.quota)
            }
            "bot_difficulty" => {
                if let Some(v) = arg { self.bots.settings.difficulty = cw_bots::BotSettings::parse_difficulty(v); }
                format!("bot_difficulty {} (new bots)", cw_bots::BotSettings::difficulty_name(self.bots.settings.difficulty))
            }
            "bot_mode" => {
                if let Some(v) = arg { self.bots.settings.fill_mode = !v.eq_ignore_ascii_case("normal"); }
                format!("bot_mode {}", if self.bots.settings.fill_mode { "fill" } else { "normal" })
            }
            "bot_join_after_player" => {
                if let Some(v) = arg { self.bots.settings.join_after_player = v != "0"; }
                format!("bot_join_after_player {}", if self.bots.settings.join_after_player { 1 } else { 0 })
            }
            "bot_status" => {
                let mut s = format!("bots {}, quota {} ({}), navmesh {}\n", self.bots.count(), self.bots.settings.quota,
                    if self.bots.settings.fill_mode { "fill" } else { "normal" }, if self.bots.nav.ready() { "ready" } else { "not ready" });
                let keys: Vec<PlayerKey> = self.bots.brains.iter().flatten().map(|b| b.player).collect();
                for k in keys { s += &self.bot_status(k); s.push('\n'); }
                s
            }
            _ => "bot commands: bot_add [easy|normal|hard|expert], bot_remove [all], bot_quota N, bot_difficulty D, bot_mode fill|normal, bot_join_after_player 0|1, bot_status".into(),
        }
    }

    // ------------------------------------------------------------------ the bot's server player
    /// `BaseServerGame.SpawnBotPlayer()`: `AddPlayer` without the profile load
    fn spawn_bot_player(&mut self) -> Option<PlayerKey> {
        if !self.g().slot.have_slot() { return None; }
        let k = self.pool_spawn();
        self.auto_despawn(k, crate::cvars::AUTO_DESPAWN_SECONDS);
        let my_id = self.net.allocate_view_id();
        let target_id = self.net.allocate_view_id();
        let group = self.gm().slot.spawn();
        self.initialize_network(k, my_id, target_id, group);
        self.players[k].guid = "bot".into();
        self.players[k].is_bot = true;
        self.create_views(k);
        self.disable_views(k);
        if let Some(u) = self.players[k].user_info.as_mut() { u.user_id = crate::cvars::BOT_ID; }
        let pid = self.next_entity_id();
        let p = &mut self.players[k];
        p.player_info.player_id = pid;
        p.player_info.user_id = crate::cvars::BOT_ID;
        self.gm().load_net_players.push(k);
        Some(k)
    }

    /// `ServerNetPlayer.InitBot(nick, level, weaponKit)`
    fn init_bot(&mut self, k: PlayerKey, nick: &str, level: i32, weapon_kit: i32) -> Result<(), String> {
        let n_weapons = self.globals.weapons.len();
        let stats = self.new_stats();
        let mut warn = None;
        let p = &mut self.players[k];
        p.is_bot = true;
        let u = p.user_info.as_mut().ok_or("NullReferenceException: UserInfo")?;
        u.user_id = crate::cvars::BOT_ID;
        u.nick = nick.to_string();
        let camo = match u.mastering.initialize("{}") { Ok(()) => Ok(u.mastering.camouflages_json()), Err(e) => Err(e) };
        let (nick_color, skills, class) = (u.nick_color.clone(), u.skill_array(), u.player_class);
        u.user_stats = crate::player::Stats::force_init(n_weapons, None);
        let camo = match camo { Ok(c) => c, Err(e) => { warn = Some(format!("[cw] warning: [bots] mastering init: {e}")); "{}".to_string() } };
        let pi = &mut p.player_info;
        pi.camouflages = camo;
        pi.user_id = crate::cvars::BOT_ID;
        pi.level = level;
        pi.nick = nick.to_string();
        pi.nick_color = nick_color;
        pi.is_suspected = false;
        pi.clan_tag = String::new();
        pi.skills_infos = skills;
        pi.player_class = class;
        pi.clan_skills_infos = Vec::new();
        pi.is_moderator = false;
        pi.loading = 100;
        pi.buffs &= !crate::cvars::BUFF_DB_LOAD;
        p.weapon_kit = weapon_kit;
        p.stats = Some(stats);
        p.keepalive_timer = f32::MAX;
        if let Some(w) = warn { self.print(w); }
        self.game_add_loaded_player(k);
        self.cancel_invokes(crate::routines::Owner::PoolItem(k), Some(crate::routines::InvokeMethod::PoolDespawn(k)));
        let msg = self.s(crate::lang::Str::PlayerConnected).to_string();
        let nick = self.players[k].player_info.nick.clone();
        self.event_message(&nick, crate::cvars::CHAT_NETWORK, &msg);
        self.players[k].can_spawn = true;
        self.players[k].free_to_actions = true;
        Ok(())
    }

    /// `ServerNetPlayer.SetBotLoadout(primary, secondary, kit)`
    pub(crate) fn set_bot_loadout(&mut self, k: PlayerKey, primary: i32, secondary: i32, weapon_kit: i32) {
        let p = &mut self.players[k];
        p.primary_index = primary; p.secondary_index = secondary;
        p.primary_mod = false; p.secondary_mod = false;
        p.primary_mods = String::new(); p.secondary_mods = String::new();
        p.weapon_kit = weapon_kit;
    }

    /// `ServerNetPlayer.BotRemove(reason)`: every kick / disconnect path of a bot ends here
    pub(crate) fn bot_remove(&mut self, k: PlayerKey, _reason: &str) {
        if !self.players[k].is_bot || self.players[k].disconnecting { return; }
        self.players[k].disconnecting = true;
        self.bot_on_removed(k);
        self.despawn_player_object(k);
        self.kill_player(k);
        self.game_remove_player(k);
        self.disable_views(k);
        self.destroy_views(k);
        let nick = self.players[k].player_info.nick.clone();
        if !nick.is_empty() {
            let msg = self.s(crate::lang::Str::PlayerDisconnected).to_string();
            self.event_message(&nick, crate::cvars::CHAT_NETWORK, &msg);
        }
        self.pool_despawn(k);
        self.players[k].free_to_actions = true;
        self.players[k].actions.clear();
    }
}
