//! Godot `Basis` / `Transform3D` products in the operation order of GodotSharp 4.x (`Basis.cs`, `Transform3D.cs`), on the
//! rows-based `GBasis` of cw-math. Used for the Transform world cache (`CW_Godot/src/Port/Engine/Transform.cs` `UpdateCache`).
use cw_math::godot::{GBasis, GQuat, GVec3};

#[derive(Clone, Copy, Debug)]
pub struct Xf { pub basis: GBasis, pub origin: GVec3 }

fn tdotx(b: &GBasis, w: [f32; 3]) -> f32 { (b.r0[0] * w[0]) + (b.r1[0] * w[1]) + (b.r2[0] * w[2]) }
fn tdoty(b: &GBasis, w: [f32; 3]) -> f32 { (b.r0[1] * w[0]) + (b.r1[1] * w[1]) + (b.r2[1] * w[2]) }
fn tdotz(b: &GBasis, w: [f32; 3]) -> f32 { (b.r0[2] * w[0]) + (b.r1[2] * w[1]) + (b.r2[2] * w[2]) }
fn rdot(r: [f32; 3], v: GVec3) -> f32 { (r[0] * v.x) + (r[1] * v.y) + (r[2] * v.z) }

pub fn basis_identity() -> GBasis { GBasis { r0: [1.0, 0.0, 0.0], r1: [0.0, 1.0, 0.0], r2: [0.0, 0.0, 1.0] } }
/// `Basis.FromScale`.
pub fn basis_from_scale(s: GVec3) -> GBasis { GBasis { r0: [s.x, 0.0, 0.0], r1: [0.0, s.y, 0.0], r2: [0.0, 0.0, s.z] } }
/// `Basis operator *`.
pub fn basis_mul(l: &GBasis, r: &GBasis) -> GBasis {
    GBasis {
        r0: [tdotx(r, l.r0), tdoty(r, l.r0), tdotz(r, l.r0)],
        r1: [tdotx(r, l.r1), tdoty(r, l.r1), tdotz(r, l.r1)],
        r2: [tdotx(r, l.r2), tdoty(r, l.r2), tdotz(r, l.r2)],
    }
}
/// `Basis.Transposed()`.
pub fn basis_transposed(b: &GBasis) -> GBasis {
    GBasis { r0: [b.r0[0], b.r1[0], b.r2[0]], r1: [b.r0[1], b.r1[1], b.r2[1]], r2: [b.r0[2], b.r1[2], b.r2[2]] }
}
impl Xf {
    pub fn new(basis: GBasis, origin: GVec3) -> Self { Self { basis, origin } }
    /// `Transform3D * Vector3`.
    pub fn xform(&self, v: GVec3) -> GVec3 {
        GVec3::new(rdot(self.basis.r0, v) + self.origin.x, rdot(self.basis.r1, v) + self.origin.y, rdot(self.basis.r2, v) + self.origin.z)
    }
    /// `Transform3D * Transform3D`.
    pub fn mul(&self, r: &Xf) -> Xf { Xf { origin: self.xform(r.origin), basis: basis_mul(&self.basis, &r.basis) } }
}
/// `Transform.Unit` (Transform.cs): non-finite / near-zero -> identity; |len2-1| <= 1e-6 -> unchanged; else Normalized.
pub fn unit(q: GQuat) -> GQuat {
    let l = q.length_squared();
    if l.is_finite() && l > 1e-12 { if (l - 1.0).abs() <= 1e-6 { q } else { q.normalized() } } else { GQuat::new(0.0, 0.0, 0.0, 1.0) }
}
