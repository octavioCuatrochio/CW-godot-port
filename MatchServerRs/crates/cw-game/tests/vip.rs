//! Phase 10 VIP in Team Elimination on carpound: four players (2 bears, 2 USECs, so `g_VIPRequiredPlayers` is met). The first
//! one to spawn becomes the VIP (`CanSpawnAsVIP`): 1000 health, `youreVIP` to it, `viponsite` to everyone, the team / enemy
//! messages to the others, the `VIP` buff every LateUpdate; a teammate within 15 m gets `defender`, an enemy does not.
//! When the VIP dies (`DespawnVIP`) the next VIP must come from the other team (`bearVIP`).
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::globals::MODE_TEAM_ELIMINATION;
use cw_game::level_physics::LevelPhysics;
use cw_game::modes::{BUFF_DEFENDER, RADIO_VIP_ON_SITE, RADIO_YOURE_VIP};
use cw_game::movement::buffs;
use cw_game::objects::Scene;
use cw_game::player::PlayerKey;
use cw_game::world::{Level, MatchState};
use cw_math::Vector3;
use cw_wire::{Arg, Message, NetViewId};

const MAP: &str = "carpound";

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

fn spawn(r: &mut Rig, p: i32, v: NetViewId, k: PlayerKey) {
    r.w.players[k].respawn_time = i32::MIN / 2; // `_respawnTime - serverUtc < 0`
    r.rpc(p, v, "SpawnFromClient", vec![]);
    r.frames(1);
    assert!(r.w.player(k).unwrap().is_alive(), "{p} did not spawn: {:?}", r.w.log.iter().rev().take(5).collect::<Vec<_>>());
}

fn teleport(r: &mut Rig, k: PlayerKey, pos: Vector3) {
    let sc = r.w.scene.as_mut().unwrap();
    let o = r.w.objs.get_mut(&k).unwrap();
    o.mover.set_position(&mut sc.physics, &mut o.obj, pos);
}

#[test]
fn vip_in_team_elimination_on_carpound() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    let mut r = Rig::with_level_mode(true, level, Some(scene), MODE_TEAM_ELIMINATION);
    r.w.anti_cheat_server = false;
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: MAP.into(), modes: vec![(MODE_TEAM_ELIMINATION, serde_json::json!({
        "matchRoundTime": 600, "matchResultTime": 30, "matchNeededTeamKills": 50 }))] }];
    let peers: Vec<i32> = (0..4).map(|i| CLIENT + i).collect();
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
    // peers[0], [2] bears; [1], [3] USECs
    assert!(r.w.player(keys[0]).unwrap().is_bear() && !r.w.player(keys[1]).unwrap().is_bear());
    drain(&mut r);

    // the first spawn: the VIP
    spawn(&mut r, peers[0], views[0], keys[0]);
    assert_eq!(r.w.game.as_ref().unwrap().vip, Some(keys[0]));
    let p0 = r.w.player(keys[0]).unwrap();
    assert!(p0.vip);
    assert!(p0.player_info.buffs & buffs::VIP != 0, "the LateUpdate sets the VIP buff");
    let sent = drain(&mut r);
    let radio = |who: i32, v: i32| sent.iter().filter(|(q, n, a)| *q == who && n == "RadioFromServer" && a.first() == Some(&Arg::Int(v))).count();
    assert_eq!(radio(peers[0], RADIO_YOURE_VIP), 1);
    for &p in &peers { assert_eq!(radio(p, RADIO_VIP_ON_SITE), 1); }
    let msg = |who: i32| sent.iter().find(|(q, n, _)| *q == who && n == "GameEventMessageFromServer").map(|x| x.2[2].clone());
    assert_eq!(msg(peers[0]), None);
    assert_eq!(msg(peers[2]), Some(Arg::Str("There is a VIP in yout team. Protect him at all costs!".into())));
    assert_eq!(msg(peers[1]), Some(Arg::Str("Enemy team has a VIP. Kill him!".into())));
    // the VIP spawned with 1000 health (RevivePlayer before the object)
    assert!(r.w.player(keys[0]).unwrap().player_info.health > 999.0);

    // the others are not VIPs; a teammate within 15 m is a defender, an enemy is not
    for i in 1..4 { spawn(&mut r, peers[i], views[i], keys[i]); assert!(!r.w.player(keys[i]).unwrap().vip); }
    let vp = r.w.player_position(keys[0]);
    teleport(&mut r, keys[2], vp + Vector3::new(3.0, 0.5, 0.0));
    teleport(&mut r, keys[1], vp + Vector3::new(-3.0, 0.5, 0.0));
    r.frames(2);
    assert!(r.w.player(keys[2]).unwrap().player_info.buffs & BUFF_DEFENDER != 0, "the bear teammate is a defender");
    assert!(r.w.player(keys[1]).unwrap().player_info.buffs & BUFF_DEFENDER == 0);
    assert!(r.w.player(keys[0]).unwrap().player_info.buffs & BUFF_DEFENDER == 0, "the VIP itself is skipped");

    // the VIP dies: no VIP; defenders lose the buff; a bear respawning is not VIP (the last VIP was a bear), a USEC is
    // (past the spawn immortality)
    r.w.players[keys[0]].immortal_timer.stop();
    assert!(r.w.self_damage(keys[0], 5000.0, 0.0));
    assert_eq!(r.w.game.as_ref().unwrap().vip, None);
    assert!(!r.w.player(keys[0]).unwrap().vip);
    r.frames(1);
    assert!(r.w.player(keys[2]).unwrap().player_info.buffs & BUFF_DEFENDER == 0);
    spawn(&mut r, peers[0], views[0], keys[0]);
    assert_eq!(r.w.game.as_ref().unwrap().vip, None, "a bear again");
    r.w.players[keys[1]].immortal_timer.stop();
    assert!(r.w.self_damage(keys[1], 5000.0, 0.0));
    r.frames(1);
    spawn(&mut r, peers[1], views[1], keys[1]);
    assert_eq!(r.w.game.as_ref().unwrap().vip, Some(keys[1]), "the USEC");
}
