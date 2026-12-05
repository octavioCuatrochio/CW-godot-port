//! The player's load, spawn and quit paths: `ServerNetPlayer` / `BaseRpcNetPlayer` / `BaseNetPlayer` (Game/Assembly-CSharp), the
//! views (`eNetworkView` over `NetView`), the `server_user` pool (`Pool` / `PoolItem`), and the RPC handlers of `rpc_table`.
//!
//! The backend calls follow PLAN.md phase 4: `ActionLoad`'s `idload&hash=` became `POST /v1/players/verify` then
//! `GET /v1/profiles/<id>` (the same text `idload` returned, fed to `OnJsonLoaded` unchanged), and the customization load became
//! `GET /v1/profiles/<id>/mastering` (fed to `OnCustomizationLoaded`).
use crate::cvars;
use crate::lang::Str;
use crate::player::{Action, LoadingState, NetPlayer, PlayerKey, ServerNetPlayer};
use crate::routines::{InvokeMethod, Owner, WebKind};
use crate::rpc_table::{Handler, Val};
use crate::world::{BackendApi, SpawnRequest, ViewOwner, World};
use cw_backend::Answer;
use cw_net::{NetMessageInfo, NetSync, Transport, ViewHandle, ViewSpec};
use cw_wire::serializables::consts::BUFFS_NONE;
use cw_wire::{Arg, NetViewId};
use crate::jsonfx::Jv;
use crate::userinfo::{ConvCtx, MAIN_SOCIAL_ID};

impl<T: Transport, B: BackendApi> World<T, B> {
    // ================================================================== pool
    /// `PoolManager["server_user"].Spawn()` (`Pool.Spawn` / `Next` / `Expand`): the first inactive item while more than one is
    /// free, else the pool grows by 2 and `Next` runs again. `OnPoolSpawn` runs before `itemActive = true`.
    pub(crate) fn pool_spawn(&mut self) -> PlayerKey {
        let balance = |w: &Self| w.players.iter().filter(|p| !p.active).count();
        if balance(self) <= 1 {
            if balance(self) >= 1 { /* "Pool server_user growing" is logged only with n_httpDebug */ } else { self.print("[cw] Pool server_user can't grow. (Balance is 0)"); }
            for _ in 0..2 { self.players.push(ServerNetPlayer::new_inactive()); }
        }
        let k = self.players.iter().position(|p| !p.active).expect("a free pool item after Expand");
        let t = self.time.time;
        self.players[k].on_pool_spawn(t);
        // OnPoolSpawn: `UserInfo = new UserInfo(forceInit: true)`, `Stats = new Stats(forceInit: true)`
        self.players[k].user_info = Some(crate::userinfo::UserInfo::force_init(&self.globals));
        self.players[k].stats = Some(self.new_stats());
        k
    }

    /// `Pool.Despawn(item)`: `PoolItem.OnPoolDespawn` (the player's `OnPoolDespawn` chain, `CancelInvoke(this)`, `StopAll(this)`),
    /// then `itemActive = false` and the object is deactivated (its own routines stop with it: `OnDisable`)
    pub(crate) fn pool_despawn(&mut self, k: PlayerKey) {
        if k >= self.players.len() { return; }
        self.ev_leave(k);
        // ServerNetPlayer.OnPoolDespawn -> BaseRpcNetPlayer.OnPoolDespawn (DestroyViews) -> BaseNetPlayer.OnPoolDespawn (DespawnPlayerObject)
        self.destroy_views(k);
        // BaseNetPlayer.OnPoolDespawn: ReportSystem.ClearReportList(UserID) (playerInfo is cleared later in the chain)
        let uid = self.players[k].user_id();
        self.clear_report_list(uid);
        self.despawn_player_object(k);
        self.players[k].on_pool_despawn_resets();
        self.cancel_invokes(Owner::PoolItem(k), None);
        self.stop_all(Owner::PoolItem(k));
        self.stop_all(Owner::Player(k));
    }

    /// `PoolItem.AutoDespawn(time)`
    pub(crate) fn auto_despawn(&mut self, k: PlayerKey, time: f32) {
        self.cancel_invokes(Owner::PoolItem(k), Some(InvokeMethod::PoolDespawn(k)));
        self.invoke(Owner::PoolItem(k), InvokeMethod::PoolDespawn(k), time);
    }

    // ================================================================== eNetwork / eNetworkView
    /// `eNetwork.RPC(name, player, args)` on the Peer's view. A virtual player is a local call (a listen server's host; a
    /// dedicated server never has one).
    pub(crate) fn e_network_rpc(&mut self, name: &str, player: Option<NetPlayer>, args: Vec<Arg>) {
        let Some(np) = player else { self.print(format!("[cw] exception: eNetwork.RPC({name}): player is null")); return };
        let Some(owner) = np.owner else { self.print(format!("[cw] eNetwork.RPC({name}): virtual player, no local receiver on a dedicated server")); return };
        let Some(pv) = self.peer_view else { return };
        if self.net.connections().contains(&owner) { self.net.rpc(pv, name, owner, args); }
        self.flush_net_log();
    }

    /// `eNetwork.CloseConnection(player, title, reason)`: only a server; a remote player in `Connections` is closed with notification
    pub(crate) fn e_network_close_connection(&mut self, owner: Option<i32>) {
        if self.peer.peer_type != Some(crate::world::NetPeerType::Server) { return; }
        let Some(o) = owner else { self.print("[cw] eNetwork.CloseConnection: virtual player (listen-server host), ignored on a dedicated server"); return };
        if self.net.connections().contains(&o) { self.net.close_connection(o); }
    }

    /// `eNetwork.DisableAllGroups(player)`: group 0 receive + send enabled
    pub(crate) fn disable_all_groups(&mut self, player: i32) {
        self.set_receiving_enabled(player, 0, true);
        self.set_sending_enabled(player, 0, true);
    }
    pub(crate) fn set_receiving_enabled(&mut self, player: i32, group: i32, enabled: bool) {
        if self.net.connections().contains(&player) { self.net.set_receiving_enabled(player, group, enabled); }
    }
    pub(crate) fn set_sending_enabled(&mut self, player: i32, group: i32, enabled: bool) {
        if self.net.connections().contains(&player) { self.net.set_sending_enabled(player, group, enabled); }
    }

    /// `eNetworkView.Disable()`: out of scope for every connection
    fn view_disable(&mut self, h: ViewHandle) {
        for c in self.net.connections().to_vec() { self.net.set_scope(h, c, false); }
    }
    /// `eNetworkView.Enable(reciever)`: in scope for the view's owner and for `reciever`, if connected
    fn view_enable(&mut self, h: ViewHandle, owner: i32, reciever: i32) {
        for c in self.net.connections().to_vec() {
            if c == owner { self.net.set_scope(h, owner, true); }
            if c == reciever { self.net.set_scope(h, reciever, true); }
        }
    }

    /// `BaseRpcNetPlayer.ToClient`: only once the client finished loading
    pub fn to_client(&mut self, k: PlayerKey, name: &str, args: Vec<Arg>) {
        if self.players.get(k).map(|p| p.remote_client_loaded).unwrap_or(false) { self.to_client_preload(k, name, args); }
    }
    /// `BaseRpcNetPlayer.ToClientPreload`: `targetView.RPC(name, targetID, args)` (`eNetworkView.RPC`: to `targetID.Owner` if connected)
    pub fn to_client_preload(&mut self, k: PlayerKey, name: &str, args: Vec<Arg>) {
        let Some(p) = self.players.get(k) else { return };
        let (tv, tid) = (p.target_view, p.target_id);
        let Some(tv) = tv else { self.print(format!("[cw] exception: ToClient({name}): targetView is null")); return };
        let o = tid.owner_norm();
        if self.net.connections().contains(&o) { self.net.rpc(tv, name, o, args); }
        self.flush_net_log();
    }

    // ================================================================== BaseRpcNetPlayer views
    /// `BaseRpcNetPlayer.InitializeNetwork(UC, myID, targetID, group)` (the command collector is Phase 8's)
    pub(crate) fn initialize_network(&mut self, k: PlayerKey, my_id: NetViewId, target_id: NetViewId, group: i32) {
        let p = &mut self.players[k];
        p.network_player = Some(NetPlayer::default());
        // `InitializeNetwork(new ServerCmdCollector(), ...)`
        p.uc = Default::default();
        p.my_id = my_id;
        p.target_id = target_id;
        p.group = group;
    }

    /// `BaseRpcNetPlayer.CreateViews`: `myView` (ours, observed, unreliable) and `targetView` (the client's id). A virtual owner has
    /// no `NetView` (the loopback views of a bot carry no network state).
    pub(crate) fn create_views(&mut self, k: PlayerKey) {
        let p = &self.players[k];
        if p.network_player.map(|n| n.is_virtual()).unwrap_or(true) { return; }
        let (my_id, target_id, group) = (p.my_id, p.target_id, p.group);
        let mk = |id| ViewSpec { view_id: id, group, observed: true, state_sync: NetSync::Unreliable };
        let my = self.net.add_view(mk(my_id));
        let target = self.net.add_view(mk(target_id));
        for (h, o) in [(my, ViewOwner::PlayerMy(k)), (target, ViewOwner::PlayerTarget(k))] { self.all_views.push(h); self.view_owner.insert(h, o); }
        let p = &mut self.players[k];
        p.my_view = Some(my);
        p.target_view = Some(target);
    }

    /// `BaseRpcNetPlayer.DestroyViews`: ids cleared, the components destroyed at the end of the frame (`Object.DestroyObject`)
    pub(crate) fn destroy_views(&mut self, k: PlayerKey) {
        let p = &mut self.players[k];
        if let Some(h) = p.my_view.take() { p.my_id = NetViewId::default(); self.pending_destroy.push(h); }
        let p = &mut self.players[k];
        if let Some(h) = p.target_view.take() { p.target_id = NetViewId::default(); self.pending_destroy.push(h); }
    }

    /// `BaseRpcNetPlayer.DisableViews`
    pub(crate) fn disable_views(&mut self, k: PlayerKey) {
        let p = &self.players[k];
        let (my, target, np, tid, group) = (p.my_view, p.target_view, p.network_player, p.target_id, p.group);
        if let Some(h) = my { self.view_disable(h); }
        if let Some(h) = target { self.view_disable(h); }
        if let Some(NetPlayer { owner: Some(o) }) = np {
            let to = tid.owner_norm();
            if let Some(h) = target { self.view_enable(h, o, to); }
            self.disable_all_groups(to);
            self.set_receiving_enabled(to, group, true);
        }
    }

    /// `BaseRpcNetPlayer.EnableViews` (no null checks in the C#: a missing view is a `NullReferenceException`)
    pub(crate) fn enable_views(&mut self, k: PlayerKey) {
        let p = &self.players[k];
        let (my, target, np, tid, group) = (p.my_view, p.target_view, p.network_player, p.target_id, p.group);
        let (Some(my), Some(target), Some(np)) = (my, target, np) else { self.print("[cw] exception: EnableViews: NullReferenceException"); return };
        self.view_disable(my);
        self.view_disable(target);
        if let Some(o) = np.owner {
            let to = tid.owner_norm();
            self.view_enable(my, o, to);
            self.view_enable(target, o, to);
            self.disable_all_groups(to);
            self.set_receiving_enabled(to, group, true);
            self.set_sending_enabled(to, group, true);
        }
    }

    // ================================================================== object, kill
    /// `ServerNetPlayer.DespawnPlayerObject` -> `BaseNetPlayer.DespawnPlayerObject`
    pub(crate) fn despawn_player_object(&mut self, k: PlayerKey) {
        let p = &mut self.players[k];
        p.free_to_actions = true;
        p.idle_timer.stop();
        p.spectator_timer.stop();
        p.assist_data.clear();
        p.total_taken_damage = 0.0;
        p.last_exp_mult = crate::enums::skills::none;
        // hitBody and the DamageX resets: `despawn_player_object_native`
        p.exp_mult = 1; p.weapon_exp_mult = 1; p.boots = 1.0; p.frog = 1.0; p.explosive_damage_mult = 1.0; p.grenade_damage_mult = 1.0;
        p.grenade_explosion_radius_mult = 1.0; p.plant_mult = 1.0; p.difuse_mult = 1.0; p.wtask_mult = 1.0; p.achievements_mult = 1.0;
        if p.player_object {
            p.player_object = false;
            self.despawn_player_object_native(k);
        }
    }

    /// `ServerNetPlayer.KillPlayer` -> `BaseNetPlayer.KillPlayer`, then `SetRespawnTime`, `DespawnVIP`, `vip = false`,
    /// `addHealthOnceByLife = false`
    pub(crate) fn kill_player(&mut self, k: PlayerKey) {
        self.kill_player_base(k);
        self.despawn_vip(k);
        let p = &mut self.players[k];
        p.vip = false;
        p.add_health_once_by_life = false;
    }

    /// `BaseNetPlayer.KillPlayer` + `SetRespawnTime`
    fn kill_player_base(&mut self, k: PlayerKey) {
        let utc = self.utc;
        let te = self.game.as_ref().map(|g| g.mode == crate::globals::MODE_TEAM_ELIMINATION).unwrap_or(false);
        if self.players[k].is_alive() {
            if let Some(s) = self.slot_of(k) { self.players[k].equiped = self.player_pool.items[s].ammo.state.equiped; }
        }
        let p = &mut self.players[k];
        p.player_info.dead = true;
        p.player_info.health = 0.0;
        p.player_info.buffs = BUFFS_NONE;
        p.player_info.armor = 0.0;
        // SetRespawnTime
        if p.set_respawn_time_first_time { p.set_respawn_time_first_time = false; return; }
        let fast = p.user_info.as_ref().map(|u| u.skill_unlocked(cvars::SKILL_CAR_RESPAWN)).unwrap_or(false);
        let mut num = if te { cvars::RESPAWN_TE } else { cvars::RESPAWN_OTHER };
        if fast { num /= 2.0; }
        p.respawn_time = utc + num as i32;
    }

    // ================================================================== actions (CallLateUpdate's queue)
    /// `ServerNetPlayer.CallLateUpdate` (the part before `base.CallLateUpdate()` and the alive-only buff logic, which are Phase 8/9):
    /// the action queue, then the keepalive / anti-cheat timer.
    pub(crate) fn player_call_late_update(&mut self, k: PlayerKey) {
        let p = &mut self.players[k];
        if p.free_to_actions && !p.actions.is_empty() {
            p.free_to_actions = false;
            let a = p.actions.pop_front().unwrap();
            match a { Action::Save => self.action_save(k), Action::Load => self.action_load(k), Action::Disconnect => self.action_disconnect(k) }
        }
        // base.CallLateUpdate() (controller, AnimationsThird), hitBody.Add, the buff upkeep (regen / bleeding: Phase 9)
        self.player_object_late_update(k);
        let dt = self.time.delta_time();
        let p = &mut self.players[k];
        p.player_info.temporary_buff = 0;
        p.keepalive_timer -= dt;
        if p.keepalive_timer < 0.0 && p.ac_emu == 0 && !p.disconnecting && !p.is_bot && self.anti_cheat_server {
            let nick = p.user_info.as_ref().map(|u| u.nick.clone()).unwrap_or_default();
            self.print(format!("[ac] dropping {nick}: anti-cheat counter is 0"));
            self.players[k].keepalive_disconnected = true;
            let r = self.s(Str::ServerDisconnetKeepAliveError).to_string();
            self.player_disconnected(k, &r);
        }
    }

    /// `ServerNetPlayer.ActionLoad`: `idload&hash=` became verify -> profile (PLAN.md phase 4). Every load verifies the hash, so a
    /// join without one (`OpenConnection`) is refused like a wrong hash.
    pub(crate) fn action_load(&mut self, k: PlayerKey) {
        let port = self.info.port as u16;
        let p = &mut self.players[k];
        p.free_to_actions = false;
        p.can_spawn = false;
        p.player_info.buffs |= cvars::BUFF_DB_LOAD;
        let id = p.user_info.as_ref().map(|u| u.user_id).unwrap_or(0);
        let hash = p.hash.clone();
        let ticket = self.backend.verify_player(id as i64, &hash, port);
        self.start_web_routine(k, id, WebKind::Verify, ticket);
    }

    /// `ServerNetPlayer.ActionSave`: a due save (`ProfileLoaded && _saveProfileTimer < time`) builds `ProfileToJson()` and sends it
    /// (`?action=idsave&user_id=<id>&platform=standalone` -> `POST /v1/profiles/<id>/save`). A community server never saves
    /// (PLAN.md 2.1): it takes the not-due branch, and so keeps the profile's totals as they were loaded.
    pub(crate) fn action_save(&mut self, k: PlayerKey) {
        self.players[k].free_to_actions = false;
        let due = self.players[k].profile_loaded && self.players[k].save_profile_timer < self.time.time;
        if due && self.backend.is_official() {
            self.players[k].save_profile_timer = self.time.time + cvars::SAVE_PROFILE_TIMEOUT;
            let text = match self.profile_to_json(k) { Ok(t) => t, Err(e) => { self.print(format!("[cw] exception: ActionSave: {e}")); return; } };
            let id = self.user_id_of(k);
            if let Some(ticket) = self.backend.save_profile(id as i64, &text) { self.start_web_routine(k, id, WebKind::Save, ticket); }
            return;
        }
        self.players[k].free_to_actions = true;
        self.to_client(k, "UpdateInfo", vec![]);
        if self.players[k].should_disconnect() {
            let r = self.s(Str::UserQuited).to_string();
            self.player_disconnected(k, &r);
        }
    }

    /// `ServerNetPlayer.ProfileToJson()`: the match's counters into the profile, then `UserInfo.ToJSON(WPAK: true)`
    pub(crate) fn profile_to_json(&mut self, k: PlayerKey) -> Result<String, String> {
        let hcm = self.info.hardcore;
        let income = self.mode_info_float("incomeCoef", 0.0);
        let night = self.game.as_ref().map(|g| g.flow.is_night).unwrap_or(false);
        let car_night = self.ui_skill(k, crate::enums::skills::car_night);
        let (legendary, nw) = (self.globals.legendary_kill, self.globals.weapons.len());
        let utc = self.server_utc();
        let p = &mut self.players[k];
        let st = p.stats.as_mut().ok_or("NullReferenceException: Stats")?;
        let u = p.user_info.as_mut().ok_or("NullReferenceException: UserInfo")?;
        crate::userinfo::stats_add_delta(&mut u.user_stats, st, legendary, nw);
        let level = u.current_level(&self.globals);
        if st.obtained_xp < 0.0 { st.obtained_xp = 0.0; }
        if hcm {
            u.hc_current_xp += st.obtained_xp;
            u.current_xp += st.obtained_xp;
            u.hc_kill_count += st.kills; u.hc_death_count += st.deaths; u.hc_win_count += st.wins; u.hc_loss_count += st.loses;
        } else {
            u.current_xp += st.obtained_xp;
            u.kill_count += st.kills; u.death_count += st.deaths; u.win_count += st.wins; u.loss_count += st.loses;
        }
        u.user_stats.kill_delta = st.kills;
        if u.current_level(&self.globals) > level { u.sp += st.obtained_sp; }
        u.is_winner = st.is_winner == 1;
        let num = st.obtained_xp;
        let mut num2 = ((st.obtained_xp * income).ceil() as i32 + st.achiv_cr).max(0);
        if night && car_night { num2 += ((st.obtained_xp * income * 0.3).ceil() as i32).max(0); }
        u.delta_cr = num2 as f32;
        u.delta_exp = num;
        u.cr += num2;
        let ctx = ConvCtx { g: &self.globals, server_utc: utc, main_social_id: MAIN_SOCIAL_ID, clans_default_message: &self.globals.clans_default_message };
        let r = u.to_json(&ctx);
        u.user_stats.kill_delta = 0;
        r
    }

    /// `ServerNetPlayer.OnProfileSaved(result, url)` (the answer's `result` is not read)
    fn on_profile_saved(&mut self, k: PlayerKey) {
        self.players[k].player_info.buffs -= 512;
        self.to_client(k, "UpdateInfo", vec![]);
        if self.players[k].should_disconnect() {
            let r = self.s(Str::UserQuited).to_string();
            self.player_disconnected(k, &r);
        } else {
            self.players[k].can_spawn = true;
        }
        if self.players[k].disconnect_after_save {
            let r = self.s(Str::UserQuited).to_string();
            self.player_disconnected(k, &r);
            return;
        }
        let st = self.new_stats();
        self.players[k].stats = Some(st);
        self.players[k].free_to_actions = true;
    }

    /// `ServerNetPlayer.ActionDisconnect`
    pub(crate) fn action_disconnect(&mut self, k: PlayerKey) {
        self.players[k].free_to_actions = false;
        let r = self.s(Str::UserQuited).to_string();
        self.disconnect_player(k, &r, "");
    }

    /// `ServerNetPlayer.LoadProfile(FirstTime)`
    pub(crate) fn load_profile(&mut self, k: PlayerKey, first_time: bool) {
        if first_time { self.players[k].actions.clear(); self.action_load(k); } else { self.players[k].actions.push_back(Action::Load); }
    }
    /// `ServerNetPlayer.SaveProfile` (league disabled)
    pub(crate) fn save_profile(&mut self, k: PlayerKey) {
        if self.players[k].user_info.as_ref().map(|u| u.profile_loaded).unwrap_or(false) { self.players[k].actions.push_back(Action::Save); }
    }
    /// `ServerNetPlayer.DisconnectPlayer()` (no arguments): save if loaded, then disconnect, both queued
    pub(crate) fn disconnect_player_queued(&mut self, k: PlayerKey) {
        if self.players[k].user_info.as_ref().map(|u| u.profile_loaded).unwrap_or(false) { self.players[k].actions.push_back(Action::Save); }
        self.players[k].actions.push_back(Action::Disconnect);
    }

    // ================================================================== web callbacks
    fn user_id_of(&self, k: PlayerKey) -> i32 { self.players.get(k).and_then(|p| p.user_info.as_ref()).map(|u| u.user_id).unwrap_or(0) }

    /// the `failed` callback of a request
    pub(crate) fn web_failed(&mut self, k: PlayerKey, load_sent_id: i32, kind: WebKind, a: &Answer) {
        let url = format!("{:?} {} {}", a.kind, a.status, a.error.clone().unwrap_or_default());
        match kind {
            WebKind::Verify | WebKind::Profile => {
                if self.user_id_of(k) != load_sent_id { return; }
                if kind == WebKind::Verify && a.status == 404 {
                    // a refused identity: what `idload` answered with a non-zero `result` (OnJsonLoaded's bad-result branch).
                    // Unlike that branch the profile is not read on: nothing unverified is loaded.
                    self.print("[cw] ServerNetPlayer.OnJsonLoaded: player verification refused (wrong hash)");
                    let who = self.ev_who(k);
                    self.print(format!("[event] verification refused by the master server: {who} (not who it claims, or an old login)"));
                    self.print("[cw] exception: DataServer Error Bad Result");
                    let r = self.s(Str::ServerDisconnect).to_string();
                    self.player_disconnected(k, &r);
                    return;
                }
                self.on_failed_request(k, &url);
            }
            WebKind::Mastering => self.print(format!("[cw] exception: {url}")),
            WebKind::Save => self.on_failed_request(k, &url),
        }
    }

    /// the `finished` callback of a request
    pub(crate) fn web_finished(&mut self, k: PlayerKey, load_sent_id: i32, kind: WebKind, body: &str) {
        match kind {
            WebKind::Verify => {
                if self.user_id_of(k) != load_sent_id { return; }
                let port = self.info.port as u16;
                let ticket = self.backend.load_profile(load_sent_id as i64, port);
                self.start_web_routine(k, load_sent_id, WebKind::Profile, ticket);
            }
            WebKind::Profile => { if self.user_id_of(k) == load_sent_id { self.on_json_loaded(k, body); } }
            WebKind::Mastering => self.on_customization_loaded(k, body),
            WebKind::Save => self.on_profile_saved(k),
        }
    }

    /// `ServerNetPlayer.OnFailedRequest`
    fn on_failed_request(&mut self, k: PlayerKey, url: &str) {
        self.players[k].free_to_actions = true;
        self.print(format!("[cw] {url}"));
        if !self.players[k].profile_loaded || self.globals.cvars.kick_at_db_fail { self.disconnect_player_queued(k); }
    }

    /// `ServerNetPlayer.OnJsonLoaded` (the C# falls through after its bad-result branches; so does this)
    fn on_json_loaded(&mut self, k: PlayerKey, json: &str) {
        let dict = match crate::jsonfx::from_json(json) {
            Ok(d) => d,
            Err(e) => {
                self.print(format!("[cw] exception: Parse JSON Failed ({e})"));
                let r = self.s(Str::ServerDisconnect).to_string();
                self.player_disconnected(k, &r);
                return;
            }
        };
        if let Some(m) = dict.get("msg") { self.print(format!("[cw] ServerNetPlayer.OnJsonLoaded: msg = {}", crate::jsonfx::to_string(m))); }
        match dict.get("result") {
            Some(Jv::Int(0)) => {}
            Some(Jv::Int(n)) => {
                self.print(format!("[cw] ServerNetPlayer.OnJsonLoaded: result = {n}"));
                self.print("[cw] exception: DataServer Error Bad Result");
                let r = self.s(Str::ServerDisconnect).to_string();
                self.player_disconnected(k, &r);
            }
            // `(int)dictionary["result"]` on a non-int: InvalidCastException, the callback ends
            Some(_) => { self.print("[cw] exception: InvalidCastException: result"); return; }
            None => {
                self.print("[cw] exception: DataServer Error Bad Result");
                let r = self.s(Str::ServerDisconnect).to_string();
                self.player_disconnected(k, &r);
            }
        }
        let utc = self.server_utc();
        let n = self.globals.weapons.len();
        let ctx = crate::userinfo::ConvCtx { g: &self.globals, server_utc: utc, main_social_id: MAIN_SOCIAL_ID, clans_default_message: &self.globals.clans_default_message };
        let Some(ui) = self.players[k].user_info.as_mut() else { return };
        // `UserInfo.weaponsStates = new WeaponInfo[Globals.I.weapons.Length]` + `Init(initWithMain: true, i)`
        ui.weapons_states = Some((0..n).map(|i| Some(crate::userinfo::WeaponInfo::new(i))).collect());
        let r = ui.read_dict(&dict, &ctx);
        let id = ui.user_id;
        match r {
            Ok(log) => for l in log { self.print(format!("[cw] exception: {l}")); },
            // an exception out of `UserInfo.Read`: the callback ends (no customization request)
            Err(e) => { self.print(format!("[cw] exception: {e}")); return; }
        }
        self.ev_join(k);
        let port = self.info.port as u16;
        let ticket = self.backend.load_mastering(id as i64, port);
        self.start_web_routine(k, id, WebKind::Mastering, ticket);
    }

    /// `HtmlLayer.serverUtc` (the master's clock; the server's own clock here)
    pub fn server_utc(&self) -> i32 { self.utc }

    /// `ServerNetPlayer.OnCustomizationLoaded`
    fn on_customization_loaded(&mut self, k: PlayerKey, text: &str) {
        let level = { let g = &self.globals; self.players[k].user_info.as_ref().map(|u| u.current_level(g)).unwrap_or(0) };
        let Some(ui) = self.players[k].user_info.as_mut() else { return };
        if let Err(e) = ui.mastering.initialize(text) { self.print(format!("[cw] exception: {e}")); return; }
        let ui = ui.clone();
        let n_weapons = self.globals.weapons.len();
        let stats_new = self.new_stats();
        let p = &mut self.players[k];
        p.player_info.camouflages = ui.mastering.camouflages_json();
        p.player_info.level = level;
        p.player_info.nick = ui.nick.clone();
        p.player_info.nick_color = ui.nick_color.clone();
        p.player_info.is_suspected = ui.is_suspected;
        p.player_info.clan_tag = ui.clan_tag.clone();
        p.player_info.skills_infos = ui.skill_array();
        p.player_info.player_class = ui.player_class;
        p.player_info.clan_skills_infos = ui.clan_skill_array();
        p.player_info.is_moderator = ui.permission == crate::userinfo::EPermission::Moder;
        if p.player_info.nick == "Player" { p.player_info.nick += &ui.user_id.to_string(); }
        if p.player_info.nick == "Guest" { let id = p.player_info.player_id; p.player_info.nick += &id.to_string(); }
        let _ = n_weapons;
        p.stats = Some(stats_new);
        if ui.banned != 0 {
            let r = self.s(Str::ServerLoadOnFail0).to_string();
            self.player_disconnected(k, &r);
            return;
        }
        use crate::userinfo::EPermission;
        if ui.user_id != cvars::BOT_ID && ui.permission <= EPermission::Tester && (self.info.name == "UnityTestServer" || self.info.name.contains("Developer")) { return; }
        if ui.permission != EPermission::Moder {
            let td = self.game.as_ref().map(|g| g.mode == crate::globals::MODE_TARGET_DESIGNATION).unwrap_or(false);
            if ui.user_id == cvars::GUEST_ID && td {
                let r = self.s(Str::ServerLoadOnFail2).to_string();
                self.player_disconnected(k, &r);
                return;
            }
            let hardcore = self.info.hardcore;
            if !self.info.my_level_range(level, hardcore) && ui.permission <= EPermission::Tester
                && (!hardcore || !ui.skill_unlocked(cvars::SKILL_HARDCORE_LEVEL_EXEMPT)) {
                let r = self.s(Str::ServerLoadOnFail4).to_string();
                self.player_disconnected(k, &r);
                return;
            }
        }
        let p = &mut self.players[k];
        p.player_info.buffs -= cvars::BUFF_DB_LOAD;
        let (is_mod, nick) = (p.player_info.is_moderator, p.player_info.nick.clone());
        if !is_mod { let m = self.s(Str::PlayerConnected).to_string(); self.event_message(&nick, cvars::CHAT_NETWORK, &m); }
        self.players[k].profile_loaded = true;
        self.game_add_loaded_player(k);
        self.cancel_invokes(Owner::PoolItem(k), Some(InvokeMethod::PoolDespawn(k)));
        let st = self.server_time();
        let p = &self.players[k];
        let args = vec![Arg::Int(p.user_id()), Arg::View(p.target_id), Arg::View(p.my_id), Arg::Int(p.id()), Arg::Int(p.group), Arg::Float(st), Arg::Bool(self.switches.snow)];
        let np = p.network_player;
        self.e_network_rpc("OpenConnectionFinished", np, args);
        let p = &mut self.players[k];
        p.can_spawn = true;
        p.free_to_actions = true;
    }

    // ================================================================== leaving
    /// `ServerNetPlayer.PlayerDisconnected(reason)`
    pub fn player_disconnected(&mut self, k: PlayerKey, reason: &str) {
        if self.players[k].is_bot { self.bot_remove(k, reason); return; }
        self.players[k].disconnecting = true;
        if reason != self.s(Str::UserQuited) {
            self.ev_kick(k, reason);
            let np = self.players[k].network_player;
            self.e_network_rpc("OpenConnectionFailed", np, vec![Arg::Str(reason.to_string())]);
        } else {
            self.to_client(k, "QuitFromServer", vec![]);
        }
        self.start_disconnect_routine(k, reason);
    }

    /// `ServerNetPlayer.Disconnect()` (no arguments; also `DelayDisconnect`'s invoke)
    pub(crate) fn player_disconnect_no_arg(&mut self, k: PlayerKey) {
        if self.players[k].is_bot { self.bot_remove(k, ""); return; }
        self.players[k].disconnecting = true;
        self.print("[cw] ServerNetPlayer.Disconnect");
        self.despawn_player_object(k);
        self.kill_player(k);
        self.game_remove_player(k);
        self.disable_views(k);
        self.destroy_views(k);
        let owner = self.players[k].network_player.and_then(|n| n.owner);
        self.e_network_close_connection(owner);
        self.pool_despawn(k);
        let p = &mut self.players[k];
        p.profile_loaded = false;
        p.free_to_actions = true;
        p.actions.clear();
    }

    /// `ServerNetPlayer.DelayDisconnect(time)`
    pub fn delay_disconnect(&mut self, k: PlayerKey, time: f32) {
        self.invoke(Owner::Player(k), InvokeMethod::PlayerDisconnect(k), time);
        self.to_client(k, "QuitFromServer", vec![]);
    }

    /// `ServerNetPlayer.InformPlayer(reason, title)`
    pub fn inform_player(&mut self, k: PlayerKey) {
        if self.players[k].is_bot { return; }
        let owner = self.players[k].network_player.and_then(|n| n.owner);
        self.e_network_close_connection(owner);
    }

    /// `ServerNetPlayer.DisconnectPlayer(reason, title)`
    pub fn disconnect_player(&mut self, k: PlayerKey, reason: &str, _title: &str) {
        if self.players[k].is_bot { self.bot_remove(k, reason); return; }
        self.players[k].disconnecting = true;
        self.ev_kick(k, reason);
        let np = self.players[k].network_player;
        self.e_network_rpc("OpenConnectionFailed", np, vec![Arg::Str(reason.to_string())]);
        self.despawn_player_object(k);
        self.kill_player(k);
        self.game_remove_player(k);
        self.disable_views(k);
        self.destroy_views(k);
        let owner = self.players[k].network_player.and_then(|n| n.owner);
        self.e_network_close_connection(owner);
        self.pool_despawn(k);
    }

    /// `ServerNetPlayer.SaveAndDisconnect(reason)`
    pub fn save_and_disconnect(&mut self, k: PlayerKey, _reason: &str) {
        if self.players[k].is_bot { self.bot_remove(k, _reason); return; }
        if self.players[k].should_disconnect() { return; }
        if self.players[k].is_spectactor() {
            let (t, hcm) = (self.server_time(), self.info.hardcore);
            if let Some(st) = self.players[k].stats.as_mut() {
                if hcm { st.time_hardcore += (t - st.time_start) as i32; }
                st.time_online += (t - st.time_start) as i32;
                st.time_start = t;
            }
        }
        self.contracts_clear_points_at_earn_exp_match(k);
        self.despawn_player_object(k);
        self.kill_player(k);
        self.players[k].disconnect_after_save = true;
        self.save_profile(k);
    }

    // ================================================================== spawn
    /// `ServerNetPlayer.BaseServerSpawn()` / `BaseRpcNetPlayer.BaseServerSpawn(ID)` (`at` = the spawn point id)
    pub(crate) fn base_server_spawn(&mut self, k: PlayerKey, at: Option<i32>) {
        let id = self.players[k].id();
        self.print(format!("[cw] ServerNetPlayer BaseRpcNetPlayer.BaseServerSpawn {id}"));
        let state = self.game.as_ref().map(|g| g.state);
        use crate::world::MatchState;
        if state != Some(MatchState::RoundGoing) && state != Some(MatchState::Alone) { return; }
        let p = &self.players[k];
        let ok = match at {
            None => {
                let rounded = self.game.as_ref().map(|g| g.is_rouned_game()).unwrap_or(false);
                (rounded || p.respawn_time - self.utc < 0) && !p.is_alive() && !p.is_spectactor()
            }
            Some(_) => !p.is_alive() && !p.is_spectactor(),
        };
        if !ok { return; }
        let is_bear = p.is_bear();
        let spawn = match self.spawn_hook.as_mut() { Some(f) => f(is_bear, at), None => self.get_spawn_point(is_bear, at) };
        let Some(spawn) = spawn else {
            // `BaseServerSpawn()` reads `spawnPoint.pos` of a null spawn; `BaseServerSpawn(ID)` checks it
            if at.is_none() { self.print("[cw] exception: BaseServerSpawn: NullReferenceException (getSpawnPoint)"); }
            return
        };
        let p = &self.players[k];
        // `UserInfo.weaponsStates[i].repair_info`: Phase 9 (weapons); 0 until then
        let (sec_rep, pri_rep) = (0.0f32, 0.0f32);
        let req = SpawnRequest { pos: spawn.pos, euler: spawn.euler, secondary_index: p.secondary_index, primary_index: p.primary_index,
            secondary_mod: p.secondary_mod, primary_mod: p.primary_mod, secondary_repair_info: sec_rep, primary_repair_info: pri_rep,
            secondary_mods: p.secondary_mods.clone(), primary_mods: p.primary_mods.clone(), weapon_kit: p.weapon_kit };
        let ptype = p.player_info.player_type;
        self.despawn_player_object(k);
        self.spawn_player_object_native(k, &req);
        self.players[k].player_object = true;
        self.players[k].add_mag_once = false;
        let args = vec![Arg::Int(ptype), Arg::Vec3(req.pos), Arg::Vec3(req.euler), Arg::Int(req.secondary_index), Arg::Int(req.primary_index),
            Arg::Bool(req.secondary_mod), Arg::Bool(req.primary_mod), Arg::Float(req.secondary_repair_info), Arg::Float(req.primary_repair_info),
            Arg::Str(req.secondary_mods.clone()), Arg::Str(req.primary_mods.clone()), Arg::Int(req.weapon_kit)];
        self.to_client(k, "SpawnFromServer", args);
    }

    // ================================================================== team
    /// `BaseRpcNetPlayer.ChooseTeamFromClientBase(type, penalty)`
    pub(crate) fn choose_team_from_client_base(&mut self, k: PlayerKey, ty: i32) {
        self.print("[cw] ChooseTeamFromClientBase");
        if self.game_is_full() && self.players[k].is_spectactor() { return; }
        let (mode, state) = self.game.as_ref().map(|g| (g.mode, g.state)).unwrap();
        use crate::globals::*;
        if self.players[k].is_dead_or_spectactor() {
            self.players[k].player_info.player_type = ty;
            self.to_client(k, "ChooseTeamFromServer", vec![Arg::Int(ty)]);
            if mode == MODE_TARGET_DESIGNATION && state == crate::world::MatchState::RoundGoing && !self.players[k].is_spectactor() {
                if self.is_in_first_ten_seconds() {
                    // EnablePlacement(Placement.PointType) (a null placement throws before the spawn)
                    match self.placement().map(|p| p.point_type) {
                        Some(pt) => { self.enable_placement(k, pt); self.base_server_spawn(k, None); }
                        None => self.print("[cw] exception: ChooseTeamFromClientBase: Placement is null (NullReferenceException)"),
                    }
                }
            }
        } else if (mode == MODE_TARGET_DESIGNATION || mode == MODE_TEAM_ELIMINATION || mode == MODE_TACTICAL_CONQUEST) && self.players[k].player_info.player_type != ty {
            self.players[k].player_info.player_type = ty;
            self.to_client(k, "ChooseTeamFromServer", vec![Arg::Int(ty)]);
            // `penalty` (Stats.Suicide) is false at every call site
            let id = self.players[k].id();
            self.player_kill(k, k, 123, false, id, "legs", cw_math::Vector3::ZERO, 0);
            self.stats_kill_target(k);
        } else {
            let t = self.players[k].player_info.player_type;
            self.to_client(k, "ChooseTeamFromServer", vec![Arg::Int(t)]);
        }
        if self.players[k].is_spectactor() { let now = self.now_f(); self.players[k].spectator_timer.start(now); }
        if !self.info.hardcore && !crate::ammo::SERVER_LEAGUE_ENABLED {
            if ty != 2 { self.add_clan_buffs(k); } else { self.clear_clan_buffs(k); }
        }
    }

    // ================================================================== RPC dispatch
    /// the bound handler of `rpc_table` (the C# method body)
    pub(crate) fn dispatch(&mut self, h: Handler, key: Option<PlayerKey>, v: &[Val], info: NetMessageInfo) {
        let k = match (h, key) {
            (Handler::GetHostDataFromClient, _) => return self.rpc_get_host_data_from_client(info),
            (Handler::OpenConnection, _) => return self.rpc_open_connection(v[0].int(), v[1].str(), v[2].str(), v[3].int(), v[4].view(), info, ""),
            (Handler::OpenConnectionSecure, _) => { let hash = v[4].str().to_string(); return self.rpc_open_connection(v[0].int(), v[1].str(), v[2].str(), v[3].int(), v[5].view(), info, &hash); }
            (Handler::AddBot, _) => return self.rpc_add_bot(v[0].str(), v[1].str(), v[2].int(), v[3].view(), info),
            (_, Some(k)) => k,
            (_, None) => return,
        };
        if !self.players.get(k).map(|p| p.active).unwrap_or(false) { return; }
        let td = self.game.as_ref().map(|g| g.is_rouned_game()).unwrap_or(false);
        match h {
            Handler::Aim => {
                self.print("Aim");
                // `ammo.ChangeAimMode()`: a NullReferenceException without an object
                match self.slot_of(k) { Some(s) => self.ammo_change_aim_mode(s, false), None => self.print("[cw] exception: Aim: NullReferenceException") }
            }
            Handler::Sit => self.print("[cw] Sit"), // HOOK(phase 8): UInput.SetKey(UKeyCode.sit)
            Handler::ChangePlayerWeapon => self.print("[cw] BaseRpcNetPlayer.ChangePlayerWeapon"),
            Handler::SendAdditionalData => {}
            Handler::ChooseTeamFromClient => {
                self.print("[cw] ChooseTeamFromClient");
                if !self.game_is_full() || !self.players[k].is_spectactor() { self.choose_team_from_client_base(k, v[0].int()); }
            }
            Handler::ChooseAmmunitionFromClient => {
                let (sm, pm) = (v[5].str().to_string(), v[6].str().to_string());
                if let Err(e) = self.choose_ammunition(k, v[1].int(), v[2].int(), v[3].bool(), v[4].bool(), sm, pm, v[7].int(), v[8].int()) {
                    self.print(format!("[cw] exception: ChooseAmmunitionFromClient: {e}"));
                }
            }
            Handler::SpawnFromClient => { if !td && self.players[k].can_spawn() { self.base_server_spawn(k, None); } }
            Handler::SpawnFromClientAt => { if !td && self.players[k].can_spawn() { self.base_server_spawn(k, Some(v[0].int())); } }
            Handler::ChatFromClient => self.game_chat(k, v[0].str(), v[1].int()),
            Handler::AdminCommandFromClient => { let (c, u) = (v[0].str().to_string(), v[1].int()); self.admin_command_from_client(k, &c, u); }
            Handler::VoteFromClient => {
                let nick = self.players[k].nick();
                let m = format!("{} {}", self.s(Str::VotedFor), v[0].str());
                self.event_message(&nick, cvars::CHAT_NETWORK, &m);
            }
            Handler::SuspectFromClient => self.suspect_from_client(k, v[0].int(), v[1].int()),
            Handler::QuitFromClient => { let r = v[0].str().to_string(); self.game_player_disconnected(k, &r); }
            Handler::SyncFromClient => { self.players[k].update = cvars::UPDATE_FULL; } // HOOK(phase 8): UC.Clear()
            Handler::SyncFinishedFromClient => { self.players[k].update = cvars::UPDATE_UPDATE; } // HOOK(phase 8): UC.Clear()
            Handler::FullUpdateRequestFromClient => self.players[k].update = cvars::UPDATE_FULL,
            Handler::FullUpdateRequestFinishedFromClient => self.players[k].update = cvars::UPDATE_UPDATE,
            Handler::StartLoadingFromClient => self.players[k].loading_state = LoadingState::ClientLoading,
            Handler::FinishedLoadingFromClient => {
                self.enable_views(k);
                let now = self.now_f();
                let p = &mut self.players[k];
                p.loading_state = LoadingState::ClientFinishedLoading;
                p.update = cvars::UPDATE_FULL;
                p.remote_client_loaded = true;
                p.spectator_timer.start(now);
            }
            Handler::RadioFromClient => { let b = self.players[k].is_bear(); self.game_radio_team(v[0].int(), b); }
            Handler::MarkPlayer | Handler::PlayerHilight => self.print(format!("[cw] {h:?}: Phase 9/11")),
            Handler::ServerReload => match self.slot_of(k) {
                Some(s) => self.ammo_server_reload(k, s),
                None => self.print("[cw] exception: ServerReload: NullReferenceException"),
            },
            Handler::GetHostDataFromClient | Handler::OpenConnection | Handler::OpenConnectionSecure | Handler::AddBot => {}
        }
    }

    /// `BaseGame.ServerTime` (`serverStartTime` stays -1 on a server)
    /// `new Stats(forceInit: true)`: `weaponKills = new int[Globals.I.weapons.Length]` (`timeStart`: Phase 11)
    /// `new Stats(forceInit: true)` (`timeStart = Peer.ServerGame.ServerTime` while there is a game)
    pub fn new_stats(&self) -> crate::player::Stats { crate::player::Stats::force_init(self.globals.weapons.len(), self.game.as_ref().map(|_| self.server_time())) }
    pub fn server_time(&self) -> f32 { self.now_f() - self.game.as_ref().map(|g| g.server_start_time).unwrap_or(-1.0) }

}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `BaseRpcNetPlayer.ChooseAmmunitionFromClient` (BaseRpcNetPlayer.cs:343-391). `weaponsStates[i].CurrentWeapon` is the
    /// server's GUI weapon loaded from `Globals.I.weapons[i]` (`Globals.weapon_meta`). `weaponsStates[secondaryIndex]` is indexed
    /// before the 127 check, as in the C#: an out-of-range index throws and nothing is stored.
    #[allow(clippy::too_many_arguments)]
    fn choose_ammunition(&mut self, k: PlayerKey, mut secondary_index: i32, mut primary_index: i32, mut secondary_mod: bool, mut primary_mod: bool,
                         secondary_mods: String, primary_mods: String, mp_exp: i32, weapon_kit: i32) -> Result<(), String> {
        const OOR: &str = "IndexOutOfRangeException: Index was outside the bounds of the array.";
        const NRE: &str = "NullReferenceException: Object reference not set to an instance of an object.";
        let utc = self.server_utc();
        let g = &self.globals;
        let u = self.players[k].user_info.as_mut().ok_or(NRE)?;
        let len = u.weapons_states.as_ref().ok_or(NRE)?.len() as i32;
        let idx = |i: i32| -> Result<usize, String> { if i < 0 || i >= len { Err(OOR.into()) } else { Ok(i as usize) } };
        let meta = |i: usize| -> Result<&crate::globals::WeaponMeta, String> { g.weapon_meta.get(i).ok_or_else(|| OOR.to_string()) };
        // `weaponsStates[i]` itself (a null element throws)
        let ws = |u: &crate::userinfo::UserInfo, i: usize| -> Result<crate::userinfo::WeaponInfo, String> {
            u.weapons_states.as_ref().and_then(|w| w[i].clone()).ok_or_else(|| NRE.to_string())
        };
        let skill = |u: &mut crate::userinfo::UserInfo, s: i32| -> Result<bool, String> {
            let si = u.skills_infos.as_mut().ok_or(NRE)?;
            let x = si.get_mut(usize::try_from(s).map_err(|_| OOR)?).ok_or(OOR)?.as_mut().ok_or(NRE)?;
            Ok(x.unlocked(utc))
        };
        let num = if primary_index >= len { -1 } else { let i = idx(primary_index)?; ws(u, i)?; meta(i)?.skill_req };
        let flag = num != -1;
        let flag2 = primary_index != 127 && flag && skill(u, num)?;
        let si = idx(secondary_index)?;
        ws(u, si)?;
        let skill_req = meta(si)?.skill_req;
        let flag3 = secondary_index != 127 && skill_req != -1 && skill(u, skill_req)?;
        let is_primary = |m: &crate::globals::WeaponMeta| m.weapon_use_type == crate::enums::weapon_use_type::Primary;
        let is_secondary = |m: &crate::globals::WeaponMeta| m.weapon_use_type == crate::enums::weapon_use_type::Secondary;
        let wtask_unlocked = |w: &crate::userinfo::WeaponInfo, m: &crate::globals::WeaponMeta| w.wtask_current >= m.wtask_count as f32 || w.wtask_current == -77.0;
        if secondary_index != 127 && is_primary(meta(idx(secondary_index)?)?) { secondary_index = 0; }
        if primary_index != 127 && is_secondary(meta(idx(primary_index)?)?) { primary_index = 127; }
        // `Unlocked` = `unlocked || CurrentWeapon.unlockBySkill` (never set on the GUI weapon)
        if secondary_index != 127 { let i = idx(secondary_index)?; if !ws(u, i)?.unlocked && !flag3 { secondary_index = 0; } }
        if secondary_index != 127 { let i = idx(secondary_index)?; let (w, m) = (ws(u, i)?, meta(i)?); if w.repair_info >= m.durability as f32 && !m.is_premium { secondary_index = 0; } }
        if secondary_index != 127 { let i = idx(secondary_index)?; if !wtask_unlocked(&ws(u, i)?, meta(i)?) && secondary_mod { secondary_mod = false; } }
        if primary_index != 127 { let i = idx(primary_index)?; if (!ws(u, i)?.unlocked || flag) && !flag2 { primary_index = 127; } }
        if primary_index != 127 { let i = idx(primary_index)?; let (w, m) = (ws(u, i)?, meta(i)?); if w.repair_info >= m.durability as f32 && !m.is_premium { primary_index = 127; } }
        if primary_index != 127 { let i = idx(primary_index)?; if !wtask_unlocked(&ws(u, i)?, meta(i)?) && primary_mod { primary_mod = false; } }
        u.current_mp_exp = mp_exp;
        let p = &mut self.players[k];
        p.secondary_index = secondary_index; p.primary_index = primary_index; p.secondary_mod = secondary_mod; p.primary_mod = primary_mod;
        p.weapon_kit = weapon_kit; p.secondary_mods = secondary_mods; p.primary_mods = primary_mods;
        Ok(())
    }
}
