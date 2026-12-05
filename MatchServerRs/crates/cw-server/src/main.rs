//! cw-match-server: the match server (PLAN.md 4.1 `cw-server`): configuration, logging, then the game (`game_server`).
//! `--cw-enet-stub` runs the Phase 2 transport stub instead.
mod config;
mod game_server;
mod logfile;
mod logs;
mod perf;
mod stub;

/// Log lines keep the oracle's prefixes (`[net]`, `[cw]`, `[ac]`, `[bot]`) so grep-based scripts keep working.
macro_rules! log { ($($a:tt)*) => {{ println!($($a)*); }} }

fn main() {
    let cfg = match config::Config::from_args(std::env::args().skip(1).collect()) {
        Ok(c) => c,
        Err(e) => { eprintln!("[boot] bad arguments: {e}"); std::process::exit(2); }
    };
    // log files: from here on everything printed also goes to the file (logs.rs)
    let capture = cfg.log_dir.as_ref().and_then(|dir| {
        let port = if cfg.matches.is_empty() { cfg.game.try_get_value("--port") }
            else { cfg.matches.first().and_then(|m| cfg.for_match(m).ok()).map(|m| m.game.try_get_value("--port")).unwrap_or_default() };
        let prefix = if port.is_empty() { "match".to_string() } else { format!("match-{port}") };
        let started = logfile::LogFile::new(dir.clone(), &prefix, cfg.log_keep_days).and_then(logs::start);
        match started {
            Ok(c) => Some((c, dir.join(format!("{prefix}-YYYY-MM-DD.log")))),
            Err(e) => { eprintln!("[cw] --cw-log-dir {}: {e} (terminal only)", dir.display()); None }
        }
    });
    let code = run(&cfg, capture.as_ref().map(|c| c.1.display().to_string()));
    if let Some((c, _)) = capture { c.finish(); }
    std::process::exit(code);
}

fn run(cfg: &config::Config, log_file: Option<String>) -> i32 {
    log!("[cw] cw-match-server {} (rust), pid {}", env!("CARGO_PKG_VERSION"), std::process::id());
    if let Some(f) = log_file { log!("[cw] log file {f}"); }
    log!("[cw] dedicated={} transport={:?} threads={} backend={:?} debug={}", cfg.dedicated, cfg.transport, cfg.threads, cfg.backend, cfg.debug);
    log!("[cw] game args: {}", cfg.game_args);
    // the `[bots] quota` line is BotSettings.ParseCommandLine's (the first BotManager tick)
    if !cfg.dedicated {
        eprintln!("[cw] this binary is the dedicated match server: pass --cw-dedicated");
        return 2;
    }
    if cfg.enet_stub { stub::run(cfg); return 0; }
    let code = if cfg.matches.is_empty() { game_server::run(cfg, "") } else { run_matches(cfg) };
    log!("[cw] exit code {code}");
    code
}

/// `--cw-match` x N: every match on its own thread (no state is shared between `World`s: each has its own level,
/// physics, ENet host and backend client). The process ends when every match has; the exit code is the worst one.
fn run_matches(cfg: &config::Config) -> i32 {
    let mut handles = Vec::new();
    for (i, args) in cfg.matches.iter().enumerate() {
        let one = match cfg.for_match(args) { Ok(c) => c, Err(e) => { eprintln!("[boot] --cw-match {args:?}: {e}"); return 2; } };
        let port = one.game.try_get_value("--port");
        let pfx = if port.is_empty() { format!("[m{i}] ") } else { format!("[m{port}] ") };
        log!("[cw] match {i}: {args}");
        let h = std::thread::Builder::new().name(format!("CW Match {i}")).spawn(move || game_server::run(&one, &pfx));
        match h { Ok(h) => handles.push(h), Err(e) => { eprintln!("[boot] match thread: {e}"); return 1; } }
    }
    handles.into_iter().map(|h| h.join().unwrap_or(101)).max().unwrap_or(0)
}
