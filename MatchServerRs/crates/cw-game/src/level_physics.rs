//! The level's colliders in the physics world: `PhysicsBridge.Refresh` + `BuildShape` + `SyncTransform`
//! (`CW_Godot/src/Port/Physics/PhysicsBridge.cs`) run once over every scene collider the loader created.
//!
//! - CharacterControllers are skipped (players add theirs through `PhysicsBridge::add_controller`).
//! - A collider whose `enabled && activeInHierarchy` is false has `m_Shape.Disabled = true`, so it is in no query. It is
//!   not added. Nothing on the server enables a level collider later (the C# server never toggles map colliders).
//! - A collider under a Rigidbody gets a RigidBody3D in the C#. Map rigidbodies are kinematic or asleep on the server
//!   (no client pushes them), so they are added at their scene pose as static bodies.
//! - Triggers (`isTrigger`) become Area3D: they are kept in `triggers` by name (the move controller's
//!   `OverlapSphere` on the "triggers" layer reads `wind`, `fire`, `placement_N`, ...).
use cw_data::scene::{ColliderKind, Component, World as SceneWorld};
use cw_data::shapes::{build_shape, local_faces, ShapeDesc};
use cw_math::godot::GVec3;
use cw_math::{Quaternion, Vector3};
use cw_physics::{basis_from_euler_yxz, ColliderId, PhysicsBridge, ShapeInput, StaticColliderInput, Transform3D};
use std::collections::HashMap;

/// What a physics collider id stands for in the scene
#[derive(Clone, Debug)]
pub struct LevelCollider { pub go: usize, pub name: String, pub layer: i32, pub is_trigger: bool,
    /// `transform.forward` (`rotation * Vector3.forward`, the world rotation as the port's `Transform.rotation` returns it)
    pub forward: Vector3,
    /// `RaycastHit.transform.tag`: the transform is the attached Rigidbody's (`GetComponentInParent<Rigidbody>()`) when there is
    /// one, else the collider's (Physics.cs:26-27)
    pub tag: String,
    /// `collider.material.name` (Physics.cs:74-78): the shared material's name + " (Instance)", or "Default (Instance)"
    pub material_name: String }

pub struct LevelPhysics {
    pub bridge: PhysicsBridge,
    pub colliders: HashMap<ColliderId, LevelCollider>,
    /// `LayerMask.NameToLayer("triggers")`
    pub triggers_layer: i32,
    /// `PhysicsUtility.level_layers`
    pub level_layers: i32,
    /// `PhysicsUtility.physics_layers` (`physics | physics_move | terrain`)
    pub physics_layers: i32,
    /// `Collider.bounds` of each trigger collider in the physics world, by game object (the first one of an object)
    pub trigger_bounds: HashMap<usize, (Vector3, Vector3)>,
    /// the `StaticBody3D`s `BotNav.Bake` parses (`StaticColliders`, `RootNodeChildren`): every non-trigger collider not under a
    /// Rigidbody (those are `Area3D` / `RigidBody3D` in the C#), one body per collider, in scene order. A convex mesh's
    /// triangles stand in for Godot's convex hull of its points (cw-nav does not port `ConvexHullComputer`).
    pub nav_colliders: Vec<cw_nav::StaticCollider>,
}

fn nav_transform(t: &Transform3D) -> cw_nav::Transform3D {
    let r = |a: [f32; 3]| cw_nav::v3(a[0], a[1], a[2]);
    cw_nav::Transform3D { basis: cw_nav::Basis { rows: [r(t.basis.r0), r(t.basis.r1), r(t.basis.r2)] }, origin: cw_nav::v3(t.origin.x, t.origin.y, t.origin.z) }
}

fn nav_shape(s: &ShapeInput) -> cw_nav::Shape {
    let pts = |v: &[[f32; 3]]| v.iter().map(|p| cw_nav::v3(p[0], p[1], p[2])).collect::<Vec<_>>();
    match s {
        ShapeInput::Box { size } => cw_nav::Shape::Box { size: cw_nav::v3(size[0], size[1], size[2]) },
        ShapeInput::Sphere { radius } => cw_nav::Shape::Sphere { radius: *radius },
        ShapeInput::Capsule { radius, height } => cw_nav::Shape::Capsule { radius: *radius, height: *height },
        ShapeInput::ConcavePolygon { faces, .. } => cw_nav::Shape::ConcaveFaces(pts(faces)),
        ShapeInput::ConvexPolygon { points } => cw_nav::Shape::ConvexHullFaces(pts(points)),
        ShapeInput::HeightMap { width, depth, heights } => cw_nav::Shape::HeightMap { width: *width, depth: *depth, data: heights.clone() },
    }
}

/// `PhysicsBridge.LocalAabb(shape)`: (position, size); the debug-mesh AABB of a polygon shape is its points' box
fn local_aabb(s: &ShapeInput) -> ([f32; 3], [f32; 3]) {
    let pts = |v: &[[f32; 3]]| {
        if v.is_empty() { return ([0.0; 3], [0.0; 3]); }
        let (mut mn, mut mx) = (v[0], v[0]);
        for p in v { for i in 0..3 { mn[i] = mn[i].min(p[i]); mx[i] = mx[i].max(p[i]); } }
        (mn, [mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]])
    };
    match s {
        ShapeInput::Box { size } => ([-size[0] * 0.5, -size[1] * 0.5, -size[2] * 0.5], *size),
        ShapeInput::Sphere { radius: r } => ([-r, -r, -r], [r * 2.0, r * 2.0, r * 2.0]),
        ShapeInput::Capsule { radius: r, height: h } => ([-r, -h * 0.5, -r], [r * 2.0, *h, r * 2.0]),
        ShapeInput::ConcavePolygon { faces, .. } => pts(faces),
        ShapeInput::ConvexPolygon { points } => pts(points),
        ShapeInput::HeightMap { .. } => ([0.0; 3], [0.0; 3]),
    }
}

/// `Transform3D * Aabb` (Godot `Transform3D::xform(AABB)`), as (min, max)
fn xform_aabb(t: &Transform3D, pos: [f32; 3], size: [f32; 3]) -> (Vector3, Vector3) {
    let min = pos;
    let max = [pos[0] + size[0], pos[1] + size[1], pos[2] + size[2]];
    let rows = [t.basis.r0, t.basis.r1, t.basis.r2];
    let o = [t.origin.x, t.origin.y, t.origin.z];
    let (mut tmin, mut tmax) = (o, o);
    for i in 0..3 {
        for j in 0..3 {
            let e = rows[i][j] * min[j];
            let f = rows[i][j] * max[j];
            if e < f { tmin[i] += e; tmax[i] += f; } else { tmin[i] += f; tmax[i] += e; }
        }
    }
    (Vector3::new(tmin[0], tmin[1], tmin[2]), Vector3::new(tmax[0], tmax[1], tmax[2]))
}

fn arr(v: GVec3) -> [f32; 3] { [v.x, v.y, v.z] }

/// `PhysicsBridge.BuildShape` of one collider: the Godot shape and the `CollisionShape3D`'s transform under its body
/// (`m_Shape.Position`, plus the rotation of an x / z capsule). None: no shape (`BuildShape` assigns none) or a controller.
pub fn collider_shape(world: &SceneWorld, go: usize, kind: &ColliderKind, back_faces: bool) -> Option<(ShapeInput, Transform3D)> {
    let shape = build_shape(world, go, kind)?;
    let offset = GVec3::new(shape.offset.x, shape.offset.y, shape.offset.z);
    let mut shape_transform = Transform3D::new(Transform3D::IDENTITY.basis, offset);
    let input = match shape.desc {
        ShapeDesc::Box { size } => ShapeInput::Box { size: [size.x, size.y, size.z] },
        ShapeDesc::Sphere { radius } => ShapeInput::Sphere { radius },
        ShapeDesc::Capsule { radius, height, rotation } => {
            shape_transform.basis = basis_from_euler_yxz(GVec3::new(rotation.x, rotation.y, rotation.z));
            ShapeInput::Capsule { radius, height }
        }
        ShapeDesc::Mesh { convex, .. } => {
            let faces: Vec<[f32; 3]> = local_faces(world, go, kind).into_iter().map(arr).collect();
            if convex { ShapeInput::ConvexPolygon { points: faces } } else { ShapeInput::ConcavePolygon { faces, back_face_collision: back_faces } }
        }
        ShapeDesc::Terrain { .. } => {
            let faces: Vec<[f32; 3]> = local_faces(world, go, kind).into_iter().map(arr).collect();
            ShapeInput::ConcavePolygon { faces, back_face_collision: true }
        }
        ShapeDesc::CharacterController { .. } => return None,
    };
    Some((input, shape_transform))
}

impl LevelPhysics {
    pub fn build(world: &SceneWorld) -> Self {
        let mut bridge = PhysicsBridge::new(world.settings.collide_matrix);
        let mut colliders = HashMap::new();
        let mut trigger_bounds = HashMap::new();
        let mut nav_colliders = Vec::new();
        // `CW_NOBACKFACE=1` is the C#'s experiment switch for mesh colliders
        let back_faces = std::env::var("CW_NOBACKFACE").ok().as_deref() != Some("1");
        for (go, g) in world.gos.iter().enumerate() {
            for comp in &g.comps {
                let Component::Collider(c) = comp else { continue };
                if matches!(c.kind, ColliderKind::CharacterController { .. }) { continue; }
                if !(c.enabled && world.active_in_hierarchy(go)) { continue; }
                let terrain = matches!(c.kind, ColliderKind::Terrain { .. });
                let Some((input, shape_transform)) = collider_shape(world, go, &c.kind, back_faces) else { continue };
                let body = world.body_transform(go, terrain);
                let input = StaticColliderInput {
                    shape: input,
                    transform: Transform3D::new(body.basis, body.origin),
                    shape_transform,
                    layer: g.layer.clamp(0, 31) as u32,
                    is_trigger: c.is_trigger,
                    collider_id: 0,
                    // ApplyPhysicMaterial: `new PhysicsMaterial { Friction = dynamicFriction, Bounce = bounciness }`
                    material: c.material.as_ref().map(|m| (m.dynamic_friction, m.bounciness)),
                };
                let under_rigidbody = { let mut cur = Some(go); let mut f = false; while let Some(i) = cur { if world.gos[i].comps.iter().any(|c| matches!(c, Component::Rigidbody(_))) { f = true; break; } cur = world.gos[i].parent; } f };
                if !c.is_trigger && !under_rigidbody {
                    nav_colliders.push(cw_nav::StaticCollider {
                        global_transform: nav_transform(&input.transform),
                        collision_layer: 1u32.wrapping_shl(input.layer),
                        shapes: vec![cw_nav::ColliderShape { owner_transform: nav_transform(&input.shape_transform), disabled: false, shape: nav_shape(&input.shape) }],
                    });
                }
                let global = cw_physics::xform_mul(&input.transform, &input.shape_transform);
                let (lp, ls) = local_aabb(&input.shape);
                let bounds = xform_aabb(&global, lp, ls);
                if let Some(id) = bridge.add_static_collider(&input) {
                    if c.is_trigger { trigger_bounds.entry(go).or_insert(bounds); }
                    let q = g.world_rot;
                    let forward = Quaternion::new(q.x, q.y, q.z, q.w) * Vector3::FORWARD;
                    let mut tgo = go;
                    let mut cur = Some(go);
                    while let Some(i) = cur {
                        if world.gos[i].comps.iter().any(|c| matches!(c, Component::Rigidbody(_))) { tgo = i; break; }
                        cur = world.gos[i].parent;
                    }
                    let material_name = match &c.material { Some(m) => format!("{} (Instance)", m.name), None => "Default (Instance)".to_string() };
                    colliders.insert(id, LevelCollider { go, name: g.name.clone(), layer: g.layer, is_trigger: c.is_trigger, forward, tag: world.gos[tgo].tag.clone(), material_name });
                }
            }
        }
        bridge.world.optimize();
        // PhysicsUtility.level_layers (PhysicsUtility.cs:8): `1 << NameToLayer(..)` (a missing name is -1: C# masks the shift to 31)
        let s = &world.settings;
        let level_layers = ["physics", "indoor", "indoor_culling", "outdoor", "outdoor_culling", "terrain"].iter()
            .fold(0i32, |m, n| m | 1i32.wrapping_shl(s.name_to_layer(n) as u32));
        let physics_layers = ["physics", "physics_move", "terrain"].iter()
            .fold(0i32, |m, n| m | 1i32.wrapping_shl(s.name_to_layer(n) as u32));
        Self { bridge, colliders, triggers_layer: world.settings.name_to_layer("triggers"), level_layers, physics_layers, trigger_bounds, nav_colliders }
    }

    /// `collider.name` of a physics hit (players' colliders are not level colliders)
    pub fn name_of(&self, id: ColliderId) -> Option<&str> { self.colliders.get(&id).map(|c| c.name.as_str()) }
}
