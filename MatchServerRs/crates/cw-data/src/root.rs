//! Converted-root resolution, `guid_index.json` and `converted://` paths.
//! Ported from `CW_Godot/src/Port/Loading/UnityLoader.cs` (`ResolveConvertedRoot`, `ConvertedAbs`, `DataPath`, `Init`'s index merge)
//! and `Launcher/InstallDir.cs` (the lookup rules).
use serde_json::Value;
use std::collections::HashMap;
use std::path::{Path, PathBuf};

/// `UnityLoader.ConvertedScheme`.
pub const CONVERTED_SCHEME: &str = "converted://";

#[derive(Clone, Debug)]
pub struct ConvertedRoot { pub dir: PathBuf }

impl ConvertedRoot {
    /// `UnityLoader.ResolveConvertedRoot`: CW_CONVERTED_ROOT when set and non-empty (taken as is, like the C#); else
    /// `explicit` (the install folder's `converted`, `InstallDir.Converted`) when it holds `data/unity/guid_index.json`; else
    /// the install folder `InstallDir.Suggested` gives on Linux (`~/Games/Contract Wars/converted`) when it holds one.
    /// (The C# also tries `user://converted` of the Godot app; the server has no `user://`.)
    pub fn resolve(explicit: Option<&Path>) -> Option<Self> {
        if let Ok(e) = std::env::var("CW_CONVERTED_ROOT") { if !e.is_empty() { return Some(Self { dir: PathBuf::from(e) }); } }
        let has = |r: &Path| r.join("data/unity/guid_index.json").is_file();
        if let Some(r) = explicit { if has(r) { return Some(Self { dir: r.to_path_buf() }); } }
        if let Ok(home) = std::env::var("HOME") {
            let r = Path::new(&home).join("Games").join("Contract Wars").join("converted");
            if has(&r) { return Some(Self { dir: r }); }
        }
        None
    }
    pub fn at(dir: impl Into<PathBuf>) -> Self { Self { dir: dir.into() } }
    /// `UnityLoader.ConvertedAbs`: `converted://x/y` -> `<root>/x/y`.
    pub fn abs(&self, converted_path: &str) -> PathBuf {
        self.dir.join(converted_path.strip_prefix(CONVERTED_SCHEME).unwrap_or(converted_path))
    }
    pub fn unity_dir(&self) -> PathBuf { self.dir.join("data/unity") }
    pub fn maps_dir(&self) -> PathBuf { self.unity_dir().join("maps") }
    /// `ClientExport.SettingsPath` = "data/project_settings.json".
    pub fn project_settings_path(&self) -> PathBuf { self.dir.join("data/project_settings.json") }
    /// `LevelLoader`'s converted scene: `data/unity/maps/<name>/Scenes/buildplayer-<name>.unity.json`.
    pub fn converted_scene_path(&self, name: &str) -> PathBuf {
        self.maps_dir().join(name).join("Scenes").join(format!("buildplayer-{name}.unity.json"))
    }
    /// `LevelLoader.WebScene`: `data/unity/<web|maps>/<sub>/Scenes/buildplayer-<name>.unity.json` (runtime CDN bundles first,
    /// then maps); subfolders in name order (the C# uses the directory listing order).
    pub fn web_scene_path(&self, name: &str) -> Option<PathBuf> {
        for top in ["web", "maps"] {
            let Ok(rd) = std::fs::read_dir(self.unity_dir().join(top)) else { continue };
            let mut subs: Vec<PathBuf> = rd.filter_map(|e| e.ok()).filter(|e| e.path().is_dir()).map(|e| e.path()).collect();
            subs.sort();
            for sub in subs {
                let p = sub.join("Scenes").join(format!("buildplayer-{name}.unity.json"));
                if p.is_file() { return Some(p); }
            }
        }
        None
    }
    /// The scene file `LevelLoader` loads for `name` from the converted data: the converted path, else a web/maps bundle scene.
    pub fn scene_path(&self, name: &str) -> Option<PathBuf> {
        let c = self.converted_scene_path(name);
        if c.is_file() { Some(c) } else { self.web_scene_path(name) }
    }
}

/// `UnityLoader.s_Index` restricted to the converted index: guid -> entry. Entries' `json` is relative to `data/unity/`
/// (the C# rewrites it to `converted://data/unity/<json>`); `glb` / `res` are already `converted://...`.
pub struct GuidIndex { entries: HashMap<String, Value> }
impl GuidIndex {
    pub fn load(root: &ConvertedRoot) -> Result<Self, String> {
        let p = root.unity_dir().join("guid_index.json");
        let txt = std::fs::read_to_string(&p).map_err(|e| format!("{}: {e}", p.display()))?;
        let v: Value = serde_json::from_str(&txt).map_err(|e| format!("{}: {e}", p.display()))?;
        let mut entries = HashMap::new();
        if let Value::Object(o) = v { for (g, e) in o { entries.insert(g, e); } }
        Ok(Self { entries })
    }
    /// `UnityLoader.IndexEntry`.
    pub fn entry(&self, guid: &str) -> Option<&Value> { self.entries.get(guid) }
    pub fn len(&self) -> usize { self.entries.len() }
    pub fn is_empty(&self) -> bool { self.entries.is_empty() }
    /// The data file of an entry's `json` (`UnityLoader.DataPath` of the merged `converted://data/unity/<json>`).
    pub fn json_path(root: &ConvertedRoot, entry: &Value) -> Option<PathBuf> {
        let j = entry.get("json")?.as_str()?;
        Some(root.unity_dir().join(j))
    }
}
