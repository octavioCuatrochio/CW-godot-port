//! `World` (PLAN.md 4.2): the server's objects as plain structs: players in a slab keyed by `PlayerKey`, the one game object,
//! the level's data, and the explicit per-frame schedule of `UnityRuntime` / `CWBoot` (FixedUpdate steps, `GameNet.Poll`, Update,
//! invokes and coroutines due, LateUpdate, `SendStates`, EndOfFrame coroutines).
//!
//! This file holds the data and the frame; `peer.rs` is `Peer.cs`, `game.rs` is the part of `BaseServerGame.cs` the join flow
//! needs, `lifecycle.rs` is `ServerNetPlayer` / `BaseRpcNetPlayer` / `BaseNetPlayer`'s load, spawn and quit paths, and
//! `routines.rs` is `Routine` / `Invokes`.
use crate::clock::GameTime;
use crate::cvars;
use crate::globals::Globals;
use crate::host_info::HostInfo;
use crate::lang::{Lang, Str};
use crate::player::{PlayerKey, ServerNetPlayer};
use cw_backend::{Answer, Backend, Kind};
use cw_math::Vector3;
use cw_net::{GameEvent, GameNet, NetMessageInfo, Transport, ViewHandle, ViewSpec};
use cw_wire::{Arg, NetViewId, SERVER_ID};
use std::collections::HashMap;

/// What the game needs from `HtmlLayer` / MasterServer `/v1` (cw-backend's `Backend` is the real one; tests use a fake).
pub trait BackendApi {
    fn is_official(&self) -> bool;
    fn register(&mut self, proto: &str, port: u16, host_info_json: &str) -> u64;
    fn heartbeat(&mut self, proto: &str, port: u16, host_info_json: &str) -> u64;
    fn unlist(&mut self, port: u16) -> u64;
    fn verify_player(&mut self, user_id: i64, hash: &str, port: u16) -> u64;
    fn load_profile(&mut self, user_id: i64, port: u16) -> u64;
    fn load_mastering(&mut self, user_id: i64, port: u16) -> u64;
    fn gamedata(&mut self, name: &str) -> u64;
    fn drain(&self) -> Vec<Answer>;
    /// `?action=idsave` -> `POST /v1/profiles/<id>/save` (official servers only: `None`, nothing sent, on a community one)
    fn save_profile(&mut self, _user_id: i64, _body: &str) -> Option<u64> { None }
    /// `adm.php?q=customization/player/save` -> `POST /v1/profiles/<id>/mastering` (official only)
    fn save_mastering(&mut self, _user_id: i64, _body: &str) -> Option<u64> { None }
}
impl BackendApi for Backend {
    fn is_official(&self) -> bool { Backend::is_official(self) }
    fn register(&mut self, p: &str, port: u16, j: &str) -> u64 { Backend::register(self, p, port, j) }
    fn heartbeat(&mut self, p: &str, port: u16, j: &str) -> u64 { Backend::heartbeat(self, p, port, j) }
    fn unlist(&mut self, port: u16) -> u64 { Backend::unlist(self, port) }
    fn verify_player(&mut self, u: i64, h: &str, port: u16) -> u64 { Backend::verify_player(self, u, h, port) }
    fn load_profile(&mut self, u: i64, port: u16) -> u64 { Backend::load_profile(self, u, port) }
    fn load_mastering(&mut self, u: i64, port: u16) -> u64 { Backend::load_mastering(self, u, port) }
    fn gamedata(&mut self, n: &str) -> u64 { Backend::gamedata(self, n) }
    fn drain(&self) -> Vec<Answer> { Backend::drain(self) }
    fn save_profile(&mut self, u: i64, b: &str) -> Option<u64> { Backend::save_profile(self, u, b) }
    fn save_mastering(&mut self, u: i64, b: &str) -> Option<u64> { Backend::save_mastering(self, u, b) }
}

/// `Spawn` (Spawn.cs): `pos`, `euler` (default zero)
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Spawn { pub pos: Vector3, pub euler: Vector3 }

/// The place where Phase 8 / 9 put the controller, ammunition and hit body (`BaseNetPlayer.SpawnPlayerObject`, `DespawnPlayerObject`,
/// `KillPlayer`'s object part). Nothing here moves a player: the defaults do nothing.
pub trait PlayerHooks {
    /// HOOK(phase 8/9): `ServerNetPlayer.SpawnPlayerObject(pos, euler, secondaryIndex, primaryIndex, secondaryMod, primaryMod,
    /// secondary_repair_info, primary_repair_info, secondaryMods, primaryMods, weaponKit)`: `RevivePlayer`, the `server_player` prefab,
    /// `ammo.Init`, `controller.Init(this, pos)` (cw-physics), `ParseSkill` / `ParseClanSkill` per unlocked skill, `ImmortalTimer.Start`
    fn spawn_player_object(&mut self, _key: PlayerKey, _req: &SpawnRequest) {}
    /// HOOK(phase 8/9): the object half of `BaseNetPlayer.DespawnPlayerObject`
    fn despawn_player_object(&mut self, _key: PlayerKey) {}
    /// HOOK(phase 8): `ServerNetPlayer.CallFixedUpdate` (`UC.Pop()`, `UInput.Load`, idle/ping timers, `controller` FixedUpdate)
    fn fixed_update(&mut self, _key: PlayerKey, _fixed_time: f32) {}
    /// HOOK(phase 8): `BaseNetPlayer.Serialize` of one player's view (`OnSerializeNetworkView`): writes the `eNetworkStream`
    fn serialize_view(&mut self, _key: PlayerKey, _w: &mut cw_wire::WireWriter) {}
    /// HOOK(phase 8): `ServerNetPlayer.Recieve` of a state packet from the player's client
    fn receive_state(&mut self, _key: PlayerKey, _payload: &[u8], _info: &NetMessageInfo) {}
}
pub struct NoHooks;
impl PlayerHooks for NoHooks {}

/// the arguments of `SpawnPlayerObject`
#[derive(Clone, Debug, PartialEq)]
pub struct SpawnRequest {
    pub pos: Vector3, pub euler: Vector3, pub secondary_index: i32, pub primary_index: i32, pub secondary_mod: bool, pub primary_mod: bool,
    pub secondary_repair_info: f32, pub primary_repair_info: f32, pub secondary_mods: String, pub primary_mods: String, pub weapon_kit: i32,
}

/// `MatchState` (MatchState.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum MatchState { Stoped, Alone, MatchStarted, RoundPreEnded, RoundEnded, RoundGoing, MatchResult }

/// `NetPeerType` (the part of it `Peer.PeerType` uses)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum NetPeerType { Disconnected, Connecting, Client, Server }

/// `Slot` (Slot.cs): the network groups 1..=30 handed out in order
#[derive(Clone, Debug)]
pub struct Slot { groups: Vec<i32> }
impl Slot {
    pub fn new() -> Self { Self { groups: (1..=cvars::SLOT_COUNT).collect() } }
    pub fn have_slot(&self) -> bool { !self.groups.is_empty() }
    pub fn free(&self) -> usize { self.groups.len() }
    /// `Slot.Spawn`: `groups[0]` + `RemoveAt(0)` (an `ArgumentOutOfRangeException` when empty: 0 here, as `AddPlayer` checked `HaveSlot`)
    pub fn spawn(&mut self) -> i32 { if self.groups.is_empty() { 0 } else { self.groups.remove(0) } }
    pub fn despawn(&mut self, group: i32) { self.groups.push(group); }
}
impl Default for Slot { fn default() -> Self { Self::new() } }

/// `BaseServerGame` and its mode: the lists and counters the join flow reads; the match flow is Phase 10
pub struct ServerGame {
    /// `GameMode` of `Peer.Info`
    pub mode: i32,
    pub server_net_players: Vec<PlayerKey>,
    pub load_net_players: Vec<PlayerKey>,
    pub slot: Slot,
    pub new_entity_id: i32,
    pub state: MatchState,
    /// `BaseGame.serverStartTime` (-1 on a server: only a client sets it)
    pub server_start_time: f32,
    pub matches: i32,
    /// the match flow (Phase 10)
    pub flow: crate::modes::MatchFlow,
    /// `serverEntities` (in list order)
    pub entities: Vec<crate::entities::EntityRef>,
    /// `BaseServerGame.VIP`
    pub vip: Option<PlayerKey>,
    /// `bearVIP`: the team of the last VIP (`PlayerType.spectactor`: none yet)
    pub bear_vip: i32,
    /// `indexBuffGiver` (-1; `OnPoolDespawn` resets it)
    pub index_buff_giver: i32,
    /// `ClanBuffComposite`: `MainInitialize` ORs 16 | 32 | 4 | 8 | 2 (BaseServerGame.cs:1371-1375)
    pub clan_buff_composite: i32,
}

impl ServerGame {
    pub fn is_team_game(&self) -> bool { self.mode != crate::globals::MODE_DEATHMATCH }
    /// `IsRounedGame` (only `ServerTargetDesignationGame` overrides it)
    pub fn is_rouned_game(&self) -> bool { self.mode == crate::globals::MODE_TARGET_DESIGNATION }
    /// free network groups (tests)
    pub fn slot_groups_free(&self) -> usize { self.slot.free() }
}

/// the level the server loaded (`cw-data`): what the game code looks up in it
#[derive(Default)]
pub struct Level {
    pub map_name: String,
    pub spawn_points: Vec<cw_data::objects::SpawnPoint>,
    /// the `placement_0..2` pools of the level (Target Designation), by index
    pub placements: Vec<LevelPlacement>,
    /// the `TacticalPoint` objects (Tactical Conquest)
    pub tactical_points: Vec<cw_data::objects::TacticalPoint>,
    /// `PrefabFactory.CurrentLevel != null`
    pub loaded: bool,
}

/// the `placement_N` pool of a level: `GameObject.Find("placement_N")` finds an active object of that name (the pool root), and
/// its items (all alike) carry the `Placement` (`PointType`) and a trigger box, disabled until `Placement.Enable()`
#[derive(Clone, Debug)]
pub struct LevelPlacement {
    pub index: i32,
    pub name: String,
    /// `GameObject.Find(name) != null`
    pub findable: bool,
    /// the item's position
    pub pos: Vector3,
    pub point_type: i32,
    /// the item's collider (shape, shape transform, body transform, layer): the trigger `collider.enabled = true` adds
    pub trigger: Option<(cw_physics::ShapeInput, cw_physics::Transform3D, cw_physics::Transform3D, u32)>,
}

impl Level {
    /// the level of a loaded `cw-data` world
    pub fn from_world(map_name: &str, world: &cw_data::scene::World) -> Self {
        let items = cw_data::objects::placements(world);
        let mut placements = Vec::new();
        for i in 0..3 {
            let name = format!("placement_{i}");
            let Some(item) = items.iter().find(|p| world.gos[p.go].name == name) else { continue };
            let findable = world.gos.iter().enumerate().any(|(go, g)| g.name == name && world.active_in_hierarchy(go));
            let trigger = world.gos[item.go].comps.iter().find_map(|c| if let cw_data::scene::Component::Collider(c) = c { Some(c.clone()) } else { None })
                .and_then(|c| crate::level_physics::collider_shape(world, item.go, &c.kind, true))
                .map(|(shape, shape_xf)| {
                    let b = world.body_transform(item.go, false);
                    (shape, shape_xf, cw_physics::Transform3D::new(b.basis, b.origin), world.gos[item.go].layer.clamp(0, 31) as u32)
                });
            placements.push(LevelPlacement { index: i, name, findable, pos: item.pos, point_type: item.point_type, trigger });
        }
        Self { map_name: map_name.to_string(), spawn_points: cw_data::objects::spawn_points(world), placements,
            tactical_points: cw_data::objects::tactical_points(world), loaded: true }
    }
}

#[derive(Default)]
pub struct PeerState {
    pub dedicated: bool,
    pub is_host: bool,
    pub is_hidden: bool,
    pub is_closing: bool,
    pub all_games_loaded: bool,
    pub peer_type: Option<NetPeerType>,
    pub filter_double_connection: Vec<i32>,
    pub temporary_banned: indexmap::IndexMap<i32, f32>,
    pub register_timer: f32,
    pub registered_once: bool,
}

/// the object a `NetView` belongs to
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ViewOwner { Peer, PlayerMy(PlayerKey), PlayerTarget(PlayerKey) }

/// the game's own command-line switches the join flow reads (`commandLineArgs.HasValue`)
#[derive(Clone, Debug, Default)]
pub struct GameSwitches { pub snow: bool, /** `--matches N` (BaseServerGame.MainInitialize) */ pub matches: Option<i32> }

pub struct World<T: Transport, B: BackendApi> {
    pub net: GameNet<T>,
    pub backend: B,
    pub lang: Lang,
    pub globals: Globals,
    /// `Peer.Info`
    pub info: HostInfo,
    /// `eNetwork.password`
    pub password: String,
    pub switches: GameSwitches,
    pub level: Level,
    pub time: GameTime,
    /// `Godot.Time.GetTicksUsec()` of the frame (the driver sets it before `frame`)
    pub wall_usec: u64,
    /// `--cw-oracle-dump`: state.jsonl (oracle.rs)
    pub state_dump: Option<crate::oracle::StateDump>,
    /// `--cw-oracle-game-frame N` (oracle runs only): `OnServerInitialized` waits until frame N-1, so the match's first
    /// fixed steps run in frame N with the same accumulated f32 game time as the Godot server's (whose boot takes longer)
    pub oracle_game_frame: Option<i32>,
    oracle_init_pending: bool,
    /// `HtmlLayer.serverUtc`
    pub utc: i32,
    /// `ServerVars.canFarmTasksCached` / `canFarmExpCached` (static, true at start; `BaseServerGame.OnLateUpdate` sets them)
    /// `ReportSystem.Instance` (a process singleton)
    pub report_system: crate::report::ReportSystem,
    /// `BotManager` (statics)
    pub bots: crate::bots::BotManager,
    /// `CmdLine.UserArgs` (BotSettings.ParseCommandLine reads the `--cw-bot-*` switches)
    pub user_args: Vec<String>,
    /// `--cw-perf`: the last frame's time by section (None: not measured)
    pub frame_profile: Option<FrameProfile>,
    /// `--cw-perf` is on (slow fixed steps are logged)
    pub perf_on: bool,
    pub can_farm_tasks: bool,
    pub can_farm_exp: bool,
    pub peer: PeerState,
    pub game: Option<ServerGame>,
    pub players: Vec<ServerNetPlayer>,
    pub hooks: Box<dyn PlayerHooks>,
    /// the level's physics and the `server_player` prefab (Phase 8); None in tests without converted data
    pub scene: Option<crate::objects::Scene>,
    /// the live player objects (`playerObject`)
    pub objs: HashMap<PlayerKey, crate::objects::PlayerObj>,
    /// the `server_weapon` pool (16 `ServerWeapon` items)
    pub weapon_pool: crate::pool::Pool<crate::weapon::BaseWeapon>,
    /// the `server_player` pool (32 items: the ammunition component and the bones' `DamageX`); filled by `attach_scene`
    pub player_pool: crate::pool::Pool<crate::ammo::PlayerSlot>,
    /// the `server_grenade` / `server_marker` pools (16 `ServerEntity` items each); filled by `attach_scene`
    pub grenade_pool: crate::pool::Pool<crate::entities::ServerEntity>,
    pub marker_pool: crate::pool::Pool<crate::entities::ServerEntity>,
    /// the `server_placement` (4) and `server_beacon` (8) pools (Target Designation)
    pub placement_entity_pool: crate::pool::Pool<crate::entities::ServerEntity>,
    pub beacon_pool: crate::pool::Pool<crate::entities::ServerEntity>,
    /// Godot's physics-tick accumulator (`Main::iteration`): the rigid bodies of the entities step at 60 Hz
    pub(crate) physics_accum: f64,
    /// `CW.Port.Random` (the shot spread)
    pub urandom: cw_math::random::UnityRandom,
    /// `getSpawnPoint(isBear[, ID])` of the mode (Phase 10 fills it from `level.spawn_points`)
    pub spawn_hook: Option<Box<dyn FnMut(bool, Option<i32>) -> Option<Spawn>>>,
    pub(crate) routines: Vec<crate::routines::Routine>,
    pub(crate) next_routine: u64,
    pub(crate) invokes: Vec<crate::routines::InvokeEntry>,
    pub(crate) answers: HashMap<u64, Answer>,
    pub(crate) pending_destroy: Vec<ViewHandle>,
    pub(crate) all_views: Vec<ViewHandle>,
    pub(crate) view_owner: HashMap<ViewHandle, ViewOwner>,
    pub(crate) peer_view: Option<ViewHandle>,
    /// `DevFlags.AntiCheatServer != "0"` (Port/Dev/DevFlags.cs:41: env `CW_ACSERVER`, default "1")
    pub anti_cheat_server: bool,
    /// `CVars.g_DamageWeaponReducer` (static, 1): halved by a player with buff 0x10000000 (`ServerNetPlayer.CallLateUpdate`)
    pub g_damage_weapon_reducer: f32,
    /// `CW.Port.App.Quit()` requested
    pub quit: bool,
    /// `CVars.a_grenade` (false, CVars.cs:385; `admin_pain` sets it): an admin's shots explode where they hit first
    pub a_grenade: bool,
    /// `CW.Port.App.targetFrameRate` (`server_targetframerate N`; the driver paces frames with it)
    pub target_frame_rate: i32,
    /// `Console.print` / `Log` lines, `[cw]`-prefixed by the driver
    pub log: Vec<String>,
}

/// `Peer`'s own NetView: the scene view in the `build` scene, `NetworkView.m_ViewID = {m_ID: 1, m_Type: 1}` (converted
/// `maps/build/Scenes/buildplayer-build.unity.json`, object 580); `UnityLoader.Components` maps it to `SceneViewId(1, true)`
pub const PEER_VIEW: NetViewId = NetViewId { id: 1, owner: SERVER_ID, scene: true };

impl<T: Transport, B: BackendApi> World<T, B> {
    pub fn new(net: GameNet<T>, backend: B, info: HostInfo, globals: Globals, level: Level, password: String, lang: Lang) -> Self {
        let mut w = Self {
            net, backend, lang, globals, info, password, switches: GameSwitches::default(), level, time: GameTime::dedicated(), wall_usec: 0, state_dump: None, oracle_game_frame: None, oracle_init_pending: false, utc: 0, can_farm_tasks: true, can_farm_exp: true, report_system: Default::default(), bots: Default::default(), user_args: Vec::new(), frame_profile: None, perf_on: false, a_grenade: false, target_frame_rate: crate::cvars::S_TFR,
            peer: PeerState::default(), game: None, players: (0..cvars::SERVER_USER_POOL_SIZE).map(|_| ServerNetPlayer::new_inactive()).collect(), hooks: Box::new(NoHooks), scene: None, objs: HashMap::new(),
            weapon_pool: crate::pool::Pool::new("server_weapon", vec![crate::weapon::BaseWeapon::new(); crate::ammo::SERVER_WEAPON_POOL_SIZE]),
            player_pool: crate::pool::Pool::new("server_player", Vec::new()),
            grenade_pool: crate::pool::Pool::new("server_grenade", Vec::new()), marker_pool: crate::pool::Pool::new("server_marker", Vec::new()), physics_accum: 0.0,
            placement_entity_pool: crate::pool::Pool::new("server_placement", Vec::new()), beacon_pool: crate::pool::Pool::new("server_beacon", Vec::new()), urandom: cw_math::random::UnityRandom::new(0), spawn_hook: None, routines: Vec::new(), next_routine: 1,
            invokes: Vec::new(), answers: HashMap::new(), pending_destroy: Vec::new(), all_views: Vec::new(), view_owner: HashMap::new(), peer_view: None,
            anti_cheat_server: std::env::var("CW_ACSERVER").map(|v| v != "0").unwrap_or(true), g_damage_weapon_reducer: 1.0, quit: false, log: Vec::new(),
        };
        // the Peer object's NetView exists from the scene load (`NetView.Group = 0` in `Peer.MainInitialize`)
        let h = w.net.add_view(ViewSpec::new(PEER_VIEW));
        w.all_views.push(h);
        w.view_owner.insert(h, ViewOwner::Peer);
        w.peer_view = Some(h);
        w.peer.dedicated = true;
        w.peer.is_host = true;
        w
    }

    pub fn print(&mut self, s: impl Into<String>) { self.log.push(s.into()); }
    pub fn s(&self, k: Str) -> &'static str { self.lang.s(k) }
    /// `Godot.Time.GetTicksUsec() / 1e6f`
    pub fn now_f(&self) -> f32 { self.wall_usec as f32 / 1e6f32 }
    pub fn game_time(&self) -> f32 { self.time.time }

    pub fn player(&self, k: PlayerKey) -> Option<&ServerNetPlayer> { self.players.get(k) }
    pub fn player_mut(&mut self, k: PlayerKey) -> Option<&mut ServerNetPlayer> { self.players.get_mut(k) }

    /// `Main.IsGameLoaded`: `PrefabFactory.CurrentLevel != null && Peer.AllGamesLoaded`
    pub fn is_game_loaded(&self) -> bool { self.level.loaded && self.peer.all_games_loaded }

    // ------------------------------------------------------------------ the frame
    /// One frame of `CWBoot._Process` + the FramePhase nodes, in this order (CWBoot.cs:37-40, 228-232, 294; UnityRuntime.cs:351-400):
    /// `GameTime.Advance`, FixedUpdate steps, `GameNet.Poll`, Update, invokes then coroutines, LateUpdate, `SendStates`,
    /// EndOfFrame coroutines and destroys. `GameNet.PaceFrame` is the driver's (cw-server) after this returns.
    pub fn frame(&mut self, delta: f64) {
        let mut prof = self.frame_profile.take().map(FrameProfile::start);
        // Main::iteration: Godot's physics ticks of this frame run before `_process` (the entities' rigid bodies)
        self.godot_physics_steps(delta);
        if let Some(p) = prof.as_mut() { p.mark("physics"); }
        // UnityRuntime.FrameBegin
        let mut t = std::mem::take(&mut self.time);
        let mut fixed_steps = 0u32;
        t.frame_begin(delta, |gt| {
            self.time = gt.clone();
            self.fixed_update(gt.fixed_time);
            self.oracle_state();
            fixed_steps += 1;
        });
        self.time = t;
        if let Some(p) = prof.as_mut() { p.mark("fixed"); p.fixed_steps = fixed_steps; }
        self.poll();
        if let Some(p) = prof.as_mut() { p.mark("poll"); }
        // BeforeUpdate / Update: Peer.OnUpdate (the other updating objects are Phase 10)
        self.peer_on_update();
        // the level's TacticalPoint behaviours (scene objects, after the boot-time Peer)
        self.tactical_points_update();
        // UnityRuntime.FrameMid
        self.run_invokes();
        self.run_routines(false);
        // the Animation update (Unity: after Update and the coroutines, before LateUpdate; the port's AnimationHost nodes and
        // `Animation.CatchUp`): the player objects' third-person clips advance by `deltaTime` and their pose goes to the rig
        // The `server_player` pool has `switchActive` 0 (server_add scene): a despawned object stays active in the pool, so its
        // Animation keeps fading and advancing the clips it had until the item spawns again.
        let dt = self.time.delta_time();
        for o in self.objs.values_mut() { o.obj.animation_tick(dt); }
        for it in self.player_pool.items.iter_mut() { if let Some(o) = it.obj.0.as_mut() { o.animation_tick(dt); } }
        if let Some(p) = prof.as_mut() { p.mark("update"); }
        // LateUpdate: BaseServerGame.OnLateUpdate (host order: the one game object)
        self.game_on_late_update();
        self.mode_on_late_update();
        if let Some(p) = prof.as_mut() { p.mark("late"); }
        // UnityRuntime.FrameEnd
        self.send_states();
        if let Some(p) = prof.as_mut() { p.mark("send"); }
        // PhysicsBridge.SyncAll: the simulated bodies back into their transforms
        self.sync_rigidbodies();
        // UnityRuntime.EndOfFrame
        self.end_of_frame();
        if let Some(mut p) = prof { p.mark("end"); self.frame_profile = Some(p); }
    }

    /// `RunFixedUpdate`: every enabled `FixedUpdate` in host order. Join-flow objects have none; the players' are Phase 8.
    fn fixed_update(&mut self, fixed_time: f32) {
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        // BaseServerGame.OnFixedUpdate (the game object is the only FixedUpdate script on a dedicated server)
        let prof = self.perf_on;
        let t0 = std::time::Instant::now();
        self.game_on_fixed_update();
        let tg = t0.elapsed();
        let mut worst = (std::time::Duration::ZERO, None);
        for k in keys {
            if self.players.get(k).map(|p| p.active).unwrap_or(false) {
                let t = std::time::Instant::now();
                self.hooks.fixed_update(k, fixed_time);
                if prof { let d = t.elapsed(); if d > worst.0 { worst = (d, Some(k)); } }
            }
        }
        // --cw-perf: a fixed step over 100 ms says where it went
        if prof && t0.elapsed().as_millis() >= 100 {
            let who = worst.1.map(|k| self.players[k].player_info.nick.clone()).unwrap_or_default();
            self.print(format!("[perf] slow fixed step {:.1} ms: game {:.1} ms (bots {:.1}), slowest player {} {:.1} ms",
                t0.elapsed().as_secs_f64() * 1000.0, tg.as_secs_f64() * 1000.0, self.bots.last_tick_ms, who, worst.0.as_secs_f64() * 1000.0));
        }
    }

    /// `GameNet.Poll()` (UnityRuntime.FrameBegin): events one at a time, so game code between them can call into `GameNet`
    fn poll(&mut self) {
        if self.oracle_init_pending && self.oracle_game_frame.is_some_and(|n| self.time.frame_count >= n - 1) {
            self.oracle_init_pending = false;
            self.peer_on_server_initialized();
        }
        self.net.poll_begin();
        while let Some(ev) = self.net.next_event() {
            self.handle_event(ev);
            self.flush_net_log();
        }
        self.flush_net_log();
    }

    pub(crate) fn flush_net_log(&mut self) { let l = std::mem::take(&mut self.net.log); self.log.extend(l); }

    fn handle_event(&mut self, ev: GameEvent) {
        match ev {
            GameEvent::ServerInitialized => {
                if self.oracle_game_frame.is_some_and(|n| self.time.frame_count < n - 1) { self.oracle_init_pending = true; }
                else { self.peer_on_server_initialized(); }
            }
            GameEvent::PlayerConnected(p) => self.peer_on_player_connected(p),
            GameEvent::PlayerDisconnected(p) => self.peer_on_player_disconnected(p),
            GameEvent::DisconnectedFromServer => self.print("[net] OnDisconnectedFromServer"),
            GameEvent::Rpc { view, name, args, info, keep_passed_info } => self.deliver_rpc(view, &name, &args, info, keep_passed_info),
            GameEvent::State { view, payload, info } => self.deliver_state(view, &payload, &info),
        }
    }

    /// `NetView.Deliver`: the method of that name on the object's components, bound as `DeliverTo` does
    fn deliver_rpc(&mut self, view: ViewHandle, name: &str, args: &[Arg], info: NetMessageInfo, keep: bool) {
        use crate::rpc_table::{bind, find, Component};
        let Some(owner) = self.view_owner.get(&view).copied() else { self.print(format!("[net] RPC {name}: no handler (unknown view)")); return };
        let (comp, key) = match owner { ViewOwner::Peer => (Component::Peer, None), ViewOwner::PlayerMy(k) | ViewOwner::PlayerTarget(k) => (Component::Player, Some(k)) };
        let Some(def) = find(name, comp) else {
            // the C# would run any same-named method (also the client-only ones: `OpenConnectionFailed` on the Peer calls
            // `Peer.Disconnect`); this server only runs the RPCs of `rpc_table::RECEIVED`
            self.print(format!("[net] RPC {name}: not a server RPC, dropped"));
            return;
        };
        match bind(def, args, info, keep) {
            Ok(vals) => self.dispatch(def.handler, key, &vals, info),
            Err(e) => self.print(format!("[cw] exception: {e}")),
        }
    }

    /// `NetView.ReceiveState` -> `OnSerializeNetworkView` of the observed player: Phase 8 (`ServerNetPlayer.Recieve`)
    fn deliver_state(&mut self, view: ViewHandle, payload: &[u8], info: &NetMessageInfo) {
        if let Some(ViewOwner::PlayerMy(k)) | Some(ViewOwner::PlayerTarget(k)) = self.view_owner.get(&view).copied() {
            if self.players.get(k).map(|p| p.active).unwrap_or(false) {
                self.player_recieve(k, payload, info);
                self.hooks.receive_state(k, payload, info);
            }
        }
    }

    /// `GameNet.SendStates` (UnityRuntime.FrameEnd): the server's views are the players' `myView`s
    fn send_states(&mut self) {
        // the payloads are built first (Send needs the whole World), then handed to GameNet in view order
        let mut payloads: HashMap<ViewHandle, Vec<u8>> = HashMap::new();
        {
            let views: Vec<(ViewHandle, PlayerKey)> = self.net.due_state_views().into_iter().filter_map(|h| match self.view_owner.get(&h) { Some(ViewOwner::PlayerMy(k)) => Some((h, *k)), _ => None }).collect();
            for (h, k) in views {
                if !self.players.get(k).map(|p| p.active).unwrap_or(false) { continue; }
                let mut w = cw_wire::WireWriter::new();
                self.player_serialize_view(k, &mut w);
                self.hooks.serialize_view(k, &mut w);
                payloads.insert(h, w.into_vec());
            }
        }
        self.net.send_states(|h, w| { if let Some(p) = payloads.get(&h) { w.put_data(p); } });
    }

    /// `UnityRuntime.EndOfFrame`: `Routine.RunAll(true)`, then the queued `Object.Destroy`s
    fn end_of_frame(&mut self) {
        self.collect_answers();
        self.run_routines(true);
        for h in std::mem::take(&mut self.pending_destroy) { self.net.remove_view(h); self.all_views.retain(|v| *v != h); self.view_owner.remove(&h); }
    }

    /// the worker thread's answers become `isDone` requests; registrations are fire-and-forget (`HttpMasterServer`)
    fn collect_answers(&mut self) {
        for a in self.backend.drain() {
            match a.kind {
                // `SaveMasteringStats`' callbacks are empty delegates: nothing waits for the answer
                Kind::Register | Kind::Heartbeat | Kind::Unlist | Kind::SaveMastering => {
                    if !a.ok() { let m = format!("[net] master server {:?}: {} {}", a.kind, a.status, a.error.clone().unwrap_or_default()); self.print(m); }
                }
                _ => { self.answers.insert(a.ticket, a); }
            }
        }
    }
}

/// one frame's wall time by section (`--cw-perf`, Rust only)
#[derive(Clone, Debug, Default)]
pub struct FrameProfile {
    pub sections: Vec<(&'static str, u32)>,
    pub fixed_steps: u32,
    last: Option<std::time::Instant>,
}
impl FrameProfile {
    fn start(mut self) -> Self { self.sections.clear(); self.fixed_steps = 0; self.last = Some(std::time::Instant::now()); self }
    fn mark(&mut self, name: &'static str) {
        let now = std::time::Instant::now();
        if let Some(l) = self.last { self.sections.push((name, (now - l).as_micros() as u32)); }
        self.last = Some(now);
    }
    /// `physics 0.1 fixed 3.2 (3 steps) ...` in ms
    pub fn describe(&self) -> String {
        self.sections.iter().map(|(n, us)| if *n == "fixed" { format!("{n} {:.1} ({} steps)", *us as f64 / 1000.0, self.fixed_steps) } else { format!("{n} {:.1}", *us as f64 / 1000.0) }).collect::<Vec<_>>().join(" ")
    }
}
