//! The game's web API in its original format (LegacyBackend Api.cs, as the C# MasterServer runs it on its own account
//! store): `/?action=`, `clans.php`, `adm.php?q=`, `ms/`. Order: actions answered here -> the recorded original answer
//! -> MISS (logged to data/misses.jsonl). Only registered accounts log in (an unknown email gets result 2001: the
//! launcher offers import / start fresh) and a request without a session gets no account.
//!
//! Not served: the calls only legacy match servers (the Godot server) make: `ms/?action=register|unregister`,
//! `idload` / `idsave`, `adm.php?q=customization/server/load/<id>` and `customization/player/wtask/server_unlock/...`.
//! Match servers use /v1 (MatchServerRs's cw-backend).
use crate::archive;
use crate::clans::Clans;
use crate::http::{Request, Response};
use crate::json::{self, Obj};
use crate::profiles::SaveError;
use crate::rules::Rules;
use crate::util::{self, Utc};
use crate::v1::V1;
use base64::Engine;
use base64::engine::general_purpose::STANDARD as B64;
use serde_json::Value;
use std::collections::HashMap;
use std::io::Write;
use std::path::PathBuf;
use std::sync::{Arc, Mutex};

pub struct Game {
	v1: Arc<V1>,
	clans: Arc<Clans>,
	miss_file: PathBuf,
	/// PHPSESSID -> (account id, last used) (memory: a restart = log in again)
	cookies: Arc<Mutex<HashMap<String, (i64, Utc)>>>,
	miss_lock: Mutex<()>,
}

/// a game session unused this long ends (HARDENING.md)
const COOKIE_IDLE_SECS: i64 = 7 * 86400;
/// game sessions per account (the least recently used go first)
const COOKIES_PER_ACCOUNT: usize = 5;
/// misses.jsonl stops growing here (the log line still says MISS)
const MAX_MISS_FILE: u64 = 64 << 20;

/// a recorded answer anyone may get without a session: the game's tables (settings, weapon/mod tables) and files that
/// are not API calls. Everything else recorded (init, load, friends, ...) was the recording account's own: only a
/// logged-in player gets those as a fallback (HARDENING.md).
fn global_recording(path: &str, adm: Option<&str>) -> bool {
	if let Some(q) = adm {
		return q.starts_with("setting/") || q.starts_with("customization/client/");
	}
	let api = path == "/" || (path.ends_with(".php") && !path.ends_with("getcontentinfo.php")) || path.ends_with("/ms") || path.ends_with("/ms/");
	!api
}

/// a query with the values that can be secrets replaced (logs: HARDENING.md)
fn redacted(target: &str) -> String {
	let Some((path, q)) = target.split_once('?') else { return target.to_string() };
	let secret = ["password", "email", "pass", "hash", "sessionhash", "token", "sig", "secret"];
	let parts: Vec<String> = q
		.split('&')
		.map(|p| match p.split_once('=') {
			Some((k, _)) if secret.contains(&k.to_ascii_lowercase().as_str()) => format!("{k}=*"),
			_ => p.to_string(),
		})
		.collect();
	format!("{path}?{}", parts.join("&"))
}

/// the original's `ss` (AuthData.sharedSecret: the client signs requests with it; nothing here checks the signature):
/// 10 random lowercase letters and digits, new at every login
fn shared_secret() -> String {
	const A: &[u8] = b"abcdefghijklmnopqrstuvwxyz0123456789";
	util::random_bytes(10).iter().map(|b| A[*b as usize % A.len()] as char).collect()
}

const NOT_LOGGED_IN: &str = "{\"result\":1,\"error\":\"not logged in\"}";
const LEGACY_MATCH_SERVER: &str = "{\"result\":1,\"error\":\"legacy match-server call: not served here (match servers use /v1)\"}";

/// RequestCompressed (decompress: true): the reply body is a zlib stream (SimpleZlib.Decompress)
fn zlib(text: &str) -> Response {
	let mut z = flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::default());
	z.write_all(text.as_bytes()).expect("zlib");
	Response::bytes(z.finish().expect("zlib"), "text/html")
}

fn text(o: &Obj) -> Response {
	Response::text(&json::compact(o))
}

impl Game {
	pub fn new(v1: Arc<V1>, data_dir: &std::path::Path) -> Game {
		let clans = Arc::new(Clans::new(data_dir.join("world.json")));
		let cookies: Arc<Mutex<HashMap<String, (i64, Utc)>>> = Arc::new(Mutex::new(HashMap::new()));
		// account deletion (/v1/account/delete): out of clans, game sessions ended
		let (c2, k2, v2) = (clans.clone(), cookies.clone(), v1.clone());
		let _ = v1.on_delete.set(Box::new(move |uid| {
			c2.forget(&v2.store, &v2.accounts, &v2.archive, uid)?;
			k2.lock().unwrap().retain(|_, (u, _)| *u != uid);
			Ok(())
		}));
		Game { v1, clans, miss_file: data_dir.join("misses.jsonl"), cookies, miss_lock: Mutex::new(()) }
	}

	fn uid_for_cookie(&self, header: Option<&str>) -> Option<i64> {
		let header = header.filter(|h| !h.is_empty())?;
		for part in header.split([';', ',']) {
			if let Some(("PHPSESSID", v)) = part.trim().split_once('=') {
				let mut c = self.cookies.lock().unwrap();
				let Some((uid, seen)) = c.get_mut(v) else { continue };
				let uid = *uid;
				if util::compat() {
					return Some(uid);
				}
				let now = Utc::now();
				if *seen < now.plus_secs(-COOKIE_IDLE_SECS) || !self.v1.accounts.exists(uid) {
					c.remove(v);
					return None;
				}
				*seen = now;
				return Some(uid);
			}
		}
		None
	}

	pub fn handle(&self, r: &Request) -> Response {
		let q = archive::query(r.query_string());
		let path = r.path();
		let action = q.get("action").map(|a| util::unescape(a));
		let adm = if path.ends_with("adm.php") { q.get("q").map(|a| util::unescape(a)) } else { None };
		let uid = self.uid_for_cookie(r.header("Cookie"));
		let ms = path.ends_with("/ms/") || path.ends_with("/ms");
		// no session: nothing tied to an account answers (the login, the anti-cheat keepalive and the host list still do);
		// global reads (setting/getMaps ...) still come from the recordings below
		let anonymous_ok = matches!(action.as_deref(), Some("init" | "keepalive" | "gethosts")) || ms;
		if uid.is_none() && !anonymous_ok && (matches!(action.as_deref(), Some("load" | "save" | "idload" | "idsave")) || path.ends_with("clans.php")) {
			return Response::text(NOT_LOGGED_IN);
		}
		let local = if uid.is_none() && !anonymous_ok { None } else { self.local(r, &q, action.as_deref(), adm.as_deref(), uid, ms) };
		let what = action.as_deref().or(adm.as_deref()).unwrap_or("");
		if let Some(res) = local {
			util::log(&format!("{} {} {} [{}] -> local ({})", r.method, path, what, uid.map_or(String::new(), |u| u.to_string()), r.remote_ip));
			return res;
		}
		let body_b64 = if r.body.is_empty() { String::new() } else { B64.encode(&r.body) };
		let bodies = [body_b64, String::from_utf8_lossy(&r.body).into_owned()];
		let may_replay = util::compat() || uid.is_some() || global_recording(path, adm.as_deref());
		if let Some(e) = self.v1.archive.find(&r.method, path, &q, &bodies).filter(|_| may_replay) {
			util::log(&format!("{} {} {} -> recorded {} ({} bytes) ({})", r.method, path, what, e.status, e.data.len(), r.remote_ip));
			return Response {
				status: e.status as u16,
				message: e.message.clone(),
				headers: e.headers.iter().filter(|(k, _)| !k.eq_ignore_ascii_case("set-cookie")).cloned().collect(),
				body: e.data.clone(),
			};
		}
		self.miss(r, action.as_deref().or(adm.as_deref()));
		Response::not_found()
	}

	fn local(&self, r: &Request, q: &HashMap<String, String>, action: Option<&str>, adm: Option<&str>, uid: Option<i64>, ms: bool) -> Option<Response> {
		let v1 = &*self.v1;
		let g = &*v1.archive;
		// legacy match servers' calls (see the top of this file)
		if matches!(action, Some("idload" | "idsave"))
			|| (ms && matches!(action, Some("register" | "unregister")))
			|| adm.is_some_and(|a| a.starts_with("customization/server/load/") || a.starts_with("customization/player/wtask/server_unlock/"))
		{
			return Some(Response::text(LEGACY_MATCH_SERVER));
		}
		if ms && action == Some("list") {
			return Some(self.host_list());
		}
		let profile = uid.map(|u| v1.store.profile_of(u));
		if let Some(adm) = adm {
			// writes the client does not read back, or only checks "result" for, and whose effect no client code defines
			if adm == "customization/player/save"
				|| adm == "suspecter/report"
				|| adm.starts_with("ladder/skill/")
				|| adm.starts_with("customization/player/set_camo_info/")
			{
				return Some(Response::text("{\"result\":0}"));
			}
			let rules = Rules { profile: profile.as_deref()?, g };
			if adm.starts_with("customization/player/save_suits/") {
				return rules.save_suit(adm, &r.body).map(|o| text(&o));
			}
			if adm == "customization/player/load_suits" {
				return rules.load_suits().map(|o| text(&o));
			}
			return rules.handle_adm(adm).map(|o| text(&o));
		}
		match action {
			// HttpMasterServer.RequestHostList (standalone realm): the listed servers, zlib (RequestCompressed)
			Some("gethosts") => return Some(self.host_list()),
			Some("load") => return profile?.load().map(|t| Response::text(&t)),
			Some("save") => {
				return match profile?.save_client(&r.body) {
					Ok(()) => Some(Response::text("{\"result\":0}")),
					Err(SaveError::NoProfile) => None,
					Err(_) => Some(Response::internal_error()),
				};
			}
			// the client's anti-cheat keepalive: the original replies {"result":0,"data":1} and the client only re-inits the
			// session when data is false
			Some("keepalive") => return Some(Response::text("{\"result\":0,\"data\":1}")),
			Some("init") => return self.init(q, &r.remote_ip),
			_ => {}
		}
		let action = action?;
		let uid = uid?;
		if (r.path().ends_with("clans.php") || action == "resetClanRequests")
			&& let Some(rc) = self.clans.handle(&v1.store, &v1.accounts, g, uid, action, q)
		{
			return Some(text(&rc));
		}
		if r.path().ends_with("clans.php") {
			return None;
		}
		Rules { profile: profile.as_deref()?, g }.handle(action, q).map(|o| text(&o))
	}

	/// ms/?action=list, ?action=gethosts: {"updated": true, "hosts": the hostInfo of every /v1-listed server}
	fn host_list(&self) -> Response {
		let mut o = Obj::new();
		o.insert("updated".into(), Value::Bool(true));
		o.insert("hosts".into(), Value::Array(self.v1.servers.host_infos()));
		zlib(&json::compact(&o))
	}

	/// login (InitUser): a new rotating sessionHash (PlayerPrefs "Password"), a session cookie; the rest of the reply =
	/// the recorded original answer
	fn init(&self, q: &HashMap<String, String>, ip: &str) -> Option<Response> {
		let v1 = &*self.v1;
		let e = v1.archive.entries.iter().rev().find(|x| {
			x.status == 200 && x.query.get("action").is_some_and(|a| a == "init") && !x.data.is_empty() && String::from_utf8_lossy(&x.data).contains("\"result\":0")
		})?;
		let email = q.get("email").map(|v| util::unescape(v)).unwrap_or_default();
		let pass = q.get("password").map(|v| util::unescape(v)).unwrap_or_default();
		let hashed = q.get("passHashed").is_some_and(|v| v.eq_ignore_ascii_case("True"));
		let mut j = json::parse_obj(&String::from_utf8_lossy(&e.data))?;
		let guard = &v1.accounts.guard;
		let email_key = crate::accounts::norm_email(&email);
		if !guard.logins_per_ip.take(ip) || !guard.failures_per_email.allows(&email_key) {
			util::log(&format!("[game] login refused: too many attempts ({ip})"));
			return Some(Response::text("{\"result\":1006,\"error\":\"too many logins; try again later\",\"data\":false,\"ss\":\"none\"}"));
		}
		// an email nobody registered -> 2001; the launcher then offers to import the original profile or to start fresh
		// (/v1/auth/import, /v1/auth/register) and logs in again
		if !email.is_empty() && !v1.accounts.is_registered(&email) {
			util::log(&format!("[game] login: email not registered ({ip})"));
			return Some(Response::text("{\"result\":2001,\"error\":\"not registered\",\"data\":false,\"ss\":\"none\"}"));
		}
		let login = if email.is_empty() { None } else { v1.accounts.game_login(&email, &pass, hashed) };
		// a saved (hashed) password that no longer matches: the original refusal (recorded); a typed one: wrong password
		let Some((a, session)) = login else {
			if !email_key.is_empty() {
				guard.failures_per_email.hit(&email_key);
			}
			let who = v1.accounts.id_of(&email_key).map_or("no email".to_string(), |id| format!("account {id}"));
			util::log(&format!("[game] login refused: {who}, {} ({ip})", if hashed { "saved password no longer valid" } else { "wrong password" }));
			return Some(Response::text(if hashed {
				"{\"result\":1007,\"error\":\"wrong hash\",\"data\":false,\"ss\":\"none\"}"
			} else {
				"{\"result\":1001,\"error\":\"wrong email or password\",\"data\":false,\"ss\":\"none\"}"
			}));
		};
		util::log(&format!("[game] login: account {} {} ({ip})", a.id, a.nick));
		let cookie = util::token(16);
		{
			let mut c = self.cookies.lock().unwrap();
			if !util::compat() {
				let now = Utc::now();
				if c.len() > 1000 {
					c.retain(|_, (_, seen)| *seen >= now.plus_secs(-COOKIE_IDLE_SECS));
				}
				let mut mine: Vec<(String, Utc)> = c.iter().filter(|(_, (u, _))| *u == a.id).map(|(k, (_, t))| (k.clone(), *t)).collect();
				mine.sort_by_key(|x| x.1);
				for (k, _) in mine.iter().take((mine.len() + 1).saturating_sub(COOKIES_PER_ACCOUNT)) {
					c.remove(k);
				}
			}
			c.insert(cookie.clone(), (a.id, Utc::now()));
		}
		if !util::compat() {
			j.insert("ss".into(), Value::String(shared_secret()));
		}
		j.insert("user_id".into(), json::int(a.id));
		j.insert("sessionHash".into(), Value::String(session));
		j.insert("hash".into(), a.auth_hash.clone().map_or(Value::Null, Value::String));
		j.insert("time".into(), Value::String(Utc::now().unix_secs().to_string()));
		let mut res = text(&j);
		res.headers.push(("Set-Cookie".into(), format!("PHPSESSID={cookie}; path=/")));
		Some(res)
	}

	fn miss(&self, r: &Request, action: Option<&str>) {
		// never a body or a credential in a log (an init that reached here would carry the password)
		let target = if util::compat() { r.target.clone() } else { redacted(&r.target) };
		if util::compat() {
			let head = String::from_utf8_lossy(&r.body[..r.body.len().min(200)]).into_owned();
			util::log(&format!("MISS {} http://{}{} body={head}", r.method, r.host, r.target));
		} else {
			util::log(&format!("MISS {} http://{}{} ({} body bytes)", r.method, r.host, target, r.body.len()));
		}
		let mut o = Obj::new();
		for (k, v) in [
			("time", Value::String(Utc::now().round_trip())),
			("method", Value::String(r.method.clone())),
			("host", Value::String(r.host.clone())),
			("path", Value::String(r.path().into())),
			("action", Value::String(action.unwrap_or("").into())),
			("target", Value::String(target)),
			("body_len", json::int(r.body.len() as i64)),
		] {
			o.insert(k.into(), v);
		}
		let _g = self.miss_lock.lock().unwrap();
		if !util::compat() && std::fs::metadata(&self.miss_file).is_ok_and(|m| m.len() > MAX_MISS_FILE) {
			return;
		}
		let line = json::compact(&o) + "\n";
		let ok = std::fs::OpenOptions::new().create(true).append(true).open(&self.miss_file).and_then(|mut f| f.write_all(line.as_bytes()));
		if let Err(e) = ok {
			util::log(&format!("ERROR writing {}: {e}", self.miss_file.display()));
		}
	}
}
