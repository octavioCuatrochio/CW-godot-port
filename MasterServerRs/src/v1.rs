//! /v1: this server's JSON API (Api.cs V1Api). Players send `Authorization: Bearer <token>` (from /v1/auth/login);
//! official match servers send `X-Server-Key: <key>` (config officialServerKeys); a community match server names its own
//! listed ip:port (`?port=` or body `port`).
use crate::accounts::{self, Accounts};
use crate::archive::{self, Archive};
use crate::config::Config;
use crate::http::{Request, Response};
use crate::json::{self, Obj};
use crate::original::{Fetched, OriginalServers};
use crate::profiles::{SaveError, Store};
use crate::servers::ServerList;
use crate::util::{self, Utc};
use serde_json::Value;
use std::collections::HashMap;
use std::sync::{Arc, Mutex};

const TICKET_SECS: i64 = 60;

/// what an account deletion must also clear in the game API; Err = refused (the message says why)
pub type OnDelete = Box<dyn Fn(i64) -> Result<(), String> + Send + Sync>;
/// a community server may read the profile of a player it verified (or redeemed a ticket for) this long ago at most
const VERIFIED_SECS: i64 = 12 * 3600;

pub struct V1 {
	pub config: Config,
	pub accounts: Arc<Accounts>,
	pub store: Store,
	pub servers: ServerList,
	pub original: OriginalServers,
	pub archive: Arc<Archive>,
	/// ticket -> (account id, "ip:port" it is for, expiry)
	tickets: Mutex<HashMap<String, (i64, String, Utc)>>,
	/// import attempts per client address (rate limit)
	imports: util::Limiter,
	/// "ip:port id" -> when that listed server last verified that player (community profile reads: HARDENING.md)
	verified: Mutex<HashMap<String, Utc>>,
	/// set by the game API: what an account deletion must also clear there (clan membership, game sessions)
	pub on_delete: std::sync::OnceLock<OnDelete>,
	/// the data dir: /welcome re-reads config.json there (unset in tests: the loaded config's message)
	pub data_dir: std::sync::OnceLock<std::path::PathBuf>,
}

struct Req<'a> {
	method: &'a str,
	seg: Vec<&'a str>,
	query: HashMap<String, String>,
	bearer: Option<&'a str>,
	server_key: Option<&'a str>,
	ip: &'a str,
	body: Option<Obj>,
	raw: &'a [u8],
}

impl Req<'_> {
	/// r.Body?[key]?.ToString() ?? ""
	fn str(&self, key: &str) -> String {
		self.body.as_ref().and_then(|b| json::text(b.get(key))).unwrap_or_default()
	}
	fn consent(&self) -> bool {
		self.body.as_ref().and_then(|b| b.get("consent")) == Some(&Value::Bool(true))
	}
}

fn with_type(status: u16, message: &'static str, body: Vec<u8>) -> Response {
	Response::new(status, message, Some("application/json"), body)
}

fn json_res(status: u16, body: &Value) -> Response {
	with_type(status, if status == 200 { "OK" } else { "Error" }, json::compact(body).into_bytes())
}

fn ok_with(o: Obj) -> Response {
	json_res(200, &Value::Object(o))
}

fn ok() -> Response {
	ok_with(obj([("ok", Value::Bool(true))]))
}

fn raw(text: &str) -> Response {
	with_type(200, "OK", text.as_bytes().to_vec())
}

fn error(status: u16, message: &str, code: i64) -> Response {
	let mut o = obj([("error", Value::String(message.into()))]);
	if code != 0 {
		o.insert("code".into(), json::int(code));
	}
	json_res(status, &Value::Object(o))
}

fn obj<const N: usize>(kv: [(&str, Value); N]) -> Obj {
	kv.into_iter().map(|(k, v)| (k.to_string(), v)).collect()
}

fn s(v: &str) -> Value {
	Value::String(v.into())
}

impl V1 {
	pub fn new(config: Config, accounts: Arc<Accounts>, store: Store, original: OriginalServers, archive: Arc<Archive>) -> V1 {
		V1 {
			servers: ServerList::new(config.clone()),
			imports: util::Limiter::always(config.imports_per_ip_per_hour.max(0) as usize, 3600),
			config,
			accounts,
			store,
			original,
			archive,
			tickets: Mutex::new(HashMap::new()),
			verified: Mutex::new(HashMap::new()),
			on_delete: std::sync::OnceLock::new(),
			data_dir: std::sync::OnceLock::new(),
		}
	}

	pub fn handle(&self, http: &Request) -> Response {
		let path = http.path();
		let mut body = None;
		if !http.body.is_empty() {
			if http.body.len() > 1 << 20 {
				return error(413, "body too large", 0);
			}
			// the save bodies are the game's own (zlib / plain / json=): handed to the route raw
			let raw_body = http.method == "POST" && path.starts_with("/v1/profiles/") && (path.ends_with("/save") || path.ends_with("/mastering"));
			if !raw_body {
				match serde_json::from_slice::<Value>(&http.body) {
					Ok(Value::Object(o)) => body = Some(o),
					Ok(_) => {}
					Err(_) => return error(400, "body is not JSON", 0),
				}
			}
		}
		let auth = http.header("Authorization");
		let r = Req {
			method: &http.method,
			seg: path.split('/').filter(|x| !x.is_empty()).skip(1).collect(),
			query: archive::query(http.query_string()),
			bearer: auth.and_then(|a| a.strip_prefix("Bearer ")).map(str::trim),
			server_key: http.header("X-Server-Key"),
			ip: &http.remote_ip,
			body,
			raw: &http.body,
		};
		let t = std::time::Instant::now();
		let res = self.route(&r);
		// never the body: it can hold passwords. A match server's heartbeat (POST /servers every few seconds) is only
		// logged when it fails: servers.rs logs when a server is listed or dropped.
		let heartbeat = r.method == "POST" && r.seg.len() == 1 && r.seg[0] == "servers" && res.status == 200;
		if !heartbeat {
			util::log(&format!("[v1] {} /{} -> {} ({}, {} ms)", r.method, r.seg.join("/"), res.status, r.ip, t.elapsed().as_millis()));
		}
		res
	}

	fn route(&self, r: &Req) -> Response {
		let seg1 = r.seg.get(1).copied().unwrap_or("");
		let seg2 = r.seg.get(2).copied().unwrap_or("");
		match (r.method, r.seg.first().copied().unwrap_or(""), r.seg.len()) {
			("GET", "health", 1) => {
				ok_with(obj([("ok", Value::Bool(true)), ("protocols", Value::Array(self.config.protocols.iter().map(|p| s(p)).collect()))]))
			}
			("GET", "welcome", 1) => {
				let msg = match self.data_dir.get() {
					Some(d) => Config::welcome_now(d, &self.config.welcome_login_popup),
					None => self.config.welcome_login_popup.trim().to_string(),
				};
				ok_with(obj([("message", s(&msg))]))
			}
			("POST", "auth", 2) if seg1 == "register" => self.register(r),
			("POST", "auth", 2) if seg1 == "import" => self.import(r),
			("POST", "auth", 2) if seg1 == "login" => self.login(r),
			("POST", "auth", 2) if seg1 == "logout" => self.logout(r),
			("POST", "account", 2) if seg1 == "import" => self.import_into_self(r),
			("GET", "account", 1) => self.export_account(r),
			("POST", "account", 2) if seg1 == "delete" => self.delete_account(r),
			("GET", "profile", 1) => self.own_profile(r),
			("GET", "profiles", 2) => self.read_profile(r, seg1),
			("PATCH", "profiles", 2) => self.write_profile(r, seg1),
			("GET", "servers", 1) => {
				let proto = r.query.get("proto").filter(|p| !p.is_empty()).map(|p| util::unescape(p));
				ok_with(obj([("servers", Value::Array(self.servers.list(proto.as_deref())))]))
			}
			("POST", "servers", 1) => self.register_server(r),
			("DELETE", "servers", 2) => match seg1.parse::<i32>() {
				Ok(port) if self.servers.unregister(r.ip, port) => ok(),
				_ => error(404, "not listed", 0),
			},
			("POST", "players", 2) if seg1 == "verify" => self.verify_player(r),
			("GET", "profiles", 3) if seg2 == "mastering" => self.read_mastering(r, seg1),
			("POST", "profiles", 3) if seg2 == "save" => self.save_profile(r, seg1),
			("POST", "profiles", 3) if seg2 == "mastering" => self.save_mastering(r, seg1),
			("GET", "gamedata", n) if n >= 2 => self.game_data(r),
			("POST", "tickets", 1) => self.issue_ticket(r),
			("POST", "tickets", 2) if seg1 == "redeem" => self.redeem_ticket(r),
			_ => error(404, "not found", 0),
		}
	}

	/// start fresh: a new account with the fresh-player profile
	fn register(&self, r: &Req) -> Response {
		if !self.accounts.guard.registers_per_ip.allows(r.ip) {
			return error(429, "too many new accounts from this address; try again later", 1006);
		}
		let nick = r.str("nick");
		let a = match self.accounts.register(&r.str("email"), &r.str("password"), (!nick.is_empty()).then_some(nick.as_str()), None) {
			Ok(a) => a,
			Err(e) => return error(if e == "email already registered" { 409 } else { 400 }, &e, 0),
		};
		self.accounts.guard.registers_per_ip.hit(r.ip);
		if let Err(e) = self.store.create_profile(&a, None) {
			util::log(&format!("ERROR {e}"));
			return Response::internal_error();
		}
		util::log(&format!("[v1] new account {} (fresh)", a.id));
		ok_with(obj([("id", json::int(a.id)), ("nick", s(&a.nick)), ("imported", Value::Bool(false))]))
	}

	/// sign in to the original servers with these credentials and return the profile, or an error response (rate-limited
	/// per IP so this server is not a password-guessing proxy). `imported_from` is stamped on the profile.
	fn fetch_original(&self, ip: &str, email: &str, password: &str) -> Result<Fetched, Response> {
		if !self.imports.take(ip) {
			return Err(error(429, "too many import attempts from this address; try again later", 1006));
		}
		let mut res = match self.original.fetch(email, password) {
			Ok(f) => f,
			Err(f) => return Err(error(if f.code == 1001 { 401 } else if f.code == 1006 { 429 } else { 502 }, &f.error, f.code)),
		};
		if self.accounts.original_imported(res.original_user_id) {
			return Err(error(409, "that original account was already imported", 4090));
		}
		res.profile.insert(
			"imported_from".into(),
			Value::Object(obj([("server", s("original")), ("user_id", json::int(res.original_user_id)), ("at", s(&Utc::now().round_trip()))])),
		);
		if let Some(m) = &res.mastering {
			res.profile.insert("server_mastering".into(), Value::Object(m.clone()));
		}
		Ok(res)
	}

	/// the player agreed to let this server use their email + password once to copy their profile from the original
	/// servers; the new account here gets the same email + password
	fn import(&self, r: &Req) -> Response {
		if !r.consent() {
			return error(400, "consent missing: the player must agree to the one-time use of their credentials", 0);
		}
		let (email, password) = (accounts::norm_email(&r.str("email")), r.str("password"));
		if let Some(bad) = accounts::check_new(&email, &password) {
			return error(400, bad, 0);
		}
		if self.accounts.is_registered(&email) {
			return error(409, "email already registered", 0);
		}
		let res = match self.fetch_original(r.ip, &email, &password) {
			Ok(f) => f,
			Err(e) => return e,
		};
		let nick = res.profile.get("data").and_then(|d| json::text(d.get("username")));
		let a = match self.accounts.register(&email, &password, nick.as_deref(), Some(res.original_user_id)) {
			Ok(a) => a,
			Err(e) => return error(409, &e, 0),
		};
		let has_mastering = res.mastering.is_some();
		if let Err(e) = self.store.create_profile(&a, Some(res.profile)) {
			util::log(&format!("ERROR {e}"));
		}
		util::log(&format!("[v1] new account {} (imported from the original servers)", a.id));
		ok_with(obj([("id", json::int(a.id)), ("nick", s(&a.nick)), ("imported", Value::Bool(true)), ("mastering", Value::Bool(has_mastering))]))
	}

	/// import later: a logged-in account that started fresh (never imported) copies an original profile into itself. The
	/// original credentials (`origEmail`/`origPassword`, default to this account's own email) are used once, with consent.
	fn import_into_self(&self, r: &Req) -> Response {
		let Some(a) = self.accounts.by_session(r.bearer) else { return error(401, "not logged in", 0) };
		if a.original_user_id.is_some() {
			return error(409, "this account has already imported a profile", 4091);
		}
		if !r.consent() {
			return error(400, "consent missing: the player must agree to the one-time use of their credentials", 0);
		}
		let oe = r.str("origEmail");
		let orig_email = if oe.is_empty() { a.email.clone() } else { oe };
		let res = match self.fetch_original(r.ip, &orig_email, &r.str("origPassword")) {
			Ok(f) => f,
			Err(e) => return e,
		};
		if !self.accounts.set_original_user_id(a.id, res.original_user_id) {
			return error(409, "this account has already imported a profile", 4091);
		}
		let has_mastering = res.mastering.is_some();
		if let Err(e) = self.store.create_profile(&a, Some(res.profile)) {
			util::log(&format!("ERROR {e}"));
		}
		util::log(&format!("[v1] account {} imported an original profile (import-later)", a.id));
		ok_with(obj([("id", json::int(a.id)), ("nick", s(&a.nick)), ("imported", Value::Bool(true)), ("mastering", Value::Bool(has_mastering))]))
	}

	fn login(&self, r: &Req) -> Response {
		let email = accounts::norm_email(&r.str("email"));
		let g = &self.accounts.guard;
		if !g.logins_per_ip.take(r.ip) {
			return error(429, "too many logins from this address; try again later", 1006);
		}
		if !self.accounts.is_registered(&email) {
			return error(404, "not registered", 2001);
		}
		if !g.failures_per_email.allows(&email) {
			return error(429, "too many wrong passwords for this account; try again in 15 minutes", 1006);
		}
		match self.accounts.login(&email, &r.str("password")) {
			Some((a, token)) => {
				util::log(&format!("[v1] login: account {} {} ({})", a.id, a.nick, r.ip));
				ok_with(obj([("token", s(&token)), ("id", json::int(a.id)), ("nick", s(&a.nick))]))
			}
			None => {
				g.failures_per_email.hit(&email);
				util::log(&format!("[v1] login refused: account {}, wrong password ({})", self.accounts.id_of(&email).unwrap_or(0), r.ip));
				error(401, "wrong email or password", 0)
			}
		}
	}

	/// GET /v1/account: everything this server keeps about the logged-in account (HARDENING.md, privacy): the account
	/// minus its secrets, and the profile
	fn export_account(&self, r: &Req) -> Response {
		let Some(a) = self.accounts.by_session(r.bearer) else { return error(401, "not logged in", 0) };
		let profile = self.store.profile_of(a.id).load().and_then(|t| json::parse(&t)).unwrap_or(Value::Null);
		ok_with(obj([
			("id", json::int(a.id)),
			("email", s(&a.email)),
			("nick", s(&a.nick)),
			("created", a.created.map_or(Value::Null, |c| s(&c.json()))),
			("originalUserId", a.original_user_id.map_or(Value::Null, json::int)),
			("profile", profile),
		]))
	}

	/// POST /v1/account/delete {password}: the logged-in account, its profile, its sessions and its clan membership go
	/// for good (the password again, so a stolen session token alone cannot do it)
	fn delete_account(&self, r: &Req) -> Response {
		let Some(a) = self.accounts.by_session(r.bearer) else { return error(401, "not logged in", 0) };
		let g = &self.accounts.guard;
		if !g.logins_per_ip.take(r.ip) || !g.failures_per_email.allows(&a.email) {
			return error(429, "too many attempts; try again later", 1006);
		}
		if self.accounts.verify(&a.email, &r.str("password")).is_none() {
			g.failures_per_email.hit(&a.email);
			return error(401, "wrong password", 0);
		}
		if let Some(f) = self.on_delete.get()
			&& let Err(e) = f(a.id) {
				return error(409, &e, 0);
			}
		self.accounts.delete(a.id);
		self.store.delete(a.id);
		self.verified.lock().unwrap().retain(|k, _| !k.ends_with(&format!(" {}", a.id)));
		util::log(&format!("[v1] account {} deleted by its owner", a.id));
		ok()
	}

	/// a listed server verified this player (or redeemed a ticket for them): it may read their profile for a while
	fn mark_verified(&self, server: &str, id: i64) {
		let now = Utc::now();
		let mut v = self.verified.lock().unwrap();
		if v.len() > 50_000 {
			let cutoff = now.plus_secs(-VERIFIED_SECS);
			v.retain(|_, t| *t >= cutoff);
		}
		v.insert(format!("{server} {id}"), now);
	}

	fn was_verified(&self, server: &str, id: i64) -> bool {
		if util::compat() {
			return true;
		}
		let cutoff = Utc::now().plus_secs(-VERIFIED_SECS);
		self.verified.lock().unwrap().get(&format!("{server} {id}")).is_some_and(|t| *t >= cutoff)
	}

	fn logout(&self, r: &Req) -> Response {
		let Some(t) = r.bearer else { return error(401, "not logged in", 0) };
		self.accounts.logout(t);
		ok()
	}

	fn own_profile(&self, r: &Req) -> Response {
		match self.accounts.by_session(r.bearer) {
			None => error(401, "not logged in", 0),
			Some(a) => raw(&self.store.profile_of(a.id).load().unwrap_or_else(|| "{}".into())),
		}
	}

	/// an account id from the route (PlayerId): it must exist
	fn player_id(&self, id_text: &str) -> Option<i64> {
		let id = id_text.parse::<i64>().ok()?;
		self.accounts.by_id(id).map(|_| id)
	}

	fn official(&self, r: &Req) -> bool {
		self.config.is_official_key(r.server_key)
	}

	/// a community match server (no official key) that names its own listed ip:port (`?port=` or body `port`)
	fn is_listed_caller(&self, r: &Req) -> bool {
		self.listed_caller(r).is_some()
	}

	/// the "ip:port" of a listed caller
	fn listed_caller(&self, r: &Req) -> Option<String> {
		let port = match r.query.get("port").and_then(|q| q.parse::<i32>().ok()) {
			Some(p) => p,
			None => r.body.as_ref().and_then(|b| json::int32(b.get("port"))).unwrap_or(0),
		};
		(port > 0 && self.servers.is_listed(r.ip, port)).then(|| format!("{}:{port}", r.ip))
	}

	/// anyone: the public part; a listed community server: the game format minus private parts; an official server: all
	fn read_profile(&self, r: &Req, id_text: &str) -> Response {
		let Some(id) = self.player_id(id_text) else { return error(404, "no such player", 0) };
		let text = self.store.profile_of(id).load();
		if self.official(r) {
			return raw(text.as_deref().unwrap_or("{}"));
		}
		// a listed community server: only players it verified (they joined it); others get the public part below
		if let Some(server) = self.listed_caller(r)
			&& self.was_verified(&server, id) {
				return raw(&community_profile(text.as_deref().unwrap_or("{}")));
			}
		let root = text.as_deref().and_then(json::parse);
		let d = root.as_ref().and_then(|p| p.get("data"));
		let f = |k: &str| d.and_then(|d| d.get(k)).cloned().unwrap_or(Value::Null);
		ok_with(obj([
			("id", json::int(id)),
			("nick", f("username")),
			("level", f("currentLevel")),
			("xp", f("currentXP")),
			("kills", f("killCount")),
			("deaths", f("deathCount")),
			("wins", f("winCount")),
			("losses", f("lossCount")),
		]))
	}

	/// official match servers: replace top-level parts (data / stats / class ...) of a profile
	fn write_profile(&self, r: &Req, id_text: &str) -> Response {
		if !self.official(r) {
			return error(403, "only official match servers write profiles", 0);
		}
		let Some(id) = self.player_id(id_text) else { return error(404, "no such player", 0) };
		let Some(body) = &r.body else { return error(400, "body missing", 0) };
		self.store.profile_of(id).mutate(|p| {
			for (k, v) in body {
				if k != "user_id" && k != "imported_from" {
					p.insert(k.clone(), v.clone());
				}
			}
			Some(((), true))
		});
		ok()
	}

	/// POST /v1/players/verify {id, hash, port}: replaces what idload&hash= checked. Only a listed server may ask.
	fn verify_player(&self, r: &Req) -> Response {
		if !self.is_listed_caller(r) {
			return error(403, "only a listed match server (its ip:port) may verify players", 0);
		}
		let a = r.str("id").parse::<i64>().ok().and_then(|id| self.accounts.by_id(id));
		let Some((a, want)) = a.and_then(|a| a.auth_hash.clone().map(|h| (a, h))) else {
			return error(404, "no such player or wrong hash", 0);
		};
		if !util::fixed_eq(r.str("hash").as_bytes(), want.as_bytes()) {
			return error(404, "no such player or wrong hash", 0);
		}
		if let Some(server) = self.listed_caller(r) {
			self.mark_verified(&server, a.id);
		}
		let text = self.store.profile_of(a.id).load().unwrap_or_else(|| "{}".into());
		let permission = json::parse(&text).and_then(|p| json::int32(p.get("data").and_then(|d| d.get("permission")))).unwrap_or(0);
		ok_with(obj([("id", json::int(a.id)), ("nick", s(&a.nick)), ("permission", json::int(permission as i64))]))
	}

	/// GET /v1/profiles/<id>/mastering: the text adm.php?q=customization/server/load/<id> answers (404 where that answers NULL)
	fn read_mastering(&self, r: &Req, id_text: &str) -> Response {
		if !self.official(r) && !self.is_listed_caller(r) {
			return error(403, "match servers only", 0);
		}
		let Some(id) = self.player_id(id_text) else { return error(404, "no such player", 0) };
		if !self.official(r) && !self.listed_caller(r).is_some_and(|sv| self.was_verified(&sv, id)) {
			return error(403, "only for players who joined this server", 0);
		}
		let profile = self.store.profile_of(id);
		match (crate::rules::Rules { profile: &profile, g: &self.archive }).handle_adm("customization/player/load") {
			Some(m) => raw(&json::compact(&m)),
			None => error(404, "no mastering state", 0),
		}
	}

	/// POST /v1/profiles/<id>/save: the body idsave takes (zlib / plain / json=), merged as idsave does.
	/// Answer {"result":0} (what OnProfileSaved reads); {"result":1} when the profile can't be saved.
	fn save_profile(&self, r: &Req, id_text: &str) -> Response {
		if !self.official(r) {
			return error(403, "only official match servers save profiles", 0);
		}
		let Some(id) = self.player_id(id_text) else { return error(404, "no such player", 0) };
		if r.raw.is_empty() {
			return error(400, "body missing", 0);
		}
		match self.store.profile_of(id).save(r.raw, "v1 save") {
			Ok(()) => raw("{\"result\":0}"),
			Err(SaveError::NoProfile) => raw("{\"result\":1}"),
			Err(SaveError::NotJson) => error(400, "body is not JSON", 0),
			Err(SaveError::NotObject) => error(400, "body is not a JSON object", 0),
		}
	}

	/// POST /v1/profiles/<id>/mastering: the body of adm.php?q=customization/player/save. The game API answers that call
	/// {"result":0} and keeps nothing (no merge code exists for it), so this does the same.
	fn save_mastering(&self, r: &Req, id_text: &str) -> Response {
		if !self.official(r) {
			return error(403, "only official match servers save mastering", 0);
		}
		if self.player_id(id_text).is_none() {
			return error(404, "no such player", 0);
		}
		raw("{\"result\":0}")
	}

	/// GET /v1/gamedata/<adm query, e.g. setting/getGlobals>: the recorded adm.php?q=<name> answer, bytes as recorded
	fn game_data(&self, r: &Req) -> Response {
		let name = r.seg[1..].join("/");
		// the game's tables only: other recordings (customization/player/...) are the recording account's own
		if !util::compat() && !(name.starts_with("setting/") || name.starts_with("customization/client/")) {
			return error(404, "no such game data", 0);
		}
		match self.archive.adm_bytes(&name) {
			Some(b) => with_type(200, "OK", b.to_vec()),
			None => error(404, "no such game data", 0),
		}
	}

	fn register_server(&self, r: &Req) -> Response {
		let Some(body) = &r.body else { return error(400, "body missing", 0) };
		let official = self.official(r);
		if r.server_key.is_some() && !official {
			return error(403, "unknown server key", 0);
		}
		match self.servers.register(r.ip, body, official) {
			Ok(entry) => ok_with(obj([("server", Value::Object(entry)), ("ttl", json::int(self.config.server_ttl_seconds as i64))])),
			Err(e) => error(400, &e, 0),
		}
	}

	fn issue_ticket(&self, r: &Req) -> Response {
		let Some(a) = self.accounts.by_session(r.bearer) else { return error(401, "not logged in", 0) };
		let server = r.str("server");
		if server.is_empty() {
			return error(400, "server missing", 0);
		}
		let ticket = util::token(24);
		let now = Utc::now();
		let mut t = self.tickets.lock().unwrap();
		t.retain(|_, v| v.2 >= now);
		if !util::compat() && t.values().filter(|v| v.0 == a.id).count() >= 10 {
			return error(429, "too many open tickets; try again in a minute", 1006);
		}
		t.insert(ticket.clone(), (a.id, server, now.plus_secs(TICKET_SECS)));
		ok_with(obj([("ticket", s(&ticket)), ("expiresIn", json::int(TICKET_SECS))]))
	}

	fn redeem_ticket(&self, r: &Req) -> Response {
		let Some(port) = r.body.as_ref().and_then(|b| json::int32(b.get("port"))) else { return error(400, "port missing", 0) };
		let t = self.tickets.lock().unwrap().remove(&r.str("ticket"));
		let Some((id, server, _)) = t.filter(|t| t.2 >= Utc::now()) else { return error(404, "unknown or expired ticket", 0) };
		if server != format!("{}:{port}", r.ip) {
			return error(403, "ticket was issued for another server", 0);
		}
		match self.accounts.by_id(id) {
			Some(a) => {
				self.mark_verified(&server, a.id);
				ok_with(obj([("id", json::int(a.id)), ("nick", s(&a.nick))]))
			}
			None => error(404, "unknown or expired ticket", 0),
		}
	}
}

/// what a community server gets of a profile: the game's own format (ServerLoad.OnLoad / UserInfo.Read parse it
/// unchanged, so loadout, skills, weapons and stats stay) minus what identifies or bills the account: the import record,
/// clans and the contact / social fields
fn community_profile(text: &str) -> String {
	let Some(mut p) = json::parse_obj(text) else { return text.to_string() };
	for k in ["imported_from", "server_clans", "server_mastering"] {
		json::remove(&mut p, k);
	}
	if let Some(Value::Object(d)) = p.get_mut("data") {
		for k in ["email", "mail", "social_id", "hash", "sessionHash", "password"] {
			json::remove(d, k);
		}
	}
	json::compact(&p)
}
