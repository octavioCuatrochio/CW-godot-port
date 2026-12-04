//! `TerrainData` heightmap. Ported from `UnityLoader.References.cs` `BuildTerrainData` (heightmap part only: the splat,
//! detail and tree data are rendering-only).
use crate::jv;
use cw_math::Vector3;
use serde_json::Value;

#[derive(Clone, Debug)]
pub struct TerrainData {
    pub name: String,
    /// `heightmapWidth` / `heightmapHeight` (`m_Heightmap.m_Width/m_Height`).
    pub width: i32,
    pub height: i32,
    /// `heightmapScale` (`m_Heightmap.m_Scale`, Unity space: not mirrored).
    pub scale: Vector3,
    /// `m_Heights[z, x]` as `heights[z * width + x]` (short / 32766f).
    pub heights: Vec<f32>,
}
impl TerrainData {
    /// `m_Heights[z, x]`.
    pub fn h(&self, z: i32, x: i32) -> f32 { self.heights[(z * self.width + x) as usize] }
    /// `UnityLoader.BuildTerrainData` (class 156 object `data`).
    pub fn build(d: &Value) -> Option<Self> {
        let hm = d.get("m_Heightmap")?;
        let (w, h) = (jv::i(hm, "m_Width", 0), jv::i(hm, "m_Height", 0));
        let scale = jv::v3(hm.get("m_Scale")?);
        let hex = jv::s(hm, "m_Heights").unwrap_or("").as_bytes();
        let mut heights = vec![0f32; (w.max(0) as usize) * (h.max(0) as usize)];
        let hv = |c: u8| -> u8 { match c { b'0'..=b'9' => c - b'0', b'a'..=b'f' => c - b'a' + 10, b'A'..=b'F' => c - b'A' + 10, _ => 0 } };
        let byte = |p: usize| -> u8 { (hv(hex[p]) << 4) | hv(hex[p + 1]) };
        let mut i: i64 = 0;
        while i < (w as i64) * (h as i64) && ((i + 1) * 4) as usize <= hex.len() {
            let ip = (i * 4) as usize;
            let s = (byte(ip) as u16 | ((byte(ip + 2) as u16) << 8)) as i16;
            // serialized Heightmap is x-major (index = x * height + z); m_Heights is [z, x]
            let (z, x) = (i % h as i64, i / h as i64);
            heights[(z * w as i64 + x) as usize] = s as f32 / 32766f32;
            i += 1;
        }
        Some(Self { name: jv::s(d, "m_Name").unwrap_or("").to_string(), width: w, height: h, scale, heights })
    }
}
