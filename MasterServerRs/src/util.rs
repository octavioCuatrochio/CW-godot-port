//! Small things the C# server got from .NET: UTC times in its JSON format, the log line, random tokens, hashes,
//! Uri.UnescapeDataString, atomic file writes.
use serde::{Deserialize, Deserializer, Serialize, Serializer};
use sha2::{Digest, Sha256};
use std::collections::{HashMap, VecDeque};
use std::path::Path;
use std::sync::Mutex;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::{SystemTime, UNIX_EPOCH};

static COMPAT: AtomicBool = AtomicBool::new(false);

/// --csharp-compat (tests only): behave exactly like the former C# MasterServer, without the public-server
/// protections that change answers (HARDENING.md: client-save filter, secret scrubbing, recorded answers to anyone,
/// rotating HashID, rate limits, caps). Never for a server players use.
pub fn compat() -> bool {
	COMPAT.load(Ordering::Relaxed)
}

pub fn set_compat(on: bool) {
	COMPAT.store(on, Ordering::Relaxed);
}

/// at most `max` events per key in a sliding window; keys with nothing left in the window are dropped (bounded memory)
pub struct Limiter {
	/// false: applies in --csharp-compat too (a limit the C# server has as well)
	public_only: bool,
	max: usize,
	window_secs: i64,
	hits: Mutex<HashMap<String, VecDeque<Utc>>>,
}

impl Limiter {
	pub fn new(max: usize, window_secs: i64) -> Limiter {
		Limiter { public_only: true, max, window_secs, hits: Mutex::new(HashMap::new()) }
	}

	/// a limit the C# server has too: kept in --csharp-compat
	pub fn always(max: usize, window_secs: i64) -> Limiter {
		Limiter { public_only: false, ..Limiter::new(max, window_secs) }
	}

	fn prune(&self, m: &mut HashMap<String, VecDeque<Utc>>, now: Utc) {
		let cutoff = now.plus_secs(-self.window_secs);
		m.retain(|_, q| {
			while q.front().is_some_and(|t| *t < cutoff) {
				q.pop_front();
			}
			!q.is_empty()
		});
	}

	/// is there room for one more event (without counting one)
	pub fn allows(&self, key: &str) -> bool {
		if self.public_only && compat() {
			return true;
		}
		let now = Utc::now();
		let m = self.hits.lock().unwrap();
		let cutoff = now.plus_secs(-self.window_secs);
		m.get(key).is_none_or(|q| q.iter().filter(|t| **t >= cutoff).count() < self.max)
	}

	/// count one event
	pub fn hit(&self, key: &str) {
		if self.public_only && compat() {
			return;
		}
		let now = Utc::now();
		let mut m = self.hits.lock().unwrap();
		if m.len() > 10_000 {
			self.prune(&mut m, now);
		}
		let q = m.entry(key.to_string()).or_default();
		q.push_back(now);
		while q.len() > self.max {
			q.pop_front();
		}
	}

	/// count one event if there is room: false = over the limit
	pub fn take(&self, key: &str) -> bool {
		if !self.allows(key) {
			return false;
		}
		self.hit(key);
		true
	}

}

/// a UTC time as .NET ticks (100 ns) since the Unix epoch (DateTime, Kind = Utc)
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
pub struct Utc(pub i64);

const TICKS_PER_SEC: i64 = 10_000_000;

impl Utc {
	pub fn now() -> Utc {
		let d = SystemTime::now().duration_since(UNIX_EPOCH).unwrap_or_default();
		Utc(d.as_secs() as i64 * TICKS_PER_SEC + (d.subsec_nanos() / 100) as i64)
	}
	pub fn plus_secs(self, s: i64) -> Utc {
		Utc(self.0 + s * TICKS_PER_SEC)
	}
	pub fn unix_secs(self) -> i64 {
		self.0.div_euclid(TICKS_PER_SEC)
	}

	fn parts(self) -> (i64, u32, u32, i64, i64, i64, i64) {
		let secs = self.0.div_euclid(TICKS_PER_SEC);
		let frac = self.0.rem_euclid(TICKS_PER_SEC);
		let (days, sod) = (secs.div_euclid(86400), secs.rem_euclid(86400));
		let (y, m, d) = civil(days);
		(y, m, d, sod / 3600, sod / 60 % 60, sod % 60, frac)
	}

	/// DateTime.ToString("o"): 7 fraction digits
	pub fn round_trip(self) -> String {
		let (y, mo, d, h, mi, s, f) = self.parts();
		format!("{y:04}-{mo:02}-{d:02}T{h:02}:{mi:02}:{s:02}.{f:07}Z")
	}

	/// ToString("yyyy-MM-dd")
	pub fn date(self) -> String {
		let (y, mo, d, ..) = self.parts();
		format!("{y:04}-{mo:02}-{d:02}")
	}

	/// ToString("yyyy-MM-dd HH:mm:ss")
	pub fn date_time(self) -> String {
		let (y, mo, d, h, mi, s, _) = self.parts();
		format!("{y:04}-{mo:02}-{d:02} {h:02}:{mi:02}:{s:02}")
	}

	/// System.Text.Json: the fraction without trailing zeros, none when 0
	pub fn json(self) -> String {
		let (y, mo, d, h, mi, s, f) = self.parts();
		let mut out = format!("{y:04}-{mo:02}-{d:02}T{h:02}:{mi:02}:{s:02}");
		if f != 0 {
			out.push('.');
			out.push_str(format!("{f:07}").trim_end_matches('0'));
		}
		out.push('Z');
		out
	}

	/// what System.Text.Json reads back: `yyyy-MM-ddTHH:mm:ss[.fffffff][Z|±hh:mm]` (no offset = taken as UTC)
	pub fn parse(s: &str) -> Option<Utc> {
		let b = s.as_bytes();
		let n = |r: std::ops::Range<usize>| -> Option<i64> { s.get(r)?.parse().ok() };
		if b.len() < 19 || b[4] != b'-' || b[7] != b'-' || b[10] != b'T' || b[13] != b':' || b[16] != b':' {
			return None;
		}
		let (y, mo, d, h, mi, sec) = (n(0..4)?, n(5..7)?, n(8..10)?, n(11..13)?, n(14..16)?, n(17..19)?);
		let mut i = 19;
		let mut frac = 0i64;
		if b.get(i) == Some(&b'.') {
			i += 1;
			let mut digits = 0;
			while i < b.len() && b[i].is_ascii_digit() {
				if digits < 7 {
					frac = frac * 10 + (b[i] - b'0') as i64;
					digits += 1;
				}
				i += 1;
			}
			for _ in digits..7 {
				frac *= 10;
			}
		}
		let mut offset = 0i64;
		match b.get(i) {
			None | Some(b'Z') => {}
			Some(&c) if c == b'+' || c == b'-' => {
				let oh = n(i + 1..i + 3)?;
				let om = n(i + 4..i + 6)?;
				offset = (oh * 3600 + om * 60) * if c == b'-' { -1 } else { 1 };
			}
			_ => return None,
		}
		let secs = days_from_civil(y, mo as u32, d as u32) * 86400 + h * 3600 + mi * 60 + sec - offset;
		Some(Utc(secs * TICKS_PER_SEC + frac))
	}
}

impl Serialize for Utc {
	fn serialize<S: Serializer>(&self, s: S) -> Result<S::Ok, S::Error> {
		s.serialize_str(&self.json())
	}
}

impl<'de> Deserialize<'de> for Utc {
	fn deserialize<D: Deserializer<'de>>(d: D) -> Result<Utc, D::Error> {
		let s = String::deserialize(d)?;
		Utc::parse(&s).ok_or_else(|| serde::de::Error::custom(format!("bad date {s}")))
	}
}

// Howard Hinnant's civil-from-days / days-from-civil
fn civil(z: i64) -> (i64, u32, u32) {
	let z = z + 719468;
	let era = z.div_euclid(146097);
	let doe = z.rem_euclid(146097);
	let yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
	let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
	let mp = (5 * doy + 2) / 153;
	let d = (doy - (153 * mp + 2) / 5 + 1) as u32;
	let m = if mp < 10 { mp + 3 } else { mp - 9 } as u32;
	(yoe + era * 400 + if m <= 2 { 1 } else { 0 }, m, d)
}

fn days_from_civil(y: i64, m: u32, d: u32) -> i64 {
	let y = if m <= 2 { y - 1 } else { y };
	let era = y.div_euclid(400);
	let yoe = y.rem_euclid(400);
	let mp = (m as i64 + 9) % 12;
	let doy = (153 * mp + 2) / 5 + d as i64 - 1;
	let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
	era * 146097 + doe - 719468
}

static LOG_FILE: std::sync::Mutex<Option<crate::logfile::LogFile>> = std::sync::Mutex::new(None);

/// main: from now on every log line also goes to this file (date + time stamped, one file per day)
pub fn set_log_file(f: crate::logfile::LogFile) {
	*LOG_FILE.lock().unwrap_or_else(|e| e.into_inner()) = Some(f);
}

/// Log.Line: stderr (local time), and the log file when there is one
pub fn log(line: &str) {
	let (_, time, _) = crate::logfile::local_now();
	eprintln!("[cwmaster {time}] {line}");
	log_file_only(line);
}

/// the log file only (the panic hook: the default hook prints to stderr itself)
pub fn log_file_only(line: &str) {
	if let Some(f) = LOG_FILE.lock().unwrap_or_else(|e| e.into_inner()).as_mut() {
		f.line(line);
	}
}

pub fn random_bytes(n: usize) -> Vec<u8> {
	let mut b = vec![0u8; n];
	getrandom::getrandom(&mut b).expect("OS random source");
	b
}

/// Convert.ToHexString (uppercase)
pub fn hex_upper(b: &[u8]) -> String {
	b.iter().map(|x| format!("{x:02X}")).collect()
}

/// Convert.ToHexString(RandomNumberGenerator.GetBytes(n)).ToLowerInvariant()
pub fn token(n: usize) -> String {
	hex_upper(&random_bytes(n)).to_lowercase()
}

pub fn sha256(b: &[u8]) -> [u8; 32] {
	Sha256::digest(b).into()
}

/// CryptographicOperations.FixedTimeEquals
pub fn fixed_eq(a: &[u8], b: &[u8]) -> bool {
	a.len() == b.len() && a.iter().zip(b).fold(0u8, |acc, (x, y)| acc | (x ^ y)) == 0
}

/// Uri.UnescapeDataString: %XX -> byte (anything else as is, '+' stays '+')
pub fn unescape(s: &str) -> String {
	if !s.contains('%') {
		return s.to_string();
	}
	let b = s.as_bytes();
	let mut out = Vec::with_capacity(b.len());
	let mut i = 0;
	let hex = |c: u8| (c as char).to_digit(16).map(|d| d as u8);
	while i < b.len() {
		if b[i] == b'%' && i + 2 < b.len()
			&& let (Some(h), Some(l)) = (hex(b[i + 1]), hex(b[i + 2])) {
				out.push(h * 16 + l);
				i += 3;
				continue;
			}
		out.push(b[i]);
		i += 1;
	}
	String::from_utf8_lossy(&out).into_owned()
}

/// Store.WriteAtomic: a temp file, then rename (a crash never leaves a half-written file)
pub fn write_atomic(path: &Path, text: &str) -> std::io::Result<()> {
	let mut tmp = path.as_os_str().to_owned();
	tmp.push(".tmp");
	std::fs::write(&tmp, text)?;
	std::fs::rename(&tmp, path)
}

/// File.WriteAllText after Directory.CreateDirectory (the profile store's write), but atomic: a crash mid-write never
/// leaves a cut profile (the C# server writes in place)
pub fn write_file(path: &Path, text: &str) -> std::io::Result<()> {
	if let Some(dir) = path.parent() {
		std::fs::create_dir_all(dir)?;
	}
	write_atomic(path, text)
}

/// a length in characters (UTF-16 units, as the game counts them)
pub fn chars(s: &str) -> usize {
	s.encode_utf16().count()
}

#[cfg(test)]
mod tests {
	use super::*;

	#[test]
	fn dates() {
		let t = Utc::parse("2026-12-04T01:02:03Z").unwrap();
		assert_eq!(t.json(), "2026-12-04T01:02:03Z");
		assert_eq!(Utc(t.0 + 1_234_500).json(), "2026-12-04T01:02:03.12345Z");
		assert_eq!(Utc(t.0 + 1_234_500).round_trip(), "2026-12-04T01:02:03.1234500Z");
		assert_eq!(Utc::parse("2026-12-04T01:02:03.1234567Z").unwrap().0, t.0 + 1_234_567);
		assert_eq!(Utc::parse("2026-12-03T22:02:03-03:00").unwrap(), t);
		assert_eq!(t.unix_secs(), 1796346123);
	}

	#[test]
	fn limiter() {
		let l = Limiter::new(2, 60);
		assert!(l.take("a") && l.take("a") && !l.take("a") && l.take("b"));
		assert!(!l.allows("a") && l.allows("c"));
	}

	#[test]
	fn unescape_like_dotnet() {
		assert_eq!(unescape("a%2Fb+c%zz%4"), "a/b+c%zz%4");
		assert_eq!(unescape("%C3%A9"), "\u{e9}");
	}
}
