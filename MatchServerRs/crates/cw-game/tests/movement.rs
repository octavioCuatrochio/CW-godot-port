//! `ServerMoveController` on a real level: a player standing on a spawn point walks forward at `g_runSpeed`, stays grounded,
//! and a jump goes up and comes back down.
use cw_anim::player::PlayerPrefab;
use cw_data::scene::Loader;
use cw_data::ConvertedRoot;
use cw_game::level_physics::LevelPhysics;
use cw_game::movement::{ukey, CwInput, MoveController, MoveInput, G_RUN_SPEED, G_TICKRATE};
use cw_math::Vector3;

#[test]
fn walk_and_jump_on_bay7() {
    let Some(r) = ConvertedRoot::resolve(None).filter(|r| r.maps_dir().is_dir()) else { eprintln!("skipped: no converted data"); return };
    let mut l = Loader::new(r.clone()).unwrap();
    l.load_server_level("bay7").unwrap();
    let mut phys = LevelPhysics::build(&l.world);
    let prefab = PlayerPrefab::load(&r).unwrap();
    let mut obj = prefab.instantiate(G_TICKRATE as usize).unwrap();
    let sp = cw_data::objects::spawn_points(&l.world).into_iter().find(|p| p.active).unwrap();
    let start = Vector3::new(sp.pos.x, sp.pos.y + 1.0, sp.pos.z);
    let mut m = MoveController::init(&mut phys, prefab.layer as u32, &mut obj, start);
    m.state.euler = Vector3::new(0.0, sp.euler.y, 0.0);
    let dt = 1.0 / G_TICKRATE as f32;
    let mut input = CwInput::default();
    let cvars = cw_game::cvars::CVars::default();
    let mut t = 0.0f32;
    let mut step = |m: &mut MoveController, phys: &mut LevelPhysics, obj: &mut cw_anim::player::PlayerObject, input: &CwInput, t: &mut f32| {
        *t += dt;
        let inp = MoveInput { input, boots: 1.0, frog: 1.0, buffs: 1, hardcore: false, speed_reducer: 1.0, fixed_time: *t, delta_time: dt, player_id: 0, hold_walk: true, cvars: &cvars };
        m.tick(phys, obj, &inp, dt);
        m.base_on_grounded(dt);
    };
    // settle onto the ground
    for _ in 0..G_TICKRATE { step(&mut m, &mut phys, &mut obj, &input, &mut t); }
    assert!(m.state.is_grounded, "not grounded after 1 s at {:?}", m.state.pos);
    let p0 = m.state.pos;
    // walk forward for 0.5 s
    input.load(ukey::UP);
    let n = G_TICKRATE / 2;
    for _ in 0..n { step(&mut m, &mut phys, &mut obj, &input, &mut t); }
    let d = Vector3::new(m.state.pos.x - p0.x, 0.0, m.state.pos.z - p0.z).magnitude();
    let expect = G_RUN_SPEED * n as f32 * dt;
    eprintln!("walked {d} m in {n} ticks (free run {expect} m), y {} -> {}", p0.y, m.state.pos.y);
    assert!(d > expect * 0.5 && d <= expect * 1.01, "walked {d}, expected about {expect}");
    // jump: up, then grounded again within 2 s
    input.load(ukey::UP | ukey::JUMP);
    step(&mut m, &mut phys, &mut obj, &input, &mut t);
    input.load(ukey::UP);
    let y0 = m.state.pos.y;
    let mut top = y0;
    let mut landed = false;
    for _ in 0..2 * G_TICKRATE {
        step(&mut m, &mut phys, &mut obj, &input, &mut t);
        top = top.max(m.state.pos.y);
        if m.state.is_grounded { landed = true; break; }
    }
    eprintln!("jump: top {} m above take-off, landed {landed}", top - y0);
    assert!(top - y0 > 0.3, "jump too low: {}", top - y0);
    assert!(landed);
}
