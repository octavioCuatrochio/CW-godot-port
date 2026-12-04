//! Phase 10, Tactical Conquest: `ServerTacticalConquestGame` (UpdateMatch, MatchStart / RoundStart / RoundEnd / MatchEnd,
//! `AddExpForMatchEnd`, the capture-point score every 3 s in `OnLateUpdate`, `getSpawnPoint(isBear, ID)`, the Serialize tail)
//! and the level's `TacticalPoint` behaviours with their state machine (`TacticalPointNamespace`: Neutral, BearCaptured,
//! UsecCaptured, BearHomeBase, UsecHomeBase).
//!
//! C# behaviour kept:
//! - the port never delivers `OnTriggerEnter` / `OnTriggerExit` (no Godot area signal is connected, see
//!   `MoveController::detector_collides`), so the points' `bears` / `usecs` stay empty in the C# server: nobody is ever
//!   counted in a point and nothing is captured. [`World::tactical_point_trigger_enter`] / `_exit` are the C# handlers,
//!   not called by the frame (tests call them).
//! - `UpdateMatch` (round_going) can run `RoundEnd(); MatchEnd()` twice in one update (time-out, then the points).
//! - `getSpawnPoint(isBear, ID)`: `SpawnAtBase` takes the first base point of either team; `Random.Range(0, Count - 1)`
//!   never picks the last spawn point; `getSpawnPoint(isBear)` is null (a `NullReferenceException` in `BaseServerSpawn()`).
//! - the score counts captured points every 3 s of game time in every match state, also between matches.
//! - `UsecCaptured.Update` keeps its own progress only while `!BearSingleCapture` (both captured states test the bear flag);
//!   the bear purge in `Update` removes the player from the USEC single-capture list.
//! - `AddExpForNeutralize(false)` checks `earnExpCaptureData` but adds to `earnExpNeutralizeData`.
//! - `BearWins` only counts (no `BearWinsFromServer`); `BearHomeBase` / `UsecHomeBase` have state `none` and do nothing.
//!
//! Experience (`g_capturexp`, `g_neutralizexp`, the clan skills `cl_tc` / `cl_weap2` / `cl_weap3`, `Exp` of the match end)
//! is Phase 11; `CVars.TCAutoBalance` is false (CVars.cs:83), so the auto balance part of `OnLateUpdate` never runs.
use crate::globals::MODE_TACTICAL_CONQUEST;
use crate::lang::Str;
use crate::player::PlayerKey;
use crate::world::{BackendApi, MatchState, Spawn, World};
use cw_math::Vector3;
use cw_net::Transport;
use cw_physics::ColliderId;
use cw_wire::ENetworkStream;

/// `TacticalPointState`
pub mod point_state {
    pub const NONE: i32 = 0;
    pub const NEUTRAL: i32 = 1;
    pub const BEAR_CAPTURED: i32 = 7;
    pub const USEC_CAPTURED: i32 = 8;
    pub const BEAR_HOME_BASE: i32 = 13;
    pub const USEC_HOME_BASE: i32 = 14;
}
use point_state as ps;

/// `TacticalPointState.ToString()` (TacticalPointState.cs)
pub fn point_state_name(s: i32) -> String {
    const N: [&str; 15] = ["none", "neutral", "capturing", "captured", "recapturing", "bear_capture", "usec_capture", "bear_captured", "usec_captured",
        "bear_recapturing", "usec_recapturing", "bear_capturing", "usec_capturing", "bear_homeBase", "usec_homeBase"];
    usize::try_from(s).ok().and_then(|i| N.get(i)).map(|n| n.to_string()).unwrap_or_else(|| s.to_string())
}

/// `ServerTacticalConquestGame._deltaTimeCapturePoints`
const DELTA_TIME_CAPTURE_POINTS: f32 = 3.0;
/// `TacticalPoint.progressDelataTime`
const PROGRESS_DELTA_TIME: f32 = 0.1;
/// `ChatInfo.notify_message`
const CHAT_NOTIFY: i32 = 6;

/// the `ITacticalPointState` instances of a point
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PState { Neutral, BearCaptured, UsecCaptured, BearHomeBase, UsecHomeBase }

impl PState {
    /// `State`
    pub fn state(self) -> i32 {
        match self { PState::Neutral => ps::NEUTRAL, PState::BearCaptured => ps::BEAR_CAPTURED, PState::UsecCaptured => ps::USEC_CAPTURED, _ => ps::NONE }
    }
}

/// a `TacticalPoint` of the level (server side)
#[derive(Clone, Debug)]
pub struct TacticalPoint {
    pub number_of_point: i32,
    pub point_name: i32,
    pub spawn_at_base: bool,
    pub players_needed: i32,
    pub seconds_for_next_point_add: f32,
    pub capture_step: f32,
    /// `Pos` (`transform.position` at Awake)
    pub pos: Vector3,
    /// `spawnPoints` as `new Spawn(spawnPoint)`
    pub spawn_points: Vec<Spawn>,
    /// the trigger colliders under the point (`GetComponentsInChildren<Collider>()`, triggers only): (object, position)
    pub trigger_colliders: Vec<(usize, Vector3)>,
    pub point_state: i32,
    pub next_point_state: i32,
    pub current: PState,
    /// `Neutral.nextState`
    neutral_next: PState,
    pub capture_progress: f32,
    pub bear_in: i32,
    pub usec_in: i32,
    /// `bears` / `usecs` (Dictionary<Collider, ServerNetPlayer>, insertion order)
    bears: Vec<(ColliderId, PlayerKey)>,
    usecs: Vec<(ColliderId, PlayerKey)>,
    bear_boost_list: Vec<PlayerKey>,
    usec_boost_list: Vec<PlayerKey>,
    bear_single_list: Vec<PlayerKey>,
    usec_single_list: Vec<PlayerKey>,
    pub bear_boost: i32,
    pub usec_boost: i32,
    pub bear_single_capture: bool,
    pub usec_single_capture: bool,
    earn_exp_neutralize: Vec<PlayerKey>,
    earn_exp_capture: Vec<PlayerKey>,
    server_update: bool,
    update_time: f32,
    progress_time: f32,
}

impl TacticalPoint {
    /// `Awake` from the level data
    fn from_level(d: &cw_data::objects::TacticalPoint) -> Self {
        Self {
            number_of_point: d.number_of_point, point_name: d.point_name, spawn_at_base: d.spawn_at_base, players_needed: d.players_needed,
            seconds_for_next_point_add: d.seconds_for_next_point_add, capture_step: d.capture_step, pos: d.pos,
            spawn_points: d.spawns.iter().map(|&(pos, euler)| Spawn { pos, euler }).collect(), trigger_colliders: d.trigger_colliders.clone(),
            point_state: d.point_state, next_point_state: ps::NEUTRAL, current: PState::Neutral, neutral_next: PState::Neutral,
            capture_progress: 0.0, bear_in: 0, usec_in: 0, bears: Vec::new(), usecs: Vec::new(), bear_boost_list: Vec::new(),
            usec_boost_list: Vec::new(), bear_single_list: Vec::new(), usec_single_list: Vec::new(), bear_boost: 1, usec_boost: 1,
            bear_single_capture: false, usec_single_capture: false, earn_exp_neutralize: Vec::new(), earn_exp_capture: Vec::new(),
            server_update: false, update_time: 0.0, progress_time: 0.0,
        }
    }
    /// `IsBasePoint`
    pub fn is_base_point(&self) -> bool { self.point_state == ps::BEAR_HOME_BASE || self.point_state == ps::USEC_HOME_BASE }
    /// `InAction`
    pub fn in_action(&self) -> bool { self.capture_progress > 0.0 && self.capture_progress < 1.0 }
    /// `Serialize`
    pub fn serialize(&self, s: &mut ENetworkStream) {
        let mut v = self.bear_in as i16;
        let mut v2 = self.usec_in as i16;
        s.ser_short(&mut v);
        s.ser_short(&mut v2);
        let mut p = self.capture_progress;
        s.ser_float(&mut p);
        let mut v3 = self.point_state;
        s.ser_int(&mut v3);
    }
}

/// the Tactical Conquest fields of the mode
#[derive(Clone, Debug)]
pub struct TcFlow {
    pub points: Vec<TacticalPoint>,
    time_capture_points: f32,
    /// `TacticalPoint.canUpdate` (static, initially true)
    pub can_update: bool,
    temp_bear_wincount: f32,
    temp_usec_wincount: f32,
}

impl Default for TcFlow {
    fn default() -> Self { Self { points: Vec::new(), time_capture_points: 0.0, can_update: true, temp_bear_wincount: 0.0, temp_usec_wincount: 0.0 } }
}

/// `CVars.g_neutralizexp` (CVars.cs:151)
pub(crate) const G_NEUTRALIZE_XP: f32 = 25.0;

impl<T: Transport, B: BackendApi> World<T, B> {
    pub(crate) fn is_tactical_conquest(&self) -> bool { self.game.as_ref().map(|g| g.mode == MODE_TACTICAL_CONQUEST).unwrap_or(false) }
    fn tc(&self) -> &TcFlow { &self.game.as_ref().expect("Peer.ServerGame").flow.tc }
    fn tc_mut(&mut self) -> &mut TcFlow { &mut self.game.as_mut().expect("Peer.ServerGame").flow.tc }
    /// `ServerTacticalConquestGame.TacticalPoints`
    pub fn tactical_points(&self) -> &[TacticalPoint] { self.game.as_ref().map(|g| g.flow.tc.points.as_slice()).unwrap_or(&[]) }
    fn tc_keys(&self) -> Vec<PlayerKey> { self.game.as_ref().unwrap().server_net_players.clone() }

    /// `MainInitialize` / `OnLevelLoaded` -> `InitTacticalPoint`: the active points (Awake, then Start's `Clear`), sorted by
    /// `SortTP`, all set as server entities
    pub(crate) fn tc_main_initialize(&mut self) {
        let mut pts: Vec<TacticalPoint> = self.level.tactical_points.iter().filter(|p| p.active).map(TacticalPoint::from_level).collect();
        // SortTP: for every (i, j) swap when ob[i] < ob[j]
        for i in 0..pts.len() {
            for j in 0..pts.len() {
                if pts[i].number_of_point < pts[j].number_of_point { pts.swap(i, j); }
            }
        }
        for p in &mut pts { p.server_update = true; }
        self.tc_mut().points = pts;
        // TacticalPoint.Start: Clear()
        for i in 0..self.tc().points.len() { self.point_clear(i); }
    }

    // ================================================================== TacticalPoint
    /// `TacticalPoint.Clear`
    fn point_clear(&mut self, i: usize) {
        let p = &mut self.tc_mut().points[i];
        p.bears.clear();
        p.usecs.clear();
        p.earn_exp_neutralize.clear();
        p.earn_exp_capture.clear();
        p.update_time = 0.0;
        p.progress_time = 0.0;
        p.capture_progress = 0.0;
        match p.point_state {
            ps::NEUTRAL => p.current = PState::Neutral,
            ps::BEAR_HOME_BASE => p.current = PState::BearHomeBase,
            ps::USEC_HOME_BASE => p.current = PState::UsecHomeBase,
            ps::BEAR_CAPTURED | ps::USEC_CAPTURED => p.current = PState::Neutral,
            _ => {}
        }
        self.point_on_set(i);
    }

    /// `SetState(state)`
    fn point_set_state(&mut self, i: usize, st: PState) {
        self.tc_mut().points[i].current = st;
        self.point_on_set(i);
    }

    /// `currentState.OnSet()`
    fn point_on_set(&mut self, i: usize) {
        let cur = self.tc().points[i].current;
        match cur {
            PState::Neutral => {
                let ps_now = self.tc().points[i].point_state;
                if ps_now == ps::BEAR_CAPTURED { self.point_add_exp_for_neutralize(i, false); }
                if ps_now == ps::USEC_CAPTURED { self.point_add_exp_for_neutralize(i, true); }
                self.tc_mut().points[i].point_state = ps::NEUTRAL;
            }
            PState::BearCaptured | PState::UsecCaptured => {
                self.tc_mut().points[i].point_state = cur.state();
                let name = match self.tc().points[i].point_name { 0 => Str::PointName0, 1 => Str::PointName1, 2 => Str::PointName2, 3 => Str::PointName3, _ => Str::PointName4 };
                let what = if cur == PState::BearCaptured { Str::PointBearCaptured } else { Str::PointUsecCaptured };
                let msg = format!("{} {} {}", self.s(Str::Point), self.s(name), self.s(what));
                self.event_message("", CHAT_NOTIFY, &msg);
                self.point_add_exp_for_capture(i);
            }
            PState::BearHomeBase | PState::UsecHomeBase => {}
        }
    }

    /// `ServerNetPlayer.UnlockClanSkill(skill)`: false in hardcore, else the profile's clan skill
    pub(crate) fn unlock_clan_skill(&self, k: PlayerKey, c: i32) -> bool {
        !self.info.hardcore && self.players[k].user_info.as_ref().map(|u| u.clan_skill_unlocked(c as usize)).unwrap_or(false)
    }

    /// `AddExpForCapture`: who is in the point when it is captured gets `g_capturexp` (x1.1 with `cl_tc`), once per point
    fn point_add_exp_for_capture(&mut self, i: usize) {
        let p = &self.tc_mut().points[i];
        let list: Vec<PlayerKey> = match p.point_state {
            ps::USEC_CAPTURED => p.usecs.iter().map(|e| e.1).collect(),
            ps::BEAR_CAPTURED => p.bears.iter().map(|e| e.1).collect(),
            _ => return,
        };
        for k in list {
            if !self.tc_mut().points[i].earn_exp_capture.contains(&k) {
                let xp = self.globals.cvars.g_capturexp;
                let x = if self.unlock_clan_skill(k, crate::enums::cl_skills::cl_tc) { xp * 1.1 } else { xp };
                self.exp(k, x, 0.0, false);
                self.tc_mut().points[i].earn_exp_capture.push(k);
            }
        }
    }

    /// `AddExpForNeutralize(bear)`: `g_neutralizexp` (x1.1 with `cl_tc`)
    fn point_add_exp_for_neutralize(&mut self, i: usize, bear: bool) {
        let p = &self.tc_mut().points[i];
        let list: Vec<PlayerKey> = if bear { p.bears.iter().map(|e| e.1).collect() } else { p.usecs.iter().map(|e| e.1).collect() };
        for k in list {
            // the usec branch checks earnExpCaptureData (C# quirk), the bear one earnExpNeutralizeData
            let pt = &self.tc_mut().points[i];
            let seen = if bear { pt.earn_exp_neutralize.contains(&k) } else { pt.earn_exp_capture.contains(&k) };
            if seen { continue; }
            let xp = self.globals.cvars.g_neutralizexp;
            let x = if self.unlock_clan_skill(k, crate::enums::cl_skills::cl_tc) { xp * 1.1 } else { xp };
            self.exp(k, x, 0.0, false);
            self.tc_mut().points[i].earn_exp_neutralize.push(k);
        }
    }

    /// `currentState.Update()`
    fn point_state_update(&mut self, i: usize) {
        let cur = self.tc().points[i].current;
        match cur {
            PState::Neutral => self.neutral_update(i),
            PState::BearCaptured => {
                let p = &mut self.tc_mut().points[i];
                if (p.bear_in > p.usec_in || p.usec_in == 0) && !p.bear_single_capture {
                    if p.capture_progress < 1.0 { p.capture_progress += p.capture_step * p.bear_boost as f32; }
                    if p.capture_progress > 1.0 { p.capture_progress = 1.0; }
                }
                if p.bear_in < p.usec_in && (p.usec_in >= p.players_needed || p.usec_single_capture) && !(p.capture_progress <= 0.0) {
                    p.capture_progress -= 2.0 * p.capture_step * p.usec_boost as f32;
                    if !(p.capture_progress > 0.0) { p.capture_progress = 0.0; self.point_set_state(i, PState::Neutral); }
                }
            }
            PState::UsecCaptured => {
                let p = &mut self.tc_mut().points[i];
                if (p.bear_in < p.usec_in || p.bear_in == 0) && !p.bear_single_capture {
                    if p.capture_progress < 1.0 { p.capture_progress += p.capture_step * p.usec_boost as f32; }
                    if p.capture_progress > 1.0 { p.capture_progress = 1.0; }
                }
                if p.bear_in > p.usec_in && (p.bear_in >= p.players_needed || p.bear_single_capture) && !(p.capture_progress <= 0.0) {
                    p.capture_progress -= 2.0 * p.capture_step * p.bear_boost as f32;
                    if !(p.capture_progress > 0.0) { p.capture_progress = 0.0; self.point_set_state(i, PState::Neutral); }
                }
            }
            PState::BearHomeBase | PState::UsecHomeBase => {}
        }
    }

    /// `Neutral.Update`
    fn neutral_update(&mut self, i: usize) {
        let p = &mut self.tc_mut().points[i];
        if p.bear_in < p.players_needed && p.usec_in < p.players_needed && !p.usec_single_capture && !p.bear_single_capture {
            if p.capture_progress > 0.0 { p.capture_progress -= p.capture_step; }
            if p.capture_progress < 0.0 { p.capture_progress = 0.0; }
            return;
        }
        let (b, u, bb, ub) = (p.bear_in, p.usec_in, p.bear_boost, p.usec_boost);
        if b > u { self.capture_check(i, b, u, PState::BearCaptured, PState::UsecCaptured, bb); }
        // the counts are read again: a capture above does not change them
        let p = &self.tc().points[i];
        if p.usec_in > p.bear_in { self.capture_check(i, u, b, PState::UsecCaptured, PState::BearCaptured, ub); }
    }

    /// `Neutral.CaptureCheck(more, less, moreP, lessP, boost)`
    fn capture_check(&mut self, i: usize, more: i32, less: i32, more_p: PState, less_p: PState, boost: i32) {
        if more <= less { return; }
        let p = &mut self.tc_mut().points[i];
        if p.neutral_next == PState::Neutral { p.neutral_next = more_p; }
        if p.neutral_next == more_p && p.capture_progress < 1.0 {
            p.capture_progress += p.capture_step * boost as f32;
            if p.capture_progress >= 1.0 {
                p.capture_progress = 1.0;
                self.point_set_state(i, more_p);
                self.tc_mut().points[i].neutral_next = PState::Neutral;
            }
            self.tc_mut().points[i].next_point_state = more_p.state();
        }
        let p = &mut self.tc_mut().points[i];
        if p.neutral_next == less_p && p.capture_progress <= 1.0 {
            p.capture_progress -= p.capture_step * boost as f32;
            if p.capture_progress <= 0.0 {
                p.capture_progress = 0.0;
                p.neutral_next = PState::Neutral;
                p.next_point_state = ps::NEUTRAL;
            }
        }
    }

    /// `Collider.enabled` of a collider that entered a point: the player's live character controller
    fn point_collider_enabled(&self, c: ColliderId, k: PlayerKey) -> bool {
        self.players.get(k).map(|p| p.is_alive()).unwrap_or(false) && self.objs.get(&k).map(|o| o.mover.controller == c).unwrap_or(false)
    }

    /// every `TacticalPoint.Update` (MonoBehaviour Update, after `Peer.OnUpdate`); only the server part runs here
    pub(crate) fn tactical_points_update(&mut self) {
        if !self.is_tactical_conquest() { return; }
        let time = self.time.time;
        let round_going = self.game.as_ref().map(|g| g.state == MatchState::RoundGoing).unwrap_or(false);
        for i in 0..self.tc().points.len() {
            if !self.tc().points[i].server_update { continue; }
            if self.tc().points[i].progress_time < time {
                self.tc_mut().points[i].progress_time = time + PROGRESS_DELTA_TIME;
                if round_going && self.tc().can_update { self.point_state_update(i); }
            }
            if self.tc().points[i].update_time < time {
                self.tc_mut().points[i].update_time = time + 1.0;
                let usecs = self.tc().points[i].usecs.clone();
                let bears = self.tc().points[i].bears.clone();
                let dead_u: Vec<(ColliderId, PlayerKey)> = usecs.into_iter().filter(|&(c, k)| !self.point_collider_enabled(c, k)).collect();
                let dead_b: Vec<(ColliderId, PlayerKey)> = bears.into_iter().filter(|&(c, k)| !self.point_collider_enabled(c, k)).collect();
                let p = &mut self.tc_mut().points[i];
                for (c, k) in dead_u {
                    p.usec_boost_list.retain(|&x| x != k);
                    p.usec_single_list.retain(|&x| x != k);
                    p.usecs.retain(|e| e.0 != c);
                }
                for (c, k) in dead_b {
                    p.bear_boost_list.retain(|&x| x != k);
                    // `_bearSingleCaptureList.Contains` -> `_usecSingleCaptureList.Remove` (C# quirk)
                    if p.bear_single_list.contains(&k) { if let Some(at) = p.usec_single_list.iter().position(|&x| x == k) { p.usec_single_list.remove(at); } }
                    p.bears.retain(|e| e.0 != c);
                }
                p.usec_in = p.usecs.len() as i32;
                p.bear_in = p.bears.len() as i32;
                p.usec_boost = if p.usec_boost_list.is_empty() { 1 } else { 2 };
                p.bear_boost = if p.bear_boost_list.is_empty() { 1 } else { 2 };
                p.usec_single_capture = !p.usec_single_list.is_empty();
                p.bear_single_capture = !p.bear_single_list.is_empty();
            }
        }
    }

    /// `TacticalPoint.OnTriggerEnter(other)` (server part) for a non-trigger collider of player `k`. Never called by the frame:
    /// the port delivers no trigger events. A gunsmith with `cl_weap2` / `cl_weap3` joins the capture boost / single capture lists.
    pub fn tactical_point_trigger_enter(&mut self, i: usize, c: ColliderId, k: PlayerKey) {
        if !self.tc().points[i].server_update { return; }
        let bear = self.players[k].is_bear();
        let gunsmith = self.players[k].user_info.as_ref().map(|u| u.player_class) == Some(crate::enums::player_class::gunsmith);
        let (w2, w3) = (self.unlock_clan_skill(k, crate::enums::cl_skills::cl_weap2), self.unlock_clan_skill(k, crate::enums::cl_skills::cl_weap3));
        let p = &mut self.tc_mut().points[i];
        let (list, boost, single) = if bear { (&mut p.bears, &mut p.bear_boost_list, &mut p.bear_single_list) } else { (&mut p.usecs, &mut p.usec_boost_list, &mut p.usec_single_list) };
        if list.iter().any(|e| e.0 == c) { return; }
        list.push((c, k));
        if gunsmith {
            if !boost.contains(&k) && w2 { boost.push(k); }
            if !single.contains(&k) && w3 { single.push(k); }
        }
    }

    /// `TacticalPoint.OnTriggerExit(other)` (server part)
    pub fn tactical_point_trigger_exit(&mut self, i: usize, c: ColliderId, k: PlayerKey) {
        if !self.tc().points[i].server_update { return; }
        let p = &mut self.tc_mut().points[i];
        if let Some(at) = p.bears.iter().position(|e| e.0 == c) {
            p.bear_boost_list.retain(|&x| x != k);
            p.bear_single_list.retain(|&x| x != k);
            p.bears.remove(at);
        } else if let Some(at) = p.usecs.iter().position(|e| e.0 == c) {
            p.usec_boost_list.retain(|&x| x != k);
            p.usec_single_list.retain(|&x| x != k);
            p.usecs.remove(at);
        }
    }

    // ================================================================== ServerTacticalConquestGame
    /// `UpdateMatch`
    pub(crate) fn update_match_tc(&mut self) {
        let state = self.game.as_ref().unwrap().state;
        match state {
            MatchState::Stoped => {
                if !self.stop_on_quit() {
                    let n = self.game_player_count();
                    if n > 1 { self.match_start(); self.round_start(); }
                    else if n == 1 { self.match_start(); self.alone_start(); }
                }
            }
            MatchState::Alone => {
                if !self.stop_on_quit() && self.game_player_count() > 1 { self.match_start(); self.round_start(); }
            }
            MatchState::MatchResult => {
                if self.on_next_time_event() { self.game.as_mut().unwrap().state = MatchState::Stoped; }
            }
            MatchState::RoundGoing => {
                if self.stop_on_all_exit() { return; }
                if self.on_next_time_event() { self.round_end(); self.match_end(); }
                // ServerLeagueSystem.Enabled is false: matchNeededPoints
                let needed = self.mode_info_int_pub("matchNeededPoints");
                let f = &self.game.as_ref().unwrap().flow;
                if f.usec_win_count >= needed || f.bear_win_count >= needed { self.round_end(); self.match_end(); }
            }
            _ => {}
        }
    }

    /// `ClearData` (MatchStart)
    pub(crate) fn tc_clear_data(&mut self) {
        for i in 0..self.tc().points.len() { self.point_clear(i); }
        let tc = self.tc_mut();
        tc.temp_bear_wincount = 0.0;
        tc.temp_usec_wincount = 0.0;
    }

    /// `MatchEnd`: `AddExpForMatchEnd` before the base (the base part runs in `match_end`)
    pub(crate) fn tc_add_exp_for_match_end(&mut self) {
        let (bw, uw) = { let f = &self.game.as_ref().unwrap().flow; (f.bear_win_count, f.usec_win_count) };
        let (num, num2) = if uw < bw { (uw / 6, bw / 2) } else if uw > bw { (uw / 2, bw / 6) } else { (uw / 4, bw / 4) };
        for k in self.tc_keys() {
            let p = &mut self.players[k];
            if p.is_spectactor() { continue; }
            let bear = p.is_bear();
            if bw != 0 || uw != 0 {
                let w = if bear { if bw >= uw { 1 } else { -1 } } else if bw <= uw { 1 } else { -1 };
                if let Some(st) = p.stats.as_mut() { st.is_winner = w; }
            }
            // the bear sets matchExpBonus after Exp, the usec before (Exp does not read it)
            p.match_exp_bonus = if bear { num2 } else { num };
            self.exp(k, if bear { num2 } else { num } as f32, 0.0, false);
        }
    }

    /// `MatchEnd` after the base: the points are cleared
    pub(crate) fn tc_match_end_after(&mut self) {
        for i in 0..self.tc().points.len() { self.point_clear(i); }
    }

    /// `OnLateUpdate` after the base
    pub(crate) fn tc_on_late_update(&mut self) {
        let time = self.time.time;
        let (state, ib, iu) = { let g = self.game.as_ref().unwrap(); (g.state, g.flow.i_bear_count, g.flow.i_usec_count) };
        self.tc_mut().can_update = !(state == MatchState::Alone || state == MatchState::MatchResult || ib < 3 || iu < 3);
        if self.tc().time_capture_points < time {
            self.tc_mut().time_capture_points = time + DELTA_TIME_CAPTURE_POINTS;
            let (mut u, mut b) = (0, 0);
            for p in self.tc().points.iter().filter(|p| !p.is_base_point()) {
                if p.point_state == ps::USEC_CAPTURED { u += 1; }
                if p.point_state == ps::BEAR_CAPTURED { b += 1; }
            }
            let f = &mut self.game.as_mut().unwrap().flow;
            f.usec_win_count += u;
            f.bear_win_count += b;
        }
        // CVars.TCAutoBalance is false
    }

    /// `getSpawnPoint(isBear, ID)`: a spawn point of point `ID` when the team holds it (`SpawnAtBase`: the first base point)
    pub(crate) fn get_spawn_point_tc(&mut self, is_bear: bool, id: i32) -> Option<Spawn> {
        let n = self.tc().points.len();
        for i in 0..n {
            if self.tc().points[i].number_of_point != id { continue; }
            let mut t = i;
            if self.tc().points[i].spawn_at_base {
                if let Some(b) = self.tc().points.iter().position(|p| p.is_base_point()) {
                    self.print("[cw] SpawnAtBase!!!");
                    t = b;
                }
            }
            let p = &self.tc().points[t];
            let flag = (p.point_state == ps::BEAR_CAPTURED || p.point_state == ps::BEAR_HOME_BASE) && is_bear;
            let flag2 = (p.point_state == ps::USEC_CAPTURED || p.point_state == ps::USEC_HOME_BASE) && !is_bear;
            if (!flag && !flag2) || p.spawn_points.is_empty() { continue; }
            let count = p.spawn_points.len() as i32;
            let r = self.urandom.range_i(0, count - 1);
            return Some(self.tc().points[t].spawn_points[r as usize]);
        }
        None
    }

    /// the `Serialize` tail: state, time left, bear / USEC win counts, the points
    pub(crate) fn tc_serialize_tail(&mut self, s: &mut ENetworkStream) {
        let now = self.now_f();
        let g = self.game.as_ref().unwrap();
        let mut v = g.state as i32;
        s.ser_int(&mut v);
        let mut v2 = cw_math::mathf::max(g.flow.next_event_time - now, 0.0);
        s.ser_float(&mut v2);
        let (mut b, mut u) = (g.flow.bear_win_count, g.flow.usec_win_count);
        s.ser_int(&mut b);
        s.ser_int(&mut u);
        let mut v3 = g.flow.tc.points.len() as i16;
        s.ser_short(&mut v3);
        for p in &g.flow.tc.points { p.serialize(s); }
    }
}
