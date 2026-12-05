//! data/accounts.json (Accounts.cs): one account per email. Passwords as PBKDF2-SHA256 (salted). Every secret a client
//! holds (the /v1 token, the game's "remember me" sessionHash) is random and stored only as its SHA-256, so the file never
//! holds anything a client could log in with. Same file as the C# server's.
use crate::util::{self, Utc};
use crate::json;
use base64::Engine;
use base64::engine::general_purpose::STANDARD as B64;
use indexmap::IndexMap;
use serde::{Deserialize, Serialize};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Condvar, Mutex};

#[derive(Serialize, Deserialize, Clone, Debug, Default)]
#[serde(rename_all = "camelCase", default)]
pub struct Account {
	pub id: i64,
	pub email: String,
	pub nick: String,
	pub pass_salt: String,
	pub pass_hash: String,
	/// sha256(v1 token) -> expiry (UTC)
	pub sessions: IndexMap<String, Utc>,
	/// sha256 of the game's current sessionHash ("remember me"): written by the C# server's game API, kept as is
	pub game_session_hash: Option<String>,
	/// the game's init "hash" (UserInfo.HashID), stable
	pub auth_hash: Option<String>,
	/// set when the profile was imported from the original servers
	pub original_user_id: Option<i64>,
	pub created: Option<Utc>,
}

/// account ids start here, above every id the original servers used, so an imported profile's references to other
/// original players (friends, clan lists) never point at a remaster account
const FIRST_ID: i64 = 1_000_000_000;
const ITERATIONS: u32 = 210_000;
const SESSION_DAYS: i64 = 30;
/// /v1 sessions kept per account (the oldest go first)
const MAX_SESSIONS: usize = 10;

/// the brakes on guessing and on spending this server's CPU (each password check is 210,000 hash rounds): HARDENING.md
pub struct Guard {
	/// password logins (/v1/auth/login, the game's init) per client address: 30 per 10 minutes
	pub logins_per_ip: util::Limiter,
	/// wrong passwords per account: 10 per 15 minutes, then that account refuses password logins until the window passes
	pub failures_per_email: util::Limiter,
	/// new accounts per address: 5 per hour
	pub registers_per_ip: util::Limiter,
}

impl Default for Guard {
	fn default() -> Guard {
		Guard {
			logins_per_ip: util::Limiter::new(30, 600),
			failures_per_email: util::Limiter::new(10, 900),
			registers_per_ip: util::Limiter::new(5, 3600),
		}
	}
}

/// password hashes running at once: one per CPU core (more would only queue inside the OS and starve the rest)
static HASHING: (Mutex<usize>, Condvar) = (Mutex::new(0), Condvar::new());

pub struct Accounts {
	path: PathBuf,
	all: Mutex<Vec<Account>>,
	pub guard: Guard,
}

pub fn norm_email(email: &str) -> String {
	email.trim().to_lowercase()
}

pub fn check_new(email: &str, password: &str) -> Option<&'static str> {
	let email = norm_email(email);
	if !email.contains('@') || email.encode_utf16().count() > 254 {
		return Some("invalid email");
	}
	if password.encode_utf16().count() < 8 {
		return Some("password must be at least 8 characters");
	}
	if !util::compat() && password.len() > 1024 {
		return Some("password too long");
	}
	None
}

fn hash(password: &str, salt: &[u8]) -> [u8; 32] {
	let cores = std::thread::available_parallelism().map_or(2, |n| n.get());
	{
		let mut running = HASHING.0.lock().unwrap();
		while *running >= cores {
			running = HASHING.1.wait(running).unwrap();
		}
		*running += 1;
	}
	let mut out = [0u8; 32];
	// passwords longer than this are cut (the check stays the same for the same input; no hashing megabytes)
	let pw = &password.as_bytes()[..password.len().min(1024)];
	pbkdf2::pbkdf2_hmac::<sha2::Sha256>(pw, salt, ITERATIONS, &mut out);
	*HASHING.0.lock().unwrap() -= 1;
	HASHING.1.notify_one();
	out
}

/// Convert.ToHexString(SHA256(s)): uppercase
fn sha(s: &str) -> String {
	util::hex_upper(&util::sha256(s.as_bytes()))
}

impl Accounts {
	pub fn open(data_dir: &Path) -> Result<Arc<Accounts>, String> {
		let path = data_dir.join("accounts.json");
		let all = match std::fs::read_to_string(&path) {
			Ok(t) => serde_json::from_str::<Option<Vec<Account>>>(&t).map_err(|e| format!("{}: {e}", path.display()))?.unwrap_or_default(),
			Err(_) => vec![],
		};
		Ok(Arc::new(Accounts { path, all: Mutex::new(all), guard: Guard::default() }))
	}

	pub fn count(&self) -> usize {
		self.all.lock().unwrap().len()
	}

	/// the account id behind an email (logs name accounts by id, never by email)
	pub fn id_of(&self, email: &str) -> Option<i64> {
		let email = norm_email(email);
		self.all.lock().unwrap().iter().find(|a| a.email == email).map(|a| a.id)
	}

	fn save(&self, all: &[Account]) {
		if let Err(e) = util::write_atomic(&self.path, &json::pretty(all)) {
			util::log(&format!("ERROR writing {}: {e}", self.path.display()));
		}
	}

	/// a nick derived from `wanted` (letters, digits, _ - .; 3-20) that nobody uses yet
	fn free_nick(all: &[Account], wanted: &str) -> String {
		let clean: Vec<char> = wanted.chars().filter(|c| c.is_alphanumeric() || matches!(c, '_' | '-' | '.')).take(20).collect();
		let clean = if clean.len() < 3 { "Player".chars().collect() } else { clean };
		let taken = |n: &str| all.iter().any(|a| a.nick.to_lowercase() == n.to_lowercase());
		let mut n: String = clean.iter().collect();
		let mut i = 2;
		while taken(&n) {
			let keep = clean.len().min(20 - i.to_string().len());
			n = clean[..keep].iter().collect::<String>() + &i.to_string();
			i += 1;
		}
		n
	}

	pub fn register(&self, email: &str, password: &str, nick: Option<&str>, original_user_id: Option<i64>) -> Result<Account, String> {
		if let Some(bad) = check_new(email, password) {
			return Err(bad.into());
		}
		let email = norm_email(email);
		let mut all = self.all.lock().unwrap();
		if all.iter().any(|a| a.email == email) {
			return Err("email already registered".into());
		}
		if original_user_id.is_some() && all.iter().any(|a| a.original_user_id == original_user_id) {
			return Err("that original account was already imported".into());
		}
		let salt = util::random_bytes(16);
		let id = if all.is_empty() { FIRST_ID } else { FIRST_ID.max(all.iter().map(|a| a.id).max().unwrap() + 1) };
		let wanted = nick.map(str::to_string).unwrap_or_else(|| email.split('@').next().unwrap_or("").to_string());
		let a = Account {
			id,
			nick: Self::free_nick(&all, &wanted),
			email,
			created: Some(Utc::now()),
			original_user_id,
			pass_salt: B64.encode(&salt),
			pass_hash: B64.encode(hash(password, &salt)),
			auth_hash: Some(util::token(16)),
			..Default::default()
		};
		all.push(a.clone());
		self.save(&all);
		Ok(a)
	}

	pub fn is_registered(&self, email: &str) -> bool {
		let email = norm_email(email);
		self.all.lock().unwrap().iter().any(|a| a.email == email)
	}

	pub fn original_imported(&self, original_user_id: i64) -> bool {
		self.all.lock().unwrap().iter().any(|a| a.original_user_id == Some(original_user_id))
	}

	/// mark an account as imported from an original one (import-later into a fresh account). Fails if it already imported.
	pub fn set_original_user_id(&self, id: i64, original_user_id: i64) -> bool {
		let mut all = self.all.lock().unwrap();
		let Some(a) = all.iter_mut().find(|a| a.id == id) else { return false };
		if a.original_user_id.is_some() {
			return false;
		}
		a.original_user_id = Some(original_user_id);
		self.save(&all);
		true
	}

	/// the account for email + password, else None (same cost either way)
	pub fn verify(&self, email: &str, password: &str) -> Option<Account> {
		let email = norm_email(email);
		let a = self.all.lock().unwrap().iter().find(|a| a.email == email).cloned();
		let Some(a) = a else {
			hash(password, &[0u8; 16]);
			return None;
		};
		let salt = B64.decode(&a.pass_salt).ok()?;
		let want = B64.decode(&a.pass_hash).ok()?;
		util::fixed_eq(&hash(password, &salt), &want).then_some(a)
	}

	/// /v1 login: a new session token
	pub fn login(&self, email: &str, password: &str) -> Option<(Account, String)> {
		let a = self.verify(email, password)?;
		let token = util::token(32);
		let mut all = self.all.lock().unwrap();
		let acc = all.iter_mut().find(|x| x.id == a.id)?;
		let now = Utc::now();
		acc.sessions.retain(|_, exp| *exp >= now);
		if !util::compat() {
			while acc.sessions.len() >= MAX_SESSIONS {
				acc.sessions.shift_remove_index(0);
			}
		}
		acc.sessions.insert(sha(&token), now.plus_secs(SESSION_DAYS * 86400));
		let out = acc.clone();
		self.save(&all);
		Some((out, token))
	}

	/// the game's login (init): the typed password, or (hashed) the sessionHash the last login gave; answers a new
	/// sessionHash (rotated every login, like the original server)
	pub fn game_login(&self, email: &str, secret: &str, hashed: bool) -> Option<(Account, String)> {
		let a = if hashed {
			let email = norm_email(email);
			let a = self.all.lock().unwrap().iter().find(|a| a.email == email).cloned()?;
			let want = a.game_session_hash.clone()?;
			if !util::fixed_eq(want.as_bytes(), sha(secret).as_bytes()) {
				return None;
			}
			a
		} else {
			self.verify(email, secret)?
		};
		let session = util::token(16);
		let mut all = self.all.lock().unwrap();
		let acc = all.iter_mut().find(|x| x.id == a.id)?;
		acc.game_session_hash = Some(sha(&session));
		// a new HashID (what the player hands to the match servers they join, /v1/players/verify) at every login: one
		// that a server kept stops working once its player logs in again (the C# server keeps it for good)
		if !util::compat() {
			acc.auth_hash = Some(util::token(16));
		}
		let out = acc.clone();
		self.save(&all);
		Some((out, session))
	}

	pub fn by_session(&self, token: Option<&str>) -> Option<Account> {
		let token = token.filter(|t| !t.is_empty())?;
		let key = sha(token);
		let now = Utc::now();
		self.all.lock().unwrap().iter().find(|a| a.sessions.get(&key).is_some_and(|e| *e > now)).cloned()
	}

	pub fn logout(&self, token: &str) {
		let key = sha(token);
		let mut all = self.all.lock().unwrap();
		if all.iter_mut().any(|a| a.sessions.shift_remove(&key).is_some()) {
			self.save(&all);
		}
	}

	pub fn exists(&self, id: i64) -> bool {
		self.all.lock().unwrap().iter().any(|a| a.id == id)
	}

	/// account deletion: gone from accounts.json (its sessions with it)
	pub fn delete(&self, id: i64) -> bool {
		let mut all = self.all.lock().unwrap();
		let n = all.len();
		all.retain(|a| a.id != id);
		let gone = all.len() != n;
		if gone {
			self.save(&all);
		}
		gone
	}

	pub fn by_id(&self, id: i64) -> Option<Account> {
		self.all.lock().unwrap().iter().find(|a| a.id == id).cloned()
	}
}
