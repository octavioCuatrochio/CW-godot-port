//! The match servers players can join, in memory (ServerList.cs): a server registers and then re-registers (heartbeat)
//! every few seconds while it runs; one that stops for longer than serverTtlSeconds drops off. Key = ip:port, ip as seen
//! by the master.
use crate::config::Config;
use crate::json::{self, Obj};
use crate::util::Utc;
use serde_json::Value;
use indexmap::IndexMap;
use std::sync::Mutex;

#[derive(Clone)]
struct Entry {
	ip: String,
	port: i32,
	official: bool,
	info: Obj,
	/// the game's own HostInfo JSON (Peer.Info.ToJSON()) with the master's ip/port, for the game API's host list
	host_info: Option<Obj>,
	seen: Utc,
}

/// fields a match server may set; anything else in the body is ignored
const FIELDS: [&str; 11] = ["name", "map", "mode", "players", "maxPlayers", "passworded", "minLevel", "maxLevel", "hardcore", "region", "version"];

/// HostInfo.Convert's fields: all a hostInfo may carry (HARDENING.md). Values: strings up to 64 characters, numbers,
/// booleans; anything else is dropped, so a community server cannot put megabytes or odd types into every player's list
const HOST_INFO_FIELDS: [&str; 21] = [
	"name", "playerCount", "spectatorCount", "loadPlayerCount", "maxPlayers", "minLevel", "maxLevel", "mapIndex", "gameMode", "ranked",
	"hardcore", "skip", "testVip", "hidden", "forceNAT", "password", "debug", "ip", "port", "proto", "platform",
];
/// community servers listed at once, from all addresses together
const MAX_COMMUNITY: usize = 500;

fn clean_host_info(hi: &Obj) -> Obj {
	if crate::util::compat() {
		return hi.clone();
	}
	let mut h = Obj::new();
	for f in HOST_INFO_FIELDS {
		match hi.get(f) {
			Some(v @ (Value::Number(_) | Value::Bool(_))) => {
				h.insert(f.into(), v.clone());
			}
			Some(Value::String(t)) if crate::util::chars(t) <= 64 => {
				h.insert(f.into(), Value::String(t.clone()));
			}
			_ => {}
		}
	}
	h
}

/// a listing field: short scalars only
fn clean_field(v: &Value) -> Option<Value> {
	if crate::util::compat() {
		return Some(v.clone());
	}
	match v {
		Value::Number(_) | Value::Bool(_) => Some(v.clone()),
		Value::String(t) if crate::util::chars(t) <= 64 => Some(v.clone()),
		_ => None,
	}
}

pub struct ServerList {
	config: Config,
	by_key: Mutex<IndexMap<String, Entry>>,
}

impl ServerList {
	pub fn new(config: Config) -> ServerList {
		ServerList { config, by_key: Mutex::new(IndexMap::new()) }
	}

	pub fn register(&self, ip: &str, body: &Obj, official: bool) -> Result<Obj, String> {
		let proto = json::text(body.get("proto")).unwrap_or_default();
		if !self.config.protocols.contains(&proto) {
			return Err(format!("unsupported proto '{proto}' (this master lists: {})", self.config.protocols.join(", ")));
		}
		let port = match json::int32(body.get("port")) {
			Some(p) if (1..=65535).contains(&p) => p,
			_ => return Err("port missing or invalid".into()),
		};
		if !official && !self.config.allow_community_servers {
			return Err("community servers are not accepted here".into());
		}
		let mut info = Obj::new();
		info.insert("proto".into(), Value::String(proto));
		for f in FIELDS {
			if let Some(v) = body.get(f).filter(|v| !v.is_null()).and_then(clean_field) {
				info.insert(f.into(), v);
			}
		}
		let host_info = match body.get("hostInfo") {
			Some(Value::Object(hi)) => {
				let mut h = clean_host_info(hi);
				h.insert("ip".into(), Value::String(ip.into()));
				h.insert("port".into(), json::int(port as i64));
				Some(h)
			}
			_ => None,
		};
		let key = format!("{ip}:{port}");
		let e = Entry { ip: ip.into(), port, official, info, host_info, seen: Utc::now() };
		let mut m = self.by_key.lock().unwrap();
		self.expire(&mut m);
		if !official && !m.contains_key(&key) && m.values().filter(|e| e.ip == ip).count() >= self.config.max_servers_per_ip.max(0) as usize {
			return Err("too many servers from this address".into());
		}
		if !official && !crate::util::compat() && !m.contains_key(&key) && m.values().filter(|e| !e.official).count() >= MAX_COMMUNITY {
			return Err("the community server list is full".into());
		}
		if !m.contains_key(&key) {
			// the Rust match server sends its details in hostInfo (the game's HostInfo), others as plain fields
			let f = |k: &str| json::text(e.info.get(k)).unwrap_or_default();
			let n = |k: &str| json::int32(e.info.get(k)).unwrap_or(0);
			let desc = match &e.host_info {
				Some(h) => {
					let hn = |k: &str| json::int32(h.get(k)).unwrap_or(-1);
					let mode = ["Deathmatch", "TeamElimination", "TargetDesignation", "TacticalConquest"].get(hn("gameMode") as usize).copied().unwrap_or("?");
					format!("\"{}\" map #{} {mode} {}/{} players", json::text(h.get("name")).unwrap_or_default(), hn("mapIndex"), hn("playerCount"), hn("maxPlayers"))
				}
				None => format!("\"{}\" {} {} {}/{} players", f("name"), f("map"), f("mode"), n("players"), n("maxPlayers")),
			};
			crate::util::log(&format!("[servers] listed {key} {desc}, {} ({} listed)", if official { "official" } else { "community" }, m.len() + 1));
		}
		m.insert(key, e.clone());
		Ok(public(&e))
	}

	pub fn unregister(&self, ip: &str, port: i32) -> bool {
		let mut m = self.by_key.lock().unwrap();
		let gone = m.shift_remove(&format!("{ip}:{port}")).is_some();
		if gone {
			crate::util::log(&format!("[servers] unlisted {ip}:{port} (shut down) ({} listed)", m.len()));
		}
		gone
	}

	/// official first, then by name
	pub fn list(&self, proto: Option<&str>) -> Vec<Value> {
		let mut m = self.by_key.lock().unwrap();
		self.expire(&mut m);
		let mut l: Vec<&Entry> = m.values().filter(|e| proto.is_none_or(|p| json::text(e.info.get("proto")).as_deref() == Some(p))).collect();
		let name = |e: &Entry| json::text(e.info.get("name"));
		// C#: OrderByDescending(Official).ThenBy(name), culture order: null first, then case-insensitive, lowercase first
		l.sort_by(|a, b| {
			b.official.cmp(&a.official).then_with(|| match (name(a), name(b)) {
				(None, None) => std::cmp::Ordering::Equal,
				(None, Some(_)) => std::cmp::Ordering::Less,
				(Some(_), None) => std::cmp::Ordering::Greater,
				(Some(x), Some(y)) => x.to_lowercase().cmp(&y.to_lowercase()).then_with(|| y.cmp(&x)),
			})
		});
		l.into_iter().map(|e| Value::Object(public(e))).collect()
	}

	/// is ip:port a listed server (official or not): who may call /v1/players/verify
	pub fn is_listed(&self, ip: &str, port: i32) -> bool {
		let mut m = self.by_key.lock().unwrap();
		self.expire(&mut m);
		m.contains_key(&format!("{ip}:{port}"))
	}

	/// the hostInfo of every listed server that sent one: the game API's ms/?action=list and ?action=gethosts
	pub fn host_infos(&self) -> Vec<Value> {
		let mut m = self.by_key.lock().unwrap();
		self.expire(&mut m);
		m.values().filter_map(|e| e.host_info.clone().map(Value::Object)).collect()
	}

	fn expire(&self, m: &mut IndexMap<String, Entry>) {
		let cutoff = Utc::now().plus_secs(-(self.config.server_ttl_seconds as i64));
		let ttl = self.config.server_ttl_seconds;
		m.retain(|k, e| {
			let keep = e.seen >= cutoff;
			if !keep {
				crate::util::log(&format!("[servers] dropped {k}: no heartbeat for {ttl} s"));
			}
			keep
		});
	}
}

fn public(e: &Entry) -> Obj {
	let mut o = e.info.clone();
	o.insert("ip".into(), Value::String(e.ip.clone()));
	o.insert("port".into(), json::int(e.port as i64));
	o.insert("official".into(), Value::Bool(e.official));
	o
}
