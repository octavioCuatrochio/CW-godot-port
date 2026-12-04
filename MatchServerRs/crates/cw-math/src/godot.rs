//! The GodotSharp float code that the port's maths delegates to (`Port/Math/GodotMath.cs` converts 1:1).
//! Source: godot 4.7.2-stable `modules/mono/glue/GodotSharp/GodotSharp/Core/{Vector3,Quaternion,Basis}.cs`
//! (MIT, Copyright (c) 2014-present Godot Engine contributors, (c) 2007-2014 Juan Linietsky, Ariel Manzur).
//! Release build semantics (the `#if DEBUG` argument checks are not compiled in).
use crate::mathf;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct GVec3 { pub x: f32, pub y: f32, pub z: f32 }

impl GVec3 {
    pub const fn new(x: f32, y: f32, z: f32) -> Self { Self { x, y, z } }
    pub fn add(self, o: Self) -> Self { Self::new(self.x + o.x, self.y + o.y, self.z + o.z) }
    pub fn sub(self, o: Self) -> Self { Self::new(self.x - o.x, self.y - o.y, self.z - o.z) }
    pub fn mul_v(self, o: Self) -> Self { Self::new(self.x * o.x, self.y * o.y, self.z * o.z) }
    pub fn mul(self, d: f32) -> Self { Self::new(self.x * d, self.y * d, self.z * d) }
    pub fn div(self, d: f32) -> Self { Self::new(self.x / d, self.y / d, self.z / d) }
    pub fn neg(self) -> Self { Self::new(-self.x, -self.y, -self.z) }
    pub fn dot(self, w: Self) -> f32 { (self.x * w.x) + (self.y * w.y) + (self.z * w.z) }
    pub fn cross(self, w: Self) -> Self {
        Self::new((self.y * w.z) - (self.z * w.y), (self.z * w.x) - (self.x * w.z), (self.x * w.y) - (self.y * w.x))
    }
    pub fn length_squared(self) -> f32 { let x2 = self.x * self.x; let y2 = self.y * self.y; let z2 = self.z * self.z; x2 + y2 + z2 }
    pub fn length(self) -> f32 { let x2 = self.x * self.x; let y2 = self.y * self.y; let z2 = self.z * self.z; mathf::sqrt(x2 + y2 + z2) }
    pub fn distance_to(self, to: Self) -> f32 { to.sub(self).length() }
    pub fn normalized(self) -> Self {
        let lengthsq = self.length_squared();
        if lengthsq == 0.0 { Self::new(0.0, 0.0, 0.0) } else {
            let length = mathf::sqrt(lengthsq);
            Self::new(self.x / length, self.y / length, self.z / length)
        }
    }
    pub fn is_normalized(self) -> bool { mathf::is_equal_approx_tol(self.length_squared(), 1.0, mathf::GODOT_EPSILON) }
    pub fn lerp(self, to: Self, w: f32) -> Self {
        Self::new(self.x + ((to.x - self.x) * w), self.y + ((to.y - self.y) * w), self.z + ((to.z - self.z) * w))
    }
    pub fn move_toward(self, to: Self, delta: f32) -> Self {
        let vd = to.sub(self);
        let len = vd.length();
        if len <= delta || len < mathf::GODOT_EPSILON { return to; }
        self.add(vd.div(len).mul(delta))
    }
    pub fn min(self, o: Self) -> Self { Self::new(gmin(self.x, o.x), gmin(self.y, o.y), gmin(self.z, o.z)) }
    pub fn max(self, o: Self) -> Self { Self::new(gmax(self.x, o.x), gmax(self.y, o.y), gmax(self.z, o.z)) }
    /// `Reflect(normal)`: `(2.0f * Dot(normal) * normal) - this`
    pub fn reflect(self, normal: Self) -> Self { normal.mul(2.0 * self.dot(normal)).sub(self) }
    pub fn bounce(self, normal: Self) -> Self { self.reflect(normal).neg() }
    pub fn get_any_perpendicular(self) -> Self {
        let a = if mathf::abs(self.x) <= mathf::abs(self.y) && mathf::abs(self.x) <= mathf::abs(self.z) { Self::new(1.0, 0.0, 0.0) } else { Self::new(0.0, 1.0, 0.0) };
        self.cross(a).normalized()
    }
}
// Godot's Vector3.Min/Max: Mathf.Min(float,float) = Math.Min (NaN-propagating). Keep the NaN rule.
fn gmin(a: f32, b: f32) -> f32 { if a.is_nan() || b.is_nan() { f32::NAN } else if a < b { a } else if b < a { b } else if a == 0.0 && b == 0.0 && a.is_sign_negative() { a } else { b } }
fn gmax(a: f32, b: f32) -> f32 { if a.is_nan() || b.is_nan() { f32::NAN } else if a > b { a } else if b > a { b } else if a == 0.0 && b == 0.0 && a.is_sign_positive() { a } else { b } }

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct GQuat { pub x: f32, pub y: f32, pub z: f32, pub w: f32 }

impl GQuat {
    pub const fn new(x: f32, y: f32, z: f32, w: f32) -> Self { Self { x, y, z, w } }
    pub fn dot(self, b: Self) -> f32 { (self.x * b.x) + (self.y * b.y) + (self.z * b.z) + (self.w * b.w) }
    pub fn length_squared(self) -> f32 { self.dot(self) }
    pub fn length(self) -> f32 { mathf::sqrt(self.length_squared()) }
    pub fn is_normalized(self) -> bool { mathf::is_equal_approx_tol(self.length_squared(), 1.0, mathf::GODOT_EPSILON) }
    fn scale(self, r: f32) -> Self { Self::new(self.x * r, self.y * r, self.z * r, self.w * r) }
    /// `this / Length()` is `this * (1.0f / Length())`
    pub fn normalized(self) -> Self { self.scale(1.0 / self.length()) }
    pub fn neg(self) -> Self { Self::new(-self.x, -self.y, -self.z, -self.w) }
    pub fn mul_q(self, r: Self) -> Self {
        Self::new(
            (self.w * r.x) + (self.x * r.w) + (self.y * r.z) - (self.z * r.y),
            (self.w * r.y) + (self.y * r.w) + (self.z * r.x) - (self.x * r.z),
            (self.w * r.z) + (self.z * r.w) + (self.x * r.y) - (self.y * r.x),
            (self.w * r.w) - (self.x * r.x) - (self.y * r.y) - (self.z * r.z),
        )
    }
    /// `quaternion * vector`
    pub fn rotate(self, v: GVec3) -> GVec3 {
        let u = GVec3::new(self.x, self.y, self.z);
        let uv = u.cross(v);
        v.add(uv.mul(self.w).add(u.cross(uv)).mul(2.0))
    }
    pub fn slerp(self, to: Self, weight: f32) -> Self {
        let mut cosom = self.dot(to);
        let to1;
        if cosom < 0.0 { cosom = -cosom; to1 = to.neg(); } else { to1 = to; }
        let (scale0, scale1);
        if 1.0 - cosom > mathf::GODOT_EPSILON {
            let omega = mathf::acos(cosom);
            let sinom = mathf::sin(omega);
            scale0 = mathf::sin((1.0 - weight) * omega) / sinom;
            scale1 = mathf::sin(weight * omega) / sinom;
        } else { scale0 = 1.0 - weight; scale1 = weight; }
        Self::new((scale0 * self.x) + (scale1 * to1.x), (scale0 * self.y) + (scale1 * to1.y),
                  (scale0 * self.z) + (scale1 * to1.z), (scale0 * self.w) + (scale1 * to1.w))
    }
    /// `new Quaternion(axis, angle)`
    pub fn from_axis_angle(axis: GVec3, angle: f32) -> Self {
        let d = axis.length();
        if d == 0.0 { return Self::new(0.0, 0.0, 0.0, 0.0); }
        let (sin, cos) = (mathf::sin(angle * 0.5), mathf::cos(angle * 0.5));
        let s = sin / d;
        Self::new(axis.x * s, axis.y * s, axis.z * s, cos)
    }
    /// `new Quaternion(arcFrom, arcTo)`
    pub fn from_arc(arc_from: GVec3, arc_to: GVec3) -> Self {
        const ALMOST_ONE: f32 = 0.99999975;
        let n0 = arc_from.normalized();
        let n1 = arc_to.normalized();
        let d = n0.dot(n1);
        let q;
        if mathf::abs(d) > ALMOST_ONE {
            if d >= 0.0 { return Self::new(0.0, 0.0, 0.0, 1.0); }
            let axis = n0.get_any_perpendicular();
            q = Self::new(axis.x, axis.y, axis.z, 0.0);
        } else {
            let c = n0.cross(n1);
            let s = mathf::sqrt((1.0 + d) * 2.0);
            let rs = 1.0 / s;
            q = Self::new(c.x * rs, c.y * rs, c.z * rs, s * 0.5);
        }
        q.normalized()
    }
    /// `Quaternion.FromEuler` (YXZ)
    pub fn from_euler(e: GVec3) -> Self {
        let half_a1 = e.y * 0.5;
        let half_a2 = e.x * 0.5;
        let half_a3 = e.z * 0.5;
        let (sin_a1, cos_a1) = (mathf::sin(half_a1), mathf::cos(half_a1));
        let (sin_a2, cos_a2) = (mathf::sin(half_a2), mathf::cos(half_a2));
        let (sin_a3, cos_a3) = (mathf::sin(half_a3), mathf::cos(half_a3));
        Self::new(
            (sin_a1 * cos_a2 * sin_a3) + (cos_a1 * sin_a2 * cos_a3),
            (sin_a1 * cos_a2 * cos_a3) - (cos_a1 * sin_a2 * sin_a3),
            (cos_a1 * cos_a2 * sin_a3) - (sin_a1 * sin_a2 * cos_a3),
            (sin_a1 * sin_a2 * sin_a3) + (cos_a1 * cos_a2 * cos_a3),
        )
    }
}

/// `Basis` as three rows (Godot C# `Row0..Row2`)
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct GBasis { pub r0: [f32; 3], pub r1: [f32; 3], pub r2: [f32; 3] }

impl GBasis {
    /// `new Basis(Quaternion)`
    pub fn from_quat(q: GQuat) -> Self {
        let s = 2.0 / q.length_squared();
        let xs = q.x * s; let ys = q.y * s; let zs = q.z * s;
        let wx = q.w * xs; let wy = q.w * ys; let wz = q.w * zs;
        let xx = q.x * xs; let xy = q.x * ys; let xz = q.x * zs;
        let yy = q.y * ys; let yz = q.y * zs; let zz = q.z * zs;
        Self { r0: [1.0 - (yy + zz), xy - wz, xz + wy], r1: [xy + wz, 1.0 - (xx + zz), yz - wx], r2: [xz - wy, yz + wx, 1.0 - (xx + yy)] }
    }
    /// `GetEuler(EulerOrder.Yxz)`
    pub fn get_euler_yxz(&self) -> GVec3 {
        let (r0, r1, r2) = (self.r0, self.r1, self.r2);
        let m12 = r1[2];
        let (ex, ey, ez);
        if m12 < (1.0 - mathf::GODOT_EPSILON) {
            if m12 > -(1.0 - mathf::GODOT_EPSILON) {
                if r1[0] == 0.0 && r0[1] == 0.0 && r0[2] == 0.0 && r2[0] == 0.0 && r0[0] == 1.0 {
                    ex = mathf::atan2(-m12, r1[1]); ey = 0.0; ez = 0.0;
                } else {
                    ex = mathf::asin(-m12); ey = mathf::atan2(r0[2], r2[2]); ez = mathf::atan2(r1[0], r1[1]);
                }
            } else {
                ex = mathf::TAU / 4.0; ey = mathf::atan2(r0[1], r0[0]); ez = 0.0;
            }
        } else {
            ex = -mathf::TAU / 4.0; ey = -mathf::atan2(r0[1], r0[0]); ez = 0.0;
        }
        GVec3::new(ex, ey, ez)
    }
    /// `Basis.GetQuaternion()`
    pub fn get_quaternion(&self) -> GQuat {
        let (r0, r1, r2) = (self.r0, self.r1, self.r2);
        let trace = r0[0] + r1[1] + r2[2];
        if trace > 0.0 {
            let s = mathf::sqrt(trace + 1.0) * 2.0; let inv_s = 1.0 / s;
            return GQuat::new((r2[1] - r1[2]) * inv_s, (r0[2] - r2[0]) * inv_s, (r1[0] - r0[1]) * inv_s, s * 0.25);
        }
        if r0[0] > r1[1] && r0[0] > r2[2] {
            let s = mathf::sqrt(r0[0] - r1[1] - r2[2] + 1.0) * 2.0; let inv_s = 1.0 / s;
            return GQuat::new(s * 0.25, (r0[1] + r1[0]) * inv_s, (r0[2] + r2[0]) * inv_s, (r2[1] - r1[2]) * inv_s);
        }
        if r1[1] > r2[2] {
            let s = mathf::sqrt(-r0[0] + r1[1] - r2[2] + 1.0) * 2.0; let inv_s = 1.0 / s;
            GQuat::new((r0[1] + r1[0]) * inv_s, s * 0.25, (r1[2] + r2[1]) * inv_s, (r0[2] - r2[0]) * inv_s)
        } else {
            let s = mathf::sqrt(-r0[0] - r1[1] + r2[2] + 1.0) * 2.0; let inv_s = 1.0 / s;
            GQuat::new((r0[2] + r2[0]) * inv_s, (r1[2] + r2[1]) * inv_s, s * 0.25, (r1[0] - r0[1]) * inv_s)
        }
    }
}

impl GBasis {
    /// `new Basis(column0, column1, column2)`
    pub fn from_columns(c0: GVec3, c1: GVec3, c2: GVec3) -> Self {
        Self { r0: [c0.x, c1.x, c2.x], r1: [c0.y, c1.y, c2.y], r2: [c0.z, c1.z, c2.z] }
    }
    fn column(&self, i: usize) -> GVec3 { GVec3::new(self.r0[i], self.r1[i], self.r2[i]) }
    pub fn determinant(&self) -> f32 {
        let cofac00 = self.r1[1] * self.r2[2] - self.r1[2] * self.r2[1];
        let cofac10 = self.r1[2] * self.r2[0] - self.r1[0] * self.r2[2];
        let cofac20 = self.r1[0] * self.r2[1] - self.r1[1] * self.r2[0];
        self.r0[0] * cofac00 + self.r0[1] * cofac10 + self.r0[2] * cofac20
    }
    /// `Orthonormalized()`: note `Normalize()` there is the in-place Vector3 form.
    pub fn orthonormalized(&self) -> Self {
        let mut c0 = self.column(0);
        let mut c1 = self.column(1);
        let mut c2 = self.column(2);
        c0 = c0.normalized();
        c1 = c1.sub(c0.mul(c0.dot(c1)));
        c1 = c1.normalized();
        c2 = c2.sub(c0.mul(c0.dot(c2))).sub(c1.mul(c1.dot(c2)));
        c2 = c2.normalized();
        Self::from_columns(c0, c1, c2)
    }
    /// `GetRotationQuaternion()`
    pub fn get_rotation_quaternion(&self) -> GQuat {
        let mut o = self.orthonormalized();
        if o.determinant() < 0.0 {
            // Scaled(-Vector3.One)
            for v in [&mut o.r0, &mut o.r1, &mut o.r2] { for e in v.iter_mut() { *e *= -1.0; } }
        }
        o.get_quaternion()
    }
}
