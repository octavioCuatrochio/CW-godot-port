//! CW master server in Rust (README.md): one port, two APIs, like the C# MasterServer. /v1/... = its own JSON API
//! (accounts and login, player profiles, the match-server list, profile import); everything else = the game's web API in
//! its original format (LegacyBackend's code on this server's account store), minus the legacy match servers' calls.
//!   cw-master-server [--port 8080] [--data ./data] [--root ~/Desktop/CW] [--lan] [--trusted-proxy IP]...
//!                    [--log-dir DIR|off] [--log-keep-days 30] [--selftest]
//! A public server: HARDENING.md.
mod accounts;
mod archive;
mod clans;
mod config;
mod game;
mod http;
mod json;
mod logfile;
mod original;
mod profiles;
mod rules;
mod selftest;
mod servers;
mod util;
mod v1;

use std::net::{IpAddr, Ipv4Addr};
use std::path::PathBuf;
use std::sync::Arc;

fn main() {
	let args: Vec<String> = std::env::args().skip(1).collect();
	let arg = |name: &str, def: String| -> String {
		args.iter().position(|a| a == name).and_then(|i| args.get(i + 1)).cloned().unwrap_or(def)
	};
	if args.iter().any(|a| a == "--selftest") {
		std::process::exit(selftest::run());
	}
	let port: u16 = arg("--port", "8080".into()).parse().expect("--port: a port number");
	let root = PathBuf::from(arg("--root", format!("{}/Desktop/CW", std::env::var("HOME").unwrap_or_default())));
	let exe_dir = std::env::current_exe().ok().and_then(|e| e.parent().map(|p| p.to_path_buf())).unwrap_or_default();
	let data_dir = PathBuf::from(arg("--data", exe_dir.join("data").to_string_lossy().into_owned()));
	let lan = args.iter().any(|a| a == "--lan");
	// the reverse proxy in front (HARDENING.md): only it may name the client address (X-Forwarded-For)
	let mut trusted_proxies = vec![];
	for (i, a) in args.iter().enumerate() {
		if a == "--trusted-proxy" {
			match args.get(i + 1).and_then(|v| v.parse::<IpAddr>().ok()) {
				Some(ip) => trusted_proxies.push(ip),
				None => {
					eprintln!("--trusted-proxy: an IP address");
					std::process::exit(1);
				}
			}
		}
	}
	if args.iter().any(|a| a == "--csharp-compat") {
		util::set_compat(true);
		util::log("[master] --csharp-compat: the C# server's behaviour, WITHOUT the public-server protections (tests only)");
	}
	// accounts, profiles and logs are private: files this process creates are readable by its user only
	unsafe { libc::umask(0o077) };

	if let Err(e) = std::fs::create_dir_all(&data_dir) {
		eprintln!("{}: {e}", data_dir.display());
		std::process::exit(1);
	}
	let data_dir = std::fs::canonicalize(&data_dir).unwrap_or(data_dir);
	// log files (README.md, Logs): data/logs by default, one per day, kept 30 days
	let log_dir = arg("--log-dir", data_dir.join("logs").to_string_lossy().into_owned());
	let keep_days: u32 = arg("--log-keep-days", "30".into()).parse().expect("--log-keep-days: a number of days (0 = keep all)");
	if log_dir != "off" {
		match logfile::LogFile::new(PathBuf::from(&log_dir), "master", keep_days) {
			Ok(f) => util::set_log_file(f),
			Err(e) => eprintln!("--log-dir {log_dir}: {e} (logging to stderr only)"),
		}
	}
	// a panic's message goes to the log file too (the HTTP worker survives it: http.rs)
	let default_hook = std::panic::take_hook();
	std::panic::set_hook(Box::new(move |info| {
		util::log_file_only(&format!("PANIC {info}"));
		default_hook(info);
	}));
	util::log(&format!("[master] cw-master-server {} starting, pid {}", env!("CARGO_PKG_VERSION"), std::process::id()));
	let config = config::Config::load(&data_dir).unwrap_or_else(|e| {
		util::log(&format!("[master] FATAL {e}"));
		std::process::exit(1)
	});
	let server_data = root.join("CW_Godot/data/server");
	let archive = Arc::new(archive::Archive::open(&server_data.join("archive.jsonl")));
	let accounts = accounts::Accounts::open(&data_dir).unwrap_or_else(|e| {
		util::log(&format!("[master] FATAL {e}"));
		std::process::exit(1)
	});
	let store = profiles::Store::open(&data_dir, &server_data.join("profile_local.json"), archive.clone());
	let original = original::OriginalServers::new(&config.original_api, &config.original_version);
	let v1 = Arc::new(v1::V1::new(config, accounts, store, original, archive.clone()));
	let _ = v1.data_dir.set(data_dir.clone());
	let game = game::Game::new(v1.clone(), &data_dir);
	for k in &v1.config.official_server_keys {
		if k.len() < 32 {
			util::log("[master] WARNING: an officialServerKeys entry is shorter than 32 characters (use `openssl rand -hex 32`)");
		}
	}
	let credentials = archive.entries.iter().any(|e| ["email", "password"].iter().any(|k| e.query.get(*k).is_some_and(|v| !v.is_empty() && v != "x")));
	if credentials && !util::compat() {
		util::log("[master] WARNING: archive.jsonl holds the recording account's email/password: on a public server use a copy made by tools/scrub_archive.py (HARDENING.md)");
	}
	if lan && trusted_proxies.is_empty() {
		util::log("[master] --lan without --trusted-proxy: fine on a LAN; a public server belongs behind a TLS proxy (HARDENING.md)");
	}

	util::log(&format!(
		"[master] {} recorded responses, data {}, port {port}{}",
		archive.entries.len(),
		data_dir.display(),
		if lan { " (all interfaces)" } else { " (loopback)" }
	));
	util::log(&format!(
		"[master] {} accounts, {} official server keys, community servers {}, trusted proxies {:?}, logs {}",
		v1.accounts.count(),
		v1.config.official_server_keys.len(),
		if v1.config.allow_community_servers { "allowed" } else { "refused" },
		trusted_proxies,
		if log_dir == "off" { "stderr only".to_string() } else { format!("{log_dir} ({keep_days} days)") }
	));
	let bind = if lan { IpAddr::V4(Ipv4Addr::UNSPECIFIED) } else { IpAddr::V4(Ipv4Addr::LOCALHOST) };
	let handler: Arc<dyn Fn(&http::Request) -> http::Response + Send + Sync> = Arc::new(move |r: &http::Request| {
		let p = r.path();
		if p.starts_with("/v1/") || p == "/v1" {
			v1.handle(r)
		} else {
			game.handle(r)
		}
	});
	if let Err(e) = http::serve(bind, port, http::Options { trusted_proxies }, handler) {
		util::log(&format!("[master] FATAL port {port}: {e}"));
		std::process::exit(1);
	}
}
