using System.Text;
using System.Text.Json.Nodes;

namespace CWServer;

/// clans.php (and ?action=resetClanRequests). Clans recorded from the live server are served from the recordings; the
/// account's own clan and its requests live in the profile store ("server_clans"), and the recorded list/detail answers
/// are patched with them (did_request, the own clan appended). Formats = the recorded answers (list_clans, clan_info,
/// get_transactions, getClanRating); rules = the client code named per action. Offline there are no other players, so
/// actions on other members/requests only find what the store holds.
sealed class Clans(IAccounts accounts, GameData g, Archive archive, string worldFile)
{
	static readonly object s_Lock = new();   // all clan operations (they touch several profiles + the world)
	JsonObject _world;
	const int Contractor = 1, Officer = 2, Lt = 4, Leader = 8;   // enum Role
	static JsonObject Ok(params (string k, JsonNode v)[] kv) { var o = new JsonObject { ["result"] = 0 }; foreach (var (k, v) in kv) o[k] = v; return o; }
	static JsonObject Fail(string why, int code = 0) { var o = new JsonObject { ["result"] = 1, ["error"] = why, ["error_msg"] = why }; if (code != 0) o["error_code"] = code; return o; }
	static int I(JsonNode n, string k) => n?[k] is JsonNode v ? (int)GameData.Num(v) : 0;
	static string S(Dictionary<string, string> q, string k) => q.TryGetValue(k, out var v) ? Uri.UnescapeDataString(v.Replace('+', ' ')) : "";

	public JsonObject Handle(string uid, string action, Dictionary<string, string> q)
	{
		lock (s_Lock)
		{
			_world ??= File.Exists(worldFile) ? JsonNode.Parse(File.ReadAllText(worldFile)).AsObject() : new JsonObject { ["clans"] = new JsonObject(), ["requests"] = new JsonObject() };
			var r = accounts.ProfileOf(uid).Mutate<JsonObject>(p => Apply(action, q, p) is { } res ? (res, true) : (null, false));
			if (r != null) File.WriteAllText(worldFile, _world.ToJsonString());
			return r;
		}
	}

	JsonObject LocalClans => _world["clans"].AsObject();
	JsonObject ClanOf(string uid) => LocalClans.Select(kv => kv.Value as JsonObject).FirstOrDefault(c => c?["members"]?.AsArray().Any(m => m?["user_id"]?.ToString() == uid) == true);
	JsonArray RequestsOf(string uid) => _world["requests"][uid] as JsonArray ?? (JsonArray)(_world["requests"][uid] = new JsonArray());
	void WithProfile(string uid, Action<JsonObject> f) { if (accounts.Exists(uid)) accounts.ProfileOf(uid).Mutate<bool>(p => { if (p["data"] is JsonObject d) f(d); return (true, true); }); }
	static string Uid(JsonObject d) => d["contracts"]?["user_id"]?.ToString() ?? "0";

	JsonNode RecordedJson(string action, string clanId = null)
	{
		var e = archive.Entries.LastOrDefault(x => x.Status == 200 && x.Path.EndsWith("clans.php") && x.Query.TryGetValue("action", out var a) && a == action
			&& (clanId == null || (x.Query.TryGetValue("clan_id", out var c) && c == clanId)));
		return e == null ? null : JsonNode.Parse(Encoding.UTF8.GetString(e.Data));
	}

	JsonObject Apply(string action, Dictionary<string, string> q, JsonObject p)
	{
		var d = p["data"]?.AsObject();
		if (d == null) return null;
		string me = Uid(d), clanId = S(q, "clan_id");
		var own = ClanOf(me);
		var info = own?["claninfo"] as JsonObject;
		bool mine = own != null && (clanId == "" || clanId == (string)info["clan_id"]);
		var requests = RequestsOf(me);
		var target = LocalClans[clanId] as JsonObject;   // a clan created on this server
		switch (action)
		{
			// ---- reads, patched with the store
			case "list_clans":
			{
				var j = RecordedJson("list_clans")?.AsObject() ?? Ok(("list", new JsonArray()));
				var list = j["list"] as JsonArray ?? new JsonArray();
				foreach (var c in list) if (c is JsonObject co) co["did_request"] = requests.Any(r => r?.ToString() == co["clan_id"]?.ToString());
				foreach (var lc in LocalClans.Select(kv => kv.Value["claninfo"].AsObject()).Where(ci => !list.Any(c => c?["clan_id"]?.ToString() == ci["clan_id"]?.ToString())).ToList())
				{
					var info2 = lc;
					var row = new JsonObject();
					foreach (var k in new[] { "clan_id", "tag", "tag_color", "name", "platform", "clan_exp", "race_exp", "leader_nick", "leader_exp", "leader_fname", "leader_lname", "leader_class", "members_count", "did_request" })
						row[k] = info2[k]?.DeepClone();
					row["did_request"] = requests.Any(r => r?.ToString() == info2["clan_id"]?.ToString());
					row["order"] = list.Count + 1; row["banned"] = false;
					list.Add((JsonNode)row);
				}
				j["list"] = list;
				return j;
			}
			case "clan_info":
			{
				if (target != null)
				{
					var ci2 = target["claninfo"].DeepClone().AsObject(); ci2["did_request"] = requests.Any(r => r?.ToString() == clanId);
					return Ok(("claninfo", ci2), ("clan_userlist", target["members"].DeepClone()), ("clan_requests", mine ? target["requests"].DeepClone() : new JsonArray()));
				}
				if (mine) return Ok(("claninfo", info.DeepClone()), ("clan_userlist", own["members"].DeepClone()), ("clan_requests", own["requests"].DeepClone()));
				var j = RecordedJson("clan_info", clanId)?.AsObject();
				if (j?["claninfo"] is JsonObject ci) ci["did_request"] = requests.Any(r => r?.ToString() == clanId);
				return j ?? Fail("no such clan");
			}
			case "get_transactions":
				if (mine) return Ok(("data", own["transactions"].AsArray().Count > 0 ? own["transactions"].DeepClone() : false));   // empty = false (recorded)
				return null;   // other clans: the recording
			// CheckClanTag / CheckClanName / CheckClanTagColor: result 0 = free, 1 = taken (recorded "already exists")
			case "check":
			{
				string needle = S(q, "needle"); int type = I(new JsonObject { ["t"] = S(q, "haystack_type") }, "t");
				string field = type == 1 ? "tag" : type == 2 ? "name" : "tag_color";
				var all = (RecordedJson("list_clans")?["list"] as JsonArray ?? new JsonArray()).Select(c => c?[field]?.ToString()).ToList();
				foreach (var lc in LocalClans) all.Add(lc.Value["claninfo"][field]?.ToString());
				return all.Any(x => string.Equals(x, needle, StringComparison.OrdinalIgnoreCase)) ? Fail("already exists") : Ok();
			}

			// ---- own clan
			// CreateClan + PopupGUI.CreateClan: clan_type 1/2/3 = clanBasePrice/clanExtendedPrice/clanPremiumPrice GP,
			// 0 = clanCRPrice CR (only offered when the server sends clanCRPrice > 0); the client then reloads the profile
			case "create_clan":
			{
				if (own != null || I(d, "clanID") != 0) return Fail("already in a clan");
				int type = I(new JsonObject { ["t"] = S(q, "clan_type") }, "t");
				int price = type switch { 1 => g.G("clanBasePrice", 0), 2 => g.G("clanExtendedPrice", 0), 3 => g.G("clanPremiumPrice", 0), 0 => g.G("clanCRPrice", 0), _ => -1 };
				bool cr = type == 0;
				if (price <= 0) return Fail("bad clan type");
				if (I(d, cr ? "cr" : "gp") < price) return Fail(cr ? "not enough CR" : "not enough GP");
				string tag = S(q, "clan_tag"), name = S(q, "clan_name");
				if (Apply("check", new() { ["needle"] = tag, ["haystack_type"] = "1" }, p)["result"].GetValue<int>() != 0
					|| Apply("check", new() { ["needle"] = name, ["haystack_type"] = "2" }, p)["result"].GetValue<int>() != 0) return Fail("already exists");
				d[cr ? "cr" : "gp"] = I(d, cr ? "cr" : "gp") - price;
				// id: unused by any recorded clan (the live ids are not known for new clans)
				int id = (RecordedJson("list_clans")?["list"] as JsonArray ?? new JsonArray()).Select(c => I(c, "clan_id"))
					.Concat(LocalClans.Select(kv => int.TryParse(kv.Key, out int k) ? k : 0)).DefaultIfEmpty(0).Max() + 1;
				var ci = new JsonObject
				{
					["clan_id"] = id.ToString(), ["tag"] = tag, ["tag_color"] = S(q, "clan_color"), ["name"] = name, ["platform"] = d["platform"]?.ToString(),
					["clan_exp"] = "0", ["race_exp"] = "0", ["leader"] = me, ["members_count"] = "1", ["race_wins"] = "0", ["clan_url"] = S(q, "clan_url"),
					["clan_cr"] = "0", ["clan_gp"] = "0", ["clan_bg"] = "0", ["did_request"] = false, ["clan_type"] = type,
					["comm_staff"] = new JsonObject { ["leader"] = me, ["officers"] = new JsonArray(), ["alt_leader"] = null }.ToJsonString(),
				};
				LocalClans[id.ToString()] = own = new JsonObject { ["claninfo"] = ci, ["members"] = new JsonArray(), ["requests"] = new JsonArray(), ["transactions"] = new JsonArray() };
				ClanSkills(own, d);
				own["members"].AsArray().Add((JsonNode)Member(d, me, Leader));
				Refresh(d, own);
				return Ok(("new_cr", I(d, "cr")), ("new_gp", I(d, "gp")));
			}
			// FillUpClanBalance: credits/gp from the player to the clan; get_transactions shows "CLAN DONATION (...)"
			case "transfer":
			{
				if (own == null) return Fail("not in a clan");
				int cr = I(new JsonObject { ["v"] = S(q, "credits") }, "v"), gp = I(new JsonObject { ["v"] = S(q, "gp") }, "v");
				if (cr < 0 || gp < 0 || I(d, "cr") < cr || I(d, "gp") < gp) return Fail("not enough currency");
				d["cr"] = I(d, "cr") - cr; d["gp"] = I(d, "gp") - gp;
				info["clan_cr"] = (I(info, "clan_cr") + cr).ToString(); info["clan_gp"] = (I(info, "clan_gp") + gp).ToString();
				string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
				foreach (var (amount, cur, comment) in new[] { (cr, "1", "CLAN DONATION (CREDITS)"), (gp, "2", "CLAN DONATION (GP)") })
					if (amount > 0) own["transactions"].AsArray().Insert(0, new JsonObject { ["user_id"] = me, ["currency"] = cur, ["amount"] = amount.ToString(), ["date"] = now,
						["user_name"] = d["username"]?.ToString(), ["first_name"] = "", ["last_name"] = "", ["comment"] = comment });
				return Ok(("new_cr", I(d, "cr")), ("new_gp", I(d, "gp")));
			}
			// UpgradeClan + PopupGUI.ExtendClan: clanExtendPrice from the clan's GP, "free slots ... for 5 contractors"
			case "upgrade_clan":
			{
				if (!mine || !Is(info, me, Leader)) return Fail("not the leader");
				int price = g.G("clanExtendPrice", 500);
				if (I(info, "clan_gp") < price) return Fail("not enough clan GP");
				info["clan_gp"] = (I(info, "clan_gp") - price).ToString();
				info["max_users"] = (I(info, "max_users") + 5).ToString();   // base slots per clan type: not in any data
				return Ok();
			}
			// EditClanTagColor / EditClanLink + PopupGUI.EditClanInfo: clanChangeTagColorCost / clanChangeUrlCost from clan GP
			case "set_color":
			case "set_link":
			{
				if (!mine || !Is(info, me, Leader)) return Fail("not the leader");
				int price = action == "set_color" ? g.G("clanChangeTagColorCost", 0) : g.G("clanChangeUrlCost", 0);
				if (I(info, "clan_gp") < price) return Fail("not enough clan GP");
				info["clan_gp"] = (I(info, "clan_gp") - price).ToString();
				if (action == "set_color") info["tag_color"] = S(q, "color"); else info["clan_url"] = S(q, "link");
				return Ok();
			}
			// EditClanMessage: the clan's running line (profile clan_message)
			case "post_message":
				if (!mine) return Fail("not in this clan");
				own["message"] = S(q, "text"); Refresh(d, own);
				return Ok();
			// SaveRatio: the player's contribution share (UserInfo.ClanEarnProc = clan_earn_proc)
			case "save_ratio":
			{
				if (own == null) return Fail("not in a clan");
				double r = GameData.Num(JsonValue.Create(S(q, "ratio")));
				d["clan_earn_proc"] = r;
				if (Find(own, me) is JsonObject m) m["earn_proc"] = r.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
				return Ok();
			}
			// UnlockClanSkill + ClanSkills: leader or lt; buy = PriceCR/PriceGP from the clan balance; rent = RentPrice[opt]
			// from clan GP (premium skill) or CR, for RentTime[opt] days; client: ClanSkillsInfos[id] unlocked/RentEnd
			case "buySkill":
			case "rentSkill":
			{
				if (own == null || !(Is(info, me, Leader) || Is(info, me, Lt))) return Fail("not allowed");
				int id = I(new JsonObject { ["v"] = S(q, "skill_id") }, "v");
				var table = g.ClanSkills; var skills = ClanSkills(own, d);
				if (table == null || skills == null || id < 0 || id >= table.Count || id >= skills.Count) return Fail("bad skill");
				var t = table[id]; var s = skills[id].AsObject();
				int clanCr = I(info, "clan_cr"), clanGp = I(info, "clan_gp");
				if (action == "buySkill")
				{
					int pcr = I(t, "CR"), pgp = I(t, "GP");
					if (clanCr < pcr || clanGp < pgp) return Fail("not enough clan currency");
					clanCr -= pcr; clanGp -= pgp; s["unlocked"] = true; s["rentEnd"] = 0;
				}
				else
				{
					int opt = I(new JsonObject { ["v"] = S(q, "rent_option") }, "v");
					if (t["rentPrice"] is not JsonArray rp || opt < 0 || opt >= rp.Count || t["rentTime"] is not JsonArray rt) return Fail("bad rent option");
					int price = (int)GameData.Num(rp[opt]); bool prem = t["isPremium"]?.GetValue<bool>() == true;
					if ((prem ? clanGp : clanCr) < price) return Fail("not enough clan currency");
					if (prem) clanGp -= price; else clanCr -= price;
					long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), end = I(s, "rentEnd");
					s["rentEnd"] = (end > now ? end : now) + (long)GameData.Num(rt[opt]) * 86400; s["unlocked"] = true;
				}
				info["clan_cr"] = clanCr.ToString(); info["clan_gp"] = clanGp.ToString();
				// the skills belong to the clan: every member's profile gets them (UserInfo.ClanSkillsInfos)
				foreach (var mu in own["members"].AsArray().Select(x => x?["user_id"]?.ToString()).Where(x => x != null && x != me).ToList())
					WithProfile(mu, od => Refresh(od, own, mu));
				Refresh(d, own);
				return Ok(("rentEnd", I(s, "rentEnd")));
			}
			// ExitFromClan: client clanID = 0. A clan left with no members is removed (what the live server did with a
			// leader leaving a populated clan is unknown: refused here)
			case "exit_from_clan":
			{
				if (!mine) return Fail("not in this clan");
				var members = own["members"].AsArray();
				if (Is(info, me, Leader) && members.Count > 1) return Fail("leader must hand over the clan first");
				members.Remove(Find(own, me));
				if (members.Count == 0) LocalClans.Remove((string)info["clan_id"]);
				Leave(d);
				return Ok();
			}
			// SetClanRole (CurrentInfoBar): leader only; roles 2 officer / 4 lt / 8 leader (change_leader = hand over)
			case "assign_officer": case "dismiss_officer": case "assign_alt_leader": case "dismiss_alt_leader": case "change_leader": case "kick_from_clan":
			{
				if (!mine || !Is(info, me, Leader)) return Fail("not the leader");
				string uid = S(q, "user_id");
				if (uid == me || Find(own, uid) is not JsonObject m) return Fail("no such member");
				var staff = JsonNode.Parse((string)info["comm_staff"]).AsObject();
				var officers = staff["officers"].AsArray();
				switch (action)
				{
					case "assign_officer": if (!officers.Any(o => o?.ToString() == uid)) officers.Add((JsonNode)uid); m["clan_role"] = Officer; break;
					case "dismiss_officer": officers.Remove(officers.FirstOrDefault(o => o?.ToString() == uid)); m["clan_role"] = Contractor; break;
					case "assign_alt_leader": staff["alt_leader"] = uid; m["clan_role"] = Lt; break;
					case "dismiss_alt_leader": staff["alt_leader"] = null; m["clan_role"] = Contractor; break;
					case "change_leader": staff["leader"] = uid; info["leader"] = uid; m["clan_role"] = Leader; Find(own, me)["clan_role"] = Contractor; break;
					case "kick_from_clan": own["members"].AsArray().Remove(m); break;
				}
				info["comm_staff"] = staff.ToJsonString();
				Refresh(d, own);
				WithProfile(uid, od => Refresh(od, own, uid));
				return Ok();
			}
			// requests to the own clan (none arrive offline: no other players)
			case "accept_request": case "delete_request": case "delete_all_requests":
			{
				if (!mine || !(Is(info, me, Leader) || Is(info, me, Lt))) return Fail("not allowed");
				var reqs = own["requests"].AsArray();
				if (action == "delete_all_requests")
				{
					foreach (var rq in reqs.ToList()) { string ru = rq?["user_id"]?.ToString(); var rl = RequestsOf(ru); rl.Remove(rl.FirstOrDefault(x => x?.ToString() == (string)info["clan_id"])); WithProfile(ru, od => od["clan_requests"] = rl.Count); }
					reqs.Clear(); return Ok();
				}
				var r = reqs.FirstOrDefault(x => x?["user_id"]?.ToString() == S(q, "user_id"));
				if (r == null) return Fail("no such request");
				reqs.Remove(r);
				string ruid = r["user_id"]?.ToString();
				if (action == "accept_request")
				{
					if (ClanOf(ruid) != null) return Fail("already in a clan");
					var m = r.DeepClone().AsObject(); m["clan_role"] = Contractor; own["members"].AsArray().Add((JsonNode)m); Refresh(d, own);
					RequestsOf(ruid).Clear();
					WithProfile(ruid, od => { Refresh(od, own, ruid); od["clan_requests"] = 0; });
				}
				else { var rl = RequestsOf(ruid); rl.Remove(rl.FirstOrDefault(x => x?.ToString() == clanId || x?.ToString() == (string)info["clan_id"])); WithProfile(ruid, od => od["clan_requests"] = rl.Count); }
				return Ok();
			}
			// SendRequest / RevokeRequest / WithdrawAllClanRequests: the player's requests (profile clan_requests = count);
			// error_code 102 = no vacancy (members_count >= max_users of the recorded clan)
			case "send_request":
			{
				if (I(d, "clanID") != 0) return Fail("already in a clan");
				if (requests.Any(r => r?.ToString() == clanId)) return Fail("already requested");
				var ci = target?["claninfo"] ?? RecordedJson("clan_info", clanId)?["claninfo"] ?? (RecordedJson("list_clans")?["list"] as JsonArray)?.FirstOrDefault(c => c?["clan_id"]?.ToString() == clanId);
				if (ci == null) return Fail("no such clan");
				if (ci["max_users"] != null && I(ci, "members_count") >= I(ci, "max_users")) return Fail("no vacancy", 102);
				requests.Add((JsonNode)clanId); d["clan_requests"] = requests.Count;
				target?["requests"].AsArray().Add((JsonNode)Member(d, me, Contractor));
				return Ok();
			}
			case "revoke_request":
			{
				var r = requests.FirstOrDefault(x => x?.ToString() == clanId);
				if (r == null) return Fail("no such request");
				requests.Remove(r); d["clan_requests"] = requests.Count;
				if (target?["requests"] is JsonArray tr) tr.Remove(tr.FirstOrDefault(x => x?["user_id"]?.ToString() == me));
				return Ok();
			}
			case "resetClanRequests":
				foreach (var cid in requests.Select(x => x?.ToString()).ToList())
					if (LocalClans[cid]?["requests"] is JsonArray tr) tr.Remove(tr.FirstOrDefault(x => x?["user_id"]?.ToString() == me));
				requests.Clear(); d["clan_requests"] = 0;
				return Ok();
		}
		return null;
	}

	static bool Is(JsonObject info, string uid, int role)
	{
		var staff = JsonNode.Parse((string)info["comm_staff"] ?? "{}");
		return role switch
		{
			Leader => staff?["leader"]?.ToString() == uid,
			Lt => staff?["alt_leader"]?.ToString() == uid,
			Officer => staff?["officers"] is JsonArray o && o.Any(x => x?.ToString() == uid),
			_ => false,
		};
	}

	static JsonObject Find(JsonObject own, string uid) => own["members"].AsArray().FirstOrDefault(m => m?["user_id"]?.ToString() == uid) as JsonObject;

	/// clan_userlist entry for the player, fields as in the recorded clan_info (values from the profile)
	static JsonObject Member(JsonObject d, string uid, int role) => new()
	{
		["user_id"] = uid, ["social_id"] = d["social_id"]?.ToString(), ["curr_xp"] = d["currentXP"]?.ToString(), ["class"] = d["playerClass"]?.ToString(),
		["achievements"] = 0, ["user_name"] = d["username"]?.ToString(), ["first_name"] = "", ["last_name"] = "", ["earn"] = "0",
		["earn_proc"] = d["clan_earn_proc"]?.ToString() ?? "0", ["kill_count"] = d["killCount"]?.ToString(), ["death_count"] = d["deathCount"]?.ToString(),
		["repa"] = d["repa"]?.ToString(), ["prokills"] = "0", ["current_easy"] = d["contracts"]?["current_easy"]?.ToString(),
		["current_normal"] = d["contracts"]?["current_normal"]?.ToString(), ["current_hard"] = d["contracts"]?["current_hard"]?.ToString(),
		["clan_role"] = role, ["place"] = 1, ["contracts"] = 0,
	};

	/// profile clan fields (UserInfo: clanID, clanTag, clan_name, clan_role, isClanLeader, clan_message) from the store;
	/// leader/alt-leader fields of claninfo from the leader's profile
	static void Refresh(JsonObject d, JsonObject own, string uid = null)
	{
		var info = own["claninfo"].AsObject(); string me = uid ?? Uid(d);
		var m = Find(own, me);
		if (m == null) { Leave(d); return; }
		d["clanID"] = I(info, "clan_id"); d["clanTag"] = info["tag"]?.ToString(); d["clan_name"] = info["name"]?.ToString();
		d["clan_role"] = I(m, "clan_role"); d["isClanLeader"] = Is(info, me, Leader); d["clan_message"] = own["message"]?.ToString() ?? "";
		info["members_count"] = own["members"].AsArray().Count.ToString();
		if (own["skills"] is JsonArray cs) d["clan_skills"] = cs.DeepClone();
		if (Is(info, me, Leader))
		{
			info["leader_nick"] = d["username"]?.ToString(); info["leader_exp"] = GameData.Num(d["currentXP"]); info["leader_reputation"] = GameData.Num(d["repa"]);
			info["leader_class"] = I(d, "playerClass"); info["leader_kills"] = I(d, "killCount"); info["leader_death"] = I(d, "deathCount");
			info["leader_fname"] = null; info["leader_lname"] = null;
		}
	}

	/// the clan's skill states (own["skills"], same entries as the profile's clan_skills); a new clan starts with all locked
	static JsonArray ClanSkills(JsonObject own, JsonObject d)
	{
		if (own["skills"] is JsonArray a) return a;
		var locked = new JsonArray();
		if (d["clan_skills"] is JsonArray ps) foreach (var _ in ps) locked.Add((JsonNode)new JsonObject { ["unlocked"] = false, ["rentEnd"] = 0 });
		own["skills"] = locked;
		return locked;
	}

	static void Leave(JsonObject d)
	{
		// out of a clan: no clan skills
		if (d["clan_skills"] is JsonArray ps) d["clan_skills"] = new JsonArray(ps.Select(_ => (JsonNode)new JsonObject { ["unlocked"] = false, ["rentEnd"] = 0 }).ToArray());
		d["clanID"] = 0; d["clanTag"] = ""; d["clan_name"] = ""; d["clan_role"] = Contractor; d["isClanLeader"] = false; d["clan_message"] = "";
	}
}
