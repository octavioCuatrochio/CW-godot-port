//! The server's thrown entities: `ServerEntity` / `BaseEntity` / `EntityState` (ServerEntity.cs, BaseEntity.cs, EntityState.cs)
//! and their part of `BaseServerGame` (`AddEntity`, `RemoveEntity`, `ClearEntities`, `Explosion`, `MortarExplosion` +
//! `MortarExplosionEnum`, `GrenadeExplosion`, `SonarTick`, the entities' `CallLateUpdate`, `SerializeList(serverEntities)`).
//!
//! - The `server_grenade` and `server_marker` pools of `server_add` (16 items each, layer 31): a Rigidbody (mass 3, drag 0.3,
//!   angularDrag 0.5, continuous collision) with a capsule (grenade) or a box (marker) and the `lightDrop` physic material.
//!   In the C# port the Rigidbody is a Godot `RigidBody3D` on Jolt (`PhysicsBridge.EnsureBody` / `ApplyRigidbody`), simulated
//!   by Godot's physics ticks (60 Hz) and read back into the transform after each frame (`SyncRigidbodies`).
//! - `Init(player, pos, dir, power)` sets `transform.position = pos` and then the velocity. Unity moves the body with the
//!   transform; the port's bridge does not (`SyncAll` skips a simulated body, so the body would start where its frozen pool
//!   item was last synced: the origin after a despawn). The body is placed at `pos` here, as the game code means it.
//! - Placement, beacon and tactical points (Target Designation / Tactical Conquest) are Phase 10; the state's serialization
//!   covers their branches already.
use crate::ammo::kill_streak;
use crate::enums::skills;
use crate::player::PlayerKey;
use crate::routines::{Owner, Step, Wait};
use crate::world::{BackendApi, World};
use crate::pool::Pool;
use cw_data::scene::{ColliderKind, Component, World as SceneWorld};
use cw_data::xform::{basis_transposed, Xf};
use cw_math::{Quaternion, Vector3};
use cw_net::Transport;
use cw_physics::{ColliderId, RigidInput, ShapeInput, Transform3D};
use cw_wire::{Arg, ENetworkStream};

/// the `server_grenade` / `server_marker` pools of `server_add` (16 items each), `server_placement` (4), `server_beacon` (8)
pub const SERVER_GRENADE_POOL_SIZE: usize = 16;
pub const SERVER_MARKER_POOL_SIZE: usize = 16;
pub const SERVER_PLACEMENT_POOL_SIZE: usize = 4;
pub const SERVER_BEACON_POOL_SIZE: usize = 8;
/// `RigidbodyConstraints.FreezeRotation` as the port's axis locks (`AxisLockAngularX/Y/Z`: bits 3..5)
pub const LOCK_ROTATION: u8 = 0b111000;
/// `IDUtil.NoID`
pub const NO_ID: i32 = -1;
/// `RadioEnum.beep`
pub const RADIO_BEEP: i32 = 13;

/// `EntityType`
pub mod entity_type {
    pub const NONE: i32 = -1;
    pub const PLAYER: i32 = 0;
    pub const GRENADE: i32 = 1;
    pub const MORTAR: i32 = 2;
    pub const SONAR: i32 = 3;
    pub const PLACEMENT: i32 = 4;
    pub const BEACON: i32 = 5;
    pub const TACTICAL_POINT: i32 = 6;
}
/// `PlacementType.end`
pub const PLACEMENT_TYPE_END: i32 = 3;
/// `TacticalPointState.neutral`
pub const TACTICAL_POINT_NEUTRAL: i32 = 1;

/// `EntityState` (new: `ID = NoID`, `type = none`, `PointType = end`, `tacticalPointState = neutral`, the rest zero)
#[derive(Clone, Debug, PartialEq)]
pub struct EntityState {
    pub id: i32,
    pub type_: i32,
    pub pos: Vector3,
    pub euler: Vector3,
    pub marker: bool,
    pub is_bear: bool,
    /// `PlacementState` (serialized as a char)
    pub placement_state: i32,
    pub plaecement_progress: f32,
    pub player_id: i32,
    pub sonar_time: i32,
    pub point_type: i32,
    pub usec_count: i32,
    pub bear_count: i32,
    pub players_needed: i32,
    pub tactical_point_state: i32,
    pub tactical_point_num: i32,
    pub capture_progress: f32,
    pub seconds_for_next_point_add: f32,
    pub time: f32,
}

impl Default for EntityState {
    fn default() -> Self {
        Self { id: NO_ID, type_: entity_type::NONE, pos: Vector3::ZERO, euler: Vector3::ZERO, marker: false, is_bear: false, placement_state: 0,
            plaecement_progress: 0.0, player_id: NO_ID, sonar_time: 0, point_type: PLACEMENT_TYPE_END, usec_count: 0, bear_count: 0, players_needed: 0,
            tactical_point_state: TACTICAL_POINT_NEUTRAL, tactical_point_num: 0, capture_progress: 0.0, seconds_for_next_point_add: 0.0, time: 0.0 }
    }
}

impl EntityState {
    /// `EntityState.Serialize` (writing)
    pub fn serialize(&self, s: &mut ENetworkStream) {
        let mut st = self.clone();
        s.ser_int(&mut st.id);
        s.ser_int(&mut st.type_);
        if st.type_ == entity_type::PLACEMENT {
            s.serialize_pos(&mut st.pos);
            s.ser_vector3(&mut st.euler);
            s.ser_bool(&mut st.marker);
            s.ser_bool(&mut st.is_bear);
            s.ser_int(&mut st.player_id);
            let mut c = st.placement_state as u16;
            s.ser_char(&mut c);
            s.ser_float(&mut st.plaecement_progress);
            s.ser_int(&mut st.sonar_time);
            s.ser_enum(&mut st.point_type);
        }
        if st.type_ == entity_type::TACTICAL_POINT {
            let mut v3 = st.tactical_point_state;
            s.ser_int(&mut st.tactical_point_num);
            s.ser_float(&mut st.capture_progress);
            s.ser_int(&mut v3);
            s.ser_int(&mut st.usec_count);
            s.ser_int(&mut st.bear_count);
            s.ser_int(&mut st.players_needed);
        }
        if st.type_ == entity_type::GRENADE || st.type_ == entity_type::MORTAR || st.type_ == entity_type::SONAR || st.type_ == entity_type::BEACON {
            s.serialize_pos(&mut st.pos);
            s.ser_vector3(&mut st.euler);
            s.ser_bool(&mut st.marker);
            s.ser_bool(&mut st.is_bear);
            s.ser_int(&mut st.player_id);
            s.ser_int(&mut st.sonar_time);
        }
    }
}

/// which scene pool an entity comes from
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum EntityPool { Grenade, Marker, Placement, Beacon }

impl EntityPool {
    pub const ALL: [EntityPool; 4] = [EntityPool::Grenade, EntityPool::Marker, EntityPool::Placement, EntityPool::Beacon];
    pub fn name(self) -> &'static str {
        match self { EntityPool::Grenade => "server_grenade", EntityPool::Marker => "server_marker", EntityPool::Placement => "server_placement", EntityPool::Beacon => "server_beacon" }
    }
}

/// a pool item (`ServerEntity` component + its transform)
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct EntityRef { pub pool: EntityPool, pub index: usize }

/// the prefab of a pool's items: the Rigidbody, the collider's shape and material, the layer, the initial pose
#[derive(Clone, Debug)]
pub struct EntityPrefab {
    pub layer: u32,
    pub shape: ShapeInput,
    pub shape_xf: Transform3D,
    pub mass: f32,
    pub drag: f32,
    pub angular_drag: f32,
    pub use_gravity: bool,
    pub collision_detection: i32,
    /// the collider's shared material (`dynamicFriction`, `bounciness`)
    pub material: Option<(f32, f32)>,
    /// the item's world rotation in the scene (the pool items are roots under the pool object)
    pub rotation: Quaternion,
}

impl EntityPrefab {
    /// the first game object named `name` with a Rigidbody and a collider
    pub fn from_world(world: &SceneWorld, name: &str) -> Option<Self> {
        for (go, g) in world.gos.iter().enumerate() {
            if g.name != name { continue; }
            let Some(rb) = g.comps.iter().find_map(|c| if let Component::Rigidbody(r) = c { Some(r.clone()) } else { None }) else { continue };
            let Some(col) = g.comps.iter().find_map(|c| match c { Component::Collider(c) if !matches!(c.kind, ColliderKind::CharacterController { .. }) => Some(c.clone()), _ => None }) else { continue };
            let (shape, shape_xf) = crate::level_physics::collider_shape(world, go, &col.kind, true)?;
            let q = g.world_rot;
            return Some(Self {
                layer: g.layer.clamp(0, 31) as u32, shape, shape_xf, mass: rb.mass, drag: rb.drag, angular_drag: rb.angular_drag, use_gravity: rb.use_gravity,
                collision_detection: rb.collision_detection, material: col.material.as_ref().map(|m| (m.dynamic_friction, m.bounciness)),
                rotation: Quaternion::new(q.x, q.y, q.z, q.w),
            });
        }
        None
    }

    /// `PhysicsBridge.ApplyRigidbody` (+ `ApplyPhysicMaterial`): the Godot body's settings
    fn rigid_input(&self, velocity: Vector3, locked_axes: u8) -> RigidInput {
        let g = |v: Vector3| cw_math::godot::GVec3::new(v.x, v.y, v.z);
        RigidInput {
            mass: self.mass.max(1e-4),
            linear_damp: self.drag.max(0.0),
            angular_damp: self.angular_drag.max(0.0),
            gravity_scale: if self.use_gravity { 1.0 } else { 0.0 },
            ccd: self.collision_detection != 0,
            can_sleep: true,
            friction: self.material.map(|m| m.0).unwrap_or(1.0),
            bounce: self.material.map(|m| m.1).unwrap_or(0.0),
            linear_velocity: g(velocity),
            // CenterOfMassMode.Custom, CenterOfMass = rb.centerOfMass (zero: Unity does not serialize it)
            center_of_mass: Some(g(Vector3::ZERO)),
            locked_axes,
        }
    }
}

/// the `diffuse` child of a `server_beacon` item: a box on the triggers layer the beacon turns into a trigger (`Area3D`), placed
/// relative to the item
#[derive(Clone, Debug)]
pub struct DiffusePrefab { pub layer: u32, pub shape: ShapeInput, pub shape_xf: Transform3D, /** the child's body transform in the item's space */ pub local: Xf }

#[derive(Clone, Debug, Default)]
pub struct EntityPrefabs {
    pub grenade: Option<EntityPrefab>,
    pub marker: Option<EntityPrefab>,
    pub beacon: Option<EntityPrefab>,
    pub diffuse: Option<DiffusePrefab>,
    /// a `server_placement` item (no body: its world rotation)
    pub placement: Option<Quaternion>,
}

impl EntityPrefabs {
    pub fn from_world(world: &SceneWorld) -> Self {
        let placement = world.gos.iter().find(|g| g.name == "server_placement" && g.parent.map(|p| world.gos[p].name == "server_placement").unwrap_or(false))
            .map(|g| Quaternion::new(g.world_rot.x, g.world_rot.y, g.world_rot.z, g.world_rot.w));
        Self { grenade: EntityPrefab::from_world(world, "server_grenade"), marker: EntityPrefab::from_world(world, "server_marker"),
            beacon: EntityPrefab::from_world(world, "server_beacon"), diffuse: DiffusePrefab::from_world(world), placement }
    }
    fn of(&self, p: EntityPool) -> Option<&EntityPrefab> {
        match p { EntityPool::Grenade => self.grenade.as_ref(), EntityPool::Marker => self.marker.as_ref(), EntityPool::Beacon => self.beacon.as_ref(), EntityPool::Placement => None }
    }
    /// the pool has items (the prefab was found in `server_add`)
    pub fn has(&self, p: EntityPool) -> bool { if p == EntityPool::Placement { self.placement.is_some() } else { self.of(p).is_some() } }
    /// the world rotation of the pool's items
    pub fn rotation(&self, p: EntityPool) -> Option<Quaternion> { if p == EntityPool::Placement { self.placement } else { self.of(p).map(|f| f.rotation) } }
}

impl DiffusePrefab {
    /// the `diffuse` child (a box collider) of the first `server_beacon` item
    fn from_world(world: &SceneWorld) -> Option<Self> {
        let item = world.gos.iter().position(|g| g.name == "server_beacon" && g.comps.iter().any(|c| matches!(c, Component::Rigidbody(_))))?;
        let go = world.gos[item].children.iter().copied().find(|&c| world.gos[c].name == "diffuse")?;
        let col = world.gos[go].comps.iter().find_map(|c| if let Component::Collider(c) = c { Some(c.clone()) } else { None })?;
        let (shape, shape_xf) = crate::level_physics::collider_shape(world, go, &col.kind, true)?;
        // the item's inverse (a rotation and a translation: the transposed basis)
        let parent = world.body_transform(item, false);
        let inv_b = basis_transposed(&parent.basis);
        let inv = Xf::new(inv_b, Xf::new(inv_b, cw_math::godot::GVec3::new(0.0, 0.0, 0.0)).xform(cw_math::godot::GVec3::new(-parent.origin.x, -parent.origin.y, -parent.origin.z)));
        let local = inv.mul(&world.body_transform(go, false));
        Some(Self { layer: world.gos[go].layer.clamp(0, 31) as u32, shape, shape_xf, local })
    }
}

/// `ServerEntity`: the state, the thrower, the sonar's detected ids, the transform and the simulated body
#[derive(Clone, Debug)]
pub struct ServerEntity {
    pub state: EntityState,
    pub player: Option<PlayerKey>,
    pub ids: Vec<i32>,
    pub position: Vector3,
    pub rotation: Quaternion,
    pub body: Option<ColliderId>,
    /// a beacon's `diffuse` trigger (an `Area3D` of its own, synced from the transform)
    pub diffuse: Option<ColliderId>,
}

impl ServerEntity {
    pub fn new(rotation: Quaternion) -> Self { Self { state: EntityState::default(), player: None, ids: Vec::new(), position: Vector3::ZERO, rotation, body: None, diffuse: None } }
    /// `ServerEntity.OnPoolDespawn` + `BaseEntity.OnPoolDespawn` (the body is taken out of the simulation: a frozen pool item)
    fn on_pool_despawn(&mut self) {
        self.player = None;
        self.ids.clear();
        self.position = Vector3::ZERO;
        self.rotation = Quaternion::IDENTITY;
        self.state = EntityState::default();
    }
}

/// what an entity routine does after its current await
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum EntityStage {
    /// `GrenadeExplosion()`: after the 3 s
    GrenadeExplode,
    /// `MortarStart()`: after the first 3 s, then the five waits before `RemoveEntity` (stage 1..=5)
    Mortar(u8),
    /// `SonarStart()`: after the 3 s
    SonarStart,
    /// the sonar loop: after the n-th half second of a 1.5 s tick (0, 1, 2)
    SonarLoop(u8),
}

impl<T: Transport, B: BackendApi> World<T, B> {
    pub(crate) fn epool(&self, p: EntityPool) -> &Pool<ServerEntity> {
        match p { EntityPool::Grenade => &self.grenade_pool, EntityPool::Marker => &self.marker_pool, EntityPool::Placement => &self.placement_entity_pool, EntityPool::Beacon => &self.beacon_pool }
    }
    pub(crate) fn epool_mut(&mut self, p: EntityPool) -> &mut Pool<ServerEntity> {
        match p { EntityPool::Grenade => &mut self.grenade_pool, EntityPool::Marker => &mut self.marker_pool, EntityPool::Placement => &mut self.placement_entity_pool, EntityPool::Beacon => &mut self.beacon_pool }
    }
    pub(crate) fn ent(&self, e: EntityRef) -> &ServerEntity { &self.epool(e.pool).items[e.index] }
    pub(crate) fn ent_mut(&mut self, e: EntityRef) -> &mut ServerEntity { &mut self.epool_mut(e.pool).items[e.index] }
    pub(crate) fn entity_active(&self, e: EntityRef) -> bool { self.epool(e.pool).active.get(e.index).copied().unwrap_or(false) }
    /// the entities of `BaseServerGame.serverEntities` in list order
    pub fn server_entities(&self) -> Vec<EntityRef> { self.game.as_ref().map(|g| g.entities.clone()).unwrap_or_default() }
    pub fn entity_state(&self, e: EntityRef) -> &EntityState { &self.ent(e).state }
    pub fn entity_position(&self, e: EntityRef) -> Vector3 { self.ent(e).position }

    /// `SingletoneForm<PoolManager>.Instance[name].Spawn()` for an entity pool. None: no scene / prefab, or the pool threw.
    pub(crate) fn entity_spawn(&mut self, pool: EntityPool) -> Option<EntityRef> {
        if !self.scene.as_ref().map(|s| s.entities.has(pool)).unwrap_or(false) { return None; }
        let r = self.epool_mut(pool).spawn(|it| it.on_pool_despawn());
        match r {
            Ok(i) => Some(EntityRef { pool, index: i }),
            Err(e) => { self.print(format!("[cw] exception: {e}")); None }
        }
    }

    /// `ServerEntity.Init(player, pos, dir, power)` (after the caller set `state.type` and, for markers, `playerID` / `isBear`)
    fn entity_init(&mut self, e: EntityRef, player: PlayerKey, pos: Vector3, dir: Vector3, power: f32) {
        let pid = self.players[player].id();
        {
            let it = self.ent_mut(e);
            it.player = Some(player);
            it.state.player_id = pid;
            it.position = pos;
        }
        // rigidbody.velocity = dir * 20f * power: the item's body (re)enters the simulation at the transform
        self.entity_add_body(e, pos, dir * 20.0 * power, 0);
        self.entity_init_state(e);
        let t = self.ent(e).state.type_;
        let owner = Owner::Entity(e);
        if t == entity_type::GRENADE {
            // Routine.Start(this, GrenadeExplosion()): await Routine.Start(this, WaitForRealTimeSeconds(3f))
            let nested = self.start_real_wait(owner, 3.0);
            self.start_routine(owner, Wait::Routine(nested), Step::Entity { e, stage: EntityStage::GrenadeExplode, end_time: 0.0 });
        }
        if t == entity_type::MORTAR {
            let nested = self.start_real_wait(owner, 3.0);
            self.start_routine(owner, Wait::Routine(nested), Step::Entity { e, stage: EntityStage::Mortar(0), end_time: 0.0 });
        }
        if t == entity_type::SONAR {
            // SonarStart(): player.Stats.armstreaksUsed++ before the first await
            if let Some(st) = self.players[player].stats.as_mut() { st.armstreaks_used += 1; }
            let nested = self.start_real_wait(owner, 3.0);
            self.start_routine(owner, Wait::Routine(nested), Step::Entity { e, stage: EntityStage::SonarStart, end_time: 0.0 });
        }
    }

    /// the item's simulated body at `pos` (the pool item's rotation) with `velocity` and the axis locks
    pub(crate) fn entity_add_body(&mut self, e: EntityRef, pos: Vector3, velocity: Vector3, locked_axes: u8) {
        let rq = self.ent(e).rotation;
        let Some(sc) = self.scene.as_mut() else { return };
        let Some(pf) = sc.entities.of(e.pool).cloned() else { return };
        let xf = Transform3D::from_quat(cw_math::godot::GQuat::new(rq.x, rq.y, rq.z, rq.w).normalized(), cw_math::godot::GVec3::new(pos.x, pos.y, pos.z));
        let body = sc.physics.bridge.add_rigidbody(pf.layer, &pf.shape, &pf.shape_xf, &xf, &pf.rigid_input(velocity, locked_axes));
        if body.is_none() { self.print(format!("[cw] {}: the rigid body was not created", e.pool.name())); }
        self.ent_mut(e).body = body;
    }

    /// `ServerEntity.Init()`: `state.pos` / `euler` from the transform, `state.ID = NextEntityID`
    pub(crate) fn entity_init_state(&mut self, e: EntityRef) {
        let id = self.next_entity_id();
        let it = self.ent_mut(e);
        it.state.pos = it.position;
        it.state.euler = it.rotation.euler_angles();
        it.state.id = id;
    }

    /// the entity routines after an await (`GrenadeExplosion`, `MortarStart`, `SonarStart`)
    pub(crate) fn entity_routine_step(&mut self, id: u64, e: EntityRef, stage: EntityStage, end_time: f32) {
        let owner = Owner::Entity(e);
        let player = self.ent(e).player;
        let wait_then = |w: &mut Self, secs: f32, next: EntityStage, end_time: f32| {
            let nested = w.start_real_wait(owner, secs);
            w.set_routine(id, Wait::Routine(nested), Step::Entity { e, stage: next, end_time });
        };
        match stage {
            EntityStage::GrenadeExplode => {
                self.finish_routine(id);
                let pos = self.ent(e).position;
                self.game_explosion(pos);
                self.grenade_explosion(player, pos + Vector3::UP * 0.1);
                self.remove_entity(e);
            }
            EntityStage::Mortar(0) => {
                self.ent_mut(e).state.marker = true;
                // player.Stats.armstreaksUsed++ (a null player throws here: the routine dies)
                let Some(p) = player else { self.print("[cw] exception: MortarStart: NullReferenceException"); self.finish_routine(id); return };
                if let Some(st) = self.players[p].stats.as_mut() { st.armstreaks_used += 1; }
                let pos = self.ent(e).position;
                self.mortar_explosion(Some(p), pos);
                wait_then(self, 2.0, EntityStage::Mortar(1), 0.0);
            }
            EntityStage::Mortar(n) if n < 6 => {
                // the waits 2, 3, 1, 0.1, 0.1, 0.1 s
                let secs = match n { 1 => 3.0, 2 => 1.0, _ => 0.1 };
                if n == 5 { self.finish_routine(id); self.remove_entity(e); return; }
                wait_then(self, secs, EntityStage::Mortar(n + 1), 0.0);
            }
            EntityStage::Mortar(_) => { self.finish_routine(id); self.remove_entity(e); }
            EntityStage::SonarStart => {
                let Some(p) = player else { self.print("[cw] exception: SonarStart: NullReferenceException"); self.finish_routine(id); return };
                let mut end = self.now_f() + 20.0;
                if self.pi_skill(p, skills::sonar2) { end += 20.0; }
                if self.skill_ctx(p).clan_skill_unlocked(crate::enums::cl_skills::cl_scout1) && self.players[p].player_info.player_class == crate::enums::player_class::scout { end += 10.0; }
                let now = self.now_f();
                let it = self.ent_mut(e);
                it.state.marker = true;
                it.state.sonar_time = (end - now) as i32;
                self.sonar_loop_head(id, e, end);
            }
            EntityStage::SonarLoop(n) => {
                let now = self.now_f();
                self.ent_mut(e).state.sonar_time = (end_time - now) as i32;
                if n < 2 { wait_then(self, 0.5, EntityStage::SonarLoop(n + 1), end_time); return; }
                let ids = std::mem::take(&mut self.ent_mut(e).ids);
                let mut ids = ids;
                self.sonar_tick(player, e, &mut ids);
                if self.entity_active(e) { self.ent_mut(e).ids = ids; }
                self.sonar_loop_head(id, e, end_time);
            }
        }
    }

    /// `while (endTime > now) { await WaitForRealTimeSeconds(0.5f); ... }`, else `RemoveEntity(this)`
    fn sonar_loop_head(&mut self, id: u64, e: EntityRef, end: f32) {
        if end > self.now_f() {
            let nested = self.start_real_wait(Owner::Entity(e), 0.5);
            self.set_routine(id, Wait::Routine(nested), Step::Entity { e, stage: EntityStage::SonarLoop(0), end_time: end });
        } else {
            self.finish_routine(id);
            self.remove_entity(e);
        }
    }

    // ------------------------------------------------------------------ BaseServerGame
    /// `AddEntity(entity)`
    pub(crate) fn add_entity(&mut self, e: EntityRef) { if let Some(g) = self.game.as_mut() { g.entities.push(e); } }

    /// `PoolManager[name].Despawn(item)`: `OnPoolDespawn`, the routines stop (`OnDisable` -> `StopAll`), the body leaves the simulation
    pub(crate) fn entity_despawn(&mut self, e: EntityRef) {
        if !self.entity_active(e) { return; }
        for b in [self.ent_mut(e).body.take(), self.ent_mut(e).diffuse.take()].into_iter().flatten() {
            if let Some(sc) = self.scene.as_mut() { sc.physics.bridge.remove_collider(b); sc.physics.colliders.remove(&b); }
        }
        self.epool_mut(e.pool).despawn(e.index, |it| it.on_pool_despawn());
        self.stop_all(Owner::Entity(e));
    }

    /// `RemoveEntity(entity)`
    pub(crate) fn remove_entity(&mut self, e: EntityRef) {
        if let Some(g) = self.game.as_mut() { if let Some(i) = g.entities.iter().position(|x| *x == e) { g.entities.remove(i); } }
        self.entity_despawn(e);
    }

    /// `ClearEntities()`
    pub(crate) fn clear_entities(&mut self) {
        let list = self.server_entities();
        for e in list { self.entity_despawn(e); }
        if let Some(g) = self.game.as_mut() { g.entities.clear(); }
    }

    /// `Routine.Stop(this, "MortarExplosionEnum")`
    pub(crate) fn stop_mortar_explosions(&mut self) {
        for r in self.routines.iter_mut() { if matches!(r.step, Step::MortarBarrage { .. }) { r.done = true; } }
    }

    /// the entities' `CallLateUpdate` (`BaseServerGame.OnLateUpdate`): `state.pos / euler` from the transform
    /// (false: the placement branch threw, which ends `BaseServerGame.OnLateUpdate`)
    pub(crate) fn entities_late_update(&mut self) -> bool {
        for e in self.server_entities() {
            if !self.entity_active(e) { continue; }
            let it = self.ent_mut(e);
            it.state.pos = it.position;
            it.state.euler = it.rotation.euler_angles();
            if it.state.type_ == entity_type::PLACEMENT && !self.placement_entity_late_update(e) {
                self.print("[cw] exception: ServerEntity.CallLateUpdate: Placement is null (NullReferenceException)");
                return false;
            }
        }
        true
    }

    /// `ArrayUtility.SerializeList(stream, serverEntities)`
    pub(crate) fn serialize_entities(&self, s: &mut ENetworkStream) {
        let list = self.server_entities();
        let mut n = list.len() as i16;
        s.ser_short(&mut n);
        for e in list {
            let st = &self.ent(e).state;
            let (mut id, mut t) = (st.id, st.type_);
            s.ser_int(&mut id);
            s.ser_enum(&mut t);
            st.serialize(s);
        }
    }

    /// `PhysicsBridge.SyncAll`'s part for the entities: the beacons' `diffuse` areas follow their transforms (`SyncTransform`,
    /// before the read-back: one frame behind the body), then `SyncRigidbodies` reads the simulated poses into the transforms
    pub(crate) fn sync_rigidbodies(&mut self) {
        let mut poses = Vec::new();
        let mut areas = Vec::new();
        if let Some(sc) = self.scene.as_ref() {
            for pool in EntityPool::ALL {
                let p = self.epool(pool);
                for (i, it) in p.items.iter().enumerate() {
                    if !p.active[i] { continue; }
                    if let (Some(d), Some(df)) = (it.diffuse, sc.entities.diffuse.as_ref()) { areas.push((d, diffuse_xf(it.position, it.rotation, &df.local))); }
                    let Some(b) = it.body else { continue };
                    if let Some((p, q)) = sc.physics.bridge.rigid_pose(b) { poses.push((EntityRef { pool, index: i }, p, q)); }
                }
            }
        }
        if let Some(sc) = self.scene.as_mut() { for (d, xf) in areas { sc.physics.bridge.sync_static_transform(d, &xf); } }
        for (e, p, q) in poses {
            let it = self.ent_mut(e);
            it.position = p;
            // SetGodotRotation(Unit(q)): the transform keeps a unit quaternion
            let q = q.normalized();
            it.rotation = Quaternion::new(q.x, q.y, q.z, q.w);
        }
    }

    /// the Godot physics ticks of this frame (`physics/common/physics_ticks_per_second` 60, `max_physics_steps_per_frame` 8),
    /// run before the frame's `_process` as `Main::iteration` does
    pub(crate) fn godot_physics_steps(&mut self, delta: f64) {
        const TICKS: f64 = 60.0;
        self.physics_accum += delta;
        let mut n = 0;
        while self.physics_accum >= 1.0 / TICKS && n < 8 {
            self.physics_accum -= 1.0 / TICKS;
            n += 1;
            // NavigationServer3D::physics_process (main.cpp, after the scripts' physics_process): the queued map changes
            // (a baked region, links turned off) become the map's next iteration here, never in the middle of a frame's
            // `_process` where the game's fixed steps and the bots run
            self.bots.nav.sync();
            if let Some(sc) = self.scene.as_mut() { sc.physics.bridge.world.step((1.0 / TICKS) as f32); }
        }
        if n == 8 && self.physics_accum >= 1.0 / TICKS { self.physics_accum = 0.0; }
    }

    // ------------------------------------------------------------------ the spawn sites (ServerAmmunitions)
    /// `proxy/head/camera/GrenadeHolder`: (position, forward)
    fn grenade_holder(&mut self, k: PlayerKey) -> Option<(Vector3, Vector3)> {
        let o = self.objs.get_mut(&k)?;
        let n = o.obj.rig.find(0, "proxy/head/camera/GrenadeHolder")?;
        let p = o.obj.rig.position(n);
        let f = o.obj.rig.rotation(n) * Vector3::FORWARD;
        Some((p, f))
    }

    /// `ServerAmmunitions.GrenadeLaunch()`
    pub(crate) fn grenade_launch(&mut self, k: PlayerKey, s: usize) {
        let Some((pos, fwd)) = self.grenade_holder(k) else { self.print("[cw] exception: GrenadeLaunch: NullReferenceException (GrenadeHolder)"); return };
        let Some(e) = self.entity_spawn(EntityPool::Grenade) else { return };
        self.ent_mut(e).state.type_ = entity_type::GRENADE;
        let power = self.player_pool.items[s].ammo.throw_power_mult;
        self.entity_init(e, k, pos, fwd, power);
        self.add_entity(e);
    }

    /// `ServerAmmunitions.OnMortarStrike()` / `OnSupportFire()`: a `server_marker` of `type` thrown with `ThrowPower`
    pub(crate) fn marker_launch(&mut self, k: PlayerKey, type_: i32, throw_power: f32) {
        let Some(e) = self.entity_spawn(EntityPool::Marker) else { return };
        let (pid, bear) = (self.players[k].id(), self.players[k].is_bear());
        {
            let st = &mut self.ent_mut(e).state;
            st.player_id = pid;
            st.is_bear = bear;
            st.type_ = type_;
        }
        let Some((pos, fwd)) = self.grenade_holder(k) else { self.print("[cw] exception: OnMortarStrike: NullReferenceException (GrenadeHolder)"); return };
        self.entity_init(e, k, pos, fwd, throw_power);
        self.add_entity(e);
    }

    // ------------------------------------------------------------------ explosions
    /// `BaseServerGame.Explosion(pos)`: `ExplosionFromServer` to every player
    pub(crate) fn game_explosion(&mut self, pos: Vector3) {
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for k in keys { self.to_client(k, "ExplosionFromServer", vec![Arg::Vec3(pos)]); }
    }

    /// `ServerNetPlayer.InHomeBase`
    fn in_home_base(&self, k: PlayerKey) -> bool {
        let p = &self.players[k];
        let b = p.player_info.buffs;
        (!p.is_bear() && b & 262144 != 0) || (p.is_bear() && b & 131072 != 0)
    }

    /// `BaseServerGame.GrenadeExplosion(player, pos)`
    pub(crate) fn grenade_explosion(&mut self, player: Option<PlayerKey>, mut pos: Vector3) {
        let Some(player) = player else { return };
        let num = 3.0f32;
        let num2 = 7.0 * self.players[player].grenade_explosion_radius_mult;
        pos.y += 0.05;
        self.stats_start_streak(player);
        // `List<int> list = BIT.INDEXES(32768)`: [15], the quad kill bit
        let mut flag = false;
        let hcm = self.info.hardcore;
        let level_layers = self.scene.as_ref().map(|s| s.physics.level_layers).unwrap_or(0);
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for t in keys {
            // the list can change under Kill (the C# foreach would throw on a modified list: kills do not change it)
            if self.players[t].is_dead_or_spectactor() || (!hcm && self.is_team(player, t) && t != player) || self.in_home_base(t) { continue; }
            let tp = self.player_position(t);
            let magnitude = (tp - pos).magnitude();
            if magnitude >= num2 { continue; }
            if magnitude > num {
                let blocked = self.scene.as_ref().map(|s| s.physics.bridge.linecast(pos, tp, level_layers).is_some()).unwrap_or(false);
                if blocked { continue; }
            }
            let num3 = 1.0 - (magnitude - num).max(0.0) / (num2 - num);
            let num4 = num3 * 105.0 * self.players[player].grenade_damage_mult * self.players[t].explosive_damage_mult;
            if num4 == 0.0 || !self.player_hit(t, num4, 0.0, player, None) { continue; }
            let force = (tp - pos).normalized() * num4 / 100.0;
            let tid = self.players[t].id();
            if player != t {
                self.stats_grenade_kill(player, t);
                if self.tasks_enabled() && !self.is_team(player, t) {
                    // flag2: every index of `list` is among BIT.INDEXES(NowEndStreak()); a second quad-kill target is skipped
                    // (its Kill never runs)
                    let flag2 = bit_indexes(self.stats_now_end_streak(player)).contains(&15);
                    if flag2 && flag { continue; }
                    self.calc_granade_achievements(player, t);
                    if flag2 { flag = true; }
                    let (streak, map, mode) = (self.stats_now_end_streak(player), self.info.map_index, self.info.game_mode);
                    if let Err(e) = self.contracts_kill(player, t, crate::enums2::achievement_kill_type::kill, streak, crate::enums::weapon_nature::grenade, map, mode, false) {
                        self.print(format!("[cw] exception: GrenadeExplosion: {e}"));
                        return;
                    }
                }
                self.player_kill(t, player, 126, false, tid, "grenade", force, 0);
            } else {
                self.stats_suicide(player, player);
                self.player_kill(t, t, 123, false, tid, "grenade", force, 0);
            }
        }
        self.stats_end_streak(player);
    }

    /// `BaseServerGame.tasksEnabled`: `HumanPlayerCount >= GameModeInfo.playersRequiredForTasks`
    pub(crate) fn tasks_enabled(&self) -> bool { self.game_human_player_count() >= self.mode_info_int("playersRequiredForTasks") }

    /// `CalcGranadeAchievements(player, target)`
    fn calc_granade_achievements(&mut self, player: PlayerKey, target: PlayerKey) {
        use crate::enums2::achievement_target as at;
        let mut beef = at::any;
        if self.players[target].player_info.health < 10.0 { beef |= at::almostDead; }
        if self.top1_in_match() == Some(target) { beef |= at::firstInMatch; }
        let streak = self.stats_now_end_streak(player);
        let at_death = self.players[player].player_info.health < 10.0;
        self.achievements_kill(player, target, beef, crate::enums2::achievement_kill_type::kill, streak, crate::enums::weapon_nature::grenade, at_death, false, false);
    }

    /// `Stats.GrenadeKill(player, target)`
    fn stats_grenade_kill(&mut self, player: PlayerKey, target: PlayerKey) {
        if !self.is_team(player, target) {
            if let Some(st) = self.players[player].stats.as_mut() { st.grenade_kills += 1; st.kill_streak |= kill_streak::GRENADE; }
        }
        // every other living player with `mast_dest` gets 5
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for k in keys {
            if k != player && self.players[k].is_alive() && self.pi_skill(k, skills::mast_dest) { self.exp(k, 5.0, 0.0, true); }
        }
        self.stats_safe_kill(player, false, false, target, crate::enums::weapon_nature::grenade, None);
    }

    /// the mortar kill's `AchievementsEngine.Kill(player, target, any, kill, none, mortar, player.Health < 10, false)` when
    /// `ServerVars.canFarmTasksCached || player.UserInfo.currentLevel < 10`
    fn mortar_achievements(&mut self, player: PlayerKey, target: PlayerKey) {
        let lvl = self.players[player].user_info.as_ref().map(|u| u.current_level(&self.globals)).unwrap_or(0);
        if !(self.can_farm_tasks || lvl < 10) { return; }
        let at_death = self.players[player].player_info.health < 10.0;
        self.achievements_kill(player, target, crate::enums2::achievement_target::any, crate::enums2::achievement_kill_type::kill, crate::enums2::kill_streak_enum::none, crate::enums::weapon_nature::mortar, at_death, false, false);
    }

    /// `Stats.ExternKill(player, ...)`
    fn stats_extern_kill(&mut self, player: PlayerKey, target: PlayerKey) {
        if let Some(st) = self.players[player].stats.as_mut() {
            st.triple_kill_timer.stop();
            st.double_kill_timer.stop();
            st.double_headshots_timer.stop();
            st.quad_kill_timer.stop();
        }
        self.stats_safe_kill(player, false, false, target, crate::enums::weapon_nature::mortar, None);
    }

    /// `BaseServerGame.MortarExplosion(player, pos)`
    fn mortar_explosion(&mut self, player: Option<PlayerKey>, pos: Vector3) {
        let Some(player) = player else { return };
        let mut num = 4;
        let mut num2 = 10;
        if self.pi_skill(player, skills::mortar1) {
            num = 8;
            if self.pi_skill(player, skills::mortar2) {
                num = 14;
                if self.pi_skill(player, skills::mortar3) { num = 25; num2 = 25; }
            }
        }
        let level_layers = self.scene.as_ref().map(|s| s.physics.level_layers).unwrap_or(0);
        let mut poses = Vec::with_capacity(num);
        for _ in 0..num {
            let x = self.urandom.inside_unit_circle().x * num2 as f32;
            let z = self.urandom.inside_unit_circle().x * 10.0;
            let origin = pos + Vector3::new(x, 30.0, z);
            // Physics.Raycast(ray, out hitInfo, 200f, level_layers): a miss leaves the default hit (point zero)
            let p = self.scene.as_ref().and_then(|s| s.physics.bridge.raycast(origin, -Vector3::UP, 200.0, level_layers)).map(|h| h.point).unwrap_or(Vector3::ZERO);
            poses.push(p);
        }
        // Routine.Start(this, MortarExplosionEnum(...), "MortarExplosionEnum"): runs to `await Wait.Seconds(2f)`
        let until = self.time.time + 2.0;
        self.start_routine(Owner::Game, Wait::Seconds(until), Step::MortarBarrage { player, poses: poses.clone(), i: 0, stage: 0 });
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        let json = mortar_json(&poses);
        for k in keys { self.to_client(k, "MortarExplosionFromServer", vec![Arg::Str(json.clone())]); }
    }

    /// `MortarExplosionEnum` after an await. Stages: 0..=2 the 2 / 3 / 1 s waits done (next 3, 1, 0.1 s), 3 = the 0.1 s done,
    /// then per pose: 4 = after `Wait.Seconds(0.1f)` (next `Wait.FixedUpdate`), 5 = after the fixed update (the damage, then
    /// `Wait.Seconds(0.1f)`), back to 4 for the next pose.
    pub(crate) fn mortar_barrage_step(&mut self, id: u64, player: PlayerKey, poses: Vec<Vector3>, i: usize, stage: u8) {
        let t = self.time.time;
        let next = |w: &mut Self, wait: Wait, i: usize, stage: u8, poses: Vec<Vector3>| w.set_routine(id, wait, Step::MortarBarrage { player, poses, i, stage });
        match stage {
            0 => next(self, Wait::Seconds(t + 3.0), 0, 1, poses),
            1 => next(self, Wait::Seconds(t + 1.0), 0, 2, poses),
            2 => next(self, Wait::Seconds(t + 0.1), 0, 3, poses),
            3 | 6 => {
                // for (i...) { await Wait.Seconds(0.1f); ...
                if i >= poses.len() { self.finish_routine(id); return; }
                next(self, Wait::Seconds(t + 0.1), i, 4, poses)
            }
            4 => next(self, Wait::Frame, i, 5, poses), // await Wait.FixedUpdate (resumes in the next frame's slot)
            _ => {
                // `player == null || player.UserInfo == null`: a player that left (its slot was reused or is inactive)
                if !self.players.get(player).map(|p| p.active && p.user_info.is_some()).unwrap_or(false) { self.finish_routine(id); return; }
                self.mortar_damage(player, poses[i]);
                next(self, Wait::Seconds(self.time.time + 0.1), i + 1, 6, poses)
            }
        }
    }

    /// one shell of `MortarExplosionEnum`
    fn mortar_damage(&mut self, player: PlayerKey, at: Vector3) {
        let hcm = self.info.hardcore;
        let team_game = self.is_team_game();
        let p_bear = self.players[player].is_bear();
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for target in keys {
            if self.players[target].is_dead_or_spectactor() { continue; }
            let tp = self.player_position(target);
            let damage = (1.0 - ((tp - at).magnitude().max(3.0).min(10.0) - 3.0) / 7.0) * 150.0 * self.players[target].explosive_damage_mult;
            let same_team = team_game && self.players[target].is_bear() == p_bear;
            if damage == 0.0 || self.in_home_base(target) || (same_team && !hcm) { continue; }
            if !self.player_hit(target, damage, 0.0, player, None) { continue; }
            let tid = self.players[target].id();
            let force = (tp - at).normalized();
            if player != target {
                if team_game {
                    if same_team {
                        self.exp(player, if !hcm { -10.0 } else { -50.0 }, 0.0, true);
                    } else {
                        self.stats_extern_kill(player, target);
                        self.mortar_achievements(player, target);
                    }
                } else {
                    self.stats_extern_kill(player, target);
                    self.mortar_achievements(player, target);
                }
                self.player_kill(target, player, 122, false, tid, "mortar", force, 0);
            } else {
                self.stats_suicide(target, target);
                self.player_kill(target, target, 123, false, tid, "mortar", force, 0);
            }
        }
    }

    /// `BaseServerGame.SonarTick(player, entity, IDs)`
    fn sonar_tick(&mut self, player: Option<PlayerKey>, e: EntityRef, ids: &mut Vec<i32>) {
        let Some(player) = player else { return };
        if !self.entity_active(e) { return; }
        let mut num = 25.0f32;
        if self.pi_skill(player, skills::sonar1) { num *= 5.0; }
        if self.pi_skill(player, skills::sonar3) { num += 30.0; }
        let team_game = self.is_team_game();
        let pid = self.players[player].id();
        let p_bear = self.players[player].is_bear();
        let epos = self.ent(e).position;
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        for k in keys {
            let sid = self.players[k].id();
            if sid == pid || sid == -1 || self.players[k].is_dead_or_spectactor() || (team_game && (self.players[k].is_bear() ^ !p_bear))
                || !((epos - self.player_position(k)).magnitude() < num) { continue; }
            if !ids.contains(&sid) && self.players[player].user_info.is_some() {
                ids.push(sid);
                self.exp(player, 5.0, 0.0, false);
                self.to_client(player, "RadioFromServer", vec![Arg::Int(RADIO_BEEP)]);
                let lvl = self.players[player].user_info.as_ref().map(|u| u.current_level(&self.globals)).unwrap_or(0);
                if self.can_farm_tasks || lvl < 10 {
                    if let Err(e) = self.achievements_sonar_detect(player) { self.print(format!("[cw] exception: SonarTick: {e}")); return; }
                }
            }
            self.add_attacker(k, false);
        }
    }
}

/// `ArrayUtility.ToJSON({"data": [eVector3.Convert ...]})`: `{"data":[{"x":..,"y":..,"z":..},...]}`, the floats as
/// `(double)f` written with `ToString("r")`
pub fn mortar_json(poses: &[Vector3]) -> String {
    let f = |v: f32| cw_dotnet::fmt::f64_to_string(v as f64);
    let items: Vec<String> = poses.iter().map(|p| format!("{{\"x\":{},\"y\":{},\"z\":{}}}", f(p.x), f(p.y), f(p.z))).collect();
    format!("{{\"data\":[{}]}}", items.join(","))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn mortar_json_matches_jsonfx() {
        assert_eq!(mortar_json(&[Vector3::new(1.5, -2.0, 0.1)]), "{\"data\":[{\"x\":1.5,\"y\":-2,\"z\":0.10000000149011612}]}");
        assert_eq!(mortar_json(&[]), "{\"data\":[]}");
    }
    #[test]
    fn entity_state_serializes_the_grenade_branch() {
        let st = EntityState { id: 7, type_: entity_type::GRENADE, pos: Vector3::new(1.0, 2.0, 3.0), player_id: 4, sonar_time: 0, ..Default::default() };
        let mut s = ENetworkStream::new_writer(cw_wire::UpdateType::FullUpdate);
        st.serialize(&mut s);
        // ID, type, pos (3 floats), euler (3 floats), marker, isBear, playerID, sonarTime
        let n = s.into_written().len();
        let mut t = ENetworkStream::new_writer(cw_wire::UpdateType::FullUpdate);
        let (mut a, mut f, mut b) = (0i32, 0.0f32, false);
        for _ in 0..2 { t.ser_int(&mut a); }
        for _ in 0..6 { t.ser_float(&mut f); }
        for _ in 0..2 { t.ser_bool(&mut b); }
        for _ in 0..2 { t.ser_int(&mut a); }
        assert_eq!(n, t.into_written().len());
    }
}

/// the world transform of a beacon's `diffuse` child: the item's transform (position, rotation) times the child's local one
pub fn diffuse_xf(pos: Vector3, rot: Quaternion, local: &Xf) -> Transform3D {
    let item = Xf::new(cw_math::godot::GBasis::from_quat(cw_math::godot::GQuat::new(rot.x, rot.y, rot.z, rot.w).normalized()), cw_math::godot::GVec3::new(pos.x, pos.y, pos.z));
    let w = item.mul(local);
    Transform3D::new(w.basis, w.origin)
}

/// `BIT.INDEXES(f)`: the set bits of a non-negative value (`f % 2 == 1`, then `f /= 2`)
fn bit_indexes(mut f: i32) -> Vec<i32> {
    let mut v = Vec::new();
    let mut n = 0;
    loop {
        if f % 2 == 1 { v.push(n); }
        f /= 2;
        n += 1;
        if f == 0 { break; }
    }
    v
}
