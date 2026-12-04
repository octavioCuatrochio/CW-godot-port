//! Phase 11 moderation: `SuspectFromClient` (ReportSystem: cooldowns, one report per reporter and type, SuspectStats) and
//! `AdminCommandFromClient` (permission gates, kick, ss, health, match time).
mod common;
use common::*;
use cw_game::userinfo::EPermission;
use cw_wire::Arg;

#[test]
fn reports_and_admin_commands() {
    let mut r = Rig::new(true);
    let sv = join(&mut r);
    let peer2 = CLIENT + 1;
    let sv2 = join_as(&mut r, peer2, 77);
    for (p, v) in [(CLIENT, sv), (peer2, sv2)] {
        r.rpc(p, v, "StartLoadingFromClient", vec![]);
        r.rpc(p, v, "FinishedLoadingFromClient", vec![]);
    }
    r.frames(2);
    let keys = r.w.game.as_ref().unwrap().server_net_players.clone();
    assert_eq!(keys.len(), 2);
    let (a, b) = (keys[0], keys[1]);
    let (uid_a, uid_b) = (r.w.players[a].user_id(), r.w.players[b].user_id());
    assert_eq!((uid_a, uid_b), (42, 77));

    // StartSuspectCooldown (30 s) runs first: an early report is ignored
    r.rpc(CLIENT, sv, "SuspectFromClient", vec![Arg::Int(uid_b), Arg::Int(0)]);
    r.frames(1);
    assert!(r.w.report_system.server_suspects.is_empty());
    r.w.players[a].start_suspect_cooldown = -1.0;
    r.w.players[a].suspect_cooldown = -1.0;
    r.rpc(CLIENT, sv, "SuspectFromClient", vec![Arg::Int(uid_b), Arg::Int(0)]);
    r.frames(1);
    assert_eq!(r.w.report_system.server_suspects[&uid_b].cheat, vec![uid_a]);
    assert!(r.w.report_system.server_suspects[&uid_b].stats.is_some());
    // SuspectCooldown restarts at 15 s
    assert!(r.w.players[a].suspect_cooldown > 14.0);
    // the same reporter and type again (cooldowns cleared): refused, the cooldown stays off
    r.w.players[a].suspect_cooldown = -1.0;
    r.rpc(CLIENT, sv, "SuspectFromClient", vec![Arg::Int(uid_b), Arg::Int(0)]);
    r.frames(1);
    assert_eq!(r.w.report_system.server_suspects[&uid_b].cheat, vec![uid_a]);
    assert!(r.w.players[a].suspect_cooldown < 0.0);

    // ChooseAmmunitionFromClient: a locked primary falls back to none (127); an out-of-range secondary throws, nothing stored
    let n = r.w.globals.weapon_meta.len() as i32;
    let prim = (0..n).find(|&i| r.w.globals.weapon_meta[i as usize].weapon_use_type == 0 && r.w.globals.weapon_meta[i as usize].skill_req == -1).expect("a primary");
    let choose = |s: i32, p: i32| vec![Arg::Int(0), Arg::Int(s), Arg::Int(p), Arg::Bool(false), Arg::Bool(true), Arg::Str(String::new()), Arg::Str(String::new()), Arg::Int(3), Arg::Int(0)];
    r.rpc(CLIENT, sv, "ChooseAmmunitionFromClient", choose(0, prim));
    r.frames(1);
    assert_eq!((r.w.players[a].secondary_index, r.w.players[a].primary_index, r.w.players[a].primary_mod), (0, 127, true));
    r.w.players[a].user_info.as_mut().unwrap().weapons_states.as_mut().unwrap()[prim as usize].as_mut().unwrap().unlocked = true;
    r.rpc(CLIENT, sv, "ChooseAmmunitionFromClient", choose(0, prim));
    r.frames(1);
    assert_eq!(r.w.players[a].primary_index, prim);
    r.rpc(CLIENT, sv, "ChooseAmmunitionFromClient", choose(n + 5, 127));
    r.frames(1);
    assert_eq!(r.w.players[a].primary_index, prim);
    assert!(r.w.log.iter().any(|l| l.contains("ChooseAmmunitionFromClient: IndexOutOfRange")));

    // a plain player: no admin command runs
    let hp = r.w.players[a].player_info.health;
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("health 5".into()), Arg::Int(uid_a)]);
    r.frames(1);
    assert_eq!(r.w.players[a].player_info.health, hp);

    // an admin: health, a bad number (logged by the C# try), ss on player b, kick b
    r.w.players[a].user_info.as_mut().unwrap().permission = EPermission::Admin;
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("health 5".into()), Arg::Int(uid_a)]);
    r.frames(1);
    assert_eq!(r.w.players[a].player_info.health, 5.0);
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("health x".into()), Arg::Int(uid_a)]);
    r.frames(1);
    assert!(r.w.log.iter().any(|l| l.contains("FormatException")), "{:?}", r.w.log);
    r.sent_rpcs(peer2);
    let id_b = r.w.players[b].id();
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str(format!("ss {id_b}")), Arg::Int(uid_a)]);
    r.frames(1);
    let got = r.sent_rpcs(peer2);
    let nick_a = r.w.players[a].nick();
    assert!(got.iter().any(|(n, x)| n == "CaptureScreenFromServer" && x == &vec![Arg::Str(nick_a.clone()), Arg::Int(uid_a)]), "{got:?}");
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("nw_info".into()), Arg::Int(uid_a)]);
    r.frames(1);
    let got = r.sent_rpcs(CLIENT);
    let info = got.iter().find(|(n, _)| n == "InfoFromServer").expect("no InfoFromServer");
    let Arg::Bytes(t) = &info.1[0] else { panic!() };
    let t = String::from_utf8(t.clone()).unwrap();
    assert!(t.starts_with("server network view info:\n\nNetwork.connections:\n2 10.0.0.2"), "{t}");
    assert!(t.contains("\nUID 77 ID "), "{t}");
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str(format!("kick {id_b}")), Arg::Int(uid_a)]);
    r.frames(60);
    assert_eq!(r.w.game.as_ref().unwrap().server_net_players, vec![a]);
}
