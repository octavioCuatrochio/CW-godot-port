//! Phase 12 bots: the quota (fill mode, join after a player), the bot's server player (InitBot: BotID, no profile, the
//! connected message), MakeRoomForHuman, the `bot_*` admin commands, and on bay7 a bot that spawns, bakes the navmesh
//! and walks.
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_game::objects::Scene;
use cw_game::userinfo::EPermission;
use cw_game::world::Level;
use cw_wire::Arg;

const BOT_ID: i32 = -999;

fn bots(r: &Rig) -> Vec<cw_game::player::PlayerKey> {
    r.w.game.as_ref().unwrap().server_net_players.iter().copied().filter(|&k| r.w.players[k].is_bot).collect()
}

#[test]
fn quota_admin_and_room_for_humans() {
    let mut r = Rig::new(true);
    r.w.bots.settings.quota = 3;
    // no human: no bots (join after player)
    r.frames(100);
    assert!(bots(&r).is_empty());
    let sv = join(&mut r);
    r.rpc(CLIENT, sv, "StartLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "FinishedLoadingFromClient", vec![]);
    // fill mode: quota 3 - 1 human = 2 bots, one per second
    r.frames(120);
    let b = bots(&r);
    assert_eq!(b.len(), 2, "{:?}", r.w.log);
    for &k in &b {
        let p = &r.w.players[k];
        assert!(p.player_info.nick.starts_with("BOT "), "{}", p.player_info.nick);
        assert_eq!((p.player_info.user_id, p.user_id()), (BOT_ID, BOT_ID));
        assert_eq!(p.player_info.loading, 100);
        assert!(p.network_player.map(|n| n.is_virtual()).unwrap_or(false));
    }
    assert!(r.w.log.iter().any(|l| l.contains("[bots] BOT ") && l.contains(" joined (normal)")), "{:?}", r.w.log);
    let got = r.sent_rpcs(CLIENT);
    assert!(got.iter().any(|(n, a)| n == "GameEventMessageFromServer" && matches!(&a[0], Arg::Str(s) if s.starts_with("BOT "))), "{got:?}");

    // admin: bot_add raises the quota, bot_remove all clears it
    let k = r.w.game.as_ref().unwrap().server_net_players.iter().copied().find(|&k| !r.w.players[k].is_bot).unwrap();
    r.w.players[k].user_info.as_mut().unwrap().permission = EPermission::Admin;
    let uid = r.w.players[k].user_id();
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("bot_add hard".into()), Arg::Int(uid)]);
    r.frames(1);
    assert_eq!(bots(&r).len(), 3);
    assert_eq!(r.w.bots.settings.quota, 4);
    assert!(r.w.log.iter().any(|l| l.contains(" joined (hard)")));
    r.rpc(CLIENT, sv, "AdminCommandFromClient", vec![Arg::Str("bot_remove all".into()), Arg::Int(uid)]);
    r.frames(1);
    assert!(bots(&r).is_empty());
    assert_eq!(r.w.bots.count(), 0);
    assert_eq!(r.w.bots.settings.quota, 0);
    let got = r.sent_rpcs(CLIENT);
    assert!(got.iter().any(|(n, a)| n == "InfoFromServer" && matches!(&a[0], Arg::Bytes(s) if String::from_utf8_lossy(s).contains("all bots removed"))), "{got:?}");
    // the removed bots' pool items are free again
    assert!(r.w.players.iter().filter(|p| p.is_bot && p.active).count() == 0);
}

fn level_and_scene() -> Option<(Level, Scene)> {
    let r = ConvertedRoot::resolve(None).filter(|r| r.maps_dir().is_dir())?;
    let mut l = Loader::new(r.clone()).ok()?;
    l.load_server_level("bay7").ok()?;
    let level = Level::from_world("bay7", &l.world);
    let physics = LevelPhysics::build(&l.world);
    let prefab = PlayerPrefab::from_world(&l.world, &r, &l.index).ok()?;
    let entities = cw_game::entities::EntityPrefabs::from_world(&l.world);
    Some((level, Scene { physics, prefab, entities }))
}

#[test]
fn bot_spawns_bakes_and_walks() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    assert!(!scene.physics.nav_colliders.is_empty());
    let mut r = Rig::with_level(true, level, Some(scene));
    // a real match (the test globals have no map table: 0 needed points would end it at once); the idle test client
    // sends no state packets, so the anti-cheat drop is off
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: "bay7".into(), modes: vec![(cw_game::globals::MODE_DEATHMATCH, serde_json::json!({
        "matchRoundTime": 600, "matchResultTime": 30, "matchNeededPoints": 100 }))] }];
    r.w.anti_cheat_server = false;
    r.w.bots.settings.quota = 2;
    let sv = join(&mut r);
    r.rpc(CLIENT, sv, "StartLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "FinishedLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "ChooseTeamFromClient", vec![Arg::Int(0)]);
    r.frames(80);
    let b = bots(&r);
    assert_eq!(b.len(), 1, "{:?}", r.w.log);
    let k = b[0];
    // the navmesh bakes on its own thread: wait (real time) for the answer
    let t0 = std::time::Instant::now();
    while !r.w.bots.nav.ready() && t0.elapsed().as_secs() < 120 {
        std::thread::sleep(std::time::Duration::from_millis(50));
        r.frames(1);
    }
    for l in r.w.log.iter().filter(|l| l.contains("[bots]")) { eprintln!("{l}"); }
    assert!(r.w.bots.nav.ready(), "no navmesh");
    assert!(r.w.log.iter().any(|l| l.contains("navmesh baked:")));
    assert!(!r.w.bots.nav.spots().is_empty());
    // the bot chose a team, a loadout and spawned
    let t0 = std::time::Instant::now();
    while !r.w.players[k].is_alive() && t0.elapsed().as_secs() < 20 { r.frames(1); }
    assert!(r.w.players[k].is_alive(), "bot never spawned: {:?}", r.w.log);
    assert!(!r.w.players[k].is_spectactor());
    let p0 = r.w.player_position(k);
    // 10 s of play: it goes somewhere
    let mut far = 0.0f32;
    for _ in 0..200 {
        r.frames(1);
        if r.w.players[k].is_alive() { let p = r.w.player_position(k); far = far.max(cw_math::Vector3::new(p.x - p0.x, 0.0, p.z - p0.z).magnitude()); }
    }
    eprintln!("bot moved up to {far} m from {p0:?}");
    assert!(far > 3.0, "the bot did not move ({far} m)");
}
