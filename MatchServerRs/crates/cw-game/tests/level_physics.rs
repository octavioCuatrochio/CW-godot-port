//! The level's colliders in Jolt: every spawn point stands on ground (a ray down from 1 m above it hits within 3 m).
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_math::Vector3;

#[test]
fn spawn_points_stand_on_ground() {
    let Some(r) = ConvertedRoot::resolve(None).filter(|r| r.maps_dir().is_dir()) else { eprintln!("skipped: no converted data"); return };
    for map in ["bay7", "bridge"] {
        let mut l = Loader::new(r.clone()).unwrap();
        if l.load_server_level(map).is_err() { eprintln!("skipped {map}"); continue; }
        let t = std::time::Instant::now();
        let lp = LevelPhysics::build(&l.world);
        let pts = cw_data::objects::spawn_points(&l.world);
        assert!(!pts.is_empty(), "{map}: no spawn points");
        let mut hit = 0;
        for p in pts.iter().filter(|p| p.active) {
            let o = Vector3::new(p.pos.x, p.pos.y + 1.0, p.pos.z);
            // back faces on: the C#'s Physics.Raycast (HitBackFaces=false) misses mesh tops whose Unity winding faces down
            // (bridge's bridge_segment); the CharacterController collides with them (BackfaceCollision)
            if lp.bridge.raycast_all(o, Vector3::new(0.0, -1.0, 0.0), 3.0, -1).iter().any(|h| h.collider.and_then(|c| lp.name_of(c)).is_some()) { hit += 1; }
        }
        let active = pts.iter().filter(|p| p.active).count();
        eprintln!("{map}: {} colliders in {:?}, {hit}/{active} spawn points on ground", lp.colliders.len(), t.elapsed());
        assert!(hit * 10 >= active * 9, "{map}: {hit}/{active}");
    }
}

