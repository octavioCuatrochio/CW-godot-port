//! Raw bindings of `cpp/cw_jolt.h`.
use std::os::raw::c_int;

#[repr(C)]
pub struct CwWorld {
    _p: [u8; 0],
}

/// 9 basis floats (row-major, Godot `Basis.rows`) then the origin.
#[repr(C)]
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct CwXform {
    pub basis: [f32; 9],
    pub origin: [f32; 3],
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct CwRayHit {
    pub position: [f32; 3],
    pub normal: [f32; 3],
    pub collider_id: u64,
    pub rid: u64,
    pub shape: i32,
    pub face_index: i32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct CwShapeHit {
    pub collider_id: u64,
    pub rid: u64,
    pub shape: i32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct CwRestInfo {
    pub point: [f32; 3],
    pub normal: [f32; 3],
    pub collider_id: u64,
    pub rid: u64,
    pub shape: i32,
}

pub const CW_BODY_STATIC: c_int = 0;
pub const CW_BODY_KINEMATIC: c_int = 1;
pub const CW_BODY_AREA: c_int = 2;
pub const CW_BODY_RIGID: c_int = 3;

/// `CwRigid` (cw_jolt.h)
#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct CwRigid {
    pub mass: f32,
    pub linear_damp: f32,
    pub angular_damp: f32,
    pub gravity_scale: f32,
    pub ccd: i32,
    pub can_sleep: i32,
    pub friction: f32,
    pub bounce: f32,
    pub linear_velocity: [f32; 3],
    pub custom_center_of_mass: i32,
    pub center_of_mass: [f32; 3],
    /// `AxisLockLinearX/Y/Z`, `AxisLockAngularX/Y/Z` (bits 0..5)
    pub locked_axes: i32,
}

unsafe extern "C" {
    pub fn cw_world_new() -> *mut CwWorld;
    pub fn cw_world_free(w: *mut CwWorld);
    pub fn cw_shape_box(w: *mut CwWorld, half_extents: *const f32) -> u64;
    pub fn cw_shape_capsule(w: *mut CwWorld, radius: f32, height: f32) -> u64;
    pub fn cw_shape_sphere(w: *mut CwWorld, radius: f32) -> u64;
    pub fn cw_shape_concave(w: *mut CwWorld, faces_xyz: *const f32, vertex_count: u32, back_face_collision: c_int) -> u64;
    pub fn cw_shape_convex(w: *mut CwWorld, points_xyz: *const f32, vertex_count: u32) -> u64;
    pub fn cw_shape_heightmap(w: *mut CwWorld, width: i32, depth: i32, heights: *const f32) -> u64;
    pub fn cw_body_add(w: *mut CwWorld, shape: u64, shape_xf: *const CwXform, body_xf: *const CwXform, kind: c_int, layer: u32, mask: u32, collider_id: u64) -> u64;
    pub fn cw_body_add_rigid(w: *mut CwWorld, shape: u64, shape_xf: *const CwXform, body_xf: *const CwXform, layer: u32, mask: u32, collider_id: u64, rigid: *const CwRigid) -> u64;
    pub fn cw_body_set_transform(w: *mut CwWorld, body: u64, xf: *const CwXform);
    pub fn cw_body_get_transform(w: *mut CwWorld, body: u64, out: *mut CwXform) -> c_int;
    pub fn cw_body_set_linear_velocity(w: *mut CwWorld, body: u64, v: *const f32);
    pub fn cw_body_get_linear_velocity(w: *mut CwWorld, body: u64, out: *mut f32);
    pub fn cw_body_set_material(w: *mut CwWorld, body: u64, friction: f32, bounce: f32);
    pub fn cw_body_remove(w: *mut CwWorld, body: u64);
    pub fn cw_world_step(w: *mut CwWorld, dt: f32);
    pub fn cw_world_optimize(w: *mut CwWorld);
    pub fn cw_ray(w: *mut CwWorld, from: *const f32, to: *const f32, mask: u32, with_bodies: c_int, with_areas: c_int, hit_back_faces: c_int, hit_from_inside: c_int, exclude: *const u64, exclude_n: u32, out: *mut CwRayHit) -> c_int;
    pub fn cw_intersect_shape(w: *mut CwWorld, shape: u64, xf: *const CwXform, margin: f32, mask: u32, with_bodies: c_int, with_areas: c_int, exclude: *const u64, exclude_n: u32, out: *mut CwShapeHit, max_results: c_int) -> c_int;
    pub fn cw_cast_motion(w: *mut CwWorld, shape: u64, xf: *const CwXform, motion: *const f32, margin: f32, mask: u32, with_bodies: c_int, with_areas: c_int, exclude: *const u64, exclude_n: u32, safe: *mut f32, unsafe_: *mut f32) -> c_int;
    pub fn cw_rest_info(w: *mut CwWorld, shape: u64, xf: *const CwXform, margin: f32, mask: u32, with_bodies: c_int, with_areas: c_int, exclude: *const u64, exclude_n: u32, out: *mut CwRestInfo) -> c_int;
    pub fn cw_collide_shape(w: *mut CwWorld, shape: u64, xf: *const CwXform, margin: f32, mask: u32, with_bodies: c_int, with_areas: c_int, exclude: *const u64, exclude_n: u32, out_points: *mut f32, max_results: c_int, out_count: *mut c_int) -> c_int;
}
