using System.Text.Json.Nodes;

namespace CWServer;

/// Write actions answered locally. Each rule is the inverse of the client code that sends the request and reads the reply
/// (class named in the comment): the reply has exactly the fields that handler reads, the prices are the ones the client
/// shows/checks before sending (recorded tables, GameData), and the profile gets the same change the client applies to
/// its own copy, so the next `load` agrees with the client. Anything the client code does not determine is NOT here
/// (see server/RULES.md). Failure replies use result 1: every handler only tests result != 0 (the live codes are unknown).
sealed class Rules(Profile profile, GameData g)
{
	static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
	static JsonObject Ok(params (string k, JsonNode v)[] kv) { var o = new JsonObject { ["result"] = 0 }; foreach (var (k, v) in kv) o[k] = v; return o; }
	static JsonObject Fail(string why) => new() { ["result"] = 1, ["error"] = why, ["message"] = why };
	static int I(JsonNode n, string k) => n?[k] is JsonNode v ? (int)GameData.Num(v) : 0;
	static int Q(Dictionary<string, string> q, string k, int def = 0) => q.TryGetValue(k, out var v) && int.TryParse(Uri.UnescapeDataString(v), out int i) ? i : def;

	public JsonObject Handle(string action, Dictionary<string, string> q) =>
		profile.Mutate<JsonObject>(p => Apply(action, q, p) is { } r ? (r, Succeeded(r)) : (null, false));

	public JsonObject HandleAdm(string adm, Dictionary<string, string> q) =>
		profile.Mutate<JsonObject>(p => ApplyAdm(adm, p) is { } r ? (r, Succeeded(r)) : (null, false));
	static bool Succeeded(JsonObject r) => r["result"] is not JsonValue v || GameData.Num(v) == 0;

	JsonObject Apply(string action, Dictionary<string, string> q, JsonObject p)
	{
		var d = p["data"]?.AsObject();
		if (d == null) return null;
		switch (action)
		{
			// BuySP + BankGUI.BuySpButton: "1 SP for Globals.buySPPrice GP", needs sp_available > 0
			case "buysp":
			{
				int price = g.G("buySPPrice", 100);
				if (I(d, "gp") < price || I(d, "sp_available") <= 0) return Fail("not enough GP or no SP available");
				d["gp"] = I(d, "gp") - price; d["sp"] = I(d, "sp") + 1; d["sp_available"] = I(d, "sp_available") - 1;
				return Ok(("new_gp", I(d, "gp")), ("new_sp", I(d, "sp")), ("new_sp_available", I(d, "sp_available")));
			}
			// BuyNick + PopupGUI (GP >= Globals.buyNicknameChangePrice); client: ++nickChange ("renameCount")
			case "buyNickChanges":
			{
				int price = g.G("buyNicknameChangePrice", 100);
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; d["renameCount"] = I(d, "renameCount") + 1;
				return Ok(("new_gp", I(d, "gp")));
			}
			// BuyKit + PopupGUI (GP >= Globals.weaponSetPrices[kit]); client: suits[kit].Unlocked (= data.info<kit>.unlocked)
			case "buykit":
			{
				int k = Q(q, "kit_index", -1), price = g.GArr("weaponSetPrices", k);
				if (price < 0 || k > 4 || d["info" + k] is not JsonObject suit) return Fail("bad kit");
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; suit["unlocked"] = true;
				return Ok(("new_gp", I(d, "gp")));
			}
			// BuySet + PopupGUI (GP >= Globals.unlockSetPrices[set]); client: unlockedSets[set] = 1
			case "buyset":
			{
				int k = Q(q, "set_index", -1), price = g.GArr("unlockSetPrices", k);
				if (price < 0 || d["unlockedSets"] is not JsonArray sets || k >= sets.Count) return Fail("bad set");
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; sets[k] = 1;
				return Ok(("new_gp", I(d, "gp")));
			}
			// BuyWtask + PopupGUI (GP >= weapon.wtaskPrice); client: wtaskCurrent = -77 (task done)
			case "buy_wtask":
			{
				var (w, info) = Weapon(d, Q(q, "weapon_index", -1)); if (w == null) return Fail("bad weapon");
				int price = I(info, "wtaskPrice");
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; w["wtaskCurrent"] = -77;
				return Ok(("new_gp", I(d, "gp")));
			}
			// MakeUndestructable + HelpersGUI: IndestructiblePrice > 0 ? it : (int)(price * Globals.undestructibleModCoef + 0.5) GP;
			// client: repair_info = -77 (indestructible)
			case "make_undestructible":
			{
				var (w, info) = Weapon(d, Q(q, "weapon_index", -1)); if (w == null) return Fail("bad weapon");
				int ip = I(info, "IndestructiblePrice");
				int price = ip > 0 ? ip : (int)((float)I(info, "price") * (float)g.Gf("undestructibleModCoef", 0.01) + 0.5f);
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; w["repair_info"] = -77;
				return Ok(("new_gp", I(d, "gp")));
			}
			// RepairWeapon + HelpersGUI: CR = round(unit * amount * repairCoef * skillMult), unit = UnitRepairCost > 0 ?
			// UnitRepairCost / repairCoef : price / durability (integer division); rep1/rep2/rep3 = 0.9/0.75/0.5. Wear
			// (repair_info) goes down by amount; client: repair_info = new_weapon_info
			case "repair":
			{
				var (w, info) = Weapon(d, Q(q, "weapon_index", -1)); if (w == null) return Fail("bad weapon");
				int amount = Q(q, "amount"), dur = I(info, "durability");
				float wear = (float)GameData.Num(w["repair_info"]);
				if (amount <= 0 || dur <= 0 || wear < 0) return Fail("nothing to repair");
				float coef = (float)g.Gf("repairCoef", 0.1);
				float unit = GameData.Num(info["UnitRepairCost"]) > 0 ? (float)GameData.Num(info["UnitRepairCost"]) / coef : I(info, "price") / dur;
				float mult = 1f;
				if (SkillOn(d, "rep1")) mult = 0.9f;
				if (SkillOn(d, "rep2")) mult = 0.75f;
				if (SkillOn(d, "rep3")) mult = 0.5f;
				int cost = (int)Math.Round(unit * amount * coef * mult);
				if (I(d, "cr") < cost) return Fail("not enough CR");
				d["cr"] = I(d, "cr") - cost; w["repair_info"] = Math.Max(0f, wear - amount);
				return Ok(("new_cr", I(d, "cr")), ("new_weapon_info", (float)GameData.Num(w["repair_info"])));
			}
			// UnlockWeapon (CR): client subtracts price itself (x0.8 rounded with car_weap) and unlocks; reply: result only
			case "weaponUnlock":
			{
				var (w, info) = Weapon(d, Q(q, "weapon_index", -1)); if (w == null) return Fail("bad weapon");
				int price = I(info, "price");
				if (SkillOn(d, "car_weap")) price = (int)Math.Round(price * 0.8f, MidpointRounding.ToEven);   // Mathf.RoundToInt
				if (I(d, "cr") < price) return Fail("not enough CR");
				d["cr"] = I(d, "cr") - price; w["unlocked"] = true;
				return Ok();
			}
			// UnlockWeapon (GP) + HelpersGUI: rentOption 0..2 = rentPrice/rentTime[i] (days), 4 = permanentPrice; both with the
			// personal discount (discount_id weapon: floor(p - p * discount / 100)); reply premiumBuy, rentEnd, newGP
			case "premiumWeaponUnlock":
			{
				int idx = Q(q, "weapon_index", -1), opt = Q(q, "rentOption", -1);
				var (w, info) = Weapon(d, idx); if (w == null) return Fail("bad weapon");
				int price; int days = 0;
				if (opt == 4) price = I(info, "permanentPrice");
				else if (info["rentPrice"] is JsonArray rp && opt >= 0 && opt < rp.Count && info["rentTime"] is JsonArray rt) { price = (int)GameData.Num(rp[opt]); days = (int)GameData.Num(rt[opt]); }
				else return Fail("bad rent option");
				if (idx == I(d, "discount_id")) price = (int)Math.Floor(price - price * (float)I(d, "discount") / 100f);
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price;
				if (opt == 4) { w["unlocked"] = true; w["rentEnd"] = -1; } else Rent(w, days);
				return Ok(("premiumBuy", true), ("rentEnd", I(w, "rentEnd")), ("newGP", I(d, "gp")));
			}
			// UnlockSkill (permanent) + PopupGUI: costs SP/GP/CR (and BG) from the skill table; reply new_cr/new_sp/new_gp/new_bg
			case "skillUnlock":
			{
				var (s, info) = Skill(d, Q(q, "skill_index", -1)); if (s == null) return Fail("bad skill");
				int sp = I(info, "SP"), gp = I(info, "GP"), cr = I(info, "CR"), bg = I(info, "BG");
				if (I(d, "sp") < sp || I(d, "gp") < gp || I(d, "cr") < cr || I(d, "bg") < bg) return Fail("not enough currency");
				d["sp"] = I(d, "sp") - sp; d["gp"] = I(d, "gp") - gp; d["cr"] = I(d, "cr") - cr; d["bg"] = I(d, "bg") - bg;
				s["unlocked"] = true; s["rentEnd"] = 0;
				return Ok(("new_cr", I(d, "cr")), ("new_sp", I(d, "sp")), ("new_gp", I(d, "gp")), ("new_bg", I(d, "bg")));
			}
			// UnlockSkill (rent): rentPrice[opt] GP for rentTime[opt] days; reply premiumBuy, rentEnd, new_gp
			case "skillRent":
			{
				int opt = Q(q, "rentOption", -1);
				var (s, info) = Skill(d, Q(q, "skill_index", -1)); if (s == null) return Fail("bad skill");
				if (info["rentPrice"] is not JsonArray rp || opt < 0 || opt >= rp.Count || info["rentTime"] is not JsonArray rt) return Fail("bad rent option");
				int price = (int)GameData.Num(rp[opt]);
				if (I(d, "gp") < price) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - price; Rent(s, (int)GameData.Num(rt[opt]));
				return Ok(("premiumBuy", true), ("rentEnd", I(s, "rentEnd")), ("new_gp", I(d, "gp")));
			}
			// ResetSkills + PopupGUI: cost totalSPspent * skillResetPrice GP (reset_skills) or * skillResetPriceCR CR
			// (reset_skillscr); back: totalSPspent SP + skillResetGPRefund GP (UserInfo: SP of unlocked skills; GP/2 of
			// unlocked, non-rented skills except efd2/efd_radius/dam3/ammo_p/arm_limbs). Those skills are locked again.
			case "reset_skills":
			case "reset_skillscr":
			{
				if (d["skills"] is not JsonArray skills || g.Skills is not JsonArray table) return Fail("no skills");
				string[] noRefund = { "efd2", "efd_radius", "dam3", "ammo_p", "arm_limbs" };
				int spent = 0, refund = 0;
				var reset = new List<JsonNode>();
				for (int i = 0; i < skills.Count && i < table.Count; i++)
				{
					var s = skills[i]; if (s?["unlocked"]?.GetValue<bool>() != true) continue;
					int sp = I(table[i], "SP"), gp = I(table[i], "GP");
					spent += sp;
					bool rented = I(s, "rentEnd") != 0;
					bool gpRefund = !rented && !noRefund.Contains((string)table[i]["type"]);
					if (gpRefund) refund += gp;
					if (sp > 0 || (gpRefund && gp > 0)) reset.Add(s);
				}
				refund /= 2;
				bool cr = action == "reset_skillscr";
				int cost = spent * (cr ? g.G("skillResetPriceCR", 8000) : g.G("skillResetPrice", 15));
				if (I(d, cr ? "cr" : "gp") < cost) return Fail(cr ? "not enough CR" : "not enough GP");
				d[cr ? "cr" : "gp"] = I(d, cr ? "cr" : "gp") - cost;
				d["sp"] = I(d, "sp") + spent; d["gp"] = I(d, "gp") + refund;
				foreach (var s in reset) { s["unlocked"] = false; s["rentEnd"] = 0; }
				return Ok(("user_id", I(d["contracts"], "user_id")), ("new_sp", I(d, "sp")), ("new_gp", I(d, "gp")), ("new_cr", I(d, "cr")));
			}
			// BuyBox + Packages/PackageItem: box = Globals boxes[box_id] (price_gp / price_cr); "credits" items add id CR
			// (the client takes new_cr), skill/weapon items unlock or extend rent by rentTime days (PackageItem.Unlock,
			// which the client also runs)
			case "buybox":
			{
				int id = Q(q, "box_id", -1);
				if (g.Boxes is not JsonArray boxes || id < 0 || id >= boxes.Count) return Fail("bad box");
				var box = boxes[id];
				int pgp = I(box, "price_gp"), pcr = I(box, "price_cr");
				if (I(d, "gp") < pgp || I(d, "cr") < pcr) return Fail("not enough currency");
				d["gp"] = I(d, "gp") - pgp; d["cr"] = I(d, "cr") - pcr;
				foreach (var it in box["items"]?.AsArray() ?? new JsonArray())
				{
					string type = (string)it["type"]; int iid = I(it, "id"), days = I(it, "rentTime");
					if (type == "credits") d["cr"] = I(d, "cr") + iid;
					else if (type == "skill" && Skill(d, iid).state is { } s) { if (days > 0) Rent(s, days); else s["unlocked"] = true; }
					else if (type == "weapon" && Weapon(d, iid).state is { } w) { if (days > 0) Rent(w, days); else w["unlocked"] = true; }
				}
				return Ok(("new_cr", I(d, "cr")), ("new_gp", I(d, "gp")));
			}
			// ClearBonusInfo: the level-up bonus was shown
			case "clearNewLevel":
				d["newLevel"] = -1;
				return Ok();
			// Vote (MainGUI: votes > 0, vote = 1): one vote spent; target's reputation + 1 (from the recorded rating tables)
			case "vote":
			{
				if (I(d, "votes") <= 0) return Fail("no votes left");
				string target = q.TryGetValue("votefor", out var t) ? t : "";
				int? repa = g.RecordedRepa(target);
				if (repa == null) return Fail("unknown player");
				d["votes"] = I(d, "votes") - 1;
				if (d["voteInfo"] is JsonArray vi && int.TryParse(target, out int tid)) vi.Add((JsonNode)tid);
				return Ok(("message", ""), ("new_votes", I(d, "votes")), ("new_repa", repa.Value + Q(q, "vote", 1)));
			}
			// SkipContract + PopupGUI: cost (2 / 5 / 25 GP for easy / normal / hard) * max(id, 1); next task of that tier
			case "skipContract":
			{
				int type = Q(q, "type", -1), n = Q(q, "id");
				string[] tier = { "easy", "normal", "hard" };
				if (type < 0 || type > 2 || d["contracts"] is not JsonObject c) return Fail("bad contract");
				int cost = (type == 0 ? 2 : type == 1 ? 5 : 25) * (n <= 0 ? 1 : n);
				if (I(d, "gp") < cost) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - cost;
				c["current_" + tier[type]] = I(c, "current_" + tier[type]) + 1; c[tier[type] + "_counter"] = 0;
				return Ok();
			}
			// PerformContracts + PopupGUI.ContractsRoutine: Globals.ContractsUpdateCost GP (50, not sent by the server);
			// per tier: finished task -> next index, counter 0; unfinished -> counter 0
			case "performContracts":
			{
				int cost = g.G("ContractsUpdateCost", 50);
				if (d["contracts"] is not JsonObject c || g.Tasks is not JsonObject tasks) return Fail("no contracts");
				if (I(d, "gp") < cost) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - cost;
				foreach (var tier in new[] { "easy", "normal", "hard" })
				{
					var list = tasks[tier]?.AsArray(); int idx = I(c, "current_" + tier);
					var cur = list == null || list.Count == 0 ? null : list[idx >= 0 && idx < list.Count ? idx : 0];
					if (cur != null && I(c, tier + "_counter") >= I(cur, "task_counter")) c["current_" + tier] = idx + 1;
					c[tier + "_counter"] = 0;
				}
				return Ok();
			}
			// BuyAttempt + PopupGUI: GP -= RouletteInfo.attemptCost * count; attempts += count (getAttempts answers them)
			case "buyRoulette":
			{
				int n = Q(q, "count"), cost = I(g.Roulette, "attemptCost") * n;
				if (n <= 0 || g.Roulette == null) return Fail("bad count");
				if (I(d, "gp") < cost) return Fail("not enough GP");
				d["gp"] = I(d, "gp") - cost;
				p["server_attempts"] = Attempts(p) + n;
				return Ok();
			}
			case "getAttempts":
				return Ok(("attempts", Attempts(p)));
			// RouletteGetPrize: the prize = one entry of the recorded getRoulette "bonus" table, weighted by its chance;
			// the client applies it itself (cr: amountCR[i] * max(level, 1); weapon/skill: rent for RouletteInfo hours;
			// camo-<camo>-<weapon>), the store gets the same. Which weapon/skill/camo inside a prize: uniform among the eligible
			// ones (not in weaponExceptions / rentable skills / camo mods of the player's mastered weapons) - not recorded.
			case "spinRoulette":
			{
				var rt = g.Roulette; var bonus = rt?["bonus"] as JsonObject;
				if (bonus == null) return Fail("no roulette");
				int left = Attempts(p);
				if (left <= 0) return Fail("no attempts");
				var rng = Random.Shared;
				var options = new List<(string kind, int idx, double w)>();
				foreach (var kv in bonus)
					if (kv.Value is JsonArray arr)
						for (int i = 0; i < arr.Count; i++) options.Add((kv.Key, i, GameData.Num(arr[i]?["chance"])));
				double total = options.Sum(o => o.w), roll = rng.NextDouble() * total;
				var pick = options.FirstOrDefault(); foreach (var o in options) { if ((roll -= o.w) <= 0) { pick = o; break; } }
				string index = null; long now = Now;
				int level = Math.Max(I(d, "currentLevel"), 1);
				var gr = g.Globals?["roulette"]?["bonus"];   // the amounts the client uses (Globals.RouletteInfo)
				switch (pick.kind)
				{
					case "cr": index = "cr_" + pick.idx; d["cr"] = I(d, "cr") + (int)GameData.Num(gr?["cr"]?[pick.idx]?["amount"]) * level; break;
					case "gp": index = "gp_" + pick.idx; d["gp"] = I(d, "gp") + (int)GameData.Num(gr?["gp"]?[pick.idx]?["amount"]); break;
					case "sp": index = "sp"; d["sp"] = I(d, "sp") + (int)GameData.Num(gr?["sp"]?[0]?["amount"]); break;
					case "plusone": index = "plusone"; left++; break;
					case "blackDivision":
					{
						index = "blackDivision"; int amt = (int)GameData.Num(gr?["blackDivision"]?[0]?["amount"]);
						string cur = I(g.Globals?["roulette"], "blackDivisionCurrency") == 2 ? "gp" : "cr"; d[cur] = I(d, cur) + amt; break;
					}
					case "weapon":
					{
						var ex = (rt["weaponExceptions"] as JsonArray)?.Select(x => (int)GameData.Num(x)).ToHashSet() ?? new();
						var pool = (d["weapons"] as JsonArray)?.Where(w => !ex.Contains(I(w, "id")) && !(w?["unlocked"]?.GetValue<bool>() == true && I(w, "rentEnd") <= 0)).ToList();
						if (pool == null || pool.Count == 0) goto default;
						var w = pool[rng.Next(pool.Count)].AsObject();
						w["unlocked"] = true; w["rentEnd"] = now + (long)I(rt["rent"], "weapon") * 3600; index = "weapon_" + I(w, "id"); break;
					}
					case "skill":
					{
						var table = g.Skills; var ss = d["skills"] as JsonArray;
						var pool = Enumerable.Range(0, Math.Min(table?.Count ?? 0, ss?.Count ?? 0)).Where(i => table[i]["rentPrice"] is JsonArray a && a.Count > 0
							&& !(ss[i]?["unlocked"]?.GetValue<bool>() == true && I(ss[i], "rentEnd") == 0)).ToList();
						if (pool.Count == 0) goto default;
						int si = pool[rng.Next(pool.Count)];
						ss[si]["unlocked"] = true; ss[si]["rentEnd"] = now + (long)I(rt["rent"], "skill") * 3600; index = "skill_" + si; break;
					}
					case "camo":
					{
						var msx = Mastering(p); var states = msx?["mod_states"] as JsonObject;
						var camos = g.Recorded("customization/client/mod")?["data"]?.AsObject().Select(kv => kv.Value).Where(x => (string)x?["type"] == "camo" || I(x, "type") == 3).Select(x => I(x, "id")).ToList();
						if (states == null || states.Count == 0 || camos == null || camos.Count == 0) goto default;
						var wkey = states.ElementAt(rng.Next(states.Count)).Key; int cid = camos[rng.Next(camos.Count)];
						var st = states[wkey].AsObject(); (st["camo"] as JsonObject ?? (JsonObject)(st["camo"] = new JsonObject()))[cid.ToString()] = true;
						index = "camo-" + cid + "-" + wkey; break;
					}
					default:
						index = "cr_0"; d["cr"] = I(d, "cr") + (int)GameData.Num(gr?["cr"]?[0]?["amount"]) * level; break;
				}
				p["server_attempts"] = left - 1;   // plusone already added its attempt back
				return Ok(("index", index));
			}
			// EditWatchlist / LoadWatchlist: the account's watch list (data.wl_list)
			case "wl_add":
			case "wl_remove":
			{
				string uid = q.TryGetValue("user_id", out var u) ? u : "";
				var wl = d["wl_list"] as JsonArray ?? new JsonArray(); d["wl_list"] = wl;
				var existing = wl.FirstOrDefault(x => x?.ToString() == uid);
				if (action == "wl_add" && existing == null && uid.Length > 0) wl.Add((JsonNode)uid);
				if (action == "wl_remove" && existing != null) wl.Remove(existing);
				return Ok();
			}
			// anti-cheat reports (MipmapCheck screenshot, HoneyPot trap, match-server Ban/SBan): no handler reads the reply.
			// Penalties are the live server's decision (unknown); offline they are acknowledged and applied to nothing.
			case "awh":
			case "honeypot":
			case "ban":
				return Ok();
			case "wl_list":
				return Ok(("list", (d["wl_list"] as JsonArray)?.DeepClone() ?? new JsonArray()));
		}
		return null;
	}

	JsonObject ApplyAdm(string adm, JsonObject p)
	{
		var d = p["data"]?.AsObject();
		if (d == null) return null;
		// BuyNickColor + PopupGUI: Globals.buyNickColorChangePrice GP; client: nickColor = "#" + color
		const string nc = "customization/player/nicknamecolor/";
		if (adm.StartsWith(nc))
		{
			int price = g.G("buyNickColorChangePrice", 1000);
			if (I(d, "gp") < price) return Fail("not enough GP");
			d["gp"] = I(d, "gp") - price; d["nickname_color"] = "#" + adm[nc.Length..];
			return Ok();
		}
		// LoadMasteringInfo: the account's mastering state, kept here (seeded from the recorded live answer)
		if (adm == "customization/player/load")
			return Mastering(p)?.DeepClone().AsObject();
		// BuyMp + PopupGUI: n MP for n * Globals.gpForMp GP (client: GP -= cost, MasteringPoints += n); reply result only
		const string mpBuy = "customization/player/mp/buy/";
		if (adm.StartsWith(mpBuy) && int.TryParse(adm[mpBuy.Length..], out int n) && n > 0)
		{
			var m = Mastering(p); if (m == null) return Fail("no mastering data");
			int cost = n * g.G("gpForMp", 10);
			if (I(d, "gp") < cost) return Fail("not enough GP");
			d["gp"] = I(d, "gp") - cost; m["mp"] = (I(m, "mp") + n).ToString();
			return Ok();
		}
		var parts = adm.Split('/');   // customization/player/<op>/...
		int P(int i) => i < parts.Length && int.TryParse(parts[i], out int v) ? v : int.MinValue;
		var ms = Mastering(p);
		// BuyMasteringMod: mod/buy/<weapon>/<meta>/<slot>; MP = the weapon table's meta[meta].mods[slot].mp
		// (MasteringMod.WeaponSpecificInfo[w].Mp, which the client subtracts); reply {"<weapon>": weapon state}, no "result"
		if (adm.StartsWith("customization/player/mod/buy/") && ms != null)
		{
			int w = P(4), meta = P(5), slot = P(6);
			var wd = WeaponMods(w)?["meta"]?[meta.ToString()]?["mods"]?[slot.ToString()];
			if (wd == null) return Fail("bad mod");
			var st = WeaponState(ms, w);
			if (st["meta"]?[meta.ToString()] is not JsonObject lvl) return Fail("meta level locked");
			int mp = I(wd, "mp");
			if (I(ms, "mp") < mp) return Fail("not enough MP");
			ms["mp"] = (I(ms, "mp") - mp).ToString(); lvl[slot.ToString()] = true;
			return new JsonObject { [w.ToString()] = st.DeepClone() };
		}
		// BuyMasteringMetaLevel + PopupGUI: GP = meta.Id <= 0 ? weapon wtaskPrice : meta "gp" (the client subtracts it);
		// meta 0 (weapon task) opens its 4 mods like MasteringWeaponStats.UnlockWtaskMeta, other levels open empty
		// (their mods are bought with MP)
		if (adm.StartsWith("customization/player/meta/buy/") && ms != null)
		{
			int w = P(4), meta = P(5);
			var md = WeaponMods(w)?["meta"]?[meta.ToString()];
			if (md == null || g.Weapons is not JsonArray wt || w < 0 || w >= wt.Count) return Fail("bad meta level");
			int gp = meta <= 0 ? I(wt[w], "wtaskPrice") : I(md, "gp");
			if (I(d, "gp") < gp) return Fail("not enough GP");
			d["gp"] = I(d, "gp") - gp;
			var st = WeaponState(ms, w);
			st["meta"][meta.ToString()] ??= meta == 0 ? WtaskMeta() : new JsonObject();
			return new JsonObject { [w.ToString()] = st.DeepClone() };
		}
		// BuyMasteringWtask (after buy_wtask) / MasteringSetWtaskInfo / match server's wtask/server_unlock/<uid>/<w>
		if ((adm.StartsWith("customization/player/wtask/unlock/") || adm.StartsWith("customization/player/set_wtask_info/")) && ms != null)
		{
			int w = P(adm.Contains("wtask/unlock") ? 4 : 3);
			if (WeaponMods(w) == null) return Fail("bad weapon");
			var st = WeaponState(ms, w);
			st["meta"]["0"] ??= WtaskMeta();
			return adm.Contains("set_wtask_info") ? Ok() : new JsonObject { [w.ToString()] = st.DeepClone() };
		}
		// MasteringSetWeaponInfo: a weapon's (new) mastering state
		if (adm.StartsWith("customization/player/set_weapon_info/") && ms != null)
		{
			int w = P(3);
			if (WeaponMods(w) == null) return Fail("bad weapon");
			return new JsonObject { [w.ToString()] = WeaponState(ms, w).DeepClone() };
		}
		// PurchaseCamouflage + PopupGUI: character camo (mod table entry with for_character): price_for_character in
		// currency_for_character (0 CR, 1 GP, 2 MP), free ones cost nothing; owned = wear_states.camos[id]
		if (adm.StartsWith("customization/player/camo/buy/") && ms != null)
		{
			int id = P(4);
			var cm = g.Recorded("customization/client/mod")?["data"]?.AsObject().Select(kv => kv.Value).FirstOrDefault(x => I(x, "id") == id && x?["for_character"] != null);
			if (cm == null) return Fail("bad camo");
			int price = I(cm, "free") != 0 ? 0 : I(cm, "price_for_character"), cur = I(cm, "currency_for_character");
			string key = cur == 0 ? "cr" : cur == 1 ? "gp" : null;
			if (key != null) { if (I(d, key) < price) return Fail("not enough currency"); d[key] = I(d, key) - price; }
			else { if (I(ms, "mp") < price) return Fail("not enough MP"); ms["mp"] = (I(ms, "mp") - price).ToString(); }
			var ws = ms["wear_states"] as JsonObject ?? (JsonObject)(ms["wear_states"] = new JsonObject());
			(ws["camos"] as JsonObject ?? (JsonObject)(ws["camos"] = new JsonObject()))[id.ToString()] = true;
			return Ok();
		}
		// SetCamouflage camo/set/<camo>/<suit>, UnsetCamouflage camo/unset/<suit>: wear_states.wearing.camos["set_<suit>"]
		if ((adm.StartsWith("customization/player/camo/set/") || adm.StartsWith("customization/player/camo/unset/")) && ms != null)
		{
			bool set = adm.Contains("/set/");
			int camo = set ? P(4) : 0, suit = set ? P(5) : P(4);
			var ws = ms["wear_states"] as JsonObject ?? (JsonObject)(ms["wear_states"] = new JsonObject());
			var wearing = ws["wearing"] as JsonObject ?? (JsonObject)(ws["wearing"] = new JsonObject());
			var camos = wearing["camos"] as JsonObject ?? (JsonObject)(wearing["camos"] = new JsonObject());
			if (set) { if (ws["camos"]?[camo.ToString()] == null) return Fail("camo not owned"); camos["set_" + suit] = camo.ToString(); }
			else camos.Remove("set_" + suit);
			return Ok();
		}
		return null;
	}

	/// MasteringSaveSuits: save_suits/<weapon>/<suit>, body = {"<level>_<index>": modId, ..., "camo": id} -> load_suits
	public JsonObject SaveSuit(string adm, byte[] body) => profile.Mutate<JsonObject>(p =>
	{
		var parts = adm.Split('/');
		if (parts.Length < 5) return (Fail("bad suit"), false);
		var suits = Suits(p); if (suits == null) return (Fail("no suits"), false);
		var j = JsonNode.Parse(Profile.Decode(body)) as JsonObject; if (j == null) return (Fail("bad body"), false);
		j["changed"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		var suit = suits[parts[4]] as JsonObject ?? (JsonObject)(suits[parts[4]] = new JsonObject());
		suit[parts[3]] = j;
		return (Ok(), true);
	});

	public JsonObject LoadSuits() => profile.Mutate<JsonObject>(p => Suits(p) is { } s ? (s.DeepClone().AsObject(), true) : (null, false));

	JsonObject Suits(JsonObject p)
	{
		if (p["server_suits"] is JsonObject s) return s;
		var rec = g.Recorded("customization/player/load_suits");
		if (rec == null) return null;
		p["server_suits"] = rec;
		return rec;
	}

	JsonNode WeaponMods(int w) => w < 0 ? null : g.Recorded("customization/client/weapon/")?["data"]?[w.ToString()];
	static JsonObject WtaskMeta() => new() { ["1"] = true, ["2"] = true, ["3"] = true, ["4"] = true };

	/// mod_states[w]; a weapon without one starts like the recorded states: no exp, its basic level (-1) mods open
	JsonObject WeaponState(JsonObject ms, int w)
	{
		var states = ms["mod_states"] as JsonObject ?? (JsonObject)(ms["mod_states"] = new JsonObject());
		if (states[w.ToString()] is JsonObject st) { st["meta"] ??= new JsonObject(); return st; }
		var basic = new JsonObject();
		if (WeaponMods(w)?["meta"]?["-1"]?["mods"] is JsonObject bm) foreach (var kv in bm) basic[kv.Key] = true;
		var n = new JsonObject { ["exp"] = 0, ["camo"] = new JsonObject(), ["meta"] = new JsonObject { ["-1"] = basic }, ["total_exp"] = 0 };
		states[w.ToString()] = n;
		return n;
	}

	JsonObject Mastering(JsonObject p)
	{
		if (p["server_mastering"] is JsonObject m) return m;
		var rec = g.Recorded("customization/player/load");
		if (rec == null) return null;
		p["server_mastering"] = rec;
		return rec;
	}

	/// roulette attempts left today: back to RouletteInfo dailyCount each UTC day ("dailyCount"; the live reset time is unknown)
	int Attempts(JsonObject p)
	{
		string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
		if ((string)p["server_attempts_day"] != today) { p["server_attempts_day"] = today; p["server_attempts"] = Math.Max(I(p, "server_attempts"), I(g.Roulette, "dailyCount")); }
		return I(p, "server_attempts");
	}

	(JsonObject state, JsonNode info) Weapon(JsonObject d, int i)
	{
		if (i < 0 || d["weapons"] is not JsonArray ws || g.Weapons is not JsonArray table || i >= table.Count) return (null, null);
		var w = ws.FirstOrDefault(x => I(x, "id") == i) as JsonObject;
		return (w, table[i]);
	}

	(JsonObject state, JsonNode info) Skill(JsonObject d, int i)
	{
		if (i < 0 || d["skills"] is not JsonArray ss || i >= ss.Count || g.Skills is not JsonArray table || i >= table.Count) return (null, null);
		return (ss[i] as JsonObject, table[i]);
	}

	bool SkillOn(JsonObject d, string type)
	{
		var (s, _) = Skill(d, g.SkillIndex(type));
		if (s?["unlocked"]?.GetValue<bool>() != true) return false;
		long end = I(s, "rentEnd");
		return end == 0 || end > Now;
	}

	/// PackageItem.Unlock: a permanently unlocked item (unlocked, rentEnd in the past/permanent) stays; an active rent
	/// is extended by days; otherwise the rent runs from now
	static void Rent(JsonObject s, int days)
	{
		long end = I(s, "rentEnd"), now = Now;
		bool unlocked = s["unlocked"]?.GetValue<bool>() == true;
		if (end - now < 0 && unlocked) return;
		s["rentEnd"] = (end - now > 0 ? end : now) + days * 24L * 60 * 60;
		s["unlocked"] = true;
	}
}
