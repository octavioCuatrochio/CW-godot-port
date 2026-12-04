//! Phase 12 gate tool: bake the bot navmesh of a map through the server's own path (LevelPhysics.nav_colliders ->
//! BotNav.ensure -> the bake thread -> BotNav.poll) and write `<out>/navmesh_<map>.txt` (cw_nav::dump format), to diff
//! against the Godot server's `--cw-oracle-dump` file (Oracle.NavMesh).
//!   cargo run --release -p cw-game --example navmesh_dump -- <out dir> <map>...
use cw_bots::BotNav;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::{PX_CAPSULEHEIGHT, PX_CAPSULERADIUS};

fn main() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let (out, maps) = args.split_first().expect("usage: navmesh_dump <out dir> <map>...");
    let root = ConvertedRoot::resolve(None).expect("no converted data");
    for map in maps {
        let mut l = Loader::new(root.clone()).expect("loader");
        if let Err(e) = l.load_server_level(map) { eprintln!("{map}: load failed: {e:?}"); continue; }
        let phys = LevelPhysics::build(&l.world);
        let mut nav = BotNav::default();
        nav.dump_dir = Some(out.clone());
        let mask = phys.physics_layers as u32;
        let t0 = std::time::Instant::now();
        // the first call only records the request (the 2 s settle), the second bakes
        for now in [0.0f32, 3.0] {
            for line in nav.ensure(map, now, || phys.nav_colliders.clone(), mask, PX_CAPSULEHEIGHT, PX_CAPSULERADIUS) { println!("{map}: {line}"); }
        }
        let lc = |_: cw_math::Vector3, _: cw_math::Vector3, _: i32| false;
        loop {
            let log = nav.poll(&lc, phys.physics_layers);
            let done = !log.is_empty();
            for line in log { println!("{map}: {line}"); }
            if done { break; }
            std::thread::sleep(std::time::Duration::from_millis(20));
        }
        println!("{map}: done in {} ms", t0.elapsed().as_millis());
    }
}
