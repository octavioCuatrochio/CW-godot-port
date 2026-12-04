//! `world.json` (PLAN.md 3.1): the level as the server sees it right after loading. Written by this crate and (later) by the
//! Godot oracle (`CW_Godot/src/Port/Dev/Oracle.cs`) in the same format, so the two can be diffed.
//!
//! Format (version 1). All numbers are JSON numbers; floats are exact f32 values widened to f64 (narrow back to compare bits).
//! Arrays are in game-object creation order (scenes in load order, objects in file order), colliders in component order.
//! ```text
//! { "format": 1, "map": str, "scenes": [str],
//!   "layers": [32 str], "tags": [str], "collision_matrix": [32 u32],       // ProjectSettingsData
//!   "fixed_delta_time": f, "maximum_delta_time": f, "gravity": [3], "raycasts_hit_triggers": bool,
//!   "colliders": [ { "i": n, "go": n, "name": str, "path": "a/b/c", "scene": str, "layer": n, "tag": str, "active": bool,
//!       "enabled": bool, "trigger": bool, "kind": "box|sphere|capsule|mesh|terrain|character_controller",
//!       "material": null | { "name","dynamic_friction","static_friction","bounciness","friction_combine","bounce_combine" },
//!       "rigidbody": null | { "mass","use_gravity","is_kinematic" },       // a Rigidbody on the same game object
//!       "body_pos": [3], "body_basis": [9],        // PhysicsBridge.SyncTransform pose; basis rows Row0,Row1,Row2 (terrain: identity)
//!       "lossy_scale": [3],
//!       "shape": null | { "offset": [3],           // shape node position = Scale(center, lossyScale)
//!           box: "size":[3] | sphere: "radius" | capsule: "radius","height","rotation":[3] | character_controller: "radius","height"
//!           | mesh: "convex", "tri_count", "hash" | terrain: "tri_count", "hash", "width","height","scale":[3] } } ],
//!   "spawn_points": [ {"go","name","path","active","pos":[3],"euler":[3],"is_bear","is_team","is_death_match","is_team_elimination"} ],
//!   "tactical_points": [ {"go","name","path","active","pos":[3],"players_needed","seconds_for_next_point_add","number_of_point",
//!                         "point_name","spawn_at_base","point_state","spawn_points":[go]} ],
//!   "placements": [ {"go","name","path","active","pos":[3],"point_type"} ],
//!   "markers": { "UpperLeftPoint": [..], "LowerRightPoint": [..], "LevelSettings": [..], "Restricted": [..], "TrainingTrigger": [..] }, // {go,name,path,active,pos}
//!   "triggers": [collider index] }                                       // colliders with isTrigger
//! ```
//! `hash` = FNV-1a 64 (16 hex digits) over the little-endian f32 bytes (x,y,z) of every face vertex of the Godot shape,
//! transformed by the body pose (`Transform3D * Vector3`), in face order. Mesh faces: submesh order, 3 per triangle;
//! terrain faces: see [`crate::shapes::local_faces`].
use crate::objects;
use crate::scene::{Component, World};
use crate::shapes::{self, ShapeDesc};
use serde_json::{json, Map, Value};

fn n(x: f32) -> Value { serde_json::Number::from_f64(x as f64).map(Value::Number).unwrap_or(Value::Null) }
fn v3(x: cw_math::Vector3) -> Value { json!([n(x.x), n(x.y), n(x.z)]) }

fn obj_ref(world: &World, go: usize) -> Map<String, Value> {
    let mut m = Map::new();
    m.insert("go".into(), json!(go));
    m.insert("name".into(), json!(world.gos[go].name));
    m.insert("path".into(), json!(world.path(go)));
    m.insert("active".into(), json!(world.active_in_hierarchy(go)));
    m
}

/// Build the `world.json` document.
pub fn world_json(world: &World, map: &str) -> Value {
    let s = &world.settings;
    let mut colliders = Vec::new();
    let mut triggers = Vec::new();
    for (gi, g) in world.gos.iter().enumerate() {
        let rb = g.comps.iter().find_map(|c| if let Component::Rigidbody(r) = c { Some(r) } else { None });
        for c in &g.comps {
            let Component::Collider(c) = c else { continue };
            let terrain = matches!(c.kind, crate::scene::ColliderKind::Terrain { .. });
            let body = world.body_transform(gi, terrain);
            let mut m = Map::new();
            let ci = colliders.len();
            m.insert("i".into(), json!(ci));
            m.insert("go".into(), json!(gi));
            m.insert("name".into(), json!(g.name));
            m.insert("path".into(), json!(world.path(gi)));
            m.insert("scene".into(), json!(world.scenes[g.scene].name));
            m.insert("layer".into(), json!(g.layer));
            m.insert("tag".into(), json!(g.tag));
            m.insert("active".into(), json!(world.active_in_hierarchy(gi)));
            m.insert("enabled".into(), json!(c.enabled));
            m.insert("trigger".into(), json!(c.is_trigger));
            m.insert("kind".into(), json!(c.kind.name()));
            m.insert("material".into(), match &c.material {
                None => Value::Null,
                Some(pm) => json!({ "name": pm.name, "dynamic_friction": n(pm.dynamic_friction), "static_friction": n(pm.static_friction),
                    "bounciness": n(pm.bounciness), "friction_combine": pm.friction_combine, "bounce_combine": pm.bounce_combine }),
            });
            m.insert("rigidbody".into(), match rb {
                None => Value::Null,
                Some(r) => json!({ "mass": n(r.mass), "use_gravity": r.use_gravity, "is_kinematic": r.is_kinematic }),
            });
            m.insert("body_pos".into(), json!([n(body.origin.x), n(body.origin.y), n(body.origin.z)]));
            let b = &body.basis;
            m.insert("body_basis".into(), json!([n(b.r0[0]), n(b.r0[1]), n(b.r0[2]), n(b.r1[0]), n(b.r1[1]), n(b.r1[2]), n(b.r2[0]), n(b.r2[1]), n(b.r2[2])]));
            m.insert("lossy_scale".into(), v3(world.lossy_scale(gi)));
            m.insert("shape".into(), match shapes::build_shape(world, gi, &c.kind) {
                None => Value::Null,
                Some(sh) => {
                    let mut o = Map::new();
                    o.insert("offset".into(), v3(sh.offset));
                    match &sh.desc {
                        ShapeDesc::Box { size } => { o.insert("size".into(), v3(*size)); }
                        ShapeDesc::Sphere { radius } => { o.insert("radius".into(), n(*radius)); }
                        ShapeDesc::Capsule { radius, height, rotation } => {
                            o.insert("radius".into(), n(*radius)); o.insert("height".into(), n(*height)); o.insert("rotation".into(), v3(*rotation));
                        }
                        ShapeDesc::CharacterController { radius, height } => { o.insert("radius".into(), n(*radius)); o.insert("height".into(), n(*height)); }
                        ShapeDesc::Mesh { convex, tri_count } => {
                            let faces = shapes::local_faces(world, gi, &c.kind);
                            o.insert("convex".into(), json!(convex)); o.insert("tri_count".into(), json!(tri_count));
                            o.insert("hash".into(), json!(format!("{:016x}", shapes::world_tri_hash(&body, &faces))));
                            o.insert("lhash".into(), json!(format!("{:016x}", shapes::world_tri_hash(&crate::xform::Xf::new(crate::xform::basis_identity(), Default::default()), &faces)))); // TEMP-CMDLOG
                            o.insert("f0".into(), json!(faces.iter().take(3).map(|v| vec![v.x, v.y, v.z]).collect::<Vec<_>>())); // TEMP-CMDLOG
                        }
                        ShapeDesc::Terrain { tri_count } => {
                            let faces = shapes::local_faces(world, gi, &c.kind);
                            o.insert("tri_count".into(), json!(tri_count));
                            o.insert("hash".into(), json!(format!("{:016x}", shapes::world_tri_hash(&body, &faces))));
                            o.insert("lhash".into(), json!(format!("{:016x}", shapes::world_tri_hash(&crate::xform::Xf::new(crate::xform::basis_identity(), Default::default()), &faces)))); // TEMP-CMDLOG
                            o.insert("f0".into(), json!(faces.iter().take(3).map(|v| vec![v.x, v.y, v.z]).collect::<Vec<_>>())); // TEMP-CMDLOG
                            if let crate::scene::ColliderKind::Terrain { data: Some(t) } = &c.kind {
                                o.insert("width".into(), json!(t.width)); o.insert("height".into(), json!(t.height)); o.insert("scale".into(), v3(t.scale));
                            }
                        }
                    }
                    Value::Object(o)
                }
            });
            if c.is_trigger { triggers.push(ci); }
            colliders.push(Value::Object(m));
        }
    }
    let spawn_points: Vec<Value> = objects::spawn_points(world).into_iter().map(|p| {
        let mut m = obj_ref(world, p.go);
        m.insert("pos".into(), v3(p.pos)); m.insert("euler".into(), v3(p.euler));
        m.insert("is_bear".into(), json!(p.is_bear)); m.insert("is_team".into(), json!(p.is_team));
        m.insert("is_death_match".into(), json!(p.is_death_match)); m.insert("is_team_elimination".into(), json!(p.is_team_elimination));
        Value::Object(m)
    }).collect();
    let tactical_points: Vec<Value> = objects::tactical_points(world).into_iter().map(|p| {
        let mut m = obj_ref(world, p.go);
        m.insert("pos".into(), v3(p.pos)); m.insert("players_needed".into(), json!(p.players_needed));
        m.insert("seconds_for_next_point_add".into(), n(p.seconds_for_next_point_add)); m.insert("number_of_point".into(), json!(p.number_of_point));
        m.insert("point_name".into(), json!(p.point_name)); m.insert("spawn_at_base".into(), json!(p.spawn_at_base));
        m.insert("point_state".into(), json!(p.point_state)); m.insert("spawn_points".into(), json!(p.spawn_points));
        Value::Object(m)
    }).collect();
    let placements: Vec<Value> = objects::placements(world).into_iter().map(|p| {
        let mut m = obj_ref(world, p.go);
        m.insert("pos".into(), v3(p.pos)); m.insert("point_type".into(), json!(p.point_type));
        Value::Object(m)
    }).collect();
    let mut markers = Map::new();
    for sc in ["UpperLeftPoint", "LowerRightPoint", "LevelSettings", "Restricted", "TrainingTrigger"] {
        let v: Vec<Value> = objects::markers(world, sc).into_iter().map(|p| { let mut m = obj_ref(world, p.go); m.insert("pos".into(), v3(p.pos)); Value::Object(m) }).collect();
        markers.insert(sc.into(), Value::Array(v));
    }
    json!({
        "format": 1, "map": map,
        "scenes": world.scenes.iter().map(|s| s.name.clone()).collect::<Vec<_>>(),
        "layers": s.layers, "tags": s.tags, "collision_matrix": s.collide_matrix.to_vec(),
        "fixed_delta_time": n(s.fixed_delta_time), "maximum_delta_time": n(s.maximum_delta_time),
        "gravity": v3(s.gravity), "raycasts_hit_triggers": s.raycasts_hit_triggers,
        "colliders": colliders, "spawn_points": spawn_points, "tactical_points": tactical_points, "placements": placements,
        "markers": Value::Object(markers), "triggers": triggers,
    })
}
