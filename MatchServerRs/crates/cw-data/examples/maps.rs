//! Loads every map under `<converted>/data/unity/maps` as the dedicated server would and prints collider counts.
//! `cargo run --release -p cw-data --example maps -- [--root DIR] [--world OUTDIR] [MAP...]`
//! `--world OUTDIR` writes `OUTDIR/<map>.world.json` (see `cw_data::worlddump`). Skips quietly without converted data.
use cw_data::scene::{Component, Loader};
use cw_data::{worlddump, ConvertedRoot};
use std::collections::BTreeMap;

fn main() {
    let mut args = std::env::args().skip(1);
    let (mut root_arg, mut out, mut only) = (None, None, Vec::new());
    while let Some(a) = args.next() {
        match a.as_str() { "--root" => root_arg = args.next(), "--world" => out = args.next(), m => only.push(m.to_string()) }
    }
    let Some(root) = ConvertedRoot::resolve(root_arg.as_deref().map(std::path::Path::new)) else { println!("no converted data (set CW_CONVERTED_ROOT): skipped"); return };
    let maps_dir = root.maps_dir();
    let Ok(rd) = std::fs::read_dir(&maps_dir) else { println!("{}: not present, skipped", maps_dir.display()); return };
    let mut names: Vec<String> = rd.filter_map(|e| e.ok()).filter(|e| e.path().is_dir()).map(|e| e.file_name().to_string_lossy().into_owned()).collect();
    names.sort();
    for name in names {
        if !only.is_empty() && !only.contains(&name) { continue; }
        if !root.converted_scene_path(&name).is_file() { continue; }
        let t = std::time::Instant::now();
        let mut l = match Loader::new(root.clone()) { Ok(l) => l, Err(e) => { println!("{e}"); return } };
        let loaded = l.load_server_level(&name).expect("load");
        let mut kinds: BTreeMap<&str, usize> = BTreeMap::new();
        let (mut trig, mut tris) = (0usize, 0usize);
        for g in &l.world.gos { for c in &g.comps { if let Component::Collider(c) = c {
            *kinds.entry(c.kind.name()).or_default() += 1; if c.is_trigger { trig += 1; }
        } } }
        let sp = cw_data::objects::spawn_points(&l.world).len();
        let doc = worlddump::world_json(&l.world, &name);
        for c in doc["colliders"].as_array().unwrap() { tris += c["shape"]["tri_count"].as_u64().unwrap_or(0) as usize; }
        println!("{name:<18} scenes={loaded:?} gos={} colliders={:?} triggers={trig} tris={tris} spawns={sp} unresolved_meshes={} ({:.2}s)",
            l.world.gos.len(), kinds, l.unresolved_meshes, t.elapsed().as_secs_f32());
        if let Some(o) = &out {
            std::fs::create_dir_all(o).unwrap();
            std::fs::write(format!("{o}/{name}.world.json"), serde_json::to_string_pretty(&doc).unwrap()).unwrap();
        }
    }
}
