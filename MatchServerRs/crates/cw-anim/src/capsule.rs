//! Ray vs capsule / sphere maths. Ported from `Game/Assembly-CSharp/PhysicsUtility.cs` (`GenerateComplementBasis`,
//! `SphereCastAll`, `CapsuleCastAll`) and `Utility.cs` (`ProjectPointLine`, `DistancePointLine`), same float operation order.
use cw_math::{mathf, Quaternion, Vector3};

/// `UnityEngine.Ray`.
#[derive(Clone, Copy, Debug)]
pub struct Ray { pub origin: Vector3, pub direction: Vector3 }

/// A `CapsuleCollider` as the hit code reads it: `center` (Godot space), `radius`, `height`, `direction` (0 X, 1 Y, 2 Z).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct CapsuleDef { pub center: Vector3, pub radius: f32, pub height: f32, pub direction: i32 }

/// The fields `CapsuleCastAll` fills of an `eRaycastHit`: `point` and `distance` (left 0 when the single-hit branches
/// of the C# do not set it).
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct CastHit { pub point: Vector3, pub distance: f32 }

/// `PhysicsUtility.ZERO_TOLERANCE`.
pub const ZERO_TOLERANCE: f32 = 1e-6;

/// `PhysicsUtility.GenerateComplementBasis(ref vec0, ref vec1, ref vec2)`: `vec0` and `vec1` complete `vec2` to a basis.
pub fn generate_complement_basis(vec0: &mut [f32; 3], vec1: &mut [f32; 3], vec2: &[f32; 3]) {
    if mathf::abs(vec2[0]) >= mathf::abs(vec2[1]) {
        let num = 1.0 / mathf::sqrt(vec2[0] * vec2[0] + vec2[2] * vec2[2]);
        vec0[0] = (0.0 - vec2[2]) * num;
        vec0[1] = 0.0;
        vec0[2] = vec2[0] * num;
        vec1[0] = vec2[1] * vec0[2];
        vec1[1] = vec2[2] * vec0[0] - vec2[0] * vec0[2];
        vec1[2] = (0.0 - vec2[1]) * vec0[0];
    } else {
        let num = 1.0 / mathf::sqrt(vec2[1] * vec2[1] + vec2[2] * vec2[2]);
        vec0[0] = 0.0;
        vec0[1] = vec2[2] * num;
        vec0[2] = (0.0 - vec2[1]) * num;
        vec1[0] = vec2[1] * vec0[2] - vec2[2] * vec0[1];
        vec1[1] = (0.0 - vec2[0]) * vec0[2];
        vec1[2] = vec2[0] * vec0[1];
    }
}

/// `PhysicsUtility.SphereCastAll(ray, center, radius)`: the hit points (0, 1 or 2).
pub fn sphere_cast_all(ray: &Ray, center: Vector3, radius: f32) -> Vec<Vector3> {
    let mut array = [0.0f32; 2];
    let mut array2 = [Vector3::ZERO; 2];
    let vector = ray.origin - center;
    let num2 = Vector3::dot(vector, vector) - radius * radius;
    if num2 <= 0.0 {
        let num3 = Vector3::dot(ray.direction, vector);
        let f = num3 * num3 - num2;
        let num4 = mathf::sqrt(f);
        array[0] = 0.0 - num3 + num4;
        array2[0] = ray.origin + ray.direction * array[0];
        return vec![array2[0]];
    }
    let num3 = Vector3::dot(ray.direction, vector);
    if num3 >= 0.0 { return Vec::new(); }
    let f = num3 * num3 - num2;
    let num;
    if f < 0.0 {
        num = 0;
    } else if f >= 1e-6 {
        let num4 = mathf::sqrt(f);
        array[0] = 0.0 - num3 - num4;
        array[1] = 0.0 - num3 + num4;
        array2[0] = ray.origin + ray.direction * array[0];
        array2[1] = ray.origin + ray.direction * array[1];
        num = 2;
    } else {
        array[0] = 0.0 - num3;
        array2[0] = ray.origin + ray.direction * array[0];
        num = 1;
    }
    array2[..num].to_vec()
}

fn hit(ray: &Ray, t: f32) -> CastHit { CastHit { point: ray.origin + ray.direction * t, distance: t } }
fn two(ray: &Ray, a: &[f32; 2]) -> Vec<CastHit> { vec![hit(ray, a[0]), hit(ray, a[1])] }
fn sorted_two(ray: &Ray, a: &mut [f32; 2]) -> Vec<CastHit> {
    if a[0] > a[1] { let t = a[0]; a[0] = a[1]; a[1] = t; }
    two(ray, a)
}

/// `PhysicsUtility.CapsuleCastAll(ray, capsule, position, rotation)`: every intersection of the (infinite) ray with the capsule
/// placed at `position` / `rotation` (0, 1 or 2 hits, ordered along the ray as the C# produces them).
pub fn capsule_cast_all(ray: &Ray, capsule: &CapsuleDef, position: Vector3, rotation: Quaternion) -> Vec<CastHit> {
    let vector = position + rotation * capsule.center;
    let mut vector2 = Vector3::UP;
    if capsule.direction == 0 { vector2 = Vector3::LEFT; }
    if capsule.direction == 1 { vector2 = Vector3::UP; }
    if capsule.direction == 2 { vector2 = Vector3::FORWARD; }
    let vector3 = rotation * vector2;
    let radius = capsule.radius;
    let height = capsule.height;
    let mut array = [0.0f32; 2];
    let mut vec = [0.0f32; 3];
    let mut vec2 = [0.0f32; 3];
    let vec3 = [vector3.x, vector3.y, vector3.z];
    generate_complement_basis(&mut vec, &mut vec2, &vec3);
    let (vec, vec2, vec3) = (Vector3::new(vec[0], vec[1], vec[2]), Vector3::new(vec2[0], vec2[1], vec2[2]), Vector3::new(vec3[0], vec3[1], vec3[2]));
    let num = radius * radius;
    let num2 = mathf::max(height / 2.0 - radius, 0.0);
    let rhs = ray.origin - vector;
    let vector4 = Vector3::new(Vector3::dot(vec, rhs), Vector3::dot(vec2, rhs), Vector3::dot(vec3, rhs));
    let num3 = Vector3::dot(vec3, ray.direction);
    if mathf::abs(num3) >= 0.999999 {
        let num4 = num - vector4.x * vector4.x - vector4.y * vector4.y;
        if num4 < 0.0 { return Vec::new(); }
        let num5 = mathf::sqrt(num4) + num2;
        if num3 > 0.0 {
            array[0] = 0.0 - vector4.z - num5;
            array[1] = 0.0 - vector4.z + num5;
        } else {
            array[0] = vector4.z - num5;
            array[1] = vector4.z + num5;
        }
        return if array[0] <= 0.0 { vec![hit(ray, array[1])] }
            else if array[1] <= 0.0 { vec![hit(ray, array[0])] }
            else { two(ray, &array) };
    }
    let vector5 = Vector3::new(Vector3::dot(vec, ray.direction), Vector3::dot(vec2, ray.direction), num3);
    let mut num6 = vector4.x * vector4.x + vector4.y * vector4.y - num;
    let mut num7 = vector4.x * vector5.x + vector4.y * vector5.y;
    let num8 = vector5.x * vector5.x + vector5.y * vector5.y;
    let mut num9 = num7 * num7 - num6 * num8;
    if num9 < 0.0 { return Vec::new(); }
    let mut num10 = 0usize;
    if num9 > 1e-6 {
        let num11 = mathf::sqrt(num9);
        let num12 = 1.0 / num8;
        let mut num13 = (0.0 - num7 - num11) * num12;
        let mut f = vector4.z + num13 * vector5.z;
        if mathf::abs(f) <= num2 { array[num10] = num13; num10 += 1; }
        num13 = (0.0 - num7 + num11) * num12;
        f = vector4.z + num13 * vector5.z;
        if mathf::abs(f) <= num2 { array[num10] = num13; num10 += 1; }
        if num10 == 2 { return two(ray, &array); }
    } else {
        let num13 = (0.0 - num7) / num8;
        let f = vector4.z + num13 * vector5.z;
        if mathf::abs(f) <= num2 {
            array[0] = num13;
            // the C# sets only the point of this single hit (distance stays 0)
            return vec![CastHit { point: ray.origin + ray.direction * array[0], distance: 0.0 }];
        }
    }
    // lower cap
    let num14 = vector4.z + num2;
    num7 += num14 * vector5.z;
    num6 += num14 * num14;
    num9 = num7 * num7 - num6;
    if num9 > 1e-6 {
        let num11 = mathf::sqrt(num9);
        let mut num13 = 0.0 - num7 - num11;
        let mut f = vector4.z + num13 * vector5.z;
        if f <= 0.0 - num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
        num13 = 0.0 - num7 + num11;
        f = vector4.z + num13 * vector5.z;
        if f <= 0.0 - num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
    } else if mathf::abs(num9) <= 1e-6 {
        let num13 = 0.0 - num7;
        let f = vector4.z + num13 * vector5.z;
        if f <= 0.0 - num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
    }
    // upper cap
    num7 -= 2.0 * num2 * vector5.z;
    num6 -= 4.0 * num2 * vector4.z;
    num9 = num7 * num7 - num6;
    if num9 > 1e-6 {
        let num11 = mathf::sqrt(num9);
        let mut num13 = 0.0 - num7 - num11;
        let mut f = vector4.z + num13 * vector5.z;
        if f >= num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
        num13 = 0.0 - num7 + num11;
        f = vector4.z + num13 * vector5.z;
        if f >= num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
    } else if mathf::abs(num9) <= 1e-6 {
        let num13 = 0.0 - num7;
        let f = vector4.z + num13 * vector5.z;
        if f >= num2 {
            array[num10] = num13; num10 += 1;
            if num10 == 2 { return sorted_two(ray, &mut array); }
        }
    }
    (0..num10).map(|i| hit(ray, array[i])).collect()
}

/// `Utility.ProjectPointLine`: the point of the segment `lineStart..lineEnd` nearest to `point`.
pub fn project_point_line(point: Vector3, line_start: Vector3, line_end: Vector3) -> Vector3 {
    let rhs = point - line_start;
    let vector = line_end - line_start;
    let magnitude = vector.magnitude();
    let mut vector2 = vector;
    if magnitude > 1e-6 { vector2 = vector2 / magnitude; }
    let num = mathf::clamp(Vector3::dot(vector2, rhs), 0.0, magnitude);
    line_start + vector2 * num
}
/// `Utility.DistancePointLine`.
pub fn distance_point_line(point: Vector3, line_start: Vector3, line_end: Vector3) -> f32 {
    (project_point_line(point, line_start, line_end) - point).magnitude()
}

#[cfg(test)]
mod tests {
    use super::*;
    fn cap_y() -> CapsuleDef { CapsuleDef { center: Vector3::ZERO, radius: 0.5, height: 2.0, direction: 1 } }
    fn close(a: f32, b: f32) -> bool { (a - b).abs() < 1e-5 }

    #[test]
    fn side_hit_gives_two_points_on_the_cylinder() {
        let ray = Ray { origin: Vector3::new(5.0, 0.0, 0.0), direction: Vector3::new(-1.0, 0.0, 0.0) };
        let h = capsule_cast_all(&ray, &cap_y(), Vector3::ZERO, Quaternion::IDENTITY);
        assert_eq!(h.len(), 2);
        assert!(close(h[0].distance, 4.5) && close(h[1].distance, 5.5), "{h:?}");
        assert!(close(h[0].point.x, 0.5) && close(h[1].point.x, -0.5));
    }
    #[test]
    fn miss_beside_and_above() {
        let c = cap_y();
        let r = Ray { origin: Vector3::new(5.0, 0.0, 0.8), direction: Vector3::new(-1.0, 0.0, 0.0) };
        assert!(capsule_cast_all(&r, &c, Vector3::ZERO, Quaternion::IDENTITY).is_empty());
        let r = Ray { origin: Vector3::new(5.0, 1.6, 0.0), direction: Vector3::new(-1.0, 0.0, 0.0) };
        assert!(capsule_cast_all(&r, &c, Vector3::ZERO, Quaternion::IDENTITY).is_empty());
    }
    #[test]
    fn cap_hit_from_above_is_the_sphere_cap() {
        // along the axis: |dot| >= 0.999999 branch; half cylinder = 0.5, so the entry is 1.0 above the centre (cap top)
        let ray = Ray { origin: Vector3::new(0.0, 5.0, 0.0), direction: Vector3::new(0.0, -1.0, 0.0) };
        let h = capsule_cast_all(&ray, &cap_y(), Vector3::ZERO, Quaternion::IDENTITY);
        assert_eq!(h.len(), 2);
        assert!(close(h[0].distance, 4.0) && close(h[1].distance, 6.0), "{h:?}");
    }
    #[test]
    fn oblique_cap_hit() {
        // enters through the upper cap (y > 0.5), leaves through the side
        let ray = Ray { origin: Vector3::new(2.0, 1.2, 0.0), direction: Vector3::new(-1.0, -0.2, 0.0).normalized() };
        let h = capsule_cast_all(&ray, &cap_y(), Vector3::ZERO, Quaternion::IDENTITY);
        assert_eq!(h.len(), 2, "{h:?}");
        for x in &h { // both points lie on the capsule surface
            let y = mathf::clamp(x.point.y, -0.5, 0.5);
            let d = (Vector3::new(x.point.x, x.point.y - y, x.point.z)).magnitude();
            assert!(close(d, 0.5), "{x:?} {d}");
        }
    }
    #[test]
    fn rotated_and_offset_capsule() {
        let c = CapsuleDef { center: Vector3::new(0.0, 1.0, 0.0), radius: 0.25, height: 1.0, direction: 0 };
        // direction 0 = Vector3.left; rotate 90 degrees about Y so the axis lies along z
        let rot = Quaternion::euler(0.0, 90.0, 0.0);
        let pos = Vector3::new(1.0, 0.0, 0.0);
        let ray = Ray { origin: Vector3::new(1.0, 1.0, 5.0), direction: Vector3::new(0.0, 0.0, -1.0) };
        let h = capsule_cast_all(&ray, &c, pos, rot);
        // the axis is (rot * left); the ray runs along it through the centre: |dot| = 1 branch, both ends at half-height 0.5
        assert_eq!(h.len(), 2, "{h:?}");
        assert!(close(h[1].distance - h[0].distance, 1.0), "{h:?}");
    }
    #[test]
    fn sphere_and_line_distance() {
        let r = Ray { origin: Vector3::new(0.0, 0.0, 5.0), direction: Vector3::new(0.0, 0.0, -1.0) };
        let h = sphere_cast_all(&r, Vector3::ZERO, 1.0);
        assert_eq!(h.len(), 2);
        assert!(close(h[0].z, 1.0) && close(h[1].z, -1.0));
        assert!(close(distance_point_line(Vector3::new(1.0, 0.0, 3.0), Vector3::ZERO, Vector3::new(0.0, 0.0, 10.0)), 1.0));
        // beyond the segment end: clamped to the end point
        assert!(close(distance_point_line(Vector3::new(0.0, 0.0, 14.0), Vector3::ZERO, Vector3::new(0.0, 0.0, 10.0)), 4.0));
    }
}
