//! UserInfo Read / ToJSON on a recorded profile (fixtures/profile: local only, the private archive's answers)
use cw_game::globals::Globals;
use cw_game::userinfo::{ConvCtx, UserInfo, MAIN_SOCIAL_ID};
use std::path::PathBuf;

fn fx(n: &str) -> Option<String> {
    let p = PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../fixtures/profile").join(n);
    std::fs::read_to_string(p).ok()
}

fn globals() -> Option<Globals> {
    let mut g = Globals::new();
    g.read_globals(&fx("Globals.json")?).unwrap();
    g.read_weapons(&fx("WeaponsEn.json")?).unwrap();
    g.read_skills(&fx("SkillsEn.json")?).unwrap();
    g.read_clan_skills(&fx("ClanSkillsEn.json")?).unwrap();
    g.read_achievements(&fx("AchievementsEn.json")?).unwrap();
    g.read_tasks(&fx("TaskEn.json")?).unwrap();
    g.set_language(cw_game::lang::Lang::En);
    Some(g)
}

#[test]
fn recorded_profile_round_trips() {
    let (Some(g), Some(text)) = (globals(), fx("load.json")) else { eprintln!("fixtures/profile missing: skipped"); return };
    let ctx = ConvCtx { g: &g, server_utc: 1_764_800_000, main_social_id: MAIN_SOCIAL_ID, clans_default_message: &g.clans_default_message };
    let mut u = UserInfo::force_init(&g);
    u.weapons_states = Some((0..g.weapons.len()).map(|i| Some(cw_game::userinfo::WeaponInfo::new(i))).collect());
    let log = u.read(&text, &ctx).expect("read");
    for l in &log { eprintln!("read log: {l}"); }
    assert!(u.profile_loaded);
    assert_eq!(u.nick, "Player");
    assert_eq!(u.kill_count, 15);
    assert_eq!(u.user_stats.time_online, 781);
    let out1 = u.to_json(&ctx).expect("write");
    std::fs::write(std::env::temp_dir().join("cw_profile_out.json"), &out1).ok();
    let mut u2 = UserInfo::force_init(&g);
    u2.weapons_states = Some((0..g.weapons.len()).map(|i| Some(cw_game::userinfo::WeaponInfo::new(i))).collect());
    // the master merges the save into the stored profile, which keeps `social`
    let back = format!("{{\"social\":{{}},{}", &out1[1..]);
    u2.read(&back, &ctx).expect("read back");
    let out2 = u2.to_json(&ctx).expect("write back");
    assert_eq!(out1, out2);
    assert!(out1.starts_with("{\"stats\":{\"killDelta\":0,\"delta_exp\":0,\"timeOnline\":781,"), "{}", &out1[..200]);
    assert!(out1.contains("\"currentXP\":1132.4100341796875"), "float written as (double)float");
    assert!(out1.contains("\"awards\":{}"));
}
