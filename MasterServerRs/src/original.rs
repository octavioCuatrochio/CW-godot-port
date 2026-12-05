//! Reads a player's profile from the original Contract Wars servers with the player's own email + password, the way the
//! original client does (HtmlLayer; OriginalServers.cs): `init` (login; sig = md5("" + uri), the reply's "ss" is the
//! session secret), then `load` (the profile, zlib body, sig = md5(ss + uri + "json=" + data)) and
//! `adm.php?q=customization/player/load` (weapon mastering, sig = md5(ss + uri)). Read-only: nothing is written there.
//! The credentials are used for these three requests and then dropped: never stored, never logged.
use crate::json::{self, Obj};
use crate::util::{self, Utc};
use base64::Engine;
use base64::engine::general_purpose::STANDARD as B64;
use md5::{Digest, Md5};
use serde_json::Value;
use std::io::{Read, Write};
use std::time::Duration;

pub struct Fetched {
	pub original_user_id: i64,
	pub profile: Obj,
	pub mastering: Option<Obj>,
}

pub struct Failure {
	pub code: i64,
	pub error: String,
}

pub struct OriginalServers {
	base_url: String,
	version: String,
}

fn fail(code: i64, error: &str) -> Failure {
	Failure { code, error: error.into() }
}

/// Uri.EscapeDataString: everything but unreserved characters as %XX (UTF-8)
fn escape(s: &str) -> String {
	s.bytes()
		.map(|b| if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) { (b as char).to_string() } else { format!("%{b:02X}") })
		.collect()
}

/// HtmlLayer: request_uri + &expire=<server time + 1 h> + &sig=md5(secret + request_uri + post)
fn signed(uri: &str, secret: &str, post: &str) -> String {
	let full = format!("{uri}&expire={}", Utc::now().unix_secs() + 3600);
	let sig = Md5::digest(format!("{secret}{full}{post}").as_bytes());
	format!("{full}&sig={}", util::hex_upper(&sig).to_lowercase())
}

fn zlib(s: &str) -> Vec<u8> {
	let mut z = flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::best());
	z.write_all(s.as_bytes()).expect("zlib");
	z.finish().expect("zlib")
}

/// one session with the original servers: its cookies are sent back like the original client's
struct Session {
	agent: ureq::Agent,
	base: String,
	cookies: Vec<String>,
}

impl Session {
	fn post(&mut self, target: &str, body: &[u8]) -> Result<String, ()> {
		let url = format!("{}/{target}", self.base.trim_end_matches('/'));
		let mut req = self.agent.post(&url).set("Content-Type", "application/x-www-form-urlencoded");
		if !self.cookies.is_empty() {
			req = req.set("Cookie", &self.cookies.join("; "));
		}
		let res = req.send_bytes(body).map_err(|_| ())?;
		for c in res.all("set-cookie") {
			let pair = c.split(';').next().unwrap_or("").trim().to_string();
			if let Some((name, _)) = pair.split_once('=') {
				self.cookies.retain(|x| x.split_once('=').map(|(n, _)| n) != Some(name));
				self.cookies.push(pair);
			}
		}
		let mut bytes = Vec::new();
		res.into_reader().read_to_end(&mut bytes).map_err(|_| ())?;
		// RequestCompressed / SendCompressed replies are zlib streams; the others plain
		let mut out = Vec::new();
		if flate2::read::ZlibDecoder::new(&bytes[..]).read_to_end(&mut out).is_ok() {
			return Ok(String::from_utf8_lossy(&out).into_owned());
		}
		Ok(String::from_utf8_lossy(&bytes).into_owned())
	}
}

impl OriginalServers {
	pub fn new(base_url: &str, version: &str) -> OriginalServers {
		OriginalServers { base_url: base_url.into(), version: version.into() }
	}

	pub fn fetch(&self, email: &str, password: &str) -> Result<Fetched, Failure> {
		let agent = ureq::AgentBuilder::new().timeout(Duration::from_secs(30)).user_agent("UnityPlayer/4.1.5f1 (http://unity3d.com)").build();
		let mut s = Session { agent, base: self.base_url.clone(), cookies: vec![] };

		let uri = format!(
			"?action=init&platform=standalone&version={}&email={}&password={}&savePass=False&passHashed=False",
			self.version,
			escape(email),
			escape(password)
		);
		let init = s.post(&signed(&uri, "", ""), &[0]).ok().and_then(|t| json::parse(&t));
		let Some(init) = init else { return Err(fail(0, "the original servers could not be reached")) };
		let code = match init.get("result") {
			Some(v) => v.as_i64().unwrap_or(-1),
			None => -1,
		};
		if !init.is_object() || code != 0 {
			let code = if init.is_object() { code } else { -1 };
			return Err(if code == 1001 {
				fail(code, "the original servers did not accept that email and password")
			} else {
				fail(code, &format!("the original servers refused the login (code {code})"))
			});
		}
		let ss = json::text(init.get("ss")).unwrap_or_default();
		let original_user_id = json::text(init.get("user_id")).and_then(|t| t.parse().ok()).unwrap_or(0);

		let data = B64.encode(self.version.as_bytes());
		let profile = s.post(&signed("?action=load", &ss, &format!("json={data}")), &zlib(&data));
		let Ok(profile) = profile else { return Err(fail(0, "the original servers stopped answering while sending the profile")) };
		let profile = match json::parse(&profile) {
			Some(Value::Object(p)) => p,
			Some(_) => return Err(fail(0, "the original servers did not send the profile")),
			None => return Err(fail(0, "the original servers stopped answering while sending the profile")),
		};
		if profile.get("result").and_then(Value::as_i64) != Some(0) || !profile.get("data").is_some_and(Value::is_object) {
			return Err(fail(0, "the original servers did not send the profile"));
		}
		// optional part. This reply has no "result": it is the mastering state itself (user_id, mp, mp_exp, mod_states)
		let mastering = s
			.post(&signed("adm.php?q=customization/player/load", &ss, ""), &[0])
			.ok()
			.and_then(|t| json::parse_obj(&t))
			.filter(|m| m.get("mod_states").is_some_and(Value::is_object));
		Ok(Fetched { original_user_id, profile, mastering })
	}
}
