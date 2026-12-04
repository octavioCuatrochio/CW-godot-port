//! Mesh vertices / triangles as the port's `Mesh.m_Vertices` / `m_SubMeshes`.
//! Ported from `CW_Godot/src/Port/Render/SceneVisuals.Meshes.cs` `LoadMeshInner` (the converted-glb branch), reading the
//! `.glb` directly with the `gltf` crate instead of Godot's `GltfDocument`.
//!
//! What the C# does: Godot's glTF importer builds one `MeshInstance3D` per glTF node with a mesh (scene tree order); a Unity
//! mesh with N submeshes is N `SubMesh_i` nodes. With more than one `SubMesh_*` node they are merged in `i` order; otherwise
//! the first `MeshInstance3D`'s mesh is used. Per surface: vertices appended (`m_Vertices`, a plain copy of the glb
//! POSITION, already x-mirrored by `GlbWriter`), triangles `tri[i]=idx[i]+base, tri[i+1]=idx[i+2]+base, tri[i+2]=idx[i+1]+base`
//! where `idx` is the Godot surface's index array.
//!
//! ASSUMPTION (verify against the oracle's triangle hashes): Godot's glTF importer swaps indices 1 and 2 of every triangle
//! on import (glTF CCW -> Godot CW; `GLTFDocument::_parse_meshes`). `LoadMeshInner` then swaps them back, so the net
//! triangle order equals the glb's raw index order. [`GODOT_GLTF_SWAPS_WINDING`] encodes this; flip it if the oracle disagrees.
use cw_math::Vector3;
use std::path::Path;

pub const GODOT_GLTF_SWAPS_WINDING: bool = true;
/// `RenderingServer.MaxMeshSurfaces` (Godot caps a mesh at 256 surfaces; `LoadMeshInner` stops adding beyond it).
pub const MAX_MESH_SURFACES: usize = 256;

#[derive(Clone, Debug, Default)]
pub struct MeshData {
    /// `Mesh.m_Vertices`.
    pub vertices: Vec<Vector3>,
    /// `Mesh.m_SubMeshes`: one triangle index list per surface.
    pub sub_meshes: Vec<Vec<i32>>,
}

struct Surface { positions: Vec<[f32; 3]>, indices: Vec<u32> }

fn node_meshes(node: gltf::Node, blob: &Option<Vec<u8>>, out: &mut Vec<(String, Vec<Surface>)>) {
    if let Some(m) = node.mesh() {
        let mut surfs = Vec::new();
        for prim in m.primitives() {
            let reader = prim.reader(|b| match b.source() { gltf::buffer::Source::Bin => blob.as_deref(), _ => None });
            let Some(pos) = reader.read_positions() else { continue };
            #[allow(unused_mut)]
            let mut positions: Vec<[f32; 3]> = pos.collect();
            let indices: Vec<u32> = match reader.read_indices() {
                Some(i) => i.into_u32().collect(),
                None => (0..positions.len() as u32).collect(),
            };
            // the dedicated Godot server imports with IMPORT_FLAG_FORCE_DISABLE_MESH_COMPRESSION: the glb's positions as they are
            // (`godot_import_positions` is what the compressed import did; kept for comparing with an older oracle)
            if std::env::var("CW_GODOT_MESH_COMPRESSION").as_deref() == Ok("1") {
                let normals: Option<Vec<[f32; 3]>> = reader.read_normals().map(|n| n.collect());
                let tangents: Option<Vec<[f32; 4]>> = reader.read_tangents().map(|t| t.collect());
                let skinned = reader.read_joints(0).is_some() || reader.read_joints(1).is_some();
                let morphs = prim.morph_targets().len() > 0;
                godot_import_positions(&mut positions, &indices, normals.as_deref(), tangents.as_deref(), skinned || morphs);
            }
            surfs.push(Surface { positions, indices });
        }
        out.push((node.name().unwrap_or("").to_string(), surfs));
    }
    for c in node.children() { node_meshes(c, blob, out); }
}

/// What Godot's runtime glTF import (`GLTFDocument::_parse_meshes`, no import flags) and `Mesh.SurfaceGetArrays` do to the
/// positions of one primitive: with `RSE::ARRAY_FLAG_COMPRESS_ATTRIBUTES` kept (POSITION and NORMAL present, no morph targets
/// or joints, not flat in z, and, when TANGENT is present, every tangent perpendicular to its normal within 1e-4) the
/// surface stores each position as 16 bits per axis over the surface AABB (`RenderingServer::_surface_set_data`:
/// `(uint16_t)CLAMP(((p - aabb.position) / aabb.size) * 65535, 0, 65535)`, the AABB of the used vertices with its size at
/// least `SMALL_VEC3`) and reads it back as `Vector3(float(q) / 65535.0, ...) * aabb.size + aabb.position`
/// (`_get_array_from_surface`). Only the vertices the indices use are imported (`indices_mapping`); the others are left as
/// they are (no triangle refers to them).
fn godot_import_positions(positions: &mut [[f32; 3]], indices: &[u32], normals: Option<&[[f32; 3]]>, tangents: Option<&[[f32; 4]]>, skinned_or_morphed: bool) {
    let Some(normals) = normals else { return };
    if skinned_or_morphed { return; }
    let mut used = vec![false; positions.len()];
    for &i in indices { if let Some(u) = used.get_mut(i as usize) { *u = true; } }
    let used_ix: Vec<usize> = (0..positions.len()).filter(|&i| used[i]).collect();
    if used_ix.is_empty() { return; }
    // `Math::is_zero_approx(z)` for every vertex: a 2D mesh is not compressed
    const CMP_EPSILON: f32 = 0.00001;
    if used_ix.iter().all(|&i| positions[i][2].abs() < CMP_EPSILON) { return; }
    if let Some(t) = tangents {
        for &i in &used_ix {
            let (tv, nv) = (t.get(i).copied().unwrap_or([0.0; 4]), normals.get(i).copied().unwrap_or([0.0; 3]));
            let d = tv[0] * nv[0] + tv[1] * nv[1] + tv[2] * nv[2];
            if d.abs() > 0.0001 { return; }
        }
    }
    // _compute_aabb_from_points (MIN / MAX per axis), size = max - min, then size.max(SMALL_VEC3)
    let (mut mn, mut mx) = (positions[used_ix[0]], positions[used_ix[0]]);
    for &i in &used_ix[1..] {
        for a in 0..3 {
            let v = positions[i][a];
            mn[a] = if mn[a] < v { mn[a] } else { v };
            mx[a] = if mx[a] > v { mx[a] } else { v };
        }
    }
    let mut size = [0.0f32; 3];
    for a in 0..3 { let s = mx[a] - mn[a]; size[a] = if s > CMP_EPSILON { s } else { CMP_EPSILON }; }
    for &i in &used_ix {
        for a in 0..3 {
            let pos = (positions[i][a] - mn[a]) / size[a];
            let x = pos * 65535.0f32;
            let q = if x < 0.0 { 0u16 } else if x > 65535.0 { 65535u16 } else { x as u16 };
            let dec = ((q as f64) / 65535.0) as f32;
            positions[i][a] = dec * size[a] + mn[a];
        }
    }
}

/// `SceneVisuals.LoadMeshInner` for a converted glb. Returns an empty mesh when the file cannot be read (the C# keeps the
/// `Mesh` object, with empty arrays, when the file is missing).
pub fn load_glb(path: &Path) -> MeshData {
    let Ok(bytes) = std::fs::read(path) else { return MeshData::default() };
    let Ok(g) = gltf::Gltf::from_slice(&bytes) else { return MeshData::default() };
    let blob = g.blob.clone();
    let mut instances: Vec<(String, Vec<Surface>)> = Vec::new();
    let scene = g.default_scene().or_else(|| g.scenes().next());
    if let Some(sc) = scene { for n in sc.nodes() { node_meshes(n, &blob, &mut instances); } }
    // `mis`: MeshInstance3D with an ArrayMesh. `subNodes`: those named SubMesh_*, ordered by the integer suffix (0 when unparsable).
    let sub_idx: Vec<usize> = {
        let mut v: Vec<(usize, i32)> = instances.iter().enumerate().filter(|(_, (n, _))| n.starts_with("SubMesh_"))
            .map(|(i, (n, _))| (i, n[8..].parse::<i32>().unwrap_or(0))).collect();
        v.sort_by_key(|&(_, k)| k); // stable, like LINQ OrderBy
        v.into_iter().map(|(i, _)| i).collect()
    };
    let chosen: Vec<&Surface> = if sub_idx.len() > 1 {
        let mut s = Vec::new();
        for i in sub_idx { for sf in &instances[i].1 { if s.len() < MAX_MESH_SURFACES { s.push(sf); } } }
        s
    } else {
        match instances.first() { Some((_, sfs)) => sfs.iter().collect(), None => return MeshData::default() }
    };
    let mut vertices = Vec::new();
    let mut sub_meshes = Vec::new();
    for sf in chosen {
        let base = vertices.len() as i32;
        vertices.extend(sf.positions.iter().map(|p| Vector3::new(p[0], p[1], p[2])));
        // Godot surface indices: glTF indices with 1 and 2 swapped per triangle (importer), then LoadMeshInner swaps again.
        let mut idx: Vec<i32> = sf.indices.iter().map(|&x| x as i32).collect();
        if GODOT_GLTF_SWAPS_WINDING { let mut k = 0; while k + 2 < idx.len() { idx.swap(k + 1, k + 2); k += 3; } }
        let mut tri = vec![0i32; idx.len()];
        let mut k = 0;
        while k + 2 < idx.len() { tri[k] = idx[k] + base; tri[k + 1] = idx[k + 2] + base; tri[k + 2] = idx[k + 1] + base; k += 3; }
        sub_meshes.push(tri);
    }
    MeshData { vertices, sub_meshes }
}
