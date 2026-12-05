//! data/config.json (Config.cs): created with defaults on first run, rewritten on every start (adds new settings, keeps
//! the rest). Same file as the C# server's.
use crate::{json, util};
use serde::{Deserialize, Serialize};
use std::path::Path;

#[derive(Serialize, Deserialize, Clone, Debug)]
#[serde(rename_all = "camelCase", default)]
pub struct Config {
	/// protocols this master lists (a match server registering another one is refused)
	pub protocols: Vec<String>,
	/// match servers must re-register (heartbeat) within this many seconds or they drop off the list
	pub server_ttl_seconds: i32,
	/// keys of official match servers (X-Server-Key on /v1): listed as official, may write profiles. `openssl rand -hex 32`
	pub official_server_keys: Vec<String>,
	/// the C# server's game-API match-server logins; kept so the file stays the same (this server has no game API)
	pub match_server_accounts: Vec<String>,
	/// let anyone list a community server (unofficial, cannot write profiles)
	pub allow_community_servers: bool,
	pub max_servers_per_ip: i32,
	/// importing a profile from the original servers (/v1/auth/import): where, as which client version, how often per IP
	pub original_api: String,
	pub original_version: String,
	pub imports_per_ip_per_hour: i32,
	/// a message for players, shown as a banner on top of the main menu once they are logged in (30 s, or until closed);
	/// empty = none. Served by GET /v1/welcome, which reads it from config.json each time: edit it without a restart
	pub welcome_login_popup: String,
}

impl Default for Config {
	fn default() -> Config {
		Config {
			protocols: vec!["cw-enet/1".into()],
			server_ttl_seconds: 60,
			official_server_keys: vec![],
			match_server_accounts: vec![],
			allow_community_servers: true,
			max_servers_per_ip: 8,
			original_api: "https://gw-01.contractwarsgame.com".into(),
			original_version: "1.6797".into(),
			imports_per_ip_per_hour: 5,
			welcome_login_popup: String::new(),
		}
	}
}

impl Config {
	pub fn load(data_dir: &Path) -> Result<Config, String> {
		let path = data_dir.join("config.json");
		let c = match std::fs::read_to_string(&path) {
			Ok(t) => serde_json::from_str::<Option<Config>>(&t).map_err(|e| format!("{}: {e}", path.display()))?.unwrap_or_default(),
			Err(_) => Config::default(),
		};
		std::fs::write(&path, json::pretty(&c)).map_err(|e| format!("{}: {e}", path.display()))?;
		Ok(c)
	}

	/// welcomeLoginPopup as config.json says now (the file may have been edited since start); `fallback` when it can't be read
	pub fn welcome_now(data_dir: &Path, fallback: &str) -> String {
		std::fs::read_to_string(data_dir.join("config.json"))
			.ok()
			.and_then(|t| serde_json::from_str::<serde_json::Value>(&t).ok())
			.and_then(|v| v.get("welcomeLoginPopup").and_then(|m| m.as_str()).map(|m| m.trim().to_string()))
			.unwrap_or_else(|| fallback.to_string())
	}

	pub fn is_official_key(&self, key: Option<&str>) -> bool {
		match key {
			Some(k) if !k.is_empty() => self.official_server_keys.iter().any(|o| util::fixed_eq(o.as_bytes(), k.as_bytes())),
			_ => false,
		}
	}
}
