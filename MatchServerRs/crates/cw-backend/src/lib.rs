//! HtmlLayer: the web API client (phase 4) (PLAN.md section 4.1, MasterServer README "Match server routes").
//!
//! A blocking HTTP/1.1 client (`ureq`, plain HTTP) on one worker thread. The game layer submits requests and drains
//! the answers on the main thread at the frame phase where the oracle's `WebRequest` callbacks run, so it sees them at
//! the same point in the frame. Bodies are opaque strings: the game layer produces and consumes them.
//! `X-Server-Key` comes from env `CW_SERVER_KEY`; empty = community server, which never sends saves.

use std::sync::mpsc::{Receiver, Sender, channel};
use std::thread::JoinHandle;
use std::time::Duration;

/// Which call an answer belongs to (the game layer picks its callback from this and `tag`).
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum Kind {
    Register,
    Heartbeat,
    Unlist,
    VerifyPlayer,
    LoadProfile,
    LoadMastering,
    GameData,
    SaveProfile,
    SaveMastering,
}

#[derive(Debug)]
struct Job {
    ticket: u64,
    kind: Kind,
    method: &'static str,
    path: String,
    body: Option<String>,
}

/// The answer to one submitted request.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Answer {
    /// returned by the `submit`-style call
    pub ticket: u64,
    pub kind: Kind,
    /// HTTP status; 0 when no answer came (connection failed): see `error`
    pub status: u16,
    pub body: String,
    pub error: Option<String>,
}

impl Answer {
    pub fn ok(&self) -> bool {
        self.error.is_none() && (200..300).contains(&self.status)
    }
}

pub struct Backend {
    tx: Option<Sender<Job>>,
    rx: Receiver<Answer>,
    worker: Option<JoinHandle<()>>,
    next: u64,
    official: bool,
}

/// `CW_SERVER_KEY` from the environment ("" when unset).
pub fn server_key_from_env() -> String {
    std::env::var("CW_SERVER_KEY").unwrap_or_default()
}

fn percent(s: &str) -> String {
    let mut o = String::new();
    for b in s.bytes() {
        if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) {
            o.push(b as char);
        } else {
            o.push_str(&format!("%{b:02X}"));
        }
    }
    o
}

impl Backend {
    /// `base_url` like `http://127.0.0.1:8080` (no trailing slash needed). `server_key` empty = community.
    pub fn new(base_url: &str, server_key: &str) -> Backend {
        let (tx, jobs) = channel::<Job>();
        let (answers, rx) = channel::<Answer>();
        // `--cw-net server=<host:port>` (WebArchive: `"http://" + host:port`); a full URL is taken as given
        let t = base_url.trim_end_matches('/');
        let base = if t.contains("://") { t.to_string() } else { format!("http://{t}") };
        let key = server_key.to_string();
        let worker = std::thread::Builder::new()
            .name("cw-backend".into())
            .spawn(move || {
                let agent = ureq::AgentBuilder::new()
                    .timeout_connect(Duration::from_secs(5))
                    .timeout(Duration::from_secs(20))
                    .build();
                // the log (stdout, the server's log file): the listing's state when it changes, every save's result
                let mut listed: Option<bool> = None;
                while let Ok(job) = jobs.recv() {
                    let mut req = agent.request(job.method, &format!("{base}{}", job.path));
                    if !key.is_empty() {
                        req = req.set("X-Server-Key", &key);
                    }
                    let send = |req: ureq::Request| match &job.body {
                        Some(b) => req.set("Content-Type", "application/json").send_string(b),
                        None => req.call(),
                    };
                    let mut res = send(req.clone());
                    // a pooled keep-alive connection the master already closed fails at once ("connection reset"): calls
                    // that are safe to repeat are tried once more on a new connection (never a save: it could apply twice)
                    let repeatable = !matches!(job.kind, Kind::SaveProfile | Kind::SaveMastering);
                    if repeatable && matches!(res, Err(ureq::Error::Transport(_))) { res = send(req); }
                    let (status, body, error) = match res {
                        Ok(r) => (r.status(), r.into_string().unwrap_or_default(), None),
                        // 4xx/5xx still carry the server's answer body (e.g. {"error":..})
                        Err(ureq::Error::Status(code, r)) => (code, r.into_string().unwrap_or_default(), None),
                        Err(e) => (0, String::new(), Some(e.to_string())),
                    };
                    let why = || error.clone().unwrap_or_else(|| format!("HTTP {status} {}", body.chars().take(200).collect::<String>()));
                    match job.kind {
                        Kind::Register | Kind::Heartbeat => {
                            let ok = status == 200;
                            if listed != Some(ok) {
                                if ok { println!("[master] listed at {base}{}", if listed.is_some() { " again" } else { "" }); }
                                else { println!("[master] {} failed: {} (the server drops off the list if this goes on)", if job.kind == Kind::Register { "registration" } else { "heartbeat" }, why()); }
                                listed = Some(ok);
                            }
                        }
                        Kind::Unlist => println!("[master] unlist: {}", if status == 200 { "done".to_string() } else { why() }),
                        Kind::SaveProfile | Kind::SaveMastering => {
                            let what = if job.kind == Kind::SaveProfile { "profile save" } else { "mastering save" };
                            if status == 200 && !body.contains("\"result\":1") { println!("[master] {what} {}: ok", job.path); }
                            else { println!("[master] {what} {} FAILED: {}", job.path, why()); }
                        }
                        Kind::VerifyPlayer | Kind::LoadProfile | Kind::LoadMastering | Kind::GameData if status != 200 && status != 404 => {
                            println!("[master] {} {}: {}", job.method, job.path, why());
                        }
                        _ => {}
                    }
                    if answers.send(Answer { ticket: job.ticket, kind: job.kind, status, body, error }).is_err() {
                        break;
                    }
                }
            })
            .expect("spawn cw-backend worker");
        Backend { tx: Some(tx), rx, worker: Some(worker), next: 1, official: !server_key.is_empty() }
    }

    /// Same, with the key from `CW_SERVER_KEY`.
    pub fn from_env(base_url: &str) -> Backend {
        Backend::new(base_url, &server_key_from_env())
    }

    /// An official server (has a key): the only kind that saves.
    pub fn is_official(&self) -> bool {
        self.official
    }

    fn submit(&mut self, kind: Kind, method: &'static str, path: String, body: Option<String>) -> u64 {
        let ticket = self.next;
        self.next += 1;
        if let Some(tx) = &self.tx {
            let _ = tx.send(Job { ticket, kind, method, path, body });
        }
        ticket
    }

    /// Answers that arrived since the last call, oldest first. Never blocks; call it at the frame phase of web callbacks.
    pub fn drain(&self) -> Vec<Answer> {
        self.rx.try_iter().collect()
    }

    /// Block up to `timeout` for the next answer (tests, boot sequencing).
    pub fn wait(&self, timeout: Duration) -> Option<Answer> {
        self.rx.recv_timeout(timeout).ok()
    }

    /// `POST /v1/servers`: `host_info_json` is the HostInfo JSON as the Godot server sends it. Also the heartbeat body.
    fn server_body(proto: &str, port: u16, host_info_json: &str) -> String {
        format!(
            "{{\"proto\":{},\"port\":{port},\"hostInfo\":{host_info_json}}}",
            serde_json::to_string(proto).unwrap()
        )
    }

    pub fn register(&mut self, proto: &str, port: u16, host_info_json: &str) -> u64 {
        self.submit(Kind::Register, "POST", "/v1/servers".into(), Some(Self::server_body(proto, port, host_info_json)))
    }

    /// Re-register with the current HostInfo (player count): at least twice per `serverTtlSeconds`.
    pub fn heartbeat(&mut self, proto: &str, port: u16, host_info_json: &str) -> u64 {
        self.submit(Kind::Heartbeat, "POST", "/v1/servers".into(), Some(Self::server_body(proto, port, host_info_json)))
    }

    /// `DELETE /v1/servers/<port>` on shutdown.
    pub fn unlist(&mut self, port: u16) -> u64 {
        self.submit(Kind::Unlist, "DELETE", format!("/v1/servers/{port}"), None)
    }

    /// `POST /v1/players/verify`: 200 `{id,nick,permission}` or 404 for a wrong hash. `port` = this server's listed port.
    pub fn verify_player(&mut self, user_id: i64, hash: &str, port: u16) -> u64 {
        let body = format!("{{\"id\":{user_id},\"hash\":{},\"port\":{port}}}", serde_json::to_string(hash).unwrap());
        self.submit(Kind::VerifyPlayer, "POST", "/v1/players/verify".into(), Some(body))
    }

    /// `GET /v1/profiles/<id>`: the same text `idload` returned. `port` lets a community server be recognised as listed.
    pub fn load_profile(&mut self, user_id: i64, port: u16) -> u64 {
        self.submit(Kind::LoadProfile, "GET", format!("/v1/profiles/{user_id}?port={port}"), None)
    }

    /// `GET /v1/profiles/<id>/mastering`: the text of `customization/server/load/<id>`.
    pub fn load_mastering(&mut self, user_id: i64, port: u16) -> u64 {
        self.submit(Kind::LoadMastering, "GET", format!("/v1/profiles/{user_id}/mastering?port={port}"), None)
    }

    /// `GET /v1/gamedata/<name>`, e.g. `setting/getGlobals`.
    pub fn gamedata(&mut self, name: &str) -> u64 {
        let path: Vec<String> = name.split('/').map(percent).collect();
        self.submit(Kind::GameData, "GET", format!("/v1/gamedata/{}", path.join("/")), None)
    }

    /// `POST /v1/profiles/<id>/save` with the exact `idsave` body. `None` (nothing sent) for a community server.
    pub fn save_profile(&mut self, user_id: i64, body: &str) -> Option<u64> {
        self.official.then(|| self.submit(Kind::SaveProfile, "POST", format!("/v1/profiles/{user_id}/save"), Some(body.to_string())))
    }

    /// `POST /v1/profiles/<id>/mastering` with the `customization/player/save` body. `None` for a community server.
    pub fn save_mastering(&mut self, user_id: i64, body: &str) -> Option<u64> {
        self.official.then(|| self.submit(Kind::SaveMastering, "POST", format!("/v1/profiles/{user_id}/mastering"), Some(body.to_string())))
    }
}

impl Drop for Backend {
    /// Pending requests finish (the shutdown unlist included), then the worker ends.
    fn drop(&mut self) {
        self.tx = None;
        if let Some(w) = self.worker.take() {
            let _ = w.join();
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::{Read, Write};
    use std::net::TcpListener;
    use std::sync::{Arc, Mutex};

    /// (request head lower-cased incl. headers, body) per request
    type Log = Arc<Mutex<Vec<(String, String)>>>;

    /// serves `replies` (status, body) in order, one connection per request, then stops
    fn server(replies: Vec<(u16, &'static str)>) -> (String, Log) {
        let l = TcpListener::bind("127.0.0.1:0").unwrap();
        let url = format!("http://{}", l.local_addr().unwrap());
        let log: Log = Arc::default();
        let l2 = log.clone();
        std::thread::spawn(move || {
            for (status, reply) in replies {
                let (mut s, _) = l.accept().unwrap();
                let mut buf = Vec::new();
                let mut chunk = [0u8; 4096];
                let (head, body) = loop {
                    let n = s.read(&mut chunk).unwrap();
                    buf.extend_from_slice(&chunk[..n]);
                    let text = String::from_utf8_lossy(&buf).to_string();
                    if let Some(i) = text.find("\r\n\r\n") {
                        let head = text[..i].to_lowercase();
                        let want = head
                            .lines()
                            .find_map(|h| h.strip_prefix("content-length: "))
                            .map(|v| v.trim().parse::<usize>().unwrap())
                            .unwrap_or(0);
                        if buf.len() >= i + 4 + want || n == 0 {
                            break (head, text[i + 4..].to_string());
                        }
                    }
                };
                l2.lock().unwrap().push((head, body));
                write!(s, "HTTP/1.1 {status} X\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{reply}", reply.len()).unwrap();
            }
        });
        (url, log)
    }

    fn one(b: &Backend) -> Answer {
        b.wait(Duration::from_secs(10)).expect("answer")
    }

    #[test]
    fn register_sends_key_and_host_info() {
        let (url, log) = server(vec![(200, "{\"ttl\":60}")]);
        let mut b = Backend::new(&url, "k1");
        let t = b.register("cw-enet/1", 7777, "{\"name\":\"RS\"}");
        let a = one(&b);
        assert_eq!((a.ticket, a.kind.clone(), a.status, a.body.as_str()), (t, Kind::Register, 200, "{\"ttl\":60}"));
        let (head, body) = log.lock().unwrap()[0].clone();
        assert!(head.starts_with("post /v1/servers "), "{head}");
        assert!(head.contains("x-server-key: k1"));
        assert_eq!(body, "{\"proto\":\"cw-enet/1\",\"port\":7777,\"hostInfo\":{\"name\":\"RS\"}}");
        assert!(serde_json::from_str::<serde_json::Value>(&body).is_ok());
    }

    #[test]
    fn every_route_path_and_body() {
        let (url, log) = server(vec![(200, "a"), (200, "b"), (200, "c"), (200, "d"), (200, "e"), (200, "f"), (200, "g"), (200, "h")]);
        let mut b = Backend::new(&url, "k");
        b.heartbeat("cw-enet/1", 1, "{}");
        b.unlist(7777);
        b.verify_player(42, "ab\"c", 7777);
        b.load_profile(42, 7777);
        b.load_mastering(42, 7777);
        b.gamedata("setting/getGlobals");
        b.save_profile(42, "RAW-SAVE").unwrap();
        b.save_mastering(42, "{\"42\":{}}").unwrap();
        let mut got = Vec::new();
        for _ in 0..8 {
            got.push(one(&b));
        }
        // one worker: answers come back in submit order
        assert_eq!(got.iter().map(|a| a.ticket).collect::<Vec<_>>(), (1..=8).collect::<Vec<_>>());
        let l = log.lock().unwrap();
        let line = |i: usize| l[i].0.lines().next().unwrap().trim_end_matches(" http/1.1").to_string();
        assert_eq!(line(0), "post /v1/servers");
        assert_eq!(line(1), "delete /v1/servers/7777");
        assert_eq!((line(2).as_str(), l[2].1.as_str()), ("post /v1/players/verify", "{\"id\":42,\"hash\":\"ab\\\"c\",\"port\":7777}"));
        assert_eq!(line(3), "get /v1/profiles/42?port=7777");
        assert_eq!(line(4), "get /v1/profiles/42/mastering?port=7777");
        assert_eq!(line(5), "get /v1/gamedata/setting/getglobals");
        assert_eq!((line(6).as_str(), l[6].1.as_str()), ("post /v1/profiles/42/save", "RAW-SAVE"));
        assert_eq!((line(7).as_str(), l[7].1.as_str()), ("post /v1/profiles/42/mastering", "{\"42\":{}}"));
    }

    #[test]
    fn community_has_no_key_and_never_saves() {
        let (url, log) = server(vec![(200, "{}")]);
        let mut b = Backend::new(&url, "");
        assert!(!b.is_official());
        assert!(b.save_profile(1, "x").is_none());
        assert!(b.save_mastering(1, "x").is_none());
        b.heartbeat("cw-enet/1", 1, "{}");
        one(&b);
        assert!(!log.lock().unwrap()[0].0.contains("x-server-key"));
    }

    #[test]
    fn error_status_keeps_the_body_and_connection_failure_is_reported() {
        let (url, _) = server(vec![(404, "{\"error\":\"no\"}")]);
        let mut b = Backend::new(&url, "k");
        b.verify_player(1, "bad", 1);
        let a = one(&b);
        assert_eq!((a.status, a.body.as_str(), a.ok()), (404, "{\"error\":\"no\"}", false));
        // nothing listens here any more
        let dead = TcpListener::bind("127.0.0.1:0").unwrap();
        let url = format!("http://{}", dead.local_addr().unwrap());
        drop(dead);
        let mut b = Backend::new(&url, "k");
        b.unlist(1);
        let a = one(&b);
        assert_eq!(a.status, 0);
        assert!(a.error.is_some() && !a.ok());
    }

    #[test]
    fn drain_never_blocks() {
        let (url, _) = server(vec![(200, "x")]);
        let mut b = Backend::new(&url, "k");
        assert!(b.drain().is_empty());
        b.gamedata("a b");
        let a = one(&b);
        assert_eq!(a.body, "x");
        assert!(b.drain().is_empty());
    }
}
