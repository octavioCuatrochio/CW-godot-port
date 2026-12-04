//! Bake a small world (floor + box obstacle + ramp) with the BotNav settings, query paths and closest points.

use cw_nav::*;

const LAYER: u32 = 1 << 3;

fn box_body(center: Vec3, size: Vec3) -> StaticCollider {
    StaticCollider {
        global_transform: Transform3D { basis: Basis::IDENTITY, origin: center },
        collision_layer: LAYER,
        shapes: vec![ColliderShape {
            owner_transform: Transform3D::IDENTITY,
            disabled: false,
            shape: Shape::Box { size },
        }],
    }
}

/// a 6 m wide ramp from (x=10, y=0) up to (x=16, y=2), as a triangle soup in world space
fn ramp_faces() -> Vec<Vec3> {
    let (x0, x1, y1, z0, z1) = (10.0, 16.0, 2.0, -3.0, 3.0);
    let a = v3(x0, 0.0, z0);
    let b = v3(x1, y1, z0);
    let c = v3(x1, y1, z1);
    let d = v3(x0, 0.0, z1);
    // upward facing in Godot's winding (the parser reverses indices, like Godot)
    vec![a, b, c, a, c, d]
}

fn world() -> Vec<StaticCollider> {
    vec![
        // floor: top at y = 0
        box_body(v3(0.0, -0.5, 0.0), v3(40.0, 1.0, 40.0)),
        // obstacle in the middle, 3 m high
        box_body(v3(0.0, 1.5, 0.0), v3(6.0, 3.0, 6.0)),
        StaticCollider {
            global_transform: Transform3D::IDENTITY,
            collision_layer: LAYER,
            shapes: vec![ColliderShape {
                owner_transform: Transform3D::IDENTITY,
                disabled: false,
                shape: Shape::ConcaveFaces(ramp_faces()),
            }],
        },
        // a body the mask excludes (layer 0): must not appear
        StaticCollider {
            global_transform: Transform3D { basis: Basis::IDENTITY, origin: v3(-12.0, 1.0, -12.0) },
            collision_layer: 1,
            shapes: vec![ColliderShape {
                owner_transform: Transform3D::IDENTITY,
                disabled: false,
                shape: Shape::Box { size: v3(8.0, 8.0, 8.0) },
            }],
        },
    ]
}

fn bake_world() -> (NavMeshData, NavMeshSettings) {
    let geo = parse_static_colliders(&world(), LAYER, None);
    assert!(geo.has_data());
    // CVars.px_capsuleheight / px_capsuleradius as BOTS.md lists them (agent 1.74 high, radius 0.4 after +0.1)
    let mut s = NavMeshSettings::bot_nav(1.74, 0.3, LAYER);
    s.bot_nav_cell_size(&geo.get_bounds());
    let mesh = bake_from_source_geometry_data(&s, &geo).expect("bake");
    (mesh, s)
}

fn map_for(mesh: &NavMeshData, s: &NavMeshSettings) -> NavMap {
    let mut map = NavMap::new();
    map.set_cell_size(s.cell_size);
    map.set_cell_height(s.cell_height);
    map.set_use_edge_connections(false);
    map.region_set_navigation_mesh(mesh.clone());
    map.sync();
    map
}

fn path_length(p: &[Vec3]) -> f32 {
    p.windows(2).map(|w| w[0].distance_to(w[1])).sum()
}

#[test]
fn bake_is_deterministic_and_non_empty() {
    let (a, _) = bake_world();
    let (b, _) = bake_world();
    assert!(!a.polygons.is_empty());
    assert!(a.polygons.iter().all(|p| p.len() == 3));
    assert_eq!(a, b);
    assert_eq!(cw_nav::dump::hash(&a), cw_nav::dump::hash(&b));
    let text = cw_nav::dump::dump(&a);
    assert!(text.starts_with("navmesh v1\nvertices "));
    assert!(text.trim_end().ends_with(&format!("{:016x}", cw_nav::dump::hash(&a))));
    // The obstacle is a hollow 6 x 3 x 6 box (BoxMesh triangles), not a solid: Recast rasterizes surfaces only.
    // Under it the floor's walkable top span and the box's down-facing (unwalkable) bottom face land in the same
    // cell and merge with `area = rcMax(...)` (RecastRasterization.cpp addSpan), so the span stays walkable, and the
    // 3 m up to the lid is more than walkableHeight (ceil(1.74 / 0.1) = 18 cells). Godot 4.7.2 (same Recast calls in
    // NavMeshGenerator3D) therefore bakes an enclosed island inside the box, eroded by the agent radius from its
    // walls. An earlier version of this test asserted the opposite, which Godot doesn't do.
    let floor_dist = |v: &Vec3| v.x.abs().max(v.z.abs());
    let inside = a.vertices.iter().any(|v| v.y < 0.5 && floor_dist(v) < 2.8);
    assert!(inside, "Recast bakes the floor inside the hollow box");
    // ... but nothing walkable at floor level on the box's walls (|x| or |z| = 3): inside and outside stay apart
    let on_walls = a.vertices.iter().any(|v| v.y < 0.5 && (floor_dist(v) - 3.0).abs() < 0.3);
    assert!(!on_walls, "the obstacle's walls must not be walkable");
    // and the masked-out body left no hole
    let in_masked_box = a.vertices.iter().any(|v| v.x < -9.0 && v.z < -9.0 && v.y < 0.5);
    assert!(in_masked_box, "a body outside the layer mask must not block the mesh");
}

#[test]
fn path_goes_around_the_obstacle() {
    let (mesh, s) = bake_world();
    let map = map_for(&mesh, &s);
    assert!(map.is_ready());
    let from = v3(-15.0, 0.0, 0.0);
    let to = v3(8.0, 0.0, 0.0);
    let path = map.map_get_path(from, to, true);
    assert!(path.len() >= 3, "a straight line is blocked, expected a bend: {path:?}");
    let first = path[0];
    let last = path[path.len() - 1];
    assert!(first.distance_to(from) < 0.5, "{first:?}");
    assert!(last.distance_to(to) < 0.5, "{last:?}");
    // the segment through the obstacle (|z| < 3 at x = 0) must be avoided
    for w in path.windows(2) {
        let (a, b) = (w[0], w[1]);
        if (a.x < 0.0) != (b.x < 0.0) {
            let t = (0.0 - a.x) / (b.x - a.x);
            let z = a.z + (b.z - a.z) * t;
            assert!(z.abs() > 3.0, "path crosses the obstacle at z = {z}: {path:?}");
        }
    }
    let straight = from.distance_to(to);
    assert!(path_length(&path) > straight);
    assert!(path_length(&path) < straight * 1.4);
    // the edge-centred variant gives a path too
    let p2 = map.map_get_path(from, to, false);
    assert!(p2.len() >= 2);
    // repeatable
    assert_eq!(path, map.map_get_path(from, to, true));
}

#[test]
fn path_climbs_the_ramp() {
    let (mesh, s) = bake_world();
    let map = map_for(&mesh, &s);
    let path = map.map_get_path(v3(8.0, 0.0, 10.0), v3(15.0, 2.0, 0.0), true);
    assert!(path.len() >= 2);
    let last = path[path.len() - 1];
    assert!(last.distance_to(v3(15.0, 2.0, 0.0)) < 0.6, "{last:?}");
    assert!(path.iter().any(|p| p.y > 1.0), "should end up high on the ramp: {path:?}");
}

#[test]
fn closest_point() {
    let (mesh, s) = bake_world();
    let map = map_for(&mesh, &s);
    // above the floor: straight down onto it
    let c = map.map_get_closest_point(v3(-10.0, 5.0, 10.0));
    assert!((c.x + 10.0).abs() < 0.01 && (c.z - 10.0).abs() < 0.01 && c.y.abs() < 0.3, "{c:?}");
    // inside the obstacle: straight down onto the island Recast bakes inside the hollow box (see
    // bake_is_deterministic_and_non_empty; an earlier version expected a point outside it, which Godot doesn't give)
    let c = map.map_get_closest_point(v3(0.0, 1.0, 0.0));
    assert!(c.x.abs() < 0.01 && c.z.abs() < 0.01 && c.y < 0.5, "{c:?}");
    // the C# grid agrees on the distance to the mesh surface for a handful of points
    let grid = BotNavGrid::build(&mesh, 4.0).expect("grid");
    for p in [v3(-10.0, 5.0, 10.0), v3(0.0, 1.0, 0.0), v3(14.0, 4.0, 0.0), v3(30.0, 0.0, 30.0), v3(-3.0, 0.2, 5.0)] {
        let g = grid.closest(p);
        let e = map.map_get_closest_point(p);
        let dg = g.distance_to(p);
        let de = e.distance_to(p);
        assert!((dg - de).abs() < 0.01, "p {p:?}: grid {g:?} ({dg}) vs map {e:?} ({de})");
    }
}

#[test]
fn links_join_islands() {
    // two floors with a gap wider than the agent can cross; a link between them
    let bodies = vec![
        box_body(v3(-10.0, -0.5, 0.0), v3(10.0, 1.0, 10.0)),
        box_body(v3(10.0, -0.5, 0.0), v3(10.0, 1.0, 10.0)),
    ];
    let geo = parse_static_colliders(&bodies, LAYER, None);
    let mut s = NavMeshSettings::bot_nav(1.74, 0.3, LAYER);
    s.bot_nav_cell_size(&geo.get_bounds());
    let mesh = bake_from_source_geometry_data(&s, &geo).expect("bake");
    let mut map = map_for(&mesh, &s);
    let from = v3(-8.0, 0.0, 0.0);
    let to = v3(8.0, 0.0, 0.0);
    let no_link = map.map_get_path(from, to, true);
    assert!(no_link.last().unwrap().x < -4.0, "unreachable: the path ends on the near island: {no_link:?}");
    let id = map.link_create(NavLink {
        start_position: v3(-5.5, 0.0, 0.0),
        end_position: v3(5.5, 0.0, 0.0),
        bidirectional: true,
        enter_cost: 2.0,
        ..Default::default()
    });
    map.sync();
    let with_link = map.map_get_path(from, to, true);
    assert!(with_link.last().unwrap().distance_to(to) < 0.5, "{with_link:?}");
    map.link_set_enabled(id, false);
    map.sync();
    let off = map.map_get_path(from, to, true);
    assert!(off.last().unwrap().x < -4.0, "{off:?}");
}

/// Real map: bake from the converted game (not run by default; needs the launcher's converted install).
#[test]
#[ignore]
fn converted_install_present() {
    let dir = std::path::Path::new("/home/battlestation/Games/Contract Wars/converted");
    assert!(dir.exists(), "no converted install");
}
