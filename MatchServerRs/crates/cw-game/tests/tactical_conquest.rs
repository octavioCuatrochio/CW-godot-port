//! Phase 10 Tactical Conquest on `construction` (points 0..2 neutral, 3 = bear home base, 4 = USEC home base): six players
//! (3 bears, 3 USECs, so `TacticalPoint.canUpdate` is true) start the match. `InitTacticalPoint` sorts the points by number;
//! each team spawns at its home base by id (`SpawnFromClientAt`) and not at a point it does not hold; two bears in point 0
//! (`OnTriggerEnter`, which the port never delivers: the test calls the handler) capture it in 100 updates of 0.1 s; the
//! capture message goes out, the bears score a point every 3 s, can spawn there, and reaching `matchNeededPoints` ends
//! the match (bears win, `matchExpBonus`, the points cleared).
//!
//! The `GameModeInfo` numbers below are test values (the real ones come from the backend's game data).
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::globals::MODE_TACTICAL_CONQUEST;
use cw_game::level_physics::LevelPhysics;
use cw_game::objects::Scene;
use cw_game::tactical_conquest::point_state;
use cw_game::world::{Level, MatchState};
use cw_wire::{Arg, Message};

const MAP: &str = "construction";

fn level_and_scene() -> Option<(Level, Scene)> {
    let r = ConvertedRoot::resolve(None).filter(|r| r.maps_dir().is_dir())?;
    let mut l = Loader::new(r.clone()).ok()?;
    l.load_server_level(MAP).ok()?;
    let level = Level::from_world(MAP, &l.world);
    let physics = LevelPhysics::build(&l.world);
    let prefab = PlayerPrefab::from_world(&l.world, &r, &l.index).ok()?;
    let entities = cw_game::entities::EntityPrefabs::from_world(&l.world);
    Some((level, Scene { physics, prefab, entities }))
}

fn drain(r: &mut Rig) -> Vec<(i32, String, Vec<Arg>)> {
    let t = r.w.net.transport_mut().unwrap();
    std::mem::take(&mut t.sent).into_iter().filter_map(|(p, d, _)| match Message::decode(&d) { Ok(Message::Rpc { name, args, .. }) => Some((p, name, args)), _ => None }).collect()
}

#[test]
fn capture_a_point_on_construction() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    let mut r = Rig::with_level_mode(true, level, Some(scene), MODE_TACTICAL_CONQUEST);
    r.w.anti_cheat_server = false;
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: MAP.into(), modes: vec![(MODE_TACTICAL_CONQUEST, serde_json::json!({
        "matchRoundTime": 600, "matchResultTime": 30, "matchNeededPoints": 3 }))] }];

    // InitTacticalPoint: the active points sorted by NumberOfPoint, Start's Clear
    let pts = r.w.tactical_points();
    assert_eq!(pts.iter().map(|p| p.number_of_point).collect::<Vec<_>>(), vec![0, 1, 2, 3, 4]);
    assert_eq!(pts.iter().map(|p| p.point_state).collect::<Vec<_>>(),
        vec![point_state::NEUTRAL, point_state::NEUTRAL, point_state::NEUTRAL, point_state::BEAR_HOME_BASE, point_state::USEC_HOME_BASE]);

    let peers: Vec<i32> = (0..6).map(|i| CLIENT + i).collect();
    let mut views = Vec::new();
    for (i, &p) in peers.iter().enumerate() { views.push(if i == 0 { join(&mut r) } else { join_as(&mut r, p, 42 + i as i32) }); }
    for (i, (&p, &v)) in peers.iter().zip(&views).enumerate() {
        r.rpc(p, v, "StartLoadingFromClient", vec![]);
        r.rpc(p, v, "FinishedLoadingFromClient", vec![]);
        r.rpc(p, v, "ChooseTeamFromClient", vec![Arg::Int((i % 2) as i32)]);
        r.rpc(p, v, "ChooseAmmunitionFromClient", vec![Arg::Int(0), Arg::Int(0), Arg::Int(127), Arg::Bool(false), Arg::Bool(false), Arg::Str(String::new()), Arg::Str(String::new()), Arg::Int(0), Arg::Int(0)]);
    }
    for _ in 0..100 { if r.w.game.as_ref().unwrap().state == MatchState::RoundGoing { break; } r.frames(1); }
    assert_eq!(r.w.game.as_ref().unwrap().state, MatchState::RoundGoing, "{:?}", r.w.log);
    let keys = r.w.game.as_ref().unwrap().server_net_players.clone();
    let bears: Vec<_> = keys.iter().copied().filter(|&k| r.w.player(k).unwrap().is_bear()).collect();
    assert_eq!(bears.len(), 3);
    let (bear_peer, bear_view) = (peers[0], views[0]);
    let (usec_peer, usec_view) = (peers[1], views[1]);
    drain(&mut r);

    // no spawn at a point the team does not hold; then each team at its home base
    r.rpc(bear_peer, bear_view, "SpawnFromClientAt", vec![Arg::Int(4)]);
    r.rpc(usec_peer, usec_view, "SpawnFromClientAt", vec![Arg::Int(0)]);
    r.frames(1);
    assert!(!drain(&mut r).iter().any(|(_, n, _)| n == "SpawnFromServer"));
    for (p, v, id) in [(bear_peer, bear_view, 3), (usec_peer, usec_view, 4)] {
        r.rpc(p, v, "SpawnFromClientAt", vec![Arg::Int(id)]);
        r.frames(1);
        let sent = drain(&mut r);
        let sp = sent.iter().find(|(q, n, _)| *q == p && n == "SpawnFromServer").unwrap_or_else(|| panic!("no spawn at {id}: {:?}", r.w.log.iter().rev().take(5).collect::<Vec<_>>()));
        let Arg::Vec3(pos) = sp.2[1] else { panic!() };
        let base = r.w.tactical_points()[id as usize].pos;
        assert!((pos - base).magnitude() < 60.0, "spawned at {pos:?}, far from point {id} at {base:?}");
    }
    // `getSpawnPoint(isBear)` is null in this mode: BaseServerSpawn() throws
    r.rpc(peers[2], views[2], "SpawnFromClient", vec![]);
    r.frames(1);
    assert!(r.w.log.iter().any(|l| l.contains("exception: BaseServerSpawn")));

    // two live bears enter point 0
    let mut live_bears = Vec::new();
    for &(p, v) in &[(peers[0], views[0]), (peers[2], views[2])] {
        r.rpc(p, v, "SpawnFromClientAt", vec![Arg::Int(3)]);
        r.frames(1);
        let k = keys[peers.iter().position(|&q| q == p).unwrap()];
        assert!(r.w.player(k).unwrap().is_alive());
        live_bears.push(k);
    }
    for &k in &live_bears {
        let c = r.w.objs[&k].mover.controller;
        r.w.tactical_point_trigger_enter(0, c, k);
    }
    drain(&mut r);
    // the counts refresh once a second; the progress then grows 0.01 per update: 100 updates. `progressTime < time` is
    // strict, so with 0.05 s frames an update lands every 2 or 3 frames (0.1 s + float error), not every 2
    let mut captured_at = None;
    for f in 0..(15 * 20) {
        r.frames(1);
        if r.w.tactical_points()[0].point_state == point_state::BEAR_CAPTURED { captured_at = Some(f); break; }
    }
    let f = captured_at.unwrap_or_else(|| panic!("not captured: {:?}", r.w.tactical_points()[0]));
    assert!((200..=320).contains(&f), "captured after {f} frames");
    assert_eq!(r.w.tactical_points()[0].bear_in, 2);
    assert_eq!(r.w.tactical_points()[0].capture_progress, 1.0);
    let sent = drain(&mut r);
    assert!(sent.iter().any(|(_, n, args)| n == "GameEventMessageFromServer" && args.iter().any(|a| matches!(a, Arg::Str(s) if s == "POINT TUNNEL CAPTURED BY BEAR"))),
        "no capture message: {:?}", sent.iter().map(|x| (&x.1, &x.2)).collect::<Vec<_>>());

    // a dead bear can now spawn at point 0
    r.rpc(peers[4], views[4], "SpawnFromClientAt", vec![Arg::Int(0)]);
    r.frames(1);
    assert!(drain(&mut r).iter().any(|(q, n, _)| *q == peers[4] && n == "SpawnFromServer"));

    // a point every 3 s of game time: matchNeededPoints (3) ends the match within ~9 s
    drain(&mut r);
    for _ in 0..(10 * 20) { r.frames(1); if r.w.game.as_ref().unwrap().state == MatchState::MatchResult { break; } }
    assert_eq!(r.w.game.as_ref().unwrap().state, MatchState::MatchResult);
    // Phase 11: each player gets MatchEndFromServer(UTF8(MatchResultData.ToJSON())), keys in the C# Convert order
    let sent = drain(&mut r);
    let ends: Vec<&Vec<Arg>> = sent.iter().filter(|(_, n, _)| n == "MatchEndFromServer").map(|x| &x.2).collect();
    assert_eq!(ends.len(), peers.len(), "{:?}", r.w.log.iter().rev().take(10).collect::<Vec<_>>());
    let Arg::Bytes(b) = &ends[0][0] else { panic!("{:?}", ends[0]) };
    let json = String::from_utf8(b.clone()).unwrap();
    let v: serde_json::Value = serde_json::from_str(&json).unwrap_or_else(|e| panic!("{e}: {json}"));
    let keys_order: Vec<&str> = v.as_object().unwrap().keys().map(|k| k.as_str()).collect();
    assert_eq!(&keys_order[..8], &["oldXP", "newXP", "AchievementCR", "gainedCR", "XP_player_mult", "XP_map_mult", "CR_map_mult", "playerInfo"]);
    assert_eq!(*keys_order.last().unwrap(), "MpGained");
    assert_eq!(v["players"].as_array().unwrap().len(), peers.len());
    assert!(v["playerInfo"]["kd_string"].as_str().unwrap().contains('.'));
    let f = &r.w.game.as_ref().unwrap().flow;
    assert!(f.bear_win_count >= 3 && f.usec_win_count == 0, "{} {}", f.bear_win_count, f.usec_win_count);
    let bw = f.bear_win_count;
    for &k in &keys {
        let p = r.w.player(k).unwrap();
        // MatchEnd swaps the teams after AddExpForMatchEnd: the winners are USECs now
        let was_bear = !p.is_bear();
        assert_eq!(p.stats.as_ref().unwrap().is_winner, if was_bear { 1 } else { -1 });
        assert_eq!(p.match_exp_bonus, if was_bear { bw / 2 } else { 0 });
    }
    // MatchEnd clears the points: the captured one is neutral again
    assert_eq!(r.w.tactical_points()[0].point_state, point_state::NEUTRAL);
    assert_eq!(r.w.tactical_points()[3].point_state, point_state::BEAR_HOME_BASE);
}
