//! Prints the Target Designation / Tactical Conquest objects of each map as the dedicated server loads it: the `Placement`
//! and `TacticalPoint` behaviours, the `Pool` objects, and every game object whose name starts with `placement`, `server_`
//! or is `diffuse`, with its path, scene, active flag, colliders and behaviours, and the active spawn point counts per mode.
//! `cargo run --release -p cw-data --example mode_objects -- [--root DIR] [MAP...]`
use cw_data::scene::{Component, Loader, World};
use cw_data::ConvertedRoot;

fn path(w: &World, mut go: usize) -> String {
    let mut parts = vec![w.gos[go].name.clone()];
    while let Some(p) = w.gos[go].parent { parts.push(w.gos[p].name.clone()); go = p; }
    parts.reverse();
    parts.join("/")
}

fn describe(w: &World, go: usize) -> String {
    let g = &w.gos[go];
    let mut comps = Vec::new();
    for c in &g.comps {
        match c {
            Component::Collider(c) => comps.push(format!("{}{}{}", c.kind.name(), if c.is_trigger { "(trigger)" } else { "" }, if c.enabled { "" } else { "(disabled)" })),
            Component::Rigidbody(_) => comps.push("rigidbody".into()),
            Component::Behaviour(b) => comps.push(format!("{}{}", b.script, if b.enabled { "" } else { "(disabled)" })),
        }
    }
    format!("{} [scene {} layer {} active_self {} in_hierarchy {}] pos {:?} {{{}}}", path(w, go), w.scenes[g.scene].name, g.layer, g.active_self,
        w.active_in_hierarchy(go), w.position(go), comps.join(", "))
}

fn main() {
    let mut args = std::env::args().skip(1);
    let (mut root_arg, mut only) = (None, Vec::new());
    while let Some(a) = args.next() { match a.as_str() { "--root" => root_arg = args.next(), m => only.push(m.to_string()) } }
    let Some(root) = ConvertedRoot::resolve(root_arg.as_deref().map(std::path::Path::new)) else { println!("no converted data: skipped"); return };
    let Ok(rd) = std::fs::read_dir(root.maps_dir()) else { println!("no maps: skipped"); return };
    let mut names: Vec<String> = rd.filter_map(|e| e.ok()).filter(|e| e.path().is_dir()).map(|e| e.file_name().to_string_lossy().into_owned()).collect();
    names.sort();
    for name in names {
        if !only.is_empty() && !only.contains(&name) { continue; }
        if !root.converted_scene_path(&name).is_file() { continue; }
        let mut l = match Loader::new(root.clone()) { Ok(l) => l, Err(e) => { println!("{e}"); return } };
        if l.load_server_level(&name).is_err() { println!("{name}: load failed"); continue; }
        let w = &l.world;
        println!("== {name}");
        for (go, g) in w.gos.iter().enumerate() {
            let interesting = g.name.starts_with("placement") || g.name == "diffuse" || g.name.starts_with("server_placement") || g.name.starts_with("server_beacon")
                || g.comps.iter().any(|c| matches!(c, Component::Behaviour(b) if b.script == "Placement" || b.script == "TacticalPoint" || (b.script == "Pool" && (g.name.contains("placement") || g.name.contains("beacon")))));
            if interesting { println!("  {}", describe(w, go)); }
        }
        let sp = cw_data::objects::spawn_points(w);
        let c = |f: &dyn Fn(&cw_data::objects::SpawnPoint) -> bool| sp.iter().filter(|p| p.active && f(p)).count();
        println!("  spawn points (active): deathmatch {} team {} team_elimination {}", c(&|p| p.is_death_match), c(&|p| p.is_team), c(&|p| p.is_team_elimination));
        for (go, b) in cw_data::objects::behaviours(w, "Pool") {
            if w.gos[go].name.contains("placement") || w.gos[go].name.contains("beacon") { println!("  pool {}: {}", w.gos[go].name, b.data); }
        }
    }
}
