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
	clans: Clans,
	miss_file: PathBuf,
	/// PHPSESSID -> account id (memory: a restart = log in again)
	cookies: Mutex<HashMap<String, i64>>,
	miss_lock: Mutex<()>,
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
		Game {
			v1,
			clans: Clans::new(data_dir.join("world.json")),
			miss_file: data_dir.join("misses.jsonl"),
			cookies: Mutex::new(HashMap::new()),
			miss_lock: Mutex::new(()),
		}
	}

	fn uid_for_cookie(&self, header: Option<&str>) -> Option<i64> {
		let header = header.filter(|h| !h.is_empty())?;
		for part in header.split([';', ',']) {
			if let Some(("PHPSESSID", v)) = part.trim().split_once('=')
				&& let Some(&uid) = self.cookies.lock().unwrap().get(v) {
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
			util::log(&format!("{} {} {} [{}] -> local", r.method, path, what, uid.map_or(String::new(), |u| u.to_string())));
			return res;
		}
		let body_b64 = if r.body.is_empty() { String::new() } else { B64.encode(&r.body) };
		let bodies = [body_b64, String::from_utf8_lossy(&r.body).into_owned()];
		if let Some(e) = self.v1.archive.find(&r.method, path, &q, &bodies) {
			util::log(&format!("{} {} {} -> recorded {} ({} bytes)", r.method, path, what, e.status, e.data.len()));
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
				return match profile?.save(&r.body, "save") {
					Ok(()) => Some(Response::text("{\"result\":0}")),
					Err(SaveError::NoProfile) => None,
					Err(_) => Some(Response::internal_error()),
				};
			}
			// the client's anti-cheat keepalive: the original replies {"result":0,"data":1} and the client only re-inits the
			// session when data is false
			Some("keepalive") => return Some(Response::text("{\"result\":0,\"data\":1}")),
			Some("init") => return self.init(q),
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
	fn init(&self, q: &HashMap<String, String>) -> Option<Response> {
		let v1 = &*self.v1;
		let e = v1.archive.entries.iter().rev().find(|x| {
			x.status == 200 && x.query.get("action").is_some_and(|a| a == "init") && !x.data.is_empty() && String::from_utf8_lossy(&x.data).contains("\"result\":0")
		})?;
		let email = q.get("email").map(|v| util::unescape(v)).unwrap_or_default();
		let pass = q.get("password").map(|v| util::unescape(v)).unwrap_or_default();
		let hashed = q.get("passHashed").is_some_and(|v| v.eq_ignore_ascii_case("True"));
		let mut j = json::parse_obj(&String::from_utf8_lossy(&e.data))?;
		// an email nobody registered -> 2001; the launcher then offers to import the original profile or to start fresh
		// (/v1/auth/import, /v1/auth/register) and logs in again
		if !email.is_empty() && !v1.accounts.is_registered(&email) {
			return Some(Response::text("{\"result\":2001,\"error\":\"not registered\",\"data\":false,\"ss\":\"none\"}"));
		}
		let login = if email.is_empty() { None } else { v1.accounts.game_login(&email, &pass, hashed) };
		// a saved (hashed) password that no longer matches: the original refusal (recorded); a typed one: wrong password
		let Some((a, session)) = login else {
			return Some(Response::text(if hashed {
				"{\"result\":1007,\"error\":\"wrong hash\",\"data\":false,\"ss\":\"none\"}"
			} else {
				"{\"result\":1001,\"error\":\"wrong email or password\",\"data\":false,\"ss\":\"none\"}"
			}));
		};
		let cookie = util::token(16);
		self.cookies.lock().unwrap().insert(cookie.clone(), a.id);
		j.insert("user_id".into(), json::int(a.id));
		j.insert("sessionHash".into(), Value::String(session));
		j.insert("hash".into(), a.auth_hash.clone().map_or(Value::Null, Value::String));
		j.insert("time".into(), Value::String(Utc::now().unix_secs().to_string()));
		let mut res = text(&j);
		res.headers.push(("Set-Cookie".into(), format!("PHPSESSID={cookie}; path=/")));
		Some(res)
	}

	fn miss(&self, r: &Request, action: Option<&str>) {
		let head = String::from_utf8_lossy(&r.body[..r.body.len().min(200)]).into_owned();
		util::log(&format!("MISS {} http://{}{} body={head}", r.method, r.host, r.target));
		let mut o = Obj::new();
		for (k, v) in [
			("time", Value::String(Utc::now().round_trip())),
			("method", Value::String(r.method.clone())),
			("host", Value::String(r.host.clone())),
			("path", Value::String(r.path().into())),
			("action", Value::String(action.unwrap_or("").into())),
			("target", Value::String(r.target.clone())),
			("body_len", json::int(r.body.len() as i64)),
		] {
			o.insert(k.into(), v);
		}
		let _g = self.miss_lock.lock().unwrap();
		let line = json::compact(&o) + "\n";
		let ok = std::fs::OpenOptions::new().create(true).append(true).open(&self.miss_file).and_then(|mut f| f.write_all(line.as_bytes()));
		if let Err(e) = ok {
			util::log(&format!("ERROR writing {}: {e}", self.miss_file.display()));
		}
	}
}
