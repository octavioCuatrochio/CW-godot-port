//! Minimal keep-alive HTTP/1.1 server (Http.cs): Content-Length bodies (no chunked uploads), one thread per connection.
use crate::util;
use std::collections::HashMap;
use std::io::{BufRead, BufReader, Write};
use std::net::{IpAddr, TcpListener, TcpStream};
use std::sync::Arc;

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

pub fn serve(bind: IpAddr, port: u16, handler: Arc<dyn Fn(&Request) -> Response + Send + Sync>) -> std::io::Result<()> {
	let l = TcpListener::bind((bind, port))?;
	for c in l.incoming() {
		let Ok(c) = c else { continue };
		let h = handler.clone();
		std::thread::spawn(move || connection(c, &*h));
	}
	Ok(())
}

fn connection(c: TcpStream, handler: &(dyn Fn(&Request) -> Response + Send + Sync)) {
	let ip = match c.peer_addr().map(|a| a.ip()) {
		Ok(IpAddr::V6(v6)) => v6.to_ipv4_mapped().map_or(v6.to_string(), |v4| v4.to_string()),
		Ok(IpAddr::V4(v4)) => v4.to_string(),
		Err(_) => "127.0.0.1".into(),
	};
	let Ok(mut w) = c.try_clone() else { return };
	let mut r = BufReader::new(c);
	loop {
		let Some(mut req) = read(&mut r) else { return };
		req.remote_ip = ip.clone();
		let res = match std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| handler(&req))) {
			Ok(res) => res,
			Err(_) => {
				util::log(&format!("ERROR {} {}: panic", req.method, req.path()));
				Response::internal_error()
			}
		};
		if write(&mut w, &res).is_err() {
			return;
		}
		if req.header("Connection").is_some_and(|v| v.eq_ignore_ascii_case("close")) {
			return;
		}
	}
}

fn read_line(r: &mut impl BufRead) -> Option<String> {
	let mut buf = Vec::new();
	let n = r.read_until(b'\n', &mut buf).ok()?;
	if n == 0 {
		return None;
	}
	Some(String::from_utf8_lossy(&buf).trim_end_matches(['\r', '\n']).to_string())
}

fn read(r: &mut impl BufRead) -> Option<Request> {
	let line = read_line(r)?;
	if line.is_empty() {
		return None;
	}
	let mut parts = line.split(' ');
	let (method, target) = (parts.next()?, parts.next()?);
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
	while let Some(line) = read_line(r) {
		if line.is_empty() {
			break;
		}
		if let Some(i) = line.find(':').filter(|&i| i > 0) {
			req.headers.insert(line[..i].trim().to_ascii_lowercase(), line[i + 1..].trim().to_string());
		}
	}
	if req.host.is_empty() {
		req.host = req.header("Host").map(|h| h.split(':').next().unwrap_or("").to_string()).unwrap_or_default();
	}
	if let Some(n) = req.header("Content-Length").and_then(|v| v.parse::<usize>().ok()).filter(|&n| n > 0) {
		let mut body = vec![0u8; n];
		r.read_exact(&mut body).ok()?;
		req.body = body;
	}
	Some(req)
}

fn write(w: &mut impl Write, r: &Response) -> std::io::Result<()> {
	let mut head = format!("HTTP/1.1 {} {}\r\n", r.status, r.message);
	for (k, v) in &r.headers {
		if !["transfer-encoding", "content-length", "connection", "content-encoding"].iter().any(|h| k.eq_ignore_ascii_case(h)) {
			head.push_str(&format!("{k}: {v}\r\n"));
		}
	}
	head.push_str(&format!("Content-Length: {}\r\n\r\n", r.body.len()));
	w.write_all(head.as_bytes())?;
	w.write_all(&r.body)?;
	w.flush()
}
