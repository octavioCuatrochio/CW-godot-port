//! Write actions answered locally (LegacyBackend Rules.cs, see LegacyBackend/RULES.md). Each rule is the inverse of the
//! client code that sends the request and reads the reply: the reply has exactly the fields that handler reads, the
//! prices are the ones the client shows/checks (recorded tables), and the profile gets the same change the client applies
//! to its own copy. Failure replies use result 1 (every handler only tests result != 0). Arithmetic follows the C#
//! (`int` fields, `float` where the C# uses float) so the stored profile is the same.
use crate::archive::Archive;
use crate::json::{self, Obj, field as i, int, is_true};
use crate::profiles::{Profile, decode};
use crate::util::{self, Utc};
use serde_json::Value;
use std::collections::HashMap;

pub fn ok<const N: usize>(kv: [(&str, Value); N]) -> Obj {
	let mut o = Obj::new();
	o.insert("result".into(), int(0));
	for (k, v) in kv {
		o.insert(k.into(), v);
	}
	o
}

pub fn fail(why: &str) -> Obj {
	let mut o = Obj::new();
	o.insert("result".into(), int(1));
	o.insert("error".into(), Value::String(why.into()));
	o.insert("message".into(), Value::String(why.into()));
	o
}

/// Rules.Succeeded: no "result" value, or result 0
pub fn succeeded(r: &Obj) -> bool {
	match r.get("result") {
		Some(v @ (Value::Number(_) | Value::String(_) | Value::Bool(_))) => json::num(Some(v)) == 0.0,
		_ => true,
	}
}

/// Q(q, k, def): the query value as an int
pub fn q_int(q: &HashMap<String, String>, k: &str, def: i64) -> i64 {
	q.get(k).and_then(|v| util::unescape(v).trim().parse::<i32>().ok()).map_or(def, |v| v as i64)
}

fn now() -> i64 {
	Utc::now().unix_secs()
}

fn obj_mut<'a>(o: &'a mut Obj, k: &str) -> Option<&'a mut Obj> {
	o.get_mut(k).and_then(Value::as_object_mut)
}

/// `o[k] as JsonObject ?? (JsonObject)(o[k] = new JsonObject())`
pub fn obj_or_new<'a>(o: &'a mut Obj, k: &str) -> &'a mut Obj {
	if !o.get(k).is_some_and(Value::is_object) {
		o.insert(k.into(), Value::Object(Obj::new()));
	}
	o.get_mut(k).and_then(Value::as_object_mut).unwrap()
}

fn data(p: &mut Obj) -> &mut Obj {
	obj_mut(p, "data").expect("checked")
}

fn add(o: &mut Obj, k: &str, delta: i64) {
	let cur = json::int_of(o.get(k));
	o.insert(k.into(), int(cur + delta));
}

/// the account's mastering state, kept in the profile (`server_mastering`, seeded from the recorded answer)
pub fn mastering<'a>(p: &'a mut Obj, g: &Archive) -> Option<&'a mut Obj> {
	if !p.get("server_mastering").is_some_and(Value::is_object) {
		let rec = g.recorded("customization/player/load")?;
		p.insert("server_mastering".into(), Value::Object(rec));
	}
	obj_mut(p, "server_mastering")
}

fn suits<'a>(p: &'a mut Obj, g: &Archive) -> Option<&'a mut Obj> {
	if !p.get("server_suits").is_some_and(Value::is_object) {
		let rec = g.recorded("customization/player/load_suits")?;
		p.insert("server_suits".into(), Value::Object(rec));
	}
	obj_mut(p, "server_suits")
}

pub struct Rules<'a> {
	pub profile: &'a Profile,
	pub g: &'a Archive,
}

/// GameData tables
fn table(g: &Archive, setting: &str, key: &str) -> Option<Vec<Value>> {
	match (*g.setting(setting)).as_ref()?.get(key)? {
		Value::Array(a) => Some(a.clone()),
		_ => None,
	}
}

fn weapons(g: &Archive) -> Option<Vec<Value>> {
	table(g, "getWeaponsEn", "weapons")
}
pub fn skills(g: &Archive) -> Option<Vec<Value>> {
	table(g, "getSkillsEn", "skills")
}
pub fn clan_skills(g: &Archive) -> Option<Vec<Value>> {
	table(g, "getClanSkillsEn", "clan_skills")
}
fn roulette(g: &Archive) -> Option<Value> {
	(*g.setting("getRoulette")).clone().filter(Value::is_object)
}
fn globals(g: &Archive) -> Option<Value> {
	(*g.setting("getGlobals")).clone().filter(Value::is_object)
}

/// Weapon(d, i): the position of the profile's weapon with id i (if any) and the weapon table entry i
fn weapon(d: &Obj, idx: i64, g: &Archive) -> Option<(usize, Value)> {
	let ws = d.get("weapons")?.as_array()?;
	let t = weapons(g)?;
	if idx < 0 || idx as usize >= t.len() {
		return None;
	}
	let pos = ws.iter().position(|x| i(Some(x), "id") == idx)?;
	ws[pos].is_object().then(|| (pos, t[idx as usize].clone()))
}

/// Skill(d, i): the profile's skill i (when an object) and the table entry
fn skill(d: &Obj, idx: i64, g: &Archive) -> Option<(usize, Value)> {
	let ss = d.get("skills")?.as_array()?;
	let t = skills(g)?;
	if idx < 0 || idx as usize >= ss.len() || idx as usize >= t.len() {
		return None;
	}
	ss[idx as usize].is_object().then(|| (idx as usize, t[idx as usize].clone()))
}

fn arr_obj<'a>(d: &'a mut Obj, key: &str, pos: usize) -> &'a mut Obj {
	d.get_mut(key).and_then(Value::as_array_mut).and_then(|a| a.get_mut(pos)).and_then(Value::as_object_mut).expect("checked")
}

fn skill_index(g: &Archive, ty: &str) -> i64 {
	skills(g).and_then(|t| t.iter().position(|s| s.get("type").and_then(Value::as_str) == Some(ty))).map_or(-1, |p| p as i64)
}

fn skill_on(d: &Obj, ty: &str, g: &Archive) -> bool {
	let Some((pos, _)) = skill(d, skill_index(g, ty), g) else { return false };
	let s = &d["skills"][pos];
	if !is_true(Some(s), "unlocked") {
		return false;
	}
	let end = i(Some(s), "rentEnd");
	end == 0 || end > now()
}

/// PackageItem.Unlock: a permanently unlocked item stays; an active rent is extended by days; otherwise the rent runs
/// from now
fn rent(s: &mut Obj, days: i64) {
	let (end, now) = (json::int_of(s.get("rentEnd")), now());
	let unlocked = s.get("unlocked") == Some(&Value::Bool(true));
	if end - now < 0 && unlocked {
		return;
	}
	s.insert("rentEnd".into(), int((if end - now > 0 { end } else { now }) + days * 24 * 60 * 60));
	s.insert("unlocked".into(), Value::Bool(true));
}

/// roulette attempts left today: back to RouletteInfo dailyCount each UTC day
fn attempts(p: &mut Obj, g: &Archive) -> i64 {
	let today = Utc::now().date();
	if p.get("server_attempts_day").and_then(Value::as_str) != Some(today.as_str()) {
		p.insert("server_attempts_day".into(), Value::String(today));
		let daily = i(roulette(g).as_ref(), "dailyCount");
		let cur = json::int_of(p.get("server_attempts"));
		p.insert("server_attempts".into(), int(cur.max(daily)));
	}
	json::int_of(p.get("server_attempts"))
}

fn weapon_mods(g: &Archive, w: i64) -> Option<Value> {
	if w < 0 {
		return None;
	}
	(*g.recorded_shared("customization/client/weapon/")).as_ref()?.get("data")?.get(w.to_string()).filter(|v| !v.is_null()).cloned()
}

fn wtask_meta() -> Value {
	let mut o = Obj::new();
	for k in ["1", "2", "3", "4"] {
		o.insert(k.into(), Value::Bool(true));
	}
	Value::Object(o)
}

/// mod_states[w]; a weapon without one starts like the recorded states: no exp, its basic level (-1) mods open
fn weapon_state<'a>(ms: &'a mut Obj, w: i64, g: &Archive) -> &'a mut Obj {
	let key = w.to_string();
	let states = obj_or_new(ms, "mod_states");
	if states.get(&key).is_some_and(Value::is_object) {
		let st = obj_mut(states, &key).unwrap();
		if st.get("meta").is_none_or(Value::is_null) {
			st.insert("meta".into(), Value::Object(Obj::new()));
		}
		return obj_mut(states, &key).unwrap();
	}
	let mut basic = Obj::new();
	if let Some(Value::Object(bm)) = weapon_mods(g, w).as_ref().and_then(|m| m.get("meta")).and_then(|m| m.get("-1")).and_then(|m| m.get("mods")) {
		for k in bm.keys() {
			basic.insert(k.clone(), Value::Bool(true));
		}
	}
	let mut meta = Obj::new();
	meta.insert("-1".into(), Value::Object(basic));
	let mut n = Obj::new();
	n.insert("exp".into(), int(0));
	n.insert("camo".into(), Value::Object(Obj::new()));
	n.insert("meta".into(), Value::Object(meta));
	n.insert("total_exp".into(), int(0));
	states.insert(key.clone(), Value::Object(n));
	obj_mut(states, &key).unwrap()
}

fn one(key: i64, v: &Obj) -> Obj {
	let mut o = Obj::new();
	o.insert(key.to_string(), Value::Object(v.clone()));
	o
}

/// the recorded client mod table (customization/client/mod "data" values)
fn mod_table(g: &Archive) -> Vec<Value> {
	match (*g.recorded_shared("customization/client/mod")).as_ref().and_then(|m| m.get("data")) {
		Some(Value::Object(o)) => o.values().cloned().collect(),
		_ => vec![],
	}
}

/// Random.Shared
fn rand_u64() -> u64 {
	u64::from_le_bytes(util::random_bytes(8).try_into().unwrap())
}
fn rand_below(n: usize) -> usize {
	(rand_u64() % n as u64) as usize
}
fn rand_unit() -> f64 {
	(rand_u64() >> 11) as f64 / (1u64 << 53) as f64
}

impl Rules<'_> {
	pub fn handle(&self, action: &str, q: &HashMap<String, String>) -> Option<Obj> {
		self.profile.mutate(|p| {
			let r = self.apply(action, q, p)?;
			let ch = succeeded(&r);
			Some((r, ch))
		})
	}

	pub fn handle_adm(&self, adm: &str) -> Option<Obj> {
		self.profile.mutate(|p| {
			let r = self.apply_adm(adm, p)?;
			let ch = succeeded(&r);
			Some((r, ch))
		})
	}

	/// MasteringSaveSuits: save_suits/<weapon>/<suit>, body = {"<level>_<index>": modId, ..., "camo": id} -> load_suits
	pub fn save_suit(&self, adm: &str, body: &[u8]) -> Option<Obj> {
		let g = self.g;
		self.profile.mutate(|p| {
			let parts: Vec<&str> = adm.split('/').collect();
			if parts.len() < 5 {
				return Some((fail("bad suit"), false));
			}
			let Some(suits) = suits(p, g) else { return Some((fail("no suits"), false)) };
			let Some(mut j) = json::parse_obj(&decode(body)) else { return Some((fail("bad body"), false)) };
			// a suit = a weapon id and a suit slot (numbers) and a small object of scalars (HARDENING.md)
			let small = |t: &str| t.len() <= 4 && !t.is_empty() && t.bytes().all(|b| b.is_ascii_digit());
			if !util::compat()
				&& (!small(parts[3]) || !small(parts[4]) || j.len() > 64 || j.values().any(|v| !(v.is_number() || v.is_boolean() || v.as_str().is_some_and(|t| t.len() <= 64))))
			{
				return Some((fail("bad suit"), false));
			}
			j.insert("changed".into(), int(now()));
			obj_or_new(suits, parts[4]).insert(parts[3].into(), Value::Object(j));
			Some((ok([]), true))
		})
	}

	pub fn load_suits(&self) -> Option<Obj> {
		let g = self.g;
		self.profile.mutate(|p| suits(p, g).map(|s| (s.clone(), true)))
	}

	fn apply(&self, action: &str, q: &HashMap<String, String>, p: &mut Obj) -> Option<Obj> {
		let g = self.g;
		obj_mut(p, "data")?;
		match action {
			// BuyAttempt + PopupGUI: GP -= RouletteInfo.attemptCost * count; attempts += count (getAttempts answers them)
			"buyRoulette" => {
				let rt = roulette(g);
				let n = q_int(q, "count", 0);
				let cost = i(rt.as_ref(), "attemptCost") * n;
				if n <= 0 || rt.is_none() {
					return Some(fail("bad count"));
				}
				if json::int_of(p["data"].get("gp")) < cost {
					return Some(fail("not enough GP"));
				}
				add(data(p), "gp", -cost);
				let a = attempts(p, g) + n;
				p.insert("server_attempts".into(), int(a));
				return Some(ok([]));
			}
			"getAttempts" => return Some(ok([("attempts", int(attempts(p, g)))])),
			// RouletteGetPrize: the prize = one entry of the recorded getRoulette "bonus" table, weighted by its chance; the
			// client applies it itself, the store gets the same. Which weapon/skill/camo inside a prize: uniform among the
			// eligible ones - not recorded.
			"spinRoulette" => return Some(self.spin(p)),
			_ => {}
		}
		let d = data(p);
		let gp = |d: &Obj| json::int_of(d.get("gp"));
		let cr = |d: &Obj| json::int_of(d.get("cr"));
		Some(match action {
			// BuySP + BankGUI.BuySpButton: "1 SP for Globals.buySPPrice GP", needs sp_available > 0
			"buysp" => {
				let price = g.g("buySPPrice", 100) as i64;
				if gp(d) < price || json::int_of(d.get("sp_available")) <= 0 {
					return Some(fail("not enough GP or no SP available"));
				}
				add(d, "gp", -price);
				add(d, "sp", 1);
				add(d, "sp_available", -1);
				ok([("new_gp", int(gp(d))), ("new_sp", int(json::int_of(d.get("sp")))), ("new_sp_available", int(json::int_of(d.get("sp_available"))))])
			}
			// BuyNick + PopupGUI (GP >= Globals.buyNicknameChangePrice); client: ++nickChange ("renameCount")
			"buyNickChanges" => {
				let price = g.g("buyNicknameChangePrice", 100) as i64;
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				add(d, "renameCount", 1);
				ok([("new_gp", int(gp(d)))])
			}
			// BuyKit + PopupGUI (GP >= Globals.weaponSetPrices[kit]); client: suits[kit].Unlocked (= data.info<kit>.unlocked)
			"buykit" => {
				let k = q_int(q, "kit_index", -1);
				let price = g.g_arr("weaponSetPrices", k as i32) as i64;
				let key = format!("info{k}");
				if price < 0 || k > 4 || !d.get(&key).is_some_and(Value::is_object) {
					return Some(fail("bad kit"));
				}
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				obj_mut(d, &key).unwrap().insert("unlocked".into(), Value::Bool(true));
				ok([("new_gp", int(gp(d)))])
			}
			// BuySet + PopupGUI (GP >= Globals.unlockSetPrices[set]); client: unlockedSets[set] = 1
			"buyset" => {
				let k = q_int(q, "set_index", -1);
				let price = g.g_arr("unlockSetPrices", k as i32) as i64;
				let len = d.get("unlockedSets").and_then(Value::as_array).map(Vec::len);
				if price < 0 || len.is_none_or(|n| k >= n as i64) {
					return Some(fail("bad set"));
				}
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				d.get_mut("unlockedSets").and_then(Value::as_array_mut).unwrap()[k as usize] = int(1);
				ok([("new_gp", int(gp(d)))])
			}
			// BuyWtask + PopupGUI (GP >= weapon.wtaskPrice); client: wtaskCurrent = -77 (task done)
			"buy_wtask" => {
				let Some((pos, info)) = weapon(d, q_int(q, "weapon_index", -1), g) else { return Some(fail("bad weapon")) };
				let price = i(Some(&info), "wtaskPrice");
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				arr_obj(d, "weapons", pos).insert("wtaskCurrent".into(), int(-77));
				ok([("new_gp", int(gp(d)))])
			}
			// MakeUndestructable + HelpersGUI: IndestructiblePrice > 0 ? it : (int)(price * Globals.undestructibleModCoef + 0.5)
			// GP; client: repair_info = -77 (indestructible)
			"make_undestructible" => {
				let Some((pos, info)) = weapon(d, q_int(q, "weapon_index", -1), g) else { return Some(fail("bad weapon")) };
				let ip = i(Some(&info), "IndestructiblePrice");
				let price = if ip > 0 { ip } else { (i(Some(&info), "price") as f32 * g.gf("undestructibleModCoef", 0.01) as f32 + 0.5f32) as i32 as i64 };
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				arr_obj(d, "weapons", pos).insert("repair_info".into(), int(-77));
				ok([("new_gp", int(gp(d)))])
			}
			// RepairWeapon + HelpersGUI: CR = round(unit * amount * repairCoef * skillMult), unit = UnitRepairCost > 0 ?
			// UnitRepairCost / repairCoef : price / durability (integer division); rep1/rep2/rep3 = 0.9/0.75/0.5. Wear
			// (repair_info) goes down by amount; client: repair_info = new_weapon_info
			"repair" => {
				let Some((pos, info)) = weapon(d, q_int(q, "weapon_index", -1), g) else { return Some(fail("bad weapon")) };
				let (amount, dur) = (q_int(q, "amount", 0), i(Some(&info), "durability"));
				let wear = json::num(d["weapons"][pos].get("repair_info")) as f32;
				if amount <= 0 || dur <= 0 || wear < 0.0 {
					return Some(fail("nothing to repair"));
				}
				let coef = g.gf("repairCoef", 0.1) as f32;
				let urc = json::num(info.get("UnitRepairCost"));
				let unit = if urc > 0.0 { urc as f32 / coef } else { (i(Some(&info), "price") as i32 / dur as i32) as f32 };
				let mut mult = 1f32;
				if skill_on(d, "rep1", g) {
					mult = 0.9;
				}
				if skill_on(d, "rep2", g) {
					mult = 0.75;
				}
				if skill_on(d, "rep3", g) {
					mult = 0.5;
				}
				let cost = ((unit * amount as f32 * coef * mult) as f64).round_ties_even() as i32 as i64;
				if cr(d) < cost {
					return Some(fail("not enough CR"));
				}
				add(d, "cr", -cost);
				let left = 0f32.max(wear - amount as f32);
				arr_obj(d, "weapons", pos).insert("repair_info".into(), json::float32(left));
				ok([("new_cr", int(cr(d))), ("new_weapon_info", json::float32(left))])
			}
			// UnlockWeapon (CR): client subtracts price itself (x0.8 rounded with car_weap) and unlocks; reply: result only
			"weaponUnlock" => {
				let Some((pos, info)) = weapon(d, q_int(q, "weapon_index", -1), g) else { return Some(fail("bad weapon")) };
				let mut price = i(Some(&info), "price");
				if skill_on(d, "car_weap", g) {
					price = ((price as f32 * 0.8f32) as f64).round_ties_even() as i32 as i64; // Mathf.RoundToInt
				}
				if cr(d) < price {
					return Some(fail("not enough CR"));
				}
				add(d, "cr", -price);
				arr_obj(d, "weapons", pos).insert("unlocked".into(), Value::Bool(true));
				ok([])
			}
			// UnlockWeapon (GP) + HelpersGUI: rentOption 0..2 = rentPrice/rentTime[i] (days), 4 = permanentPrice; both with
			// the personal discount (discount_id weapon: floor(p - p * discount / 100)); reply premiumBuy, rentEnd, newGP
			"premiumWeaponUnlock" => {
				let (idx, opt) = (q_int(q, "weapon_index", -1), q_int(q, "rentOption", -1));
				let Some((pos, info)) = weapon(d, idx, g) else { return Some(fail("bad weapon")) };
				let mut price: i64;
				let mut days = 0i64;
				if opt == 4 {
					price = i(Some(&info), "permanentPrice");
				} else if let (Some(Value::Array(rp)), Some(Value::Array(rt))) = (info.get("rentPrice"), info.get("rentTime")) {
					if opt < 0 || opt as usize >= rp.len() {
						return Some(fail("bad rent option"));
					}
					price = json::int_of(rp.get(opt as usize));
					days = json::int_of(rt.get(opt as usize));
				} else {
					return Some(fail("bad rent option"));
				}
				if idx == json::int_of(d.get("discount_id")) {
					let pf = price as f32;
					price = (pf - pf * json::int_of(d.get("discount")) as f32 / 100f32).floor() as i32 as i64;
				}
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				let w = arr_obj(d, "weapons", pos);
				if opt == 4 {
					w.insert("unlocked".into(), Value::Bool(true));
					w.insert("rentEnd".into(), int(-1));
				} else {
					rent(w, days);
				}
				let re = json::int_of(w.get("rentEnd"));
				ok([("premiumBuy", Value::Bool(true)), ("rentEnd", int(re)), ("newGP", int(gp(d)))])
			}
			// UnlockSkill (permanent) + PopupGUI: costs SP/GP/CR (and BG) from the skill table
			"skillUnlock" => {
				let Some((pos, info)) = skill(d, q_int(q, "skill_index", -1), g) else { return Some(fail("bad skill")) };
				let (sp, gpp, crp, bg) = (i(Some(&info), "SP"), i(Some(&info), "GP"), i(Some(&info), "CR"), i(Some(&info), "BG"));
				if json::int_of(d.get("sp")) < sp || gp(d) < gpp || cr(d) < crp || json::int_of(d.get("bg")) < bg {
					return Some(fail("not enough currency"));
				}
				add(d, "sp", -sp);
				add(d, "gp", -gpp);
				add(d, "cr", -crp);
				add(d, "bg", -bg);
				let s = arr_obj(d, "skills", pos);
				s.insert("unlocked".into(), Value::Bool(true));
				s.insert("rentEnd".into(), int(0));
				ok([("new_cr", int(cr(d))), ("new_sp", int(json::int_of(d.get("sp")))), ("new_gp", int(gp(d))), ("new_bg", int(json::int_of(d.get("bg"))))])
			}
			// UnlockSkill (rent): rentPrice[opt] GP for rentTime[opt] days; reply premiumBuy, rentEnd, new_gp
			"skillRent" => {
				let opt = q_int(q, "rentOption", -1);
				let Some((pos, info)) = skill(d, q_int(q, "skill_index", -1), g) else { return Some(fail("bad skill")) };
				let (Some(Value::Array(rp)), Some(Value::Array(rt))) = (info.get("rentPrice"), info.get("rentTime")) else {
					return Some(fail("bad rent option"));
				};
				if opt < 0 || opt as usize >= rp.len() {
					return Some(fail("bad rent option"));
				}
				let price = json::int_of(rp.get(opt as usize));
				if gp(d) < price {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -price);
				let s = arr_obj(d, "skills", pos);
				rent(s, json::int_of(rt.get(opt as usize)));
				let re = json::int_of(s.get("rentEnd"));
				ok([("premiumBuy", Value::Bool(true)), ("rentEnd", int(re)), ("new_gp", int(gp(d)))])
			}
			// ResetSkills + PopupGUI: cost totalSPspent * skillResetPrice GP (reset_skills) or * skillResetPriceCR CR
			// (reset_skillscr); back: totalSPspent SP + skillResetGPRefund GP (SP of unlocked skills; GP/2 of unlocked,
			// non-rented skills except efd2/efd_radius/dam3/ammo_p/arm_limbs). Those skills are locked again.
			"reset_skills" | "reset_skillscr" => {
				let (Some(Value::Array(ss)), Some(t)) = (d.get("skills"), skills(g)) else { return Some(fail("no skills")) };
				const NO_REFUND: [&str; 5] = ["efd2", "efd_radius", "dam3", "ammo_p", "arm_limbs"];
				let (mut spent, mut refund) = (0i64, 0i64);
				let mut reset = vec![];
				for k in 0..ss.len().min(t.len()) {
					let s = &ss[k];
					if !is_true(Some(s), "unlocked") {
						continue;
					}
					let (sp, gpv) = (i(Some(&t[k]), "SP"), i(Some(&t[k]), "GP"));
					spent += sp;
					let rented = i(Some(s), "rentEnd") != 0;
					let gp_refund = !rented && !NO_REFUND.contains(&t[k].get("type").and_then(Value::as_str).unwrap_or(""));
					if gp_refund {
						refund += gpv;
					}
					if sp > 0 || (gp_refund && gpv > 0) {
						reset.push(k);
					}
				}
				refund /= 2;
				let is_cr = action == "reset_skillscr";
				let cost = spent * if is_cr { g.g("skillResetPriceCR", 8000) } else { g.g("skillResetPrice", 15) } as i64;
				let cur = if is_cr { "cr" } else { "gp" };
				if json::int_of(d.get(cur)) < cost {
					return Some(fail(if is_cr { "not enough CR" } else { "not enough GP" }));
				}
				add(d, cur, -cost);
				add(d, "sp", spent);
				add(d, "gp", refund);
				for k in reset {
					let s = arr_obj(d, "skills", k);
					s.insert("unlocked".into(), Value::Bool(false));
					s.insert("rentEnd".into(), int(0));
				}
				ok([
					("user_id", int(i(d.get("contracts"), "user_id"))),
					("new_sp", int(json::int_of(d.get("sp")))),
					("new_gp", int(gp(d))),
					("new_cr", int(cr(d))),
				])
			}
			// BuyBox + Packages/PackageItem: box = boxes[box_id] (price_gp / price_cr); "credits" items add id CR, skill/weapon
			// items unlock or extend rent by rentTime days (PackageItem.Unlock, which the client also runs)
			"buybox" => {
				let id = q_int(q, "box_id", -1);
				let Some(boxes) = table(g, "getBoxesEn", "packages") else { return Some(fail("bad box")) };
				if id < 0 || id as usize >= boxes.len() {
					return Some(fail("bad box"));
				}
				let bx = &boxes[id as usize];
				let (pgp, pcr) = (i(Some(bx), "price_gp"), i(Some(bx), "price_cr"));
				if gp(d) < pgp || cr(d) < pcr {
					return Some(fail("not enough currency"));
				}
				add(d, "gp", -pgp);
				add(d, "cr", -pcr);
				for it in bx.get("items").and_then(Value::as_array).cloned().unwrap_or_default() {
					let ty = it.get("type").and_then(Value::as_str).unwrap_or("").to_string();
					let (iid, days) = (i(Some(&it), "id"), i(Some(&it), "rentTime"));
					let hit = match ty.as_str() {
						"credits" => {
							add(d, "cr", iid);
							None
						}
						"skill" => skill(d, iid, g).map(|(pos, _)| ("skills", pos)),
						"weapon" => weapon(d, iid, g).map(|(pos, _)| ("weapons", pos)),
						_ => None,
					};
					if let Some((key, pos)) = hit {
						let s = arr_obj(d, key, pos);
						if days > 0 {
							rent(s, days);
						} else {
							s.insert("unlocked".into(), Value::Bool(true));
						}
					}
				}
				ok([("new_cr", int(cr(d))), ("new_gp", int(gp(d)))])
			}
			// ClearBonusInfo: the level-up bonus was shown
			"clearNewLevel" => {
				d.insert("newLevel".into(), int(-1));
				ok([])
			}
			// Vote (MainGUI: votes > 0, vote = 1): one vote spent; target's reputation + 1 (from the recorded rating tables)
			"vote" => {
				if json::int_of(d.get("votes")) <= 0 {
					return Some(fail("no votes left"));
				}
				let target = q.get("votefor").cloned().unwrap_or_default();
				let Some(repa) = g.recorded_repa(&target) else { return Some(fail("unknown player")) };
				add(d, "votes", -1);
				if let (Some(Value::Array(vi)), Ok(tid)) = (d.get_mut("voteInfo"), target.trim().parse::<i32>()) {
					vi.push(int(tid as i64));
				}
				ok([("message", Value::String(String::new())), ("new_votes", int(json::int_of(d.get("votes")))), ("new_repa", int(repa as i64 + q_int(q, "vote", 1)))])
			}
			// SkipContract + PopupGUI: cost (2 / 5 / 25 GP for easy / normal / hard) * max(id, 1); next task of that tier
			"skipContract" => {
				let (ty, n) = (q_int(q, "type", -1), q_int(q, "id", 0));
				const TIER: [&str; 3] = ["easy", "normal", "hard"];
				if !(0..=2).contains(&ty) || !d.get("contracts").is_some_and(Value::is_object) {
					return Some(fail("bad contract"));
				}
				let cost = [2, 5, 25][ty as usize] * if n <= 0 { 1 } else { n };
				if gp(d) < cost {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -cost);
				let c = obj_mut(d, "contracts").unwrap();
				let t = TIER[ty as usize];
				add(c, &format!("current_{t}"), 1);
				c.insert(format!("{t}_counter"), int(0));
				ok([])
			}
			// PerformContracts + PopupGUI.ContractsRoutine: Globals.ContractsUpdateCost GP (50, not sent by the server);
			// per tier: finished task -> next index, counter 0; unfinished -> counter 0
			"performContracts" => {
				let cost = g.g("ContractsUpdateCost", 50) as i64;
				let tasks = (*g.setting("getTaskEn")).clone().filter(Value::is_object);
				let (true, Some(tasks)) = (d.get("contracts").is_some_and(Value::is_object), tasks) else { return Some(fail("no contracts")) };
				if gp(d) < cost {
					return Some(fail("not enough GP"));
				}
				add(d, "gp", -cost);
				let c = obj_mut(d, "contracts").unwrap();
				for t in ["easy", "normal", "hard"] {
					let list = tasks.get(t).and_then(Value::as_array);
					let idx = json::int_of(c.get(&format!("current_{t}")));
					let cur = list.filter(|l| !l.is_empty()).map(|l| &l[if idx >= 0 && (idx as usize) < l.len() { idx as usize } else { 0 }]);
					if let Some(cur) = cur
						&& json::int_of(c.get(&format!("{t}_counter"))) >= i(Some(cur), "task_counter") {
							c.insert(format!("current_{t}"), int(idx + 1));
						}
					c.insert(format!("{t}_counter"), int(0));
				}
				ok([])
			}
			// EditWatchlist / LoadWatchlist: the account's watch list (data.wl_list)
			"wl_add" | "wl_remove" => {
				let uid = q.get("user_id").cloned().unwrap_or_default();
				if !d.get("wl_list").is_some_and(Value::is_array) {
					d.insert("wl_list".into(), Value::Array(vec![]));
				}
				let wl = d.get_mut("wl_list").and_then(Value::as_array_mut).unwrap();
				let existing = wl.iter().position(|x| json::text(Some(x)).as_deref() == Some(uid.as_str()));
				// player ids only, 100 at most (HARDENING.md)
				let valid = util::compat() || (uid.len() <= 20 && uid.bytes().all(|b| b.is_ascii_digit()) && wl.len() < 100);
				if action == "wl_add" && existing.is_none() && !uid.is_empty() && valid {
					wl.push(Value::String(uid));
				}
				if action == "wl_remove"
					&& let Some(k) = existing {
						wl.remove(k);
					}
				ok([])
			}
			// anti-cheat reports (MipmapCheck screenshot, HoneyPot trap, Ban/SBan): no handler reads the reply. Penalties are
			// the live server's decision (unknown): acknowledged and applied to nothing.
			"awh" | "honeypot" | "ban" => ok([]),
			"wl_list" => ok([("list", d.get("wl_list").filter(|v| v.is_array()).cloned().unwrap_or(Value::Array(vec![])))]),
			_ => return None,
		})
	}

	fn spin(&self, p: &mut Obj) -> Obj {
		let g = self.g;
		let rt = roulette(g);
		let Some(Value::Object(bonus)) = rt.as_ref().and_then(|r| r.get("bonus")).cloned() else { return fail("no roulette") };
		let mut left = attempts(p, g);
		if left <= 0 {
			return fail("no attempts");
		}
		let rt = rt.unwrap();
		let mut options: Vec<(String, usize, f64)> = vec![];
		for (k, v) in &bonus {
			if let Value::Array(arr) = v {
				for (n, e) in arr.iter().enumerate() {
					options.push((k.clone(), n, json::num(e.get("chance"))));
				}
			}
		}
		let total: f64 = options.iter().map(|o| o.2).sum();
		let mut roll = rand_unit() * total;
		let mut pick = options.first().cloned().unwrap_or_default();
		for o in &options {
			roll -= o.2;
			if roll <= 0.0 {
				pick = o.clone();
				break;
			}
		}
		let now = now();
		let globals = globals(g);
		let gr = globals.as_ref().and_then(|x| x.get("roulette")).and_then(|x| x.get("bonus")).cloned();
		let amount = |kind: &str, n: usize| json::int_of(gr.as_ref().and_then(|x| x.get(kind)).and_then(|x| x.get(n)).and_then(|x| x.get("amount")));
		let level = json::int_of(p["data"].get("currentLevel")).max(1);
		let mut index: Option<String> = match pick.0.as_str() {
			"cr" => {
				add(data(p), "cr", amount("cr", pick.1) * level);
				Some(format!("cr_{}", pick.1))
			}
			"gp" => {
				add(data(p), "gp", amount("gp", pick.1));
				Some(format!("gp_{}", pick.1))
			}
			"sp" => {
				add(data(p), "sp", amount("sp", 0));
				Some("sp".into())
			}
			"plusone" => {
				left += 1;
				Some("plusone".into())
			}
			"blackDivision" => {
				let amt = amount("blackDivision", 0);
				let cur = if i(globals.as_ref().and_then(|x| x.get("roulette")), "blackDivisionCurrency") == 2 { "gp" } else { "cr" };
				add(data(p), cur, amt);
				Some("blackDivision".into())
			}
			"weapon" => {
				let ex: Vec<i64> = rt.get("weaponExceptions").and_then(Value::as_array).map(|a| a.iter().map(|x| json::int_of(Some(x))).collect()).unwrap_or_default();
				let d = data(p);
				let pool: Vec<usize> = d
					.get("weapons")
					.and_then(Value::as_array)
					.map(|ws| {
						(0..ws.len())
							.filter(|&k| !ex.contains(&i(Some(&ws[k]), "id")) && !(is_true(Some(&ws[k]), "unlocked") && i(Some(&ws[k]), "rentEnd") <= 0))
							.collect()
					})
					.unwrap_or_default();
				if pool.is_empty() {
					None
				} else {
					let w = d.get_mut("weapons").and_then(Value::as_array_mut).unwrap()[pool[rand_below(pool.len())]].as_object_mut();
					w.map(|w| {
						w.insert("unlocked".into(), Value::Bool(true));
						w.insert("rentEnd".into(), int(now + i(rt.get("rent"), "weapon") * 3600));
						format!("weapon_{}", json::int_of(w.get("id")))
					})
				}
			}
			"skill" => {
				let t = skills(g).unwrap_or_default();
				let d = data(p);
				let ss = d.get("skills").and_then(Value::as_array).cloned().unwrap_or_default();
				let pool: Vec<usize> = (0..t.len().min(ss.len()))
					.filter(|&k| {
						t[k].get("rentPrice").and_then(Value::as_array).is_some_and(|a| !a.is_empty())
							&& !(is_true(Some(&ss[k]), "unlocked") && i(Some(&ss[k]), "rentEnd") == 0)
					})
					.collect();
				if pool.is_empty() {
					None
				} else {
					let si = pool[rand_below(pool.len())];
					d.get_mut("skills").and_then(Value::as_array_mut).unwrap()[si].as_object_mut().map(|s| {
						s.insert("unlocked".into(), Value::Bool(true));
						s.insert("rentEnd".into(), int(now + i(rt.get("rent"), "skill") * 3600));
						format!("skill_{si}")
					})
				}
			}
			"camo" => {
				let camos: Vec<i64> = mod_table(g)
					.iter()
					.filter(|x| x.get("type").and_then(Value::as_str) == Some("camo") || i(Some(x), "type") == 3)
					.map(|x| i(Some(x), "id"))
					.collect();
				match mastering(p, g).and_then(|m| m.get_mut("mod_states")).and_then(Value::as_object_mut) {
					Some(states) if !states.is_empty() && !camos.is_empty() => {
						let wkey = states.keys().nth(rand_below(states.len())).unwrap().clone();
						let cid = camos[rand_below(camos.len())];
						states.get_mut(&wkey).and_then(Value::as_object_mut).map(|st| {
							obj_or_new(st, "camo").insert(cid.to_string(), Value::Bool(true));
							format!("camo-{cid}-{wkey}")
						})
					}
					_ => None,
				}
			}
			_ => None,
		};
		if index.is_none() {
			add(data(p), "cr", amount("cr", 0) * level);
			index = Some("cr_0".into());
		}
		p.insert("server_attempts".into(), int(left - 1)); // plusone already added its attempt back
		ok([("index", Value::String(index.unwrap()))])
	}

	fn apply_adm(&self, adm: &str, p: &mut Obj) -> Option<Obj> {
		let g = self.g;
		obj_mut(p, "data")?;
		// BuyNickColor + PopupGUI: Globals.buyNickColorChangePrice GP; client: nickColor = "#" + color
		if let Some(color) = adm.strip_prefix("customization/player/nicknamecolor/") {
			let price = g.g("buyNickColorChangePrice", 1000) as i64;
			let d = data(p);
			if json::int_of(d.get("gp")) < price {
				return Some(fail("not enough GP"));
			}
			// a colour, nothing else: every other player's game shows it (HARDENING.md)
			if !util::compat() && !(color.len() == 6 && color.bytes().all(|b| b.is_ascii_hexdigit())) {
				return Some(fail("bad color"));
			}
			add(d, "gp", -price);
			d.insert("nickname_color".into(), Value::String(format!("#{color}")));
			return Some(ok([]));
		}
		// LoadMasteringInfo: the account's mastering state, kept here (seeded from the recorded live answer)
		if adm == "customization/player/load" {
			return mastering(p, g).map(|m| m.clone());
		}
		// BuyMp + PopupGUI: n MP for n * Globals.gpForMp GP (client: GP -= cost, MasteringPoints += n); reply result only
		if let Some(n) = adm.strip_prefix("customization/player/mp/buy/").and_then(|n| n.trim().parse::<i32>().ok()).filter(|&n| n > 0) {
			let n = n as i64;
			if mastering(p, g).is_none() {
				return Some(fail("no mastering data"));
			}
			let cost = n * g.g("gpForMp", 10) as i64;
			if json::int_of(p["data"].get("gp")) < cost {
				return Some(fail("not enough GP"));
			}
			add(data(p), "gp", -cost);
			let m = mastering(p, g).unwrap();
			let mp = json::int_of(m.get("mp")) + n;
			m.insert("mp".into(), Value::String(mp.to_string()));
			return Some(ok([]));
		}
		let parts: Vec<&str> = adm.split('/').collect();
		let part = |k: usize| parts.get(k).and_then(|x| x.trim().parse::<i32>().ok()).map_or(i32::MIN as i64, |v| v as i64);
		mastering(p, g)?;
		// BuyMasteringMod: mod/buy/<weapon>/<meta>/<slot>; MP = the weapon table's meta[meta].mods[slot].mp; reply
		// {"<weapon>": weapon state}, no "result"
		if adm.starts_with("customization/player/mod/buy/") {
			let (w, meta, slot) = (part(4), part(5), part(6));
			let wd = weapon_mods(g, w)
				.and_then(|m| m.get("meta")?.get(meta.to_string())?.get("mods")?.get(slot.to_string()).cloned())
				.filter(|v| !v.is_null());
			let Some(wd) = wd else { return Some(fail("bad mod")) };
			let ms = mastering(p, g).unwrap();
			let have = json::int_of(ms.get("mp"));
			let st = weapon_state(ms, w, g);
			if !st.get("meta").and_then(|m| m.get(meta.to_string())).is_some_and(Value::is_object) {
				return Some(fail("meta level locked"));
			}
			let mp = i(Some(&wd), "mp");
			if have < mp {
				return Some(fail("not enough MP"));
			}
			obj_mut(obj_mut(st, "meta").unwrap(), &meta.to_string()).unwrap().insert(slot.to_string(), Value::Bool(true));
			let out = one(w, st);
			ms.insert("mp".into(), Value::String((have - mp).to_string()));
			return Some(out);
		}
		// BuyMasteringMetaLevel + PopupGUI: GP = meta.Id <= 0 ? weapon wtaskPrice : meta "gp"; meta 0 (weapon task) opens
		// its 4 mods like MasteringWeaponStats.UnlockWtaskMeta, other levels open empty (their mods are bought with MP)
		if adm.starts_with("customization/player/meta/buy/") {
			let (w, meta) = (part(4), part(5));
			let md = weapon_mods(g, w).and_then(|m| m.get("meta")?.get(meta.to_string()).cloned()).filter(|v| !v.is_null());
			let wt = weapons(g);
			let (Some(md), Some(wt)) = (md, wt) else { return Some(fail("bad meta level")) };
			if w < 0 || w as usize >= wt.len() {
				return Some(fail("bad meta level"));
			}
			let cost = if meta <= 0 { i(Some(&wt[w as usize]), "wtaskPrice") } else { i(Some(&md), "gp") };
			if json::int_of(p["data"].get("gp")) < cost {
				return Some(fail("not enough GP"));
			}
			add(data(p), "gp", -cost);
			let st = weapon_state(mastering(p, g).unwrap(), w, g);
			let m = obj_or_new(st, "meta");
			if m.get(&meta.to_string()).is_none_or(Value::is_null) {
				m.insert(meta.to_string(), if meta == 0 { wtask_meta() } else { Value::Object(Obj::new()) });
			}
			return Some(one(w, st));
		}
		// BuyMasteringWtask (after buy_wtask) / MasteringSetWtaskInfo
		if adm.starts_with("customization/player/wtask/unlock/") || adm.starts_with("customization/player/set_wtask_info/") {
			let w = part(if adm.contains("wtask/unlock") { 4 } else { 3 });
			if weapon_mods(g, w).is_none() {
				return Some(fail("bad weapon"));
			}
			let st = weapon_state(mastering(p, g).unwrap(), w, g);
			let m = obj_or_new(st, "meta");
			if m.get("0").is_none_or(Value::is_null) {
				m.insert("0".into(), wtask_meta());
			}
			return Some(if adm.contains("set_wtask_info") { ok([]) } else { one(w, st) });
		}
		// MasteringSetWeaponInfo: a weapon's (new) mastering state
		if adm.starts_with("customization/player/set_weapon_info/") {
			let w = part(3);
			if weapon_mods(g, w).is_none() {
				return Some(fail("bad weapon"));
			}
			return Some(one(w, weapon_state(mastering(p, g).unwrap(), w, g)));
		}
		// PurchaseCamouflage + PopupGUI: character camo (mod table entry with for_character): price_for_character in
		// currency_for_character (0 CR, 1 GP, 2 MP), free ones cost nothing; owned = wear_states.camos[id]
		if adm.starts_with("customization/player/camo/buy/") {
			let id = part(4);
			let cm = mod_table(g).into_iter().find(|x| i(Some(x), "id") == id && x.get("for_character").is_some_and(|v| !v.is_null()));
			let Some(cm) = cm else { return Some(fail("bad camo")) };
			let price = if i(Some(&cm), "free") != 0 { 0 } else { i(Some(&cm), "price_for_character") };
			let cur = i(Some(&cm), "currency_for_character");
			let key = match cur {
				0 => Some("cr"),
				1 => Some("gp"),
				_ => None,
			};
			if let Some(key) = key {
				if json::int_of(p["data"].get(key)) < price {
					return Some(fail("not enough currency"));
				}
				add(data(p), key, -price);
			} else {
				let ms = mastering(p, g).unwrap();
				let have = json::int_of(ms.get("mp"));
				if have < price {
					return Some(fail("not enough MP"));
				}
				ms.insert("mp".into(), Value::String((have - price).to_string()));
			}
			let ws = obj_or_new(mastering(p, g).unwrap(), "wear_states");
			obj_or_new(ws, "camos").insert(id.to_string(), Value::Bool(true));
			return Some(ok([]));
		}
		// SetCamouflage camo/set/<camo>/<suit>, UnsetCamouflage camo/unset/<suit>: wear_states.wearing.camos["set_<suit>"]
		if adm.starts_with("customization/player/camo/set/") || adm.starts_with("customization/player/camo/unset/") {
			let set = adm.contains("/set/");
			let (camo, suit) = if set { (part(4), part(5)) } else { (0, part(4)) };
			let ws = obj_or_new(mastering(p, g).unwrap(), "wear_states");
			let owned = ws.get("camos").and_then(|c| c.get(camo.to_string())).is_some_and(|v| !v.is_null());
			let camos = obj_or_new(obj_or_new(ws, "wearing"), "camos");
			if set {
				if !owned {
					return Some(fail("camo not owned"));
				}
				camos.insert(format!("set_{suit}"), Value::String(camo.to_string()));
			} else {
				json::remove(camos, &format!("set_{suit}"));
			}
			return Some(ok([]));
		}
		None
	}
}
