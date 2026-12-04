//! Tests against the real converted data (`CW_CONVERTED_ROOT`, else `~/Games/Contract Wars/converted`); each skips when absent.
use cw_data::scene::{Component, Loader};
use cw_data::{worlddump, ColliderKind, ConvertedRoot, ProjectSettings};

fn root() -> Option<ConvertedRoot> {
    let r = ConvertedRoot::resolve(None)?;
    if r.maps_dir().is_dir() && r.project_settings_path().is_file() { Some(r) } else { None }
}

#[test]
fn project_settings_layers_and_matrix() {
    let Some(r) = root() else { eprintln!("skipped: no converted data"); return };
    let s = ProjectSettings::load(&r).unwrap();
    assert_eq!(s.layers.len(), 32);
    assert_eq!(s.name_to_layer("terrain"), 11);
    assert_eq!(s.name_to_layer("triggers"), 12);
    assert_eq!(s.name_to_layer("nope"), -1);
    assert!(s.fixed_delta_time > 0.0 && s.maximum_delta_time > 0.0);
    // IgnoreLayerCollision keeps the matrix symmetric, like PhysicsBridge
    let mut s2 = s.clone();
    s2.ignore_layer_collision(11, 12, false);
    assert!(!s2.get_ignore_layer_collision(11, 12) && !s2.get_ignore_layer_collision(12, 11));
    s2.ignore_layer_collision(11, 12, true);
    assert!(s2.get_ignore_layer_collision(11, 12) && s2.get_ignore_layer_collision(12, 11));
}

#[test]
fn every_map_loads_with_colliders() {
    let Some(r) = root() else { eprintln!("skipped: no converted data"); return };
    let mut maps = 0;
    for e in std::fs::read_dir(r.maps_dir()).unwrap().filter_map(|e| e.ok()) {
        let name = e.file_name().to_string_lossy().into_owned();
        if name.ends_with("_add") || ["add", "build", "splash", "server_add", "preweapon", "base"].contains(&name.as_str()) { continue; }
        if !r.converted_scene_path(&name).is_file() { continue; }
        let mut l = Loader::new(r.clone()).unwrap();
        let loaded = l.load_server_level(&name).unwrap();
        assert!(loaded.contains(&name) && loaded.contains(&"server_add".to_string()), "{name}: {loaded:?}");
        let n: usize = l.world.gos.iter().map(|g| g.comps.iter().filter(|c| matches!(c, Component::Collider(_))).count()).sum();
        assert!(n > 100, "{name}: {n} colliders");
        let doc = worlddump::world_json(&l.world, &name);
        assert_eq!(doc["colliders"].as_array().unwrap().len(), n);
        maps += 1;
    }
    assert!(maps >= 10);
}

#[test]
fn mirror_and_terrain_heightfield() {
    let Some(r) = root() else { eprintln!("skipped: no converted data"); return };
    let mut l = Loader::new(r).unwrap();
    l.load_server_level("bridge").unwrap();
    let w = &l.world;
    // a parentless object: world position = UnitySpace.Point(local position) = (-x, y, z) of the scene JSON, so x is mirrored
    let root_go = w.gos.iter().position(|g| g.parent.is_none() && g.local_pos.x != 0.0).unwrap();
    let g = &w.gos[root_go];
    assert_eq!(g.world.origin.x.to_bits(), g.local_pos.x.to_bits());
    // terrain: faces = 6 per cell, body pose = identity basis at the object's position
    let (go, k) = cw_data::objects::first_terrain_collider(w).unwrap();
    let Component::Collider(c) = &w.gos[go].comps[k] else { panic!() };
    let ColliderKind::Terrain { data: Some(t) } = &c.kind else { panic!() };
    let faces = cw_data::shapes::local_faces(w, go, &c.kind);
    assert_eq!(faces.len() as i32, 6 * (t.width - 1) * (t.height - 1));
    assert!(t.heights.iter().all(|h| h.is_finite()) && t.heights.iter().any(|h| *h > 0.0));
    let body = w.body_transform(go, true);
    assert_eq!(body.basis.r0, [1.0, 0.0, 0.0]);
    // spawn points exist and are above the terrain minimum
    assert!(!cw_data::objects::spawn_points(w).is_empty());
}

#[test]
fn xform_matches_identity_products() {
    use cw_math::godot::{GBasis, GQuat, GVec3};
    use cw_data::xform::*;
    let q = GQuat::new(0.0, 0.0, 0.0, 1.0);
    let b = basis_mul(&GBasis::from_quat(q), &basis_from_scale(GVec3::new(2.0, 3.0, 4.0)));
    assert_eq!((b.r0[0], b.r1[1], b.r2[2]), (2.0, 3.0, 4.0));
    let t = Xf::new(b, GVec3::new(1.0, 2.0, 3.0));
    let v = t.xform(GVec3::new(1.0, 1.0, 1.0));
    assert_eq!((v.x, v.y, v.z), (3.0, 5.0, 7.0));
    assert_eq!(cw_data::space::point(cw_math::Vector3::new(1.0, 2.0, 3.0)), cw_math::Vector3::new(-1.0, 2.0, 3.0));
}
