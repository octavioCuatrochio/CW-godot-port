//! `Assets.Scripts.Game.ReportSystem` (server half) and `SuspectStats` (SuspectStats.cs). The singleton lives as long as the
//! process: `World.report_system` is never reset between matches. `SaveSuspects` (MatchEnd) posts
//! `adm.php?q=suspecter/report`, which has no MasterServer `/v1` route (PLAN.md 2.1: the remastered backend keeps no
//! reports). The body is built (its exceptions are the C#'s) and nothing is sent; the Godot server's WebArchive also answers
//! it locally with `{"result":0}`, unread.
use crate::jsonfx::{self, Dict, Jv};
use crate::player::{PlayerKey, Stats};
use crate::world::{BackendApi, World};
use cw_net::Transport;
use indexmap::IndexMap;

/// `CVars.AimbotButtonRatio` (CVars.cs:41)
pub(crate) const AIMBOT_BUTTON_RATIO: f32 = 0.5;
/// `Enum.GetValues(typeof(AimbotButtons)).Length` (AimbotButtons.cs: 8 values)
const AIMBOT_BUTTONS: i32 = 8;

/// `ReportType`
pub mod report_type { pub const CHEATING: i32 = 0; pub const BUG_USAGE: i32 = 1; pub const ABUSE: i32 = 2; }

/// `SuspectStats`
#[derive(Clone, Debug, Default, PartialEq)]
pub struct SuspectStats {
    kills: i32, deaths: i32, time: i32, total_hits: i32, total_ammo: i32, head_shots: i32, double_kills: i32, double_head_shots: i32,
    triple_kills: i32, quad_kills: i32, long_shots: i32, rage_kills: i32, storm_kills: i32, pro_kills: i32, legendary_kills: i32,
    cheat_buttons: i32,
}

impl SuspectStats {
    /// `new SuspectStats(stats)`
    pub fn from_stats(s: &Stats, aimbot_button_ratio: f32) -> Self {
        let mut cheat_buttons = 0;
        for i in 0..AIMBOT_BUTTONS {
            let num = s.kill_cheat_buttons.iter().filter(|&&b| b & (1 << i) != 0).count();
            // `num * 1f / Count`: 0/0 is NaN, never above the ratio
            if num as f32 * 1.0 / s.kill_cheat_buttons.len() as f32 > aimbot_button_ratio { cheat_buttons |= 1 << i; }
        }
        Self {
            kills: s.kills, deaths: s.deaths, time: s.time_start as i32, total_hits: s.total_hits, total_ammo: s.total_ammo,
            head_shots: s.head_shots, double_kills: s.double_kills, double_head_shots: s.double_head_shots, triple_kills: s.triple_kills,
            quad_kills: s.quad_kills, long_shots: s.long_shots, rage_kills: s.rage_kills, storm_kills: s.storm_kills,
            pro_kills: s.pro_kills, legendary_kills: s.legendary_kills, cheat_buttons,
        }
    }

    /// `Convert(dict, set: true)`: only the positive counters
    fn write(&self, d: &mut Dict, legendary: bool) {
        let mut put = |k: &str, v: i32| if v > 0 { d.insert(k.to_string(), Jv::Int(v)); };
        put("kills", self.kills); put("deaths", self.deaths); put("time", self.time); put("total_hits", self.total_hits);
        put("total_ammo", self.total_ammo); put("head_shots", self.head_shots); put("double_kills", self.double_kills);
        put("double_head_shots", self.double_head_shots); put("triple_kills", self.triple_kills); put("quad_kills", self.quad_kills);
        put("long_shots", self.long_shots); put("rage_kills", self.rage_kills); put("storm_kills", self.storm_kills);
        put("pro_kills", self.pro_kills);
        if legendary { put("legendary_kills", self.legendary_kills); }
        put("cheat_buttons", self.cheat_buttons);
    }
}

/// `ReportSystem.SuspectData`
#[derive(Clone, Debug, Default)]
pub struct SuspectData {
    /// `Stats` (null until a reported player is found on the server)
    pub stats: Option<SuspectStats>,
    pub cheat: Vec<i32>,
    pub abuse: Vec<i32>,
    pub bug_usage: Vec<i32>,
}

/// `ReportSystem` (server half: `_serverSuspects`; `_clientSuspects` is the client's)
#[derive(Debug, Default)]
pub struct ReportSystem {
    pub server_suspects: IndexMap<i32, SuspectData>,
}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `SuspectFromClient(uid, type)`
    pub(crate) fn suspect_from_client(&mut self, k: PlayerKey, uid: i32, ty: i32) {
        let p = &self.players[k];
        if p.start_suspect_cooldown < 0.0 && p.suspect_cooldown < 0.0 {
            let reporter = p.user_id();
            if self.server_add_suspect(uid, reporter, ty) { self.players[k].suspect_cooldown = self.globals.cvars.suspect_cooldown_time as f32; }
        }
    }

    /// `ReportSystem.ServerAddSuspect`
    fn server_add_suspect(&mut self, suspect: i32, reporter: i32, ty: i32) -> bool {
        let d = self.report_system.server_suspects.entry(suspect).or_default();
        let list = match ty {
            report_type::ABUSE => Some(&mut d.abuse),
            report_type::BUG_USAGE => Some(&mut d.bug_usage),
            report_type::CHEATING => Some(&mut d.cheat),
            // an unknown `(ReportType)type`: the switch has no default
            _ => None,
        };
        if let Some(l) = list {
            if l.contains(&reporter) { return false; }
            l.push(reporter);
        }
        let keys = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for q in keys {
            if self.players[q].user_id() == suspect {
                // `new SuspectStats(serverNetPlayer.Stats)`: a NullReferenceException with no Stats
                let ratio = self.globals.cvars.aimbot_button_ratio;
                let s = self.players[q].stats.as_ref().map(|s| SuspectStats::from_stats(s, ratio));
                match s {
                    Some(s) => self.report_system.server_suspects[&suspect].stats = Some(s),
                    None => { self.print("[cw] exception: SuspectFromClient: NullReferenceException"); return false; }
                }
            }
        }
        true
    }

    /// `ReportSystem.ClearReportList(uid)` (BaseNetPlayer.OnPoolDespawn)
    pub(crate) fn clear_report_list(&mut self, uid: i32) {
        for d in self.report_system.server_suspects.values_mut() {
            d.abuse.retain_first_removed(uid); d.bug_usage.retain_first_removed(uid); d.cheat.retain_first_removed(uid);
        }
    }

    /// `ReportSystem.SaveSuspects()`: the `{uid: {cheat, abuse, bug_usage, stats}}` body (see the module note: not sent)
    pub(crate) fn save_suspects(&mut self) -> Option<String> {
        if self.report_system.server_suspects.is_empty() { return None; }
        let legendary = self.globals.legendary_kill;
        let mut out = Dict::new();
        for (uid, s) in &self.report_system.server_suspects {
            let mut d = Dict::new();
            let ints = |v: &Vec<i32>| Jv::Arr(jsonfx::ArrT::Int, v.iter().map(|&i| Jv::Int(i)).collect());
            d.insert("cheat".into(), ints(&s.cheat));
            d.insert("abuse".into(), ints(&s.abuse));
            d.insert("bug_usage".into(), ints(&s.bug_usage));
            let mut st = Dict::new();
            // `Stats.Convert` on a null Stats: NullReferenceException (no report found its player)
            let Some(x) = s.stats.as_ref() else { self.print("[cw] exception: SaveSuspects: NullReferenceException"); return None };
            x.write(&mut st, legendary);
            d.insert("stats".into(), Jv::Obj(st));
            out.insert(uid.to_string(), Jv::Obj(d));
        }
        match jsonfx::serialize(&Jv::Obj(out)) { Ok(b) => Some(b), Err(e) => { self.print(format!("[cw] exception: SaveSuspects: {e}")); None } }
    }
}

/// `List<int>.Remove(item)`: the first occurrence only
trait RemoveFirst { fn retain_first_removed(&mut self, v: i32); }
impl RemoveFirst for Vec<i32> {
    fn retain_first_removed(&mut self, v: i32) { if let Some(i) = self.iter().position(|&x| x == v) { self.remove(i); } }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn cheat_buttons_ratio() {
        let mut s = Stats::default();
        assert_eq!(SuspectStats::from_stats(&s, AIMBOT_BUTTON_RATIO).cheat_buttons, 0);
        s.kill_cheat_buttons = vec![1 | 4, 1, 4 | 2];
        // bit 0: 2/3, bit 2: 2/3, bit 1: 1/3
        assert_eq!(SuspectStats::from_stats(&s, AIMBOT_BUTTON_RATIO).cheat_buttons, 1 | 4);
    }
}
