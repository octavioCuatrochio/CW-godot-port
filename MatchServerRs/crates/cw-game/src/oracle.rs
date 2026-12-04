//! Oracle hooks (PLAN.md 3.1) on the Rust side: `state.jsonl`, the same lines as the Godot server's `Oracle.State()`
//! (CW_Godot/src/Port/Dev/Oracle.cs), written after every fixed step, for tools/oracle/state_diff.py.
//! Enums are written by their C# names (`Enum.ToString()`: the number when out of range); floats as .NET "R".
use crate::world::{BackendApi, MatchState, World};
use cw_net::Transport;
use cw_anim::hitbody::HitBone;
use cw_dotnet::fmt::f32_to_string;
use cw_math::Vector3;
use std::io::Write;

pub struct StateDump { out: std::io::BufWriter<std::fs::File>, tick: u64 }
impl StateDump {
    pub fn create(dir: &str) -> std::io::Result<Self> {
        std::fs::create_dir_all(dir)?;
        Ok(Self { out: std::io::BufWriter::new(std::fs::File::create(std::path::Path::new(dir).join("state.jsonl"))?), tick: 0 })
    }
}

fn name(names: &[&str], v: i32) -> String { names.get(v as usize).filter(|_| v >= 0).map(|s| s.to_string()).unwrap_or_else(|| v.to_string()) }
const PLAYER_TYPE: [&str; 3] = ["bear", "usec", "spectactor"];
const PLAYER_CLASS: [&str; 8] = ["none", "storm_trooper", "scout", "sniper", "destroyer", "gunsmith", "careerist", "last_class"];
const JUMP_STATE: [&str; 4] = ["_Jump_Up", "_Jump_Fly", "_Jump_Land", "None"];
const EQUIPED: [&str; 5] = ["none", "Primary", "Secondary", "Marker", "Visor"];
fn match_name(s: MatchState) -> &'static str {
    match s {
        MatchState::Stoped => "stoped", MatchState::Alone => "alone", MatchState::MatchStarted => "match_started",
        MatchState::RoundPreEnded => "round_pre_ended", MatchState::RoundEnded => "round_ended",
        MatchState::RoundGoing => "round_going", MatchState::MatchResult => "match_result",
    }
}
/// `Oracle.F`: "R", or null when not finite
fn f(v: f32) -> String { if v.is_finite() { f32_to_string(v) } else { "null".into() } }
fn v3(s: &mut String, v: Vector3) { s.push('['); s.push_str(&f(v.x)); s.push(','); s.push_str(&f(v.y)); s.push(','); s.push_str(&f(v.z)); s.push(']'); }
fn b(v: bool) -> i32 { v as i32 }

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `Oracle.State()`: after every fixed step
    pub(crate) fn oracle_state(&mut self) {
        let Some(mut d) = self.state_dump.take() else { return };
        d.tick += 1;
        // the live capsule transforms (C#: the HitBody's CapsuleCollider transforms), read before the line is built
        let keys: Vec<_> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        let mut hits = std::collections::HashMap::new();
        for k in keys {
            if let Some(o) = self.objs.get_mut(&k) { let u = o.obj.hit.live_units(&mut o.obj.rig); hits.insert(k, u); }
        }
        if let Some(line) = self.oracle_state_line(d.tick, &hits) { let _ = writeln!(d.out, "{line}"); let _ = d.out.flush(); }
        self.state_dump = Some(d);
    }

    fn oracle_state_line(&self, tick: u64, hits: &std::collections::HashMap<crate::player::PlayerKey, [cw_anim::hitbody::HitInfoUnit; 11]>) -> Option<String> {
        let g = self.game.as_ref()?;
        let mut s = String::with_capacity(512);
        s += &format!("{{\"tick\":{tick},\"frame\":{},\"fixedTime\":{},\"match\":\"{}\",\"players\":[", self.time.frame_count, f(self.time.fixed_time), match_name(g.state));
        let mut first = true;
        for &k in &g.server_net_players {
            let Some(p) = self.players.get(k) else { continue };
            if !first { s.push(','); } first = false;
            let pi = &p.player_info;
            s += &format!("{{\"playerID\":{},\"userID\":{},\"type\":\"{}\",\"class\":\"{}\",\"health\":{},\"armor\":{},\"kills\":{},\"deaths\":{},\"points\":{},\"buffs\":{},\"dead\":{},\"ping\":{},\"loading\":{}",
                pi.player_id, pi.user_id, name(&PLAYER_TYPE, pi.player_type), name(&PLAYER_CLASS, pi.player_class), f(pi.health), f(pi.armor),
                pi.kill_count, pi.death_count, pi.points, pi.buffs, pi.dead, pi.ping, pi.loading);
            if let Some(o) = self.objs.get(&k) {
                let ms = &o.mover.state;
                s += ",\"move\":{\"pos\":"; v3(&mut s, ms.pos); s += ",\"euler\":"; v3(&mut s, ms.euler); s += ",\"vel\":"; v3(&mut s, ms.velocity);
                s += &format!(",\"sprint\":{},\"walk\":{},\"seat\":{},\"grounded\":{},\"fly\":{},\"jump\":\"{}\"}}",
                    b(ms.is_sprint), b(ms.is_walk), b(ms.is_seat), b(ms.is_grounded), b(ms.is_fly), name(&JUMP_STATE, ms.jump_state));
                if let Some(slot) = self.player_pool.items.get(o.slot) {
                    let am = &slot.ammo.state;
                    s += &format!(",\"ammo\":{{\"equiped\":\"{}\",\"pri\":[{},{},{},{}],\"sec\":[{},{},{},{}],\"grenades\":{},\"aim\":{}}}",
                        name(&EQUIPED, am.equiped), am.primary_index, am.primary_state.bag_size, am.primary_state.clips, b(am.primary_state.need_reload),
                        am.secondary_index, am.secondary_state.bag_size, am.secondary_state.clips, b(am.secondary_state.need_reload), am.grenade_count, b(am.is_aim));
                }
                if let Some(units) = hits.get(&k) {
                    s += ",\"hit\":{";
                    for (i, bone) in HitBone::ALL.iter().enumerate() {
                        if i > 0 { s.push(','); }
                        s += &format!("\"{}\":[", bone.field()); v3(&mut s, units[i].pos); s.push(','); v3(&mut s, units[i].euler); s.push(']');
                    }
                    s.push('}');
                }
            }
            if let Some(bb) = self.bots.brains.iter().flatten().find(|bb| bb.player == k) {
                let (mode, target, goal, n, idx, last) = bb.oracle_view();
                let tid = target.and_then(|t| self.players.get(t)).map(|t| t.player_info.player_id).unwrap_or(-1);
                s += &format!(",\"bot\":{{\"mode\":\"{mode}\",\"target\":{tid},\"goal\":");
                match goal { Some(g) => v3(&mut s, g), None => s += "null" }
                s += &format!(",\"path\":[{n},{idx}],\"lastPos\":"); v3(&mut s, last);
                s += ",\"contacts\":[";
                for (ci, (ck, c)) in bb.contacts.iter().enumerate() {
                    if ci > 0 { s.push(','); }
                    let pid = self.players.get(*ck).map(|p| p.player_info.player_id).unwrap_or(-1);
                    s += &format!("[{pid},"); v3(&mut s, c.last_pos);
                    s += &format!(",{},{},{}]", f(c.last_info), f(c.last_seen), f(c.searched));
                }
                s += "]}";
            }
            s.push('}');
        }
        s += "]}";
        Some(s)
    }
}
