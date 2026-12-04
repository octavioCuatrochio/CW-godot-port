//! Phase 9 entities on bay7: a DeathMatch player throws a grenade. The `server_grenade` pool item joins `serverEntities`,
//! its rigid body falls under Godot's 60 Hz physics ticks, the state packets carry it, and 3 s later it explodes
//! (`ExplosionFromServer` to everyone) and leaves the list.
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::entities::entity_type;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::ukey;
use cw_game::objects::Scene;
use cw_game::world::{Level, MatchState};
use cw_wire::serializables::PlayerCmd;
use cw_wire::{Arg, CwNetworkSerializable, ENetworkStream, Message, NetViewId, UpdateType};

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

fn weapons_json() -> Option<String> {
    let p = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../../../_tools/lang_es/WeaponsEn.json");
    std::fs::read_to_string(p).ok()
}

fn state_packet(cmds: &[PlayerCmd]) -> Vec<u8> {
    let mut s = ENetworkStream::new_writer(UpdateType::Update);
    let mut v: i16 = 2;
    s.ser_short(&mut v);
    let mut n = cmds.len() as i32;
    s.ser_int(&mut n);
    for c in cmds { let mut c = c.clone(); c.serialize(&mut s).unwrap(); }
    let mut state = 2 << 5;
    s.ser_int(&mut state);
    s.into_written()
}

fn drain(r: &mut Rig) -> Vec<(i32, String, Vec<Arg>)> {
    let t = r.w.net.transport_mut().unwrap();
    std::mem::take(&mut t.sent).into_iter().filter_map(|(p, d, _)| match Message::decode(&d) { Ok(Message::Rpc { name, args, .. }) => Some((p, name, args)), _ => None }).collect()
}

#[test]
fn grenade_flies_and_explodes_on_bay7() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    let Some(wj) = weapons_json() else { eprintln!("skipped: no weapons table"); return };
    if scene.entities.grenade.is_none() { panic!("no server_grenade prefab in server_add"); }
    let mut r = Rig::with_level(true, level, Some(scene));
    r.w.globals.read_weapons(&wj).unwrap();
    r.w.anti_cheat_server = false;
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: "bay7".into(), modes: vec![(cw_game::globals::MODE_DEATHMATCH, serde_json::json!({"matchRoundTime": 600, "matchNeededPoints": 1000}))] }];
    assert_eq!(r.w.grenade_pool.items.len(), cw_game::entities::SERVER_GRENADE_POOL_SIZE);
    let (a, b) = (CLIENT, 3);
    let va = join(&mut r);
    let vb = join_as(&mut r, b, 43);
    for (p, v) in [(a, va), (b, vb)] {
        r.rpc(p, v, "StartLoadingFromClient", vec![]);
        r.rpc(p, v, "FinishedLoadingFromClient", vec![]);
        r.rpc(p, v, "ChooseTeamFromClient", vec![Arg::Int(0)]);
        r.rpc(p, v, "ChooseAmmunitionFromClient", vec![Arg::Int(0), Arg::Int(0), Arg::Int(127), Arg::Bool(false), Arg::Bool(false), Arg::Str(String::new()), Arg::Str(String::new()), Arg::Int(0), Arg::Int(0)]);
    }
    for _ in 0..600 { if r.w.game.as_ref().unwrap().state == MatchState::RoundGoing { break; } r.frames(1); }
    assert_eq!(r.w.game.as_ref().unwrap().state, MatchState::RoundGoing, "{:?}", r.w.log);
    for (p, v) in [(a, va), (b, vb)] { r.rpc(p, v, "SpawnFromClient", vec![]); }
    r.frames(2);
    let keys = r.w.game.as_ref().unwrap().server_net_players.clone();
    let ka = keys[0];
    assert!(r.w.player(ka).unwrap().is_alive(), "{:?}", r.w.log);
    let mut numbers = [0i32; 2];
    let mut step = |r: &mut Rig, numbers: &mut [i32; 2], buttons_a: i32| {
        for (i, p) in [a, b].into_iter().enumerate() {
            let cmds: Vec<PlayerCmd> = (0..3).map(|j| {
                numbers[i] += 1;
                PlayerCmd { number: numbers[i], buttons: if i == 0 && j == 0 { buttons_a } else { 0 }, ..Default::default() }
            }).collect();
            r.send(p, Message::State { sender: p, view: NetViewId { id: 1, owner: p, scene: false }, time: 0.0, reliable: false, payload: state_packet(&cmds) });
        }
        r.frames(1);
    };
    for _ in 0..30 { step(&mut r, &mut numbers, 0); }
    // one grenade in A's ammunition
    let sa = r.w.objs[&ka].slot;
    r.w.player_pool.items[sa].ammo.state.grenade_count = 1;
    drain(&mut r);
    step(&mut r, &mut numbers, ukey::GRENADE);
    // the commands queue up (the balancer runs them over the next fixed steps)
    for _ in 0..5 { if r.w.player_pool.items[sa].ammo.state.grenade_count == 0 { break; } step(&mut r, &mut numbers, 0); }
    assert_eq!(r.w.player_pool.items[sa].ammo.state.grenade_count, 0, "the grenade was not thrown: {:?}", r.w.log.iter().rev().take(10).collect::<Vec<_>>());
    // `GrenadeLaunch` is invoked with no delay: it runs on the next ammunition tick
    let mut ent = None;
    for _ in 0..5 {
        let list = r.w.server_entities();
        if let Some(&e) = list.first() { ent = Some(e); break; }
        step(&mut r, &mut numbers, 0);
    }
    let e = ent.unwrap_or_else(|| panic!("no entity: {:?}", r.w.log.iter().rev().take(10).collect::<Vec<_>>()));
    let st = r.w.entity_state(e).clone();
    assert_eq!(st.type_, entity_type::GRENADE);
    assert_eq!(st.player_id, r.w.player(ka).unwrap().id());
    let p0 = r.w.entity_position(e);
    // half a second of flight: the simulated body moved the transform
    for _ in 0..10 { step(&mut r, &mut numbers, 0); }
    let p1 = r.w.entity_position(e);
    assert!((p1 - p0).magnitude() > 0.1, "the grenade did not move: {p0:?} -> {p1:?}");
    // thrown at the feet (pitch 0 looks down): it comes to rest on the ground instead of falling through it
    for _ in 0..20 { step(&mut r, &mut numbers, 0); }
    let p2 = r.w.entity_position(e);
    assert!(p2.y > p0.y - 2.0, "the grenade fell through the ground: {p0:?} -> {p2:?}");
    // CallLateUpdate copies the transform into the state before SyncAll reads the body back: the state is one frame behind
    let prev = r.w.entity_position(e);
    step(&mut r, &mut numbers, 0);
    assert_eq!(r.w.entity_state(e).pos, prev);
    // the explosion 3 s (real time) after Init
    let mut exploded = false;
    for _ in 0..80 {
        step(&mut r, &mut numbers, 0);
        if drain(&mut r).iter().any(|(_, n, _)| n == "ExplosionFromServer") { exploded = true; break; }
    }
    assert!(exploded, "no explosion: {:?}", r.w.log.iter().rev().take(10).collect::<Vec<_>>());
    assert!(r.w.server_entities().is_empty());
    assert!(!r.w.grenade_pool.active.iter().any(|a| *a), "the pool item was not despawned");
}
