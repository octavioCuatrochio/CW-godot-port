//! `BaseRpcNetPlayer.AdminCommandFromClient(cmd, userId)` (BaseRpcNetPlayer.cs:490-733): the in-game admin console. The first
//! two blocks (the reputation kick, the moderator `ss` / `ban`) run outside the C# `try`: their exceptions leave the RPC; the
//! admin commands are inside `try { } catch (Exception message) { Log.Info(message); }`.
use crate::ammo::armstreak;
use crate::lang::Str;
use crate::player::PlayerKey;
use crate::userinfo::EPermission;
use crate::world::{BackendApi, World};
use cw_net::Transport;
use cw_wire::Arg;

/// `Convert.ToInt32(string)` (`int.Parse`, `NumberStyles.Integer`: surrounding white space and a leading sign)
fn to_i32(s: &str) -> Result<i32, String> {
    let t = s.trim();
    if t.is_empty() || !t.trim_start_matches(['+', '-']).chars().all(|c| c.is_ascii_digit()) || t.matches(['+', '-']).count() > 1 {
        return Err("FormatException: Input string was not in a correct format.".into());
    }
    t.parse::<i32>().map_err(|_| "OverflowException: Value was either too large or too small for an Int32.".into())
}
/// `Convert.ToInt16(string)`
fn to_i16(s: &str) -> Result<i16, String> {
    let v = to_i32(s)?;
    i16::try_from(v).map_err(|_| "OverflowException: Value was either too large or too small for an Int16.".into())
}
/// `Convert.ToSingle(string)` (`float.Parse`, invariant digits)
fn to_f32(s: &str) -> Result<f32, String> {
    let t = s.trim();
    if t.is_empty() || !t.chars().all(|c| c.is_ascii_digit() || matches!(c, '.' | '-' | '+' | 'e' | 'E' | ',')) {
        return Err("FormatException: Input string was not in a correct format.".into());
    }
    t.replace(',', "").parse::<f32>().map_err(|_| "FormatException: Input string was not in a correct format.".into())
}
/// `array[i]` of `cmd.Split(' ')`
fn at<'a>(a: &[&'a str], i: usize) -> Result<&'a str, String> {
    a.get(i).copied().ok_or_else(|| "IndexOutOfRangeException: Index was outside the bounds of the array.".into())
}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `BaseServerGame.Kick(playerID, "")` / `KickByUid(uid, "")`: the first match, `PlayerDisconnected(ServerDisconnect + " (kick)")`
    pub(crate) fn kick(&mut self, by_uid: bool, id: i32) {
        let keys = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for k in keys {
            let p = &self.players[k];
            if (if by_uid { p.user_id() } else { p.id() }) == id {
                let r = format!("{} (kick)", self.s(Str::ServerDisconnect));
                self.player_disconnected(k, &r);
                break;
            }
        }
    }

    fn server_net_player_keys(&self) -> Vec<PlayerKey> { self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default() }

    pub(crate) fn admin_command_from_client(&mut self, k: PlayerKey, cmd: &str, user_id: i32) {
        self.ev_admin(k, cmd);
        if let Err(e) = self.admin_command_outer(k, cmd, user_id) { self.print(format!("[cw] exception: AdminCommandFromClient: {e}")); }
    }

    fn admin_command_outer(&mut self, k: PlayerKey, cmd: &str, user_id: i32) -> Result<(), String> {
        let array: Vec<&str> = cmd.split(' ').collect();
        let (perm, repa) = match self.players[k].user_info.as_ref() { Some(u) => (u.permission, u.repa), None => return Err("NullReferenceException".into()) };
        if perm < EPermission::Moder && cmd.contains("kick") && repa >= 500.0 {
            let id = to_i32(at(&array, 1)?)?;
            self.kick(false, id);
        }
        if perm >= EPermission::Moder {
            if cmd.contains("ss") {
                let num = to_i32(at(&array, 1)?)?;
                let mut reporter_nick = String::new();
                let mut target = None;
                for q in self.server_net_player_keys() {
                    if self.players[q].id() == num { target = Some(q); }
                    if self.players[q].user_id() == user_id { reporter_nick = self.players[q].nick(); }
                }
                // `ServerNetPlayer.CaptureScreen(reporterNick, reporterID)`
                if let Some(t) = target { self.to_client(t, "CaptureScreenFromServer", vec![Arg::Str(reporter_nick), Arg::Int(user_id)]); }
            } else if cmd.contains("ban") {
                let uid = to_i32(at(&array, 1)?)?;
                self.kick(true, uid);
            }
        }
        if perm < EPermission::Admin { return Ok(()); }
        if cmd.len() >= 4 && cmd[..4].eq_ignore_ascii_case("bot_") {
            let info = self.bot_admin_command(cmd);
            self.to_client(k, "InfoFromServer", vec![Arg::Bytes(info.into_bytes())]);
            return Ok(());
        }
        if let Err(e) = self.admin_command_try(k, cmd, &array) { self.print(format!("[cw] exception: {e}")); }
        Ok(())
    }


    /// the commands inside the C# `try`
    fn admin_command_try(&mut self, k: PlayerKey, cmd: &str, array: &[&str]) -> Result<(), String> {
        let lower = cmd.to_lowercase();
        let td = self.game.as_ref().map(|g| g.is_rouned_game()).unwrap_or(false);
        let nre = || "NullReferenceException: Object reference not set to an instance of an object.".to_string();
        if lower.contains("kick") {
            let id = to_i32(at(array, 1)?)?;
            self.kick(false, id);
        } else if lower == "nw_h" {
            // `Utility.PrintHierarchy(Main.transform, 1)`: the scene tree exists only in the Godot server. HOOK(oracle)
            self.print("[cw] AdminCommand nw_h: no scene hierarchy in the Rust server");
        } else if lower == "admin_pain" {
            self.a_grenade = true;
        } else if lower == "nw_info" {
            let text = self.nw_info();
            self.to_client(k, "InfoFromServer", vec![Arg::Bytes(text.into_bytes())]);
        } else if lower == "start" {
            self.match_start();
            self.round_start();
        } else if lower == "stop" || lower == "restart" {
            self.round_pre_end();
            self.round_end();
            self.match_end();
        } else if lower == "bearwin" {
            self.round_pre_end();
            if td { self.td_bear_wins(true); }
        } else if lower == "usecwin" {
            self.round_pre_end();
            if td { self.td_bear_wins(false); }
        } else if lower.contains("match start") {
            self.match_start();
        } else if lower.contains("round start") {
            self.round_start();
        } else if lower.contains("round end") {
            self.round_end();
        } else if lower.contains("kill") {
            let id = to_i32(at(array, 1)?)?;
            let Some(q) = self.server_net_player_keys().into_iter().find(|&q| self.players[q].id() == id) else { return Err(nre()) };
            let position = self.player_position(q);
            self.game_explosion(position);
            self.grenade_explosion(Some(k), position);
        } else if lower.contains("server_targetframerate") {
            self.target_frame_rate = to_i32(at(array, 1)?)?;
        } else if lower.contains("round pre end") {
            // `(Peer.ServerGame as ServerTargetDesignationGame).BearWins(true)`: null outside TD
            if !td { return Err(nre()); }
            self.td_bear_wins(true);
            self.round_pre_end();
        } else if lower.contains("match end") {
            self.round_end();
            self.match_end();
        } else if lower.contains("match time") {
            let mut t = self.mode_info_float("matchRoundTime", 0.0);
            let array2: Vec<&str> = cmd.split(' ').collect();
            match at(&array2, 2).and_then(to_i32) { Ok(v) => t = v as f32, Err(e) => self.print(format!("[cw] exception: {e}")) }
            self.set_mode_info_float("matchRoundTime", t);
        } else if cmd.contains("mortar") {
            self.player_arm_streak(k, armstreak::MORTAR);
        } else if cmd.contains("sonar") {
            self.player_arm_streak(k, armstreak::SONAR);
        } else if cmd.contains("health") {
            self.players[k].player_info.health = to_i32(at(array, 1)?)? as f32;
        } else if cmd.contains("armor") {
            self.players[k].player_info.armor = to_i32(at(array, 1)?)? as f32;
        } else if cmd.contains("grenade") {
            if array.len() == 2 {
                let n = to_i16(array[1])?;
                self.add_grenades(k, n)?;
            }
            if array.len() != 3 { return Ok(()); }
            let num2 = to_i32(array[2])?;
            self.print(format!("PLayerID {num2}"));
            for q in self.server_net_player_keys() {
                if self.players[q].id() == num2 {
                    let n = to_i16(array[1])?;
                    self.add_grenades(q, n)?;
                }
            }
        } else if cmd.contains("boots") {
            self.players[k].boots = to_f32(at(array, 1)?)?;
        } else if cmd.contains("frog") {
            self.players[k].frog = to_f32(at(array, 1)?)?;
        } else if cmd.contains("close") {
            // Peer.Disconnect(true) (the level), GameNet.Disconnect(), App.Quit()
            self.net.disconnect();
            self.quit = true;
        }
        Ok(())
    }

    /// `ammo.state.grenadeCount += (short)(n - 1); ArmStreak(grenade)`
    fn add_grenades(&mut self, k: PlayerKey, n: i16) -> Result<(), String> {
        let Some(s) = self.slot_of(k) else { return Err("NullReferenceException: ammo".into()) };
        let add = ((n as i32) - 1) as i16 as i32;
        let st = &mut self.player_pool.items[s].ammo.state;
        st.grenade_count = st.grenade_count.wrapping_add(add);
        self.player_arm_streak(k, armstreak::GRENADE);
        Ok(())
    }

    /// the `nw_info` text. NetView lines are `"<object name> ViewID <id>"` in the C#; this server keeps no object names, so
    /// the owner kind stands in for it (TODO(oracle): the Godot scene names).
    fn nw_info(&self) -> String {
        let mut text = String::from("server network view info:");
        text += "\n\nNetwork.connections:";
        for &c in self.net.connections() { text += &format!("\n{} {}", c, self.net.address(c)); }
        let line = |w: &Self, q: PlayerKey| {
            let p = &w.players[q];
            let mut s = format!("\nUID {} ID {} myID ViewID {} targetID ViewID {}", p.user_id(), p.id(), p.my_id.id, p.target_id.id);
            match p.network_player.and_then(|n| n.owner) {
                None => s += "   Virtual",
                Some(o) => s += &format!("   Dedicated {} {}", o, w.net.address(o)),
            }
            s
        };
        text += "\n\nServerNetPlayers:";
        for q in self.server_net_player_keys() { text += &line(self, q); }
        text += "\n\nloadingNetPlayer:";
        let loading = self.game.as_ref().map(|g| g.load_net_players.clone()).unwrap_or_default();
        for q in loading { text += &line(self, q); }
        text += "\n\nNetworkViews:";
        for &h in &self.all_views {
            let name = match self.view_owner.get(&h) { Some(crate::world::ViewOwner::Peer) => "Peer", Some(_) => "ServerNetPlayer", None => "NetView" };
            if let Some(id) = self.net.view_id(h) { text += &format!("\n{} ViewID {}", name, id.id); }
        }
        text
    }
}
