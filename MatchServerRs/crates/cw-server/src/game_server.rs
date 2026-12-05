//! The dedicated server's boot and frame loop (Phase 7): `LoadProfile.ServerInit` (HostInfo from the game's switches, the
//! map/mode check), the game data from MasterServer `/v1/gamedata` (`Globals.Login`'s `setting/getGlobals` + `setting/getMaps`),
//! the level (`Loader.DownloadGameData` -> cw-data), `Peer.InitServer` (ENet on `--port`, `+100` when in use), then
//! `cw_game::World::frame` + `GameNet.PaceFrame` every frame.
use crate::config::{Config, GameMode};
use cw_backend::Backend;
use cw_enet::EnetServer;
use cw_game::globals::Globals;
use cw_game::host_info::{realm_from_command_line, HostInfo};
use cw_game::lang::Lang;
use cw_game::world::{Level, World};
use cw_net::GameNet;
use std::time::{Duration, Instant};

/// `Convert.ToBoolean(string)`: "True"/"False" in any case, anything else is a `FormatException`
fn to_bool(k: &str, v: &str) -> Result<bool, String> {
    match v.trim().to_ascii_lowercase().as_str() { "true" => Ok(true), "false" => Ok(false), _ => Err(format!("{k}: String '{v}' was not recognized as a valid Boolean.")) }
}
fn to_i32(k: &str, v: &str) -> Result<i32, String> { v.trim().parse().map_err(|_| format!("{k}: Input string '{v}' was not in a correct format.")) }

/// `LoadProfile.ServerInit` + `ServerArgsCheck.MapAndModeValid`: the HostInfo and the server password
pub fn host_info_from_args(cfg: &Config, globals: &Globals) -> Result<(HostInfo, String), String> {
    let a = &cfg.game;
    let mut h = HostInfo::default();
    h.realm = realm_from_command_line(a.cmdline()).to_string();
    let map_arg = a.try_get_value("--map");
    for (i, m) in globals.maps.iter().enumerate() {
        if map_arg.eq_ignore_ascii_case(&m.name) { h.map_index = i as i32; h.game_mode = m.mode_list().first().copied().unwrap_or(h.game_mode); }
    }
    let mut password = String::new();
    if a.has_value("--pass") { h.password = true; password = a.try_get_value("--pass"); }
    if a.has_value("--maxPlayers") { h.set_max_players(to_i32("--maxPlayers", &a.try_get_value("--maxPlayers"))?); }
    if a.has_value("--gameName") { h.name = a.try_get_value("--gameName"); }
    if a.has_value("--port") { h.port = to_i32("--port", &a.try_get_value("--port"))?; }
    if a.has_value("--NAT") { h.force_nat = to_bool("--NAT", &a.try_get_value("--NAT"))?; }
    if a.has_value("--mode") { h.game_mode = GameMode::parse(&a.try_get_value("--mode"))?.0; }
    // ServerArgsCheck.MapAndModeValid
    let idx = if map_arg.is_empty() { None } else { globals.maps.iter().position(|m| m.name.eq_ignore_ascii_case(&map_arg)) };
    match idx {
        None => return Err(format!("unknown map '{map_arg}'. Maps: {}", globals.maps.iter().map(|m| m.name.as_str()).collect::<Vec<_>>().join(", "))),
        Some(i) if !globals.maps[i].has_mode(h.game_mode) => {
            let with: Vec<&str> = globals.maps.iter().filter(|m| m.has_mode(h.game_mode)).map(|m| m.name.as_str()).collect();
            return Err(format!("map '{}' has no mode {} (it has: {:?}). Maps with {}: {}", globals.maps[i].name, h.game_mode, globals.maps[i].mode_list(), h.game_mode, with.join(", ")));
        }
        _ => {}
    }
    if a.has_value("--hidden") { h.hidden = to_bool("--hidden", &a.try_get_value("--hidden"))?; }
    if a.has_value("--minLevel") { h.min_level = to_i32("--minLevel", &a.try_get_value("--minLevel"))?; }
    if a.has_value("--maxLevel") { h.max_level = to_i32("--maxLevel", &a.try_get_value("--maxLevel"))?; }
    if a.has_value("--hc") { h.hardcore = to_bool("--hc", &a.try_get_value("--hc"))?; }
    if a.has_value("--skip") { h.skip_in_quick_game = to_bool("--skip", &a.try_get_value("--skip"))?; }
    if a.has_value("--testVip") { h.test_vip = to_bool("--testVip", &a.try_get_value("--testVip"))?; }
    if a.has_value("--ip") { h.external_ip = a.try_get_value("--ip"); }
    Ok((h, password))
}

/// one `/v1/gamedata/<name>` answer, waited for (boot only)
fn gamedata(be: &mut Backend, name: &str) -> Result<String, String> {
    be.gamedata(name);
    let a = be.wait(Duration::from_secs(30)).ok_or_else(|| format!("{name}: no answer from the master server"))?;
    if !a.ok() { return Err(format!("{name}: {} {}", a.status, a.error.unwrap_or(a.body))); }
    Ok(a.body)
}

/// one match: boot, then frames until it quits. `pfx` starts every log line (empty for a one-match process, `[m<port>] `
/// with `--cw-match`).
pub fn run(cfg: &Config, pfx: &str) -> i32 {
    macro_rules! say { ($($a:tt)*) => {{ println!("{pfx}{}", format_args!($($a)*)); }} }
    macro_rules! err { ($($a:tt)*) => {{ eprintln!("{pfx}{}", format_args!($($a)*)); }} }
    let Some(url) = cfg.backend.clone() else { err!("[boot] no master server: pass --cw-net server=http://host:port"); return 2 };
    let mut backend = Backend::from_env(&url);
    say!("[cw] master server {url} ({})", if backend.is_official() { "official: ranked, saves" } else { "community: unranked, no saves" });
    // Globals.Login: the globals and maps tables
    let mut globals = Globals::new();
    if let Err(e) = gamedata(&mut backend, "setting/getGlobals").and_then(|t| globals.read_globals(&t)) { err!("[boot] globals: {e}"); return 1; }
    if let Err(e) = gamedata(&mut backend, "setting/getMaps").and_then(|t| globals.read_maps(&t)) { err!("[boot] maps: {e}"); return 1; }
    // `Globals.I.weapons`: `dataWeapons` / `dataWeapons2ndLang` by `Language.CurrentLanguage` (Globals.cs:200-215, 451-463)
    let lang = if cfg.game.cmdline().contains("--ENG") { Lang::En } else { Lang::Ru };
    let weapons_table = if lang == Lang::En { "setting/getWeaponsEn" } else { "setting/getWeaponsRu" };
    if let Err(e) = gamedata(&mut backend, weapons_table).and_then(|t| globals.read_weapons(&t)) { err!("[boot] weapons: {e}"); return 1; }
    // the rest of `Globals.Login`'s tables by language (Globals.cs:452-455): achievements, skills, tasks (contracts), clan skills
    let sfx = if lang == Lang::En { "En" } else { "Ru" };
    globals.set_language(lang);
    if let Err(e) = gamedata(&mut backend, &format!("setting/getSkills{sfx}")).and_then(|t| globals.read_skills(&t)) { err!("[boot] skills: {e}"); return 1; }
    if let Err(e) = gamedata(&mut backend, &format!("setting/getClanSkills{sfx}")).and_then(|t| globals.read_clan_skills(&t)) { err!("[boot] clan skills: {e}"); return 1; }
    if let Err(e) = gamedata(&mut backend, &format!("setting/getAchievements{sfx}")).and_then(|t| globals.read_achievements(&t)) { err!("[boot] achievements: {e}"); return 1; }
    if let Err(e) = gamedata(&mut backend, &format!("setting/getTask{sfx}")).and_then(|t| globals.read_tasks(&t)) { err!("[boot] tasks: {e}"); return 1; }
    let (info, password) = match host_info_from_args(cfg, &globals) {
        Ok(v) => v,
        Err(e) => { err!("[server] cannot start: {e}"); return 1; }
    };
    let map_name = globals.maps[info.map_index as usize].name.clone();
    // Loader.DownloadGameData: the level
    let Some(root) = cw_data::ConvertedRoot::resolve(cfg.converted_root.as_deref().map(std::path::Path::new)) else { err!("[boot] no converted game data (CW_CONVERTED_ROOT)"); return 1 };
    let mut loader = match cw_data::scene::Loader::new(root.clone()) { Ok(l) => l, Err(e) => { err!("[boot] {e}"); return 1 } };
    match loader.load_server_level(&map_name) {
        Ok(scenes) => say!("[cw] level {map_name}: scenes {scenes:?}"),
        Err(e) => { err!("[boot] level {map_name}: {e}"); return 1; }
    }
    let level = Level::from_world(&map_name, &loader.world);
    // the level's colliders in Jolt (PhysicsBridge.Refresh per collider) and the `server_player` pool prefab of `server_add`
    let t = Instant::now();
    let physics = cw_game::level_physics::LevelPhysics::build(&loader.world);
    let prefab = match cw_anim::player::PlayerPrefab::from_world(&loader.world, &root, &loader.index) { Ok(p) => p, Err(e) => { err!("[boot] server_player: {e}"); return 1; } };
    say!("[cw] physics: {} colliders in {} ms", physics.colliders.len(), t.elapsed().as_millis());
    // Peer.InitServer
    say!("[cw] Starting server at {}{}", info.port, if info.force_nat { " (NAT)" } else { "" });
    let start = Instant::now();
    let mut last_status = start;
    let mut net: GameNet<EnetServer> = GameNet::new(Box::new(move || start.elapsed().as_secs_f64()));
    net.set_send_rate(cw_game::cvars::N_UPDATERATE as f32);
    let max = cw_game::cvars::N_SERVER_MAX_CONNECTIONS as usize;
    let srv = EnetServer::bind(info.port as u16, max).or_else(|e| {
        say!("[cw] Port ({}) or socket is already in use or failed on creating. ({e})", info.port);
        EnetServer::bind(info.port as u16 + 100, max)
    });
    let srv = match srv { Ok(s) => s, Err(e) => { err!("[net] cannot listen: {e}"); return 1; } };
    net.initialize_server(Some(srv));
    let mut w = World::new(net, backend, info, globals, level, password, lang);
    let entities = cw_game::entities::EntityPrefabs::from_world(&loader.world);
    w.attach_scene(cw_game::objects::Scene { physics, prefab, entities });
    w.user_args = cfg.user_args.clone();
    w.bots.nav.dump_dir = cfg.oracle_dump.clone();
    w.bots.nav.sync_bake = cfg.oracle_clock;
    w.bots.nav.cache_dir = cfg.nav_cache.clone();
    w.oracle_game_frame = cfg.oracle_game_frame;
    if let Some(dir) = cfg.oracle_dump.as_deref() {
        match cw_game::oracle::StateDump::create(dir) { Ok(d) => w.state_dump = Some(d), Err(e) => say!("[cw] warning: oracle dump {dir}: {e}") }
    }
    w.switches.snow = cfg.game.has_value("--snow");
    if cfg.game.has_value("--matches") { w.switches.matches = cfg.game.try_get_value("--matches").parse().ok(); }
    w.anti_cheat_server = cfg.dev.anti_cheat_server != "0";

    let mut last = start.elapsed().as_secs_f64();
    let mut frame = 0u64;
    let mut perf = cfg.perf.map(|every| crate::perf::Perf::new(every, start.elapsed().as_secs_f64()));
    if perf.is_some() { w.frame_profile = Some(Default::default()); w.perf_on = true; }
    let oracle_utc_base = cfg.oracle_utc.unwrap_or_else(|| std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|d| d.as_secs() as i32).unwrap_or(0));
    while !w.quit {
        let now = start.elapsed().as_secs_f64();
        let fps = w.target_frame_rate;
        let delta = if cfg.oracle_clock { 1.0 / fps as f64 } else { now - last };
        last = now;
        // --cw-oracle-clock: GameTime.TicksUsec = (ulong)(Oracle.VirtualSeconds * 1e6), VirtualSeconds = frameCount * 0.05
        // (double), with this frame's frameCount (GameTime.Advance has counted it by the time game code reads the clock)
        w.wall_usec = if cfg.oracle_clock { ((w.time.frame_count.wrapping_add(1).max(0) as f64 * 0.05) * 1e6) as u64 } else { start.elapsed().as_micros() as u64 };
        // HtmlLayer.serverUtc: the master's clock at init plus the time since; the server's own UTC here (oracle: the base plus
        // the whole virtual seconds, `Oracle.VirtualUtc`)
        let real_utc = || std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|d| d.as_secs() as i32).unwrap_or(0);
        w.utc = if cfg.oracle_clock { oracle_utc_base + (w.wall_usec / 1_000_000) as i32 } else { real_utc() };
        let cpu0 = if perf.is_some() { crate::perf::thread_cpu_ns() } else { 0 };
        let t0 = Instant::now();
        w.frame(delta);
        let work = t0.elapsed();
        let cpu = if perf.is_some() { crate::perf::thread_cpu_ns().saturating_sub(cpu0) } else { 0 };
        for l in w.log.drain(..) { say!("{l}"); }
        if let Some(p) = perf.as_mut() {
            if let Some(line) = p.frame(work, cpu, || w.frame_profile.as_ref().map(|f| f.describe()).unwrap_or_default(), start.elapsed().as_secs_f64(), || crate::perf::players(&w)) { say!("{line}"); }
        }
        if let Some(t) = w.net.transport_mut() { for l in t.log.drain(..) { say!("{l}"); } }
        // a [status] line every 5 minutes (events.rs; not under the oracle's virtual clock)
        if !cfg.oracle_clock && last_status.elapsed() >= Duration::from_secs(300) {
            last_status = Instant::now();
            say!("{}", w.ev_status(start.elapsed().as_secs_f64()));
        }
        frame += 1;
        if let Some(n) = cfg.run_frames { if frame >= n { break; } }
        w.net.pace_frame(fps, true, cfg.oracle_clock, || std::thread::sleep(Duration::from_millis(1)));
    }
    let port = w.info.port as u16;
    w.backend.unlist(port);
    let _ = w.backend.wait(Duration::from_secs(2));
    say!("[cw] stopped after {frame} frames");
    0
}
