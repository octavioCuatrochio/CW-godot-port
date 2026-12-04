//! Phase 7 join flow, end to end on a fake transport and a fake MasterServer: connect, host data, OpenConnectionSecure,
//! verify -> profile -> mastering, OpenConnectionFinished, loading, team choice, chat, quit (save, QuitFromServer, close).
mod common;
use common::*;
use cw_enet::NetEvent;
use cw_game::world::PEER_VIEW;
use cw_wire::Arg;

#[test]
fn join_load_chat_and_quit() {
    let mut r = Rig::new(true);
    assert!(r.calls.borrow().iter().any(|c| c == "register 27015"));
    let sv = join(&mut r);
    assert_eq!(r.calls.borrow().iter().filter(|c| !c.starts_with("register") && !c.starts_with("heartbeat")).cloned().collect::<Vec<_>>(),
               vec!["verify 42 h42", "profile 42", "mastering 42"]);
    let k = r.w.game.as_ref().unwrap().server_net_players[0];
    let p = r.w.player(k).unwrap();
    assert_eq!((p.player_info.nick.as_str(), p.player_info.nick_color.as_str(), p.player_info.camouflages.as_str()), ("Bob", "#ff0000", r#"{"0":0,"1":7,"2":0,"3":0,"4":0}"#));
    assert_eq!(p.player_info.buffs & 256, 0);
    // loading: ToClient is held back until FinishedLoadingFromClient
    r.rpc(CLIENT, sv, "StartLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "ChooseTeamFromClient", vec![Arg::Int(0)]);
    r.frames(1);
    assert!(r.sent_rpcs(CLIENT).is_empty());
    r.rpc(CLIENT, sv, "FinishedLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "ChooseTeamFromClient", vec![Arg::Int(1)]);
    r.rpc(CLIENT, sv, "ChatFromClient", vec![Arg::Str("hi".into()), Arg::Int(0)]);
    r.frames(1);
    let got = r.sent_rpcs(CLIENT);
    assert_eq!(got[0], ("ChooseTeamFromServer".to_string(), vec![Arg::Int(1)]));
    // DM is not a team game: the enemy message goes to everybody, "(to all,is dead)" while dead
    assert_eq!(got[1], ("ChatFromServer".to_string(), vec![Arg::Int(0), Arg::Str("Bob(to all,is dead)".into()), Arg::Int(0), Arg::Str("hi".into())]));
    // quit: save (community: the not-due branch), QuitFromServer, then after 2 s + 0.1 s real time the connection is closed
    r.rpc(CLIENT, sv, "QuitFromClient", vec![Arg::Str("Player is left the game".into())]);
    r.frames(2);
    let got: Vec<String> = r.sent_rpcs(CLIENT).into_iter().map(|g| g.0).collect();
    assert_eq!(got, vec!["UpdateInfo", "QuitFromServer"]);
    r.frames(50);
    assert_eq!(r.w.net.transport().unwrap().disconnected, vec![CLIENT]);
    assert!(r.w.game.as_ref().unwrap().server_net_players.is_empty());
    assert!(!r.w.player(k).unwrap().active);
    assert!(r.w.game.as_ref().unwrap().slot_groups_free() == 30);
}

#[test]
fn wrong_hash_is_refused() {
    let mut r = Rig::new(false);
    r.w.net.transport_mut().unwrap().incoming.push(NetEvent::Connected(CLIENT));
    r.frames(1);
    r.rpc(CLIENT, PEER_VIEW, "OpenConnectionSecure", vec![Arg::Int(0), Arg::Str("1.0".into()), Arg::Str("".into()), Arg::Int(42), Arg::Str("bad".into()), Arg::View(client_view()), Arg::MessageInfo]);
    r.frames(5);
    let got = r.sent_rpcs(CLIENT);
    assert_eq!(got, vec![("OpenConnectionFailed".to_string(), vec![Arg::Str("Connection refused".into())])], "{:?}", r.w.log);
    assert!(!r.calls.borrow().iter().any(|c| c.starts_with("profile")));
    r.frames(50);
    assert_eq!(r.w.net.transport().unwrap().disconnected, vec![CLIENT]);
}

#[test]
fn version_mismatch_is_refused_and_closed() {
    let mut r = Rig::new(true);
    r.w.net.transport_mut().unwrap().incoming.push(NetEvent::Connected(CLIENT));
    r.frames(1);
    r.rpc(CLIENT, PEER_VIEW, "OpenConnectionSecure", vec![Arg::Int(0), Arg::Str("0.9".into()), Arg::Str("".into()), Arg::Int(42), Arg::Str("h".into()), Arg::View(client_view()), Arg::MessageInfo]);
    r.frames(1);
    let got = r.sent_rpcs(CLIENT);
    assert_eq!(got[0].0, "OpenConnectionFailed");
    assert!(r.w.net.transport().unwrap().disconnected.is_empty());
    r.frames(12); // CloseConnection after 0.5 s real time
    assert_eq!(r.w.net.transport().unwrap().disconnected, vec![CLIENT]);
    assert!(r.calls.borrow().iter().all(|c| !c.starts_with("verify")));
}
