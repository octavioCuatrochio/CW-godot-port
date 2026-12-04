//! Phase 10 Target Designation end to end on `bridge` (one placement, `placement_0`): two players (a bear and a USEC) start
//! the match; `RoundStart` spawns the placement, its `server_placement` entity and both players; 20 s later the placement is
//! ready; the bear holds `interaction` in the zone until the beacon is placed; the USEC holds it at the beacon until it is
//! defused: USEC wins the round (`BearWinsFromServer(false)`, `usecWinCount` 1), the round ends and the next one starts.
//!
//! The `GameModeInfo` numbers below are test values (the real ones come from the backend's game data), chosen short.
mod common;
use common::*;
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::entities::entity_type;
use cw_game::globals::MODE_TARGET_DESIGNATION;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::{buffs, ukey};
use cw_game::objects::Scene;
use cw_game::player::PlayerKey;
use cw_game::target_designation::placement_state;
use cw_game::world::{Level, MatchState};
use cw_math::Vector3;
use cw_wire::serializables::PlayerCmd;
use cw_wire::{Arg, CwNetworkSerializable, ENetworkStream, Message, NetViewId, UpdateType};

const MAP: &str = "bridge";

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

struct Clients { peers: [i32; 2], numbers: [i32; 2], buttons: [i32; 2] }

impl Clients {
    /// one frame: each client sends 3 commands with its held buttons
    fn step(&mut self, r: &mut Rig) {
        for i in 0..2 {
            let p = self.peers[i];
            let cmds: Vec<PlayerCmd> = (0..3).map(|_| { self.numbers[i] += 1; PlayerCmd { number: self.numbers[i], buttons: self.buttons[i], ..Default::default() } }).collect();
            r.send(p, Message::State { sender: p, view: NetViewId { id: 1, owner: p, scene: false }, time: 0.0, reliable: false, payload: state_packet(&cmds) });
        }
        r.frames(1);
    }
}

fn teleport(r: &mut Rig, k: PlayerKey, pos: Vector3) {
    let sc = r.w.scene.as_mut().unwrap();
    let o = r.w.objs.get_mut(&k).unwrap();
    o.mover.set_position(&mut sc.physics, &mut o.obj, pos);
}

#[test]
fn plant_and_defuse_on_bridge() {
    let Some((level, scene)) = level_and_scene() else { eprintln!("skipped: no converted data"); return };
    assert_eq!(level.placements.len(), 1, "bridge has placement_0 only");
    let zone = level.placements[0].pos;
    let mut r = Rig::with_level_mode(true, level, Some(scene), MODE_TARGET_DESIGNATION);
    r.w.anti_cheat_server = false;
    r.w.globals.maps = vec![cw_game::globals::MapInfo { name: MAP.into(), modes: vec![(MODE_TARGET_DESIGNATION, serde_json::json!({
        "matchRoundTime": 180, "roundPreparingTime": 6, "matchResultTime": 30, "matchNeededKills": 3,
        "isBearPlacement": true, "beaconPlacing": 3, "beaconDePlacing": 5, "beaconTimer": 30 }))] }];
    let (a, b) = (CLIENT, 3);
    let va = join(&mut r);
    let vb = join_as(&mut r, b, 43);
    for (p, v, team) in [(a, va, 0), (b, vb, 1)] {
        r.rpc(p, v, "StartLoadingFromClient", vec![]);
        r.rpc(p, v, "FinishedLoadingFromClient", vec![]);
        r.rpc(p, v, "ChooseTeamFromClient", vec![Arg::Int(team)]);
        r.rpc(p, v, "ChooseAmmunitionFromClient", vec![Arg::Int(0), Arg::Int(0), Arg::Int(127), Arg::Bool(false), Arg::Bool(false), Arg::Str(String::new()), Arg::Str(String::new()), Arg::Int(0), Arg::Int(0)]);
    }
    let mut c = Clients { peers: [a, b], numbers: [0, 0], buttons: [0, 0] };
    for _ in 0..100 { if r.w.game.as_ref().unwrap().state == MatchState::RoundGoing { break; } c.step(&mut r); }
    assert_eq!(r.w.game.as_ref().unwrap().state, MatchState::RoundGoing, "{:?}", r.w.log);
    let keys = r.w.game.as_ref().unwrap().server_net_players.clone();
    let (ka, kb) = (keys[0], keys[1]);
    assert!(r.w.player(ka).unwrap().is_bear() && !r.w.player(kb).unwrap().is_bear());
    // RoundStart spawned both players (the rounded game spawns everyone) and the placement with its entity
    let sent = drain(&mut r);
    for p in [a, b] {
        assert!(sent.iter().any(|(q, n, _)| *q == p && n == "EnablePlacementFromServer"), "no EnablePlacement for {p}");
        assert!(sent.iter().any(|(q, n, _)| *q == p && n == "SpawnFromServer"), "no spawn for {p}: {:?}", r.w.log);
    }
    let pl = r.w.placement().expect("no placement").clone();
    assert_eq!((pl.index, pl.state), (0, placement_state::PREPARING));
    assert!(pl.trigger.is_some(), "the zone's trigger is not enabled");
    let ents = r.w.server_entities();
    assert_eq!(ents.len(), 1);
    assert_eq!(r.w.entity_state(ents[0]).type_, entity_type::PLACEMENT);
    assert_eq!(r.w.entity_position(ents[0]), zone);

    // the placement is ready 2 + 18 s after the round start; the request radio goes to the bears only
    for _ in 0..(21 * 20) { c.step(&mut r); if r.w.placement().unwrap().state == placement_state::READY { break; } }
    assert_eq!(r.w.placement().unwrap().state, placement_state::READY, "{:?}", r.w.log.iter().rev().take(10).collect::<Vec<_>>());
    let sent = drain(&mut r);
    let radios = |who: i32, v: i32| sent.iter().filter(|(q, n, args)| *q == who && n == "RadioFromServer" && args.first() == Some(&Arg::Int(v))).count();
    assert_eq!(radios(a, 1), 1, "beacon_request_bomber to the bear");
    assert_eq!(radios(b, 1), 0, "not to the USEC");
    assert!(r.w.entity_state(ents[0]).marker);

    // the bear walks into the zone and holds `interaction`: the placement buff, then the beacon user, the progress
    // the box (7.4 x 3.6 x 7.4 m around `zone`) has a prop in its middle: stand on the open deck (y 1.32) near its edge
    teleport(&mut r, ka, Vector3::new(zone.x - 3.4, 2.5, zone.z - 3.0));
    for _ in 0..20 { c.step(&mut r); }
    assert!(r.w.player(ka).unwrap().player_info.buffs & buffs::PLACEMENT != 0, "not in the zone at {:?} (zone {zone:?})", r.w.player_position(ka));
    c.buttons[0] = ukey::INTERACTION;
    let mut placed = false;
    for _ in 0..(5 * 20) {
        c.step(&mut r);
        if r.w.placement().unwrap().state == placement_state::WAITING_BOMBER { placed = true; break; }
    }
    assert!(placed, "no beacon: progress {} state {}", r.w.placement().unwrap().plaecement_progress, r.w.placement().unwrap().state);
    c.buttons[0] = 0;
    let sent = drain(&mut r);
    assert!(sent.iter().any(|(_, n, _)| n == "EventMessageFromServer" || n.contains("EventMessage")), "no placed-marker message: {:?}", sent.iter().map(|x| &x.1).collect::<Vec<_>>());
    let beacon = r.w.placement().unwrap().beacon.expect("no beacon entity");
    assert_eq!(r.w.entity_state(beacon).type_, entity_type::BEACON);
    assert!(r.w.server_entities().contains(&beacon));
    assert!(r.w.player(ka).unwrap().player_info.buffs & buffs::PLACEMENT == 0, "the zone closed with the beacon");

    // the USEC goes to the beacon (its `diffuse` trigger follows the body) and holds `interaction` for the defuse
    for _ in 0..10 { c.step(&mut r); }
    let bp = r.w.entity_position(beacon);
    // the beacon's rigid body rests on the deck (y 1.32) near the planter
    assert!((bp.y - 1.32).abs() < 0.5, "the beacon is not on the deck: {bp:?}");
    teleport(&mut r, kb, Vector3::new(bp.x + 0.8, bp.y + 1.0, bp.z));
    for _ in 0..10 { c.step(&mut r); }
    assert!(r.w.player(kb).unwrap().player_info.buffs & buffs::PLACEMENT != 0, "not at the beacon ({:?} vs {bp:?})", r.w.player_position(kb));
    c.buttons[1] = ukey::INTERACTION;
    let mut defused = false;
    for _ in 0..(7 * 20) {
        c.step(&mut r);
        if r.w.game.as_ref().unwrap().state == MatchState::RoundPreEnded { defused = true; break; }
    }
    assert!(defused, "no defuse: placement {:?}", r.w.placement().map(|p| (p.state, p.plaecement_progress)));
    c.buttons[1] = 0;
    let sent = drain(&mut r);
    assert!(sent.iter().any(|(q, n, args)| *q == b && n == "BearWinsFromServer" && args.first() == Some(&Arg::Bool(false))));
    let f = &r.w.game.as_ref().unwrap().flow;
    assert_eq!((f.usec_win_count, f.bear_win_count), (1, 0));
    assert!(!r.w.server_entities().contains(&beacon), "the beacon was not removed");

    // RoundPreEnd: roundPreparingTime + 4 s, RoundEnd 4 s early; RoundEnd sets nextEventTime = now: the next update starts the round
    let mut states = Vec::new();
    for _ in 0..(12 * 20) {
        c.step(&mut r);
        let s = r.w.game.as_ref().unwrap().state;
        if states.last() != Some(&s) { states.push(s); }
        if s == MatchState::RoundGoing { break; }
    }
    assert_eq!(states, vec![MatchState::RoundPreEnded, MatchState::RoundEnded, MatchState::RoundGoing], "the round loop");
    let sent = drain(&mut r);
    assert!(sent.iter().any(|(q, n, _)| *q == a && n == "RoundEndFromServer"));
    assert!(sent.iter().any(|(q, n, _)| *q == a && n == "DisablePlacementFromServer"));
    assert!(sent.iter().any(|(q, n, _)| *q == a && n == "RoundStartFromServer"));
    assert_eq!(r.w.placement().unwrap().state, placement_state::PREPARING);
}
