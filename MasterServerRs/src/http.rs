//! Minimal keep-alive HTTP/1.1 server (Http.cs): Content-Length bodies (no chunked uploads), one thread per connection.
//! Built to face the internet (HARDENING.md): bounded request line, headers and body (checked before anything is
//! allocated), a deadline per request (slow senders are dropped), a cap on connections (total and per address),
//! Transfer-Encoding refused (no request smuggling through a proxy), and the client address taken from X-Forwarded-For
//! only when the connection comes from a trusted proxy.
use crate::util;
use std::collections::HashMap;
use std::io::{BufRead, BufReader, Read, Write};
use std::net::{IpAddr, TcpListener, TcpStream};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

/// a request line or one header line, at most
const MAX_LINE: usize = 8 * 1024;
/// all header lines together
const MAX_HEADERS_BYTES: usize = 32 * 1024;
const MAX_HEADERS: usize = 100;
/// a body (Content-Length): profiles are ~20 KB, the largest real body
pub const MAX_BODY: usize = 1 << 20;
/// the whole request (line, headers, body) must arrive within this; also the keep-alive idle time
const REQUEST_SECS: u64 = 30;
const MAX_CONNECTIONS: usize = 1024;
/// per client address (not applied to a trusted proxy's own connections)
const MAX_CONNECTIONS_PER_IP: usize = 32;

/// who may set the client address with X-Forwarded-For (the reverse proxy in front: --trusted-proxy)
#[derive(Clone, Default)]
pub struct Options {
	pub trusted_proxies: Vec<IpAddr>,
}

#[derive(Default, Clone)]
pub struct Request {
	pub method: String,
	pub target: String,
	pub remote_ip: String,
	/// from an absolute-form target, else the Host header without the port
	pub host: String,
	/// header names lowercased (lookups are case-insensitive)
	pub headers: HashMap<String, String>,
	pub body: Vec<u8>,
}

impl Request {
	pub fn path(&self) -> &str {
		self.target.split_once('?').map_or(&self.target, |(p, _)| p)
	}
	pub fn query_string(&self) -> &str {
		self.target.split_once('?').map_or("", |(_, q)| q)
	}
	pub fn header(&self, name: &str) -> Option<&str> {
		self.headers.get(&name.to_ascii_lowercase()).map(String::as_str)
	}
}

pub struct Response {
	pub status: u16,
	pub message: String,
	pub headers: Vec<(String, String)>,
	pub body: Vec<u8>,
}

impl Response {
	pub fn new(status: u16, message: &str, content_type: Option<&str>, body: Vec<u8>) -> Response {
		let headers = content_type.map(|t| vec![("content-type".to_string(), t.to_string())]).unwrap_or_default();
		Response { status, message: message.into(), headers, body }
	}
	/// HttpResponse.Text (text/html, as the original servers answered)
	pub fn text(s: &str) -> Response {
		Response::new(200, "OK", Some("text/html"), s.as_bytes().to_vec())
	}
	pub fn bytes(b: Vec<u8>, content_type: &str) -> Response {
		Response::new(200, "OK", Some(content_type), b)
	}
	pub fn not_found() -> Response {
		Response::new(404, "Not Found", None, vec![])
	}
	pub fn internal_error() -> Response {
		Response::new(500, "Internal Server Error", None, vec![])
	}
}

pub fn serve(bind: IpAddr, port: u16, opts: Options, handler: Arc<dyn Fn(&Request) -> Response + Send + Sync>) -> std::io::Result<()> {
	let l = TcpListener::bind((bind, port))?;
	let opts = Arc::new(opts);
	let open: Arc<Mutex<(usize, HashMap<IpAddr, usize>)>> = Arc::new(Mutex::new((0, HashMap::new())));
	for c in l.incoming() {
		let Ok(c) = c else { continue };
		let Ok(peer) = c.peer_addr().map(|a| canonical(a.ip())) else { continue };
		let proxy = opts.trusted_proxies.contains(&peer);
		{
			let mut o = open.lock().unwrap();
			let per_ip = o.1.get(&peer).copied().unwrap_or(0);
			if o.0 >= MAX_CONNECTIONS || (!proxy && per_ip >= MAX_CONNECTIONS_PER_IP) {
				continue; // dropped: closes the socket
			}
			o.0 += 1;
			*o.1.entry(peer).or_default() += 1;
		}
		let (h, opts2, open2) = (handler.clone(), opts.clone(), open.clone());
		let spawned = std::thread::Builder::new().spawn(move || {
			connection(c, peer, &opts2, &*h);
			let mut o = open2.lock().unwrap();
			o.0 -= 1;
			if let Some(n) = o.1.get_mut(&peer) {
				*n -= 1;
				if *n == 0 {
					o.1.remove(&peer);
				}
			}
		});
		if spawned.is_err() {
			let mut o = open.lock().unwrap();
			o.0 -= 1;
			if let Some(n) = o.1.get_mut(&peer) {
				*n -= 1;
			}
		}
	}
	Ok(())
}

/// an IPv4-mapped IPv6 address as the IPv4 one
fn canonical(ip: IpAddr) -> IpAddr {
	match ip {
		IpAddr::V6(v6) => v6.to_ipv4_mapped().map_or(ip, IpAddr::V4),
		v4 => v4,
	}
}

/// the client: the connection's address, or behind a trusted proxy the right-most X-Forwarded-For entry that is not one
/// of the trusted proxies (the entries left of it were written by the client and can be anything)
fn client_ip(peer: IpAddr, forwarded: Option<&str>, opts: &Options) -> IpAddr {
	if !opts.trusted_proxies.contains(&peer) {
		return peer;
	}
	let Some(f) = forwarded else { return peer };
	for part in f.rsplit(',') {
		match part.trim().parse::<IpAddr>().map(canonical) {
			Ok(ip) if opts.trusted_proxies.contains(&ip) => continue,
			Ok(ip) => return ip,
			Err(_) => return peer,
		}
	}
	peer
}

/// reads from the socket until a deadline (each read waits at most what is left of it)
struct Deadline {
	s: TcpStream,
	until: Instant,
}

impl Read for Deadline {
	fn read(&mut self, buf: &mut [u8]) -> std::io::Result<usize> {
		let left = self.until.saturating_duration_since(Instant::now());
		if left.is_zero() {
			return Err(std::io::ErrorKind::TimedOut.into());
		}
		self.s.set_read_timeout(Some(left))?;
		self.s.read(buf)
	}
}

/// why a request was refused before it reached the handler
enum Bad {
	/// the peer went away or timed out: just close
	Gone,
	/// answer this status, then close
	Status(u16, &'static str),
}

fn connection(c: TcpStream, peer: IpAddr, opts: &Options, handler: &(dyn Fn(&Request) -> Response + Send + Sync)) {
	let Ok(mut w) = c.try_clone() else { return };
	let _ = w.set_write_timeout(Some(Duration::from_secs(REQUEST_SECS)));
	let mut r = BufReader::new(Deadline { s: c, until: Instant::now() });
	loop {
		r.get_mut().until = Instant::now() + Duration::from_secs(REQUEST_SECS);
		let mut req = match read(&mut r) {
			Ok(req) => req,
			Err(Bad::Gone) => return,
			Err(Bad::Status(code, msg)) => {
				let _ = write(&mut w, &Response::new(code, msg, None, vec![]), true);
				return;
			}
		};
		req.remote_ip = client_ip(peer, req.header("X-Forwarded-For"), opts).to_string();
		let res = match std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| handler(&req))) {
			Ok(res) => res,
			Err(_) => {
				util::log(&format!("ERROR {} {}: panic", req.method, req.path()));
				Response::internal_error()
			}
		};
		let close = req.header("Connection").is_some_and(|v| v.eq_ignore_ascii_case("close"));
		if write(&mut w, &res, close).is_err() || close {
			return;
		}
	}
}

/// one line (CRLF or LF), at most `max` bytes; Err(Status) when longer
fn read_line(r: &mut impl BufRead, max: usize) -> Result<Option<String>, Bad> {
	let mut buf = Vec::new();
	let n = (&mut *r).take(max as u64 + 1).read_until(b'\n', &mut buf).map_err(|_| Bad::Gone)?;
	if n == 0 {
		return Ok(None);
	}
	if !buf.ends_with(b"\n") {
		return Err(if n > max { Bad::Status(431, "Request Header Fields Too Large") } else { Bad::Gone });
	}
	Ok(Some(String::from_utf8_lossy(&buf).trim_end_matches(['\r', '\n']).to_string()))
}

fn read(r: &mut impl BufRead) -> Result<Request, Bad> {
	let line = read_line(r, MAX_LINE)?.ok_or(Bad::Gone)?;
	if line.is_empty() {
		return Err(Bad::Gone);
	}
	let mut parts = line.split(' ');
	let (Some(method), Some(target), Some(version), None) = (parts.next(), parts.next(), parts.next(), parts.next()) else {
		return Err(Bad::Status(400, "Bad Request"));
	};
	if method.is_empty() || !method.bytes().all(|b| b.is_ascii_uppercase()) || !version.starts_with("HTTP/1.") {
		return Err(Bad::Status(400, "Bad Request"));
	}
	let mut req = Request { method: method.into(), target: target.into(), ..Default::default() };
	// absolute-form target (proxy style): keep only path + query
	for scheme in ["http://", "https://"] {
		if let Some(rest) = req.target.strip_prefix(scheme) {
			let i = rest.find('/').unwrap_or(rest.len());
			req.host = rest[..i].split(':').next().unwrap_or("").to_string();
			req.target = if i < rest.len() { rest[i..].to_string() } else { "/".into() };
			break;
		}
	}
	let (mut bytes, mut count) = (0usize, 0usize);
	let mut content_length: Option<usize> = None;
	loop {
		let Some(line) = read_line(r, MAX_LINE)? else { return Err(Bad::Gone) };
		if line.is_empty() {
			break;
		}
		bytes += line.len() + 2;
		count += 1;
		if bytes > MAX_HEADERS_BYTES || count > MAX_HEADERS {
			return Err(Bad::Status(431, "Request Header Fields Too Large"));
		}
		let Some(i) = line.find(':').filter(|&i| i > 0) else { return Err(Bad::Status(400, "Bad Request")) };
		let (name, value) = (line[..i].trim().to_ascii_lowercase(), line[i + 1..].trim().to_string());
		if name == "transfer-encoding" {
			// chunked bodies are not read here: refusing them is what keeps a proxy and this server agreeing on where a
			// request ends
			return Err(Bad::Status(501, "Not Implemented"));
		}
		if name == "content-length" {
			let n = value.parse::<usize>().map_err(|_| Bad::Status(400, "Bad Request"))?;
			if content_length.is_some_and(|c| c != n) {
				return Err(Bad::Status(400, "Bad Request"));
			}
			content_length = Some(n);
		}
		req.headers.insert(name, value);
	}
	if req.host.is_empty() {
		req.host = req.header("Host").map(|h| h.split(':').next().unwrap_or("").to_string()).unwrap_or_default();
	}
	match content_length {
		Some(n) if n > MAX_BODY => return Err(Bad::Status(413, "Payload Too Large")),
		Some(n) if n > 0 => {
			let mut body = vec![0u8; n];
			r.read_exact(&mut body).map_err(|_| Bad::Gone)?;
			req.body = body;
		}
		_ => {}
	}
	Ok(req)
}

fn write(w: &mut impl Write, r: &Response, close: bool) -> std::io::Result<()> {
	let mut head = format!("HTTP/1.1 {} {}\r\n", r.status, r.message);
	for (k, v) in &r.headers {
		if !["transfer-encoding", "content-length", "connection", "content-encoding"].iter().any(|h| k.eq_ignore_ascii_case(h)) {
			head.push_str(&format!("{k}: {v}\r\n"));
		}
	}
	if close {
		head.push_str("Connection: close\r\n");
	}
	head.push_str(&format!("Content-Length: {}\r\n\r\n", r.body.len()));
	w.write_all(head.as_bytes())?;
	w.write_all(&r.body)?;
	w.flush()
}

#[cfg(test)]
mod tests {
	use super::*;

	fn parse(raw: &str) -> Result<Request, u16> {
		read(&mut std::io::Cursor::new(raw.as_bytes().to_vec())).map_err(|b| match b {
			Bad::Gone => 0,
			Bad::Status(c, _) => c,
		})
	}

	#[test]
	fn limits() {
		assert_eq!(parse("POST / HTTP/1.1\r\nContent-Length: 99999999999\r\n\r\n").err(), Some(413));
		assert_eq!(parse("POST / HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n").err(), Some(501));
		assert_eq!(parse("POST / HTTP/1.1\r\nContent-Length: 2\r\nContent-Length: 3\r\n\r\nabc").err(), Some(400));
		assert_eq!(parse(&format!("GET /{} HTTP/1.1\r\n\r\n", "a".repeat(MAX_LINE))).err(), Some(431));
		let many: String = (0..200).map(|i| format!("X-{i}: y\r\n")).collect();
		assert_eq!(parse(&format!("GET / HTTP/1.1\r\n{many}\r\n")).err(), Some(431));
		assert_eq!(parse("GET / HTTP/1.1\r\nContent-Length: 5\r\n\r\nab").err(), Some(0));
		let ok = parse("POST /x?y=1 HTTP/1.1\r\nHost: a.b:80\r\nContent-Length: 3\r\n\r\nabc").ok().unwrap();
		assert_eq!((ok.path(), ok.host.as_str(), ok.body.as_slice()), ("/x", "a.b", &b"abc"[..]));
	}

	#[test]
	fn forwarded_for() {
		let proxy: IpAddr = "127.0.0.1".parse().unwrap();
		let opts = Options { trusted_proxies: vec![proxy] };
		let ip = |peer: &str, f: Option<&str>| client_ip(peer.parse().unwrap(), f, &opts).to_string();
		assert_eq!(ip("127.0.0.1", Some("6.6.6.6, 1.2.3.4")), "1.2.3.4");
		assert_eq!(ip("127.0.0.1", Some("1.2.3.4, 127.0.0.1")), "1.2.3.4");
		assert_eq!(ip("127.0.0.1", None), "127.0.0.1");
		assert_eq!(ip("127.0.0.1", Some("junk")), "127.0.0.1");
		assert_eq!(ip("5.5.5.5", Some("1.2.3.4")), "5.5.5.5");
	}
}
