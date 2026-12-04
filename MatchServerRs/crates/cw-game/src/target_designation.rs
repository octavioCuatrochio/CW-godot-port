//! Phase 10, Target Designation: `ServerTargetDesignationGame` (rounds, win counts, auto team balance, team spawns), the
//! level's `Placement` (`placement_N` pools: the zone, its trigger, plant / defuse progress, the beacon and its `Launch`
//! countdown), the `server_placement` entity (`ServerEntity.StartAsPlacement` / `PlacementStartEnum` / its `CallLateUpdate`),
//! the `server_beacon` entity with its `diffuse` trigger, and the player side (`ServerNetPlayer.Placement`, `EnablePlacement`,
//! `DisablePlacement`, `TacticalExplosion`, the `Kill` / `ChooseTeamFromClientBase` parts).
//!
//! C# behaviour kept:
//! - `UpdateMatch`'s time-out branch checks `placement.IsWaitingOrDeplacing` only when no bomb is placed, so it is always
//!   false there (the `beacon_failed_bomber` radio never plays on a time-out).
//! - `Placement.StopBeacon` returns when the caller is not the planter (`_player != user`), also when nobody plants.
//! - the beacon gets two entity ids (`state.ID = NextEntityID; Init()` takes another).
//! - `DespawnPlacement` returns the beacon to its pool but leaves it in `serverEntities` until `ClearEntities`.
//! - `Placement.PlayerID` is `NoID2` once bombed (there is no `bombed` state change anywhere: never).
//!
//! Experience (`BeaconExp`, defuse x1.5 / x3, `Exp(20)` on explode) and `ContractsEngine.DisarmExplode` are Phase 11.
use crate::entities::{entity_type, EntityPool, EntityRef, LOCK_ROTATION, NO_ID};
use crate::globals::MODE_TARGET_DESIGNATION;
use crate::lang::Str;
use crate::player::{ETimer, PlayerKey};
use crate::routines::{Owner, Step, Wait};
use crate::world::{BackendApi, LevelPlacement, MatchState, Spawn, World};
use cw_math::Vector3;
use cw_net::Transport;
use cw_physics::{ColliderId, StaticColliderInput};
use cw_wire::Arg;

/// `PlacementState`
pub mod placement_state {
    pub const NONE: i32 = 0;
    pub const PREPARING: i32 = 1;
    pub const READY: i32 = 2;
    pub const PLACING: i32 = 3;
    pub const WAITING_BOMBER: i32 = 4;
    pub const DEPLACING: i32 = 5;
    pub const BOMBED: i32 = 6;
}

/// `RadioEnum` (the Target Designation members)
pub mod radio {
    pub const BEACON_REQUEST_START: i32 = 0;
    pub const BEACON_REQUEST_BOMBER: i32 = 1;
    pub const BEACON_RECIEVED: i32 = 2;
    pub const BEACON_PLACING: i32 = 3;
    pub const BEACON_PLACING2_BOMBER: i32 = 4;
    pub const BEACON_PLACING3: i32 = 5;
    pub const BEACON_FAILED_BOMBER: i32 = 6;
    pub const BEACON_SUCCEED_BOMBER: i32 = 7;
    pub const BEACON_SUCCEED2: i32 = 8;
    pub const BEACON_DANGER: i32 = 10;
    pub const BEACON_DEPLOYED: i32 = 11;
    pub const BEACON_DIFUSE: i32 = 12;
}

/// `ChatInfo.gameflow_message` / `network_message`
pub const CHAT_GAMEFLOW: i32 = 4;
pub const CHAT_NETWORK: i32 = 5;
/// `IDUtil.NoID2`
const NO_ID2: i32 = -2;
/// `TacticalExplosion`: players closer than this die
const TACTICAL_EXPLOSION_RADIUS: f32 = 20.0;
/// `ServerNetPlayer.Kill(self, 123, ...)`: the suicide method
const METHOD_SUICIDE: i32 = 123;

/// the spawned `Placement` component of a `placement_N` pool item
#[derive(Clone, Debug)]
pub struct Placement {
    pub index: i32,
    /// `PointType` (`PlacementType`)
    pub point_type: i32,
    /// `transform.position`
    pub pos: Vector3,
    pub plaecement_progress: f32,
    pub state: i32,
    /// `_player`
    pub player: Option<PlayerKey>,
    /// `_beacon`
    pub beacon: Option<EntityRef>,
    /// `_placmentSpamTimer`
    pub spam_timer: ETimer,
    /// `_endTime`
    pub end_time: f32,
    /// the item's trigger while `collider.enabled`
    pub trigger: Option<ColliderId>,
}

impl Placement {
    fn new(lp: &LevelPlacement) -> Self {
        Self { index: lp.index, point_type: lp.point_type, pos: lp.pos, plaecement_progress: 0.0, state: placement_state::PREPARING, player: None, beacon: None,
            spam_timer: ETimer::default(), end_time: -1.0, trigger: None }
    }
    pub fn is_ready_or_placing(&self) -> bool { self.state == placement_state::READY || self.state == placement_state::PLACING }
    pub fn is_waiting_or_deplacing(&self) -> bool { self.state == placement_state::WAITING_BOMBER || self.state == placement_state::DEPLACING }
    /// `ElapsedTime`
    pub fn elapsed_time(&self, now: f32) -> i32 { cw_math::mathf::max(self.end_time - now, 0.0) as i32 }
}

/// the Target Designation fields of the mode (`ServerTargetDesignationGame`, `BaseGame.placement`)
#[derive(Clone, Debug, Default)]
pub struct TdFlow {
    pub need_auto_team_balance: bool,
    pub win_count_fix: bool,
    pub spawns_bear: Vec<Spawn>,
    pub spawns_usec: Vec<Spawn>,
    pub placement: Option<Placement>,
}

impl<T: Transport, B: BackendApi> World<T, B> {
    fn td(&self) -> &TdFlow { &self.game.as_ref().expect("Peer.ServerGame").flow.td }
    fn td_mut(&mut self) -> &mut TdFlow { &mut self.game.as_mut().expect("Peer.ServerGame").flow.td }
    pub(crate) fn is_target_designation(&self) -> bool { self.game.as_ref().map(|g| g.mode == MODE_TARGET_DESIGNATION).unwrap_or(false) }
    pub fn placement(&self) -> Option<&Placement> { self.game.as_ref()?.flow.td.placement.as_ref() }
    fn placement_mut(&mut self) -> Option<&mut Placement> { self.game.as_mut()?.flow.td.placement.as_mut() }

    /// `Main.GameModeInfo.isBearPlacement`
    pub(crate) fn is_bear_placement(&self) -> bool {
        let mi = self.info.map_index;
        self.globals.maps.get(mi as usize).and_then(|m| m.mode_info(self.info.game_mode)).and_then(|v| v.get("isBearPlacement"))
            .map(|v| v.as_bool().unwrap_or_else(|| v.as_f64().map(|f| f != 0.0).unwrap_or(false))).unwrap_or(false)
    }

    // ================================================================== BaseServerGame helpers
    /// `Radio(radio, IsBear)`: the team's players in a team game, everyone otherwise
    pub(crate) fn radio_team(&mut self, radio: i32, is_bear: bool) {
        let team = self.game.as_ref().map(|g| g.is_team_game()).unwrap_or(false);
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys {
            if !team || self.players[k].is_bear() == is_bear { self.to_client(k, "RadioFromServer", vec![Arg::Int(radio)]); }
        }
    }

    /// `BaseServerGame.TacticalExplosion(pos)`
    fn tactical_explosion(&mut self, pos: Vector3) {
        let keys = self.game.as_ref().unwrap().server_net_players.clone();
        for k in keys {
            if !self.players.get(k).map(|p| p.active).unwrap_or(false) { continue; }
            let pp = self.player_position(k);
            if self.players[k].is_alive() && (pp - pos).magnitude() < TACTICAL_EXPLOSION_RADIUS {
                self.stats_suicide(k, k);
                let id = self.players[k].id();
                self.player_kill(k, k, METHOD_SUICIDE, false, id, "tactical", (pp - pos).normalized(), 0);
            }
            let idx = self.game.as_ref().unwrap().flow.placement_index;
            self.to_client(k, "TacticalExplosionFromServer", vec![Arg::Vec3(pos), Arg::Int(idx)]);
        }
    }

    // ================================================================== BaseGame placement
    /// `BaseGame.SpawnPlacement(index)`: the `placement_N` pool item, then `placement.Enable()`
    fn spawn_placement(&mut self, index: i32) {
        self.game.as_mut().unwrap().flow.placement_index = index;
        let Some(lp) = self.level.placements.iter().find(|p| p.index == index).cloned() else {
            self.print(format!("[cw] exception: SpawnPlacement: no pool placement_{index} (NullReferenceException)"));
            return;
        };
        self.td_mut().placement = Some(Placement::new(&lp));
        self.placement_enable();
    }

    /// `BaseGame.DespawnPlacement()`: `Placement.OnPoolDespawn` (the beacon back to its pool, the collider off), `StopAll`
    pub(crate) fn despawn_placement(&mut self) {
        if let Some(p) = self.td_mut().placement.take() {
            if let Some(b) = p.beacon { self.entity_despawn(b); }
            if let Some(t) = p.trigger { self.remove_trigger(t); }
            self.stop_all(Owner::Placement);
        }
        self.game.as_mut().unwrap().flow.placement_index = -1;
    }

    /// `FindPlacement()`: the `placement_0..2` objects `GameObject.Find` sees, one `Random.value` each; the largest wins
    fn find_placement(&mut self) -> Option<i32> {
        let mut list = Vec::new();
        let mut list2 = Vec::new();
        for i in 0..3 {
            if self.level.placements.iter().any(|p| p.index == i && p.findable) {
                list.push(i);
                list2.push(self.urandom.value());
            }
        }
        // `list[0]` of an empty list: ArgumentOutOfRangeException
        if list.is_empty() { self.print("[cw] exception: FindPlacement: no placement_N (ArgumentOutOfRangeException)"); return None; }
        let mut idx = list[0];
        let mut num = list2[0];
        for j in 1..list2.len() { if list2[j] > num { idx = list[j]; num = list2[j]; } }
        Some(idx)
    }

    fn add_trigger(&mut self, name: &str, shape: &cw_physics::ShapeInput, shape_xf: &cw_physics::Transform3D, xf: &cw_physics::Transform3D, layer: u32) -> Option<ColliderId> {
        let sc = self.scene.as_mut()?;
        let input = StaticColliderInput { shape: shape.clone(), transform: *xf, shape_transform: *shape_xf, layer, is_trigger: true, collider_id: 0, material: None };
        let id = sc.physics.bridge.add_static_collider(&input)?;
        sc.physics.colliders.insert(id, crate::level_physics::LevelCollider { go: usize::MAX, name: name.to_string(), layer: layer as i32, is_trigger: true,
            forward: Vector3::FORWARD, tag: "Untagged".into(), material_name: "Default (Instance)".into() });
        Some(id)
    }
    fn remove_trigger(&mut self, id: ColliderId) {
        if let Some(sc) = self.scene.as_mut() { sc.physics.bridge.remove_collider(id); sc.physics.colliders.remove(&id); }
    }

    /// `placement.collider.enabled = on`
    fn placement_set_collider(&mut self, on: bool) {
        let Some(p) = self.placement() else { return };
        let (index, has) = (p.index, p.trigger.is_some());
        if on == has { return; }
        if on {
            let Some(lp) = self.level.placements.iter().find(|l| l.index == index).cloned() else { return };
            let Some((shape, sxf, xf, layer)) = lp.trigger.as_ref() else { return };
            let id = self.add_trigger(&lp.name, shape, sxf, xf, *layer);
            if let Some(p) = self.placement_mut() { p.trigger = id; }
        } else if let Some(id) = self.placement_mut().and_then(|p| p.trigger.take()) {
            self.remove_trigger(id);
        }
    }

    // ================================================================== Placement
    /// `Placement.Enable()`
    fn placement_enable(&mut self) {
        self.placement_clear();
        self.placement_set_collider(true);
        if let Some(p) = self.placement_mut() { p.state = placement_state::PREPARING; }
    }

    /// `Placement.Clear()`
    fn placement_clear(&mut self) {
        if let Some(p) = self.placement_mut() { p.state = placement_state::NONE; }
        self.stop_all(Owner::Placement);
        self.placement_disable();
    }

    /// `Placement.Disable()`
    fn placement_disable(&mut self) {
        let Some(p) = self.placement_mut() else { return };
        p.plaecement_progress = 0.0;
        let beacon = p.beacon.take();
        if let Some(b) = beacon { self.remove_entity(b); }
        self.placement_set_collider(false);
        if let Some(p) = self.placement_mut() { p.player = None; }
    }

    /// `Placement.PlayerID`
    pub fn placement_player_id(&self) -> i32 {
        let Some(p) = self.placement() else { return NO_ID };
        match p.player {
            None => NO_ID,
            Some(_) if p.state == placement_state::BOMBED => NO_ID2,
            Some(k) => self.players[k].id(),
        }
    }

    /// `Placement.StartBeacon(user, difuse)`
    fn start_beacon(&mut self, user: PlayerKey, difuse: bool) {
        let Some(p) = self.placement_mut() else { return };
        if difuse {
            if p.state != placement_state::WAITING_BOMBER { return; }
            p.state = placement_state::DEPLACING;
        } else {
            if p.state != placement_state::READY { return; }
            p.state = placement_state::PLACING;
            p.plaecement_progress = 0.0;
        }
        p.player = Some(user);
    }

    /// `Placement.StopBeacon(user, difuse)`
    pub(crate) fn stop_beacon(&mut self, user: PlayerKey, difuse: bool) {
        let Some(p) = self.placement_mut() else { return };
        if p.player != Some(user) { return; }
        if difuse {
            if p.state == placement_state::DEPLACING { p.state = placement_state::WAITING_BOMBER; p.plaecement_progress = 1.0; }
        } else if p.state == placement_state::PLACING {
            p.state = placement_state::READY;
            p.plaecement_progress = 0.0;
        }
    }

    /// `Placement.Advance(user, difuse)`
    fn advance(&mut self, user: PlayerKey, difuse: bool) {
        let now = self.now_f();
        let tick = 1.0 / crate::movement::G_TICKRATE as f32;
        let bear_placement = self.is_bear_placement();
        let Some(p) = self.placement() else { return };
        if difuse {
            if p.player != Some(user) || p.state != placement_state::DEPLACING { return; }
            let rate = self.mode_info_float("beaconDePlacing", 0.0);
            let mult = self.players[user].difuse_mult;
            let p = self.placement_mut().unwrap();
            p.plaecement_progress -= tick / rate * mult;
            p.plaecement_progress = cw_math::mathf::clamp01(p.plaecement_progress);
            if p.plaecement_progress == 0.0 && p.beacon.is_some() { self.diffuse_beacon(); }
        } else if p.state == placement_state::PLACING && p.player == Some(user) {
            let rate = self.mode_info_float("beaconPlacing", 0.0);
            let mult = self.players[user].plant_mult;
            let p = self.placement_mut().unwrap();
            if p.spam_timer.elapsed(now) > 5.0 { p.spam_timer.stop(); }
            if p.plaecement_progress == 0.0 && p.spam_timer.elapsed(now) == 0.0 {
                self.radio_team(radio::BEACON_PLACING, bear_placement);
                self.placement_mut().unwrap().spam_timer.start(now);
            }
            let p = self.placement_mut().unwrap();
            p.plaecement_progress += tick / rate * mult;
            p.plaecement_progress = cw_math::mathf::clamp01(p.plaecement_progress);
            if p.plaecement_progress == 1.0 && p.beacon.is_none() { self.place_beacon(); }
        }
    }

    /// `Placement.PlaceBeacon()`
    fn place_beacon(&mut self) {
        let Some(k) = self.placement().and_then(|p| p.player) else { return };
        let nick = self.players[k].nick();
        let m = self.s(Str::PlayerPlacedMarker).to_string();
        self.event_message(&nick, CHAT_GAMEFLOW, &m);
        self.radio_all(radio::BEACON_DEPLOYED);
        let now = self.now_f();
        {
            let p = self.placement_mut().unwrap();
            p.state = placement_state::WAITING_BOMBER;
            p.end_time = now;
        }
        self.placement_set_collider(false);
        // PoolManager["server_beacon"].Spawn() (null without the pool: the C# throws on `.GetComponent`)
        let Some(e) = self.entity_spawn(EntityPool::Beacon) else { self.print("[cw] exception: PlaceBeacon: server_beacon (NullReferenceException)"); return };
        if let Some(p) = self.placement_mut() { p.beacon = Some(e); }
        self.ent_mut(e).state.type_ = entity_type::BEACON;
        // `FindChild("diffuse").isTrigger = true`: an Area3D at the item's transform (it follows the transform in SyncAll)
        let diffuse = self.scene.as_ref().and_then(|s| s.entities.diffuse.clone());
        if let Some(df) = diffuse {
            let (pos, rot) = (self.ent(e).position, self.ent(e).rotation);
            let xf = crate::entities::diffuse_xf(pos, rot, &df.local);
            let id = self.add_trigger("diffuse", &df.shape, &df.shape_xf, &xf, df.layer);
            self.ent_mut(e).diffuse = id;
        }
        // transform.position = player.Position + up * 0.3 + rootCamera.forward * 0.5
        let fwd = self.objs.get_mut(&k).and_then(|o| { let c = o.obj.root_camera?; Some(o.obj.rig.rotation(c) * Vector3::FORWARD) }).unwrap_or(Vector3::FORWARD);
        let pos = self.player_position(k) + Vector3::UP * 0.3 + fwd * 0.5;
        self.ent_mut(e).position = pos;
        // rigidbody.velocity = zero; constraints = FreezeRotation
        self.entity_add_body(e, pos, Vector3::ZERO, LOCK_ROTATION);
        let id = self.next_entity_id();
        self.ent_mut(e).state.id = id;
        self.entity_init_state(e);
        self.add_entity(e);
        let be = self.globals.beacon_exp;
        self.exp(k, be, 0.0, false);
        // Routine.Start(this, Launch()): runs to its first await
        let nested = self.start_real_wait(Owner::Placement, 30.0);
        self.start_routine(Owner::Placement, Wait::Routine(nested), Step::PlacementLaunch { stage: 0 });
    }

    /// `Placement.DiffuseBeacon()`
    fn diffuse_beacon(&mut self) {
        let Some(k) = self.placement().and_then(|p| p.player) else { return };
        let nick = self.players[k].nick();
        let m = self.s(Str::PlayerDifuseMarker).to_string();
        self.event_message(&nick, CHAT_GAMEFLOW, &m);
        let (be, now) = (self.globals.beacon_exp, self.now_f());
        let el = self.placement().map(|p| p.elapsed_time(now)).unwrap_or(0);
        self.exp(k, if el <= 5 { be * 1.5 * 2.0 } else { be * 1.5 }, 0.0, false);
        let map = self.info.map_index;
        if let Err(e) = self.contracts_disarm_explode(k, map, true) { self.print(format!("[cw] exception: DiffuseBeacon: {e}")); return; }
        self.stop_all(Owner::Placement);
        self.placement_disable();
        let bear_placement = self.is_bear_placement();
        self.radio_all(radio::BEACON_DIFUSE);
        self.radio_team(radio::BEACON_FAILED_BOMBER, bear_placement);
        self.round_pre_end();
        self.bear_wins(!bear_placement);
        if let Some(p) = self.placement_mut() { p.player = None; }
    }

    /// `Placement.Launch()` after an await
    pub(crate) fn placement_launch_step(&mut self, id: u64, stage: u8) {
        let bear_placement = self.is_bear_placement();
        let wait = |w: &mut Self, secs: f32, next: u8| {
            let nested = w.start_real_wait(Owner::Placement, secs);
            w.set_routine(id, Wait::Routine(nested), Step::PlacementLaunch { stage: next });
        };
        match stage {
            0 => {
                let t = self.now_f() + self.mode_info_float("beaconTimer", 0.0);
                if let Some(p) = self.placement_mut() { p.end_time = t; }
                self.radio_team(radio::BEACON_PLACING2_BOMBER, bear_placement);
                wait(self, 7.0, 1);
            }
            1 => { self.radio_team(radio::BEACON_PLACING3, bear_placement); wait(self, 5.0, 2); }
            2 => { self.radio_team(radio::BEACON_SUCCEED_BOMBER, bear_placement); wait(self, 6.0, 3); }
            3 => { self.radio_team(radio::BEACON_DANGER, bear_placement); wait(self, 12.0, 4); }
            4 => {
                if let Some(p) = self.placement().and_then(|p| p.player) {
                    self.exp(p, 20.0, 0.0, false);
                    let map = self.info.map_index;
                    if let Err(e) = self.contracts_disarm_explode(p, map, false) { self.print(format!("[cw] exception: Placement.Launch: {e}")); self.finish_routine(id); return; }
                }
                self.placement_disable();
                let Some(pos) = self.placement().map(|p| p.pos) else { self.finish_routine(id); return };
                self.tactical_explosion(pos);
                wait(self, 3.0, 5);
            }
            _ => {
                self.finish_routine(id);
                self.radio_team(radio::BEACON_SUCCEED2, bear_placement);
                self.round_pre_end();
                self.bear_wins(bear_placement);
                self.placement_clear();
            }
        }
    }

    // ================================================================== the server_placement entity
    /// `ServerEntity.StartAsPlacement()`: `Init()`, then `PlacementStartEnum` to its first await
    fn start_as_placement(&mut self, e: EntityRef) {
        self.entity_init_state(e);
        self.ent_mut(e).state.placement_state = placement_state::PREPARING;
        let owner = Owner::Entity(e);
        let nested = self.start_real_wait(owner, 2.0);
        self.start_routine(owner, Wait::Routine(nested), Step::PlacementEntity { e, stage: 0 });
    }

    /// `ServerEntity.PlacementStartEnum()` after an await
    pub(crate) fn placement_entity_step(&mut self, id: u64, e: EntityRef, stage: u8) {
        let bear_placement = self.is_bear_placement();
        let owner = Owner::Entity(e);
        match stage {
            0 => {
                self.radio_team(radio::BEACON_REQUEST_START, bear_placement);
                let nested = self.start_real_wait(owner, 18.0);
                self.set_routine(id, Wait::Routine(nested), Step::PlacementEntity { e, stage: 1 });
            }
            1 => {
                self.radio_team(radio::BEACON_REQUEST_BOMBER, bear_placement);
                self.ent_mut(e).state.marker = true;
                let Some(p) = self.placement_mut() else {
                    self.print("[cw] exception: PlacementStartEnum: Placement is null (NullReferenceException)");
                    self.finish_routine(id);
                    return;
                };
                p.state = placement_state::READY;
                self.ent_mut(e).state.placement_state = placement_state::READY;
                let nested = self.start_real_wait(owner, 7.0);
                self.set_routine(id, Wait::Routine(nested), Step::PlacementEntity { e, stage: 2 });
            }
            _ => {
                self.finish_routine(id);
                self.radio_team(radio::BEACON_RECIEVED, bear_placement);
            }
        }
    }

    /// the placement branch of `ServerEntity.CallLateUpdate` (false: `Placement` is null, the C# throws out of `OnLateUpdate`)
    pub(crate) fn placement_entity_late_update(&mut self, e: EntityRef) -> bool {
        let now = self.now_f();
        let Some(p) = self.placement() else { return false };
        let (state, progress, elapsed) = (p.state, p.plaecement_progress, p.elapsed_time(now));
        let pid = self.placement_player_id();
        let st = &mut self.ent_mut(e).state;
        st.placement_state = state;
        st.player_id = pid;
        st.sonar_time = elapsed;
        st.plaecement_progress = progress;
        true
    }

    // ================================================================== the player side
    /// `ServerNetPlayer.Placement(difuse)`
    pub(crate) fn player_placement(&mut self, k: PlayerKey, difuse: bool) {
        if self.players[k].u_input.get_key(crate::movement::ukey::INTERACTION) {
            self.start_beacon(k, difuse);
            self.advance(k, difuse);
        } else {
            self.stop_beacon(k, difuse);
        }
    }

    /// `ServerNetPlayer.EnablePlacement(pointType)` / `DisablePlacement()`
    pub(crate) fn enable_placement(&mut self, k: PlayerKey, point_type: i32) { self.to_client(k, "EnablePlacementFromServer", vec![Arg::Int(point_type)]); }
    pub(crate) fn disable_placement(&mut self, k: PlayerKey) { self.to_client(k, "DisablePlacementFromServer", vec![]); }

    /// `BaseGame.isInFirstTenSeconds`
    pub(crate) fn is_in_first_ten_seconds(&self) -> bool {
        let next = self.game.as_ref().map(|g| g.flow.next_event_time).unwrap_or(0.0);
        next - self.now_f() > self.mode_info_float("matchRoundTime", 0.0) - 10.0
    }

    // ================================================================== ServerTargetDesignationGame
    fn td_keys(&self) -> Vec<PlayerKey> { self.game.as_ref().unwrap().server_net_players.clone() }
    fn all_bear_dead(&self) -> bool { self.td_keys().iter().all(|&k| { let p = &self.players[k]; !( !p.is_spectactor() && p.is_bear() && p.is_alive()) }) }
    fn all_usec_dead(&self) -> bool { self.td_keys().iter().all(|&k| { let p = &self.players[k]; !( !p.is_spectactor() && !p.is_bear() && p.is_alive()) }) }
    fn bear_count(&self) -> i32 { self.td_keys().iter().filter(|&&k| !self.players[k].is_spectactor() && self.players[k].is_bear()).count() as i32 }
    fn usec_count(&self) -> i32 { self.td_keys().iter().filter(|&&k| !self.players[k].is_spectactor() && !self.players[k].is_bear()).count() as i32 }
    /// `AwaitingBomb()`
    fn awaiting_bomb(&self) -> bool { self.placement().map(|p| p.is_waiting_or_deplacing()).unwrap_or(false) }

    /// `MainInitialize`: the team spawn points (`isTeam`, by `isBear`)
    pub(crate) fn td_main_initialize(&mut self) {
        let (mut bear, mut usec) = (Vec::new(), Vec::new());
        for p in self.level.spawn_points.iter().filter(|p| p.active && p.is_team) {
            let s = Spawn { pos: p.pos, euler: p.euler };
            if p.is_bear { bear.push(s); } else { usec.push(s); }
        }
        let td = self.td_mut();
        td.spawns_bear = bear;
        td.spawns_usec = usec;
        // spawnRandomBear / spawnRanomdUsec.InitNew(count): no random draw (CircleRandom.InitNew), and getSpawnPoint does not use them
    }

    /// `UpdateMatch`
    pub(crate) fn update_match_td(&mut self) {
        let state = self.game.as_ref().unwrap().state;
        match state {
            MatchState::Stoped | MatchState::Alone => {
                if !self.stop_on_quit() {
                    let n = self.game_player_count();
                    if n > 1 { self.match_start(); self.round_start(); }
                    else if self.all_bear_dead() && self.all_usec_dead() && n == 1 { self.match_start(); self.alone_start(); }
                }
            }
            MatchState::RoundGoing => {
                if self.stop_on_all_exit() { return; }
                let no_bomb_placed = !self.awaiting_bomb();
                let flag = self.all_usec_dead() && self.usec_count() != 0;
                let flag2 = self.all_bear_dead() && self.bear_count() != 0 && no_bomb_placed;
                let flag3 = self.all_usec_dead() && flag2;
                if flag2 || flag3 { self.round_pre_end(); self.bear_wins(false); }
                else if flag { self.round_pre_end(); self.bear_wins(true); }
                else if self.on_next_time_event() && no_bomb_placed {
                    match self.placement() {
                        Some(p) => { if p.is_waiting_or_deplacing() { let b = self.is_bear_placement(); self.radio_team(radio::BEACON_FAILED_BOMBER, b); } }
                        None => { self.print("[cw] exception: UpdateMatch: placement is null (NullReferenceException)"); return; }
                    }
                    self.round_pre_end();
                    self.bear_wins(false);
                }
            }
            MatchState::RoundPreEnded => {
                if self.now_f() + 4.0 > self.game.as_ref().unwrap().flow.next_event_time { self.round_end(); }
            }
            MatchState::RoundEnded => {
                if self.on_next_time_event() && !self.stop_on_all_exit() {
                    let needed = self.mode_info_int_pub("matchNeededKills");
                    let f = &self.game.as_ref().unwrap().flow;
                    if f.usec_win_count >= needed || f.bear_win_count >= needed { self.match_end(); } else { self.round_start(); }
                }
            }
            MatchState::MatchResult => {
                if self.on_next_time_event() { self.game.as_mut().unwrap().state = MatchState::Stoped; }
            }
            MatchState::MatchStarted => {}
        }
    }

    /// the part of `AloneStart` after the base
    pub(crate) fn td_alone_start(&mut self) {
        self.despawn_placement();
        for k in self.td_keys() { self.disable_placement(k); }
        for k in self.td_keys() { self.base_server_spawn(k, None); }
    }

    /// the part of `RoundStart` before the base (`winCountFix`, `AutoTeamBalance`)
    pub(crate) fn td_round_start_before(&mut self) {
        self.td_mut().win_count_fix = true;
        self.auto_team_balance();
    }

    /// the part of `RoundStart` after the base: the round timer, the placement, its entity, the players
    pub(crate) fn td_round_start_after(&mut self) {
        let t = self.now_f() + self.mode_info_float("matchRoundTime", 0.0);
        self.game.as_mut().unwrap().flow.next_event_time = t;
        self.despawn_placement();
        let Some(idx) = self.find_placement() else { return };
        self.spawn_placement(idx);
        let Some(e) = self.entity_spawn(EntityPool::Placement) else { self.print("[cw] exception: RoundStart: server_placement (NullReferenceException)"); return };
        let Some((point_type, pos)) = self.placement().map(|p| (p.point_type, p.pos)) else { return };
        let bear_placement = self.is_bear_placement();
        {
            let it = self.ent_mut(e);
            it.state.type_ = entity_type::PLACEMENT;
            it.state.point_type = point_type;
            it.state.is_bear = bear_placement;
            it.position = pos;
        }
        self.start_as_placement(e);
        self.add_entity(e);
        for k in self.td_keys() { self.enable_placement(k, point_type); }
        for k in self.td_keys() { self.base_server_spawn(k, None); }
    }

    /// the part of `RoundPreEnd` before the base (the auto balance warning, `placement.Clear()`)
    pub(crate) fn td_round_pre_end_before(&mut self) {
        // ClientLeagueSystem.IsLeagueGame is false on a dedicated server
        if (self.usec_count() - self.bear_count()).abs() >= 2 && !self.td().need_auto_team_balance {
            self.td_mut().need_auto_team_balance = true;
            let m = self.s(Str::AutoTeamBalance).to_string();
            self.event_message("", CHAT_NETWORK, &m);
        }
        if self.placement().is_some() { self.placement_clear(); }
    }

    /// the part of `RoundEnd` before the base
    pub(crate) fn td_round_end_before(&mut self) {
        self.despawn_placement();
        for k in self.td_keys() { self.disable_placement(k); }
    }

    /// `BearWins`'s `winCountFix` part (before the base)
    pub(crate) fn td_bear_wins(&mut self, bear_wins: bool) {
        if !self.td().win_count_fix { return; }
        let f = &mut self.game.as_mut().unwrap().flow;
        if bear_wins { f.bear_win_count += 1; } else { f.usec_win_count += 1; }
        f.td.win_count_fix = false;
    }

    /// `getSpawnPoint(isBear)`: the team's spawn farthest from its closest live player (the first on ties; `spawns[0]` throws
    /// on an empty list)
    pub(crate) fn get_spawn_point_td(&mut self, is_bear: bool) -> Option<Spawn> {
        let list = if is_bear { self.td().spawns_bear.clone() } else { self.td().spawns_usec.clone() };
        let first = *list.first()?;
        let live: Vec<Vector3> = self.td_keys().into_iter().filter(|&k| !self.players[k].is_dead_or_spectactor()).map(|k| self.player_position(k)).collect();
        let mut result = first;
        let mut num = 0.0f32;
        for s in &list {
            let mut num2 = f32::MAX;
            for p in &live { let m = (*p - s.pos).magnitude(); if m <= num2 { num2 = m; } }
            if num2 > num { result = *s; num = num2; }
        }
        Some(result)
    }

    /// `AutoTeamBalance()`
    fn auto_team_balance(&mut self) {
        if !self.td().need_auto_team_balance { return; }
        self.td_mut().need_auto_team_balance = false;
        let keys = self.td_keys();
        let (mut bears, mut usecs): (Vec<PlayerKey>, Vec<PlayerKey>) = (Vec::new(), Vec::new());
        for &k in &keys {
            if self.players[k].is_spectactor() { continue; }
            if self.players[k].is_bear() { bears.push(k); } else { usecs.push(k); }
        }
        let lxp = |w: &Self, k: PlayerKey| -> i32 { let p = &w.players[k]; if p.player_info.nick != "unknown" { p.player_info.level.wrapping_mul(10).wrapping_add(p.player_info.points) } else { 0 } };
        let bk: Vec<i32> = bears.iter().map(|&k| lxp(self, k)).collect();
        let uk: Vec<i32> = usecs.iter().map(|&k| lxp(self, k)).collect();
        let mut bi: Vec<usize> = (0..bears.len()).collect();
        let mut ui: Vec<usize> = (0..usecs.len()).collect();
        cw_dotnet::sort::sort_by(&mut bi, |&a, &b| bk[a].wrapping_sub(bk[b]));
        cw_dotnet::sort::sort_by(&mut ui, |&a, &b| uk[a].wrapping_sub(uk[b]));
        // list[0] = the usecs, list[1] = the bears
        let mut list: [Vec<PlayerKey>; 2] = [ui.into_iter().map(|i| usecs[i]).collect(), bi.into_iter().map(|i| bears[i]).collect()];
        let n = (list[1].len() as i32 - list[0].len() as i32).abs();
        for _ in 0..n {
            let (c0, c1) = (list[0].len() as i32, list[1].len() as i32);
            if c0 - c1 >= 1 { let k = list[0].remove(0); list[1].push(k); }
            else if c1 - c0 >= 1 { let k = list[1].remove(0); list[0].push(k); }
        }
        for k in self.td_keys() {
            if self.players[k].is_spectactor() { continue; }
            let id = self.players[k].id();
            for i in 0..list[0].len() {
                let other = list[0][i];
                if self.players[other].id() == id && self.players[k].is_bear() { self.choose_team_from_client_base(k, 1); }
            }
            for i in 0..list[1].len() {
                let other = list[1][i];
                if self.players[other].id() == id && !self.players[k].is_bear() { self.choose_team_from_client_base(k, 0); }
            }
        }
    }
}
