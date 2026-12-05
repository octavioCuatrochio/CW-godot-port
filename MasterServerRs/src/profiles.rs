//! Player profiles in the game's own `?action=load` format, data/profiles/<id>.json (Profile.cs, MasterAccounts.cs,
//! FreshProfile). Same files and the same merge as the C# server, so either server can run on the same data dir.
use crate::accounts::Account;
use crate::archive::Archive;
use crate::json::{self, Obj};
use crate::util::{self, Utc};
use serde_json::Value;
use std::collections::HashMap;
use std::io::Read;
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex};

pub struct Profile {
	file: PathBuf,
	seed: PathBuf,
	archive: Arc<Archive>,
	/// contractsTimer hours (Globals; the client reloads the profile when timer_end has passed: ContractsState.DeltaTime)
	contracts_hours: i32,
	p: Mutex<Option<Obj>>,
}

pub enum SaveError {
	NoProfile,
	NotJson,
	NotObject,
}

impl Profile {
	fn get<'a>(&self, slot: &'a mut Option<Obj>) -> Option<&'a mut Obj> {
		if slot.is_none() {
			if let Ok(t) = std::fs::read_to_string(&self.file) {
				*slot = json::parse_obj(&t);
			} else if let Ok(t) = std::fs::read_to_string(&self.seed) {
				util::log(&format!("profile seeded from {}", self.seed.display()));
				*slot = json::parse_obj(&t);
			} else if let Some(rec) = self.archive.recorded_load() {
				util::log("profile seeded from the recorded load");
				*slot = Some(rec);
			}
		}
		slot.as_mut()
	}

	fn write(&self, p: &Obj) {
		if let Err(e) = util::write_file(&self.file, &json::compact(p)) {
			util::log(&format!("ERROR writing {}: {e}", self.file.display()));
		}
	}

	/// Profile.Load(false): the profile text; a new contracts period starts once timer_end has passed (as the original
	/// server did on load: indexes stay, the counters start again)
	pub fn load(&self) -> Option<String> {
		let mut slot = self.p.lock().unwrap();
		let p = self.get(&mut slot)?;
		let hours = self.contracts_hours as i64;
		let mut rolled = false;
		if let Some(Value::Object(ct)) = p.get_mut("data").and_then(|d| d.as_object_mut()).and_then(|d| d.get_mut("contracts"))
			&& hours > 0 {
				let now = Utc::now().unix_secs();
				let mut end = json::num(ct.get("timer_end")) as i64;
				if end <= now {
					while end <= now {
						end += hours * 3600;
					}
					ct.insert("timer_end".into(), json::int(end));
					for k in ["easy_counter", "normal_counter", "hard_counter"] {
						ct.insert(k.into(), json::int(0));
					}
					rolled = true;
				}
			}
		if rolled {
			self.write(p);
		}
		if util::compat() {
			return Some(json::compact(p));
		}
		let mut out = p.clone();
		scrub(&mut out);
		Some(json::compact(&out))
	}

	/// the client's own `?action=save` (SaveProfile: UserInfo.ToJSON(WPAK: false) + "class"). It carries the whole
	/// `data` part, money and XP included, and the original server's rules for it are unknown: so only what a player
	/// picks in the menus is taken (the suits' names and loadouts, the selected suit, settings, class). Money, XP,
	/// unlocks and stats change only through this server's rules and the official match servers (HARDENING.md).
	pub fn save_client(&self, body: &[u8]) -> Result<(), SaveError> {
		if util::compat() {
			return self.save(body, "save");
		}
		let mut slot = self.p.lock().unwrap();
		let p = self.get(&mut slot).ok_or(SaveError::NoProfile)?;
		let saved = match serde_json::from_str::<Value>(&decode(body)) {
			Ok(Value::Object(o)) => o,
			Ok(_) => return Err(SaveError::NotObject),
			Err(_) => return Err(SaveError::NotJson),
		};
		let mut taken = 0;
		if let Some(c) = saved.get("class").and_then(Value::as_i64).filter(|c| (0..=16).contains(c)) {
			p.insert("class".into(), json::int(c));
			taken += 1;
		}
		let (Some(Value::Object(sd)), Some(Value::Object(d))) = (saved.get("data"), p.get_mut("data")) else {
			self.write(p);
			return Ok(());
		};
		let owned = |d: &Obj, w: i64| -> bool {
			w == 127 || w == -1 || d.get("weapons").and_then(|ws| ws.get(w as usize)).is_some_and(|ws| ws.get("unlocked") == Some(&Value::Bool(true)))
		};
		if let Some(v @ (Value::Object(_) | Value::Array(_))) = sd.get("settings")
			&& json::compact(v).len() <= 16 * 1024 {
				let merged = merge(d.get("settings"), v);
				d.insert("settings".into(), merged);
				taken += 1;
			}
		for (k, v) in sd {
			let Some(Value::Object(si)) = (k.starts_with("info") && k.len() <= 6).then_some(v) else { continue };
			let Some(Value::Object(mut suit)) = d.get(k).cloned() else { continue };
			if let Some(Value::String(n)) = si.get("suitName").filter(|n| n.as_str().is_some_and(|n| util::chars(n) <= 32)) {
				suit.insert("suitName".into(), Value::String(n.clone()));
			}
			for f in ["chosenPistol", "chosenGun"] {
				if let Some(w) = si.get(f).and_then(Value::as_i64).filter(|w| owned(d, *w)) {
					suit.insert(f.into(), json::int(w));
				}
			}
			if let Some(Value::Array(ws)) = si.get("WtaskStates").filter(|a| a.as_array().is_some_and(|a| a.len() <= 1024 && a.iter().all(Value::is_boolean))) {
				suit.insert("WtaskStates".into(), Value::Array(ws.clone()));
			}
			d.insert(k.clone(), Value::Object(suit));
			taken += 1;
		}
		if let Some(n) = sd.get("suitNameIndex").map(|v| json::num(Some(v)) as i64).filter(|n| (0..10).contains(n))
			&& d.get(&format!("info{n}")).is_some_and(|s| s.get("unlocked") == Some(&Value::Bool(true)) || n == 0) {
				let keep_text = d.get("suitNameIndex").is_some_and(Value::is_string);
				d.insert("suitNameIndex".into(), if keep_text { Value::String(n.to_string()) } else { json::int(n) });
				taken += 1;
			}
		self.write(p);
		util::log(&format!("save: client save, {taken} player choices kept (money, XP, unlocks: server only)"));
		Ok(())
	}

	/// runs a rule on the stored profile (root object: data/stats/class...) and persists it when the rule changed it
	pub fn mutate<T>(&self, rule: impl FnOnce(&mut Obj) -> Option<(T, bool)>) -> Option<T> {
		let mut slot = self.p.lock().unwrap();
		let p = self.get(&mut slot)?;
		let (reply, changed) = rule(p)?;
		if changed {
			self.write(p);
		}
		Some(reply)
	}

	/// idsave: the body (zlib / plain / json=) merged per top-level key data / stats / class
	pub fn save(&self, body: &[u8], action: &str) -> Result<(), SaveError> {
		let mut slot = self.p.lock().unwrap();
		let p = self.get(&mut slot).ok_or(SaveError::NoProfile)?;
		let text = decode(body);
		let saved = match serde_json::from_str::<Value>(&text) {
			Ok(Value::Object(o)) => o,
			Ok(_) => return Err(SaveError::NotObject),
			Err(_) => return Err(SaveError::NotJson),
		};
		// deep merge: the save omits fields the load format has (weapon "id", daily bonus "result", ...), keep those
		for key in ["data", "stats", "class"] {
			if let Some(v) = saved.get(key).filter(|v| !v.is_null()) {
				let merged = merge(p.get(key), v);
				p.insert(key.into(), merged);
			}
		}
		self.write(p);
		util::log(&format!("{action}: profile saved ({} bytes)", text.encode_utf16().count()));
		Ok(())
	}
}

/// what a save may decompress to (profiles are ~20 KB)
const MAX_DECODED: usize = 4 << 20;

/// Profile.Decode: a zlib stream (ComponentAce SimpleZlib, as HtmlLayer sends saves), else plain text; optionally
/// `json=<urlencoded>`
pub fn decode(body: &[u8]) -> String {
	let mut text = String::new();
	if body.len() > 1 {
		// at most MAX_DECODED bytes come out (a few KB of zlib can expand to gigabytes)
		let mut z = flate2::read::ZlibDecoder::new(body).take(MAX_DECODED as u64 + 1);
		let mut out = Vec::new();
		if z.read_to_end(&mut out).is_ok() && out.len() <= MAX_DECODED {
			text = String::from_utf8_lossy(&out).into_owned();
		}
	}
	if text.is_empty() {
		text = String::from_utf8_lossy(body).into_owned();
	}
	match text.strip_prefix("json=") {
		Some(rest) => util::unescape(rest),
		None => text,
	}
}

/// objects: key by key (fields absent from the save are kept); equal-length arrays: element-wise; else the saved value
fn merge(old: Option<&Value>, saved: &Value) -> Value {
	match (old, saved) {
		(Some(Value::Object(oo)), Value::Object(so)) => {
			let mut r = oo.clone();
			for (k, v) in so {
				let m = if v.is_null() { Value::Null } else { merge(r.get(k), v) };
				r.insert(k.clone(), m);
			}
			Value::Object(r)
		}
		(Some(Value::Array(oa)), Value::Array(sa)) if oa.len() == sa.len() => {
			Value::Array(sa.iter().zip(oa).map(|(s, o)| if s.is_null() { Value::Null } else { merge(Some(o), s) }).collect())
		}
		_ => saved.clone(),
	}
}

/// the profile store (MasterAccounts): one Profile per account, data/fresh_profile.json for new players
pub struct Store {
	profile_dir: PathBuf,
	fresh_file: PathBuf,
	archive: Arc<Archive>,
	contracts_hours: i32,
	profiles: Mutex<HashMap<i64, Arc<Profile>>>,
}

impl Store {
	pub fn open(data_dir: &Path, seed_profile: &Path, archive: Arc<Archive>) -> Store {
		let profile_dir = data_dir.join("profiles");
		let _ = std::fs::create_dir_all(&profile_dir);
		let fresh_file = data_dir.join("fresh_profile.json");
		if !fresh_file.exists()
			&& let Some(seed) = std::fs::read_to_string(seed_profile).ok().and_then(|t| json::parse_obj(&t)) {
				let _ = util::write_atomic(&fresh_file, &json::compact(&fresh_profile(&seed)));
				util::log(&format!(
					"[master] fresh-player profile made from {} -> {} (review it: starting money and unlocks)",
					seed_profile.display(),
					fresh_file.display()
				));
			}
		let contracts_hours = archive.g("contractsTimer", 24);
		Store { profile_dir, fresh_file, archive, contracts_hours, profiles: Mutex::new(HashMap::new()) }
	}

	pub fn profile_of(&self, id: i64) -> Arc<Profile> {
		self.profiles
			.lock()
			.unwrap()
			.entry(id)
			.or_insert_with(|| {
				Arc::new(Profile {
					file: self.profile_dir.join(format!("{id}.json")),
					seed: self.fresh_file.clone(),
					archive: self.archive.clone(),
					contracts_hours: self.contracts_hours,
					p: Mutex::new(None),
				})
			})
			.clone()
	}

	/// account deletion: the profile file and its cached copy
	pub fn delete(&self, id: i64) {
		let mut profiles = self.profiles.lock().unwrap();
		profiles.remove(&id);
		let _ = std::fs::remove_file(self.profile_dir.join(format!("{id}.json")));
	}

	/// a new account's profile: `root` (an imported original profile) or the fresh-player one, made this account's
	pub fn create_profile(&self, a: &Account, root: Option<Obj>) -> Result<(), String> {
		let mut root = match root {
			Some(r) => r,
			None => std::fs::read_to_string(&self.fresh_file)
				.ok()
				.and_then(|t| json::parse_obj(&t))
				.ok_or_else(|| format!("no fresh-player profile at {}", self.fresh_file.display()))?,
		};
		let uid = a.id.to_string();
		json::remove(&mut root, "server_clans");
		root.insert("user_id".into(), Value::String(uid.clone()));
		if let Some(Value::Object(m)) = root.get_mut("server_mastering") {
			m.insert("user_id".into(), Value::String(uid.clone()));
		}
		if let Some(Value::Object(d)) = root.get_mut("data") {
			d.insert("username".into(), Value::String(a.nick.clone()));
			if let Some(Value::Object(c)) = d.get_mut("contracts") {
				c.insert("user_id".into(), Value::String(uid.clone()));
			}
			// clans don't carry over (they live on the original servers)
			d.insert("clanID".into(), json::int(0));
			d.insert("clanTag".into(), Value::String(String::new()));
			d.insert("clan_name".into(), Value::String(String::new()));
			d.insert("isClanLeader".into(), Value::Bool(false));
			d.insert("clan_role".into(), json::int(1));
			d.insert("clan_requests".into(), json::int(0));
			d.insert("clan_message".into(), Value::String(String::new()));
		}
		let mut profiles = self.profiles.lock().unwrap();
		util::write_atomic(&self.profile_dir.join(format!("{uid}.json")), &json::compact(&root)).map_err(|e| e.to_string())?;
		profiles.remove(&a.id);
		Ok(())
	}
}

/// what the original servers put in a load answer that is not the player's to see on this server: keys for the
/// original platform's services (whoever recorded the seed profile had theirs in it)
const SECRET_KEYS: [&str; 3] = ["hops_secret_key", "hops_roulette_prize_key", "xsolla_token"];

/// a profile as served to its player (HARDENING.md): no original-platform keys; a profile not imported from the
/// original servers shows no social identity (the fresh profile came from the recorder's own)
pub fn scrub(p: &mut Obj) {
	for k in SECRET_KEYS {
		json::remove(p, k);
	}
	if !p.contains_key("imported_from")
		&& let Some(Value::Object(so)) = p.get_mut("social") {
			for v in so.values_mut() {
				*v = Value::Null;
			}
		}
}

/// the profile a new player starts with. The original servers' new-player profile was never recorded, so it is the seed
/// profile (a level-0 account) with every bit of progress reset: XP, counters, stats, achievements, awards, clan, contracts.
/// Money and unlocks stay the seed's: set them in data/fresh_profile.json to the remaster's starting values.
pub fn fresh_profile(seed: &Obj) -> Obj {
	let mut p = seed.clone();
	p.retain(|k, _| !k.starts_with("server_"));
	if !util::compat() {
		json::remove(&mut p, "imported_from");
		scrub(&mut p);
	}
	p.insert("newUser".into(), Value::Bool(true));
	if let Some(Value::Object(d)) = p.get_mut("data") {
		for k in [
			"currentXP", "killCount", "deathCount", "winCount", "lossCount", "currentLevel", "hcCurrentXP", "hcKillCount", "hcDeathCount",
			"hcWinCount", "hcLossCount", "friendsAdded", "delta_xp", "delta_cr", "clan_earn", "clan_earn_proc", "clan_place", "repa", "banned",
			"permission",
		] {
			if d.contains_key(k) {
				d.insert(k.into(), json::int(0));
			}
		}
		d.insert("newLevel".into(), json::int(-1));
		d.insert("awards".into(), Value::Object(Obj::new()));
		d.insert("is_suspect".into(), Value::Bool(false));
		d.insert("isWinner".into(), Value::Bool(false));
		d.insert("is_imported".into(), Value::Bool(false));
		d.insert("social_id".into(), Value::String(String::new()));
		if let Some(Value::Array(ach)) = d.get("achievements") {
			let zeros = vec![json::int(0); ach.len()];
			d.insert("achievements".into(), Value::Array(zeros));
		}
		if let Some(Value::Object(c)) = d.get_mut("contracts") {
			for k in ["easy_counter", "normal_counter", "hard_counter"] {
				if c.contains_key(k) {
					c.insert(k.into(), json::int(0));
				}
			}
		}
	}
	if let Some(Value::Object(s)) = p.get_mut("stats") {
		for v in s.values_mut() {
			*v = match v {
				Value::Array(a) => Value::Array(vec![json::int(0); a.len()]),
				_ => json::int(0),
			};
		}
	}
	p
}
