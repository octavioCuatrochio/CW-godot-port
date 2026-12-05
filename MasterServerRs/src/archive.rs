//! The recorded original-server answers (CW_Godot/data/server/archive.jsonl; LegacyBackend Archive.cs + GameData.cs),
//! written by the port's `--cw-net record` (reads only). Matching is the same as the port's WebArchive.Find: same method,
//! path and parameter names (volatile expire/sig ignored); most equal parameter values, then same body; later
//! recordings win ties.
use crate::json::{self, Obj};
use crate::util;
use base64::Engine;
use base64::engine::general_purpose::STANDARD as B64;
use serde::Deserialize;
use serde_json::Value;
use std::collections::HashMap;
use std::io::BufRead;
use std::path::Path;
use std::sync::{Arc, Mutex};

#[derive(Deserialize)]
struct Line {
	method: String,
	url: String,
	#[serde(default)]
	body: Option<String>,
	status: i32,
	#[serde(default)]
	message: Option<String>,
	#[serde(default)]
	headers: Option<Vec<Vec<Option<String>>>>,
	#[serde(default)]
	data: Option<String>,
}

pub struct Entry {
	pub method: String,
	pub path: String,
	/// name -> raw value (expire/sig dropped)
	pub query: HashMap<String, String>,
	pub body: String,
	pub status: i32,
	pub message: String,
	pub headers: Vec<(String, String)>,
	pub data: Vec<u8>,
}

impl Entry {
	fn is_adm(&self, name: &str) -> bool {
		self.status == 200 && self.path.ends_with("adm.php") && self.query.get("q").is_some_and(|q| util::unescape(q) == name)
	}
}

#[derive(Default)]
pub struct Archive {
	pub entries: Vec<Entry>,
	/// unescaped q -> index of the latest 200 adm.php answer
	adm: HashMap<String, usize>,
	/// parsed adm.php answers, read-only (GameData's settings, weapon mod tables, camo table)
	parsed: Mutex<HashMap<String, Arc<Option<Value>>>>,
}

/// the query of an URL as Archive.Query reads it: name -> raw value (expire/sig dropped)
pub fn query(q: &str) -> HashMap<String, String> {
	let mut d = HashMap::new();
	for p in q.trim_start_matches('?').split('&') {
		if p.is_empty() {
			continue;
		}
		let (k, v) = p.split_once('=').unwrap_or((p, ""));
		if k != "expire" && k != "sig" {
			d.insert(k.to_string(), v.to_string());
		}
	}
	d
}

impl Archive {
	pub fn open(file: &Path) -> Archive {
		let mut a = Archive::default();
		let Ok(f) = std::fs::File::open(file) else {
			util::log(&format!("no archive at {}", file.display()));
			return a;
		};
		for line in std::io::BufReader::new(f).lines() {
			let Ok(line) = line else { break };
			if line.trim().is_empty() {
				continue;
			}
			let Ok(r) = serde_json::from_str::<Line>(&line) else { continue };
			// scheme://host[:port]/path?query
			let rest = r.url.split_once("://").map_or(&*r.url, |(_, x)| x);
			let (hp, q) = rest.split_once('?').unwrap_or((rest, ""));
			let path = hp.find('/').map_or("/", |i| &hp[i..]);
			a.push(Entry {
				method: r.method,
				path: path.to_string(),
				query: query(q),
				body: r.body.unwrap_or_default(),
				status: r.status,
				message: r.message.unwrap_or_else(|| "OK".into()),
				headers: r
					.headers
					.unwrap_or_default()
					.into_iter()
					.filter_map(|h| Some((h.first()?.clone()?, h.get(1).cloned().flatten().unwrap_or_default())))
					.collect(),
				data: B64.decode(r.data.as_deref().unwrap_or("")).unwrap_or_default(),
			});
		}
		a
	}

	pub fn push(&mut self, e: Entry) {
		if e.status == 200 && e.path.ends_with("adm.php")
			&& let Some(q) = e.query.get("q") {
				self.adm.insert(util::unescape(q), self.entries.len());
			}
		self.entries.push(e);
	}

	/// test archive: (adm q, answer)
	pub fn with_adm(entries: &[(&str, &str)]) -> Archive {
		let mut a = Archive::default();
		for (q, d) in entries {
			a.push(Entry {
				method: "POST".into(),
				path: "/adm.php".into(),
				query: HashMap::from([("q".to_string(), q.to_string())]),
				body: String::new(),
				status: 200,
				message: "OK".into(),
				headers: vec![],
				data: d.as_bytes().to_vec(),
			});
		}
		a
	}

	pub fn find(&self, method: &str, path: &str, q: &HashMap<String, String>, bodies: &[String]) -> Option<&Entry> {
		let mut best = None;
		let mut best_score = -1;
		for e in &self.entries {
			if e.method != method || e.path != path || e.query.len() != q.len() || !q.keys().all(|k| e.query.contains_key(k)) {
				continue;
			}
			let score = 2 * q.iter().filter(|(k, v)| e.query[*k] == **v).count() as i32 + i32::from(bodies.contains(&e.body));
			if score >= best_score {
				best = Some(e);
				best_score = score;
			}
		}
		best
	}

	/// the recorded adm.php?q=<name> answer, bytes as recorded
	pub fn adm_bytes(&self, name: &str) -> Option<&[u8]> {
		self.adm.get(name).map(|&i| self.entries[i].data.as_slice())
	}

	/// GameData.Recorded: the latest recorded adm.php answer for q, parsed (a copy)
	pub fn recorded(&self, q: &str) -> Option<Obj> {
		json::parse_obj(&String::from_utf8_lossy(self.adm_bytes(q)?))
	}

	/// the same, parsed once and shared (read-only uses)
	pub fn recorded_shared(&self, q: &str) -> Arc<Option<Value>> {
		let mut c = self.parsed.lock().unwrap();
		c.entry(q.to_string())
			.or_insert_with(|| {
				let e = self.entries.iter().rev().find(|e| e.is_adm(q));
				Arc::new(e.and_then(|e| json::parse(&String::from_utf8_lossy(&e.data))))
			})
			.clone()
	}

	/// the last recorded answer with this ?action= and status 200
	pub fn last_action(&self, action: &str) -> Option<&Entry> {
		self.entries.iter().rev().find(|e| e.status == 200 && e.query.get("action").is_some_and(|a| a == action))
	}

	/// Profile's seed of last resort: the latest recorded `load`
	pub fn recorded_load(&self) -> Option<Obj> {
		json::parse_obj(&String::from_utf8_lossy(&self.last_action("load")?.data))
	}

	/// GameData.Setting: setting/<name>, parsed once (logged when not recorded)
	pub fn setting(&self, name: &str) -> Arc<Option<Value>> {
		let q = format!("setting/{name}");
		let known = self.parsed.lock().unwrap().contains_key(&q);
		let v = self.recorded_shared(&q);
		if !known && v.is_none() {
			util::log(&format!("no recorded setting/{name}"));
		}
		v
	}

	/// GameData.G: a Globals field as the client reads it (the client's default when the server sent none)
	pub fn g(&self, key: &str, client_default: i32) -> i32 {
		match (*self.setting("getGlobals")).as_ref().and_then(|g| g.get(key)) {
			Some(v @ (Value::Number(_) | Value::String(_) | Value::Bool(_))) => json::num(Some(v)) as i32,
			_ => client_default,
		}
	}

	/// GameData.Gf
	pub fn gf(&self, key: &str, client_default: f64) -> f64 {
		match (*self.setting("getGlobals")).as_ref().and_then(|g| g.get(key)) {
			Some(v @ (Value::Number(_) | Value::String(_) | Value::Bool(_))) => json::num(Some(v)),
			_ => client_default,
		}
	}

	/// GameData.GArr: Globals[key][i], -1 when there is none
	pub fn g_arr(&self, key: &str, i: i32) -> i32 {
		match (*self.setting("getGlobals")).as_ref().and_then(|g| g.get(key)) {
			Some(Value::Array(a)) if i >= 0 && (i as usize) < a.len() => json::num(Some(&a[i as usize])) as i32,
			_ => -1,
		}
	}

	/// recorded rating tables (getrating ... / getSeasonRating): user_id -> repa, for vote's new_repa
	pub fn recorded_repa(&self, user_id: &str) -> Option<i32> {
		for e in self.entries.iter().rev() {
			if e.status != 200 || !e.query.get("action").is_some_and(|a| a.to_lowercase().starts_with("get") && a.contains("ating")) {
				continue;
			}
			let Some(j) = json::parse(&String::from_utf8_lossy(&e.data)) else { continue };
			let Some(Value::Array(rows)) = j.get("data") else { continue };
			for r in rows {
				if json::text(r.get("user_id")).as_deref() == Some(user_id)
					&& let Some(v @ (Value::Number(_) | Value::String(_) | Value::Bool(_))) = r.get("repa") {
						return Some(json::num(Some(v)) as i32);
					}
			}
		}
		None
	}
}
