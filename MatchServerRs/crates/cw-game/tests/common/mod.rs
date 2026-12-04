//! The fake transport, fake MasterServer and the join helper shared by the cw-game integration tests.
#![allow(dead_code)]
use cw_backend::{Answer, Kind};
use cw_enet::NetEvent;
use cw_game::globals::{Globals, MODE_DEATHMATCH};
use cw_game::host_info::HostInfo;
use cw_game::lang::Lang;
use cw_game::world::{BackendApi, Level, World, PEER_VIEW};
use cw_net::{GameNet, Transport};
use cw_wire::{Arg, Message, NetViewId};
use std::cell::{Cell, RefCell};
use std::rc::Rc;

#[derive(Default)]
pub struct Fake { pub incoming: Vec<NetEvent>, pub sent: Vec<(i32, Vec<u8>, bool)>, pub disconnected: Vec<i32> }
impl Transport for Fake {
    fn poll(&mut self) -> Vec<NetEvent> { std::mem::take(&mut self.incoming) }
    fn send(&mut self, peer: i32, msg: &[u8], reliable: bool) { self.sent.push((peer, msg.to_vec(), reliable)); }
    fn disconnect_peer(&mut self, peer: i32) { self.disconnected.push(peer); }
    fn flush(&mut self) {}
    fn throttle_configure(&mut self, _: i32, _: u32, _: u32, _: u32) {}
    fn round_trip_time_ms(&self, _: i32) -> u32 { 30 }
    fn remote_address(&self, p: i32) -> String { format!("10.0.0.{p}") }
}

/// answers every request at the next drain; `verify_ok` decides the verification
pub struct FakeMaster { next: u64, queue: RefCell<Vec<Answer>>, calls: Rc<RefCell<Vec<String>>>, verify_ok: bool }
impl FakeMaster {
    fn push(&mut self, kind: Kind, status: u16, body: &str, call: String) -> u64 {
        self.next += 1;
        self.calls.borrow_mut().push(call);
        self.queue.borrow_mut().push(Answer { ticket: self.next, kind, status, body: body.into(), error: None });
        self.next
    }
}
pub const PROFILE: &str = r#"{"result":0,"stats":{},"social":{},"data":{"username":"Bob","nickname_color":"ff0000","currentXP":0,"permission":0,"banned":0,"skills":[{"unlocked":true}],"achievements":[0],"awards":[]}}"#;
pub const MASTERING: &str = r#"{"mp":"1","mp_exp":"2","wear_states":{"wearing":{"camos":{"w_1":"7"}}}}"#;
impl BackendApi for FakeMaster {
    fn is_official(&self) -> bool { false }
    fn register(&mut self, _: &str, port: u16, _: &str) -> u64 { self.push(Kind::Register, 200, "{}", format!("register {port}")) }
    fn heartbeat(&mut self, _: &str, port: u16, _: &str) -> u64 { self.push(Kind::Heartbeat, 200, "{}", format!("heartbeat {port}")) }
    fn unlist(&mut self, port: u16) -> u64 { self.push(Kind::Unlist, 200, "", format!("unlist {port}")) }
    fn verify_player(&mut self, id: i64, hash: &str, _: u16) -> u64 {
        let ok = self.verify_ok;
        let body = if ok { format!(r#"{{"id":{id},"nick":"Bob","permission":0}}"#) } else { String::new() };
        self.push(Kind::VerifyPlayer, if ok { 200 } else { 404 }, &body, format!("verify {id} {hash}"))
    }
    fn load_profile(&mut self, id: i64, _: u16) -> u64 { self.push(Kind::LoadProfile, 200, PROFILE, format!("profile {id}")) }
    fn load_mastering(&mut self, id: i64, _: u16) -> u64 { self.push(Kind::LoadMastering, 200, MASTERING, format!("mastering {id}")) }
    fn gamedata(&mut self, n: &str) -> u64 { self.push(Kind::GameData, 404, "", format!("gamedata {n}")) }
    fn drain(&self) -> Vec<Answer> { std::mem::take(&mut *self.queue.borrow_mut()) }
}

pub struct Rig { pub w: World<Fake, FakeMaster>, pub clock: Rc<Cell<f64>>, pub calls: Rc<RefCell<Vec<String>>> }
impl Rig {
    pub fn new(verify_ok: bool) -> Self { Self::with_level(verify_ok, Level { loaded: true, ..Default::default() }, None) }
    /// a server on a real level (spawn points) with its physics and the player prefab attached before `OnServerInitialized`
    pub fn with_level(verify_ok: bool, level: Level, scene: Option<cw_game::objects::Scene>) -> Self { Self::with_level_mode(verify_ok, level, scene, MODE_DEATHMATCH) }
    /// the same with another game mode (`HostInfo.GameMode` is read when the game object spawns)
    #[allow(dead_code)]
    pub fn with_level_mode(verify_ok: bool, level: Level, scene: Option<cw_game::objects::Scene>, mode: i32) -> Self {
        let clock = Rc::new(Cell::new(0.0));
        let c2 = clock.clone();
        let net = GameNet::new(Box::new(move || c2.get()));
        let calls = Rc::new(RefCell::new(Vec::new()));
        let be = FakeMaster { next: 0, queue: RefCell::new(Vec::new()), calls: calls.clone(), verify_ok };
        let mut info = HostInfo::default();
        info.game_mode = mode;
        let mut g = Globals::new();
        g.version = "1.0".into();
        g.exp_table = vec![0, 1000];
        // one achievement: a profile's `achievements` array must fit `achievementsInfos` (UserInfo.Convert)
        g.achievements = vec![serde_json::json!({"type":"kill","count":1})];
        g.achievement_defs = g.achievements.iter().map(|a| cw_game::progress::AchievementDef::read(a).0).collect();
        // one kill contract per difficulty (`ContractsState(Globals.I.contracts)` indexes `easy[CurrentEasyIndex]` on every kill)
        g.read_tasks(r#"{"tasks":{"easy":[{"id":1,"difficulty":0,"task_counter":5,"task_type":0,"kill_type":1,"game_mode":-1}],"normal":[{"id":2,"difficulty":1,"task_counter":10,"task_type":0,"kill_type":2,"game_mode":-1}],"hard":[{"id":3,"difficulty":2,"task_counter":20,"task_type":0,"kill_type":1,"game_mode":-1}]}}"#).unwrap();
        // the weapons table (UserInfo.Convert's suit checks index weaponsStates; the server always has it)
        let wp = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../../../_tools/lang_es/WeaponsEn.json");
        g.read_weapons(&std::fs::read_to_string(wp).expect("_tools/lang_es/WeaponsEn.json")).unwrap();
        let mut w = World::new(net, be, info, g, level, String::new(), Lang::En);
        if let Some(sc) = scene { w.attach_scene(sc); }
        w.net.initialize_server(Some(Fake::default()));
        let mut r = Rig { w, clock, calls };
        r.frames(1);
        r
    }
    pub fn frames(&mut self, n: usize) {
        for _ in 0..n {
            self.clock.set(self.clock.get() + 0.05);
            self.w.wall_usec += 50_000;
            self.w.frame(0.05);
        }
    }
    pub fn send(&mut self, from: i32, m: Message) { self.w.net.transport_mut().unwrap().incoming.push(NetEvent::Message { from, data: m.encode() }); }
    pub fn rpc(&mut self, from: i32, view: NetViewId, name: &str, args: Vec<Arg>) {
        self.send(from, Message::Rpc { sender: from, target: 1, view, name: name.into(), time: 0.0, args });
    }
    /// the RPCs the server sent to `peer` since the last call: (name, args)
    pub fn sent_rpcs(&mut self, peer: i32) -> Vec<(String, Vec<Arg>)> {
        let t = self.w.net.transport_mut().unwrap();
        let all = std::mem::take(&mut t.sent);
        all.into_iter().filter(|(p, _, _)| *p == peer).filter_map(|(_, d, _)| match Message::decode(&d) { Ok(Message::Rpc { name, args, .. }) => Some((name, args)), _ => None }).collect()
    }
}

pub const CLIENT: i32 = 2;
pub fn client_view() -> NetViewId { NetViewId { id: 1, owner: CLIENT, scene: false } }

pub fn join(r: &mut Rig) -> NetViewId {
    r.w.net.transport_mut().unwrap().incoming.push(NetEvent::Connected(CLIENT));
    r.frames(1);
    r.rpc(CLIENT, PEER_VIEW, "GetHostDataFromClient", vec![]);
    r.frames(1);
    let got = r.sent_rpcs(CLIENT);
    assert_eq!(got.len(), 1);
    assert_eq!(got[0].0, "GetHostDataFromServer");
    r.rpc(CLIENT, PEER_VIEW, "OpenConnectionSecure", vec![Arg::Int(0), Arg::Str("1.0".into()), Arg::Str("".into()), Arg::Int(42), Arg::Str("h42".into()), Arg::View(client_view()), Arg::MessageInfo]);
    r.frames(8);
    let got = r.sent_rpcs(CLIENT);
    let fin = got.iter().find(|(n, _)| n == "OpenConnectionFinished").unwrap_or_else(|| panic!("no OpenConnectionFinished: {got:?} log {:?}", r.w.log));
    let a = &fin.1;
    assert_eq!(a[0], Arg::Int(42));
    assert_eq!(a[1], Arg::View(client_view()));
    let Arg::View(server_view) = a[2] else { panic!() };
    assert_eq!(server_view.owner, 1);
    assert_eq!(a[3], Arg::Int(0)); // first entity id
    assert_eq!(a[4], Arg::Int(1)); // first slot group
    assert_eq!(a[6], Arg::Bool(false));
    server_view
}


/// another client (`peer`, user `user_id`) joins: the server's view of it
pub fn join_as(r: &mut Rig, peer: i32, user_id: i32) -> NetViewId {
    r.w.net.transport_mut().unwrap().incoming.push(NetEvent::Connected(peer));
    r.frames(1);
    r.rpc(peer, PEER_VIEW, "GetHostDataFromClient", vec![]);
    r.frames(1);
    let cv = NetViewId { id: 1, owner: peer, scene: false };
    r.rpc(peer, PEER_VIEW, "OpenConnectionSecure", vec![Arg::Int(0), Arg::Str("1.0".into()), Arg::Str("".into()), Arg::Int(user_id), Arg::Str(format!("h{user_id}")), Arg::View(cv), Arg::MessageInfo]);
    r.frames(8);
    let got = r.sent_rpcs(peer);
    let fin = got.iter().find(|(n, _)| n == "OpenConnectionFinished").unwrap_or_else(|| panic!("no OpenConnectionFinished for {peer}: {got:?} log {:?}", r.w.log));
    let Arg::View(server_view) = fin.1[2] else { panic!() };
    server_view
}
