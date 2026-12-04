//! Port of `CW_Godot/src/Port/Physics/PhysicsBridge.cs` (the Jolt path), line by line, f32, same float order.
//! `Port/Physics/PhysX/` is not ported (PLAN.md Phase 6). The C# statics (`s_Colliders`, `s_ByBody`, `s_Ignored`, the
//! settings in `ProjectSettingsData` / `Physics`) are fields of [`PhysicsBridge`]; the Godot space is a [`PhysicsWorld`].
//!
//! Unity space and Godot space are the same here (`Transform.ToGodot/FromGodot` are the identity in the port), so
//! `cw_math::Vector3` and `GVec3` convert field by field.
use crate::world::*;
use cw_math::godot::{GQuat, GVec3};
use cw_math::{mathf, Quaternion, Vector3};
use std::collections::HashSet;

/// `Engine/Physics.cs` `CollisionFlags`
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub struct CollisionFlags(pub u32);
impl CollisionFlags {
    pub const NONE: Self = Self(0);
    pub const SIDES: Self = Self(1);
    pub const ABOVE: Self = Self(2);
    pub const BELOW: Self = Self(4);
    pub fn has(self, f: Self) -> bool { self.0 & f.0 != 0 }
}
impl std::ops::BitOr for CollisionFlags { type Output = Self; fn bitor(self, o: Self) -> Self { Self(self.0 | o.0) } }
impl std::ops::BitOrAssign for CollisionFlags { fn bitor_assign(&mut self, o: Self) { self.0 |= o.0 } }

/// index of a collider in the bridge (`Collider` object identity; the Jolt body's `collider_id` is index + 1)
pub type ColliderId = usize;

/// `Engine/Physics.cs` `RaycastHit` (the fields the bridge sets)
#[derive(Clone, Copy, Debug, Default)]
pub struct RaycastHit {
    pub point: Vector3,
    pub normal: Vector3,
    pub distance: f32,
    pub collider: Option<ColliderId>,
}

/// `Engine/Physics.cs` `ControllerColliderHit`
#[derive(Clone, Copy, Debug)]
pub struct ControllerColliderHit {
    pub controller: ColliderId,
    pub collider: Option<ColliderId>,
    pub point: Vector3,
    pub normal: Vector3,
    pub move_direction: Vector3,
    pub move_length: f32,
}

/// `Engine/Physics.cs` `CharacterController` plus the transform fields the bridge reads (`transform.position`,
/// `GodotRotation`, `lossyScale`) and the body's synced-pose cache (`m_SyncedXf`).
#[derive(Clone, Debug)]
pub struct CharacterController {
    pub position: Vector3,
    /// `transform.GodotRotation` (Godot quaternion; `Normalized()` before use as in `SyncTransform`)
    pub rotation: GQuat,
    /// `transform.lossyScale`
    pub scale: Vector3,
    pub radius: f32,
    pub height: f32,
    pub center: Vector3,
    pub slope_limit: f32,
    pub step_offset: f32,
    pub skin_width: f32,
    pub min_move_distance: f32,
    pub velocity: Vector3,
    pub collision_flags: CollisionFlags,
    // the CharacterBody3D node's GlobalTransform (what the Godot node holds) and the pose SyncTransform last wrote
    node_xf: Transform3D,
    synced_xf: Option<Transform3D>,
    shape: Option<ShapeId>,
    shape_pos: GVec3,
}

impl CharacterController {
    /// Unity defaults of the class (`radius 0.5, height 2, slopeLimit 45, stepOffset 0.3, skinWidth 0.08`)
    pub fn new(position: Vector3, rotation: GQuat) -> Self {
        Self {
            position,
            rotation,
            scale: Vector3::ONE,
            radius: 0.5,
            height: 2.0,
            center: Vector3::ZERO,
            slope_limit: 45.0,
            step_offset: 0.3,
            skin_width: 0.08,
            min_move_distance: 0.0,
            velocity: Vector3::ZERO,
            collision_flags: CollisionFlags::NONE,
            node_xf: Transform3D::IDENTITY,
            synced_xf: None,
            shape: None,
            shape_pos: GVec3::new(0.0, 0.0, 0.0),
        }
    }
}

enum ColliderKind {
    Static,
    /// a Rigidbody's collider: one simulated `RigidBody3D` (`EnsureBody` / `ApplyRigidbody`)
    Rigid,
    Controller(Box<CharacterController>),
}

struct Collider {
    kind: ColliderKind,
    layer: u32,
    body: Option<BodyRid>,
}

/// `Mathf`-free C# `Math.Max(float, float)` (NaN-propagating; `Max(-0, +0) = +0`)
fn cs_max(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() { if x > y { x } else { y } } else { x }
    } else if x.is_sign_negative() { y } else { x }
}
/// C# `Math.Min(float, float)`
fn cs_min(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() { if x < y { x } else { y } } else { x }
    } else if x.is_sign_negative() { x } else { y }
}
fn to_godot(v: Vector3) -> GVec3 { GVec3::new(v.x, v.y, v.z) }
fn from_godot(v: GVec3) -> Vector3 { Vector3::new(v.x, v.y, v.z) }
/// `float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance`
fn clamp_dist(distance: f32) -> f32 { if distance.is_infinite() || distance > 1e5 { 1e5 } else { distance } }

pub struct PhysicsBridge {
    pub world: PhysicsWorld,
    /// `ProjectSettingsData.CollideMatrix` (Unity m_LayerCollisionMatrix: bit j of row i = layers i and j collide)
    pub collide_matrix: [u32; 32],
    /// `Physics.raycastsHitTriggers` (default true)
    pub raycasts_hit_triggers: bool,
    /// `GameTime.deltaTime` (for `CharacterController.velocity`)
    pub delta_time: f32,
    pub sweep_log: bool, // TEMP-CMDLOG
    colliders: Vec<Collider>,
    ignored: HashSet<(ColliderId, ColliderId)>,
}

impl PhysicsBridge {
    pub fn new(collide_matrix: [u32; 32]) -> Self {
        Self { world: PhysicsWorld::new(), collide_matrix, raycasts_hit_triggers: true, delta_time: 0.0, sweep_log: false, colliders: Vec::new(), ignored: HashSet::new() }
    }

    /// `PhysicsBridge.MaskFor`
    pub fn mask_for(&self, layer: i32) -> u32 { self.collide_matrix[mathf::clamp_i(layer, 0, 31) as usize] }

    // ------------------------------------------------------------ bodies
    /// `PhysicsBridge.Attach/Refresh/BuildShape/SyncTransform` for a static map collider (`StaticBody3D` / `Area3D`
    /// with its one `CollisionShape3D`). The shape and transforms come from the converted level data.
    pub fn add_static_collider(&mut self, c: &StaticColliderInput) -> Option<ColliderId> {
        let id = self.colliders.len();
        let mask = self.mask_for(c.layer as i32);
        let mut input = c.clone();
        input.collider_id = id as u64 + 1; // Jolt-side collider id (0 = none), like `s_ByBody` misses for unknown ids
        let body = self.world.add_static(&input, mask);
        self.colliders.push(Collider { kind: ColliderKind::Static, layer: c.layer, body });
        body.map(|_| id)
    }

    /// `PhysicsBridge.SyncTransform(c)` of a non-controller collider
    pub fn sync_static_transform(&mut self, id: ColliderId, xf: &Transform3D) {
        if let Some(b) = self.colliders[id].body { self.world.set_transform(b, xf); }
    }

    /// `PhysicsBridge.Attach` + `Refresh` of a `CharacterController`: a `CharacterBody3D` (kinematic) with a capsule
    /// shape (`BuildShape` `case CharacterController`), layer `1 << layer`, mask `MaskFor(layer)`, then `SyncTransform`.
    pub fn add_controller(&mut self, layer: u32, mut cc: CharacterController) -> ColliderId {
        let id = self.colliders.len();
        // BuildShape: Vector3 s = c.transform.lossyScale; a = abs(s)
        let s = cc.scale;
        let a = Vector3::new(s.x.abs(), s.y.abs(), s.z.abs());
        let r = cc.radius * cs_max(a.x, a.z);
        let h = cs_max(cc.height * a.y, 2.0 * r);
        cc.shape = self.world.make_capsule(r, h);
        // c.m_Shape.Position = ToGodot(Vector3.Scale(center, s))
        cc.shape_pos = to_godot(Vector3::scale(cc.center, s));
        let mask = self.mask_for(layer as i32);
        let node_xf = Self::sync_pose(&cc);
        let shape_xf = Transform3D::new(Transform3D::IDENTITY.basis, cc.shape_pos);
        let body = cc.shape.and_then(|sh| self.world.add_body(sh, &shape_xf, &node_xf, BodyKind::Kinematic, 1u32 << layer, mask, id as u64 + 1));
        cc.node_xf = node_xf;
        cc.synced_xf = Some(node_xf);
        self.colliders.push(Collider { kind: ColliderKind::Controller(Box::new(cc)), layer, body });
        id
    }

    /// `PhysicsBridge.EnsureBody` + `ApplyRigidbody` + `ApplyPhysicMaterial` + `BuildShape` of a GameObject with a Rigidbody
    /// and one collider: a simulated `RigidBody3D` at `xf` (layer `1 << layer`, mask `MaskFor(layer)`).
    pub fn add_rigidbody(&mut self, layer: u32, shape: &ShapeInput, shape_xf: &Transform3D, xf: &Transform3D, r: &RigidInput) -> Option<ColliderId> {
        let id = self.colliders.len();
        let mask = self.mask_for(layer as i32);
        let sh = self.world.make_shape(shape)?;
        let body = self.world.add_rigid(sh, shape_xf, xf, 1u32 << layer, mask, id as u64 + 1, r);
        self.colliders.push(Collider { kind: ColliderKind::Rigid, layer, body });
        body.map(|_| id)
    }
    /// the simulated pose `SyncRigidbodies` reads back: (`GlobalTransform.Origin`, `Basis.GetRotationQuaternion()`)
    pub fn rigid_pose(&self, id: ColliderId) -> Option<(Vector3, GQuat)> {
        let b = self.colliders.get(id)?.body?;
        let t = self.world.transform(b)?;
        Some((from_godot(t.origin), t.basis.get_rotation_quaternion()))
    }
    /// `Rigidbody.position/rotation = ...` (`PhysicsBridge.Teleport`)
    pub fn teleport_rigid(&mut self, id: ColliderId, position: Vector3, rotation: GQuat) {
        if let Some(b) = self.colliders[id].body { self.world.set_transform(b, &Transform3D::from_quat(rotation.normalized(), to_godot(position))); }
    }
    /// `Rigidbody.velocity = v`
    pub fn set_rigid_velocity(&mut self, id: ColliderId, v: Vector3) {
        if let Some(b) = self.colliders[id].body { self.world.set_linear_velocity(b, to_godot(v)); }
    }
    pub fn rigid_velocity(&self, id: ColliderId) -> Vector3 {
        self.colliders.get(id).and_then(|c| c.body).map(|b| from_godot(self.world.linear_velocity(b))).unwrap_or(Vector3::ZERO)
    }

    /// `PhysicsBridge.Detach` (the body is removed; the id stays reserved)
    pub fn remove_collider(&mut self, id: ColliderId) {
        if let Some(b) = self.colliders[id].body.take() { self.world.remove_body(b); }
    }

    pub fn controller(&self, id: ColliderId) -> Option<&CharacterController> {
        match &self.colliders.get(id)?.kind { ColliderKind::Controller(c) => Some(c), _ => None }
    }
    pub fn controller_mut(&mut self, id: ColliderId) -> Option<&mut CharacterController> {
        match &mut self.colliders.get_mut(id)?.kind { ColliderKind::Controller(c) => Some(c), _ => None }
    }
    pub fn body_of(&self, id: ColliderId) -> Option<BodyRid> { self.colliders.get(id)?.body }
    pub fn layer_of(&self, id: ColliderId) -> u32 { self.colliders[id].layer }

    /// the pose `SyncTransform` writes: `new Transform3D(new Basis(t.GodotRotation.Normalized()), t.GodotPosition)`
    fn sync_pose(cc: &CharacterController) -> Transform3D {
        Transform3D::from_quat(cc.rotation.normalized(), to_godot(cc.position))
    }

    /// `PhysicsBridge.SyncTransform(c)` for a controller: writes the body only when the pose changed since the last write
    /// (the C# `m_SyncedXf` cache: a pose equal to the last *synced* one is not rewritten even if the node has moved since).
    pub fn sync_transform(&mut self, id: ColliderId) {
        let body = self.colliders[id].body;
        let ColliderKind::Controller(cc) = &mut self.colliders[id].kind else { return };
        if body.is_none() { return; }
        let xf = Self::sync_pose(cc);
        if cc.synced_xf == Some(xf) { return; }
        cc.node_xf = xf;
        cc.synced_xf = Some(xf);
        self.world.set_transform(body.unwrap(), &xf);
    }

    /// `body.GlobalPosition = ToGodot(p); cc.transform.SetGodotPosition(body.GlobalPosition)`
    fn set_controller_position(&mut self, id: ColliderId, p: Vector3) {
        let body = self.colliders[id].body;
        let ColliderKind::Controller(cc) = &mut self.colliders[id].kind else { return };
        cc.node_xf.origin = to_godot(p);
        cc.position = from_godot(cc.node_xf.origin);
        if let Some(b) = body { let xf = cc.node_xf; self.world.set_transform(b, &xf); }
    }

    /// where the controller's body node is (Unity space): the pose last written by `SyncTransform` or a move
    pub fn controller_node_position(&self, id: ColliderId) -> Option<Vector3> {
        match &self.colliders.get(id)?.kind { ColliderKind::Controller(cc) => Some(from_godot(cc.node_xf.origin)), _ => None }
    }

    /// `PhysicsBridge.Bounds(controller)` = `collider.bounds`: `m_Shape.GlobalTransform * LocalAabb(capsule)` (GodotSharp's
    /// `Transform3D * Aabb`, through the body node's basis, which `SyncTransform` sets from the transform's rotation), then
    /// `new Bounds(FromGodot(aabb.Position), 0).Encapsulate(FromGodot(aabb.End))`. Returns that Bounds' (center, extents).
    pub fn controller_bounds(&self, id: ColliderId) -> Option<(Vector3, Vector3)> {
        let ColliderKind::Controller(cc) = &self.colliders.get(id)?.kind else { return None };
        let s = cc.scale; let a = Vector3::new(s.x.abs(), s.y.abs(), s.z.abs());
        let r = cc.radius * cs_max(a.x, a.z);
        let h = cs_max(cc.height * a.y, 2.0 * r);
        let xf = Self::shape_global(cc);
        // LocalAabb: new Aabb(new Vector3(-r, -h * 0.5f, -r), new Vector3(r * 2f, h, r * 2f)); min = Position, max = Position + Size
        let pos = [-r, -h * 0.5, -r];
        let size = [r * 2.0, h, r * 2.0];
        let mn = pos;
        let mx = [pos[0] + size[0], pos[1] + size[1], pos[2] + size[2]];
        let rows = [xf.basis.r0, xf.basis.r1, xf.basis.r2];
        let o = [xf.origin.x, xf.origin.y, xf.origin.z];
        let (mut tmin, mut tmax) = (o, o);
        for i in 0..3 {
            for j in 0..3 {
                // `transform.Basis[j][i]` = column j, component i = rows[i][j]
                let e = rows[i][j] * mn[j];
                let f = rows[i][j] * mx[j];
                if e < f { tmin[i] += e; tmax[i] += f; } else { tmin[i] += f; tmax[i] += e; }
            }
        }
        let size = [tmax[0] - tmin[0], tmax[1] - tmin[1], tmax[2] - tmin[2]];
        let end = [tmin[0] + size[0], tmin[1] + size[1], tmin[2] + size[2]];
        let p0 = from_godot(GVec3::new(tmin[0], tmin[1], tmin[2]));
        let p1 = from_godot(GVec3::new(end[0], end[1], end[2]));
        // Bounds(p0, 0).Encapsulate(p1): SetMinMax(Min(min, p1), Max(max, p1)): extents = (max - min) * 0.5, center = min + extents
        let (lo, hi) = (Vector3::min(p0, p1), Vector3::max(p0, p1));
        let extents = (hi - lo) * 0.5;
        Some((lo + extents, extents))
    }

    /// `cc.m_Shape.GlobalTransform` = body node transform * the shape node's local transform
    fn shape_global(cc: &CharacterController) -> Transform3D {
        xform_mul(&cc.node_xf, &Transform3D::new(Transform3D::IDENTITY.basis, cc.shape_pos))
    }

    // ------------------------------------------------------------ queries (Unity space in/out)
    /// `PhysicsBridge.ToHit`
    fn to_hit(&self, r: &RayResult, origin: Vector3) -> RaycastHit {
        let point = from_godot(r.position);
        RaycastHit { point, normal: from_godot(r.normal), distance: Vector3::distance(origin, point), collider: self.collider_by_id(r.collider_id) }
    }
    fn collider_by_id(&self, id: u64) -> Option<ColliderId> {
        if id == 0 { return None; }
        let i = id as usize - 1;
        if i < self.colliders.len() && self.colliders[i].body.is_some() { Some(i) } else { None }
    }

    /// `PhysicsBridge.Raycast` (`PxEngine.Active` is false)
    pub fn raycast(&self, origin: Vector3, dir: Vector3, distance: f32, mask: i32) -> Option<RaycastHit> {
        self.raycast_jolt(origin, dir, distance, mask, false)
    }

    /// `PhysicsBridge.LinecastForJobs(space, start, end, mask)` (the job-thread variant; Physics.Linecast's boolean form)
    pub fn linecast_for_jobs(&self, start: Vector3, end: Vector3, mask: i32) -> bool {
        let dir = end - start;
        let distance = dir.magnitude();
        let d = dir.normalized();
        if d.sqr_magnitude() < 1e-12 { return false; }
        let dist = clamp_dist(distance);
        self.world.intersect_ray(to_godot(start), to_godot(start + d * dist), mask as u32, self.raycasts_hit_triggers, false, &[]).is_some()
    }

    /// `Physics.Linecast(start, end, out hit, mask)`: `Raycast(start, d, out hit, d.magnitude, mask)`
    pub fn linecast(&self, start: Vector3, end: Vector3, mask: i32) -> Option<RaycastHit> {
        let d = end - start;
        self.raycast(start, d, d.magnitude(), mask)
    }

    /// `PhysicsBridge.RaycastJolt`
    pub fn raycast_jolt(&self, origin: Vector3, dir: Vector3, distance: f32, mask: i32, hit_back_faces: bool) -> Option<RaycastHit> {
        let d = dir.normalized();
        if d.sqr_magnitude() < 1e-12 { return None; }
        let dist = clamp_dist(distance);
        let r = self.world.intersect_ray(to_godot(origin), to_godot(origin + d * dist), mask as u32, self.raycasts_hit_triggers, hit_back_faces, &[])?;
        Some(self.to_hit(&r, origin))
    }

    /// `PhysicsBridge.RaycastAll`: up to 64 rays, each excluding the bodies already hit (`Create` leaves `hit_back_faces` at its default, true)
    pub fn raycast_all(&self, origin: Vector3, dir: Vector3, distance: f32, mask: i32) -> Vec<RaycastHit> {
        let mut list = Vec::new();
        let d = dir.normalized();
        let dist = clamp_dist(distance);
        let mut exclude: Vec<BodyRid> = Vec::new();
        for _ in 0..64 {
            let Some(r) = self.world.intersect_ray(to_godot(origin), to_godot(origin + d * dist), mask as u32, self.raycasts_hit_triggers, true, &exclude) else { break };
            list.push(self.to_hit(&r, origin));
            exclude.push(r.rid);
        }
        list
    }

    /// `PhysicsBridge.OverlapSphere` (areas included; at most 256 shape hits; first occurrence of a collider kept)
    pub fn overlap_sphere(&mut self, pos: Vector3, radius: f32, mask: i32) -> Vec<ColliderId> {
        let Some(shape) = self.world.query_sphere(radius) else { return Vec::new() };
        let q = ShapeQuery { shape, transform: Transform3D::new(Transform3D::IDENTITY.basis, to_godot(pos)), motion: GVec3::new(0.0, 0.0, 0.0), margin: 0.0, mask: mask as u32, collide_with_areas: true, exclude: &[] };
        let hits = self.world.intersect_shape(&q, 256);
        let mut res: Vec<ColliderId> = Vec::new();
        for (cid, _) in hits {
            if let Some(c) = self.collider_by_id(cid) { if !res.contains(&c) { res.push(c); } }
        }
        res
    }

    /// `PhysicsBridge.CapsuleCast` -> `CapsuleCastJolt`. Returns `Some(hit)` for a hit (for `overlap_only`, `Some(default)`).
    pub fn capsule_cast(&mut self, p1: Vector3, p2: Vector3, radius: f32, dir: Vector3, distance: f32, mask: i32, overlap_only: bool) -> Option<RaycastHit> {
        let mid = (p1 + p2) * 0.5;
        let len = (p2 - p1).magnitude();
        let shape = if len < 1e-5 { self.world.query_sphere(radius) } else { self.world.query_capsule(radius, len + 2.0 * radius) }?;
        let basis = if len < 1e-5 { Transform3D::IDENTITY.basis } else {
            let q = Quaternion::from_to_rotation(Vector3::UP, (p2 - p1).normalized());
            crate::world::GBasis3::from_quat(GQuat::new(q.x, q.y, q.z, q.w))
        };
        let mut p = ShapeQuery { shape, transform: Transform3D::new(basis, to_godot(mid)), motion: GVec3::new(0.0, 0.0, 0.0), margin: 0.0, mask: mask as u32, collide_with_areas: self.raycasts_hit_triggers, exclude: &[] };
        if overlap_only { return if !self.world.intersect_shape(&p, 1).is_empty() { Some(RaycastHit::default()) } else { None }; }
        let dist = clamp_dist(distance);
        p.motion = to_godot(dir.normalized() * dist);
        let (safe, unsafe_) = self.world.cast_motion(&p)?;
        if safe >= 1.0 { return None; }
        p.transform = Transform3D::new(basis, to_godot(mid + dir.normalized() * dist * unsafe_));
        let info = self.world.rest_info(&p);
        let mut hit = RaycastHit { distance: dist * safe, ..Default::default() };
        if let Some(info) = info {
            hit.point = from_godot(info.point);
            hit.normal = from_godot(info.normal);
            hit.collider = self.collider_by_id(info.collider_id);
        }
        Some(hit)
    }

    /// `Physics.CheckCapsule`: `CapsuleCast(start, end, radius, up, out _, 0, mask, overlapOnly: true)`
    pub fn check_capsule(&mut self, start: Vector3, end: Vector3, radius: f32, mask: i32) -> bool {
        self.capsule_cast(start, end, radius, Vector3::UP, 0.0, mask, true).is_some()
    }

    /// `PhysicsBridge.RaycastCollider`
    pub fn raycast_collider(&self, c: ColliderId, origin: Vector3, direction: Vector3, distance: f32) -> Option<RaycastHit> {
        if self.colliders[c].body.is_none() { return None; }
        self.raycast_all(origin, direction, distance, !0).into_iter().find(|h| h.collider == Some(c))
    }

    /// `PhysicsBridge.IsIgnored`
    pub fn is_ignored(&self, a: ColliderId, b: ColliderId) -> bool { !self.ignored.is_empty() && (self.ignored.contains(&(a, b)) || self.ignored.contains(&(b, a))) }
    /// `PhysicsBridge.IgnoreCollision` (the Godot body collision exceptions it also sets only affect Godot's own
    /// `MoveAndCollide`/contact filters, never the space queries this port uses)
    pub fn ignore_collision(&mut self, a: ColliderId, b: ColliderId, ignore: bool) {
        if ignore { self.ignored.insert((a, b)); } else { self.ignored.remove(&(a, b)); self.ignored.remove(&(b, a)); }
    }
    /// `PhysicsBridge.IgnoreLayerCollision` (bodies keep the mask they were created with until refreshed)
    pub fn ignore_layer_collision(&mut self, l1: usize, l2: usize, ignore: bool) {
        if ignore { self.collide_matrix[l1] &= !(1u32 << l2); self.collide_matrix[l2] &= !(1u32 << l1); }
        else { self.collide_matrix[l1] |= 1u32 << l2; self.collide_matrix[l2] |= 1u32 << l1; }
    }
    /// `PhysicsBridge.GetIgnoreLayerCollision`
    pub fn get_ignore_layer_collision(&self, l1: usize, l2: usize) -> bool { (self.collide_matrix[l1] >> l2 & 1) == 0 }

    // ------------------------------------------------------------ CharacterController (PhysX CCT style: up / side / down passes)
    /// `PhysicsBridge.MoveController(cc, motion)`. `on_hit` is `SendMessage(cc.gameObject, "OnControllerColliderHit", h)`
    /// for each hit, in order, after the move; a handler may call `move_controller` again (nested moves keep their own lists).
    pub fn move_controller(&mut self, id: ColliderId, motion: Vector3, on_hit: &mut dyn FnMut(&mut PhysicsBridge, &ControllerColliderHit)) -> CollisionFlags {
        let body = self.colliders[id].body;
        let has_shape = matches!(self.controller(id), Some(cc) if cc.shape.is_some());
        let (Some(body), true) = (body, has_shape) else {
            // `if (cc.m_Body is not CharacterBody3D ...) { cc.transform.position += motion; return None; }`
            if let Some(cc) = self.controller_mut(id) { cc.position = cc.position + motion; }
            return CollisionFlags::NONE;
        };
        let start = self.controller(id).unwrap().position;
        self.sync_transform(id);
        // PhysX CCT (Unity 4) only sweeps: other controllers overlapping at the start are excluded for this move
        let layer = self.colliders[id].layer;
        let mask = self.mask_for(layer as i32); // body.CollisionMask
        let mut sweep_exclude: Vec<BodyRid> = vec![body];
        {
            let cc = self.controller(id).unwrap();
            let shape = cc.shape.unwrap();
            let xf = Self::shape_global(cc);
            // s_OverlapQ: CollideWithAreas = false, margin 0, Exclude = [rid]
            let q = ShapeQuery { shape, transform: xf, motion: GVec3::new(0.0, 0.0, 0.0), margin: 0.0, mask, collide_with_areas: false, exclude: &[body] };
            let found = self.world.intersect_shape(&q, 8);
            for (cid, _) in found {
                if let Some(oc) = self.collider_by_id(cid) {
                    if oc != id { if let (Some(_), Some(ob)) = (self.controller(oc), self.colliders[oc].body) { sweep_exclude.push(ob); } }
                }
            }
        }
        let mut hits: Vec<ControllerColliderHit> = Vec::new();
        let flags = self.move_controller_inner_hits(id, mask, &sweep_exclude, motion, start, &mut hits);
        for h in &hits { on_hit(self, h); }
        flags
    }

    /// `PhysicsBridge.MoveControllerInnerHits` (without the handler dispatch, which `move_controller` does)
    fn move_controller_inner_hits(&mut self, id: ColliderId, mask: u32, exclude: &[BodyRid], motion: Vector3, start: Vector3, hits: &mut Vec<ControllerColliderHit>) -> CollisionFlags {
        // Controller::move: moveCharacter; ending on a non-walkable slope makes it restore the position and re-run in "constrained climbing" mode
        let (non_walkable, mut flags) = self.move_character(id, mask, exclude, motion, false, hits);
        if non_walkable {
            self.set_controller_position(id, start);
            hits.clear();
            flags = self.move_character(id, mask, exclude, motion, true, hits).1;
        }
        let dt = self.delta_time;
        let cc = self.controller_mut(id).unwrap();
        cc.collision_flags = flags;
        cc.velocity = if dt > 0.0 { (cc.position - start) / dt } else { Vector3::ZERO };
        flags
    }

    /// `PhysicsBridge.MoveCharacter` (SweepTest::moveCharacter). Returns (DOWN pass ended on a non-walkable slope, flags).
    fn move_character(&mut self, id: ColliderId, mask: u32, exclude: &[BodyRid], motion: Vector3, constrained: bool, hits: &mut Vec<ControllerColliderHit>) -> (bool, CollisionFlags) {
        let mut flags = CollisionFlags::NONE;
        let (step_offset, min_dist, skin, slope_limit, y0) = { let cc = self.controller(id).unwrap(); (cc.step_offset, cc.min_move_distance, cc.skin_width, cc.slope_limit, cc.position.y) };
        let dp = motion.y;
        // the step offset is dropped when moving up or in constrained mode; it is added to the up pass only when there is a side move
        let mut step = if dp > 0.0 || constrained { 0.0 } else { step_offset };
        let side = Vector3::new(motion.x, 0.0, motion.z);
        let mut up = cs_max(dp, 0.0);
        let down = cs_min(dp, 0.0);
        if side.sqr_magnitude() > 0.0 && step > 0.0 { up += step; }
        let min_dist = min_dist;
        let offset = cs_max(0.001, skin);
        let slope_cos = mathf::cos(slope_limit * mathf::DEG2RAD);
        let mut side_iters = 10;
        // pass 0: UP (one iteration; skipped in constrained mode)
        if !constrained && up > 0.0 {
            let (up_swept, up_hits, _) = self.do_sweep(id, mask, exclude, Vector3::new(0.0, up, 0.0), 1, min_dist, offset, false, false, false, hits);
            if up_hits != 0 {
                flags |= CollisionFlags::ABOVE;
                let moved = self.controller(id).unwrap().position.y - y0;
                if up_swept && step > moved { step = moved; } // the step is only what was really climbed
                side_iters = 2;
            }
        }
        // pass 1: SIDE
        if side.sqr_magnitude() > 0.0 {
            let (_, side_hits, _) = self.do_sweep(id, mask, exclude, side, side_iters, min_dist, offset, false, constrained, false, hits);
            if side_hits != 0 { flags |= CollisionFlags::SIDES; }
        }
        // pass 2: DOWN (undoes the step, plus the downward motion); 8 more iterations once its first sweep hits
        let down_move = down - (if side.sqr_magnitude() > 0.0 { step } else { 0.0 });
        let mut on_non_walkable = false;
        if down_move < 0.0 {
            let (_, down_hits, n_down) = self.do_sweep(id, mask, exclude, Vector3::new(0.0, down_move, 0.0), 1, min_dist, offset, true, constrained, false, hits);
            if down_hits != 0 {
                flags |= CollisionFlags::BELOW;
                if !constrained && side.sqr_magnitude() > 0.0 && n_down.y > 0.05 && n_down.y < slope_cos { on_non_walkable = true; }
            }
        }
        (on_non_walkable, flags)
    }

    /// `PhysicsBridge.DoSweep` (SweepTest::doSweepTest). Returns (a sweep was made, collisions, last normal).
    #[allow(clippy::too_many_arguments)]
    fn do_sweep(&mut self, id: ColliderId, mask: u32, exclude: &[BodyRid], disp: Vector3, max_iter: i32, min_dist: f32, offset: f32, extra_on_first_hit: bool, constrained: bool, normalize: bool, hits: &mut Vec<ControllerColliderHit>) -> (bool, i32, Vector3) {
        let mut collisions = 0i32;
        let mut last_normal = Vector3::ZERO;
        if disp.sqr_magnitude() <= 0.0 { return (false, collisions, last_normal); }
        let mut pos = self.controller(id).unwrap().position;
        let mut target = pos + disp;
        let mut swept = false;
        let mut iters = max_iter;
        while iters > 0 {
            let mut dir = target - pos;
            let length = dir.magnitude();
            let iters_at_start = iters;
            iters -= 1;
            if length < min_dist || length <= 0.0 { break; } // stays where it is
            dir = dir / length;
            if Vector3::dot(disp, dir) <= 0.0 { break; } // never slide back against the original displacement
            swept = true;
            let __r = self.sweep_capsule(id, mask, exclude, dir, length + offset);
            if self.sweep_log { use cw_dotnet::fmt::f32_to_string as f; let (h, t, nn) = match &__r { Some((t, n, _, _)) => (true, *t, *n), None => (false, -1.0, Vector3::ZERO) }; println!("[sweep] pos {} {} {} dir {} {} {} len {} hit {} t {} n {} {} {} c {} off {}", f(pos.x), f(pos.y), f(pos.z), f(dir.x), f(dir.y), f(dir.z), f(length + offset), if h {"True"} else {"False"}, f(t), f(nn.x), f(nn.y), f(nn.z), if constrained {"True"} else {"False"}, f(offset)); } // TEMP-CMDLOG
            let Some((t, mut n, other_id, point)) = __r else {
                self.set_controller_position(id, target); // free: the whole displacement
                break;
            };
            if t > offset { pos = pos + dir * (t - offset); self.set_controller_position(id, pos); } // stops contactOffset short; never pushes out
            let oc = self.collider_by_id(other_id);
            hits.push(ControllerColliderHit { controller: id, collider: oc, point, normal: n, move_direction: disp.normalized(), move_length: disp.magnitude() });
            if extra_on_first_hit && collisions == 0 { iters = iters_at_start + 8; }
            collisions += 1;
            last_normal = n;
            if constrained { n.y = 0.0; if n.sqr_magnitude() > 0.0 { n = n.normalized(); } }
            let dn = Vector3::dot(dir, n);
            let mut sl = dir - n * (2.0 * dn); // K = 2.0 (0xb709ac)
            if sl.sqr_magnitude() > 0.0 { sl = sl.normalized(); }
            sl = sl - n * Vector3::dot(sl, n); // the tangent of dir
            if normalize && sl.sqr_magnitude() > 0.0 { sl = sl.normalized(); }
            let remaining = (target - pos).magnitude(); // from the new position to the old target (contains the offset back-off)
            target = pos + sl * remaining;
        }
        (swept, collisions, last_normal)
    }

    /// `PhysicsBridge.SweepCapsule`: the capsule swept along dir for dist (a pure shape cast: it never depenetrates).
    /// Returns (t = distance to the first contact, normal, collider id, point); `None` = no hit.
    fn sweep_capsule(&self, id: ColliderId, mask: u32, exclude: &[BodyRid], dir: Vector3, dist: f32) -> Option<(f32, Vector3, u64, Vector3)> {
        let cc = self.controller(id)?;
        let shape = cc.shape?;
        let xf = Self::shape_global(cc);
        // s_SweepQ: Margin 0
        let q = ShapeQuery { shape, transform: xf, motion: to_godot(dir * dist), margin: 0.0, mask, collide_with_areas: false, exclude };
        let (safe, unsafe_) = self.world.cast_motion(&q)?; // frac.Length < 2 -> no hit
        if safe >= 1.0 { return None; }
        let t = dist * safe;
        let at = Transform3D::new(xf.basis, GVec3::new(xf.origin.x, xf.origin.y, xf.origin.z).add(to_godot(dir * (dist * unsafe_))));
        // s_SweepR: Margin 0.01, Motion zero
        let r = ShapeQuery { shape, transform: at, motion: GVec3::new(0.0, 0.0, 0.0), margin: 0.01, mask, collide_with_areas: false, exclude };
        match self.world.rest_info(&r) {
            Some(info) => Some((t, from_godot(info.normal), info.collider_id, from_godot(info.point))),
            None => Some((t, -dir, 0, Vector3::ZERO)),
        }
    }
}
