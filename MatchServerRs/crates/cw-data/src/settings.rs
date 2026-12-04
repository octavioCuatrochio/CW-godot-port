//! Unity ProjectSettings from the converted mainData: `<root>/data/project_settings.json`.
//! Ported from `CW_Godot/src/Port/Physics/PhysicsBridge.cs` `ProjectSettingsData.Load` (+ `MaskFor`, `IgnoreLayerCollision`,
//! `GetIgnoreLayerCollision`) and `Engine` `LayerMask.NameToLayer`.
use crate::jv;
use crate::root::ConvertedRoot;
use cw_math::Vector3;
use serde_json::Value;

#[derive(Clone, Debug)]
pub struct ProjectSettings {
    /// `ProjectSettingsData.Layers` (32 names, "" = unnamed).
    pub layers: Vec<String>,
    /// `ProjectSettingsData.Tags`.
    pub tags: Vec<String>,
    /// `GameTime.fixedDeltaTime` (time.fixedDeltaTime).
    pub fixed_delta_time: f32,
    /// `GameTime.maximumDeltaTime` (time.maximumDeltaTime).
    pub maximum_delta_time: f32,
    /// `Physics.gravity`.
    pub gravity: Vector3,
    /// `Physics.raycastsHitTriggers` (`(int)p["raycastsHitTriggers"] != 0`).
    pub raycasts_hit_triggers: bool,
    /// `ProjectSettingsData.CollideMatrix`: bit j of row i set = layers i and j collide.
    pub collide_matrix: [u32; 32],
}

impl ProjectSettings {
    pub fn load(root: &ConvertedRoot) -> Result<Self, String> {
        let p = root.project_settings_path();
        let txt = std::fs::read_to_string(&p).map_err(|e| format!("{}: {e}", p.display()))?;
        Self::parse(&txt)
    }
    /// `ProjectSettingsData.Load`.
    pub fn parse(txt: &str) -> Result<Self, String> {
        let d: Value = serde_json::from_str(txt).map_err(|e| e.to_string())?;
        let mut layers = vec![String::new(); 32];
        let la = d.get("layers").and_then(|v| v.as_array()).ok_or("layers")?;
        for i in 0..32 { layers[i] = la.get(i).and_then(|v| v.as_str()).unwrap_or("").to_string(); }
        let tags = d.get("tags").and_then(|v| v.as_array()).ok_or("tags")?.iter().map(|v| v.as_str().unwrap_or("").to_string()).collect();
        let t = d.get("time").ok_or("time")?;
        let p = d.get("physics").ok_or("physics")?;
        let g = p.get("gravity").and_then(|v| v.as_array()).ok_or("gravity")?;
        let gf = |k: usize| g.get(k).map(|v| jv::num(v) as f32).unwrap_or(0.0);
        let m = p.get("layerCollisionMatrix").and_then(|v| v.as_array()).ok_or("layerCollisionMatrix")?;
        let mut collide_matrix = [0u32; 32];
        for i in 0..32 { collide_matrix[i] = m.get(i).map(|v| (jv::num(v) as i64) as u32).unwrap_or(0); }
        Ok(Self {
            layers, tags,
            fixed_delta_time: jv::f(t, "fixedDeltaTime"), maximum_delta_time: jv::f(t, "maximumDeltaTime"),
            gravity: Vector3::new(gf(0), gf(1), gf(2)),
            raycasts_hit_triggers: p.get("raycastsHitTriggers").map(jv::as_int).unwrap_or(0) != 0,
            collide_matrix,
        })
    }
    /// `PhysicsBridge.MaskFor`: the collision mask of a layer (`Mathf.Clamp(layer, 0, 31)`).
    pub fn mask_for(&self, layer: i32) -> u32 { self.collide_matrix[layer.clamp(0, 31) as usize] }
    /// `PhysicsBridge.IgnoreLayerCollision` (the matrix part).
    pub fn ignore_layer_collision(&mut self, l1: usize, l2: usize, ignore: bool) {
        if ignore { self.collide_matrix[l1] &= !(1u32 << l2); self.collide_matrix[l2] &= !(1u32 << l1); }
        else { self.collide_matrix[l1] |= 1u32 << l2; self.collide_matrix[l2] |= 1u32 << l1; }
    }
    /// `PhysicsBridge.GetIgnoreLayerCollision`.
    pub fn get_ignore_layer_collision(&self, l1: usize, l2: usize) -> bool { (self.collide_matrix[l1] >> l2) & 1 == 0 }
    /// `LayerMask.NameToLayer`: the first layer with that name, -1 when none.
    pub fn name_to_layer(&self, name: &str) -> i32 {
        self.layers.iter().position(|l| l == name).map(|i| i as i32).unwrap_or(-1)
    }
    /// `UnityLoader.TagFromJson`: AssetRipper's `unknown_<n>` (n = 20000 + index in the TagManager list) back to the tag name.
    pub fn tag_from_json(&self, t: Option<&str>) -> String {
        let Some(t) = t else { return "Untagged".into() };
        if let Some(rest) = t.strip_prefix("unknown_") {
            if let Ok(n) = rest.parse::<i32>() {
                if n >= 20000 && ((n - 20000) as usize) < self.tags.len() { return self.tags[(n - 20000) as usize].clone(); }
            }
        }
        t.to_string()
    }
}
