//! Source geometry for the bake: Godot's `NavigationMeshSourceGeometryData3D` and the static-collider parser
//! (`StaticBody3D::navmesh_parse_source_geometry`), for what `BotNav.Bake` uses: `ParsedGeometryType =
//! StaticColliders`, `SourceGeometryMode = RootNodeChildren`, `CollisionMask = PhysicsUtility.physics_layers`.
//!
//! Input is a flat list of static colliders in tree order (the walk over the root node's children is the
//! caller's: `NavMeshGenerator3D::generator_parse_geometry_node` visits the root then its children depth first and
//! hands every node to the parsers; only `StaticBody3D` nodes produce geometry).
//!
//! Sources: scene/3d/physics/static_body_3d.cpp, scene/resources/3d/navigation_mesh_source_geometry_data_3d.cpp,
//! scene/resources/3d/primitive_meshes.cpp (BoxMesh / CapsuleMesh / SphereMesh `create_mesh_array`),
//! modules/navigation_3d/3d/nav_mesh_generator_3d.cpp (`generator_parse_source_geometry_data`).

use crate::math::{v3, Aabb, Transform3D, Vec3};
use std::f64::consts::{PI, TAU};

/// One collision shape of a static body (a `Shape3D` under a shape owner).
#[derive(Clone, Debug)]
pub enum Shape {
    /// `BoxShape3D` (`size`).
    Box { size: Vec3 },
    /// `SphereShape3D` (`radius`).
    Sphere { radius: f32 },
    /// `CapsuleShape3D` (`radius`, total `height` including the caps).
    Capsule { radius: f32, height: f32 },
    /// `ConcavePolygonShape3D::get_faces()`: triangle soup, 3 points per face, in the shape's local space.
    ConcaveFaces(Vec<Vec3>),
    /// `ConvexPolygonShape3D` after Godot's `ConvexHullComputer::convex_hull` + the fan triangulation of
    /// `navmesh_parse_source_geometry` (3 points per face). The hull itself is not ported (see lib.rs open points):
    /// the caller supplies the hull's triangles.
    ConvexHullFaces(Vec<Vec3>),
    /// `HeightMapShape3D`: `map_width` x `map_depth` heights (`get_map_data()`, row-major, `real_t`).
    HeightMap { width: i32, depth: i32, data: Vec<f32> },
}

/// `shape_owner` + its shape: the owner's transform relative to the body and whether the owner is disabled.
#[derive(Clone, Debug)]
pub struct ColliderShape {
    /// `static_body->shape_owner_get_transform(shape_owner)`.
    pub owner_transform: Transform3D,
    /// `static_body->is_shape_owner_disabled(shape_owner)`.
    pub disabled: bool,
    pub shape: Shape,
}

/// A `StaticBody3D`.
#[derive(Clone, Debug)]
pub struct StaticCollider {
    /// `static_body->get_global_transform()`.
    pub global_transform: Transform3D,
    /// `static_body->get_collision_layer()`.
    pub collision_layer: u32,
    /// shapes of every shape owner, in shape-owner id order.
    pub shapes: Vec<ColliderShape>,
}

/// `NavigationMeshSourceGeometryData3D` (vertices as xyz triplets, triangle indices).
#[derive(Clone, Debug, Default)]
pub struct SourceGeometry {
    pub vertices: Vec<f32>,
    pub indices: Vec<i32>,
    /// `root_node_transform` = `root->get_global_transform().affine_inverse()` (identity if the root isn't a Node3D).
    pub root_node_transform: Option<Transform3D>,
}

impl SourceGeometry {
    fn root(&self) -> Transform3D {
        self.root_node_transform.unwrap_or(Transform3D::IDENTITY)
    }

    /// `NavigationMeshSourceGeometryData3D::has_data`.
    pub fn has_data(&self) -> bool {
        !self.vertices.is_empty() && !self.indices.is_empty()
    }

    fn add_vertex(&mut self, p: Vec3) {
        self.vertices.push(p.x);
        self.vertices.push(p.y);
        self.vertices.push(p.z);
    }

    /// `_add_mesh_array` through `add_mesh_array(arr, xform)` (`root_node_transform * xform`).
    pub fn add_mesh_array(&mut self, verts: &[Vec3], indices: &[i32], xform: &Transform3D) {
        let xform = self.root().mul(xform);
        if verts.is_empty() || indices.is_empty() {
            return; // ERR_FAIL_COND
        }
        let face_count = indices.len() / 3;
        let current_vertex_count = (self.vertices.len() / 3) as i32;
        for v in verts {
            self.add_vertex(xform.xform(*v));
        }
        for j in 0..face_count {
            // CCW
            self.indices.push(current_vertex_count + indices[j * 3]);
            self.indices.push(current_vertex_count + indices[j * 3 + 2]);
            self.indices.push(current_vertex_count + indices[j * 3 + 1]);
        }
    }

    /// `_add_faces` through `add_faces(faces, xform)`.
    pub fn add_faces(&mut self, faces: &[Vec3], xform: &Transform3D) {
        let xform = self.root().mul(xform);
        if faces.is_empty() || faces.len() % 3 != 0 {
            return; // ERR_FAIL_COND
        }
        let face_count = faces.len() / 3;
        let current_vertex_count = (self.vertices.len() / 3) as i32;
        for j in 0..face_count {
            self.add_vertex(xform.xform(faces[j * 3]));
            self.add_vertex(xform.xform(faces[j * 3 + 1]));
            self.add_vertex(xform.xform(faces[j * 3 + 2]));
            let j = j as i32;
            self.indices.push(current_vertex_count + (j * 3));
            self.indices.push(current_vertex_count + (j * 3 + 2));
            self.indices.push(current_vertex_count + (j * 3 + 1));
        }
    }

    /// `NavigationMeshSourceGeometryData3D::get_bounds`.
    pub fn get_bounds(&self) -> Aabb {
        let mut bounds = Aabb::default();
        let mut first = true;
        for i in 0..self.vertices.len() / 3 {
            let v = v3(self.vertices[i * 3], self.vertices[i * 3 + 1], self.vertices[i * 3 + 2]);
            if first {
                first = false;
                bounds.position = v;
            } else {
                bounds.expand_to(v);
            }
        }
        bounds
    }
}

/// `StaticBody3D::navmesh_parse_source_geometry` for `PARSED_GEOMETRY_STATIC_COLLIDERS` (and the root transform from
/// `generator_parse_source_geometry_data`). `collision_mask` is `NavigationMesh::collision_mask`.
pub fn parse_static_colliders(
    colliders: &[StaticCollider],
    collision_mask: u32,
    root_node_transform: Option<Transform3D>,
) -> SourceGeometry {
    let mut data = SourceGeometry { root_node_transform, ..Default::default() };
    for body in colliders {
        if body.collision_layer & collision_mask == 0 {
            continue;
        }
        for cs in &body.shapes {
            if cs.disabled {
                continue;
            }
            let transform = body.global_transform.mul(&cs.owner_transform);
            match &cs.shape {
                Shape::Box { size } => {
                    let (v, i) = box_mesh_array(*size);
                    data.add_mesh_array(&v, &i, &transform);
                }
                Shape::Capsule { radius, height } => {
                    let (v, i) = capsule_mesh_array(*radius, *height, 64, 8);
                    data.add_mesh_array(&v, &i, &transform);
                }
                Shape::Sphere { radius } => {
                    // SphereMesh::create_mesh_array(arr, radius, radius * 2.0): `radius * 2.0` is a double
                    // narrowed to the float parameter.
                    let (v, i) = sphere_mesh_array(*radius, (*radius as f64 * 2.0) as f32, 64, 32, false);
                    data.add_mesh_array(&v, &i, &transform);
                }
                Shape::ConcaveFaces(faces) | Shape::ConvexHullFaces(faces) => {
                    data.add_faces(faces, &transform);
                }
                Shape::HeightMap { width, depth, data: map_data } => {
                    let heightmap_depth = *depth;
                    let heightmap_width = *width;
                    if heightmap_depth >= 2 && heightmap_width >= 2 {
                        let gx = (heightmap_width - 1) as f32;
                        let gy = (heightmap_depth - 1) as f32;
                        let start = v3(gx, 0.0, gy) * -0.5;
                        let mut va: Vec<Vec3> = Vec::with_capacity(((heightmap_depth - 1) * (heightmap_width - 1) * 6) as usize);
                        let hw = heightmap_width as usize;
                        for d in 0..(heightmap_depth - 1) as usize {
                            for w in 0..(heightmap_width - 1) as usize {
                                let (wf, df) = (w as f32, d as f32);
                                let (w1, d1) = ((w + 1) as f32, (d + 1) as f32);
                                va.push(start + v3(wf, map_data[hw * d + w], df));
                                va.push(start + v3(w1, map_data[hw * d + w + 1], df));
                                va.push(start + v3(wf, map_data[hw * d + hw + w], d1));
                                va.push(start + v3(w1, map_data[hw * d + w + 1], df));
                                va.push(start + v3(w1, map_data[hw * d + hw + w + 1], d1));
                                va.push(start + v3(wf, map_data[hw * d + hw + w], d1));
                            }
                        }
                        if !va.is_empty() {
                            data.add_faces(&va, &transform);
                        }
                    }
                }
            }
        }
    }
    data
}

/// `BoxMesh::create_mesh_array(arr, size)` with the default subdivisions (0), positions and indices only.
/// scene/resources/3d/primitive_meshes.cpp.
pub fn box_mesh_array(size: Vec3) -> (Vec<Vec3>, Vec<i32>) {
    let (subdivide_w, subdivide_h, subdivide_d) = (0i32, 0i32, 0i32);
    let start_pos = size * -0.5;
    let mut points: Vec<Vec3> = Vec::new();
    let mut indices: Vec<i32> = Vec::new();
    let mut point: i32 = 0;

    // `x += size.x / (subdivide_w + 1.0)`: float += double, rounded back to float.
    fn step(v: f32, size: f32, sub: i32) -> f32 {
        ((v as f64) + (size as f64 / (sub as f64 + 1.0))) as f32
    }
    fn quad(indices: &mut Vec<i32>, prevrow: i32, thisrow: i32, i: i32) {
        let i2 = i * 2;
        // first face of the pair (even points)
        indices.push(prevrow + i2 - 2);
        indices.push(prevrow + i2);
        indices.push(thisrow + i2 - 2);
        indices.push(prevrow + i2);
        indices.push(thisrow + i2);
        indices.push(thisrow + i2 - 2);
        // second face (odd points)
        indices.push(prevrow + i2 - 1);
        indices.push(prevrow + i2 + 1);
        indices.push(thisrow + i2 - 1);
        indices.push(prevrow + i2 + 1);
        indices.push(thisrow + i2 + 1);
        indices.push(thisrow + i2 - 1);
    }

    // front + back
    let mut y = start_pos.y;
    let mut thisrow = point;
    let mut prevrow = 0;
    for j in 0..=(subdivide_h + 1) {
        let mut x = start_pos.x;
        for i in 0..=(subdivide_w + 1) {
            // front
            points.push(v3(x, -y, -start_pos.z)); // double negative on the Z!
            point += 1;
            // back
            points.push(v3(-x, -y, start_pos.z));
            point += 1;
            if i > 0 && j > 0 {
                quad(&mut indices, prevrow, thisrow, i);
            }
            x = step(x, size.x, subdivide_w);
        }
        y = step(y, size.y, subdivide_h);
        prevrow = thisrow;
        thisrow = point;
    }

    // left + right
    let mut y = start_pos.y;
    thisrow = point;
    prevrow = 0;
    for j in 0..=(subdivide_h + 1) {
        let mut z = start_pos.z;
        for i in 0..=(subdivide_d + 1) {
            // right
            points.push(v3(-start_pos.x, -y, -z));
            point += 1;
            // left
            points.push(v3(start_pos.x, -y, z));
            point += 1;
            if i > 0 && j > 0 {
                quad(&mut indices, prevrow, thisrow, i);
            }
            z = step(z, size.z, subdivide_d);
        }
        y = step(y, size.y, subdivide_h);
        prevrow = thisrow;
        thisrow = point;
    }

    // top + bottom
    let mut z = start_pos.z;
    thisrow = point;
    prevrow = 0;
    for j in 0..=(subdivide_d + 1) {
        let mut x = start_pos.x;
        for i in 0..=(subdivide_w + 1) {
            // top
            points.push(v3(-x, -start_pos.y, -z));
            point += 1;
            // bottom
            points.push(v3(x, start_pos.y, -z));
            point += 1;
            if i > 0 && j > 0 {
                quad(&mut indices, prevrow, thisrow, i);
            }
            x = step(x, size.x, subdivide_w);
        }
        z = step(z, size.z, subdivide_d);
        prevrow = thisrow;
        thisrow = point;
    }
    (points, indices)
}

/// `CapsuleMesh::create_mesh_array(arr, radius, height, radial_segments, rings)`, positions and indices only.
/// The C++ mixes `float` and `double` (`Math::PI`, `Math::TAU`, `0.5`); every double subexpression is kept.
pub fn capsule_mesh_array(radius: f32, height: f32, radial_segments: i32, rings: i32) -> (Vec<Vec3>, Vec<i32>) {
    let mut points: Vec<Vec3> = Vec::new();
    let mut indices: Vec<i32> = Vec::new();
    let mut point: i32 = 0;

    // x = -sin(u * TAU), z = cos(u * TAU), or (0, 1) on the last segment
    let xz = |i: i32| -> (f32, f32) {
        if i == radial_segments {
            (0.0, 1.0)
        } else {
            let mut u = i as f32;
            u /= radial_segments as f32;
            ((-((u as f64 * TAU).sin())) as f32, (u as f64 * TAU).cos() as f32)
        }
    };
    let tri_pair = |indices: &mut Vec<i32>, prevrow: i32, thisrow: i32, i: i32| {
        indices.push(prevrow + i - 1);
        indices.push(prevrow + i);
        indices.push(thisrow + i - 1);
        indices.push(prevrow + i);
        indices.push(thisrow + i);
        indices.push(thisrow + i - 1);
    };

    /* top hemisphere */
    let mut thisrow = 0;
    let mut prevrow = 0;
    for j in 0..=(rings + 1) {
        let mut v = j as f32;
        v /= (rings + 1) as f32;
        let (w, y): (f32, f32) = if j == rings + 1 {
            (1.0, 0.0)
        } else {
            ((0.5 * PI * v as f64).sin() as f32, (0.5 * PI * v as f64).cos() as f32)
        };
        for i in 0..=radial_segments {
            let (x, z) = xz(i);
            let p = v3(x * w, y, -z * w);
            points.push(p * radius + v3(0.0, (0.5 * height as f64 - radius as f64) as f32, 0.0));
            point += 1;
            if i > 0 && j > 0 {
                tri_pair(&mut indices, prevrow, thisrow, i);
            }
        }
        prevrow = thisrow;
        thisrow = point;
    }

    /* cylinder */
    thisrow = point;
    prevrow = 0;
    for j in 0..=(rings + 1) {
        let mut v = j as f32;
        v /= (rings + 1) as f32;
        let mut y = ((height as f64 - 2.0 * radius as f64) * v as f64) as f32;
        y = ((0.5 * height as f64 - radius as f64) - y as f64) as f32;
        for i in 0..=radial_segments {
            let (x, z) = xz(i);
            points.push(v3(x * radius, y, -z * radius));
            point += 1;
            if i > 0 && j > 0 {
                tri_pair(&mut indices, prevrow, thisrow, i);
            }
        }
        prevrow = thisrow;
        thisrow = point;
    }

    /* bottom hemisphere */
    thisrow = point;
    prevrow = 0;
    for j in 0..=(rings + 1) {
        let mut v = j as f32;
        v /= (rings + 1) as f32;
        let (w, y): (f32, f32) = if j == rings + 1 {
            (0.0, -1.0)
        } else {
            ((0.5 * PI * v as f64).cos() as f32, (-((0.5 * PI * v as f64).sin())) as f32)
        };
        for i in 0..=radial_segments {
            let (x, z) = xz(i);
            let p = v3(x * w, y, -z * w);
            points.push(p * radius + v3(0.0, (-0.5 * height as f64 + radius as f64) as f32, 0.0));
            point += 1;
            if i > 0 && j > 0 {
                tri_pair(&mut indices, prevrow, thisrow, i);
            }
        }
        prevrow = thisrow;
        thisrow = point;
    }
    (points, indices)
}

/// `SphereMesh::create_mesh_array(arr, radius, height, radial_segments, rings, is_hemisphere)`, positions and indices.
pub fn sphere_mesh_array(radius: f32, height: f32, radial_segments: i32, rings: i32, is_hemisphere: bool) -> (Vec<Vec3>, Vec<i32>) {
    let mut points: Vec<Vec3> = Vec::new();
    let mut indices: Vec<i32> = Vec::new();
    let mut point: i32 = 0;

    // float scale = height / radius * (is_hemisphere ? 1.0 : 0.5);
    let scale = ((height / radius) as f64 * if is_hemisphere { 1.0 } else { 0.5 }) as f32;

    let mut thisrow = 0;
    let mut prevrow = 0;
    for j in 0..=(rings + 1) {
        let mut v = j as f32;
        v /= (rings + 1) as f32;
        let (w, y): (f32, f32) = if j == rings + 1 {
            (0.0, -1.0)
        } else {
            ((PI * v as f64).sin() as f32, (PI * v as f64).cos() as f32)
        };
        for i in 0..=radial_segments {
            let mut u = i as f32;
            u /= radial_segments as f32;
            let (x, z): (f32, f32) = if i == radial_segments {
                (0.0, 1.0)
            } else {
                ((u as f64 * TAU).sin() as f32, (u as f64 * TAU).cos() as f32)
            };
            if is_hemisphere && y < 0.0 {
                points.push(v3(x * radius * w, 0.0, z * radius * w));
            } else {
                let p = v3(x * w, y * scale, z * w);
                points.push(p * radius);
            }
            point += 1;
            if i > 0 && j > 0 {
                indices.push(prevrow + i - 1);
                indices.push(prevrow + i);
                indices.push(thisrow + i - 1);
                indices.push(prevrow + i);
                indices.push(thisrow + i);
                indices.push(thisrow + i - 1);
            }
        }
        prevrow = thisrow;
        thisrow = point;
    }
    (points, indices)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn box_mesh_has_24_points_12_faces() {
        let (p, i) = box_mesh_array(v3(2.0, 4.0, 6.0));
        assert_eq!(p.len(), 24);
        assert_eq!(i.len(), 36);
        assert!(i.iter().all(|&k| (k as usize) < p.len()));
        // first point: front face, (x, -y, -start.z) = (-1, 2, -3 * -1 ...)
        assert_eq!(p[0], v3(-1.0, 2.0, 3.0));
    }

    #[test]
    fn capsule_and_sphere_counts() {
        let (p, i) = capsule_mesh_array(0.5, 2.0, 64, 8);
        assert_eq!(p.len(), 3 * 10 * 65);
        assert_eq!(i.len(), 3 * 9 * 64 * 6);
        let (p, i) = sphere_mesh_array(1.0, 2.0, 64, 32, false);
        assert_eq!(p.len(), 34 * 65);
        assert_eq!(i.len(), 33 * 64 * 6);
        assert!(i.iter().all(|&k| (k as usize) < p.len()));
    }
}
