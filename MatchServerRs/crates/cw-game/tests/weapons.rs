//! Phase 9 end to end on bay7: two DeathMatch players spawn with the real weapons table (`_tools/lang_es/WeaponsEn.json`);
//! the shooter aims at the other through its commands and fires its pistol until the target dies. Checks the pool items, the
//! ammunition state on spawn, `PlayHit`, the clip count, `KillFromServer` / `KillInfoFromServer` and the kill counters.
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::ukey;
use cw_game::objects::Scene;
use cw_game::world::Level;
use cw_math::{Quaternion, Vector3};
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
    // playerState: equiped (secondary = 2) << 5, not aiming
    let mut state = 2 << 5;
    s.ser_int(&mut state);
    s.into_written()
}

/// every RPC sent since the last call, by peer
fn drain(r: &mut Rig) -> Vec<(i32, String, Vec<Arg>)> {
    let t = r.w.net.transport_mut().unwrap();
    std::mem::take(&mut t.sent).into_iter().filter_map(|(p, d, _)| match Message::decode(&d) { Ok(Message::Rpc { name, args, .. }) => Some((p, name, args)), _ => None }).collect()
}

/// the `euler` whose shot direction `Quaternion.Euler(x + 90, y, 0) * forward` points along `dir`
fn aim_euler(dir: Vector3) -> Vector3 {
    let d = dir.normalized();
    let score = |x: f32, y: f32| Vector3::dot(Quaternion::euler(x + 90.0, y, 0.0) * Vector3::new(0.0, 0.0, 1.0), d);
    let (mut bx, mut by, mut best) = (0.0f32, 0.0f32, -2.0f32);
    for xi in -180..180 { for yi in 0..360 { let s = score(xi as f32, yi as f32); if s > best { best = s; bx = xi as f32; by = yi as f32; } } }
    let mut step = 0.5f32;
    for _ in 0..12 {
        for (dx, dy) in [(step, 0.0), (-step, 0.0), (0.0, step), (0.0, -step)] {
            let s = score(bx + dx, by + dy);
            if s > best { best = s; bx += dx; by += dy; }
        }
        step *= 0.5;
    }
    assert!(best > 0.9999, "aim search failed: {best}");
    Vector3::new(bx, by, 0.0)
}

#[test]
fn pistol_kills_on_bay7() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    let Some(wj) = weapons_json() else { eprintln!("skipped: no weapons table"); return };
    let mut r = Rig::with_level(true, level, Some(scene));
    r.w.globals.read_weapons(&wj).unwrap();
    // the test clients send no anti-cheat trailer
    r.w.anti_cheat_server = false;
    // bay7's DeathMatch: a 10 minute round, 1000 points to win (the test has no maps table otherwise: 0 points end the match)
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: "bay7".into(), modes: vec![(cw_game::globals::MODE_DEATHMATCH, serde_json::json!({"matchRoundTime": 600, "matchNeededPoints": 1000}))] }];
    assert_eq!(r.w.player_pool.items.len(), 32);
    let (a, b) = (CLIENT, 3);
    let va = join(&mut r);
    let vb = join_as(&mut r, b, 43);
    for (p, v) in [(a, va), (b, vb)] {
        r.rpc(p, v, "StartLoadingFromClient", vec![]);
        r.rpc(p, v, "FinishedLoadingFromClient", vec![]);
        r.rpc(p, v, "ChooseTeamFromClient", vec![Arg::Int(0)]);
        // secondary PM (index 0), no primary
        r.rpc(p, v, "ChooseAmmunitionFromClient", vec![Arg::Int(0), Arg::Int(0), Arg::Int(127), Arg::Bool(false), Arg::Bool(false), Arg::Str(String::new()), Arg::Str(String::new()), Arg::Int(0), Arg::Int(0)]);
    }
    r.frames(3);
    // the second player starts the match: wait for the round
    for _ in 0..600 { if r.w.game.as_ref().unwrap().state == cw_game::world::MatchState::RoundGoing { break; } r.frames(1); }
    assert_eq!(r.w.game.as_ref().unwrap().state, cw_game::world::MatchState::RoundGoing, "{:?}", r.w.log);
    for (p, v) in [(a, va), (b, vb)] { r.rpc(p, v, "SpawnFromClient", vec![]); }
    r.frames(2);
    let keys = r.w.game.as_ref().unwrap().server_net_players.clone();
    assert_eq!(keys.len(), 2);
    let (ka, kb) = (keys[0], keys[1]);
    for &k in &keys { assert!(r.w.player(k).unwrap().is_alive(), "not alive: {:?}", r.w.log); }
    // the ammunition: PM in the secondary slot, equiped, a full clip
    let sa = r.w.objs[&ka].slot;
    let wa = r.w.player_pool.items[sa].ammo.c_secondary.expect("no secondary weapon");
    assert!(r.w.player_pool.items[sa].ammo.c_primary.is_none());
    assert_eq!(r.w.player_pool.items[sa].ammo.state.equiped, 2);
    let mag = r.w.weapon_pool.items[wa].mag_size;
    assert!(mag > 0);
    assert_eq!(r.w.weapon_pool.items[wa].state.clips, mag);
    assert_eq!(r.w.player_pool.items[r.w.objs[&kb].slot].dx_player, Some(kb));
    // both players stand still (commands without buttons) and settle on the ground
    let mut numbers = [0i32; 2];
    let mut idle = |r: &mut Rig, frames: usize, numbers: &mut [i32; 2]| {
        for _ in 0..frames {
            for (i, p) in [a, b].into_iter().enumerate() {
                let cmds: Vec<PlayerCmd> = (0..3).map(|_| { numbers[i] += 1; PlayerCmd { number: numbers[i], ..Default::default() } }).collect();
                r.send(p, Message::State { sender: p, view: NetViewId { id: 1, owner: p, scene: false }, time: 0.0, reliable: false, payload: state_packet(&cmds) });
            }
            r.frames(1);
        }
    };
    idle(&mut r, 30, &mut numbers);
    // put B 4 m in front of A (on A's spawn: free space)
    let pa = r.w.player_position(ka);
    {
        let sc = r.w.scene.as_mut().unwrap();
        let ob = r.w.objs.get_mut(&kb).unwrap();
        ob.mover.set_position(&mut sc.physics, &mut ob.obj, Vector3::new(pa.x + 4.0, pa.y, pa.z));
    }
    idle(&mut r, 30, &mut numbers); // settle, the hit history fills, `AfterOutIdle` passes
    drain(&mut r);
    let h0 = r.w.player(kb).unwrap().player_info.health;
    // aim at B's chest from A's camera
    let mut number = numbers[0];
    let mut killed = false;
    let mut hits = 0;
    let view_a = NetViewId { id: 1, owner: a, scene: false };
    for _shot in 0..40 {
        if !r.w.player(kb).unwrap().is_alive() { killed = true; break; }
        let cam = { let o = r.w.objs.get_mut(&ka).unwrap(); let c = o.obj.root_camera.unwrap(); o.obj.rig.position(c) };
        let pb = r.w.player_position(kb);
        let target = Vector3::new(pb.x, pb.y + 0.5, pb.z);
        let euler = aim_euler(target - cam);
        // the client's 55 commands per second, 3 per frame (the ammunition ticks once per command); fire is single shot: pressed
        // in the first command of the shot only. ~0.5 s per shot covers the fire delay (and lets a reload run).
        for f in 0..10 {
            let cmds: Vec<PlayerCmd> = (0..3).map(|i| {
                number += 1;
                PlayerCmd { number, buttons: if f == 0 && i == 0 { ukey::FIRE } else { 0 }, euler, ..Default::default() }
            }).collect();
            r.send(a, Message::State { sender: a, view: view_a, time: 0.0, reliable: false, payload: state_packet(&cmds) });
            let cb: Vec<PlayerCmd> = (0..3).map(|_| { numbers[1] += 1; PlayerCmd { number: numbers[1], ..Default::default() } }).collect();
            r.send(b, Message::State { sender: b, view: NetViewId { id: 1, owner: b, scene: false }, time: 0.0, reliable: false, payload: state_packet(&cb) });
            r.frames(1);
        }
        let got = drain(&mut r);
        let n = got.iter().filter(|(p, n, _)| *p == a && n == "PlayHit").count();
        hits += n;
        if got.iter().any(|(p, n, _)| *p == b && n == "KillFromServer") {
            assert!(got.iter().any(|(p, n, _)| *p == a && n == "KillInfoFromServer"));
            // Phase 11: Stats.Kill's experience, the weapon mastering share and the kill contract (the rig's easy one counts kills)
            assert!(got.iter().any(|(p, n, _)| *p == a && n == "ExpFromServer"), "{:?}", got.iter().map(|g| &g.1).collect::<Vec<_>>());
            assert!(got.iter().any(|(p, n, _)| *p == a && n == "MasteringExpFromServer"));
            assert!(got.iter().any(|(p, n, args)| *p == a && n == "RaiseContractFromServer" && args.first() == Some(&cw_wire::Arg::Int(0))));
            killed = true;
            break;
        }
    }
    let ammo_used = mag - r.w.weapon_pool.items[wa].state.clips;
    eprintln!("hits {hits}, shots {ammo_used}, B health {h0} -> {}", r.w.player(kb).unwrap().player_info.health);
    assert!(hits > 0, "no hit: log {:?}", r.w.log.iter().rev().take(20).collect::<Vec<_>>());
    assert!(ammo_used > 0);
    assert!(killed, "B survived {hits} hits: log {:?}", r.w.log.iter().rev().take(20).collect::<Vec<_>>());
    let st_a = r.w.player(ka).unwrap().stats.clone().unwrap();
    let st_b = r.w.player(kb).unwrap().stats.clone().unwrap();
    assert_eq!(st_a.kills, 1);
    assert_eq!(st_b.deaths, 1);
    assert_eq!(st_a.weapon_kills[0], 1);
    assert!(st_a.total_hits >= 1 && st_a.total_ammo >= 1);
    assert!(!r.w.objs.contains_key(&kb));
}
