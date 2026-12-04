//! The `server_player` prefab (PoolManager pool "server_player" of the `server_add` scene): the third-person rig hierarchy, the
//! `HitBody` capsules, the `Animation` clip list and the controller parameters, loaded through `cw-data`; and the live
//! [`PlayerObject`] a pool item becomes (rig + Animation + AnimationsThird + HitBody).
use crate::anim::Animation;
use crate::capsule::CapsuleDef;
use crate::clip::AnimationClip;
use crate::hitbody::{HitBody, HitBone};
use crate::rig::{affine_inverse, Rig};
use crate::third::{AnimationsThird, ThirdState};
use cw_data::scene::{Component, GameObject};
use cw_data::{jv, ColliderKind, ConvertedRoot, GuidIndex, World};
use cw_math::{Quaternion, Vector3};
use serde_json::Value;
use std::collections::HashMap;
use std::sync::Arc;

/// `CVars.pl_stand_height`, `CVars.pl_seat_height` (`CVars.cs`).
pub const PL_STAND_HEIGHT: f32 = 0.65;
pub const PL_SEAT_HEIGHT: f32 = 0.2;
/// `CVars.g_tickrate`: the capacity of the hit history.
pub const G_TICKRATE: usize = 55;

/// The `CharacterController` of the player object. The `server_add` prefab has none, so `BaseMoveController.Init`
/// (`BaseMoveController.cs` lines 300-307) adds one: `slopeLimit = 50`, `stepOffset = 0.35`, `radius = 0.4`, `height = 1.74`; the
/// rest are the port's `CharacterController` defaults (`Port/Engine/Physics.cs`: `skinWidth` 0.08, `minMoveDistance` 0, `center` 0).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct CharacterControllerParams {
    pub center: Vector3,
    pub radius: f32,
    pub height: f32,
    pub slope_limit: f32,
    pub step_offset: f32,
    pub skin_width: f32,
    pub min_move_distance: f32,
    /// true when the prefab itself carries the component (then the values are the prefab's).
    pub from_prefab: bool,
}
impl CharacterControllerParams {
    pub const ADDED_BY_INIT: Self = Self { center: Vector3::ZERO, radius: 0.4, height: 1.74, slope_limit: 50.0, step_offset: 0.35, skin_width: 0.08, min_move_distance: 0.0, from_prefab: false };
}

/// The loaded prefab: immutable, instantiated per pool item.
pub struct PlayerPrefab {
    /// The rest-pose hierarchy; node 0 is the `server_player` root (the controller's Transform).
    pub rig: Rig,
    pub proxy: usize,
    pub head: usize,
    pub root_camera: Option<usize>,
    pub model: usize,
    pub spine: usize,
    pub hit_nodes: [usize; 11],
    pub hit_capsules: [CapsuleDef; 11],
    pub hit_proxy: usize,
    /// The hit bones' GameObject names (`eRaycastHit.transform.name`) and their `DamageX.X` (prefab values; 1 when absent)
    pub hit_names: [String; 11],
    pub hit_damage_x: [f32; 11],
    /// The `Animation.m_Animations` clips in order (state name = clip name).
    pub clips: Vec<Arc<AnimationClip>>,
    pub controller: CharacterControllerParams,
    /// `gameObject.layer` of the `server_player` root (`BaseMoveController.Init`: `controller.gameObject.layer = gameObject.layer`)
    pub layer: i32,
}

fn script_of<'a>(g: &'a GameObject, name: &str) -> Option<&'a cw_data::Behaviour> {
    g.comps.iter().find_map(|c| match c { Component::Behaviour(b) if b.script == name => Some(b), _ => None })
}

impl PlayerPrefab {
    /// Load the converted data's `server_add` scene and build the prefab (`Loader::load_scene("server_add")`).
    pub fn load(root: &ConvertedRoot) -> Result<Self, String> {
        let mut loader = cw_data::scene::Loader::new(root.clone())?;
        if !loader.load_scene("server_add")? { return Err("scene server_add not found in the converted data".into()); }
        Self::from_world(&loader.world, root, &loader.index)
    }

    /// Build the prefab from a world that has the `server_add` scene loaded: the first `server_player` object with a `HitBody`
    /// (the 32 pool items are identical). `AnimationsThird` marks the `model` Transform; its `Animation` component (class 111) is
    /// read from the scene file (cw-data does not build it), the clips from the guid index.
    pub fn from_world(world: &World, root: &ConvertedRoot, index: &GuidIndex) -> Result<Self, String> {
        let player = world.gos.iter().position(|g| g.name == "server_player" && script_of(g, "HitBody").is_some())
            .ok_or("no server_player object with a HitBody in the loaded scenes")?;
        // the subtree in depth-first order (parents first); gos index -> rig index
        let mut rig = Rig::new();
        let mut map: HashMap<usize, usize> = HashMap::new();
        let mut order: Vec<usize> = Vec::new();
        let mut stack = vec![(player, None::<usize>)];
        while let Some((gi, parent)) = stack.pop() {
            let g = &world.gos[gi];
            let ri = rig.add(&g.name, parent, g.local_pos, g.local_rot, g.local_scale);
            map.insert(gi, ri);
            order.push(gi);
            for &c in g.children.iter().rev() { stack.push((c, Some(ri))); }
        }
        // Rig::add pushes children in pop order, which is the child order (children were pushed reversed)
        let hit_beh = script_of(&world.gos[player], "HitBody").unwrap();
        let scene = world.gos[player].scene;
        let mut hit_nodes = [0usize; 11];
        let mut hit_capsules = [CapsuleDef { center: Vector3::ZERO, radius: 0.0, height: 0.0, direction: 0 }; 11];
        let mut hit_names: [String; 11] = Default::default();
        let mut hit_damage_x = [1.0f32; 11];
        let node_of = |field: &str| -> Result<usize, String> {
            let go = world.ref_go(scene, hit_beh.data.get(field).ok_or_else(|| format!("HitBody has no field {field}"))?).ok_or_else(|| format!("HitBody.{field} does not resolve"))?;
            map.get(&go).copied().ok_or_else(|| format!("HitBody.{field} is outside the player object"))
        };
        for b in HitBone::ALL {
            let field = b.field();
            let ri = node_of(field)?;
            let go = order.iter().copied().find(|g| map[g] == ri).unwrap();
            let cap = world.gos[go].comps.iter().find_map(|c| match c {
                Component::Collider(col) => match &col.kind { ColliderKind::Capsule { center, radius, height, direction } => Some(CapsuleDef { center: *center, radius: *radius, height: *height, direction: *direction }), _ => None },
                _ => None,
            }).ok_or_else(|| format!("{field}: no CapsuleCollider"))?;
            hit_nodes[b.index()] = ri;
            hit_capsules[b.index()] = cap;
            hit_names[b.index()] = world.gos[go].name.clone();
            if let Some(dx) = script_of(&world.gos[go], "DamageX") {
                if let Some(x) = dx.data.get("X").and_then(|v| v.as_f64()) { hit_damage_x[b.index()] = x as f32; }
            }
        }
        let hit_proxy = node_of("proxy")?;

        // CharacterController of the prefab, if any
        let mut controller = CharacterControllerParams::ADDED_BY_INIT;
        for &gi in &order {
            for c in &world.gos[gi].comps {
                if let Component::Collider(col) = c {
                    if let ColliderKind::CharacterController { center, radius, height, slope_limit, step_offset, skin_width, min_move_distance } = &col.kind {
                        controller = CharacterControllerParams { center: *center, radius: *radius, height: *height, slope_limit: *slope_limit, step_offset: *step_offset, skin_width: *skin_width, min_move_distance: *min_move_distance, from_prefab: true };
                    }
                }
            }
        }

        // the model (AnimationsThird / Animation) and the controller's named Transforms (ServerMoveController.Init)
        let model_go = order.iter().copied().find(|&g| script_of(&world.gos[g], "AnimationsThird").is_some()).ok_or("no AnimationsThird in the player object")?;
        let model = map[&model_go];
        let proxy = rig.find(0, "proxy").ok_or("no proxy")?;
        let head = rig.find(0, "proxy/head").ok_or("no proxy/head")?;
        let root_camera = rig.find(head, "camera");
        let spine = rig.find_hierarchy(model, "NPC_Spine1").ok_or("no NPC_Spine1")?;

        // the Animation component's clips
        let clips = Self::load_clips(world, root, index, model_go)?;
        rig.sync();
        Ok(Self { layer: world.gos[player].layer, rig, proxy, head, root_camera, model, spine, hit_nodes, hit_capsules, hit_proxy, hit_names, hit_damage_x, clips, controller })
    }

    fn load_clips(world: &World, root: &ConvertedRoot, index: &GuidIndex, model_go: usize) -> Result<Vec<Arc<AnimationClip>>, String> {
        let g = &world.gos[model_go];
        let path = &world.scenes[g.scene].path;
        let txt = std::fs::read_to_string(path).map_err(|e| format!("{}: {e}", path.display()))?;
        let doc: Value = serde_json::from_str(&txt).map_err(|e| format!("{}: {e}", path.display()))?;
        let objs = doc.get("objects").ok_or("scene without objects")?;
        let go_obj = objs.get(&g.fid).ok_or("model GameObject missing in its scene file")?;
        let comps = go_obj.pointer("/data/m_Component").and_then(|c| c.as_array()).ok_or("model GameObject without components")?;
        let anim_fid = comps.iter().find_map(|e| e.as_object().and_then(|m| m.get("111")).map(|r| jv::fid_key(r.get("fileID").unwrap_or(&Value::Null)))).ok_or("model has no Animation component")?;
        let an = objs.get(&anim_fid).and_then(|o| o.get("data")).ok_or("Animation component missing in its scene file")?;
        let list = an.get("m_Animations").and_then(|l| l.as_array()).ok_or("Animation without m_Animations")?;
        let mut cache: HashMap<String, Arc<AnimationClip>> = HashMap::new();
        let mut out = Vec::new();
        for r in list {
            let Some(guid) = jv::s(r, "guid") else { continue };
            if let Some(c) = cache.get(guid) { out.push(c.clone()); continue; }
            let Some(entry) = index.entry(guid) else { continue };
            let Some(p) = GuidIndex::json_path(root, entry) else { continue };
            let txt = std::fs::read_to_string(&p).map_err(|e| format!("{}: {e}", p.display()))?;
            let v: Value = serde_json::from_str(&txt).map_err(|e| format!("{}: {e}", p.display()))?;
            let clip = Arc::new(AnimationClip::from_json(&v));
            cache.insert(guid.to_string(), clip.clone());
            out.push(clip);
        }
        let _ = root;
        Ok(out)
    }

    /// A pool item: the rig copy, its `Animation` with every clip added (`AddClip(clip, clip.name)`), `AnimationsThird.Awake`.
    pub fn instantiate(&self, hit_capacity: usize) -> Result<PlayerObject, String> {
        let mut rig = self.rig.clone();
        let mut anim = Animation::new(self.model);
        for c in &self.clips { anim.add_clip(&rig, c.clone(), &c.name); }
        let third = AnimationsThird::awake(&mut anim, &rig, self.spine)?;
        // AnimationsThird.Awake: `_hierarchy.Init(transform)` (the model and every Transform under it, parent before children)
        let mut hierarchy = Vec::new();
        let mut stack = vec![self.model];
        while let Some(n) = stack.pop() {
            hierarchy.push((n, rig.local_position(n), rig.local_euler_angles(n)));
            stack.extend(rig.nodes[n].children.iter().rev().copied());
        }
        rig.sync();
        let hit = HitBody::new(self.hit_proxy, self.hit_nodes, self.hit_capsules, hit_capacity);
        Ok(PlayerObject { rig, anim, third, hit, proxy: self.proxy, head: self.head, root_camera: self.root_camera, model: self.model, hierarchy })
    }
}

/// One live `server_player` object.
pub struct PlayerObject {
    pub rig: Rig,
    pub anim: Animation,
    pub third: AnimationsThird,
    pub hit: HitBody,
    pub proxy: usize,
    pub head: usize,
    pub root_camera: Option<usize>,
    pub model: usize,
    /// `AnimationsThird._hierarchy` (Hierarchy.cs): the Awake-time `localPosition` / `localEulerAngles` of the model subtree
    hierarchy: Vec<(usize, Vector3, Vector3)>,
}

impl PlayerObject {
    /// `PlayerTransform` (the object's root) position and `worldToLocalMatrix` rows (`UnityMatrix(AffineInverse(world))`).
    pub fn player_transform(&mut self) -> (Vector3, [[f32; 4]; 3]) {
        let w = self.rig.world(0);
        let inv = affine_inverse(&w);
        let rows = [
            [inv.basis.r0[0], inv.basis.r0[1], inv.basis.r0[2], inv.origin.x],
            [inv.basis.r1[0], inv.basis.r1[1], inv.basis.r1[2], inv.origin.y],
            [inv.basis.r2[0], inv.basis.r2[1], inv.basis.r2[2], inv.origin.z],
        ];
        (Vector3::new(w.origin.x, w.origin.y, w.origin.z), rows)
    }

    /// `ServerMoveController.Init` (after `BaseMoveController.Init`): `root = proxy/head`, `root.localRotation = Euler(state.euler)`,
    /// `root.localPosition = (0, pl_stand_height, 0)`.
    pub fn init_controller(&mut self, euler: Vector3) {
        self.rig.set_local_rotation(self.head, Quaternion::euler_v(euler));
        self.rig.set_local_position(self.head, Vector3::new(0.0, PL_STAND_HEIGHT, 0.0));
    }
    /// the root transform's world position
    pub fn root_position(&mut self) -> Vector3 { self.rig.position(0) }
    /// `BaseMoveController.Position = v` (and the end of `Move`): `controllerTransform.position = v; proxy.position = v`.
    pub fn set_position(&mut self, pos: Vector3) {
        self.rig.set_position(0, pos);
        self.rig.set_position(self.proxy, pos);
    }
    /// The first three lines of `ServerMoveController.Tick`.
    pub fn tick_rotations(&mut self, euler: Vector3) {
        self.rig.set_rotation(self.head, Quaternion::euler(270.0, euler.y, 0.0));
        if let Some(c) = self.root_camera { self.rig.set_rotation(c, Quaternion::euler(euler.x + 90.0, euler.y, euler.z)); }
        self.rig.set_rotation(self.model, Quaternion::euler(0.0, euler.y, 0.0));
    }
    /// `ServerMoveController.OnStand`.
    pub fn on_stand(&mut self) {
        self.rig.set_local_position(self.head, Vector3::new(0.0, PL_STAND_HEIGHT, 0.0));
        self.rig.set_local_position(self.model, Vector3::new(0.0, -0.9, 0.0));
    }
    /// `ServerMoveController.OnSeat`.
    pub fn on_seat(&mut self) {
        self.rig.set_local_position(self.head, Vector3::new(0.0, PL_SEAT_HEIGHT, 0.0));
        self.rig.set_local_position(self.model, Vector3::new(0.0, -0.9, 0.0));
    }

    /// The Animation component's frame update (priority 550, before `LateUpdate`): `dt` = `GameTime.deltaTime`.
    pub fn animation_tick(&mut self, dt: f32) { self.anim.tick(&mut self.rig, dt); }
    /// `AnimationsThird.CallLateUpdate`.
    pub fn animations_late_update(&mut self, st: &ThirdState) {
        let (pos, m) = self.player_transform();
        self.third.late_update(&mut self.anim, &mut self.rig, st, pos, &m);
    }
    /// `HitBody.Add(time)` (`ServerNetPlayer.CallLateUpdate` while alive).
    pub fn hit_add(&mut self, time: f32) { self.hit.add(&mut self.rig, time); }
    /// What `Pool.Despawn` -> `PoolItem.OnPoolDespawn` does to the object's state that the server reads: `HitBody` clears
    /// its history and `AnimationsThird` restores the model subtree's Awake-time locals (`_hierarchy.Reset()`). The
    /// `Animation` keeps its states (the `server_player` pool leaves despawned objects active).
    pub fn on_pool_despawn(&mut self) {
        // Pool.Despawn: ChangeParent to the pool, then `CachedTransform.Reset()` of the root (local position zero under the
        // pool's GameObject, which sits at the origin; the root keeps no rotation of its own)
        self.rig.set_position(0, Vector3::ZERO);
        self.hit.clear();
        for &(n, pos, euler) in &self.hierarchy {
            self.rig.set_local_position(n, pos);
            self.rig.set_local_euler_angles(n, euler);
        }
    }
}
