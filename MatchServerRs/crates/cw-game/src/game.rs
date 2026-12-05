//! The part of `BaseServerGame` (BaseServerGame.cs) the join flow needs: player lists, slots, `AddPlayer` / `RemovePlayer`,
//! `PlayerDisconnected`, `PlayerConnectedOverheaded`, `EventMessage`, `Radio`, `Chat` and `OnLateUpdate`'s per-player loop.
//! The match state machine, spawn points, VIP, entities and clan buffs are Phase 10/11.
use crate::cvars;
use crate::lang::Str;
use crate::player::PlayerKey;
use crate::userinfo::EPermission;
use crate::world::{BackendApi, MatchState, ServerGame, Slot, World};
use cw_net::Transport;
use cw_wire::{Arg, NetViewId, SERVER_ID};

impl ServerGame {
    /// `Peer.OnServerInitialized`: the mode's game object spawned from its pool, then `BaseServerGame.MainInitialize`
    /// (`matches` from `--matches` or `CVars.n_maxMatches`; `matchesTimer.Start()`, `InvokeRepeating("UpdateNight")`: Phase 10)
    pub fn new(mode: i32, matches: Option<i32>) -> Self {
        Self { mode, server_net_players: Vec::new(), load_net_players: Vec::new(), slot: Slot::new(), new_entity_id: 0, state: MatchState::Stoped,
               server_start_time: -1.0, matches: matches.unwrap_or(cvars::N_MAX_MATCHES), flow: Default::default(), entities: Vec::new(),
               vip: None, bear_vip: cw_wire::serializables::consts::PLAYER_TYPE_SPECTACTOR,
               index_buff_giver: -1, clan_buff_composite: 16 | 32 | 4 | 8 | 2 }
    }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    pub(crate) fn g(&self) -> &ServerGame { self.game.as_ref().expect("Peer.ServerGame") }
    pub(crate) fn gm(&mut self) -> &mut ServerGame { self.game.as_mut().expect("Peer.ServerGame") }

    /// `PlayerCount`: players in a team
    pub fn game_player_count(&self) -> i32 { self.g().server_net_players.iter().filter(|&&k| !self.players[k].is_spectactor()).count() as i32 }
    /// `SpectactorCount`
    pub fn game_spectactor_count(&self) -> i32 { self.g().server_net_players.iter().filter(|&&k| self.players[k].is_spectactor()).count() as i32 }
    /// `AllPlayersCount`
    pub fn game_all_players_count(&self) -> usize { self.g().server_net_players.len() + self.g().load_net_players.len() }
    /// `HumanPlayerCount`: players in a team, bots not counted
    pub fn game_human_player_count(&self) -> i32 { self.g().server_net_players.iter().filter(|&&k| !self.players[k].is_spectactor() && !self.players[k].is_bot).count() as i32 }
    /// `IsFull`
    pub fn game_is_full(&self) -> bool { self.game_player_count() >= self.info.max_players() }

    /// `HaveSlot` and `HaveSlotText` (one walk, the same tests in the same order)
    fn slot_check(&self) -> Option<Str> {
        let max = self.info.max_players();
        let pc = self.game_player_count();
        if pc >= max { return Some(Str::ServerFullPlayers); }
        if self.game_spectactor_count() >= (max - pc).max(0) + max / 3 { return Some(Str::ServerFullSpec); }
        if self.game_all_players_count() >= cvars::ALL_PLAYERS_CAP { return Some(Str::ServerFullSlot); }
        if !self.g().slot.have_slot() { return Some(Str::ServerFullSlot); }
        None
    }
    pub fn game_have_slot(&self) -> bool { self.slot_check().is_none() }
    pub fn game_have_slot_text(&self) -> String { self.s(self.slot_check().unwrap_or(Str::ServerSlotAvaliable)).to_string() }

    /// `NextEntityID`
    pub(crate) fn next_entity_id(&mut self) -> i32 { let g = self.gm(); let id = g.new_entity_id; g.new_entity_id += 1; id }

    /// `IsUserInGame(userID)` (`BaseNetPlayer.UserID`)
    pub fn game_is_user_in_game(&self, user_id: i32) -> bool { self.g().server_net_players.iter().any(|&k| self.players[k].user_id() == user_id) }

    /// `AddPlayer(userID, targetID, guid, hash)`
    pub(crate) fn game_add_player(&mut self, user_id: i32, target_id: NetViewId, guid: &str, hash: &str) {
        let k = self.pool_spawn();
        self.auto_despawn(k, cvars::AUTO_DESPAWN_SECONDS);
        let my_id = self.net.allocate_view_id();
        let group = self.gm().slot.spawn();
        self.initialize_network(k, my_id, target_id, group);
        if target_id.owner_norm() != SERVER_ID {
            if let Some(np) = self.players[k].network_player.as_mut() { np.owner = Some(target_id.owner_norm()); }
        }
        self.players[k].guid = guid.to_string();
        self.create_views(k);
        self.disable_views(k);
        if let Some(u) = self.players[k].user_info.as_mut() { u.user_id = user_id; }
        let pid = self.next_entity_id();
        let p = &mut self.players[k];
        p.player_info.player_id = pid;
        p.player_info.user_id = user_id;
        self.gm().load_net_players.push(k);
        self.players[k].hash = hash.to_string();
        self.load_profile(k, true);
    }

    /// `AddPlayer(ServerNetPlayer)`: loaded, moves to the playing list (`ServerManagerCommunicator` does not exist on this server)
    pub(crate) fn game_add_loaded_player(&mut self, k: PlayerKey) {
        let g = self.gm();
        if let Some(i) = g.load_net_players.iter().position(|&x| x == k) { g.load_net_players.remove(i); }
        g.server_net_players.push(k);
    }

    /// `RemovePlayer(player)`
    pub(crate) fn game_remove_player(&mut self, k: PlayerKey) {
        let group = self.players[k].group;
        let g = self.gm();
        g.slot.despawn(group);
        if let Some(i) = g.load_net_players.iter().position(|&x| x == k) { g.load_net_players.remove(i); }
        if let Some(i) = g.server_net_players.iter().position(|&x| x == k) { g.server_net_players.remove(i); }
    }

    /// `PlayerDisconnected(int player)`: the connection dropped. The second loop's `j < serverNetPlayers.Count` bound is the C#'s.
    pub(crate) fn game_player_disconnected_peer(&mut self, peer: i32) {
        let mut i = 0;
        while i < self.g().server_net_players.len() {
            let k = self.g().server_net_players[i];
            if self.players[k].network_player.and_then(|n| n.owner) == Some(peer) { self.disconnect_player_queued(k); }
            i += 1;
        }
        let mut j = 0;
        while j < self.g().load_net_players.len() && j < self.g().server_net_players.len() {
            let k = self.g().load_net_players[j];
            if self.players[k].network_player.and_then(|n| n.owner) == Some(peer) { self.player_disconnect_no_arg(k); }
            j += 1;
        }
    }

    /// `PlayerDisconnected(ServerNetPlayer, reason)`: `CVars.earlyExitSave` saves first
    pub fn game_player_disconnected(&mut self, k: PlayerKey, reason: &str) {
        let reason = if reason.is_empty() { self.s(Str::UserQuited).to_string() } else { reason.to_string() };
        if self.globals.cvars.early_exit_save {
            self.save_mastering_stats(&[k]);
            self.save_and_disconnect(k, &reason);
        } else {
            self.player_disconnected(k, &reason);
        }
    }

    /// `PlayerConnected()`
    fn game_player_connected(&mut self) {
        for k in self.g().server_net_players.clone() { self.enable_views(k); }
        for k in self.g().load_net_players.clone() { self.disable_views(k); }
    }

    /// `PlayerConnectedOverheaded()`: every view out of scope for every connection, then `PlayerConnected`
    pub(crate) fn game_player_connected_overheaded(&mut self) {
        let views = self.all_views.clone();
        for c in self.net.connections().to_vec() { for &h in &views { self.net.set_scope(h, c, false); } }
        self.game_player_connected();
    }

    /// `EventMessage(nick, info, msg)` -> `ServerNetPlayer.EventMessage` -> `ToClient("GameEventMessageFromServer", ...)`
    pub fn event_message(&mut self, nick: &str, info: i32, msg: &str) {
        let Some(g) = self.game.as_ref() else { return };
        for k in g.server_net_players.clone() {
            self.to_client(k, "GameEventMessageFromServer", vec![Arg::Str(nick.to_string()), Arg::Int(info), Arg::Str(msg.to_string())]);
        }
    }

    /// `Radio(radio, IsBear)`
    pub(crate) fn game_radio_team(&mut self, radio: i32, is_bear: bool) {
        let team = self.g().is_team_game();
        for k in self.g().server_net_players.clone() {
            if !team || self.players[k].is_bear() == is_bear { self.to_client(k, "RadioFromServer", vec![Arg::Int(radio)]); }
        }
    }

    /// `Chat(player, msg, info)`
    pub(crate) fn game_chat(&mut self, k: PlayerKey, msg: &str, info_in: i32) {
        self.ev_chat(k, msg, info_in);
        let now = self.now_f();
        let mut info = info_in;
        let p = &mut self.players[k];
        if info != cvars::CHAT_RADIO_AT_HIT {
            if p.f_talk_time > now { p.i_chat_message_counter += 1; } else { p.f_talk_time = now + self.globals.cvars.g_flood_timer; p.i_chat_message_counter = 0; }
        }
        let p = &self.players[k];
        let (spec, alive, bear, dead_or_spec, id) = (p.is_spectactor(), p.is_alive(), p.is_bear(), p.is_dead_or_spectactor(), p.id());
        let mut text = p.nick();
        if !spec {
            let dead = self.s(Str::Dead);
            text = if info != cvars::CHAT_ENEMY { text + &if alive { String::new() } else { format!("({dead})") } }
                   else { format!("{text}({}{}", self.s(Str::ChToAll), if alive { ")".to_string() } else { format!(",{dead})") }) };
        }
        if spec && info != cvars::CHAT_RADIO { info = cvars::CHAT_SPECTACTOR; }
        let team_game = self.g().is_team_game();
        for r in self.g().server_net_players.clone() {
            let mut flag = false;
            if team_game {
                let rp = &self.players[r];
                // `IsTeam(BaseNetPlayer)`: `Main.IsTeamGame && IsBear == player.IsBear`
                let same = rp.is_bear() == bear;
                if (dead_or_spec && rp.is_alive()) || (!same && (info == cvars::CHAT_TEAMMATE || info == cvars::CHAT_RADIO_AT_HIT))
                    || (!same && info == cvars::CHAT_RADIO) || (rp.is_spectactor() && info == cvars::CHAT_TEAMMATE) { continue; }
                if same && info == cvars::CHAT_ENEMY { flag = true; }
            }
            let i = if flag { cvars::CHAT_TEAMMATE } else { info };
            self.to_client(r, "ChatFromServer", vec![Arg::Int(id), Arg::Str(text.clone()), Arg::Int(i), Arg::Str(msg.to_string())]);
        }
    }

    /// `Main.GameModeInfo.<key>` (Main.cs:187: `Globals.I.maps[HostInfo.MapIndex].GameModes[GameMode]`), an int field
    pub(crate) fn mode_info_int(&self, key: &str) -> i32 {
        let mi = self.info.map_index;
        self.globals.maps.get(mi as usize).and_then(|m| m.mode_info(self.info.game_mode)).and_then(|v| v.get(key)).and_then(|v| v.as_i64()).unwrap_or(0) as i32
    }

    /// `OnLateUpdate`: entities (Phase 9), each player's `CallLateUpdate` and buffs, the host counts, then the kick checks
    pub(crate) fn game_on_late_update(&mut self) {
        if self.game.is_none() { return; }
        // serverEntities[i].CallLateUpdate()
        if !self.entities_late_update() { return; }
        let humans = self.game_human_player_count();
        let tasks_enabled = humans >= self.mode_info_int("playersRequiredForTasks");
        let is_rated = humans >= self.mode_info_int("playersRequiredForExp");
        let (mut num, mut num2) = (0, 0);
        { let f = &mut self.game.as_mut().unwrap().flow; f.i_bear_count = 0; f.i_usec_count = 0; }
        let mut j = 0;
        while j < self.g().server_net_players.len() {
            let k = self.g().server_net_players[j];
            self.player_call_late_update(k);
            if j >= self.g().server_net_players.len() { break; }
            // `serverNetPlayers[j]` is read again: a disconnect inside CallLateUpdate shifts the list
            let k = self.g().server_net_players[j];
            if !self.players[k].is_spectactor() {
                let bear = self.players[k].is_bear();
                let f = &mut self.game.as_mut().unwrap().flow;
                if bear { f.i_bear_count += 1; } else { f.i_usec_count += 1; }
            }
            // the clan buff giver (`bearClanBuff` / `usecClanBuff` stay 0: `AddClanBuff` has no caller)
            if !self.players[k].is_spectactor() && self.players[k].is_alive() {
                let n = self.g().server_net_players.len() as i32;
                let g = self.gm();
                if g.index_buff_giver >= n { g.index_buff_giver = -1; }
                if g.index_buff_giver == -1 { g.index_buff_giver = j as i32; }
                let giver = self.g().server_net_players[self.g().index_buff_giver as usize];
                if !self.info.hardcore && !crate::ammo::SERVER_LEAGUE_ENABLED { self.clan_buff_logic(k, giver); }
            }
            let p = &mut self.players[k];
            if tasks_enabled { if p.player_info.buffs & cvars::BUFF_TASKS_DISABLED != 0 { p.player_info.buffs -= cvars::BUFF_TASKS_DISABLED; } }
            else { p.player_info.buffs |= cvars::BUFF_TASKS_DISABLED; }
            if is_rated { if p.player_info.buffs & cvars::BUFF_EXP_DISABLED != 0 { p.player_info.buffs -= cvars::BUFF_EXP_DISABLED; } }
            else { p.player_info.buffs |= cvars::BUFF_EXP_DISABLED; }
            self.can_farm_tasks = tasks_enabled;
            self.can_farm_exp = is_rated;
            if p.is_spectactor() { num2 += 1; } else { num += 1; }
            j += 1;
        }
        { let n = self.g().server_net_players.len() as i32; let g = self.gm(); g.index_buff_giver += 1; if g.index_buff_giver > n - 1 { g.index_buff_giver = 0; } }
        self.info.player_count = num;
        self.info.spectator_count = num2;
        self.info.load_player_count = self.g().load_net_players.len() as i32;
        let mut i = 0;
        while i < self.g().server_net_players.len() {
            let k = self.g().server_net_players[i];
            i += 1;
            let p = &self.players[k];
            if p.should_disconnect() || p.is_bot { continue; } // bots: `buffs |= bearClanBuff` (0) only
            let perm = p.user_info.as_ref().map(|u| u.permission).unwrap_or_default();
            if p.kick_by_idle && perm < EPermission::Moder { let r = self.s(Str::IdleKick).to_string(); self.disconnect_player(k, &r, ""); break; }
            if p.kick_by_ping && perm < EPermission::Moder {
                let r = format!("{}{}{}", self.s(Str::PingKickBody1), self.globals.bad_ping, self.s(Str::PingKickBody2));
                self.disconnect_player(k, &r, "");
                break;
            }
            if self.players[k].stats.as_ref().map(|s| s.team_kills).unwrap_or(0) >= 5 && self.info.hardcore {
                let uid = self.players[k].user_id();
                self.temporary_ban(uid, 7200.0);
                let r = self.s(Str::TeamKillKick).to_string();
                self.disconnect_player(k, &r, "");
                break;
            }
            let p = &self.players[k];
            let owner = p.network_player.and_then(|n| n.owner);
            let connected = match owner { None => p.network_player.is_some(), Some(o) => self.net.connections().contains(&o) };
            if !connected { let r = self.s(Str::ErrorNetworkProtocol).to_string(); self.game_player_disconnected(k, &r); break; }
            if self.players[k].i_chat_message_counter > self.globals.cvars.g_flood_counter { let r = self.s(Str::FloodKick).to_string(); self.game_player_disconnected(k, &r); break; }
        }
    }
}
