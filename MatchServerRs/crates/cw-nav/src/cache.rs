//! A disk cache for baked navmeshes. The bake is deterministic (the same source geometry and settings give the same
//! `NavMeshData`, checked against the Godot oracle on every map), so a mesh can be keyed by a hash of its inputs and
//! reused on the next boot of the same map: interchange takes ~3 s to bake, a cache hit a few ms.
//!
//! File: `<dir>/<key>.navmesh`, little endian: magic `CWNM`, format version, the 128-bit key, the input sizes (checked
//! again on load), then the vertices and polygons. Anything that doesn't read back exactly is a miss.
use crate::bake::{NavMeshData, NavMeshSettings};
use crate::math::{v3, Vec3};
use crate::source_geometry::SourceGeometry;
use std::path::{Path, PathBuf};

const MAGIC: &[u8; 4] = b"CWNM";
/// bump when the bake's output changes for the same inputs (a Recast or parser fix)
const VERSION: u32 = 1;

/// The cache key: two FNV-1a 64 passes with different offsets over the settings (their `Debug` text: f32s print as the
/// shortest round-trip form, so equal values give equal text) and the source geometry's raw bytes.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct CacheKey {
    pub hash: [u64; 2],
    pub vertex_floats: u64,
    pub indices: u64,
}

impl CacheKey {
    pub fn new(settings: &NavMeshSettings, src: &SourceGeometry) -> Self {
        let mut h = [0xcbf2_9ce4_8422_2325u64, 0x8422_2325_cbf2_9ce4u64];
        let mut feed = |bytes: &[u8]| {
            for &b in bytes {
                h[0] = (h[0] ^ b as u64).wrapping_mul(0x0000_0100_0000_01b3);
                h[1] = (h[1] ^ b as u64).wrapping_mul(0x0000_0100_0000_01b3).rotate_left(5);
            }
        };
        feed(&VERSION.to_le_bytes());
        feed(format!("{settings:?}").as_bytes());
        for f in &src.vertices { feed(&f.to_bits().to_le_bytes()); }
        feed(b"|");
        for i in &src.indices { feed(&i.to_le_bytes()); }
        CacheKey { hash: h, vertex_floats: src.vertices.len() as u64, indices: src.indices.len() as u64 }
    }

    pub fn file_name(&self) -> String { format!("{:016x}{:016x}.navmesh", self.hash[0], self.hash[1]) }
    pub fn path(&self, dir: &Path) -> PathBuf { dir.join(self.file_name()) }
}

pub fn encode(key: &CacheKey, mesh: &NavMeshData) -> Vec<u8> {
    let mut b = Vec::with_capacity(48 + mesh.vertices.len() * 12 + mesh.polygons.iter().map(|p| 4 + p.len() * 4).sum::<usize>());
    b.extend_from_slice(MAGIC);
    b.extend_from_slice(&VERSION.to_le_bytes());
    b.extend_from_slice(&key.hash[0].to_le_bytes());
    b.extend_from_slice(&key.hash[1].to_le_bytes());
    b.extend_from_slice(&key.vertex_floats.to_le_bytes());
    b.extend_from_slice(&key.indices.to_le_bytes());
    b.extend_from_slice(&(mesh.vertices.len() as u32).to_le_bytes());
    for p in &mesh.vertices { for f in [p.x, p.y, p.z] { b.extend_from_slice(&f.to_bits().to_le_bytes()); } }
    b.extend_from_slice(&(mesh.polygons.len() as u32).to_le_bytes());
    for poly in &mesh.polygons {
        b.extend_from_slice(&(poly.len() as u32).to_le_bytes());
        for i in poly { b.extend_from_slice(&i.to_le_bytes()); }
    }
    b
}

pub fn decode(key: &CacheKey, b: &[u8]) -> Option<NavMeshData> {
    let mut at = 0usize;
    let mut take = |n: usize| -> Option<&[u8]> { let s = b.get(at..at + n)?; at += n; Some(s) };
    if take(4)? != MAGIC { return None; }
    let u32_ = |s: &[u8]| u32::from_le_bytes(s.try_into().unwrap());
    let u64_ = |s: &[u8]| u64::from_le_bytes(s.try_into().unwrap());
    if u32_(take(4)?) != VERSION { return None; }
    let k = CacheKey { hash: [u64_(take(8)?), u64_(take(8)?)], vertex_floats: u64_(take(8)?), indices: u64_(take(8)?) };
    if k != *key { return None; }
    let nv = u32_(take(4)?) as usize;
    let raw = take(nv.checked_mul(12)?)?;
    let f = |i: usize| f32::from_bits(u32_(&raw[i * 4..i * 4 + 4]));
    let vertices: Vec<Vec3> = (0..nv).map(|i| v3(f(i * 3), f(i * 3 + 1), f(i * 3 + 2))).collect();
    let np = u32_(take(4)?) as usize;
    let mut polygons = Vec::with_capacity(np.min(1 << 22));
    for _ in 0..np {
        let n = u32_(take(4)?) as usize;
        let raw = take(n.checked_mul(4)?)?;
        let poly: Vec<i32> = raw.chunks_exact(4).map(|c| i32::from_le_bytes(c.try_into().unwrap())).collect();
        if poly.iter().any(|&i| i < 0 || i as usize >= nv) { return None; }
        polygons.push(poly);
    }
    if at != b.len() { return None; }
    Some(NavMeshData { vertices, polygons })
}

/// the cached mesh for `key` in `dir`, if a valid one is there
pub fn load(dir: &Path, key: &CacheKey) -> Option<NavMeshData> {
    let bytes = std::fs::read(key.path(dir)).ok()?;
    decode(key, &bytes)
}

/// writes the mesh (to a temp file, then renamed, so a reader never sees half a file)
pub fn store(dir: &Path, key: &CacheKey, mesh: &NavMeshData) -> std::io::Result<()> {
    std::fs::create_dir_all(dir)?;
    let path = key.path(dir);
    let tmp = path.with_extension(format!("tmp{}", std::process::id()));
    std::fs::write(&tmp, encode(key, mesh))?;
    std::fs::rename(&tmp, &path)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn src(seed: f32) -> SourceGeometry {
        let mut s = SourceGeometry::default();
        s.vertices = vec![0.0, 0.0, 0.0, 1.0, 0.0, seed, 0.0, 0.0, 1.0];
        s.indices = vec![0, 1, 2];
        s
    }

    #[test]
    fn round_trip_and_key_checks() {
        let settings = NavMeshSettings::default();
        let key = CacheKey::new(&settings, &src(0.0));
        let mesh = NavMeshData { vertices: vec![v3(0.0, 1.5, -2.25), v3(1.0, 0.0, 0.0), v3(0.0, 0.0, 1.0)], polygons: vec![vec![0, 1, 2], vec![2, 1, 0]] };
        let b = encode(&key, &mesh);
        assert_eq!(decode(&key, &b), Some(mesh.clone()));
        // a different input (one coordinate, or a setting) is another key, and the file doesn't load for it
        let other = CacheKey::new(&settings, &src(1e-7));
        assert_ne!(other, key);
        assert_eq!(decode(&other, &b), None);
        let mut s2 = settings.clone(); s2.cell_size += 0.01;
        assert_ne!(CacheKey::new(&s2, &src(0.0)), key);
        // truncated or padded files are misses
        assert_eq!(decode(&key, &b[..b.len() - 1]), None);
        let mut long = b.clone(); long.push(0);
        assert_eq!(decode(&key, &long), None);
        // through the disk
        let dir = std::env::temp_dir().join(format!("cw-nav-cache-test-{}", std::process::id()));
        store(&dir, &key, &mesh).unwrap();
        assert_eq!(load(&dir, &key), Some(mesh));
        let _ = std::fs::remove_dir_all(&dir);
    }
}
