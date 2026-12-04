//! Collider shapes as `PhysicsBridge` builds them. Ported from `CW_Godot/src/Port/Physics/PhysicsBridge.cs`
//! `BuildShape` (shape sizes, mesh faces, terrain heightfield faces, the shape offset) and `SyncTransform` (the body pose),
//! plus the triangle hash used by `world.json`.
use crate::scene::{ColliderKind, World};
use crate::xform::Xf;
use cw_math::godot::GVec3;
use cw_math::Vector3;

fn gv(v: Vector3) -> GVec3 { GVec3::new(v.x, v.y, v.z) }
/// `Math.Max(float, float)`.
fn dmax(a: f32, b: f32) -> f32 { if a > b { a } else if a.is_nan() { a } else { b } }

/// The Godot shape `BuildShape` assigns (sizes already multiplied by the abs lossy scale), without the triangle data.
#[derive(Clone, Debug)]
pub enum ShapeDesc {
    /// `BoxShape3D.Size`.
    Box { size: Vector3 },
    /// `SphereShape3D.Radius`.
    Sphere { radius: f32 },
    /// `CapsuleShape3D` Radius/Height and the shape node rotation (Euler, radians) for direction x / z.
    Capsule { radius: f32, height: f32, rotation: Vector3 },
    /// `CapsuleShape3D` of a CharacterController.
    CharacterController { radius: f32, height: f32 },
    /// ConcavePolygonShape3D / ConvexPolygonShape3D faces (`face_count` vertices, 3 per triangle).
    Mesh { convex: bool, tri_count: usize },
    /// ConcavePolygonShape3D (BackfaceCollision = true) from the heightfield.
    Terrain { tri_count: usize },
}

/// A collider's shape + its offset in the body (`c.m_Shape.Position`).
#[derive(Clone, Debug)]
pub struct Shape { pub desc: ShapeDesc, /// `Transform.ToGodot(Vector3.Scale(center, s))` with `s` the signed lossy scale.
    pub offset: Vector3 }

/// `PhysicsBridge.BuildShape` (without the face arrays). None: `MeshCollider` with `sharedMesh == null` or `TerrainCollider`
/// with `terrainData == null` (no shape is assigned, the offset stays unset).
pub fn build_shape(world: &World, go: usize, kind: &ColliderKind) -> Option<Shape> {
    let s = world.lossy_scale(go);
    let a = Vector3::new(s.x.abs(), s.y.abs(), s.z.abs());
    let center;
    let desc = match kind {
        ColliderKind::Box { center: c, size } => { center = *c; ShapeDesc::Box { size: Vector3::new(size.x * a.x, size.y * a.y, size.z * a.z) } }
        ColliderKind::Sphere { center: c, radius } => { center = *c; ShapeDesc::Sphere { radius: radius * dmax(a.x, dmax(a.y, a.z)) } }
        ColliderKind::Capsule { center: c, radius, height, direction } => {
            // Unity capsule: height includes the hemispheres; radius scales with the max of the two non-axis scales
            let hs = if *direction == 0 { a.x } else if *direction == 2 { a.z } else { a.y };
            let rs = if *direction == 0 { dmax(a.y, a.z) } else if *direction == 2 { dmax(a.x, a.y) } else { dmax(a.x, a.z) };
            let r = radius * rs;
            let h = dmax(height * hs, 2.0 * r);
            let half_pi = std::f32::consts::PI / 2.0;
            let rotation = if *direction == 0 { Vector3::new(0.0, 0.0, half_pi) } else if *direction == 2 { Vector3::new(half_pi, 0.0, 0.0) } else { Vector3::ZERO };
            center = *c;
            ShapeDesc::Capsule { radius: r, height: h, rotation }
        }
        ColliderKind::CharacterController { center: c, radius, height, .. } => {
            let r = radius * dmax(a.x, a.z);
            let h = dmax(height * a.y, 2.0 * r);
            center = *c;
            ShapeDesc::CharacterController { radius: r, height: h }
        }
        ColliderKind::Mesh { convex, mesh: Some(m) } => {
            center = Vector3::ZERO; // `center` stays Vector3.zero for a MeshCollider
            let tri_count: usize = m.sub_meshes.iter().map(|t| t.len() / 3).sum();
            ShapeDesc::Mesh { convex: *convex, tri_count }
        }
        ColliderKind::Terrain { data: Some(t) } => {
            center = Vector3::ZERO;
            let (w, h) = (t.width.max(1) as usize, t.height.max(1) as usize);
            ShapeDesc::Terrain { tri_count: 2 * (w - 1) * (h - 1) }
        }
        _ => return None,
    };
    Some(Shape { desc, offset: Vector3::scale(center, s) })
}

/// The local (shape-space, before the body pose) face vertices of a Mesh / Terrain collider, 3 per triangle, exactly as
/// `BuildShape` fills `faces`: mesh `ToGodot(Vector3.Scale(v[tri[i]], s))` for `i + 2 < tri.Length` in submesh order;
/// terrain `P(x,z)` quads `(x,z),(x,z+1),(x+1,z)` and `(x+1,z),(x,z+1),(x+1,z+1)`, `P = Point((x*sc.x, H[z,x]*sc.y, z*sc.z))`.
/// The Unity winding comment in the C# ("keep order" for meshes; terrain order chosen so top faces point up) is encoded in the order.
pub fn local_faces(world: &World, go: usize, kind: &ColliderKind) -> Vec<GVec3> {
    let s = world.lossy_scale(go);
    match kind {
        ColliderKind::Mesh { mesh: Some(m), .. } => {
            let mut faces = Vec::new();
            for tri in &m.sub_meshes {
                let mut i = 0;
                while i + 2 < tri.len() {
                    for k in 0..3 { faces.push(gv(Vector3::scale(m.vertices[tri[i + k] as usize], s))); }
                    i += 3;
                }
            }
            faces
        }
        ColliderKind::Terrain { data: Some(t) } => {
            let (w, h, sc) = (t.width, t.height, t.scale);
            let p = |x: i32, z: i32| -> GVec3 { gv(crate::space::point(Vector3::new(x as f32 * sc.x, t.h(z, x) * sc.y, z as f32 * sc.z))) };
            let mut faces = Vec::with_capacity((6 * (w.max(1) - 1) * (h.max(1) - 1)) as usize);
            for z in 0..h - 1 { for x in 0..w - 1 {
                faces.push(p(x, z)); faces.push(p(x, z + 1)); faces.push(p(x + 1, z));
                faces.push(p(x + 1, z)); faces.push(p(x, z + 1)); faces.push(p(x + 1, z + 1));
            } }
            faces
        }
        _ => Vec::new(),
    }
}

/// FNV-1a 64 over the little-endian bytes of `body * vertex` (x, y, z as f32) of every face vertex, in face order.
/// `body` is the pose `PhysicsBridge.SyncTransform` writes (see [`World::body_transform`]); the shape offset of a mesh /
/// terrain collider is zero. This is the "hash of its world-space triangles" of `world.json`.
pub fn world_tri_hash(body: &Xf, faces: &[GVec3]) -> u64 {
    let mut h: u64 = 0xcbf29ce484222325;
    for f in faces {
        let w = body.xform(*f);
        for c in [w.x, w.y, w.z] { for b in c.to_le_bytes() { h ^= b as u64; h = h.wrapping_mul(0x100000001b3); } }
    }
    h
}
