//! `CW_Godot/src/Port/Space/UnitySpace.cs`: the x-mirror S = diag(-1,1,1) between the Unity data and Godot space.
//! Applied once, at data load. S is its own inverse.
use cw_math::{Quaternion, Vector3};

/// `UnitySpace.Point`: point / direction / position offset (x,y,z) -> (-x,y,z).
pub fn point(v: Vector3) -> Vector3 { Vector3::new(-v.x, v.y, v.z) }
/// `UnitySpace.Rotation`: (x,y,z,w) -> (x,-y,-z,w).
pub fn rotation(q: Quaternion) -> Quaternion { Quaternion::new(q.x, -q.y, -q.z, q.w) }
/// `UnitySpace.Euler`: (x,y,z) -> (x,-y,-z).
pub fn euler(e: Vector3) -> Vector3 { Vector3::new(e.x, -e.y, -e.z) }
