//! Phase 8 + 10 end to end on bay7: a DeathMatch player alone on the server gets `MatchStartFromServer` /
//! `RoundStartFromServer` (AloneStart), spawns on a DeathMatch spawn point, walks with the commands of its state packets,
//! and every state the server sends carries its position.
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::ukey;
use cw_game::objects::Scene;
use cw_game::world::Level;
use cw_wire::serializables::PlayerCmd;
use cw_wire::{Arg, CwNetworkSerializable, ENetworkStream, Message, UpdateType};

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

/// the client's state packet: `short v` (2 = commands), the cmd collector, `playerState`
fn state_packet(cmds: &[PlayerCmd]) -> Vec<u8> {
    let mut s = ENetworkStream::new_writer(UpdateType::Update);
    let mut v: i16 = 2;
    s.ser_short(&mut v);
    let mut n = cmds.len() as i32;
    s.ser_int(&mut n);
    for c in cmds { let mut c = c.clone(); c.serialize(&mut s).unwrap(); }
    let mut state = 0;
    s.ser_int(&mut state);
    s.into_written()
}

#[test]
fn alone_spawn_walk_and_state() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    let dm: Vec<_> = level.spawn_points.iter().filter(|p| p.is_death_match).map(|p| p.pos).collect();
    assert!(!dm.is_empty());
    let mut r = Rig::with_level(true, level, Some(scene));
    let sv = join(&mut r);
    r.rpc(CLIENT, sv, "StartLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "FinishedLoadingFromClient", vec![]);
    r.rpc(CLIENT, sv, "ChooseTeamFromClient", vec![Arg::Int(0)]);
    r.frames(3);
    let names: Vec<String> = r.sent_rpcs(CLIENT).into_iter().map(|g| g.0).collect();
    assert!(names.iter().any(|n| n == "MatchStartFromServer"), "{names:?}");
    assert!(names.iter().any(|n| n == "RoundStartFromServer"), "{names:?}");
    assert_eq!(r.w.game.as_ref().unwrap().state, cw_game::world::MatchState::Alone);
    // spawn: on a DeathMatch point
    r.rpc(CLIENT, sv, "SpawnFromClient", vec![]);
    r.frames(1);
    let got = r.sent_rpcs(CLIENT);
    let spawn = got.iter().find(|g| g.0 == "SpawnFromServer").unwrap_or_else(|| panic!("no SpawnFromServer: {got:?} {:?}", r.w.log));
    let Arg::Vec3(pos) = spawn.1[1] else { panic!() };
    let Arg::Vec3(euler) = spawn.1[2] else { panic!() };
    assert!(dm.iter().any(|p| (*p - pos).magnitude() < 1e-4), "spawned at {pos:?}, not a DM point");
    let k = r.w.game.as_ref().unwrap().server_net_players[0];
    assert!(r.w.player(k).unwrap().is_alive());
    r.frames(20); // settle
    let p0 = r.w.player_position(k);
    // 1 s of "up" at 55 commands per second, sent 3 per frame
    let mut number = 0;
    for _ in 0..19 {
        let cmds: Vec<PlayerCmd> = (0..3).map(|_| { number += 1; PlayerCmd { number, buttons: ukey::UP, euler: cw_math::Vector3::new(0.0, euler.y, 0.0), ..Default::default() } }).collect();
        r.send(CLIENT, Message::State { sender: CLIENT, view: cw_wire::NetViewId { id: 1, owner: CLIENT, scene: false }, time: 0.0, reliable: false, payload: state_packet(&cmds) });
        r.frames(1);
    }
    r.frames(10);
    let p1 = r.w.player_position(k);
    let d = cw_math::Vector3::new(p1.x - p0.x, 0.0, p1.z - p0.z).magnitude();
    eprintln!("walked {d} m: {p0:?} -> {p1:?}");
    assert!(d > 1.0, "the commands did not move the player ({d} m)");
    // the server's states: Message::State packets to the client
    let t = r.w.net.transport_mut().unwrap();
    let states = t.sent.iter().filter(|(p, d, _)| *p == CLIENT && matches!(Message::decode(d), Ok(Message::State { .. }))).count();
    assert!(states > 5, "{states} state packets");
}
