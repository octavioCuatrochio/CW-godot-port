//! The scene objects the server game code looks up. The lookups, from `CW_Godot/src/Game/Assembly-CSharp`:
//! * `ServerDeathMatchGame.MainInitialize`, `ServerTeamEliminationGame.MainInitialize`:
//!   `Object.FindObjectsOfType(typeof(SpawnPoint))` filtered by `isDeathMatch` / `isTeamEllimination`, each as `new Spawn(point)`
//!   (`Spawn.cs`: `pos = transform.position`, `euler = transform.eulerAngles`). Order = game object creation order.
//! * `TacticalPoint` (capture points; `ClientTacticalConquestGame.InitTacticalPoint`: `FindSceneObjectsOfType(typeof(TacticalPoint))`,
//!   server side `ServerTacticalConquestGame`), its `OnTriggerEnter/Exit` use the trigger collider on the same game object.
//! * `Placement` (placement zones, `PointType`; used by `ServerTargetDesignationGame`, `ServerTeamEliminationGame`, `ServerMoveController`).
//! * `UpperLeftPoint` / `LowerRightPoint` (`RadarGUI`/`SpectactorGUI`: `FindObjectOfType` position; the map bounds).
//! * `LevelSettings` (`FindObjectOfType`; `Start` swaps the terrain collider's material, see [`apply_level_settings_start`]).
//! * layer "triggers" (`CollisionDetector`: `LayerMask.NameToLayer("triggers")`).
//! `FindObjectsOfType` returns the components of active (`activeInHierarchy`) objects in creation order; every function here
//! keeps the object's `active` flag and the callers filter, so inactive objects are still visible for the dump.
use crate::jv;
use crate::scene::{Behaviour, Component, PhysicMaterial, World};
use cw_math::Vector3;
use serde_json::Value;
use std::sync::Arc;

/// A behaviour with its owner: (game object index, behaviour).
pub fn behaviours<'a>(world: &'a World, script: &'a str) -> impl Iterator<Item = (usize, &'a Behaviour)> + 'a {
    world.gos.iter().enumerate().flat_map(move |(i, g)| g.comps.iter().filter_map(move |c| match c {
        Component::Behaviour(b) if b.script == script => Some((i, b)),
        _ => None,
    }))
}
fn flag(d: &Value, k: &str) -> bool { d.get(k).map(|v| jv::num(v) != 0.0).unwrap_or(false) }

/// `SpawnPoint` (`SpawnPoint.cs` fields) + the `Spawn` the server game builds from it.
#[derive(Clone, Debug)]
pub struct SpawnPoint {
    pub go: usize, pub active: bool,
    pub is_bear: bool, pub is_team: bool, pub is_death_match: bool, pub is_team_elimination: bool,
    /// `Spawn.pos`: `transform.position` (Godot space).
    pub pos: Vector3,
    /// `Spawn.euler`: `transform.eulerAngles`.
    pub euler: Vector3,
}
/// Every `SpawnPoint` in `FindObjectsOfType` order (field `isTeamEllimination` is the C# spelling).
pub fn spawn_points(world: &World) -> Vec<SpawnPoint> {
    behaviours(world, "SpawnPoint").map(|(go, b)| SpawnPoint {
        go, active: world.active_in_hierarchy(go),
        is_bear: flag(&b.data, "isBear"), is_team: flag(&b.data, "isTeam"), is_death_match: flag(&b.data, "isDeathMatch"),
        is_team_elimination: flag(&b.data, "isTeamEllimination"),
        pos: world.position(go), euler: world.euler_angles(go),
    }).collect()
}

/// `TacticalPoint` fields (`TacticalPoint.cs`).
#[derive(Clone, Debug)]
pub struct TacticalPoint {
    pub go: usize, pub active: bool, pub pos: Vector3,
    pub players_needed: i32, pub seconds_for_next_point_add: f32, pub number_of_point: i32,
    /// `pointName` (TacticalPointName enum value).
    pub point_name: i32,
    pub spawn_at_base: bool,
    /// `pointState` (TacticalPointState enum value).
    pub point_state: i32,
    /// `spawnPoints`: the game objects of the referenced SpawnPoint components.
    pub spawn_points: Vec<usize>,
    /// `new Spawn(spawnPoint)` of each: (`transform.position`, `transform.eulerAngles`)
    pub spawns: Vec<(Vector3, Vector3)>,
    /// `captureStep` (field initializer 0.01)
    pub capture_step: f32,
    /// the trigger colliders of `GetComponentsInChildren<Collider>()` (active objects, depth first, the point's own first):
    /// (game object, `transform.position`) in that order (the bots' capture zone is the first one's `bounds`)
    pub trigger_colliders: Vec<(usize, Vector3)>,
}
/// `GetComponentsInChildren<Collider>()` filtered by `isTrigger` (disabled components included, inactive objects not)
fn trigger_colliders_in_children(world: &World, go: usize) -> Vec<(usize, Vector3)> {
    let mut out = Vec::new();
    let mut stack = vec![go];
    while let Some(g) = stack.pop() {
        if !world.active_in_hierarchy(g) { continue; }
        for c in &world.gos[g].comps {
            if let crate::scene::Component::Collider(c) = c { if c.is_trigger { out.push((g, world.position(g))); } }
        }
        for &ch in world.gos[g].children.iter().rev() { stack.push(ch); }
    }
    out
}
pub fn tactical_points(world: &World) -> Vec<TacticalPoint> {
    behaviours(world, "TacticalPoint").map(|(go, b)| {
        let d = &b.data;
        let scene = world.gos[go].scene;
        let sp: Vec<usize> = d.get("spawnPoints").and_then(|v| v.as_array()).map(|a| a.iter().filter_map(|r| world.ref_go(scene, r)).collect()).unwrap_or_default();
        TacticalPoint {
            go, active: world.active_in_hierarchy(go), pos: world.position(go),
            players_needed: jv::i(d, "playersNeeded", 0), seconds_for_next_point_add: jv::f(d, "secondsForNextPointAdd"),
            number_of_point: jv::i(d, "NumberOfPoint", 0), point_name: jv::i(d, "pointName", 0), spawn_at_base: flag(d, "SpawnAtBase"),
            point_state: jv::i(d, "pointState", 0),
            spawns: sp.iter().map(|&g| (world.position(g), world.euler_angles(g))).collect(), spawn_points: sp,
            capture_step: d.get("captureStep").map(jv::num).map(|v| v as f32).unwrap_or(0.01),
            trigger_colliders: trigger_colliders_in_children(world, go),
        }
    }).collect()
}

/// `Placement` (`Placement.cs`): a placement zone; `PointType` is the `PlacementType` enum value.
#[derive(Clone, Debug)]
pub struct Placement { pub go: usize, pub active: bool, pub pos: Vector3, pub point_type: i32 }
pub fn placements(world: &World) -> Vec<Placement> {
    behaviours(world, "Placement").map(|(go, b)| Placement { go, active: world.active_in_hierarchy(go), pos: world.position(go), point_type: jv::i(&b.data, "PointType", 0) }).collect()
}

/// A marker behaviour with no fields the server reads beyond its position (`UpperLeftPoint`, `LowerRightPoint`, `Restricted`,
/// `TrainingTrigger`, `LevelSettings`).
#[derive(Clone, Debug)]
pub struct Marker { pub go: usize, pub active: bool, pub pos: Vector3 }
pub fn markers(world: &World, script: &str) -> Vec<Marker> {
    behaviours(world, script).map(|(go, _)| Marker { go, active: world.active_in_hierarchy(go), pos: world.position(go) }).collect()
}

/// `FindObjectOfType(typeof(UpperLeftPoint/LowerRightPoint)).transform.position`: the first active one.
pub fn first_active_marker(world: &World, script: &str) -> Option<Marker> { markers(world, script).into_iter().find(|m| m.active) }

/// The first active `TerrainCollider` (`Object.FindObjectOfType(typeof(TerrainCollider))`): (game object, component index).
pub fn first_terrain_collider(world: &World) -> Option<(usize, usize)> {
    for (i, g) in world.gos.iter().enumerate() {
        if !world.active_in_hierarchy(i) { continue; }
        for (k, c) in g.comps.iter().enumerate() {
            if let Component::Collider(c) = c { if matches!(c.kind, crate::scene::ColliderKind::Terrain { .. }) { return Some((i, k)); } }
        }
    }
    None
}

/// `LevelSettings.Start` (`LevelSettings.cs`): when a LevelSettings exists, the first terrain collider's `material` becomes
/// `new PhysicMaterial("concrete")` for day7, bay5, bay7, terminal, terminal2, terminal_dm, station, develop, else "soil"
/// (`PhysicMaterial(name)` defaults: friction 0.6). Not applied by the loader (it runs in `Start`, after the level is up);
/// call it to get the runtime state.
pub fn apply_level_settings_start(world: &mut World, map_name: &str) {
    if first_active_marker(world, "LevelSettings").is_none() { return; }
    let Some((go, k)) = first_terrain_collider(world) else { return };
    let name = match map_name { "day7" | "bay5" | "bay7" | "terminal" | "terminal2" | "terminal_dm" | "station" | "develop" => "concrete", _ => "soil" };
    if let Component::Collider(c) = &mut world.gos[go].comps[k] { c.material = Some(Arc::new(PhysicMaterial::named(name))); }
}
