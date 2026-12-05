//! `cw-master-server --selftest` (also `cargo test`): the /v1 routes in process, no sockets, on a throw-away data dir with
//! a tiny test profile and two test "recordings". The C# server's SelfTest.cs checks, minus the game API's host lists,
//! plus the player routes (register, login, tickets, consent). Exit code 0 = all pass.
use crate::accounts::Accounts;
use crate::archive::Archive;
use crate::config::Config;
use crate::http::{Request, Response};
use crate::json;
use crate::original::OriginalServers;
use crate::profiles::Store;
use crate::v1::V1;
use serde_json::Value;
use std::io::Write;
use std::sync::Arc;

struct T {
	pass: u32,
	fail: u32,
}

impl T {
	fn check(&mut self, ok: bool, what: &str) {
		if ok {
			self.pass += 1;
		} else {
			self.fail += 1;
			println!("FAIL {what}");
		}
	}
}

fn req(method: &str, target: &str, ip: &str, key: Option<&str>, body: &[u8]) -> Request {
	let mut r = Request { method: method.into(), target: target.into(), remote_ip: ip.into(), body: body.to_vec(), ..Default::default() };
	if let Some(k) = key {
		r.headers.insert("x-server-key".into(), k.into());
	}
	r
}

fn text(r: &Response) -> String {
	String::from_utf8_lossy(&r.body).into_owned()
}

fn j(r: &Response) -> Value {
	json::parse(&text(r)).unwrap_or(Value::Null)
}

pub fn run() -> i32 {
	let dir = std::env::temp_dir().join(format!("cwmaster-rs-selftest-{}", crate::util::token(4)));
	std::fs::create_dir_all(&dir).expect("temp dir");
	let mut t = T { pass: 0, fail: 0 };
	body(&dir, &mut t);
	let _ = std::fs::remove_dir_all(&dir);
	println!("selftest: {} passed, {} failed", t.pass, t.fail);
	if t.fail == 0 { 0 } else { 1 }
}

fn body(dir: &std::path::Path, t: &mut T) {
	let seed = dir.join("seed.json");
	std::fs::write(
		&seed,
		r#"{"result":0,"data":{"username":"Seed","permission":2,"currentLevel":5,"email":"private@example.test","gp":10},"stats":{"kills":[1,2]},"class":{"c":1}}"#,
	)
	.unwrap();
	let config = Config { official_server_keys: vec!["official-key".into()], server_ttl_seconds: 1, ..Default::default() };
	let archive = Arc::new(Archive::with_adm(&[
		("setting/getGlobals", r#"{"result":0,"data":{"a":1},"roulette":{"bonus":{"cr":[{"amount":10}]}}}"#),
		("setting/getRoulette", r#"{"bonus":{"cr":[{"chance":1}]},"dailyCount":3,"attemptCost":2}"#),
		("customization/player/load", r#"{"result":0,"data":{"m":1}}"#),
	]));
	let accounts = Accounts::open(dir).unwrap();
	let store = Store::open(dir, &seed, archive.clone());
	let v1 = V1::new(config, accounts.clone(), store, OriginalServers::new("http://127.0.0.1:1", "0"), archive);
	let call = |m: &str, target: &str, ip: &str, key: Option<&str>, b: &str| v1.handle(&req(m, target, ip, key, b.as_bytes()));

	let acc = accounts.register("player@example.test", "password-for-test", Some("Tester"), None).unwrap();
	v1.store.create_profile(&acc, None).unwrap();
	let (id, host) = (acc.id.to_string(), "10.0.0.5");
	let host_info = r#"{"name":"RS","proto":"cw-enet/1","playerCount":3}"#;

	// 1. register with hostInfo (official) and without (community); both listed
	let reg = call("POST", "/v1/servers", host, Some("official-key"), &format!(r#"{{"proto":"cw-enet/1","port":7777,"name":"RS","hostInfo":{host_info}}}"#));
	t.check(reg.status == 200 && j(&reg)["server"]["official"] == Value::Bool(true) && j(&reg)["ttl"] == json::int(1), &format!("register official: {}", text(&reg)));
	let no_info = call("POST", "/v1/servers", host, None, r#"{"proto":"cw-enet/1","port":7778,"name":"a community"}"#);
	t.check(no_info.status == 200, "register community");
	let list = j(&call("GET", "/v1/servers?proto=cw-enet%2F1", host, None, ""));
	let servers = list["servers"].as_array().cloned().unwrap_or_default();
	t.check(
		servers.len() == 2 && servers[0]["port"] == json::int(7777) && servers[0]["ip"] == Value::String(host.into()) && servers[1]["official"] == Value::Bool(false),
		&format!("list: official first, ip as seen: {list}"),
	);
	t.check(call("POST", "/v1/servers", host, Some("bad-key"), r#"{"proto":"cw-enet/1","port":7779}"#).status == 403, "unknown key -> 403");
	t.check(call("POST", "/v1/servers", host, None, r#"{"proto":"cw-raknet","port":7779}"#).status == 400, "unknown proto -> 400");
	t.check(call("POST", "/v1/servers", host, None, r#"{"proto":"cw-enet/1","port":"7779"}"#).status == 400, "port as a string -> 400");

	// 2. verify: constant-time hash compare, listed callers only
	let hash = accounts.by_id(acc.id).unwrap().auth_hash.unwrap();
	let vb = |h: &str, port: u16| format!(r#"{{"id":{id},"hash":"{h}","port":{port}}}"#);
	let ok = call("POST", "/v1/players/verify", host, None, &vb(&hash, 7778));
	t.check(
		ok.status == 200 && j(&ok)["nick"] == Value::String("Tester".into()) && j(&ok)["permission"] == json::int(0) && json::text(j(&ok).get("id")) == Some(id.clone()),
		&format!("verify ok (community server): {}", text(&ok)),
	);
	t.check(call("POST", "/v1/players/verify", host, Some("official-key"), &vb(&hash, 7777)).status == 200, "verify ok (official server)");
	t.check(call("POST", "/v1/players/verify", host, None, &vb(&format!("0{}", &hash[1..]), 7778)).status == 404, "verify wrong hash -> 404");
	t.check(call("POST", "/v1/players/verify", host, None, &vb(&hash, 9999)).status == 403, "verify unlisted port -> 403");
	t.check(call("POST", "/v1/players/verify", "10.9.9.9", None, &vb(&hash, 7778)).status == 403, "verify unlisted ip -> 403");

	// 3. profile and mastering loads
	let expect = v1.store.profile_of(acc.id).load().unwrap();
	let full = call("GET", &format!("/v1/profiles/{id}"), host, Some("official-key"), "");
	t.check(text(&full) == expect, "official profile == idload text");
	t.check(j(&full)["newUser"] == Value::Bool(true) && j(&full)["data"]["currentLevel"] == json::int(0) && j(&full)["data"]["username"] == "Tester", "fresh profile");
	let comm = call("GET", &format!("/v1/profiles/{id}?port=7778"), host, None, "");
	t.check(
		comm.status == 200 && j(&comm)["data"].get("email").is_none() && j(&comm)["data"].get("currentLevel").is_some() && j(&comm).get("stats").is_some(),
		"community profile: game format minus private fields",
	);
	let public = call("GET", &format!("/v1/profiles/{id}"), host, None, "");
	t.check(j(&public)["nick"] == "Tester" && j(&public).get("data").is_none(), "anonymous profile: public part only");
	let mast = call("GET", &format!("/v1/profiles/{id}/mastering"), host, Some("official-key"), "");
	t.check(mast.status == 200 && text(&mast) == r#"{"result":0,"data":{"m":1}}"#, &format!("mastering text: {}", text(&mast)));
	t.check(call("GET", &format!("/v1/profiles/{id}/mastering"), host, None, "").status == 403, "mastering without key or listing -> 403");
	t.check(call("GET", &format!("/v1/profiles/{id}/mastering?port=7778"), host, None, "").status == 200, "mastering for a listed community server");

	// 4. saves: official only, idsave's body (zlib) merged
	let mut z = flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::default());
	z.write_all(br#"{"data":{"currentLevel":9}}"#).unwrap();
	let zl = z.finish().unwrap();
	let save = |key: Option<&str>, b: &[u8]| v1.handle(&req("POST", &format!("/v1/profiles/{id}/save"), host, key, b));
	t.check(save(None, &zl).status == 403, "community save -> 403");
	t.check(call("POST", &format!("/v1/profiles/{id}/mastering"), host, None, "{}").status == 403, "community mastering save -> 403");
	let sv = save(Some("official-key"), &zl);
	t.check(sv.status == 200 && text(&sv) == r#"{"result":0}"#, &format!("official save answer: {}", text(&sv)));
	let after = json::parse(&v1.store.profile_of(acc.id).load().unwrap()).unwrap();
	t.check(after["data"]["currentLevel"] == json::int(9) && after.get("stats").is_some() && after.get("class").is_some(), "save merged, kept the rest");
	let plain = save(Some("official-key"), b"json=%7B%22data%22%3A%7B%22currentLevel%22%3A10%7D%7D");
	let lvl = json::parse(&v1.store.profile_of(acc.id).load().unwrap()).unwrap()["data"]["currentLevel"].clone();
	t.check(text(&plain) == r#"{"result":0}"# && lvl == json::int(10), "save with json= body");
	t.check(save(Some("official-key"), b"not json").status == 400, "save with a bad body -> 400");
	t.check(
		text(&call("POST", &format!("/v1/profiles/{id}/mastering"), host, Some("official-key"), &format!(r#"{{"{id}":{{}}}}"#))) == r#"{"result":0}"#,
		"official mastering save",
	);
	t.check(call("POST", "/v1/profiles/424242/save", host, Some("official-key"), "{}").status == 404, "save for unknown player -> 404");
	let on_disk = std::fs::read_to_string(dir.join(format!("profiles/{id}.json"))).unwrap();
	t.check(on_disk == v1.store.profile_of(acc.id).load().unwrap(), "profile file == load text");

	// 5. game data
	let gd = call("GET", "/v1/gamedata/setting/getGlobals", host, None, "");
	t.check(gd.status == 200 && text(&gd) == r#"{"result":0,"data":{"a":1},"roulette":{"bonus":{"cr":[{"amount":10}]}}}"#, &format!("gamedata: {}", text(&gd)));
	t.check(call("GET", "/v1/gamedata/setting/none", host, None, "").status == 404, "gamedata unknown -> 404");

	// 5b. the roulette (random, so not in tools/diff_csharp.sh): one attempt spent, the only prize applied (10 CR x level 10)
	let profile = v1.store.profile_of(acc.id);
	let rules = crate::rules::Rules { profile: &profile, g: &v1.archive };
	let q = std::collections::HashMap::new();
	let a = rules.handle("getAttempts", &q).unwrap();
	let spin = rules.handle("spinRoulette", &q).unwrap();
	let p = json::parse(&profile.load().unwrap()).unwrap();
	t.check(a["attempts"] == json::int(3) && spin["index"] == "cr_0" && p["server_attempts"] == json::int(2) && p["data"]["cr"] == json::int(100), &format!("roulette: {spin:?}"));

	// 6. players: register, login, tickets, consent
	let r = call("POST", "/v1/auth/register", "1.2.3.4", None, r#"{"email":"New@Example.test","password":"long-enough"}"#);
	t.check(r.status == 200 && j(&r)["nick"] == "new" && j(&r)["imported"] == Value::Bool(false), &format!("register: {}", text(&r)));
	t.check(call("POST", "/v1/auth/register", "1.2.3.4", None, r#"{"email":"new@example.test","password":"long-enough"}"#).status == 409, "register twice -> 409");
	t.check(call("POST", "/v1/auth/register", "1.2.3.4", None, r#"{"email":"x@example.test","password":"short"}"#).status == 400, "short password -> 400");
	let nf = call("POST", "/v1/auth/login", "1.2.3.4", None, r#"{"email":"nobody@example.test","password":"long-enough"}"#);
	t.check(nf.status == 404 && j(&nf)["code"] == json::int(2001), "login unknown email -> 404 code 2001");
	t.check(call("POST", "/v1/auth/login", "1.2.3.4", None, r#"{"email":"new@example.test","password":"wrong-password"}"#).status == 401, "wrong password -> 401");
	let li = call("POST", "/v1/auth/login", "1.2.3.4", None, r#"{"email":"new@example.test","password":"long-enough"}"#);
	let token = json::text(j(&li).get("token")).unwrap_or_default();
	t.check(li.status == 200 && token.len() == 64, "login gives a token");
	let bearer = |m: &str, target: &str, b: &str, tok: &str| {
		let mut q = req(m, target, "1.2.3.4", None, b.as_bytes());
		q.headers.insert("authorization".into(), format!("Bearer {tok}"));
		v1.handle(&q)
	};
	let own = bearer("GET", "/v1/profile", "", &token);
	t.check(own.status == 200 && j(&own)["data"]["username"] == "new", "own profile");
	t.check(bearer("GET", "/v1/profile", "", "nope").status == 401, "own profile without a session -> 401");
	let tk = bearer("POST", "/v1/tickets", &format!(r#"{{"server":"{host}:7778"}}"#), &token);
	let ticket = json::text(j(&tk).get("ticket")).unwrap_or_default();
	t.check(tk.status == 200 && j(&tk)["expiresIn"] == json::int(60), "ticket issued");
	t.check(call("POST", "/v1/tickets/redeem", "10.9.9.9", None, &format!(r#"{{"ticket":"{ticket}","port":7778}}"#)).status == 403, "ticket for another server -> 403");
	let tk = bearer("POST", "/v1/tickets", &format!(r#"{{"server":"{host}:7778"}}"#), &token);
	let ticket = json::text(j(&tk).get("ticket")).unwrap_or_default();
	let red = call("POST", "/v1/tickets/redeem", host, None, &format!(r#"{{"ticket":"{ticket}","port":7778}}"#));
	t.check(red.status == 200 && j(&red)["nick"] == "new", "ticket redeemed");
	t.check(call("POST", "/v1/tickets/redeem", host, None, &format!(r#"{{"ticket":"{ticket}","port":7778}}"#)).status == 404, "ticket is one-use");
	t.check(call("POST", "/v1/auth/import", "1.2.3.4", None, r#"{"email":"o@example.test","password":"long-enough"}"#).status == 400, "import without consent -> 400");
	t.check(bearer("POST", "/v1/auth/logout", "", &token).status == 200 && bearer("GET", "/v1/profile", "", &token).status == 401, "logout ends the session");
	let reopened = Accounts::open(dir).unwrap();
	t.check(reopened.verify("new@example.test", "long-enough").is_some(), "accounts.json reads back");
	t.check(call("GET", "/v1/nothing", host, None, "").status == 404 && call("POST", "/v1/health", host, None, "{").status == 400, "404 / bad JSON");

	// 7. unlist and TTL
	t.check(
		call("DELETE", "/v1/servers/7778", host, None, "").status == 200 && call("DELETE", "/v1/servers/7778", host, None, "").status == 404,
		"DELETE /servers/<port>",
	);
	std::thread::sleep(std::time::Duration::from_millis(2100)); // ttl 1 s, no heartbeat
	t.check(j(&call("GET", "/v1/servers", host, None, ""))["servers"].as_array().is_some_and(|a| a.is_empty()), "heartbeat TTL: expired server leaves /v1/servers");
	call("POST", "/v1/servers", host, Some("official-key"), &format!(r#"{{"proto":"cw-enet/1","port":7777,"hostInfo":{host_info}}}"#));
	t.check(j(&call("GET", "/v1/servers", host, None, ""))["servers"].as_array().is_some_and(|a| a.len() == 1), "re-register (heartbeat) lists it again");
}

#[cfg(test)]
mod tests {
	#[test]
	fn selftest() {
		assert_eq!(super::run(), 0);
	}
}
