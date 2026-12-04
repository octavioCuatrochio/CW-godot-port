//! `Port/Engine/Vectors.cs`: Unity value types (Unity reference semantics, evaluated through GodotSharp's float code).
//! All of this is the Godot-space game maths (see PLAN.md 7: the x-mirror is applied at data load only).
use crate::godot::{GBasis, GQuat, GVec3};
use crate::mathf::{self, DEG2RAD, RAD2DEG};
use core::ops::{Add, Div, Mul, Neg, Sub};

pub const K_EPSILON: f32 = 0.00001;
pub const QUAT_K_EPSILON: f32 = 0.000001;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Vector2 { pub x: f32, pub y: f32 }
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Vector3 { pub x: f32, pub y: f32, pub z: f32 }
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Vector4 { pub x: f32, pub y: f32, pub z: f32, pub w: f32 }
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Quaternion { pub x: f32, pub y: f32, pub z: f32, pub w: f32 }

// ---------------------------------------------------------------- Vector2
impl Vector2 {
    pub const fn new(x: f32, y: f32) -> Self { Self { x, y } }
    pub const ZERO: Self = Self::new(0.0, 0.0);
    pub const ONE: Self = Self::new(1.0, 1.0);
    pub const UP: Self = Self::new(0.0, 1.0);
    pub const RIGHT: Self = Self::new(1.0, 0.0);
    pub fn dot(a: Self, b: Self) -> f32 { (a.x * b.x) + (a.y * b.y) }
    /// Godot.Vector2.LengthSquared / Length
    pub fn sqr_magnitude(self) -> f32 { let x2 = self.x * self.x; let y2 = self.y * self.y; x2 + y2 }
    pub fn magnitude(self) -> f32 { mathf::sqrt(self.sqr_magnitude()) }
    pub fn normalized(self) -> Self { let mag = self.magnitude(); if mag > K_EPSILON { self / mag } else { Self::ZERO } }
    pub fn lerp(a: Self, b: Self, t: f32) -> Self {
        let t = mathf::clamp01(t);
        Self::new(a.x + ((b.x - a.x) * t), a.y + ((b.y - a.y) * t))
    }
    pub fn distance(a: Self, b: Self) -> f32 { (b - a).magnitude() }
    pub fn clamp_magnitude(v: Self, max_length: f32) -> Self {
        if v.sqr_magnitude() > max_length * max_length { v.normalized() * max_length } else { v }
    }
    pub fn scale(a: Self, b: Self) -> Self { Self::new(a.x * b.x, a.y * b.y) }
    pub fn min(a: Self, b: Self) -> Self { Self::new(mathf::min(a.x, b.x), mathf::min(a.y, b.y)) }
    pub fn max(a: Self, b: Self) -> Self { Self::new(mathf::max(a.x, b.x), mathf::max(a.y, b.y)) }
    /// Unity `operator ==`: `SqrMagnitude(lhs - rhs) < kEpsilon * kEpsilon`
    pub fn approx_eq(self, o: Self) -> bool { let d = self - o; (d.x * d.x + d.y * d.y) < K_EPSILON * K_EPSILON }
}
impl Add for Vector2 { type Output = Self; fn add(self, b: Self) -> Self { Self::new(self.x + b.x, self.y + b.y) } }
impl Sub for Vector2 { type Output = Self; fn sub(self, b: Self) -> Self { Self::new(self.x - b.x, self.y - b.y) } }
impl Neg for Vector2 { type Output = Self; fn neg(self) -> Self { Self::new(-self.x, -self.y) } }
impl Mul<f32> for Vector2 { type Output = Self; fn mul(self, d: f32) -> Self { Self::new(self.x * d, self.y * d) } }
impl Mul<Vector2> for f32 { type Output = Vector2; fn mul(self, a: Vector2) -> Vector2 { Vector2::new(a.x * self, a.y * self) } }
impl Div<f32> for Vector2 { type Output = Self; fn div(self, d: f32) -> Self { Self::new(self.x / d, self.y / d) } }

// ---------------------------------------------------------------- Vector3
impl Vector3 {
    pub const fn new(x: f32, y: f32, z: f32) -> Self { Self { x, y, z } }
    pub const ZERO: Self = Self::new(0.0, 0.0, 0.0);
    pub const ONE: Self = Self::new(1.0, 1.0, 1.0);
    pub const FORWARD: Self = Self::new(0.0, 0.0, 1.0);
    pub const BACK: Self = Self::new(0.0, 0.0, -1.0);
    pub const UP: Self = Self::new(0.0, 1.0, 0.0);
    pub const DOWN: Self = Self::new(0.0, -1.0, 0.0);
    pub const LEFT: Self = Self::new(-1.0, 0.0, 0.0);
    pub const RIGHT: Self = Self::new(1.0, 0.0, 0.0);
    pub(crate) fn g(self) -> GVec3 { GVec3::new(self.x, self.y, self.z) }
    pub(crate) fn from_g(v: GVec3) -> Self { Self::new(v.x, v.y, v.z) }
    pub fn get(self, i: usize) -> f32 { match i { 0 => self.x, 1 => self.y, 2 => self.z, _ => panic!("IndexOutOfRange") } }
    pub fn lerp(a: Self, b: Self, t: f32) -> Self { Self::from_g(a.g().lerp(b.g(), mathf::clamp01(t))) }
    pub fn move_towards(current: Self, target: Self, max_distance_delta: f32) -> Self {
        Self::from_g(current.g().move_toward(target.g(), max_distance_delta))
    }
    /// Unity 4.x SmoothDamp (Vectors.cs)
    pub fn smooth_damp(current: Self, target: Self, current_velocity: &mut Self, smooth_time: f32, max_speed: f32, delta_time: f32) -> Self {
        let smooth_time = mathf::max(0.0001, smooth_time);
        let omega = 2.0 / smooth_time;
        let x_ = omega * delta_time;
        let exp = 1.0 / (1.0 + x_ + 0.48 * x_ * x_ + 0.235 * x_ * x_ * x_);
        let mut change = current - target;
        let original_to = target;
        let max_change = max_speed * smooth_time;
        change = Self::clamp_magnitude(change, max_change);
        let target = current - change;
        let temp = (*current_velocity + omega * change) * delta_time;
        *current_velocity = (*current_velocity - omega * temp) * exp;
        let mut output = target + (change + temp) * exp;
        if Self::dot(original_to - current, output - original_to) > 0.0 {
            output = original_to;
            *current_velocity = (output - original_to) / delta_time;
        }
        output
    }
    pub fn scale(a: Self, b: Self) -> Self { Self::from_g(a.g().mul_v(b.g())) }
    /// Unity's cross product for the game code, which runs in Godot space: `CrossRaw(rhs, lhs)`.
    pub fn cross(lhs: Self, rhs: Self) -> Self { Self::cross_raw(rhs, lhs) }
    pub fn cross_raw(lhs: Self, rhs: Self) -> Self { Self::from_g(lhs.g().cross(rhs.g())) }
    /// Unity Reflect = Godot Bounce for unit normals, Unity's formula otherwise
    pub fn reflect(in_direction: Self, in_normal: Self) -> Self {
        let n = in_normal.g();
        if n.is_normalized() { return Self::from_g(in_direction.g().bounce(n)); }
        let k = -2.0 * Self::dot(in_normal, in_direction);
        Self::new(k * in_normal.x + in_direction.x, k * in_normal.y + in_direction.y, k * in_normal.z + in_direction.z)
    }
    /// zero below kEpsilon
    pub fn normalize(value: Self) -> Self {
        let g = value.g();
        if g.length() > K_EPSILON { Self::from_g(g.normalized()) } else { Self::ZERO }
    }
    pub fn normalized(self) -> Self { Self::normalize(self) }
    pub fn dot(lhs: Self, rhs: Self) -> f32 { lhs.g().dot(rhs.g()) }
    pub fn project(vector: Self, on_normal: Self) -> Self {
        let sqr_mag = Self::dot(on_normal, on_normal);
        if sqr_mag < mathf::EPSILON { return Self::ZERO; }
        on_normal * Self::dot(vector, on_normal) / sqr_mag
    }
    pub fn exclude(exclude_this: Self, from_that: Self) -> Self { from_that - Self::project(from_that, exclude_this) }
    pub fn project_on_plane(vector: Self, plane_normal: Self) -> Self { vector - Self::project(vector, plane_normal) }
    pub fn angle(from: Self, to: Self) -> f32 {
        (mathf::clamp(Self::dot(from.normalized(), to.normalized()), -1.0, 1.0) as f64).acos() as f32 * RAD2DEG
    }
    pub fn distance(a: Self, b: Self) -> f32 { a.g().distance_to(b.g()) }
    pub fn clamp_magnitude(vector: Self, max_length: f32) -> Self {
        if vector.sqr_magnitude() > max_length * max_length { vector.normalized() * max_length } else { vector }
    }
    pub fn magnitude(self) -> f32 { self.g().length() }
    pub fn sqr_magnitude(self) -> f32 { self.g().length_squared() }
    pub fn min(a: Self, b: Self) -> Self { Self::from_g(a.g().min(b.g())) }
    pub fn max(a: Self, b: Self) -> Self { Self::from_g(a.g().max(b.g())) }
    pub fn slerp(a: Self, b: Self, t: f32) -> Self {
        let t = mathf::clamp01(t);
        let ma = a.magnitude();
        let mb = b.magnitude();
        if ma < K_EPSILON || mb < K_EPSILON { return Self::lerp(a, b, t); }
        let na = a / ma;
        let nb = b / mb;
        let dot = mathf::clamp(Self::dot(na, nb), -1.0, 1.0);
        let theta = (dot as f64).acos() as f32 * t;
        let rel = nb - na * dot;
        let rm = rel.magnitude();
        let dir = if rm < K_EPSILON { na } else {
            na * (theta as f64).cos() as f32 + rel / rm * (theta as f64).sin() as f32
        };
        dir * mathf::lerp(ma, mb, t)
    }
    pub fn rotate_towards(current: Self, target: Self, max_radians_delta: f32, max_magnitude_delta: f32) -> Self {
        let cm = current.magnitude();
        let tm = target.magnitude();
        if cm > K_EPSILON && tm > K_EPSILON {
            let cn = current / cm;
            let tn = target / tm;
            let dot = Self::dot(cn, tn);
            if dot > 1.0 - K_EPSILON { return Self::move_towards(current, target, max_magnitude_delta); }
            let angle = (mathf::clamp(dot, -1.0, 1.0) as f64).acos() as f32;
            let mut axis = Self::cross_raw(cn, tn);
            if axis.sqr_magnitude() < K_EPSILON {
                axis = Self::cross_raw(cn, if (cn.x as f64).abs() < 0.9f32 as f64 { Self::RIGHT } else { Self::UP });
            }
            let q = Quaternion::angle_axis_raw(mathf::min(max_radians_delta, angle) * RAD2DEG, axis.normalized());
            return q * cn * mathf::move_towards(cm, tm, max_magnitude_delta);
        }
        Self::move_towards(current, target, max_magnitude_delta)
    }
    pub fn ortho_normalize(normal: &mut Self, tangent: &mut Self) {
        *normal = normal.normalized();
        *tangent = Self::exclude(*normal, *tangent);
        *tangent = tangent.normalized();
    }
    /// Unity `operator ==`
    pub fn approx_eq(self, o: Self) -> bool { Self::sqr_magnitude(self - o) < K_EPSILON * K_EPSILON }
}
impl Add for Vector3 { type Output = Self; fn add(self, b: Self) -> Self { Self::new(self.x + b.x, self.y + b.y, self.z + b.z) } }
impl Sub for Vector3 { type Output = Self; fn sub(self, b: Self) -> Self { Self::new(self.x - b.x, self.y - b.y, self.z - b.z) } }
impl Neg for Vector3 { type Output = Self; fn neg(self) -> Self { Self::new(-self.x, -self.y, -self.z) } }
impl Mul<f32> for Vector3 { type Output = Self; fn mul(self, d: f32) -> Self { Self::new(self.x * d, self.y * d, self.z * d) } }
impl Mul<Vector3> for f32 { type Output = Vector3; fn mul(self, a: Vector3) -> Vector3 { Vector3::new(a.x * self, a.y * self, a.z * self) } }
impl Div<f32> for Vector3 { type Output = Self; fn div(self, d: f32) -> Self { Self::new(self.x / d, self.y / d, self.z / d) } }

// ---------------------------------------------------------------- Vector4
impl Vector4 {
    pub const fn new(x: f32, y: f32, z: f32, w: f32) -> Self { Self { x, y, z, w } }
    pub const ZERO: Self = Self::new(0.0, 0.0, 0.0, 0.0);
    pub const ONE: Self = Self::new(1.0, 1.0, 1.0, 1.0);
    pub fn lerp(a: Self, b: Self, t: f32) -> Self {
        let t = mathf::clamp01(t);
        Self::new(a.x + ((b.x - a.x) * t), a.y + ((b.y - a.y) * t), a.z + ((b.z - a.z) * t), a.w + ((b.w - a.w) * t))
    }
    pub fn scale(a: Self, b: Self) -> Self { Self::new(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w) }
    pub fn dot(a: Self, b: Self) -> f32 { (a.x * b.x) + (a.y * b.y) + (a.z * b.z) + (a.w * b.w) }
    /// `(float)Math.Sqrt(Dot(this, this))`
    pub fn magnitude(self) -> f32 { (Self::dot(self, self) as f64).sqrt() as f32 }
    pub fn sqr_magnitude(self) -> f32 { Self::dot(self, self) }
    pub fn normalized(self) -> Self { let m = self.magnitude(); if m > K_EPSILON { self / m } else { Self::ZERO } }
}
impl Add for Vector4 { type Output = Self; fn add(self, b: Self) -> Self { Self::new(self.x + b.x, self.y + b.y, self.z + b.z, self.w + b.w) } }
impl Sub for Vector4 { type Output = Self; fn sub(self, b: Self) -> Self { Self::new(self.x - b.x, self.y - b.y, self.z - b.z, self.w - b.w) } }
impl Neg for Vector4 { type Output = Self; fn neg(self) -> Self { Self::new(-self.x, -self.y, -self.z, -self.w) } }
impl Mul<f32> for Vector4 { type Output = Self; fn mul(self, d: f32) -> Self { Self::new(self.x * d, self.y * d, self.z * d, self.w * d) } }
impl Div<f32> for Vector4 { type Output = Self; fn div(self, d: f32) -> Self { Self::new(self.x / d, self.y / d, self.z / d, self.w / d) } }

// ---------------------------------------------------------------- Quaternion
impl Quaternion {
    pub const fn new(x: f32, y: f32, z: f32, w: f32) -> Self { Self { x, y, z, w } }
    pub const IDENTITY: Self = Self::new(0.0, 0.0, 0.0, 1.0);
    fn g(self) -> GQuat { GQuat::new(self.x, self.y, self.z, self.w) }
    fn from_g(q: GQuat) -> Self { Self::new(q.x, q.y, q.z, q.w) }
    pub fn dot(a: Self, b: Self) -> f32 { a.g().dot(b.g()) }
    fn is_equal_using_dot(dot: f32) -> bool { dot > 1.0 - QUAT_K_EPSILON }
    /// Unity `operator ==`
    pub fn approx_eq(self, o: Self) -> bool { Self::is_equal_using_dot(Self::dot(self, o)) }
    pub fn angle(a: Self, b: Self) -> f32 {
        let dot = mathf::min(mathf::abs(Self::dot(a, b)), 1.0);
        if Self::is_equal_using_dot(dot) { 0.0 } else { mathf::acos(dot) * 2.0 * RAD2DEG }
    }
    pub fn normalize(q: Self) -> Self {
        let g = q.g();
        if g.length() < mathf::EPSILON { Self::IDENTITY } else { Self::from_g(g.normalized()) }
    }
    pub fn normalized(self) -> Self { Self::normalize(self) }
    pub fn inverse(r: Self) -> Self {
        let n = Self::dot(r, r);
        if n <= 0.0 { return Self::IDENTITY; }
        let inv = 1.0 / n;
        Self::new(-r.x * inv, -r.y * inv, -r.z * inv, r.w * inv)
    }
    /// Unity's AngleAxis for Godot-space game code: the mirror reverses the sense of rotation.
    pub fn angle_axis(angle: f32, axis: Vector3) -> Self { Self::angle_axis_raw(-angle, axis) }
    pub fn angle_axis_raw(angle: f32, axis: Vector3) -> Self {
        let g = axis.g();
        if g.length() < 0.000001 { return Self::IDENTITY; }
        Self::from_g(GQuat::from_axis_angle(g.normalized(), angle * DEG2RAD))
    }
    pub fn to_angle_axis(&self) -> (f32, Vector3) {
        let mut q = *self;
        if (q.w as f64).abs() > 1.0 { q = Self::normalize(q); }
        let angle = 2.0 * (mathf::clamp(q.w, -1.0, 1.0) as f64).acos() as f32 * RAD2DEG;
        let den = (1.0 - (q.w * q.w) as f64).sqrt() as f32;
        let axis = if den > 0.0001 { Vector3::new(q.x / den, q.y / den, q.z / den) } else { Vector3::new(1.0, 0.0, 0.0) };
        (angle, -axis)
    }
    /// Unity Euler angles to a rotation in Godot space: `Euler(x,-y,-z)`
    pub fn euler(x: f32, y: f32, z: f32) -> Self { Self::euler_rad(x * DEG2RAD, -y * DEG2RAD, -z * DEG2RAD) }
    pub fn euler_v(e: Vector3) -> Self { Self::euler(e.x, e.y, e.z) }
    pub fn euler_gui(x: f32, y: f32, z: f32) -> Self { Self::euler_rad(x * DEG2RAD, y * DEG2RAD, z * DEG2RAD) }
    fn euler_rad(x: f32, y: f32, z: f32) -> Self { Self::from_g(GQuat::from_euler(GVec3::new(x, y, z))) }
    pub fn euler_angles(&self) -> Vector3 {
        let e = GBasis::from_quat(Self::normalize(*self).g()).get_euler_yxz();
        let (ex, ey, ez) = (e.x, -e.y, -e.z);
        Vector3::new(make_positive(ex * RAD2DEG), make_positive(ey * RAD2DEG), make_positive(ez * RAD2DEG))
    }
    pub fn from_to_rotation(from: Vector3, to: Vector3) -> Self {
        let f = from.normalized();
        let t = to.normalized();
        let d = Vector3::dot(f, t);
        if d >= 1.0 - 1e-6 { return Self::IDENTITY; }
        if d <= -1.0 + 1e-6 {
            let mut axis = Vector3::cross_raw(Vector3::RIGHT, f);
            if axis.sqr_magnitude() < 1e-6 { axis = Vector3::cross_raw(Vector3::UP, f); }
            return Self::angle_axis_raw(180.0, axis.normalized());
        }
        Self::from_g(GQuat::from_arc(f.g(), t.g()))
    }
    pub fn look_rotation(forward: Vector3) -> Self { Self::look_rotation_up(forward, Vector3::UP) }
    pub fn look_rotation_up(forward: Vector3, upwards: Vector3) -> Self {
        let forward = forward.normalized();
        if forward.sqr_magnitude() < 1e-10 { return Self::IDENTITY; }
        let mut right = Vector3::cross_raw(upwards, forward);
        if right.sqr_magnitude() < 1e-10 { return Self::from_to_rotation(Vector3::FORWARD, forward); }
        right = right.normalized();
        let up = Vector3::cross_raw(forward, right);
        Self::from_basis(right, up, forward)
    }
    /// `GM.FromColumns`: `new Basis(r, u, f).GetRotationQuaternion()`
    pub fn from_basis(r: Vector3, u: Vector3, f: Vector3) -> Self {
        Self::from_g(GBasis::from_columns(r.g(), u.g(), f.g()).get_rotation_quaternion())
    }
    pub fn slerp(a: Self, b: Self, t: f32) -> Self { Self::slerp_unclamped(a, b, mathf::clamp01(t)) }
    pub fn slerp_unclamped(a: Self, mut b: Self, t: f32) -> Self {
        let (ga, gb) = (a.g(), b.g());
        if ga.is_normalized() && gb.is_normalized() { return Self::from_g(ga.slerp(gb, t)); }
        let mut dot = Self::dot(a, b);
        if dot < 0.0 { b = Self::new(-b.x, -b.y, -b.z, -b.w); dot = -dot; }
        if dot > 0.9995 { return Self::lerp_unclamped(a, b, t); }
        let th = (dot as f64).acos() as f32;
        let s = (th as f64).sin() as f32;
        let wa = ((1.0 - t) * th) as f64;
        let wa = wa.sin() as f32 / s;
        let wb = ((t * th) as f64).sin() as f32 / s;
        Self::new(a.x * wa + b.x * wb, a.y * wa + b.y * wb, a.z * wa + b.z * wb, a.w * wa + b.w * wb)
    }
    pub fn lerp(a: Self, b: Self, t: f32) -> Self { Self::lerp_unclamped(a, b, mathf::clamp01(t)) }
    pub fn lerp_unclamped(a: Self, mut b: Self, t: f32) -> Self {
        if Self::dot(a, b) < 0.0 { b = Self::new(-b.x, -b.y, -b.z, -b.w); }
        Self::normalize(Self::new(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t))
    }
    pub fn rotate_towards(from: Self, to: Self, max_degrees_delta: f32) -> Self {
        let angle = Self::angle(from, to);
        if angle == 0.0 { return to; }
        Self::slerp_unclamped(from, to, mathf::min(1.0, max_degrees_delta / angle))
    }
}
fn make_positive(mut deg: f32) -> f32 {
    let negative_flip = -0.0001f32;
    let positive_flip = 360.0f32 + negative_flip;
    if deg < negative_flip { deg += 360.0; } else if deg > positive_flip { deg -= 360.0; }
    deg
}
impl Mul<Quaternion> for Quaternion { type Output = Self; fn mul(self, r: Self) -> Self { Self::from_g(self.g().mul_q(r.g())) } }
impl Mul<Vector3> for Quaternion {
    type Output = Vector3;
    fn mul(self, point: Vector3) -> Vector3 {
        let g = self.g();
        if g.is_normalized() { return Vector3::from_g(g.rotate(point.g())); }
        // Unity: the matrix formula on any length
        let x = self.x * 2.0; let y = self.y * 2.0; let z = self.z * 2.0;
        let xx = self.x * x; let yy = self.y * y; let zz = self.z * z;
        let xy = self.x * y; let xz = self.x * z; let yz = self.y * z;
        let wx = self.w * x; let wy = self.w * y; let wz = self.w * z;
        Vector3::new(
            (1.0 - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z,
            (xy + wz) * point.x + (1.0 - (xx + zz)) * point.y + (yz - wx) * point.z,
            (xz - wy) * point.x + (yz + wx) * point.y + (1.0 - (xx + yy)) * point.z,
        )
    }
}
