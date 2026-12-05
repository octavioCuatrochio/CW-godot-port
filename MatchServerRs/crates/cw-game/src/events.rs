//! Operator log lines (not in the original game): who joined and left, matches, chat, admin commands, kicks and a
//! periodic status. They go to the server's log like the game's own lines, with their own prefixes (`[event]`,
//! `[chat]`, `[admin]`, `[status]`) so grep-based scripts that read `[cw]`/`[net]`/`[bots]` lines are not affected.
//! Players are named by nick, account id and network peer (the `[net] peer N connected from ip` line has the address).
use crate::cvars;
use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use cw_net::Transport;

fn mode_name(m: i32) -> &'static str {
    crate::enums2::game_mode::NAMES.iter().find(|(_, v)| *v == m).map_or("?", |(n, _)| n)
}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `nick (account 123, peer 4)`
    pub(crate) fn ev_who(&self, k: PlayerKey) -> String {
        let p = &self.players[k];
        let (nick, id) = p.user_info.as_ref().filter(|u| u.user_id > 0).map_or((p.nick(), p.user_id()), |u| (u.nick.clone(), u.user_id));
        match p.network_player.and_then(|n| n.owner) {
            Some(peer) => format!("{nick} (account {id}, peer {peer})"),
            None => format!("{nick} (account {id})"),
        }
    }

    fn ev_humans(&self) -> usize { self.players.iter().filter(|p| p.active && !p.is_bot && p.joined_at.is_some()).count() }
    fn ev_bots(&self) -> usize { self.players.iter().filter(|p| p.active && p.is_bot).count() }

    fn ev_where(&self) -> String {
        format!("{} {}", self.level.map_name, mode_name(self.game.as_ref().map_or(-1, |g| g.mode)))
    }

    /// the profile was loaded and verified: the player is in (once per join; later reloads are not logged)
    pub(crate) fn ev_join(&mut self, k: PlayerKey) {
        if self.players[k].is_bot || self.players[k].joined_at.is_some() { return; }
        self.players[k].joined_at = Some(self.now_f());
        let line = format!("[event] join: {} ({} humans, {} bots)", self.ev_who(k), self.ev_humans(), self.ev_bots());
        self.print(line);
    }

    /// the player's pool item goes (every way out ends here): time in, kills and deaths
    pub(crate) fn ev_leave(&mut self, k: PlayerKey) {
        let Some(t0) = self.players[k].joined_at.take() else { return };
        let mins = (self.now_f() - t0) / 60.0;
        let (kills, deaths) = self.players[k].stats.as_ref().map_or((0, 0), |s| (s.kills, s.deaths));
        let line = format!("[event] leave: {} after {mins:.1} min, {kills} kills {deaths} deaths ({} humans left)", self.ev_who(k), self.ev_humans());
        self.print(line);
    }

    /// the server sends the player away (`reason` = the text the player sees)
    pub(crate) fn ev_kick(&mut self, k: PlayerKey, reason: &str) {
        if self.players[k].is_bot { return; }
        let line = format!("[event] disconnecting {}: {reason}", self.ev_who(k));
        self.print(line);
    }

    pub(crate) fn ev_match_start(&mut self) {
        let line = format!("[event] match start: {}, {} humans, {} bots", self.ev_where(), self.ev_humans(), self.ev_bots());
        self.print(line);
    }

    /// the match's result: team wins (team modes) and the top players by kills
    pub(crate) fn ev_match_end(&mut self) {
        let Some(g) = self.game.as_ref() else { return };
        let mut ps: Vec<(String, i32, i32, bool)> = g.server_net_players.iter().map(|&k| {
            let p = &self.players[k];
            let (kills, deaths) = p.stats.as_ref().map_or((0, 0), |s| (s.kills, s.deaths));
            (p.nick(), kills, deaths, p.is_bot)
        }).collect();
        ps.sort_by(|a, b| b.1.cmp(&a.1).then(a.2.cmp(&b.2)));
        let top: Vec<String> = ps.iter().take(5).map(|(n, k, d, bot)| format!("{n}{} {k}/{d}", if *bot { " (bot)" } else { "" })).collect();
        let teams = if g.is_team_game() { format!(", rounds BEAR {} USEC {}", g.flow.bear_win_count, g.flow.usec_win_count) } else { String::new() };
        let line = format!("[event] match end: {}{teams}, {} players, top (kills/deaths): {}", self.ev_where(), ps.len(), top.join(", "));
        self.print(line);
    }

    /// what a human typed (radio commands and bots' chatter are not logged)
    pub(crate) fn ev_chat(&mut self, k: PlayerKey, msg: &str, info: i32) {
        if self.players[k].is_bot || info == cvars::CHAT_RADIO || info == cvars::CHAT_RADIO_AT_HIT { return; }
        let to = match info { cvars::CHAT_TEAMMATE => "team", cvars::CHAT_SPECTACTOR => "spectators", _ => "all" };
        let line = format!("[chat] {} to {to}: {msg}", self.ev_who(k));
        self.print(line);
    }

    pub(crate) fn ev_admin(&mut self, k: PlayerKey, cmd: &str) {
        let line = format!("[admin] {}: {cmd}", self.ev_who(k));
        self.print(line);
    }

    /// `[status]` (the server's loop prints it every few minutes)
    pub fn ev_status(&self, uptime_s: f64) -> String {
        let peers = self.players.iter().filter(|p| p.active && !p.is_bot && p.joined_at.is_none()).count();
        format!("[status] {}, {} humans, {} bots, {} joining, up {:.0} min", self.ev_where(), self.ev_humans(), self.ev_bots(), peers, uptime_s / 60.0)
    }
}
