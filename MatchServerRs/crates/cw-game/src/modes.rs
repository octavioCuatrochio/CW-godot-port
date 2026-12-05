//! Phase 10: the match flow of `BaseServerGame` and the modes (`ServerDeathMatchGame`; the team modes follow).
//! - `MainInitialize` (spawn points, `matches`, `matchesTimer`), `OnFixedUpdate` (`UpdateMatch`, bots, players)
//! - `MatchStart` / `RoundStart` / `RoundEnd` / `MatchEnd` / `AloneStart`, `StopOnQuit`, `StopOnAllExit`, `OnMatchesEnded`
//! - `getSpawnPoint`, the mode's `Serialize` tail
//!
//! The match result (`MatchResultData`, `Stats`, contracts, achievements, `SaveMasteringStats`) is Phase 11: `MatchEnd` sends
//! the per-player `MatchEndFromServer` with what Phase 11 will fill.
use crate::globals::{MODE_DEATHMATCH, MODE_TACTICAL_CONQUEST, MODE_TARGET_DESIGNATION, MODE_TEAM_ELIMINATION};
use crate::lang::Str;
use crate::player::{ETimer, PlayerKey};
use crate::world::{BackendApi, MatchState, Spawn, World};
use cw_math::Vector3;
use cw_net::Transport;
use cw_wire::{Arg, ENetworkStream};

/// `CVars.g_matchMaxTime` (CVars.cs:172)
pub const G_MATCH_MAX_TIME: f32 = 3600.0;
/// `CVars.RandomSpawn` (CVars.cs:265)
pub const RANDOM_SPAWN: bool = false;
/// `IDUtil.NoID2` (IDUtil.cs:7)
pub const NO_ID2: i32 = -2;
/// `RadioEnum.round_start` (RadioEnum.cs: the 15th member, no explicit values)
pub const RADIO_ROUND_START: i32 = 14;
/// `ChatInfo.notify_message` (ChatInfo.cs)
pub const CHAT_NOTIFY: i32 = 6;
/// `RadioEnum.youreVIP` / `viponsite`
pub const RADIO_YOURE_VIP: i32 = 16;
pub const RADIO_VIP_ON_SITE: i32 = 17;
/// `CVars.VIP_test` (CVars.cs:115), `VIP_health` (:130), `g_VIPRequiredPlayers` (:256)
pub const VIP_TEST: bool = false;
pub const VIP_HEALTH: f32 = 1000.0;
pub const G_VIP_REQUIRED_PLAYERS: i32 = 2;
/// `Buffs.defender`
pub const BUFF_DEFENDER: i32 = 0x10000;

/// the match-flow state of `BaseServerGame` / `BaseGame` and the mode
#[derive(Clone, Debug)]
pub struct MatchFlow {
    /// `BaseGame.nextEventTime`
    pub next_event_time: f32,
    /// `matchesTimer`
    pub matches_timer: ETimer,
    /// the mode's spawn list (`ServerDeathMatchGame.spawns`)
    pub spawns: Vec<Spawn>,
    pub i_bear_count: i32,
    pub i_usec_count: i32,
    pub bear_win_count: i32,
    pub usec_win_count: i32,
    pub match_start_time: f32,
    pub is_night: bool,
    /// `BaseGame.placementIndex` (-1: none)
    pub placement_index: i32,
    /// Target Designation
    pub td: crate::target_designation::TdFlow,
    /// Tactical Conquest
    pub tc: crate::tactical_conquest::TcFlow,
}

impl Default for MatchFlow {
    fn default() -> Self {
        Self { next_event_time: 0.0, matches_timer: ETimer::default(), spawns: Vec::new(), i_bear_count: 0, i_usec_count: 0, bear_win_count: 0,
            usec_win_count: 0, match_start_time: 0.0, is_night: false, placement_index: -1, td: Default::default(), tc: Default::default() }
    }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    fn flow(&mut self) -> &mut MatchFlow { &mut self.game.as_mut().expect("Peer.ServerGame").flow }
    fn mode(&self) -> i32 { self.game.as_ref().map(|g| g.mode).unwrap_or(-1) }

    /// `GameModeInfo.<key>` as a float, the field initializer when the table has no such key
    pub(crate) fn mode_info_float(&self, key: &str, default: f32) -> f32 {
        let mi = self.info.map_index;
        self.globals.maps.get(mi as usize).and_then(|m| m.mode_info(self.info.game_mode)).and_then(|v| v.get(key)).and_then(|v| v.as_f64()).map(|v| v as f32).unwrap_or(default)
    }

    /// `Main.GameModeInfo.<key> = v` (the map's mode info object is shared: the change lasts for the process)
    pub(crate) fn set_mode_info_float(&mut self, key: &str, v: f32) {
        let (mi, gm) = (self.info.map_index, self.info.game_mode);
        if let Some((_, info)) = self.globals.maps.get_mut(mi as usize).and_then(|m| m.modes.iter_mut().find(|(k, _)| *k == gm)) {
            if let Some(o) = info.as_object_mut() { o.insert(key.to_string(), serde_json::json!(v as f64)); }
        }
    }

    // ================================================================== MainInitialize
    /// `BaseServerGame.MainInitialize` (after `ServerGame::new`) and the mode's: DeathMatch keeps the `isDeathMatch` points
    pub(crate) fn game_main_initialize(&mut self) {
        let now = self.now_f();
        let mode = self.mode();
        // FindObjectsOfType(typeof(SpawnPoint)): the active ones
        let points: Vec<Spawn> = self.level.spawn_points.iter().filter(|p| p.active && match mode {
            MODE_DEATHMATCH => p.is_death_match,
            MODE_TEAM_ELIMINATION => p.is_team_elimination,
            _ => false, // TargetDesignation / TacticalConquest: their MainInitialize
        }).map(|p| Spawn { pos: p.pos, euler: p.euler }).collect();
        let f = self.flow();
        f.matches_timer.start(now);
        f.spawns = points;
        if mode == MODE_TARGET_DESIGNATION { self.td_main_initialize(); }
        if mode == MODE_TACTICAL_CONQUEST { self.tc_main_initialize(); }
        self.invoke_repeating(crate::routines::Owner::Game, crate::routines::InvokeMethod::UpdateNight, 1.0, 60.0);
    }

    /// `BaseServerGame.UpdateNight`
    pub(crate) fn update_night(&mut self) {
        let hour = local_hour() + 2;
        self.flow().is_night = (2..=8).contains(&hour);
    }

    // ================================================================== OnFixedUpdate
    /// `BaseServerGame.OnFixedUpdate` (no league): `UpdateMatch`, `BotManager.Tick` (Phase 12), each player's `CallFixedUpdate`
    pub(crate) fn game_on_fixed_update(&mut self) {
        if self.game.is_none() { return; }
        self.update_match();
        self.bot_tick();
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for k in keys { if self.players.get(k).map(|p| p.active).unwrap_or(false) { self.player_call_fixed_update(k); } }
    }

    fn player_count(&self) -> i32 { self.game_player_count() }
    pub(crate) fn on_next_time_event(&self) -> bool { self.now_f() > self.game.as_ref().map(|g| g.flow.next_event_time).unwrap_or(0.0) }

    /// `OnMatchesEnded`
    fn on_matches_ended(&mut self) -> bool {
        let now = self.now_f();
        let max = self.globals.cvars.g_match_max_time;
        let g = self.game.as_mut().unwrap();
        if g.flow.matches_timer.elapsed(now) > max { g.matches = 0; }
        g.matches <= 0
    }

    /// `StopOnQuit`
    pub(crate) fn stop_on_quit(&mut self) -> bool {
        if self.game.as_ref().unwrap().matches == NO_ID2 { return true; }
        if self.on_matches_ended() {
            let keys = self.game.as_ref().unwrap().server_net_players.clone();
            let r = self.s(Str::ServerRestarted).to_string();
            for k in keys { self.quit_from_client(k, &r); }
            self.game.as_mut().unwrap().matches = NO_ID2;
            self.quit = true; // Main.Quit()
            return true;
        }
        false
    }

    /// `BaseRpcNetPlayer.QuitFromClient(reason)` -> `Peer.ServerGame.PlayerDisconnected(serverPlayer, reason)`
    fn quit_from_client(&mut self, k: PlayerKey, reason: &str) { self.game_player_disconnected(k, reason); }

    /// `StopOnAllExit`
    pub(crate) fn stop_on_all_exit(&mut self) -> bool {
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        let flag = keys.iter().all(|&k| self.players[k].is_spectactor() && self.players[k].is_loading_finished);
        if flag { self.round_pre_end(); self.round_end(); self.match_end(); }
        flag
    }

    /// the mode's `UpdateMatch`
    fn update_match(&mut self) {
        match self.mode() {
            MODE_DEATHMATCH => self.update_match_deathmatch(),
            MODE_TEAM_ELIMINATION => self.update_match_team_elimination(),
            MODE_TARGET_DESIGNATION => self.update_match_td(),
            MODE_TACTICAL_CONQUEST => self.update_match_tc(),
            _ => {}
        }
    }

    /// `ServerDeathMatchGame.UpdateMatch`
    fn update_match_deathmatch(&mut self) {
        let state = self.game.as_ref().unwrap().state;
        match state {
            MatchState::Stoped => {
                if !self.stop_on_quit() {
                    let n = self.player_count();
                    if n > 1 { self.match_start(); self.round_start(); }
                    else if n == 1 { self.match_start(); self.alone_start(); }
                }
            }
            MatchState::Alone => {
                if !self.stop_on_quit() && self.player_count() > 1 { self.match_start(); self.round_start(); }
            }
            MatchState::MatchResult => {
                if self.on_next_time_event() { self.game.as_mut().unwrap().state = MatchState::Stoped; }
            }
            MatchState::RoundGoing => {
                if self.stop_on_all_exit() { return; }
                if self.on_next_time_event() { self.round_end(); self.match_end(); return; }
                let needed = self.mode_info_int_pub("matchNeededPoints");
                let keys = self.game.as_ref().unwrap().server_net_players.clone();
                // the C# loop keeps going after a MatchEnd (it ends the round again for every later player with enough points)
                for k in keys {
                    if self.players[k].points() >= needed { self.round_end(); self.match_end(); }
                }
            }
            _ => {}
        }
    }

    /// `ServerTeamEliminationGame.UpdateMatch`
    fn update_match_team_elimination(&mut self) {
        let state = self.game.as_ref().unwrap().state;
        match state {
            MatchState::Stoped => {
                if !self.stop_on_quit() {
                    let n = self.player_count();
                    if n > 1 { self.match_start(); self.round_start(); }
                    else if n == 1 { self.match_start(); self.alone_start(); }
                }
            }
            MatchState::Alone => {
                if !self.stop_on_quit() && self.player_count() > 1 { self.match_start(); self.round_start(); }
            }
            MatchState::MatchResult => {
                if self.on_next_time_event() { self.game.as_mut().unwrap().state = MatchState::Stoped; }
            }
            MatchState::RoundGoing => {
                if self.stop_on_all_exit() { return; }
                // no `break` after the time-out MatchEnd: the kill-count check runs too (C# order kept)
                if self.on_next_time_event() { self.round_end(); self.match_end(); }
                let needed = self.mode_info_int_pub("matchNeededTeamKills");
                let f = &self.game.as_ref().unwrap().flow;
                if f.usec_win_count >= needed || f.bear_win_count >= needed { self.round_end(); self.match_end(); }
            }
            _ => {}
        }
    }

    /// DeathMatch and TeamElimination time their rounds with `nextEventTime` the same way
    fn timed_mode(&self) -> bool { matches!(self.mode(), MODE_DEATHMATCH | MODE_TEAM_ELIMINATION) }

    /// the mode's `BearWins(bearWins)`: TeamElimination counts the round; the base tells each player
    pub(crate) fn bear_wins(&mut self, bear_wins: bool) {
        if self.mode() == MODE_TARGET_DESIGNATION { self.td_bear_wins(bear_wins); }
        if matches!(self.mode(), MODE_TEAM_ELIMINATION | MODE_TACTICAL_CONQUEST) {
            let f = self.flow();
            if bear_wins { f.bear_win_count += 1; } else { f.usec_win_count += 1; }
            return;
        }
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys {
            let bear = self.players[k].is_bear();
            if let Some(st) = self.players[k].stats.as_mut() { st.is_winner = if bear { if bear_wins { 1 } else { -1 } } else if !bear_wins { 1 } else { -1 }; }
            self.to_client(k, "BearWinsFromServer", vec![Arg::Bool(bear_wins)]);
        }
    }

    /// the mode's `OnLateUpdate` after `BaseServerGame.OnLateUpdate`
    pub(crate) fn mode_on_late_update(&mut self) {
        if self.game.is_none() { return; }
        if self.mode() == MODE_TACTICAL_CONQUEST { self.tc_on_late_update(); return; }
        if self.mode() != MODE_TEAM_ELIMINATION { return; }
        // the defender buff: teammates within 15 m of the VIP (every teammate with `--testVip`)
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        let test_vip = self.info.test_vip;
        for k in keys {
            let vip = self.game.as_ref().unwrap().vip;
            let Some(v) = vip else {
                let b = &mut self.players[k].player_info.buffs; if *b & BUFF_DEFENDER != 0 { *b -= BUFF_DEFENDER; }
                continue;
            };
            if self.players[k].player_info.buffs & crate::movement::buffs::VIP != 0 { continue; } // IsVip
            let same_team = self.players[v].is_bear() == self.players[k].is_bear();
            if test_vip {
                let b = &mut self.players[k].player_info.buffs;
                if *b & BUFF_DEFENDER != 0 { *b -= BUFF_DEFENDER; }
                if same_team { *b |= BUFF_DEFENDER; }
                continue;
            }
            let d = (self.player_position(v) - self.player_position(k)).magnitude();
            let b = &mut self.players[k].player_info.buffs;
            if *b & BUFF_DEFENDER != 0 { *b -= BUFF_DEFENDER; }
            if d < 15.0 && same_team { *b |= BUFF_DEFENDER; }
        }
        // `CVars.TEAutoBalance` is false (CVars.cs:80)
    }

    // ================================================================== VIP (Team Elimination)
    /// `CanSpawnAsVIP(player)`: the first player to spawn while there is no VIP, of the other team than the last VIP, with
    /// `g_VIPRequiredPlayers` on each team (`BearCount` / `UsecCount`: non-spectators)
    pub(crate) fn can_spawn_as_vip(&mut self, k: PlayerKey) -> bool {
        let Some(g) = self.game.as_ref() else { return false };
        if g.vip.is_some() || g.mode != MODE_TEAM_ELIMINATION { return false; }
        let keys = g.server_net_players.clone();
        let bears = keys.iter().filter(|&&q| !self.players[q].is_spectactor() && self.players[q].is_bear()).count() as i32;
        let usecs = keys.iter().filter(|&&q| !self.players[q].is_spectactor() && !self.players[q].is_bear()).count() as i32;
        let pt = self.players[k].player_info.player_type;
        let bear_vip = g.bear_vip;
        use cw_wire::serializables::consts::PLAYER_TYPE_SPECTACTOR;
        let c = &self.globals.cvars;
        if c.vip_test || ((bear_vip == PLAYER_TYPE_SPECTACTOR || pt != bear_vip) && bears >= c.g_vip_required_players && usecs >= c.g_vip_required_players) {
            let g = self.game.as_mut().unwrap();
            g.vip = Some(k);
            g.bear_vip = pt;
            return true;
        }
        false
    }

    /// `DespawnVIP(player)`: the VIP died or left; every enemy player gets 20
    pub(crate) fn despawn_vip(&mut self, k: PlayerKey) {
        let Some(g) = self.game.as_ref() else { return };
        if g.vip != Some(k) { return; }
        for q in g.server_net_players.clone() {
            if q != k && !self.is_team(q, k) && !self.players[q].is_spectactor() { self.exp(q, 20.0, 0.0, false); }
        }
        self.game.as_mut().unwrap().vip = None;
    }

    /// `VIPSpawned(player)`: the team / enemy messages
    fn vip_spawned(&mut self, k: PlayerKey) {
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        let (mine, theirs) = (self.s(Str::VIPInYourTeam).to_string(), self.s(Str::VIPInEnemyTeam).to_string());
        for q in keys {
            if q == k { continue; }
            let msg = if self.is_team(q, k) { &mine } else { &theirs };
            self.to_client(q, "GameEventMessageFromServer", vec![Arg::Str(String::new()), Arg::Int(CHAT_NOTIFY), Arg::Str(msg.clone())]);
        }
    }

    /// the VIP part of `ServerNetPlayer.RevivePlayer` (after the base, before `spectator_timer.Stop()`)
    pub(crate) fn revive_vip(&mut self, k: PlayerKey) {
        if !self.can_spawn_as_vip(k) { return; }
        let vip_health = self.globals.cvars.vip_health as f32;
        let p = &mut self.players[k];
        p.player_info.health = vip_health;
        p.vip = true;
        self.to_client(k, "RadioFromServer", vec![Arg::Int(RADIO_YOURE_VIP)]);
        self.radio_all(RADIO_VIP_ON_SITE);
        self.vip_spawned(k);
        if self.info.test_vip {
            // EnableTestVipParams: Armor += 200, then the head's DamageX of PlayerTransform, which RevivePlayer runs before
            // the player object exists
            self.players[k].player_info.armor += 200.0;
            self.print("[cw] exception: EnableTestVipParams: NullReferenceException (PlayerTransform)");
        }
    }

    // ================================================================== transitions
    /// `BaseServerGame.AloneStart`
    pub(crate) fn alone_start(&mut self) {
        self.game.as_mut().unwrap().state = MatchState::Alone;
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys { self.player_round_start(k); }
        if self.mode() == MODE_TARGET_DESIGNATION { self.td_alone_start(); }
    }

    /// `BaseServerGame.MatchStart` (no league; `Globals.BalanceTeamAtStart` only applies to team games) + the mode's
    pub(crate) fn match_start(&mut self) {
        let now = self.now_f();
        {
            let f = self.flow();
            f.i_bear_count = 0;
            f.i_usec_count = 0;
            f.match_start_time = now;
        }
        self.game.as_mut().unwrap().state = MatchState::MatchStarted;
        // BalanceTeam when `IsTeamGame && BalanceTeamAtStart && usecList.Count + bearList.Count >= 5`: the lists were just
        // cleared, so the condition is false (C# quirk: the count is read before the lists are filled)
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys { self.player_match_start(k); }
        self.print("[cw] MATCH START");
        self.ev_match_start();
        let tc = self.mode() == MODE_TACTICAL_CONQUEST;
        if matches!(self.mode(), MODE_TEAM_ELIMINATION | MODE_TARGET_DESIGNATION) || tc { let f = self.flow(); f.usec_win_count = 0; f.bear_win_count = 0; }
        if self.timed_mode() || self.mode() == MODE_TARGET_DESIGNATION || tc { self.flow().next_event_time = now; }
        if tc { self.tc_clear_data(); }
    }

    /// `BaseServerGame.RoundStart` + the mode's
    pub(crate) fn round_start(&mut self) {
        let td = self.mode() == MODE_TARGET_DESIGNATION;
        if td { self.td_round_start_before(); }
        self.game.as_mut().unwrap().state = MatchState::RoundGoing;
        self.clear_entities();
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for &k in &keys { self.player_round_start(k); }
        self.radio_all(RADIO_ROUND_START);
        if self.timed_mode() || self.mode() == MODE_TACTICAL_CONQUEST {
            let t = self.now_f() + self.mode_info_float("matchRoundTime", 0.0);
            self.flow().next_event_time = t;
        }
        if td { self.td_round_start_after(); }
    }

    /// `BaseServerGame.RoundPreEnd`
    pub(crate) fn round_pre_end(&mut self) {
        let td = self.mode() == MODE_TARGET_DESIGNATION;
        if td { self.td_round_pre_end_before(); }
        self.game.as_mut().unwrap().state = MatchState::RoundPreEnded;
        if td {
            let t = self.now_f() + self.mode_info_float("roundPreparingTime", 6.0) + 4.0;
            self.flow().next_event_time = t;
        }
    }

    /// `BaseServerGame.RoundEnd` + the mode's
    pub(crate) fn round_end(&mut self) {
        let td = self.mode() == MODE_TARGET_DESIGNATION;
        if td { self.td_round_end_before(); }
        self.game.as_mut().unwrap().state = MatchState::RoundEnded;
        self.clear_entities();
        self.stop_mortar_explosions();
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys { self.player_round_end(k); }
        if self.timed_mode() || td || self.mode() == MODE_TACTICAL_CONQUEST { let t = self.now_f(); self.flow().next_event_time = t; }
    }

    /// `BaseServerGame.MatchEnd` + the mode's (the result data is Phase 11)
    pub(crate) fn match_end(&mut self) {
        let tc = self.mode() == MODE_TACTICAL_CONQUEST;
        if tc { self.tc_add_exp_for_match_end(); }
        if self.mode() == MODE_TEAM_ELIMINATION {
            let (bw, uw) = { let f = &self.game.as_ref().unwrap().flow; (f.bear_win_count, f.usec_win_count) };
            if bw != 0 || uw != 0 {
                let keys = self.game.as_ref().unwrap().server_net_players.clone();
                for k in keys {
                    let bear = self.players[k].is_bear();
                    if let Some(st) = self.players[k].stats.as_mut() { st.is_winner = if bear { if bw >= uw { 1 } else { -1 } } else if bw <= uw { 1 } else { -1 }; }
                }
            }
        }
        {
            let f = self.flow();
            if f.i_bear_count == 0 { f.bear_win_count = 0; f.usec_win_count += 1; }
            if f.i_usec_count == 0 { f.bear_win_count += 1; f.usec_win_count = 0; }
        }
        self.game.as_mut().unwrap().matches -= 1;
        self.ev_match_end();
        if self.on_matches_ended() {
            let m = self.s(Str::ServerRestarting).to_string();
            self.event_message("", CHAT_NOTIFY, &m);
            self.peer.is_hidden = true;
            self.peer.is_closing = true;
        }
        self.game.as_mut().unwrap().state = MatchState::MatchResult;
        self.clear_entities();
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        if !keys.is_empty() {
            let mut data = match self.match_end_result(&keys) {
                Ok(d) => d,
                Err(e) => { self.print(format!("[cw] exception: MatchEnd: {e}")); return; }
            };
            self.save_mastering_stats(&keys);
            let _ = self.save_suspects();
            let team = self.game.as_ref().unwrap().is_team_game();
            for k in keys {
                self.player_match_end(k, &mut data);
                if !team || self.players[k].is_spectactor() { continue; }
                use cw_wire::serializables::consts::{PLAYER_TYPE_BEAR, PLAYER_TYPE_USEC};
                match self.players[k].player_info.player_type {
                    PLAYER_TYPE_BEAR => { self.to_client(k, "ChooseTeamFromServer", vec![Arg::Int(1)]); self.players[k].player_info.player_type = PLAYER_TYPE_USEC; }
                    PLAYER_TYPE_USEC => { self.to_client(k, "ChooseTeamFromServer", vec![Arg::Int(0)]); self.players[k].player_info.player_type = PLAYER_TYPE_BEAR; }
                    _ => {}
                }
            }
        }
        let m = self.game.as_ref().unwrap().matches;
        self.print(format!("[cw] MATCH END ({m})"));
        if self.timed_mode() || self.mode() == MODE_TARGET_DESIGNATION || tc {
            let t = self.now_f() + self.mode_info_float("matchResultTime", 30.0);
            self.flow().next_event_time = t;
        }
        if tc { self.tc_match_end_after(); }
    }

    /// `BaseServerGame.Radio(radio)`
    pub(crate) fn radio_all(&mut self, radio: i32) {
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys { self.to_client(k, "RadioFromServer", vec![Arg::Int(radio)]); }
    }

    // ================================================================== the player side
    /// `ServerNetPlayer.MatchStart`
    fn player_match_start(&mut self, k: PlayerKey) {
        let st = self.new_stats();
        let p = &mut self.players[k];
        p.player_info.has_sonar = false;
        p.player_info.has_mortar = false;
        p.stats = Some(st);
        self.to_client(k, "MatchStartFromServer", vec![]);
    }

    /// `ServerNetPlayer.RoundStart`
    fn player_round_start(&mut self, k: PlayerKey) {
        self.despawn_player_object(k);
        self.kill_player(k);
        self.to_client(k, "RoundStartFromServer", vec![]);
    }

    /// `ServerNetPlayer.RoundEnd`
    fn player_round_end(&mut self, k: PlayerKey) {
        self.despawn_player_object(k);
        self.kill_player(k);
        self.to_client(k, "RoundEndFromServer", vec![]);
    }

    // ================================================================== spawn points
    /// the mode's `getSpawnPoint(isBear[, ID])`
    pub(crate) fn get_spawn_point(&mut self, is_bear: bool, id: Option<i32>) -> Option<Spawn> {
        match self.mode() {
            MODE_TACTICAL_CONQUEST => match id { Some(id) => self.get_spawn_point_tc(is_bear, id), None => None },
            MODE_DEATHMATCH => self.get_spawn_point_deathmatch(),
            MODE_TEAM_ELIMINATION => self.get_spawn_point_team_elimination(is_bear),
            MODE_TARGET_DESIGNATION => self.get_spawn_point_td(is_bear),
            _ => Some(Spawn::default()), // BaseServerGame.getSpawnPoint: `new Spawn()` until the team modes are ported
        }
    }

    /// `ServerDeathMatchGame.getSpawnPoint`: the spawn farthest from the closest live player (`RandomSpawn` is false)
    fn get_spawn_point_deathmatch(&mut self) -> Option<Spawn> {
        let mut list: Vec<Spawn> = self.game.as_ref().unwrap().flow.spawns.clone();
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        let live: Vec<Vector3> = keys.iter().filter(|&&k| !self.players[k].is_dead_or_spectactor()).map(|&k| self.player_position(k)).collect();
        let closest = |s: &Spawn| -> i32 {
            let mut num = f32::MAX;
            for p in &live { let m = (*p - s.pos).magnitude(); if m <= num { num = m; } }
            num as i32
        };
        cw_dotnet::sort::sort_by(&mut list, |a, b| closest(a).wrapping_sub(closest(b)));
        if list.is_empty() { return None; } // `list[list.Count - 1]`: ArgumentOutOfRangeException in the C#
        if !self.globals.cvars.random_spawn { return list.last().cloned(); }
        None
    }

    /// `ServerTeamEliminationGame.getClosestPlayerDistance`
    fn closest_player_distance(&self, s: &Spawn, hostile: bool, is_bear: bool) -> f32 {
        let mut num = f32::MAX;
        for &k in &self.game.as_ref().unwrap().server_net_players {
            let p = &self.players[k];
            if !p.is_dead_or_spectactor() && (!hostile || p.is_bear() != is_bear) && (hostile || p.is_bear() == is_bear) {
                let m = (self.player_position(k) - s.pos).magnitude();
                if m <= num { num = m; }
            }
        }
        num
    }

    /// `ServerTeamEliminationGame.getSpawnPoint`: drop the half nearest the enemies, then the one nearest a teammate
    fn get_spawn_point_team_elimination(&mut self, is_bear: bool) -> Option<Spawn> {
        let mut list: Vec<Spawn> = self.game.as_ref().unwrap().flow.spawns.clone();
        let hostile: Vec<i32> = list.iter().map(|s| self.closest_player_distance(s, true, is_bear) as i32).collect();
        // the comparison reads the distance of each spawn; sort indices with the same keys
        let mut idx: Vec<usize> = (0..list.len()).collect();
        cw_dotnet::sort::sort_by(&mut idx, |&a, &b| hostile[a].wrapping_sub(hostile[b]));
        list = idx.into_iter().map(|i| list[i]).collect();
        // `for (num = 0; num < list.Count / 2; num++) list.RemoveAt(0)`: the bound shrinks as the list does
        let mut num = 0;
        while num < list.len() / 2 { list.remove(0); num += 1; }
        let friendly: Vec<i32> = list.iter().map(|s| self.closest_player_distance(s, false, is_bear) as i32).collect();
        let mut idx: Vec<usize> = (0..list.len()).collect();
        cw_dotnet::sort::sort_by(&mut idx, |&a, &b| friendly[a].wrapping_sub(friendly[b]));
        list = idx.into_iter().map(|i| list[i]).collect();
        if list.is_empty() { return None; }
        if !self.globals.cvars.random_spawn { return Some(list[0]); }
        None
    }

    /// `BaseNetPlayer.Position`: the controller's, `h_v3infinity` without one
    pub fn player_position(&self, k: PlayerKey) -> Vector3 {
        self.objs.get(&k).map(|o| o.mover.state.pos).unwrap_or(crate::movement::H_V3INFINITY)
    }

    // ================================================================== Serialize
    /// the mode's `Serialize` after `BaseServerGame.Serialize`
    pub(crate) fn mode_serialize_tail(&mut self, s: &mut ENetworkStream) {
        if self.mode() == MODE_TACTICAL_CONQUEST { self.tc_serialize_tail(s); return; }
        if self.timed_mode() || self.mode() == MODE_TARGET_DESIGNATION {
            let g = self.game.as_ref().unwrap();
            let mut v = g.state as i32;
            s.ser_int(&mut v);
            let mut v2 = cw_math::mathf::max(g.flow.next_event_time - self.now_f(), 0.0);
            s.ser_float(&mut v2);
            if g.mode == MODE_TEAM_ELIMINATION || g.mode == MODE_TARGET_DESIGNATION {
                let (mut u, mut b) = (g.flow.usec_win_count, g.flow.bear_win_count);
                s.ser_int(&mut u);
                s.ser_int(&mut b);
            }
        }
    }

    pub(crate) fn mode_info_int_pub(&self, key: &str) -> i32 {
        let mi = self.info.map_index;
        self.globals.maps.get(mi as usize).and_then(|m| m.mode_info(self.info.game_mode)).and_then(|v| v.get(key)).and_then(|v| v.as_i64()).unwrap_or(0) as i32
    }
}

/// `Convert.ToInt32(DateTime.Now.ToString("%H"))`: the hour of the machine's local time
fn local_hour() -> i32 {
    let t: libc::time_t = unsafe { libc::time(std::ptr::null_mut()) };
    let mut tm: libc::tm = unsafe { std::mem::zeroed() };
    if unsafe { libc::localtime_r(&t, &mut tm) }.is_null() { return 0; }
    tm.tm_hour
}
