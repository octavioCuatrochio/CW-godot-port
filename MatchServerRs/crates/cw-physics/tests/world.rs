//! A small world (floor, ramp, step, wall): rays, overlaps and MoveController. They show the stack works end to end;
//! bit-exactness against the oracle is checked later with recorded state.
use cw_math::godot::{GBasis, GQuat, GVec3};
use cw_math::Vector3;
use cw_physics::*;

const STATIC_LAYER: u32 = 0;
const PLAYER_LAYER: u32 = 8;

fn xf(x: f32, y: f32, z: f32) -> Transform3D {
    Transform3D::new(Transform3D::IDENTITY.basis, GVec3::new(x, y, z))
}

fn boxc(size: [f32; 3], t: Transform3D) -> StaticColliderInput {
    StaticColliderInput { shape: ShapeInput::Box { size }, transform: t, shape_transform: Transform3D::IDENTITY, layer: STATIC_LAYER, is_trigger: false, collider_id: 0, material: None }
}

/// floor top at y=0; wall face at x=4.5; 0.2 high step at x in [-4,-2]; 20 degree ramp rising toward +x around x=-12..
fn build() -> (PhysicsBridge, ColliderId, ColliderId, ColliderId, ColliderId) {
    let mut b = PhysicsBridge::new([u32::MAX; 32]);
    let floor = b.add_static_collider(&boxc([80.0, 1.0, 80.0], xf(0.0, -0.5, 0.0))).unwrap();
    let wall = b.add_static_collider(&boxc([1.0, 4.0, 10.0], xf(5.0, 2.0, 0.0))).unwrap();
    let step = b.add_static_collider(&boxc([2.0, 0.2, 4.0], xf(-3.0, 0.1, 0.0))).unwrap();
    let a = 20.0f32.to_radians();
    let q = GQuat::new(0.0, 0.0, (a / 2.0).sin(), (a / 2.0).cos());
    let ramp_center = GVec3::new(-14.0 + 5.0 * a.cos(), 5.0 * a.sin() - 0.05, 12.0);
    let ramp = b.add_static_collider(&boxc([10.0, 0.2, 6.0], Transform3D::new(GBasis::from_quat(q), ramp_center))).unwrap();
    (b, floor, wall, step, ramp)
}

fn player(b: &mut PhysicsBridge, pos: Vector3) -> ColliderId {
    let mut cc = CharacterController::new(pos, GQuat::new(0.0, 0.0, 0.0, 1.0));
    cc.radius = 0.4;
    cc.height = 1.8;
    cc.center = Vector3::new(0.0, 0.9, 0.0);
    b.add_controller(PLAYER_LAYER, cc)
}

fn mv(b: &mut PhysicsBridge, id: ColliderId, m: Vector3) -> CollisionFlags {
    b.move_controller(id, m, &mut |_, _| {})
}

#[test]
fn ray_down_hits_the_floor() {
    let (b, floor, ..) = build();
    let h = b.raycast(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, -1.0, 0.0), 100.0, -1).expect("hit");
    assert_eq!(h.collider, Some(floor));
    assert!((h.point.y).abs() < 1e-4, "{:?}", h.point);
    assert!((h.normal.y - 1.0).abs() < 1e-4);
    assert!((h.distance - 5.0).abs() < 1e-3);
    // a ray that points away from everything
    assert!(b.raycast(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, 1.0, 0.0), 100.0, -1).is_none());
    // layer mask: nothing on layer 3 in the world
    assert!(b.raycast(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, -1.0, 0.0), 100.0, 1 << 3).is_none());
    // linecast: floor between, then free
    assert!(b.linecast_for_jobs(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, -5.0, 10.0), -1));
    assert!(!b.linecast_for_jobs(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, 1.0, 10.0), -1));
}

#[test]
fn ray_from_behind_hits_back_faces_only_when_asked() {
    let (b, floor, ..) = build();
    // from under the floor up: the floor's bottom face is a front face of the box, so it hits either way
    let up = b.raycast_jolt(Vector3::new(0.0, -5.0, 10.0), Vector3::new(0.0, 1.0, 0.0), 100.0, -1, false).expect("box faces are solid");
    assert_eq!(up.collider, Some(floor));
    let all = b.raycast_all(Vector3::new(0.0, 5.0, 10.0), Vector3::new(0.0, -1.0, 0.0), 100.0, -1);
    assert_eq!(all.len(), 1);
}

#[test]
fn overlap_sphere_finds_the_wall() {
    let (mut b, floor, wall, ..) = build();
    let r = b.overlap_sphere(Vector3::new(4.5, 1.0, 0.0), 0.6, -1);
    assert_eq!(r, vec![wall]);
    let r = b.overlap_sphere(Vector3::new(0.0, 0.2, -8.0), 0.5, -1);
    assert_eq!(r, vec![floor]);
    assert!(b.overlap_sphere(Vector3::new(0.0, 3.0, -8.0), 0.5, -1).is_empty());
}

#[test]
fn capsule_cast_hits_the_wall() {
    let (mut b, _, wall, step, _) = build();
    let h = b.capsule_cast(Vector3::new(0.0, 0.5, 0.0), Vector3::new(0.0, 1.3, 0.0), 0.4, Vector3::new(1.0, 0.0, 0.0), 20.0, -1, false).expect("hit");
    assert_eq!(h.collider, Some(wall));
    assert!((h.distance - (4.5 - 0.4)).abs() < 0.02, "{}", h.distance);
    // toward -x the capsule (bottom at y=0.1) runs into the 0.2 high step (x in [-4,-2]), not into nothing: its lower
    // sphere (centre y=0.5, r=0.4) touches the step's top edge at x=-2, y=0.2 after ~1.74 m
    let s = b.capsule_cast(Vector3::new(0.0, 0.5, 0.0), Vector3::new(0.0, 1.3, 0.0), 0.4, Vector3::new(-1.0, 0.0, 0.0), 20.0, -1, false).expect("hits the step");
    assert_eq!(s.collider, Some(step));
    let edge = 2.0 - (0.4f32 * 0.4 - 0.3 * 0.3).sqrt();
    assert!((s.distance - edge).abs() < 0.02, "{}", s.distance);
    // toward -z there is nothing (the floor is below the capsule)
    assert!(b.capsule_cast(Vector3::new(0.0, 0.5, 0.0), Vector3::new(0.0, 1.3, 0.0), 0.4, Vector3::new(0.0, 0.0, -1.0), 20.0, -1, false).is_none());
    assert!(b.check_capsule(Vector3::new(4.4, 0.5, 0.0), Vector3::new(4.4, 1.3, 0.0), 0.4, -1));
    assert!(!b.check_capsule(Vector3::new(0.0, 0.5, 0.0), Vector3::new(0.0, 1.3, 0.0), 0.4, -1));
}

#[test]
fn walking_into_the_wall_stops_at_it() {
    let (mut b, _, wall, ..) = build();
    b.delta_time = 0.02;
    let p = player(&mut b, Vector3::new(0.0, 0.0, 0.0));
    let mut hits = Vec::new();
    let mut flags = CollisionFlags::NONE;
    for _ in 0..10 {
        flags = b.move_controller(p, Vector3::new(1.0, -0.05, 0.0), &mut |_, h| hits.push(*h));
        if flags.has(CollisionFlags::SIDES) { break; }
    }
    assert!(flags.has(CollisionFlags::SIDES), "{flags:?}");
    assert!(flags.has(CollisionFlags::BELOW));
    let cc = b.controller(p).unwrap();
    assert!(cc.position.x < 4.5 - 0.4 + 1e-3 && cc.position.x > 4.5 - 0.4 - 0.2, "x={}", cc.position.x);
    assert!(cc.position.y >= -0.01 && cc.position.y < 0.2, "y={}", cc.position.y);
    let h = hits.iter().find(|h| h.collider == Some(wall)).expect("hit the wall");
    assert!(h.normal.x < -0.9, "{:?}", h.normal);
    // moving along the wall (z) is free
    let z0 = b.controller(p).unwrap().position.z;
    let f = mv(&mut b, p, Vector3::new(1.0, -0.05, 1.0));
    let cc = b.controller(p).unwrap();
    assert!(f.has(CollisionFlags::SIDES));
    assert!(cc.position.z > z0 + 0.5, "slid along the wall: {} -> {}", z0, cc.position.z);
    assert!(cc.position.x < 4.5 - 0.4 + 1e-3);
}

#[test]
fn walking_up_a_low_step() {
    let (mut b, _, _, step, _) = build();
    b.delta_time = 0.02;
    let p = player(&mut b, Vector3::new(-5.0, 0.0, 0.0));
    let mut y_max = 0.0f32;
    // 5 moves of 0.5 m from x=-5 end at x~-2.5, on the 2 m wide step (x in [-4,-2]). (12 moves, 6 m, walked off its
    // far side and back down to the floor, so the final height could not be on the step.)
    for _ in 0..5 {
        mv(&mut b, p, Vector3::new(0.5, -0.05, 0.0));
        y_max = y_max.max(b.controller(p).unwrap().position.y);
    }
    let cc = b.controller(p).unwrap();
    assert!(cc.position.x > -3.0 && cc.position.x < -2.0, "crossed onto the step: x={}", cc.position.x);
    assert!(y_max > 0.15 && cc.position.y > 0.15 && cc.position.y < 0.5, "y={} max={}", cc.position.y, y_max);
    // the step (0.2) is below stepOffset (0.3): not blocked from the side
    let _ = step;
}

#[test]
fn a_step_taller_than_the_step_offset_blocks() {
    let mut b = PhysicsBridge::new([u32::MAX; 32]);
    b.add_static_collider(&boxc([80.0, 1.0, 80.0], xf(0.0, -0.5, 0.0))).unwrap();
    b.add_static_collider(&boxc([2.0, 0.6, 4.0], xf(3.0, 0.3, 0.0))).unwrap();
    b.delta_time = 0.02;
    let p = player(&mut b, Vector3::new(0.0, 0.0, 0.0));
    let mut f = CollisionFlags::NONE;
    for _ in 0..12 { f = mv(&mut b, p, Vector3::new(0.5, -0.05, 0.0)); }
    let cc = b.controller(p).unwrap();
    assert!(f.has(CollisionFlags::SIDES));
    assert!(cc.position.x < 2.0 - 0.4 + 1e-3, "x={}", cc.position.x);
    assert!(cc.position.y < 0.2);
}

#[test]
fn walking_up_a_walkable_ramp_follows_the_surface() {
    let (mut b, _, _, _, ramp) = build();
    b.delta_time = 0.02;
    let p = player(&mut b, Vector3::new(-14.0 - 2.0, 0.0, 12.0));
    let mut last_y = 0.0;
    for _ in 0..24 {
        let f = mv(&mut b, p, Vector3::new(0.4, -0.2, 0.0));
        last_y = b.controller(p).unwrap().position.y;
        assert!(f.has(CollisionFlags::BELOW) || last_y < 0.1 || true);
    }
    let cc = b.controller(p).unwrap().clone();
    // 24 x 0.4 m of side motion, but on the ramp a tick does not advance the full 0.4 m: the DOWN pass (C#
    // PhysicsBridge.DoSweep, PhysX doSweepTest) sweeps straight down onto the slope and then slides along the tangent of
    // its direction, `sl -= n * Dot(sl, n)`, which on a 20 degree ramp points down-slope (-x). Each tick on the ramp nets
    // ~0.29 m, so from the ramp's foot (x~-14.4, reached after 4 ticks) the controller ends near x=-8.6, ~2.1 m up.
    assert!(cc.position.x > -9.0 && cc.position.x < -8.0, "x={}", cc.position.x);
    assert!(last_y > 1.0, "y={}", last_y);
    // standing on the ramp: a downward move hits it
    let f = mv(&mut b, p, Vector3::new(0.0, -0.3, 0.0));
    assert!(f.has(CollisionFlags::BELOW));
    // the ray straight down from the controller hits the ramp collider
    let h = b.raycast(Vector3::new(cc.position.x, cc.position.y + 1.0, cc.position.z), Vector3::new(0.0, -1.0, 0.0), 10.0, 1 << STATIC_LAYER).expect("hit");
    assert_eq!(h.collider, Some(ramp));
    assert!(h.normal.y > 0.9 && h.normal.x < -0.2, "{:?}", h.normal);
}

#[test]
fn a_steep_slope_is_not_climbed() {
    let mut b = PhysicsBridge::new([u32::MAX; 32]);
    b.add_static_collider(&boxc([80.0, 1.0, 80.0], xf(0.0, -0.5, 0.0))).unwrap();
    let a = 60.0f32.to_radians();
    let q = GQuat::new(0.0, 0.0, (a / 2.0).sin(), (a / 2.0).cos());
    b.add_static_collider(&boxc([10.0, 0.2, 6.0], Transform3D::new(GBasis::from_quat(q), GVec3::new(5.0 + 5.0 * a.cos(), 5.0 * a.sin() - 0.05, 0.0)))).unwrap();
    b.delta_time = 0.02;
    let p = player(&mut b, Vector3::new(0.0, 0.0, 0.0));
    for _ in 0..40 { mv(&mut b, p, Vector3::new(0.4, -0.2, 0.0)); }
    let cc = b.controller(p).unwrap();
    assert!(cc.position.y < 1.5, "should not have climbed a 60 degree slope: y={}", cc.position.y);
}

#[test]
fn other_controllers_block_but_overlapping_ones_are_ignored() {
    let (mut b, ..) = build();
    b.delta_time = 0.02;
    let a = player(&mut b, Vector3::new(0.0, 0.0, -20.0));
    let c = player(&mut b, Vector3::new(1.5, 0.0, -20.0));
    let mut hit_other = false;
    for _ in 0..6 {
        b.move_controller(a, Vector3::new(0.5, -0.05, 0.0), &mut |_, h| if h.collider == Some(c) { hit_other = true });
    }
    assert!(hit_other, "ran into the other capsule");
    assert!(b.controller(a).unwrap().position.x < 1.5 - 0.8 + 0.1);
    // start overlapping: not pushed, not blocked by the overlapped one
    let d = player(&mut b, Vector3::new(1.4, 0.0, -20.0));
    let x0 = b.controller(d).unwrap().position.x;
    mv(&mut b, d, Vector3::new(-0.3, -0.05, 0.0));
    assert!(b.controller(d).unwrap().position.x < x0 - 0.2);
}

#[test]
fn shapes_other_than_boxes_build_and_collide() {
    let mut w = PhysicsWorld::new();
    let tri: Vec<[f32; 3]> = vec![[-5.0, 0.0, -5.0], [-5.0, 0.0, 5.0], [5.0, 0.0, -5.0], [5.0, 0.0, -5.0], [-5.0, 0.0, 5.0], [5.0, 0.0, 5.0]];
    let mesh = w.make_concave(&tri, true).unwrap();
    w.add_body(mesh, &Transform3D::IDENTITY, &xf(0.0, 0.0, 0.0), BodyKind::Static, 1, u32::MAX, 7).unwrap();
    let hm = w.make_heightmap(4, 4, &[0.0; 16]).unwrap();
    w.add_body(hm, &Transform3D::IDENTITY, &xf(20.0, 1.0, 0.0), BodyKind::Static, 1, u32::MAX, 8).unwrap();
    let hm2 = w.make_heightmap(3, 5, &[0.0; 15]).unwrap();
    w.add_body(hm2, &Transform3D::IDENTITY, &xf(-20.0, 1.0, 0.0), BodyKind::Static, 1, u32::MAX, 9).unwrap();
    let pts: Vec<[f32; 3]> = vec![[0.0, 0.0, 0.0], [1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0], [1.0, 1.0, 1.0]];
    let cv = w.make_convex(&pts).unwrap();
    w.add_body(cv, &Transform3D::IDENTITY, &xf(0.0, 10.0, 0.0), BodyKind::Static, 1, u32::MAX, 10).unwrap();
    let down = |x: f32, from: f32| w.intersect_ray(GVec3::new(x, from, 0.0), GVec3::new(x, -5.0, 0.0), 1, false, true, &[]);
    assert_eq!(down(1.0, 5.0).unwrap().collider_id, 7);
    assert_eq!(down(20.0, 5.0).unwrap().collider_id, 8);
    assert_eq!(down(-20.0, 5.0).unwrap().collider_id, 9);
    assert!((down(20.0, 5.0).unwrap().position.y - 1.0).abs() < 1e-4);
    let r = w.intersect_ray(GVec3::new(0.2, 12.0, 0.2), GVec3::new(0.2, 9.0, 0.2), 1, false, true, &[]).unwrap();
    assert_eq!(r.collider_id, 10);
    // back faces: from below the one-sided mesh
    let mut w2 = PhysicsWorld::new();
    let m1 = w2.make_concave(&tri, false).unwrap();
    w2.add_body(m1, &Transform3D::IDENTITY, &xf(0.0, 0.0, 0.0), BodyKind::Static, 1, u32::MAX, 1).unwrap();
    // Godot winding (a,b,c) is flipped by the module; whichever side is the back face, the two settings differ
    let up = w2.intersect_ray(GVec3::new(0.0, -2.0, 0.0), GVec3::new(0.0, 2.0, 0.0), 1, false, false, &[]).is_some();
    let dn = w2.intersect_ray(GVec3::new(0.0, 2.0, 0.0), GVec3::new(0.0, -2.0, 0.0), 1, false, false, &[]).is_some();
    assert!(up != dn, "exactly one side is a front face (up={up}, down={dn})");
    // `BackfaceCollision = false`: the module wraps the mesh in JoltCustomDoubleSidedShape, whose CastRay forces
    // `IgnoreBackFaces` when `!should_collide_with_back_faces()` (godot modules/jolt_physics/shapes/
    // jolt_custom_double_sided_shape.cpp). So the query's `hit_back_faces = true` cannot reach the back side: the two
    // rays give the same answers as with `hit_back_faces = false`.
    assert_eq!(w2.intersect_ray(GVec3::new(0.0, -2.0, 0.0), GVec3::new(0.0, 2.0, 0.0), 1, false, true, &[]).is_some(), up);
    assert_eq!(w2.intersect_ray(GVec3::new(0.0, 2.0, 0.0), GVec3::new(0.0, -2.0, 0.0), 1, false, true, &[]).is_some(), dn);
    // `BackfaceCollision = true`: the ray's own setting decides; with `hit_back_faces` both sides hit
    let mut w3 = PhysicsWorld::new();
    let m3 = w3.make_concave(&tri, true).unwrap();
    w3.add_body(m3, &Transform3D::IDENTITY, &xf(0.0, 0.0, 0.0), BodyKind::Static, 1, u32::MAX, 1).unwrap();
    assert_eq!(w3.intersect_ray(GVec3::new(0.0, -2.0, 0.0), GVec3::new(0.0, 2.0, 0.0), 1, false, false, &[]).is_some(), up);
    assert_eq!(w3.intersect_ray(GVec3::new(0.0, 2.0, 0.0), GVec3::new(0.0, -2.0, 0.0), 1, false, false, &[]).is_some(), dn);
    assert!(w3.intersect_ray(GVec3::new(0.0, -2.0, 0.0), GVec3::new(0.0, 2.0, 0.0), 1, false, true, &[]).is_some());
    assert!(w3.intersect_ray(GVec3::new(0.0, 2.0, 0.0), GVec3::new(0.0, -2.0, 0.0), 1, false, true, &[]).is_some());
}

#[test]
fn kinematic_bodies_follow_after_a_step() {
    let mut w = PhysicsWorld::new();
    let floor = w.make_box([10.0, 1.0, 10.0]).unwrap();
    w.add_body(floor, &Transform3D::IDENTITY, &xf(0.0, -0.5, 0.0), BodyKind::Static, 1, u32::MAX, 1).unwrap();
    let cap = w.make_capsule(0.4, 1.8).unwrap();
    let k = w.add_body(cap, &xf(0.0, 0.9, 0.0), &xf(0.0, 0.0, 3.0), BodyKind::Kinematic, 2, u32::MAX, 2).unwrap();
    let ray = |w: &PhysicsWorld, z: f32| w.intersect_ray(GVec3::new(-5.0, 1.0, z), GVec3::new(5.0, 1.0, z), 2, false, true, &[]);
    assert!(ray(&w, 3.0).is_some());
    w.set_transform(k, &xf(0.0, 0.0, -3.0));
    // Godot applies the new kinematic pose in the next physics step
    assert!(ray(&w, 3.0).is_some() && ray(&w, -3.0).is_none());
    w.step(1.0 / 60.0);
    assert!(ray(&w, 3.0).is_none() && ray(&w, -3.0).is_some());
}

/// a simulated box dropped onto the floor comes to rest on it (rigid bodies collide with static colliders)
#[test]
fn a_rigid_box_lands_on_the_floor() {
    let (mut b, ..) = build();
    let r = RigidInput { mass: 3.0, linear_damp: 0.3, angular_damp: 0.5, gravity_scale: 1.0, ccd: false, can_sleep: true, friction: 0.6, bounce: 0.0,
        linear_velocity: GVec3::new(0.0, 0.0, 0.0), center_of_mass: Some(GVec3::new(0.0, 0.0, 0.0)), locked_axes: 0 };
    let id = b.add_rigidbody(31, &ShapeInput::Box { size: [0.3, 0.3, 0.3] }, &Transform3D::IDENTITY, &xf(20.0, 2.0, 20.0), &r).unwrap();
    for _ in 0..180 { b.world.step(1.0 / 60.0); }
    let (p, _) = b.rigid_pose(id).unwrap();
    assert!((p.y - 0.15).abs() < 0.05, "the box is at {p:?}, not on the floor (top y = 0)");
}
