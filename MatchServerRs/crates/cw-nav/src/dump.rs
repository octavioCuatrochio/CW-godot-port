//! A stable dump of the baked navigation mesh, to diff against the oracle (the Godot server's
//! `NavigationMesh.GetVertices()` / `GetPolygon(i)`), plus a hash of it.
//!
//! Text format (one item per line, vertices in the mesh's own order, polygons in the mesh's order):
//! ```text
//! navmesh v1
//! vertices <n>
//! v <i> <x bits hex> <y bits hex> <z bits hex> <x> <y> <z>
//! polygons <m>
//! p <i> <index> <index> ...
//! hash <16 hex digits>
//! ```
//! The hash is FNV-1a 64 (offset 14695981039346656037, prime 1099511628211, like `Oracle.cs`'s `Hash`) over the
//! little-endian bytes of: vertex count (i32), every vertex x, y, z (f32), polygon count (i32), then per polygon its
//! index count (i32) and indices (i32).

use crate::bake::NavMeshData;
use std::fmt::Write;

fn fnv(h: &mut u64, bytes: &[u8]) {
    for &b in bytes {
        *h ^= b as u64;
        *h = h.wrapping_mul(1099511628211);
    }
}

/// The hash described in the module docs.
pub fn hash(mesh: &NavMeshData) -> u64 {
    let mut h: u64 = 14695981039346656037;
    fnv(&mut h, &(mesh.vertices.len() as i32).to_le_bytes());
    for v in &mesh.vertices {
        fnv(&mut h, &v.x.to_le_bytes());
        fnv(&mut h, &v.y.to_le_bytes());
        fnv(&mut h, &v.z.to_le_bytes());
    }
    fnv(&mut h, &(mesh.polygons.len() as i32).to_le_bytes());
    for p in &mesh.polygons {
        fnv(&mut h, &(p.len() as i32).to_le_bytes());
        for &i in p {
            fnv(&mut h, &i.to_le_bytes());
        }
    }
    h
}

/// The text dump described in the module docs (ends with the hash line).
pub fn dump(mesh: &NavMeshData) -> String {
    let mut s = String::new();
    s.push_str("navmesh v1\n");
    let _ = writeln!(s, "vertices {}", mesh.vertices.len());
    for (i, v) in mesh.vertices.iter().enumerate() {
        let _ = writeln!(
            s,
            "v {} {:08x} {:08x} {:08x} {} {} {}",
            i,
            v.x.to_bits(),
            v.y.to_bits(),
            v.z.to_bits(),
            v.x,
            v.y,
            v.z
        );
    }
    let _ = writeln!(s, "polygons {}", mesh.polygons.len());
    for (i, p) in mesh.polygons.iter().enumerate() {
        let _ = write!(s, "p {}", i);
        for idx in p {
            let _ = write!(s, " {}", idx);
        }
        s.push('\n');
    }
    let _ = writeln!(s, "hash {:016x}", hash(mesh));
    s
}
