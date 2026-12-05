//! CW master server in Rust (README.md): one port, two APIs, like the C# MasterServer. /v1/... = its own JSON API
//! (accounts and login, player profiles, the match-server list, profile import); everything else = the game's web API in
//! its original format (LegacyBackend's code on this server's account store), minus the legacy match servers' calls.
//!   cw-master-server [--port 8080] [--data ./data] [--root ~/Desktop/CW] [--lan] [--selftest]
mod accounts;
mod archive;
mod clans;
mod config;
mod game;
mod http;
mod json;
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

	if let Err(e) = std::fs::create_dir_all(&data_dir) {
		eprintln!("{}: {e}", data_dir.display());
		std::process::exit(1);
	}
	let data_dir = std::fs::canonicalize(&data_dir).unwrap_or(data_dir);
	let config = config::Config::load(&data_dir).unwrap_or_else(|e| {
		eprintln!("{e}");
		std::process::exit(1)
	});
	let server_data = root.join("CW_Godot/data/server");
	let archive = Arc::new(archive::Archive::open(&server_data.join("archive.jsonl")));
	let accounts = accounts::Accounts::open(&data_dir).unwrap_or_else(|e| {
		eprintln!("{e}");
		std::process::exit(1)
	});
	let store = profiles::Store::open(&data_dir, &server_data.join("profile_local.json"), archive.clone());
	let original = original::OriginalServers::new(&config.original_api, &config.original_version);
	let v1 = Arc::new(v1::V1::new(config, accounts, store, original, archive.clone()));
	let game = game::Game::new(v1.clone(), &data_dir);

	util::log(&format!(
		"[master] {} recorded responses, data {}, port {port}{}",
		archive.entries.len(),
		data_dir.display(),
		if lan { " (all interfaces)" } else { " (loopback)" }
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
	if let Err(e) = http::serve(bind, port, handler) {
		eprintln!("port {port}: {e}");
		std::process::exit(1);
	}
}
