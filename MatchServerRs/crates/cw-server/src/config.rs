//! Configuration: the drop-in CLI and env of the Godot match server (PLAN.md 4.3, MatchServerRs/run.sh).
//! Sources: `Port/Runtime/CWBoot.cs` (--cw-dedicated, --cw-game-args, --cw-env, --cw-env-file), `Port/Runtime/CmdLine.cs`
//! (--cw-args-file), `Port/WebArchive.cs` (--cw-net server=), `Port/Runtime/Jobs.cs` (--cw-threads / CW_THREADS),
//! `Port/Bots/BotSettings.cs`, `Port/Net/RakNet/UnityNet.cs` (--cw-transport), `Port/Dev/DevFlags.cs` (CW_* switches),
//! `Game/Assembly-CSharp/CommandLineArgs.cs` + `LoadProfile.cs` (the game's own --map/--port/... switches).
use std::collections::HashMap;

/// `GameMode` (Game/Assembly-CSharp/GameMode.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct GameMode(pub i32);
impl GameMode {
    pub const DONT_KNOW: Self = Self(-3);
    pub const NONE: Self = Self(-2);
    pub const ANY: Self = Self(-1);
    pub const DEATHMATCH: Self = Self(0);
    pub const TEAM_ELIMINATION: Self = Self(1);
    pub const TARGET_DESIGNATION: Self = Self(2);
    pub const TACTICAL_CONQUEST: Self = Self(3);
    /// `(GameMode)(int)Enum.Parse(typeof(GameMode), value)`: a case-sensitive name or an integer (any value), whitespace trimmed.
    /// Comma lists are flags syntax in .NET (not a [Flags] enum, but Parse still ORs them): reproduced.
    pub fn parse(s: &str) -> Result<Self, String> {
        let t = s.trim();
        if t.is_empty() { return Err("Must specify valid information for parsing in the string.".into()); }
        let mut v: i32 = 0;
        for part in t.split(',') {
            let p = part.trim();
            let one = match p {
                "dontKnow" => -3, "none" => -2, "any" => -1, "Deathmatch" => 0,
                "TeamElimination" => 1, "TargetDesignation" => 2, "TacticalConquest" => 3,
                _ => p.parse::<i32>().map_err(|_| format!("Requested value '{p}' was not found."))?,
            };
            v |= one;
        }
        Ok(Self(v))
    }
}

/// `CommandLineArgs` (Game/Assembly-CSharp/CommandLineArgs.cs): the game's own switches, split on ' ' and '\n'.
/// `dict.Add` throws on a duplicate key in the original; that is returned as an error here.
#[derive(Default, Debug, Clone)]
pub struct CommandLineArgs { dict: HashMap<String, String>, cmdline: String }
impl CommandLineArgs {
    pub fn new(text: &str) -> Result<Self, String> {
        let mut a = Self { dict: HashMap::new(), cmdline: text.to_string() };
        for tok in text.split([' ', '\n']) {
            if tok.contains("--") {
                let parts: Vec<&str> = tok.split('=').collect();
                let clean = |s: &str| s.replace(' ', "").replace('\n', "");
                let (k, v) = if parts.len() == 2 { (clean(parts[0]), clean(parts[1])) } else { (clean(parts[0]), String::new()) };
                if a.dict.insert(k.clone(), v).is_some() { return Err(format!("An item with the same key has already been added. Key: {k}")); }
            }
        }
        Ok(a)
    }
    pub fn has_value(&self, key: &str) -> bool { self.dict.contains_key(key) }
    pub fn try_get_value(&self, key: &str) -> String { self.dict.get(key).cloned().unwrap_or_default() }
    pub fn cmdline(&self) -> &str { &self.cmdline }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Transport { Enet, Raknet }

/// `BotSettings` command-line values (Port/Bots/BotSettings.cs `ParseCommandLine`)
#[derive(Clone, Debug)]
pub struct BotCli { pub quota: i32, pub fill_mode: bool, pub difficulty: i32, pub join_after_player: bool, pub chatter: bool, pub debug: bool }
impl Default for BotCli { fn default() -> Self { Self { quota: 0, fill_mode: true, difficulty: 1, join_after_player: true, chatter: true, debug: false } } }
/// `BotSettings.ParseDifficulty`
pub fn parse_difficulty(v: &str) -> i32 {
    match v.trim().to_lowercase().as_str() {
        "easy" => 0, "normal" => 1, "hard" => 2, "expert" => 3, "mixed" => -1,
        o => o.parse::<i32>().map(|d| d.clamp(-1, 3)).unwrap_or(1),
    }
}

#[derive(Clone, Debug)]
pub struct DevFlags {
    pub net_log: bool,
    /// CW_AC: unset = "1"
    pub anti_cheat: String,
    pub anti_cheat_log: bool,
    /// CW_ACSERVER: unset/1 = kick when the counter does not advance within 5 s, "strict" = also on a violation bit, 0 = accept all
    pub anti_cheat_server: String,
}

#[derive(Clone, Debug)]
pub struct Config {
    pub dedicated: bool,
    /// `--cw-net server=<host:port>` (backend base, MasterServer or LegacyBackend); `record` is a client-only mode
    pub backend: Option<String>,
    pub game_args: String,
    pub game: CommandLineArgs,
    pub transport: Transport,
    pub debug: bool,
    pub bots: BotCli,
    pub threads: usize,
    pub login_email: Option<String>,
    /// never logged
    pub login_pass: Option<String>,
    pub converted_root: Option<String>,
    pub cdn_dir: Option<String>,
    pub dev: DevFlags,
    /// oracle hooks (PLAN.md 3.1): `--cw-oracle-clock`, `--cw-oracle-dump <dir>`, `--cw-oracle-replay <file>`
    pub oracle_clock: bool,
    pub oracle_dump: Option<String>,
    pub oracle_replay: Option<String>,
    /// `--cw-oracle-game-frame N`: the match starts so that its first fixed steps run in frame N (World::oracle_game_frame)
    pub oracle_game_frame: Option<i32>,
    /// `--cw-oracle-utc <unix seconds>` (default: now): with the oracle clock, `HtmlLayer.serverUtc` is this plus the whole
    /// virtual seconds (the Godot server's `Oracle.VirtualUtc`)
    pub oracle_utc: Option<i32>,
    /// skeleton only: stop after n frames (`--cw-run-frames`)
    pub run_frames: Option<u64>,
    /// phase 2 stub: listen on --port, answer every connection with MsgWelcome, log the rest (`--cw-enet-stub`)
    pub enet_stub: bool,
    /// `--cw-perf [seconds]` (Rust only, Phase 13): a `[perf]` line every N s (default 10): frame work time, RSS, players
    pub perf: Option<f64>,
    /// `CmdLine.UserArgs` (the arguments plus the `--cw-args-file` lines)
    pub user_args: Vec<String>,
    /// `--cw-nav-cache <dir>` / `CW_NAV_CACHE` (Rust only): baked navmeshes are kept and reused there. Default
    /// `$XDG_CACHE_HOME/cw-match-server/navmesh` or `~/.cache/cw-match-server/navmesh`; `off` (or no home) = always bake.
    /// Never used with `--cw-oracle-clock`, so the oracle gate always bakes.
    pub nav_cache: Option<std::path::PathBuf>,
    /// `--cw-log-dir DIR`: the log files (logs.rs); none = the terminal only. `--cw-log-keep-days N` (default 30, 0 = all)
    pub log_dir: Option<std::path::PathBuf>,
    pub log_keep_days: u32,
    /// `--cw-match "<game args>"`, repeatable (Rust only): one process hosts several matches, one thread each, every
    /// one with its own game args (as `--cw-game-args`; each needs its own `--port`) and the shared rest of the switches
    pub matches: Vec<String>,
}

/// the default navmesh cache folder
fn default_nav_cache() -> Option<std::path::PathBuf> {
    let base = env_nonempty("XDG_CACHE_HOME").map(std::path::PathBuf::from)
        .or_else(|| env_nonempty("HOME").map(|h| std::path::Path::new(&h).join(".cache")))?;
    Some(base.join("cw-match-server").join("navmesh"))
}

fn env(n: &str) -> Option<String> { std::env::var(n).ok() }
fn env_nonempty(n: &str) -> Option<String> { env(n).filter(|s| !s.is_empty()) }

/// `--cw-env KEY=VALUE` / `--cw-env-file PATH` (CWBoot.ApplyEnvArgs): set process env before anything reads it.
fn apply_env_args(args: &[String]) {
    fn set(kv: &str) {
        if let Some(eq) = kv.find('=') {
            if eq > 0 {
                // SAFETY: called once at start, before any other thread exists
                unsafe { std::env::set_var(kv[..eq].trim(), kv[eq + 1..].trim()); }
            }
        }
    }
    let mut k = 0;
    while k + 1 < args.len() {
        if args[k] == "--cw-env" { k += 1; set(&args[k]); }
        else if args[k] == "--cw-env-file" {
            k += 1;
            match std::fs::read_to_string(&args[k]) {
                Ok(t) => for line in t.lines() { if !line.trim_start().starts_with('#') { set(line); } },
                Err(e) => eprintln!("[boot] --cw-env-file {}: {}", args[k], e),
            }
        }
        k += 1;
    }
}

/// `CmdLine.Build`: the arguments plus the lines of `--cw-args-file PATH`
fn build_args(args: Vec<String>) -> Vec<String> {
    let mut all = args.clone();
    let mut k = 0;
    while k + 1 < args.len() {
        if args[k] == "--cw-args-file" {
            match std::fs::read_to_string(&args[k + 1]) {
                Ok(t) => for raw in t.lines() { let l = raw.trim(); if !l.is_empty() && !l.starts_with('#') { all.push(l.to_string()); } },
                Err(e) => eprintln!("[boot] --cw-args-file {}: {}", args[k + 1], e),
            }
        }
        k += 1;
    }
    all
}

impl Config {
    pub fn from_args(raw: Vec<String>) -> Result<Self, String> {
        apply_env_args(&raw);
        let args = build_args(raw);
        let mut c = Config {
            dedicated: false, backend: None, game_args: String::new(), game: CommandLineArgs::default(), transport: Transport::Enet,
            debug: false, bots: BotCli::default(), threads: 4, login_email: None, login_pass: None, converted_root: None, cdn_dir: None,
            dev: DevFlags { net_log: false, anti_cheat: "1".into(), anti_cheat_log: false, anti_cheat_server: "1".into() },
            oracle_clock: false, oracle_dump: None, oracle_replay: None, oracle_game_frame: None, oracle_utc: None, run_frames: None, enet_stub: false, perf: None,
            user_args: args.clone(), nav_cache: None, matches: Vec::new(), log_dir: None, log_keep_days: 30,
        };
        let mut nav_cache = env_nonempty("CW_NAV_CACHE");
        // env first (Jobs.Init: env then the switch overrides)
        if let Some(n) = env("CW_THREADS").and_then(|v| v.trim().parse::<i64>().ok()) { c.threads = n.max(0) as usize; }
        c.login_email = env_nonempty("CW_LOGIN_EMAIL");
        c.login_pass = env_nonempty("CW_LOGIN_PASS");
        c.converted_root = env_nonempty("CW_CONVERTED_ROOT");
        c.cdn_dir = env_nonempty("CW_CDN_DIR");
        c.dev.net_log = env("CW_NETLOG").as_deref() == Some("1");
        if let Some(v) = env("CW_AC") { c.dev.anti_cheat = v; }
        c.dev.anti_cheat_log = env("CW_AC_LOG").as_deref() == Some("1");
        if let Some(v) = env("CW_ACSERVER") { c.dev.anti_cheat_server = v; }

        let mut i = 0;
        while i < args.len() {
            let a = args[i].as_str();
            let next = args.get(i + 1).map(|s| s.as_str());
            match a {
                "--cw-dedicated" => c.dedicated = true,
                "--cw-debug" => c.debug = true,
                "--cw-game-args" => if let Some(v) = next { c.game_args = v.to_string(); },
                "--cw-net" => if let Some(v) = next {
                    if let Some(s) = v.strip_prefix("server=") { c.backend = Some(s.trim_end_matches('/').to_string()); }
                },
                // UnityNet: `--cw-transport raknet` (anything else keeps ENet)
                "--cw-transport" => if next == Some("raknet") { c.transport = Transport::Raknet; },
                "--cw-threads" => if let Some(n) = next.and_then(|v| v.parse::<i64>().ok()) { c.threads = n.max(0) as usize; },
                "--cw-bot-quota" => if let Some(v) = next { c.bots.quota = v.parse().unwrap_or(0); },
                "--cw-bot-quota-mode" => if let Some(v) = next { c.bots.fill_mode = !v.eq_ignore_ascii_case("normal"); },
                "--cw-bot-difficulty" => if let Some(v) = next { c.bots.difficulty = parse_difficulty(v); },
                "--cw-bot-join-after-player" => if let Some(v) = next { c.bots.join_after_player = v != "0" && !v.eq_ignore_ascii_case("false"); },
                "--cw-bot-chatter" => if let Some(v) = next { c.bots.chatter = v != "0" && !v.eq_ignore_ascii_case("false"); },
                "--cw-bot-debug" => if let Some(v) = next { c.bots.debug = v == "1" || v.eq_ignore_ascii_case("true"); },
                "--cw-oracle-clock" => c.oracle_clock = true,
                "--cw-perf" => c.perf = Some(next.and_then(|v| v.parse::<f64>().ok()).filter(|v| *v > 0.0).unwrap_or(10.0)),
                "--cw-oracle-dump" => c.oracle_dump = next.map(String::from),
                "--cw-oracle-replay" => c.oracle_replay = next.map(String::from),
                "--cw-oracle-game-frame" => c.oracle_game_frame = next.and_then(|v| v.parse().ok()),
                "--cw-oracle-utc" => c.oracle_utc = next.and_then(|v| v.parse().ok()),
                "--cw-enet-stub" => c.enet_stub = true,
                "--cw-run-frames" => c.run_frames = next.and_then(|v| v.parse().ok()),
                "--cw-nav-cache" => if let Some(v) = next { nav_cache = Some(v.to_string()); },
                "--cw-match" => if let Some(v) = next { c.matches.push(v.to_string()); },
                "--cw-log-dir" => if let Some(v) = next { c.log_dir = (v != "off" && !v.is_empty()).then(|| v.into()); },
                "--cw-log-keep-days" => if let Some(v) = next.and_then(|v| v.parse().ok()) { c.log_keep_days = v; },
                _ => {}
            }
            i += 1;
        }
        // Jobs.Init: Math.Clamp(n, 1, max(1, ProcessorCount))
        let cores = std::thread::available_parallelism().map(|n| n.get()).unwrap_or(1).max(1);
        c.threads = c.threads.clamp(1, cores);
        // CWBoot merges --cw-game-args into the game's CommandLineArgs (text appended after the existing command line)
        c.game = CommandLineArgs::new(&c.game_args)?;
        c.nav_cache = match nav_cache.as_deref() {
            _ if c.oracle_clock => None,
            Some(v) if v.eq_ignore_ascii_case("off") || v == "0" => None,
            Some(v) => Some(std::path::PathBuf::from(v)),
            None => default_nav_cache(),
        };
        if !c.matches.is_empty() {
            if c.oracle_clock || c.oracle_dump.is_some() || c.oracle_replay.is_some() { return Err("--cw-match: one match per process with the oracle switches".into()); }
            for m in &c.matches { CommandLineArgs::new(m)?; }
        }
        Ok(c)
    }

    /// the configuration of one `--cw-match` of a multi-match process
    pub fn for_match(&self, game_args: &str) -> Result<Config, String> {
        let mut c = self.clone();
        c.game_args = game_args.to_string();
        c.game = CommandLineArgs::new(game_args)?;
        c.matches.clear();
        Ok(c)
    }

    /// `Peer.Info` values from the game's switches (`LoadProfile.ServerInit`)
    pub fn game_mode(&self) -> Option<Result<GameMode, String>> {
        if self.game.has_value("--mode") { Some(GameMode::parse(&self.game.try_get_value("--mode"))) } else { None }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn v(a: &[&str]) -> Vec<String> { a.iter().map(|s| s.to_string()).collect() }

    #[test]
    fn run_sh_arguments_parse() {
        let c = Config::from_args(v(&["--cw-net", "server=127.0.0.1:18090", "--cw-dedicated", "--cw-game-args",
            "--map=bay7 --port=27015 --maxPlayers=12 --gameName=CW_Server --mode=TeamElimination --pass=x --ip=1.2.3.4",
            "--cw-transport", "raknet", "--cw-debug", "--cw-bot-quota", "8", "--cw-bot-difficulty", "hard", "--cw-bot-quota-mode", "normal",
            "--cw-bot-join-after-player", "0", "--cw-bot-chatter", "false", "--cw-bot-debug", "1", "--cw-threads", "2"])).unwrap();
        assert!(c.dedicated && c.debug);
        assert_eq!(c.backend.as_deref(), Some("127.0.0.1:18090"));
        assert_eq!(c.transport, Transport::Raknet);
        assert_eq!(c.game.try_get_value("--map"), "bay7");
        assert_eq!(c.game.try_get_value("--port"), "27015");
        assert_eq!(c.game_mode(), Some(Ok(GameMode::TEAM_ELIMINATION)));
        assert_eq!((c.bots.quota, c.bots.difficulty, c.bots.fill_mode, c.bots.join_after_player, c.bots.chatter, c.bots.debug), (8, 2, false, false, false, true));
        assert!(c.threads >= 1 && c.threads <= 2);
    }
    #[test]
    fn several_matches_and_nav_cache() {
        let c = Config::from_args(v(&["--cw-dedicated", "--cw-match", "--map=bay7 --port=27015", "--cw-match", "--map=site --port=27016 --mode=TeamElimination",
            "--cw-nav-cache", "/tmp/nc"])).unwrap();
        assert_eq!(c.matches.len(), 2);
        let m = c.for_match(&c.matches[1]).unwrap();
        assert_eq!((m.game.try_get_value("--map"), m.game.try_get_value("--port")), ("site".to_string(), "27016".to_string()));
        assert!(m.matches.is_empty());
        assert_eq!(c.nav_cache.as_deref(), Some(std::path::Path::new("/tmp/nc")));
        assert!(Config::from_args(v(&["--cw-match", "--map=a", "--cw-oracle-clock"])).is_err());
        assert_eq!(Config::from_args(v(&["--cw-nav-cache", "off"])).unwrap().nav_cache, None);
        assert_eq!(Config::from_args(v(&["--cw-nav-cache", "/x", "--cw-oracle-clock"])).unwrap().nav_cache, None);
    }
    #[test]
    fn mode_by_number_and_name() {
        assert_eq!(GameMode::parse("2"), Ok(GameMode::TARGET_DESIGNATION));
        assert_eq!(GameMode::parse(" Deathmatch "), Ok(GameMode::DEATHMATCH));
        assert!(GameMode::parse("deathmatch").is_err()); // Enum.Parse is case sensitive
        assert!(GameMode::parse("").is_err());
    }
    #[test]
    fn duplicate_switch_is_the_originals_exception() {
        assert!(CommandLineArgs::new("--map=a --map=b").is_err());
        let a = CommandLineArgs::new("--hidden --x=1=2").unwrap();
        assert!(a.has_value("--hidden") && a.try_get_value("--hidden").is_empty());
        assert_eq!(a.try_get_value("--x"), ""); // three parts: value dropped, as in the original
    }
    #[test]
    fn difficulty_names() {
        assert_eq!(parse_difficulty("Mixed"), -1);
        assert_eq!(parse_difficulty("7"), 3);
        assert_eq!(parse_difficulty("zzz"), 1);
    }
}
