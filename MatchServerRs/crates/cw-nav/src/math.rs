//! The slice of Godot 4.7.2's `core/math` the navigation code uses, single precision (`real_t` = float), same
//! operation order. No `mul_add`, no fused anything (PLAN.md 2.2).
//!
//! Sources: core/math/vector3.h, vector3.cpp, basis.h, transform_3d.h/.cpp, aabb.h/.cpp, face3.cpp, plane.cpp,
//! geometry_3d.h, math_funcs.h.

use std::ops::{Add, Div, Mul, Neg, Sub};

/// `CMP_EPSILON` (core/math/math_defs.h: `#define CMP_EPSILON 0.00001`), used as `(float)CMP_EPSILON`.
const CMP_EPSILON: f32 = 0.00001;

/// `Math::is_equal_approx(float, float)` (core/math/math_funcs.h).
#[inline]
pub fn is_equal_approx(a: f32, b: f32) -> bool {
    if a == b {
        return true;
    }
    let mut tolerance = CMP_EPSILON * a.abs();
    if tolerance < CMP_EPSILON {
        tolerance = CMP_EPSILON;
    }
    (a - b).abs() < tolerance
}

/// `CLAMP(m_a, m_min, m_max)` macro (core/typedefs.h): `a < min ? min : (a > max ? max : a)`.
#[inline]
pub fn clamp(a: f32, min: f32, max: f32) -> f32 {
    if a < min {
        min
    } else if a > max {
        max
    } else {
        a
    }
}

/// Godot `Vector3` (float).
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Vec3 {
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

#[inline]
pub const fn v3(x: f32, y: f32, z: f32) -> Vec3 {
    Vec3 { x, y, z }
}

impl Add for Vec3 {
    type Output = Vec3;
    #[inline]
    fn add(self, o: Vec3) -> Vec3 {
        v3(self.x + o.x, self.y + o.y, self.z + o.z)
    }
}
impl Sub for Vec3 {
    type Output = Vec3;
    #[inline]
    fn sub(self, o: Vec3) -> Vec3 {
        v3(self.x - o.x, self.y - o.y, self.z - o.z)
    }
}
impl Mul<f32> for Vec3 {
    type Output = Vec3;
    #[inline]
    fn mul(self, f: f32) -> Vec3 {
        v3(self.x * f, self.y * f, self.z * f)
    }
}
impl Mul<Vec3> for f32 {
    type Output = Vec3;
    #[inline]
    fn mul(self, v: Vec3) -> Vec3 {
        v3(v.x * self, v.y * self, v.z * self)
    }
}
impl Div<f32> for Vec3 {
    type Output = Vec3;
    #[inline]
    fn div(self, f: f32) -> Vec3 {
        v3(self.x / f, self.y / f, self.z / f)
    }
}
impl Neg for Vec3 {
    type Output = Vec3;
    #[inline]
    fn neg(self) -> Vec3 {
        v3(-self.x, -self.y, -self.z)
    }
}

impl Vec3 {
    pub const ZERO: Vec3 = v3(0.0, 0.0, 0.0);

    /// `Vector3::dot`.
    #[inline]
    pub fn dot(self, w: Vec3) -> f32 {
        self.x * w.x + self.y * w.y + self.z * w.z
    }
    /// `Vector3::cross`.
    #[inline]
    pub fn cross(self, w: Vec3) -> Vec3 {
        v3(
            (self.y * w.z) - (self.z * w.y),
            (self.z * w.x) - (self.x * w.z),
            (self.x * w.y) - (self.y * w.x),
        )
    }
    /// `Vector3::length_squared`.
    #[inline]
    pub fn length_squared(self) -> f32 {
        let x2 = self.x * self.x;
        let y2 = self.y * self.y;
        let z2 = self.z * self.z;
        x2 + y2 + z2
    }
    /// `Vector3::length`.
    #[inline]
    pub fn length(self) -> f32 {
        let x2 = self.x * self.x;
        let y2 = self.y * self.y;
        let z2 = self.z * self.z;
        (x2 + y2 + z2).sqrt()
    }
    /// `Vector3::is_finite`.
    #[inline]
    pub fn is_finite(self) -> bool {
        self.x.is_finite() && self.y.is_finite() && self.z.is_finite()
    }
    /// `Vector3::normalize`.
    #[inline]
    pub fn normalize(&mut self) {
        if !self.is_finite() {
            *self = Vec3::ZERO;
            return;
        }
        let mut l = self.length_squared();
        if l == 0.0 {
            *self = Vec3::ZERO;
        } else {
            l = l.sqrt();
            self.x /= l;
            self.y /= l;
            self.z /= l;
        }
    }
    /// `Vector3::normalized`.
    #[inline]
    pub fn normalized(self) -> Vec3 {
        let mut v = self;
        v.normalize();
        v
    }
    /// `Vector3::distance_to`.
    #[inline]
    pub fn distance_to(self, to: Vec3) -> f32 {
        (to - self).length()
    }
    /// `Vector3::distance_squared_to`.
    #[inline]
    pub fn distance_squared_to(self, to: Vec3) -> f32 {
        (to - self).length_squared()
    }
    /// `Vector3::direction_to`.
    #[inline]
    pub fn direction_to(self, to: Vec3) -> Vec3 {
        let mut ret = v3(to.x - self.x, to.y - self.y, to.z - self.z);
        ret.normalize();
        ret
    }
    /// `Vector3::lerp` (`Math::lerp(float)`: `from + (to - from) * weight`).
    #[inline]
    pub fn lerp(self, to: Vec3, w: f32) -> Vec3 {
        v3(
            self.x + (to.x - self.x) * w,
            self.y + (to.y - self.y) * w,
            self.z + (to.z - self.z) * w,
        )
    }
    /// `Vector3::is_equal_approx`.
    #[inline]
    pub fn is_equal_approx(self, o: Vec3) -> bool {
        is_equal_approx(self.x, o.x) && is_equal_approx(self.y, o.y) && is_equal_approx(self.z, o.z)
    }
}

/// `Basis` (rows).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Basis {
    pub rows: [Vec3; 3],
}

impl Basis {
    pub const IDENTITY: Basis = Basis { rows: [v3(1.0, 0.0, 0.0), v3(0.0, 1.0, 0.0), v3(0.0, 0.0, 1.0)] };

    /// `Basis::tdotx` (basis.h): `rows[0][0] * v[0] + rows[1][0] * v[1] + rows[2][0] * v[2]`.
    #[inline]
    fn tdotx(&self, v: Vec3) -> f32 {
        self.rows[0].x * v.x + self.rows[1].x * v.y + self.rows[2].x * v.z
    }
    #[inline]
    fn tdoty(&self, v: Vec3) -> f32 {
        self.rows[0].y * v.x + self.rows[1].y * v.y + self.rows[2].y * v.z
    }
    #[inline]
    fn tdotz(&self, v: Vec3) -> f32 {
        self.rows[0].z * v.x + self.rows[1].z * v.y + self.rows[2].z * v.z
    }
    /// `Basis::operator*(const Basis &)` (basis.h).
    #[inline]
    pub fn mul_basis(&self, m: &Basis) -> Basis {
        let r = &self.rows;
        Basis {
            rows: [
                v3(m.tdotx(r[0]), m.tdoty(r[0]), m.tdotz(r[0])),
                v3(m.tdotx(r[1]), m.tdoty(r[1]), m.tdotz(r[1])),
                v3(m.tdotx(r[2]), m.tdoty(r[2]), m.tdotz(r[2])),
            ],
        }
    }
    /// `Basis::xform`.
    #[inline]
    pub fn xform(&self, v: Vec3) -> Vec3 {
        v3(self.rows[0].dot(v), self.rows[1].dot(v), self.rows[2].dot(v))
    }
}

/// `Transform3D`.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Transform3D {
    pub basis: Basis,
    pub origin: Vec3,
}

impl Transform3D {
    pub const IDENTITY: Transform3D = Transform3D { basis: Basis::IDENTITY, origin: Vec3::ZERO };

    /// `Transform3D::xform` (transform_3d.h): `basis[i].dot(v) + origin.i`.
    #[inline]
    pub fn xform(&self, v: Vec3) -> Vec3 {
        v3(
            self.basis.rows[0].dot(v) + self.origin.x,
            self.basis.rows[1].dot(v) + self.origin.y,
            self.basis.rows[2].dot(v) + self.origin.z,
        )
    }
    /// `Transform3D::operator*` (transform_3d.cpp): `origin = xform(t.origin); basis *= t.basis`.
    #[inline]
    pub fn mul(&self, t: &Transform3D) -> Transform3D {
        Transform3D { origin: self.xform(t.origin), basis: self.basis.mul_basis(&t.basis) }
    }
}

/// `AABB` (position + size).
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Aabb {
    pub position: Vec3,
    pub size: Vec3,
}

impl Aabb {
    /// `AABB::expand_to` (aabb.h).
    pub fn expand_to(&mut self, p: Vec3) {
        let mut begin = self.position;
        let mut end = self.position + self.size;
        if p.x < begin.x {
            begin.x = p.x;
        }
        if p.y < begin.y {
            begin.y = p.y;
        }
        if p.z < begin.z {
            begin.z = p.z;
        }
        if p.x > end.x {
            end.x = p.x;
        }
        if p.y > end.y {
            end.y = p.y;
        }
        if p.z > end.z {
            end.z = p.z;
        }
        self.position = begin;
        self.size = end - begin;
    }
    /// `AABB::has_point` (aabb.h).
    pub fn has_point(&self, p: Vec3) -> bool {
        if p.x < self.position.x || p.y < self.position.y || p.z < self.position.z {
            return false;
        }
        if p.x > self.position.x + self.size.x
            || p.y > self.position.y + self.size.y
            || p.z > self.position.z + self.size.z
        {
            return false;
        }
        true
    }
    /// `AABB::grow` (aabb.cpp): position - by, size + 2 * by.
    pub fn grow(&self, by: f32) -> Aabb {
        let mut g = *self;
        g.position.x -= by;
        g.position.y -= by;
        g.position.z -= by;
        g.size.x += 2.0 * by;
        g.size.y += 2.0 * by;
        g.size.z += 2.0 * by;
        g
    }
}

/// `Face3::get_closest_point_to` (core/math/face3.cpp).
pub fn face_closest_point_to(v0: Vec3, v1: Vec3, v2: Vec3, p: Vec3) -> Vec3 {
    let edge0 = v1 - v0;
    let edge1 = v2 - v0;
    let vv0 = v0 - p;

    let a = edge0.dot(edge0);
    let b = edge0.dot(edge1);
    let c = edge1.dot(edge1);
    let d = edge0.dot(vv0);
    let e = edge1.dot(vv0);

    let det = a * c - b * b;
    let mut s = b * e - c * d;
    let mut t = b * d - a * e;

    if s + t < det {
        if s < 0.0 {
            if t < 0.0 {
                if d < 0.0 {
                    s = clamp(-d / a, 0.0, 1.0);
                    t = 0.0;
                } else {
                    s = 0.0;
                    t = clamp(-e / c, 0.0, 1.0);
                }
            } else {
                s = 0.0;
                t = clamp(-e / c, 0.0, 1.0);
            }
        } else if t < 0.0 {
            s = clamp(-d / a, 0.0, 1.0);
            t = 0.0;
        } else {
            let inv_det = 1.0 / det;
            s *= inv_det;
            t *= inv_det;
        }
    } else if s < 0.0 {
        let tmp0 = b + d;
        let tmp1 = c + e;
        if tmp1 > tmp0 {
            let numer = tmp1 - tmp0;
            let denom = a - 2.0 * b + c;
            s = clamp(numer / denom, 0.0, 1.0);
            t = 1.0 - s;
        } else {
            t = clamp(-e / c, 0.0, 1.0);
            s = 0.0;
        }
    } else if t < 0.0 {
        if a + d > b + e {
            let numer = c + e - b - d;
            let denom = a - 2.0 * b + c;
            s = clamp(numer / denom, 0.0, 1.0);
            t = 1.0 - s;
        } else {
            s = clamp(-d / a, 0.0, 1.0);
            t = 0.0;
        }
    } else {
        let numer = c + e - b - d;
        let denom = a - 2.0 * b + c;
        s = clamp(numer / denom, 0.0, 1.0);
        t = 1.0 - s;
    }

    v0 + s * edge0 + t * edge1
}

/// `Geometry3D::get_closest_point_to_segment` (core/math/geometry_3d.h).
pub fn closest_point_to_segment(point: Vec3, a: Vec3, b: Vec3) -> Vec3 {
    let p = point - a;
    let n = b - a;
    let l2 = n.length_squared();
    if l2 < 1e-20f32 {
        return a; // Both points are the same, just give any.
    }
    let d = n.dot(p) / l2;
    if d <= 0.0 {
        a
    } else if d >= 1.0 {
        b
    } else {
        a + n * d
    }
}

/// `Plane` (normal, d), only what `_query_task_clip_path` needs.
#[derive(Clone, Copy, Debug, Default)]
pub struct Plane {
    pub normal: Vec3,
    pub d: f32,
}

impl Plane {
    /// `Plane::intersects_segment` (core/math/plane.cpp).
    pub fn intersects_segment(&self, begin: Vec3, end: Vec3) -> Option<Vec3> {
        let segment = begin - end;
        let den = self.normal.dot(segment);
        if den.abs() < CMP_EPSILON {
            return None; // Math::is_zero_approx
        }
        let mut dist = (self.normal.dot(begin) - self.d) / den;
        if dist < -CMP_EPSILON || dist > (1.0f32 + CMP_EPSILON) {
            return None;
        }
        dist = -dist;
        Some(begin + segment * dist)
    }
}
