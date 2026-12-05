//! clans.php (and ?action=resetClanRequests): LegacyBackend Clans.cs. Clans recorded from the original servers are
//! served from the recordings; clans created here, their members and requests live in data/world.json, and the
//! recorded list/detail answers are patched with them (did_request, the own clan appended). Formats = the recorded
//! answers (list_clans, clan_info, get_transactions); rules = the client code named per action.
use crate::accounts::Accounts;
use crate::archive::Archive;
use crate::json::{self, Obj, field as i, int, is_true};
use crate::profiles::Store;
use crate::rules::{self, obj_or_new};
use crate::util::{self, Utc};
use serde_json::Value;
use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::Mutex;

const CONTRACTOR: i64 = 1;
const OFFICER: i64 = 2;
const LT: i64 = 4;
const LEADER: i64 = 8;

fn ok<const N: usize>(kv: [(&str, Value); N]) -> Obj {
	rules::ok(kv)
}

fn fail(why: &str, code: i64) -> Obj {
	let mut o = Obj::new();
	o.insert("result".into(), int(1));
	o.insert("error".into(), s(why));
	o.insert("error_msg".into(), s(why));
	if code != 0 {
		o.insert("error_code".into(), int(code));
	}
	o
}

fn s(v: &str) -> Value {
	Value::String(v.into())
}

/// `node?.ToString()` as a JSON value (null when missing)
fn ts(v: Option<&Value>) -> Value {
	json::text(v).map_or(Value::Null, Value::String)
}

fn txt(v: Option<&Value>) -> String {
	json::text(v).unwrap_or_default()
}

/// S(q, k): the query value with '+' as space, unescaped
fn sq(q: &HashMap<String, String>, k: &str) -> String {
	q.get(k).map(|v| util::unescape(&v.replace('+', " "))).unwrap_or_default()
}

/// `I(new JsonObject { ["v"] = text }, "v")`: (int)Num of a string
fn num_str(t: &str) -> i64 {
	json::int_of(Some(&Value::String(t.into())))
}

fn arr<'a>(o: &'a mut Obj, k: &str) -> &'a mut Vec<Value> {
	if !o.get(k).is_some_and(Value::is_array) {
		o.insert(k.into(), Value::Array(vec![]));
	}
	o.get_mut(k).and_then(Value::as_array_mut).unwrap()
}

fn obj<'a>(o: &'a mut Obj, k: &str) -> Option<&'a mut Obj> {
	o.get_mut(k).and_then(Value::as_object_mut)
}

/// the player's id as the clan code sees it (contracts.user_id)
fn uid_of(d: &Obj) -> String {
	json::text(d.get("contracts").and_then(|c| c.get("user_id"))).unwrap_or_else(|| "0".into())
}

fn is(info: &Obj, uid: &str, role: i64) -> bool {
	let staff = json::parse(info.get("comm_staff").and_then(Value::as_str).unwrap_or("{}"));
	let staff = staff.as_ref();
	match role {
		LEADER => json::text(staff.and_then(|x| x.get("leader"))).as_deref() == Some(uid),
		LT => json::text(staff.and_then(|x| x.get("alt_leader"))).as_deref() == Some(uid),
		OFFICER => staff.and_then(|x| x.get("officers")).and_then(Value::as_array).is_some_and(|o| o.iter().any(|x| json::text(Some(x)).as_deref() == Some(uid))),
		_ => false,
	}
}

fn find_member(own: &Obj, uid: &str) -> Option<usize> {
	own.get("members")?.as_array()?.iter().position(|m| json::text(m.get("user_id")).as_deref() == Some(uid))
}

/// clan_userlist entry for the player, fields as in the recorded clan_info (values from the profile)
fn member(d: &Obj, uid: &str, role: i64) -> Value {
	let c = d.get("contracts");
	let mut m = Obj::new();
	m.insert("user_id".into(), s(uid));
	m.insert("social_id".into(), ts(d.get("social_id")));
	m.insert("curr_xp".into(), ts(d.get("currentXP")));
	m.insert("class".into(), ts(d.get("playerClass")));
	m.insert("achievements".into(), int(0));
	m.insert("user_name".into(), ts(d.get("username")));
	m.insert("first_name".into(), s(""));
	m.insert("last_name".into(), s(""));
	m.insert("earn".into(), s("0"));
	m.insert("earn_proc".into(), json::text(d.get("clan_earn_proc")).map_or(s("0"), Value::String));
	m.insert("kill_count".into(), ts(d.get("killCount")));
	m.insert("death_count".into(), ts(d.get("deathCount")));
	m.insert("repa".into(), ts(d.get("repa")));
	m.insert("prokills".into(), s("0"));
	m.insert("current_easy".into(), ts(c.and_then(|c| c.get("current_easy"))));
	m.insert("current_normal".into(), ts(c.and_then(|c| c.get("current_normal"))));
	m.insert("current_hard".into(), ts(c.and_then(|c| c.get("current_hard"))));
	m.insert("clan_role".into(), int(role));
	m.insert("place".into(), int(1));
	m.insert("contracts".into(), int(0));
	Value::Object(m)
}

fn locked_skill() -> Value {
	let mut o = Obj::new();
	o.insert("unlocked".into(), Value::Bool(false));
	o.insert("rentEnd".into(), int(0));
	Value::Object(o)
}

/// out of a clan: no clan skills
fn leave(d: &mut Obj) {
	if let Some(Value::Array(ps)) = d.get("clan_skills") {
		let n = ps.len();
		d.insert("clan_skills".into(), Value::Array((0..n).map(|_| locked_skill()).collect()));
	}
	d.insert("clanID".into(), int(0));
	d.insert("clanTag".into(), s(""));
	d.insert("clan_name".into(), s(""));
	d.insert("clan_role".into(), int(CONTRACTOR));
	d.insert("isClanLeader".into(), Value::Bool(false));
	d.insert("clan_message".into(), s(""));
}

/// profile clan fields (clanID, clanTag, clan_name, clan_role, isClanLeader, clan_message) from the store; the leader
/// fields of claninfo from the leader's profile
fn refresh(d: &mut Obj, own: &mut Obj, uid: Option<&str>) {
	let me = uid.map_or_else(|| uid_of(d), str::to_string);
	let Some(mi) = find_member(own, &me) else {
		leave(d);
		return;
	};
	let role = i(own.get("members").and_then(|m| m.get(mi)), "clan_role");
	let message = txt(own.get("message"));
	let count = own.get("members").and_then(Value::as_array).map_or(0, Vec::len);
	let skills = own.get("skills").filter(|v| v.is_array()).cloned();
	let info = obj(own, "claninfo").unwrap();
	let leader = is(info, &me, LEADER);
	d.insert("clanID".into(), int(i(Some(&Value::Object(info.clone())), "clan_id")));
	d.insert("clanTag".into(), ts(info.get("tag")));
	d.insert("clan_name".into(), ts(info.get("name")));
	d.insert("clan_role".into(), int(role));
	d.insert("isClanLeader".into(), Value::Bool(leader));
	d.insert("clan_message".into(), s(&message));
	info.insert("members_count".into(), s(&count.to_string()));
	if let Some(sk) = skills {
		d.insert("clan_skills".into(), sk);
	}
	if leader {
		info.insert("leader_nick".into(), ts(d.get("username")));
		info.insert("leader_exp".into(), json::float(json::num(d.get("currentXP"))));
		info.insert("leader_reputation".into(), json::float(json::num(d.get("repa"))));
		info.insert("leader_class".into(), int(json::int_of(d.get("playerClass"))));
		info.insert("leader_kills".into(), int(json::int_of(d.get("killCount"))));
		info.insert("leader_death".into(), int(json::int_of(d.get("deathCount"))));
		info.insert("leader_fname".into(), Value::Null);
		info.insert("leader_lname".into(), Value::Null);
	}
}

/// the clan's skill states (own["skills"], same entries as the profile's clan_skills); a new clan starts with all locked
fn clan_skills_of(own: &mut Obj, d: &Obj) {
	if own.get("skills").is_some_and(Value::is_array) {
		return;
	}
	let n = d.get("clan_skills").and_then(Value::as_array).map_or(0, Vec::len);
	own.insert("skills".into(), Value::Array((0..n).map(|_| locked_skill()).collect()));
}

/// "0.##"
fn two_places(r: f64) -> String {
	let t = format!("{:.2}", r);
	let t = t.trim_end_matches('0').trim_end_matches('.');
	if t == "-0" { "0".into() } else { t.to_string() }
}

pub struct Clans {
	world_file: PathBuf,
	/// data/world.json, loaded on first use; its lock is the lock of every clan operation
	world: Mutex<Option<Obj>>,
}

struct Ctx<'a> {
	store: &'a Store,
	accounts: &'a Accounts,
	g: &'a Archive,
	/// the account whose profile is being changed (another profile is reached through with_profile)
	cur: i64,
}

impl Ctx<'_> {
	/// WithProfile: run f on another account's profile data and store it
	fn with_profile(&self, uid: &str, f: impl FnOnce(&mut Obj)) {
		let Ok(id) = uid.parse::<i64>() else { return };
		if self.accounts.by_id(id).is_none() {
			return;
		}
		if id == self.cur {
			util::log(&format!("clans: skipped a second change to profile {id} in one request"));
			return;
		}
		self.store.profile_of(id).mutate(|p| {
			if let Some(d) = obj(p, "data") {
				f(d);
			}
			Some(((), true))
		});
	}

	fn recorded_json(&self, action: &str, clan_id: Option<&str>) -> Option<Value> {
		let e = self.g.entries.iter().rev().find(|x| {
			x.status == 200
				&& x.path.ends_with("clans.php")
				&& x.query.get("action").is_some_and(|a| a == action)
				&& clan_id.is_none_or(|c| x.query.get("clan_id").is_some_and(|v| v == c))
		})?;
		json::parse(&String::from_utf8_lossy(&e.data))
	}

	fn recorded_list(&self) -> Vec<Value> {
		self.recorded_json("list_clans", None).and_then(|j| j.get("list").and_then(Value::as_array).cloned()).unwrap_or_default()
	}
}

fn clans(w: &mut Obj) -> &mut Obj {
	obj_or_new(w, "clans")
}

/// the key of the clan whose members include uid
fn clan_of(w: &Obj, uid: &str) -> Option<String> {
	w.get("clans")?.as_object()?.iter().find(|(_, c)| find_member_v(c, uid)).map(|(k, _)| k.clone())
}

fn find_member_v(c: &Value, uid: &str) -> bool {
	c.get("members").and_then(Value::as_array).is_some_and(|m| m.iter().any(|x| json::text(x.get("user_id")).as_deref() == Some(uid)))
}

/// RequestsOf: the clan ids a player asked to join (created empty on first use)
fn requests_of<'a>(w: &'a mut Obj, uid: &str) -> &'a mut Vec<Value> {
	arr(obj_or_new(w, "requests"), uid)
}

fn has(list: &[Value], v: &str) -> bool {
	list.iter().any(|x| json::text(Some(x)).as_deref() == Some(v))
}

impl Clans {
	pub fn new(world_file: PathBuf) -> Clans {
		Clans { world_file, world: Mutex::new(None) }
	}

	pub fn handle(&self, store: &Store, accounts: &Accounts, g: &Archive, uid: i64, action: &str, q: &HashMap<String, String>) -> Option<Obj> {
		let mut guard = self.world.lock().unwrap();
		if guard.is_none() {
			let w = std::fs::read_to_string(&self.world_file).ok().and_then(|t| json::parse_obj(&t)).unwrap_or_else(|| {
				let mut w = Obj::new();
				w.insert("clans".into(), Value::Object(Obj::new()));
				w.insert("requests".into(), Value::Object(Obj::new()));
				w
			});
			*guard = Some(w);
		}
		let w = guard.as_mut().unwrap();
		let ctx = Ctx { store, accounts, g, cur: uid };
		let r = store.profile_of(uid).mutate(|p| apply(&ctx, w, action, q, p).map(|res| (res, true)));
		if r.is_some()
			&& let Err(e) = util::write_file(&self.world_file, &json::compact(&*w)) {
				util::log(&format!("ERROR writing {}: {e}", self.world_file.display()));
			}
		r
	}
}

impl Clans {
	/// account deletion: out of its clan (a leader with members must hand the clan over first) and its join requests
	/// withdrawn
	pub fn forget(&self, store: &Store, accounts: &Accounts, g: &Archive, uid: i64) -> Result<(), String> {
		let none = HashMap::new();
		if let Some(r) = self.handle(store, accounts, g, uid, "exit_from_clan", &none)
			&& r.get("error").and_then(Value::as_str) == Some("leader must hand over the clan first") {
				return Err("this account leads a clan with members: hand the clan over (or kick them) first".into());
			}
		self.handle(store, accounts, g, uid, "resetClanRequests", &none);
		let mut guard = self.world.lock().unwrap();
		if let Some(Value::Object(rq)) = guard.as_mut().and_then(|w| w.get_mut("requests"))
			&& rq.shift_remove(&uid.to_string()).is_some()
			&& let Err(e) = util::write_file(&self.world_file, &json::compact(guard.as_ref().unwrap())) {
				util::log(&format!("ERROR writing {}: {e}", self.world_file.display()));
			}
		Ok(())
	}
}

/// text a player writes that every clan member and list shows (HARDENING.md): a length cap per field, in characters
/// after URL decoding; None = fine
fn too_long(action: &str, q: &HashMap<String, String>) -> Option<&'static str> {
	if util::compat() {
		return None;
	}
	let len = |k: &str| util::chars(&util::unescape(&sq(q, k).replace('+', " ")));
	let limits: &[(&str, usize)] = match action {
		"create_clan" => &[("clan_tag", 8), ("clan_name", 32), ("clan_color", 16), ("clan_url", 256)],
		"set_color" => &[("color", 16)],
		"set_link" => &[("link", 256)],
		"post_message" => &[("text", 512)],
		_ => &[],
	};
	limits.iter().any(|(k, max)| len(k) > *max).then_some("text too long")
}

/// clan transactions kept (newest first); the oldest drop off
const MAX_TRANSACTIONS: usize = 500;

fn check(ctx: &Ctx, w: &Obj, needle: &str, ty: i64) -> bool {
	let field = match ty {
		1 => "tag",
		2 => "name",
		_ => "tag_color",
	};
	let mut all: Vec<Option<String>> = ctx.recorded_list().iter().map(|c| json::text(c.get(field))).collect();
	if let Some(Value::Object(lc)) = w.get("clans") {
		for c in lc.values() {
			all.push(json::text(c.get("claninfo").and_then(|x| x.get(field))));
		}
	}
	all.iter().flatten().any(|x| x.to_lowercase() == needle.to_lowercase())
}

fn apply(ctx: &Ctx, w: &mut Obj, action: &str, q: &HashMap<String, String>, p: &mut Obj) -> Option<Obj> {
	let d = obj(p, "data")?;
	let me = uid_of(d);
	let clan_id = sq(q, "clan_id");
	let own_key = clan_of(w, &me);
	let own_id = own_key.as_ref().and_then(|k| json::text(w["clans"][k].get("claninfo").and_then(|c| c.get("clan_id"))));
	let mine = own_key.is_some() && (clan_id.is_empty() || Some(&clan_id) == own_id.as_ref());
	let requests = requests_of(w, &me).clone();
	let target_exists = w.get("clans").and_then(|c| c.get(&clan_id)).is_some_and(Value::is_object);
	let ok_key = own_key.clone().unwrap_or_default();
	fn own_clan<'a>(w: &'a mut Obj, key: &str) -> &'a mut Obj {
		obj(clans(w), key).unwrap()
	}
	let info_of = |w: &Obj| -> Obj { w["clans"][ok_key.as_str()]["claninfo"].as_object().cloned().unwrap_or_default() };
	if let Some(why) = too_long(action, q) {
		return Some(fail(why, 0));
	}
	Some(match action {
		// ---- reads, patched with the store
		"list_clans" => {
			let mut j = ctx.recorded_json("list_clans", None).and_then(|v| v.as_object().cloned()).unwrap_or_else(|| ok([("list", Value::Array(vec![]))]));
			let mut list = j.get("list").and_then(Value::as_array).cloned().unwrap_or_default();
			for c in list.iter_mut() {
				if let Some(co) = c.as_object_mut() {
					let did = has(&requests, &txt(co.get("clan_id")));
					co.insert("did_request".into(), Value::Bool(did));
				}
			}
			let locals: Vec<Value> = clans(w).values().filter_map(|c| c.get("claninfo").cloned()).collect();
			for ci in locals {
				let cid = json::text(ci.get("clan_id"));
				if list.iter().any(|c| json::text(c.get("clan_id")) == cid) {
					continue;
				}
				let mut row = Obj::new();
				for k in [
					"clan_id", "tag", "tag_color", "name", "platform", "clan_exp", "race_exp", "leader_nick", "leader_exp", "leader_fname", "leader_lname",
					"leader_class", "members_count", "did_request",
				] {
					row.insert(k.into(), ci.get(k).cloned().unwrap_or(Value::Null));
				}
				row.insert("did_request".into(), Value::Bool(has(&requests, &txt(ci.get("clan_id")))));
				row.insert("order".into(), int(list.len() as i64 + 1));
				row.insert("banned".into(), Value::Bool(false));
				list.push(Value::Object(row));
			}
			j.insert("list".into(), Value::Array(list));
			j
		}
		"clan_info" => {
			if target_exists {
				let t = w["clans"][&clan_id].clone();
				let mut ci2 = t.get("claninfo").and_then(Value::as_object).cloned().unwrap_or_default();
				ci2.insert("did_request".into(), Value::Bool(has(&requests, &clan_id)));
				let reqs = if mine { t.get("requests").cloned().unwrap_or(Value::Null) } else { Value::Array(vec![]) };
				return Some(ok([("claninfo", Value::Object(ci2)), ("clan_userlist", t.get("members").cloned().unwrap_or(Value::Null)), ("clan_requests", reqs)]));
			}
			if mine {
				let o = own_clan(w, &ok_key).clone();
				return Some(ok([
					("claninfo", o.get("claninfo").cloned().unwrap_or(Value::Null)),
					("clan_userlist", o.get("members").cloned().unwrap_or(Value::Null)),
					("clan_requests", o.get("requests").cloned().unwrap_or(Value::Null)),
				]));
			}
			match ctx.recorded_json("clan_info", Some(&clan_id)).and_then(|v| v.as_object().cloned()) {
				Some(mut j) => {
					if let Some(ci) = obj(&mut j, "claninfo") {
						ci.insert("did_request".into(), Value::Bool(has(&requests, &clan_id)));
					}
					j
				}
				None => fail("no such clan", 0),
			}
		}
		"get_transactions" => {
			if !mine {
				return None; // other clans: the recording
			}
			let t = own_clan(w, &ok_key).get("transactions").cloned().unwrap_or(Value::Array(vec![]));
			let empty = t.as_array().is_none_or(Vec::is_empty);
			ok([("data", if empty { Value::Bool(false) } else { t })]) // empty = false (recorded)
		}
		// CheckClanTag / CheckClanName / CheckClanTagColor: result 0 = free, 1 = taken (recorded "already exists")
		"check" => {
			if check(ctx, w, &sq(q, "needle"), num_str(&sq(q, "haystack_type"))) { fail("already exists", 0) } else { ok([]) }
		}

		// ---- own clan
		// CreateClan + PopupGUI.CreateClan: clan_type 1/2/3 = clanBasePrice/clanExtendedPrice/clanPremiumPrice GP, 0 =
		// clanCRPrice CR (only offered when the server sends clanCRPrice > 0); the client then reloads the profile
		"create_clan" => {
			if own_key.is_some() || json::int_of(d.get("clanID")) != 0 {
				return Some(fail("already in a clan", 0));
			}
			let ty = num_str(&sq(q, "clan_type"));
			let g = ctx.g;
			let price = match ty {
				1 => g.g("clanBasePrice", 0),
				2 => g.g("clanExtendedPrice", 0),
				3 => g.g("clanPremiumPrice", 0),
				0 => g.g("clanCRPrice", 0),
				_ => -1,
			} as i64;
			let cur = if ty == 0 { "cr" } else { "gp" };
			if price <= 0 {
				return Some(fail("bad clan type", 0));
			}
			if json::int_of(d.get(cur)) < price {
				return Some(fail(if ty == 0 { "not enough CR" } else { "not enough GP" }, 0));
			}
			let (tag, name) = (sq(q, "clan_tag"), sq(q, "clan_name"));
			if check(ctx, w, &util::unescape(&tag.replace('+', " ")), 1) || check(ctx, w, &util::unescape(&name.replace('+', " ")), 2) {
				return Some(fail("already exists", 0));
			}
			let v = json::int_of(d.get(cur)) - price;
			d.insert(cur.into(), int(v));
			// id: unused by any recorded clan (the original ids are not known for new clans)
			let id = ctx
				.recorded_list()
				.iter()
				.map(|c| i(Some(c), "clan_id"))
				.chain(clans(w).keys().map(|k| k.parse::<i32>().map_or(0, |v| v as i64)))
				.max()
				.unwrap_or(0) + 1;
			let mut staff = Obj::new();
			staff.insert("leader".into(), s(&me));
			staff.insert("officers".into(), Value::Array(vec![]));
			staff.insert("alt_leader".into(), Value::Null);
			let mut ci = Obj::new();
			for (k, v) in [
				("clan_id", s(&id.to_string())),
				("tag", s(&tag)),
				("tag_color", s(&sq(q, "clan_color"))),
				("name", s(&name)),
				("platform", ts(d.get("platform"))),
				("clan_exp", s("0")),
				("race_exp", s("0")),
				("leader", s(&me)),
				("members_count", s("1")),
				("race_wins", s("0")),
				("clan_url", s(&sq(q, "clan_url"))),
				("clan_cr", s("0")),
				("clan_gp", s("0")),
				("clan_bg", s("0")),
				("did_request", Value::Bool(false)),
				("clan_type", int(ty)),
				("comm_staff", s(&json::compact(&staff))),
			] {
				ci.insert(k.into(), v);
			}
			let mut o = Obj::new();
			o.insert("claninfo".into(), Value::Object(ci));
			o.insert("members".into(), Value::Array(vec![]));
			o.insert("requests".into(), Value::Array(vec![]));
			o.insert("transactions".into(), Value::Array(vec![]));
			clan_skills_of(&mut o, d);
			arr(&mut o, "members").push(member(d, &me, LEADER));
			refresh(d, &mut o, None);
			clans(w).insert(id.to_string(), Value::Object(o));
			ok([("new_cr", int(json::int_of(d.get("cr")))), ("new_gp", int(json::int_of(d.get("gp"))))])
		}
		// FillUpClanBalance: credits/gp from the player to the clan; get_transactions shows "CLAN DONATION (...)"
		"transfer" => {
			if own_key.is_none() {
				return Some(fail("not in a clan", 0));
			}
			let (crv, gpv) = (num_str(&sq(q, "credits")), num_str(&sq(q, "gp")));
			if crv < 0 || gpv < 0 || json::int_of(d.get("cr")) < crv || json::int_of(d.get("gp")) < gpv {
				return Some(fail("not enough currency", 0));
			}
			let (ncr, ngp) = (json::int_of(d.get("cr")) - crv, json::int_of(d.get("gp")) - gpv);
			d.insert("cr".into(), int(ncr));
			d.insert("gp".into(), int(ngp));
			let user_name = ts(d.get("username"));
			let o = own_clan(w, &ok_key);
			let info = obj(o, "claninfo").unwrap();
			let ccr = json::int_of(info.get("clan_cr")) + crv;
			let cgp = json::int_of(info.get("clan_gp")) + gpv;
			info.insert("clan_cr".into(), s(&ccr.to_string()));
			info.insert("clan_gp".into(), s(&cgp.to_string()));
			let now = Utc::now().date_time();
			for (amount, cur, comment) in [(crv, "1", "CLAN DONATION (CREDITS)"), (gpv, "2", "CLAN DONATION (GP)")] {
				if amount > 0 {
					let mut t = Obj::new();
					for (k, v) in [
						("user_id", s(&me)),
						("currency", s(cur)),
						("amount", s(&amount.to_string())),
						("date", s(&now)),
						("user_name", user_name.clone()),
						("first_name", s("")),
						("last_name", s("")),
						("comment", s(comment)),
					] {
						t.insert(k.into(), v);
					}
					arr(o, "transactions").insert(0, Value::Object(t));
				}
			}
			if !util::compat() {
				arr(o, "transactions").truncate(MAX_TRANSACTIONS);
			}
			ok([("new_cr", int(ncr)), ("new_gp", int(ngp))])
		}
		// UpgradeClan + PopupGUI.ExtendClan: clanExtendPrice from the clan's GP, "free slots ... for 5 contractors"
		"upgrade_clan" => {
			if !mine || !is(&info_of(w), &me, LEADER) {
				return Some(fail("not the leader", 0));
			}
			let price = ctx.g.g("clanExtendPrice", 500) as i64;
			let info = obj(own_clan(w, &ok_key), "claninfo").unwrap();
			if json::int_of(info.get("clan_gp")) < price {
				return Some(fail("not enough clan GP", 0));
			}
			let v = json::int_of(info.get("clan_gp")) - price;
			info.insert("clan_gp".into(), s(&v.to_string()));
			let mu = json::int_of(info.get("max_users")) + 5; // base slots per clan type: not in any data
			info.insert("max_users".into(), s(&mu.to_string()));
			ok([])
		}
		// EditClanTagColor / EditClanLink + PopupGUI.EditClanInfo: clanChangeTagColorCost / clanChangeUrlCost from clan GP
		"set_color" | "set_link" => {
			if !mine || !is(&info_of(w), &me, LEADER) {
				return Some(fail("not the leader", 0));
			}
			let price = if action == "set_color" { ctx.g.g("clanChangeTagColorCost", 0) } else { ctx.g.g("clanChangeUrlCost", 0) } as i64;
			let info = obj(own_clan(w, &ok_key), "claninfo").unwrap();
			if json::int_of(info.get("clan_gp")) < price {
				return Some(fail("not enough clan GP", 0));
			}
			let v = json::int_of(info.get("clan_gp")) - price;
			info.insert("clan_gp".into(), s(&v.to_string()));
			if action == "set_color" {
				info.insert("tag_color".into(), s(&sq(q, "color")));
			} else {
				info.insert("clan_url".into(), s(&sq(q, "link")));
			}
			ok([])
		}
		// EditClanMessage: the clan's running line (profile clan_message)
		"post_message" => {
			if !mine {
				return Some(fail("not in this clan", 0));
			}
			let o = own_clan(w, &ok_key);
			o.insert("message".into(), s(&sq(q, "text")));
			refresh(d, o, None);
			ok([])
		}
		// SaveRatio: the player's contribution share (UserInfo.ClanEarnProc = clan_earn_proc)
		"save_ratio" => {
			if own_key.is_none() {
				return Some(fail("not in a clan", 0));
			}
			let r = json::num(Some(&Value::String(sq(q, "ratio"))));
			d.insert("clan_earn_proc".into(), json::float(r));
			let o = own_clan(w, &ok_key);
			if let Some(mi) = find_member(o, &me)
				&& let Some(m) = arr(o, "members")[mi].as_object_mut() {
					m.insert("earn_proc".into(), s(&two_places(r)));
				}
			ok([])
		}
		// UnlockClanSkill + ClanSkills: leader or lt; buy = PriceCR/PriceGP from the clan balance; rent = RentPrice[opt]
		// from clan GP (premium skill) or CR, for RentTime[opt] days
		"buySkill" | "rentSkill" => {
			if own_key.is_none() || !(is(&info_of(w), &me, LEADER) || is(&info_of(w), &me, LT)) {
				return Some(fail("not allowed", 0));
			}
			let id = num_str(&sq(q, "skill_id"));
			let table = rules::clan_skills(ctx.g);
			let o = own_clan(w, &ok_key);
			clan_skills_of(o, d);
			let n_skills = o.get("skills").and_then(Value::as_array).map_or(0, Vec::len);
			let Some(table) = table.filter(|t| id >= 0 && (id as usize) < t.len() && (id as usize) < n_skills) else {
				return Some(fail("bad skill", 0));
			};
			let t = &table[id as usize];
			let info = o.get("claninfo").cloned();
			let (mut clan_cr, mut clan_gp) = (i(info.as_ref(), "clan_cr"), i(info.as_ref(), "clan_gp"));
			let sk = arr(o, "skills")[id as usize].as_object_mut();
			let Some(sk) = sk else { return Some(fail("bad skill", 0)) };
			if action == "buySkill" {
				let (pcr, pgp) = (i(Some(t), "CR"), i(Some(t), "GP"));
				if clan_cr < pcr || clan_gp < pgp {
					return Some(fail("not enough clan currency", 0));
				}
				clan_cr -= pcr;
				clan_gp -= pgp;
				sk.insert("unlocked".into(), Value::Bool(true));
				sk.insert("rentEnd".into(), int(0));
			} else {
				let opt = num_str(&sq(q, "rent_option"));
				let (Some(Value::Array(rp)), Some(Value::Array(rt))) = (t.get("rentPrice"), t.get("rentTime")) else {
					return Some(fail("bad rent option", 0));
				};
				if opt < 0 || opt as usize >= rp.len() {
					return Some(fail("bad rent option", 0));
				}
				let price = json::int_of(rp.get(opt as usize));
				let prem = is_true(Some(t), "isPremium");
				if (if prem { clan_gp } else { clan_cr }) < price {
					return Some(fail("not enough clan currency", 0));
				}
				if prem {
					clan_gp -= price;
				} else {
					clan_cr -= price;
				}
				let (now, end) = (Utc::now().unix_secs(), json::int_of(sk.get("rentEnd")));
				sk.insert("rentEnd".into(), int((if end > now { end } else { now }) + json::num(rt.get(opt as usize)) as i64 * 86400));
				sk.insert("unlocked".into(), Value::Bool(true));
			}
			let rent_end = json::int_of(sk.get("rentEnd"));
			let info = obj(o, "claninfo").unwrap();
			info.insert("clan_cr".into(), s(&clan_cr.to_string()));
			info.insert("clan_gp".into(), s(&clan_gp.to_string()));
			// the skills belong to the clan: every member's profile gets them (UserInfo.ClanSkillsInfos)
			let others: Vec<String> = o.get("members").and_then(Value::as_array).map_or(vec![], |m| {
				m.iter().filter_map(|x| json::text(x.get("user_id"))).filter(|x| *x != me).collect()
			});
			for mu in others {
				ctx.with_profile(&mu, |od| refresh(od, o, Some(&mu)));
			}
			refresh(d, o, None);
			ok([("rentEnd", int(rent_end))])
		}
		// ExitFromClan: client clanID = 0. A clan left with no members is removed (what the original server did with a
		// leader leaving a populated clan is unknown: refused here)
		"exit_from_clan" => {
			if !mine {
				return Some(fail("not in this clan", 0));
			}
			let info = info_of(w);
			let o = own_clan(w, &ok_key);
			let count = o.get("members").and_then(Value::as_array).map_or(0, Vec::len);
			if is(&info, &me, LEADER) && count > 1 {
				return Some(fail("leader must hand over the clan first", 0));
			}
			if let Some(mi) = find_member(o, &me) {
				arr(o, "members").remove(mi);
			}
			if o.get("members").and_then(Value::as_array).is_some_and(Vec::is_empty) {
				json::remove(clans(w), &txt(info.get("clan_id")));
			}
			leave(d);
			ok([])
		}
		// SetClanRole (CurrentInfoBar): leader only; roles 2 officer / 4 lt / 8 leader (change_leader = hand over)
		"assign_officer" | "dismiss_officer" | "assign_alt_leader" | "dismiss_alt_leader" | "change_leader" | "kick_from_clan" => {
			if !mine || !is(&info_of(w), &me, LEADER) {
				return Some(fail("not the leader", 0));
			}
			let uid = sq(q, "user_id");
			let o = own_clan(w, &ok_key);
			let Some(mi) = find_member(o, &uid).filter(|_| uid != me) else { return Some(fail("no such member", 0)) };
			let mut staff = json::parse_obj(o["claninfo"].get("comm_staff").and_then(Value::as_str).unwrap_or("{}")).unwrap_or_default();
			let set_role = |o: &mut Obj, k: usize, r: i64| {
				if let Some(m) = arr(o, "members")[k].as_object_mut() {
					m.insert("clan_role".into(), int(r));
				}
			};
			match action {
				"assign_officer" => {
					let off = arr(&mut staff, "officers");
					if !has(off, &uid) {
						off.push(s(&uid));
					}
					set_role(o, mi, OFFICER);
				}
				"dismiss_officer" => {
					let off = arr(&mut staff, "officers");
					if let Some(k) = off.iter().position(|x| json::text(Some(x)).as_deref() == Some(uid.as_str())) {
						off.remove(k);
					}
					set_role(o, mi, CONTRACTOR);
				}
				"assign_alt_leader" => {
					staff.insert("alt_leader".into(), s(&uid));
					set_role(o, mi, LT);
				}
				"dismiss_alt_leader" => {
					staff.insert("alt_leader".into(), Value::Null);
					set_role(o, mi, CONTRACTOR);
				}
				"change_leader" => {
					staff.insert("leader".into(), s(&uid));
					obj(o, "claninfo").unwrap().insert("leader".into(), s(&uid));
					set_role(o, mi, LEADER);
					if let Some(k) = find_member(o, &me) {
						set_role(o, k, CONTRACTOR);
					}
				}
				_ => {
					arr(o, "members").remove(mi);
				}
			}
			obj(o, "claninfo").unwrap().insert("comm_staff".into(), s(&json::compact(&staff)));
			refresh(d, o, None);
			ctx.with_profile(&uid, |od| refresh(od, o, Some(&uid)));
			ok([])
		}
		// requests to the own clan
		"accept_request" | "delete_request" | "delete_all_requests" => {
			if !mine || !(is(&info_of(w), &me, LEADER) || is(&info_of(w), &me, LT)) {
				return Some(fail("not allowed", 0));
			}
			let cid = txt(info_of(w).get("clan_id"));
			if action == "delete_all_requests" {
				let reqs = std::mem::take(arr(own_clan(w, &ok_key), "requests"));
				for rq in reqs {
					let ru = txt(rq.get("user_id"));
					let rl = requests_of(w, &ru);
					if let Some(k) = rl.iter().position(|x| json::text(Some(x)).as_deref() == Some(cid.as_str())) {
						rl.remove(k);
					}
					let n = rl.len() as i64;
					ctx.with_profile(&ru, |od| {
						od.insert("clan_requests".into(), int(n));
					});
				}
				return Some(ok([]));
			}
			let want = sq(q, "user_id");
			let reqs = arr(own_clan(w, &ok_key), "requests");
			let Some(k) = reqs.iter().position(|x| json::text(x.get("user_id")).as_deref() == Some(want.as_str())) else {
				return Some(fail("no such request", 0));
			};
			let r = reqs.remove(k);
			let ruid = txt(r.get("user_id"));
			if action == "accept_request" {
				if clan_of(w, &ruid).is_some() {
					return Some(fail("already in a clan", 0));
				}
				let mut m = r.as_object().cloned().unwrap_or_default();
				m.insert("clan_role".into(), int(CONTRACTOR));
				let o = own_clan(w, &ok_key);
				arr(o, "members").push(Value::Object(m));
				refresh(d, o, None);
				requests_of(w, &ruid).clear();
				let o = own_clan(w, &ok_key);
				ctx.with_profile(&ruid, |od| {
					refresh(od, o, Some(&ruid));
					od.insert("clan_requests".into(), int(0));
				});
			} else {
				let rl = requests_of(w, &ruid);
				if let Some(k) = rl.iter().position(|x| json::text(Some(x)).is_some_and(|x| x == clan_id || x == cid)) {
					rl.remove(k);
				}
				let n = rl.len() as i64;
				ctx.with_profile(&ruid, |od| {
					od.insert("clan_requests".into(), int(n));
				});
			}
			ok([])
		}
		// SendRequest / RevokeRequest / WithdrawAllClanRequests: the player's requests (profile clan_requests = count);
		// error_code 102 = no vacancy (members_count >= max_users of the recorded clan)
		"send_request" => {
			if json::int_of(d.get("clanID")) != 0 {
				return Some(fail("already in a clan", 0));
			}
			if has(&requests, &clan_id) {
				return Some(fail("already requested", 0));
			}
			let ci = if target_exists {
				w["clans"][&clan_id].get("claninfo").cloned().filter(|v| !v.is_null())
			} else {
				None
			}
			.or_else(|| ctx.recorded_json("clan_info", Some(&clan_id)).and_then(|j| j.get("claninfo").cloned()).filter(|v| !v.is_null()))
			.or_else(|| ctx.recorded_list().into_iter().find(|c| json::text(c.get("clan_id")).as_deref() == Some(clan_id.as_str())));
			let Some(ci) = ci else { return Some(fail("no such clan", 0)) };
			if ci.get("max_users").is_some_and(|v| !v.is_null()) && i(Some(&ci), "members_count") >= i(Some(&ci), "max_users") {
				return Some(fail("no vacancy", 102));
			}
			let rl = requests_of(w, &me);
			rl.push(s(&clan_id));
			let n = rl.len() as i64;
			d.insert("clan_requests".into(), int(n));
			if target_exists {
				let m = member(d, &me, CONTRACTOR);
				arr(obj(clans(w), &clan_id).unwrap(), "requests").push(m);
			}
			ok([])
		}
		"revoke_request" => {
			let rl = requests_of(w, &me);
			let Some(k) = rl.iter().position(|x| json::text(Some(x)).as_deref() == Some(clan_id.as_str())) else {
				return Some(fail("no such request", 0));
			};
			rl.remove(k);
			let n = rl.len() as i64;
			d.insert("clan_requests".into(), int(n));
			if let Some(Value::Array(tr)) = w.get_mut("clans").and_then(|c| c.get_mut(&clan_id)).and_then(|c| c.get_mut("requests"))
				&& let Some(k) = tr.iter().position(|x| json::text(x.get("user_id")).as_deref() == Some(me.as_str())) {
					tr.remove(k);
				}
			ok([])
		}
		"resetClanRequests" => {
			for cid in requests.iter().filter_map(|x| json::text(Some(x))) {
				if let Some(Value::Array(tr)) = w.get_mut("clans").and_then(|c| c.get_mut(&cid)).and_then(|c| c.get_mut("requests"))
					&& let Some(k) = tr.iter().position(|x| json::text(x.get("user_id")).as_deref() == Some(me.as_str())) {
						tr.remove(k);
					}
			}
			requests_of(w, &me).clear();
			d.insert("clan_requests".into(), int(0));
			ok([])
		}
		_ => return None,
	})
}
