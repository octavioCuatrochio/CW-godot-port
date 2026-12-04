//! Safe wrapper over the C API: a Jolt world configured as Godot 4.7.2's `JoltSpace3D`, and its direct space state
//! queries (`PhysicsDirectSpaceState3D`). Transforms are Godot-space (`Transform3D` = basis rows + origin).
use crate::ffi::{self, CwXform};
use cw_math::godot::{GBasis, GQuat, GVec3};
use std::collections::HashMap;

/// Godot `Transform3D`: `basis` rows then `origin`.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Transform3D {
    pub basis: GBasis3,
    pub origin: GVec3,
}

/// Basis as rows (Godot `Basis.rows`).
pub type GBasis3 = GBasis;

impl Transform3D {
    pub const IDENTITY: Self = Self { basis: GBasis { r0: [1.0, 0.0, 0.0], r1: [0.0, 1.0, 0.0], r2: [0.0, 0.0, 1.0] }, origin: GVec3 { x: 0.0, y: 0.0, z: 0.0 } };
    pub fn new(basis: GBasis, origin: GVec3) -> Self {
        Self { basis, origin }
    }
    /// `new Transform3D(new Basis(q), origin)` (Godot `Basis(Quaternion)`).
    pub fn from_quat(q: GQuat, origin: GVec3) -> Self {
        Self { basis: GBasis::from_quat(q), origin }
    }
    pub(crate) fn to_c(&self) -> CwXform {
        let b = &self.basis;
        CwXform { basis: [b.r0[0], b.r0[1], b.r0[2], b.r1[0], b.r1[1], b.r1[2], b.r2[0], b.r2[1], b.r2[2]], origin: [self.origin.x, self.origin.y, self.origin.z] }
    }
    pub(crate) fn from_c(c: &CwXform) -> Self {
        let b = &c.basis;
        Self { basis: GBasis { r0: [b[0], b[1], b[2]], r1: [b[3], b[4], b[5]], r2: [b[6], b[7], b[8]] }, origin: GVec3::new(c.origin[0], c.origin[1], c.origin[2]) }
    }
}

/// A `RigidBody3D` in `BODY_MODE_RIGID` as `PhysicsBridge.ApplyRigidbody` + `ApplyPhysicMaterial` set it up (Godot space).
#[derive(Clone, Copy, Debug)]
pub struct RigidInput {
    pub mass: f32,
    /// `LinearDamp` / `AngularDamp` (added to the default area's 0.1)
    pub linear_damp: f32,
    pub angular_damp: f32,
    pub gravity_scale: f32,
    pub ccd: bool,
    pub can_sleep: bool,
    /// the `PhysicsMaterialOverride` (no material: Godot's 1 / 0)
    pub friction: f32,
    pub bounce: f32,
    pub linear_velocity: GVec3,
    /// `CenterOfMassMode.Custom` + `CenterOfMass`
    pub center_of_mass: Option<GVec3>,
    /// `AxisLockLinearX/Y/Z`, `AxisLockAngularX/Y/Z` as bits 0..5 (`ApplyRigidbody` from `Rigidbody.constraints`)
    pub locked_axes: u8,
}

/// `Basis * Basis` (core/math/basis.h `operator*`: `p_matrix.tdotx(rows[i])` ...).
pub fn basis_mul(a: &GBasis, m: &GBasis) -> GBasis {
    fn tdotx(m: &GBasis, v: [f32; 3]) -> f32 { m.r0[0] * v[0] + m.r1[0] * v[1] + m.r2[0] * v[2] }
    fn tdoty(m: &GBasis, v: [f32; 3]) -> f32 { m.r0[1] * v[0] + m.r1[1] * v[1] + m.r2[1] * v[2] }
    fn tdotz(m: &GBasis, v: [f32; 3]) -> f32 { m.r0[2] * v[0] + m.r1[2] * v[1] + m.r2[2] * v[2] }
    let row = |r: [f32; 3]| [tdotx(m, r), tdoty(m, r), tdotz(m, r)];
    GBasis { r0: row(a.r0), r1: row(a.r1), r2: row(a.r2) }
}

/// `Basis.xform(v)` (rows dot v).
pub fn basis_xform(b: &GBasis, v: GVec3) -> GVec3 {
    GVec3::new(b.r0[0] * v.x + b.r0[1] * v.y + b.r0[2] * v.z, b.r1[0] * v.x + b.r1[1] * v.y + b.r1[2] * v.z, b.r2[0] * v.x + b.r2[1] * v.y + b.r2[2] * v.z)
}

/// `Transform3D * Transform3D` (core/math/transform_3d.h).
pub fn xform_mul(a: &Transform3D, b: &Transform3D) -> Transform3D {
    // Transform3D::operator*: origin = xform(p_transform.origin), basis = basis * p_transform.basis
    let o = GVec3::new(
        a.basis.r0[0] * b.origin.x + a.basis.r0[1] * b.origin.y + a.basis.r0[2] * b.origin.z + a.origin.x,
        a.basis.r1[0] * b.origin.x + a.basis.r1[1] * b.origin.y + a.basis.r1[2] * b.origin.z + a.origin.y,
        a.basis.r2[0] * b.origin.x + a.basis.r2[1] * b.origin.y + a.basis.r2[2] * b.origin.z + a.origin.z,
    );
    Transform3D { basis: basis_mul(&a.basis, &b.basis), origin: o }
}

/// Godot `Basis::from_euler(euler, YXZ)` (`Node3D.Rotation = ...` stores a basis built this way).
pub fn basis_from_euler_yxz(e: GVec3) -> GBasis {
    let (c, s) = (e.x.cos(), e.x.sin());
    let xmat = GBasis { r0: [1.0, 0.0, 0.0], r1: [0.0, c, -s], r2: [0.0, s, c] };
    let (c, s) = (e.y.cos(), e.y.sin());
    let ymat = GBasis { r0: [c, 0.0, s], r1: [0.0, 1.0, 0.0], r2: [-s, 0.0, c] };
    let (c, s) = (e.z.cos(), e.z.sin());
    let zmat = GBasis { r0: [c, -s, 0.0], r1: [s, c, 0.0], r2: [0.0, 0.0, 1.0] };
    basis_mul(&basis_mul(&ymat, &xmat), &zmat)
}

/// Opaque shape handle (per world).
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct ShapeId(pub u64);
/// Body handle: Godot's RID of the physics body.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct BodyRid(pub u64);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum BodyKind {
    Static,
    /// `CharacterBody3D` (BODY_MODE_KINEMATIC)
    Kinematic,
    /// `Area3D`
    Area,
}

/// Input of a static collider, in Godot space (filled from the converted level data by the caller).
#[derive(Clone, Debug)]
pub enum ShapeInput {
    /// `BoxShape3D.Size`
    Box { size: [f32; 3] },
    Sphere { radius: f32 },
    Capsule { radius: f32, height: f32 },
    /// `ConcavePolygonShape3D` faces (3 vertices per triangle, Godot winding) and `BackfaceCollision`
    ConcavePolygon { faces: Vec<[f32; 3]>, back_face_collision: bool },
    /// `ConvexPolygonShape3D.Points`
    ConvexPolygon { points: Vec<[f32; 3]> },
    /// `HeightMapShape3D` (`MapWidth`, `MapDepth`, `MapData`)
    HeightMap { width: i32, depth: i32, heights: Vec<f32> },
}

/// One static map collider (`StaticBody3D` or, with `is_trigger`, `Area3D`) in Godot space.
#[derive(Clone, Debug)]
pub struct StaticColliderInput {
    pub shape: ShapeInput,
    /// the body's `GlobalTransform` (`SyncTransform`: `Transform3D(Basis(rotation.Normalized()), position)`)
    pub transform: Transform3D,
    /// the CollisionShape3D's transform under the body (`Position`, `Rotation`)
    pub shape_transform: Transform3D,
    /// Unity layer of the GameObject (0..31)
    pub layer: u32,
    pub is_trigger: bool,
    /// opaque id returned in hits
    pub collider_id: u64,
    /// `PhysicsBridge.ApplyPhysicMaterial`: the shared material's (`dynamicFriction`, `bounciness`) on a StaticBody3D
    /// (`PhysicsMaterialOverride`); `None` = Godot's default (friction 1, bounce 0). Areas take none.
    pub material: Option<(f32, f32)>,
}

#[derive(Clone, Copy, Debug)]
pub struct RayResult {
    pub position: GVec3,
    pub normal: GVec3,
    pub collider_id: u64,
    pub rid: BodyRid,
}

#[derive(Clone, Copy, Debug)]
pub struct RestInfo {
    pub point: GVec3,
    pub normal: GVec3,
    pub collider_id: u64,
    pub rid: BodyRid,
}

/// Parameters of `PhysicsShapeQueryParameters3D` that the game sets (others at their defaults: no areas unless asked).
#[derive(Clone, Copy, Debug)]
pub struct ShapeQuery<'a> {
    pub shape: ShapeId,
    pub transform: Transform3D,
    pub motion: GVec3,
    pub margin: f32,
    pub mask: u32,
    pub collide_with_areas: bool,
    pub exclude: &'a [BodyRid],
}

pub struct PhysicsWorld {
    raw: *mut ffi::CwWorld,
    capsules: HashMap<(u32, u32), ShapeId>,
    spheres: HashMap<u32, ShapeId>,
}

// The world is only touched through &mut self / &self from one thread at a time (Jolt's narrow-phase queries are read-only).
unsafe impl Send for PhysicsWorld {}

impl Drop for PhysicsWorld {
    fn drop(&mut self) {
        unsafe { ffi::cw_world_free(self.raw) }
    }
}

impl Default for PhysicsWorld {
    fn default() -> Self {
        Self::new()
    }
}

impl PhysicsWorld {
    /// A new space (`JoltSpace3D`) with Godot's default project settings.
    pub fn new() -> Self {
        Self { raw: unsafe { ffi::cw_world_new() }, capsules: HashMap::new(), spheres: HashMap::new() }
    }

    fn nz(h: u64) -> Option<ShapeId> {
        if h == 0 { None } else { Some(ShapeId(h)) }
    }
    pub fn make_box(&mut self, size: [f32; 3]) -> Option<ShapeId> {
        // BoxShape3D: shape data = size / 2
        let he = [size[0] / 2.0, size[1] / 2.0, size[2] / 2.0];
        Self::nz(unsafe { ffi::cw_shape_box(self.raw, he.as_ptr()) })
    }
    pub fn make_capsule(&mut self, radius: f32, height: f32) -> Option<ShapeId> {
        Self::nz(unsafe { ffi::cw_shape_capsule(self.raw, radius, height) })
    }
    pub fn make_sphere(&mut self, radius: f32) -> Option<ShapeId> {
        Self::nz(unsafe { ffi::cw_shape_sphere(self.raw, radius) })
    }
    pub fn make_concave(&mut self, faces: &[[f32; 3]], back_face_collision: bool) -> Option<ShapeId> {
        Self::nz(unsafe { ffi::cw_shape_concave(self.raw, faces.as_ptr() as *const f32, faces.len() as u32, back_face_collision as i32) })
    }
    pub fn make_convex(&mut self, points: &[[f32; 3]]) -> Option<ShapeId> {
        Self::nz(unsafe { ffi::cw_shape_convex(self.raw, points.as_ptr() as *const f32, points.len() as u32) })
    }
    pub fn make_heightmap(&mut self, width: i32, depth: i32, heights: &[f32]) -> Option<ShapeId> {
        if heights.len() != (width.max(0) as usize) * (depth.max(0) as usize) {
            return None;
        }
        Self::nz(unsafe { ffi::cw_shape_heightmap(self.raw, width, depth, heights.as_ptr()) })
    }
    /// cached capsule for queries (Godot makes a new `CapsuleShape3D` per query; the built shape is the same)
    pub fn query_capsule(&mut self, radius: f32, height: f32) -> Option<ShapeId> {
        let k = (radius.to_bits(), height.to_bits());
        if let Some(s) = self.capsules.get(&k) {
            return Some(*s);
        }
        let s = self.make_capsule(radius, height)?;
        self.capsules.insert(k, s);
        Some(s)
    }
    pub fn query_sphere(&mut self, radius: f32) -> Option<ShapeId> {
        let k = radius.to_bits();
        if let Some(s) = self.spheres.get(&k) {
            return Some(*s);
        }
        let s = self.make_sphere(radius)?;
        self.spheres.insert(k, s);
        Some(s)
    }

    pub fn make_shape(&mut self, s: &ShapeInput) -> Option<ShapeId> {
        match s {
            ShapeInput::Box { size } => self.make_box(*size),
            ShapeInput::Sphere { radius } => self.make_sphere(*radius),
            ShapeInput::Capsule { radius, height } => self.make_capsule(*radius, *height),
            ShapeInput::ConcavePolygon { faces, back_face_collision } => self.make_concave(faces, *back_face_collision),
            ShapeInput::ConvexPolygon { points } => self.make_convex(points),
            ShapeInput::HeightMap { width, depth, heights } => self.make_heightmap(*width, *depth, heights),
        }
    }

    /// `body_add_shape` + `body_set_collision_layer/mask`. `layer` and `mask` are Godot collision layer/mask bits.
    pub fn add_body(&mut self, shape: ShapeId, shape_xf: &Transform3D, body_xf: &Transform3D, kind: BodyKind, layer: u32, mask: u32, collider_id: u64) -> Option<BodyRid> {
        let k = match kind {
            BodyKind::Static => ffi::CW_BODY_STATIC,
            BodyKind::Kinematic => ffi::CW_BODY_KINEMATIC,
            BodyKind::Area => ffi::CW_BODY_AREA,
        };
        let (s, b) = (shape_xf.to_c(), body_xf.to_c());
        let r = unsafe { ffi::cw_body_add(self.raw, shape.0, &s, &b, k, layer, mask, collider_id) };
        if r == 0 { None } else { Some(BodyRid(r)) }
    }
    /// A static map collider (PhysicsBridge.Refresh for non-controllers); the mask is given by the caller (`MaskFor(layer)`).
    pub fn add_static(&mut self, c: &StaticColliderInput, mask: u32) -> Option<BodyRid> {
        let shape = self.make_shape(&c.shape)?;
        let kind = if c.is_trigger { BodyKind::Area } else { BodyKind::Static };
        let b = self.add_body(shape, &c.shape_transform, &c.transform, kind, 1u32 << c.layer, mask, c.collider_id)?;
        if let (Some((f, bounce)), false) = (c.material, c.is_trigger) { self.set_material(b, f, bounce); }
        Some(b)
    }
    /// A rigid body (one shape at `shape_xf`), awake, added to the space at the next step / query.
    pub fn add_rigid(&mut self, shape: ShapeId, shape_xf: &Transform3D, body_xf: &Transform3D, layer: u32, mask: u32, collider_id: u64, r: &RigidInput) -> Option<BodyRid> {
        let (s, b) = (shape_xf.to_c(), body_xf.to_c());
        let c = ffi::CwRigid {
            mass: r.mass, linear_damp: r.linear_damp, angular_damp: r.angular_damp, gravity_scale: r.gravity_scale, ccd: r.ccd as i32,
            can_sleep: r.can_sleep as i32, friction: r.friction, bounce: r.bounce, linear_velocity: [r.linear_velocity.x, r.linear_velocity.y, r.linear_velocity.z],
            custom_center_of_mass: r.center_of_mass.is_some() as i32,
            center_of_mass: r.center_of_mass.map(|v| [v.x, v.y, v.z]).unwrap_or([0.0; 3]),
            locked_axes: r.locked_axes as i32,
        };
        let h = unsafe { ffi::cw_body_add_rigid(self.raw, shape.0, &s, &b, layer, mask, collider_id, &c) };
        if h == 0 { None } else { Some(BodyRid(h)) }
    }
    /// the body's `GlobalTransform` (unscaled)
    pub fn transform(&self, body: BodyRid) -> Option<Transform3D> {
        let mut c = CwXform { basis: [0.0; 9], origin: [0.0; 3] };
        if unsafe { ffi::cw_body_get_transform(self.raw, body.0, &mut c) } == 0 { return None; }
        Some(Transform3D::from_c(&c))
    }
    /// `LinearVelocity = v` (a rigid body wakes up)
    pub fn set_linear_velocity(&mut self, body: BodyRid, v: GVec3) {
        let a = [v.x, v.y, v.z];
        unsafe { ffi::cw_body_set_linear_velocity(self.raw, body.0, a.as_ptr()) }
    }
    pub fn linear_velocity(&self, body: BodyRid) -> GVec3 {
        let mut a = [0.0f32; 3];
        unsafe { ffi::cw_body_get_linear_velocity(self.raw, body.0, a.as_mut_ptr()) };
        GVec3::new(a[0], a[1], a[2])
    }
    /// `PhysicsMaterialOverride = new PhysicsMaterial { Friction, Bounce }`
    pub fn set_material(&mut self, body: BodyRid, friction: f32, bounce: f32) {
        unsafe { ffi::cw_body_set_material(self.raw, body.0, friction, bounce) }
    }
    /// `body.GlobalTransform = xf`
    pub fn set_transform(&mut self, body: BodyRid, xf: &Transform3D) {
        let c = xf.to_c();
        unsafe { ffi::cw_body_set_transform(self.raw, body.0, &c) }
    }
    pub fn remove_body(&mut self, body: BodyRid) {
        unsafe { ffi::cw_body_remove(self.raw, body.0) }
    }
    /// one physics step (`JoltSpace3D::step`): kinematic bodies move to the transform last set, then Jolt updates.
    pub fn step(&mut self, dt: f32) {
        unsafe { ffi::cw_world_step(self.raw, dt) }
    }
    /// build the broad-phase trees now (Godot does it as bodies are added and on `PhysicsSystem::Update`)
    pub fn optimize(&mut self) {
        unsafe { ffi::cw_world_optimize(self.raw) }
    }

    /// `PhysicsDirectSpaceState3D.IntersectRay` (`collide_with_bodies` = true).
    pub fn intersect_ray(&self, from: GVec3, to: GVec3, mask: u32, collide_with_areas: bool, hit_back_faces: bool, exclude: &[BodyRid]) -> Option<RayResult> {
        let f = [from.x, from.y, from.z];
        let t = [to.x, to.y, to.z];
        let ex: Vec<u64> = exclude.iter().map(|b| b.0).collect();
        let mut out = ffi::CwRayHit::default();
        let r = unsafe { ffi::cw_ray(self.raw, f.as_ptr(), t.as_ptr(), mask, 1, collide_with_areas as i32, hit_back_faces as i32, 0, ex.as_ptr(), ex.len() as u32, &mut out) };
        if r == 0 {
            return None;
        }
        Some(RayResult { position: GVec3::new(out.position[0], out.position[1], out.position[2]), normal: GVec3::new(out.normal[0], out.normal[1], out.normal[2]), collider_id: out.collider_id, rid: BodyRid(out.rid) })
    }

    /// `PhysicsDirectSpaceState3D.IntersectShape(params, max_results)`: the colliders' ids in Jolt's result order.
    pub fn intersect_shape(&self, q: &ShapeQuery, max_results: usize) -> Vec<(u64, BodyRid)> {
        let ex: Vec<u64> = q.exclude.iter().map(|b| b.0).collect();
        let xf = q.transform.to_c();
        let mut out = vec![ffi::CwShapeHit::default(); max_results];
        let n = unsafe { ffi::cw_intersect_shape(self.raw, q.shape.0, &xf, q.margin, q.mask, 1, q.collide_with_areas as i32, ex.as_ptr(), ex.len() as u32, out.as_mut_ptr(), max_results as i32) };
        out.iter().take(n.max(0) as usize).map(|h| (h.collider_id, BodyRid(h.rid))).collect()
    }

    /// `PhysicsDirectSpaceState3D.CastMotion`: `Some((safe, unsafe))`, or `None` for Godot's empty array.
    pub fn cast_motion(&self, q: &ShapeQuery) -> Option<(f32, f32)> {
        let ex: Vec<u64> = q.exclude.iter().map(|b| b.0).collect();
        let xf = q.transform.to_c();
        let m = [q.motion.x, q.motion.y, q.motion.z];
        let (mut s, mut u) = (1.0f32, 1.0f32);
        let r = unsafe { ffi::cw_cast_motion(self.raw, q.shape.0, &xf, m.as_ptr(), q.margin, q.mask, 1, q.collide_with_areas as i32, ex.as_ptr(), ex.len() as u32, &mut s, &mut u) };
        if r == 0 { None } else { Some((s, u)) }
    }

    /// `PhysicsDirectSpaceState3D.GetRestInfo`
    pub fn rest_info(&self, q: &ShapeQuery) -> Option<RestInfo> {
        let ex: Vec<u64> = q.exclude.iter().map(|b| b.0).collect();
        let xf = q.transform.to_c();
        let mut out = ffi::CwRestInfo::default();
        let r = unsafe { ffi::cw_rest_info(self.raw, q.shape.0, &xf, q.margin, q.mask, 1, q.collide_with_areas as i32, ex.as_ptr(), ex.len() as u32, &mut out) };
        if r == 0 {
            return None;
        }
        Some(RestInfo { point: GVec3::new(out.point[0], out.point[1], out.point[2]), normal: GVec3::new(out.normal[0], out.normal[1], out.normal[2]), collider_id: out.collider_id, rid: BodyRid(out.rid) })
    }

    /// `PhysicsDirectSpaceState3D.CollideShape`: pairs of contact points (on shape, on collider)
    pub fn collide_shape(&self, q: &ShapeQuery, max_results: usize) -> Vec<(GVec3, GVec3)> {
        let ex: Vec<u64> = q.exclude.iter().map(|b| b.0).collect();
        let xf = q.transform.to_c();
        let mut pts = vec![0.0f32; max_results * 2 * 3];
        let mut n: i32 = 0;
        let r = unsafe { ffi::cw_collide_shape(self.raw, q.shape.0, &xf, q.margin, q.mask, 1, q.collide_with_areas as i32, ex.as_ptr(), ex.len() as u32, pts.as_mut_ptr(), max_results as i32, &mut n) };
        if r == 0 {
            return Vec::new();
        }
        (0..n.max(0) as usize).map(|i| (GVec3::new(pts[i * 6], pts[i * 6 + 1], pts[i * 6 + 2]), GVec3::new(pts[i * 6 + 3], pts[i * 6 + 4], pts[i * 6 + 5]))).collect()
    }
}
