//! `Peer` (Peer.cs), the server half: server start, connections, the join RPCs (`OpenConnection[Secure]`, `AddBot`,
//! `GetHostDataFromClient`), the connection checks, temporary bans and the master-server registration (`RegisterServer`,
//! now `POST /v1/servers` with `hostInfo`, PLAN.md phase 4). League (`ServerLeagueSystem`) is not enabled on this server.
use crate::cvars;
use crate::lang::Str;
use crate::world::{BackendApi, NetPeerType, ServerGame, World};
use cw_net::{NetMessageInfo, Transport};
use cw_wire::{Arg, NetViewId, SERVER_ID};

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `Peer.OnServerInitialized`
    pub(crate) fn peer_on_server_initialized(&mut self) {
        self.print("[cw] InitServerFinished");
        self.peer.peer_type = Some(NetPeerType::Server);
        self.game = Some(ServerGame::new(self.info.game_mode, self.switches.matches));
        self.game_main_initialize();
        // dedicated: `_allGamesLoaded = true` and no local join
        self.peer.all_games_loaded = true;
    }

    /// `Peer.OnPlayerConnected(player)`
    pub(crate) fn peer_on_player_connected(&mut self, player: i32) {
        let n = self.net.connections().iter().filter(|&&c| c == player).count();
        if n > 1 { self.net.close_connection(player); return; }
        self.disable_all_groups(player);
        if self.game.is_some() { self.game_player_connected_overheaded(); }
    }

    /// `Peer.OnPlayerDisconnected(player)`
    pub(crate) fn peer_on_player_disconnected(&mut self, player: i32) {
        if let Some(i) = self.peer.filter_double_connection.iter().position(|&p| p == player) { self.peer.filter_double_connection.remove(i); }
        else { self.print("[cw] exception: Warning at OnPlayerDisconnected"); }
        if self.game.is_some() { self.game_player_disconnected_peer(player); }
    }

    /// `Peer.OnUpdate` (server part): register every `RepeatRegisterEverySeconds`
    pub(crate) fn peer_on_update(&mut self) {
        if self.peer.register_timer < self.time.time && self.peer.peer_type == Some(NetPeerType::Server) {
            self.peer.register_timer = self.time.time + cvars::REGISTER_EVERY_SECONDS;
            self.register_server();
        }
    }

    /// `Peer.RegisterServer`: `HttpMasterServer.RegisterHost(realm, ip, port, Info.ToJSON())` became `POST /v1/servers`
    /// (the first one registers, the next ones are the heartbeat with the current counts). The server's account permission is
    /// not a thing any more: `Ranked` is what the server key says (an official key ranks).
    fn register_server(&mut self) {
        if self.peer.peer_type != Some(NetPeerType::Server) { return; }
        if !self.backend.is_official() { self.info.ranked = false; }
        if self.peer.is_hidden || self.peer.is_closing { return; }
        self.info.ip = if !self.info.external_ip.is_empty() { self.info.external_ip.clone() } else { self.net.address(self.net.player()) };
        let json = self.info.to_json();
        let port = self.info.port as u16;
        if self.peer.registered_once { self.backend.heartbeat(cvars::PROTOCOL, port, &json); }
        else { self.backend.register(cvars::PROTOCOL, port, &json); self.peer.registered_once = true; }
    }

    /// `Peer.IsClosing = true`: unlist (`HttpMasterServer.UnregisterHost`)
    pub fn set_closing(&mut self) {
        let port = self.info.port as u16;
        self.backend.unlist(port);
        self.peer.is_closing = true;
    }

    /// `[RPC] Peer.GetHostDataFromClient`
    pub(crate) fn rpc_get_host_data_from_client(&mut self, nmi: NetMessageInfo) {
        let json = self.info.to_json();
        let np = crate::player::NetPlayer { owner: Some(nmi.sender()) };
        self.e_network_rpc("GetHostDataFromServer", Some(np), vec![Arg::Str(json)]);
    }

    /// `[RPC] Peer.AddBot` (a `--bot` client; refused unless `userID == IDUtil.BotID`)
    pub(crate) fn rpc_add_bot(&mut self, version: &str, password: &str, user_id: i32, target_id: NetViewId, msg: NetMessageInfo) {
        if user_id != cvars::BOT_ID { return; }
        let mut text = None;
        if self.info.password && password != self.password { text = Some(self.s(Str::WrongPassword).to_string()); }
        else if self.game_is_user_in_game(user_id) && user_id != cvars::ADMIN_ID && user_id != cvars::GUEST_ID && user_id != cvars::BOT_ID { text = Some(self.s(Str::YouAreAlreadyAtServer).to_string()); }
        else if self.peer.is_closing { text = Some(self.s(Str::ServerRestarted).to_string()); }
        else if version != self.globals.version { text = Some(self.s(Str::ClientNotMatchTheServerVersion).to_string()); }
        else if !self.game_have_slot() && user_id != cvars::ADMIN_ID { text = Some(self.game_have_slot_text()); }
        if let Some(t) = text { self.send_reason(msg, &t); return; }
        self.game_add_player(user_id, target_id, &msg.sender().to_string(), "");
    }

    /// `[RPC] Peer.OpenConnection` / `OpenConnectionSecure` -> `CheckConnectionAndSendReason` (no league: it runs to the end
    /// synchronously inside `Routine.Start`)
    pub(crate) fn rpc_open_connection(&mut self, privilege: i32, version: &str, password: &str, user_id: i32, target_id: NetViewId, msg: NetMessageInfo, hash: &str) {
        let sender = msg.sender();
        if self.peer.filter_double_connection.contains(&sender) { return; }
        self.peer.filter_double_connection.push(sender);
        let mut reason: Option<String> = None;
        if self.is_temporary_banned(user_id) { reason = Some(self.s(Str::TeamKillKick).to_string()); }
        if self.info.password && password != self.password && privilege < 1 { reason = Some(self.s(Str::WrongPassword).to_string()); }
        else if self.game_is_user_in_game(user_id) && user_id != cvars::ADMIN_ID && user_id != cvars::GUEST_ID && user_id != cvars::BOT_ID { reason = Some(self.s(Str::YouAreAlreadyAtServer).to_string()); }
        else if self.peer.is_closing { reason = Some(self.s(Str::ServerRestarted).to_string()); }
        else if version != self.globals.version { reason = Some(self.s(Str::ClientNotMatchTheServerVersion).to_string()); }
        // `BotManager.MakeRoomForHuman()` frees a bot's slot for a human before giving up
        else if !self.game_have_slot() && user_id != cvars::ADMIN_ID && privilege < 1 && !(user_id != cvars::BOT_ID && self.bot_make_room_for_human() && self.game_have_slot()) {
            reason = Some(self.game_have_slot_text());
        }
        match reason {
            None => { if self.can_add_player(&sender.to_string()) { self.game_add_player(user_id, target_id, &sender.to_string(), hash); } }
            Some(r) => self.send_reason(msg, &r),
        }
    }

    /// `Peer.SendReason(msg, reason)`
    fn send_reason(&mut self, msg: NetMessageInfo, reason: &str) {
        let sender = msg.sender();
        if sender != SERVER_ID {
            let np = crate::player::NetPlayer { owner: Some(sender) };
            self.e_network_rpc("OpenConnectionFailed", Some(np), vec![Arg::Str(reason.to_string())]);
            self.start_close_connection_routine(Some(sender), cvars::CLOSE_CONNECTION_DELAY);
        } else {
            self.print(format!("[cw] OpenConnectionFailed (local): {reason}"));
        }
    }

    /// `Peer.CanAddPlayer(guid)`
    fn can_add_player(&self, guid: &str) -> bool {
        let g = self.game.as_ref().unwrap();
        g.load_net_players.iter().chain(g.server_net_players.iter()).all(|&k| self.players[k].guid != guid)
    }

    /// `Peer.TemporaryBan(id, time)`
    pub fn temporary_ban(&mut self, id: i32, time: f32) { let t = self.time.time + time; self.peer.temporary_banned.entry(id).or_insert(t); }
    fn is_temporary_banned(&self, id: i32) -> bool { self.peer.temporary_banned.get(&id).map(|&t| t > self.time.time).unwrap_or(false) }
}
