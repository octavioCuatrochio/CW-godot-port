//! The slice of `Globals` the match server reads (Globals.cs): `version`, `badPing`, the maps and their modes. The tables come
//! from `/v1/gamedata/setting/getGlobals` and `setting/getMaps` (Globals.cs:448-449 `GlobalDataUri("Globals" | "Maps")`; the
//! answer is parsed by `GlobalData<T>`: `Key` empty = the whole object, `"maps"` = that member).
use serde_json::Value;

/// `GameMode` (GameMode.cs); the order of `Map.ParseMode` is Deathmatch, TargetDesignation, TeamElimination, TacticalConquest
pub const MODE_DEATHMATCH: i32 = 0;
pub const MODE_TEAM_ELIMINATION: i32 = 1;
pub const MODE_TARGET_DESIGNATION: i32 = 2;
pub const MODE_TACTICAL_CONQUEST: i32 = 3;
pub const MODE_DONT_KNOW: i32 = -3;

#[derive(Clone, Debug)]
pub struct MapInfo {
    pub name: String,
    /// `Map.GameModes` keys in `ParseMode` order; the raw `GameModeInfo` object per mode (Phase 10 reads it)
    pub modes: Vec<(i32, Value)>,
}
impl MapInfo {
    /// `Map.Modes` (the keys)
    pub fn mode_list(&self) -> Vec<i32> { self.modes.iter().map(|(m, _)| *m).collect() }
    pub fn has_mode(&self, m: i32) -> bool { self.modes.iter().any(|(k, _)| *k == m) }
    pub fn mode_info(&self, m: i32) -> Option<&Value> { self.modes.iter().find(|(k, _)| *k == m).map(|(_, v)| v) }
}

#[derive(Clone, Debug, Default)]
pub struct Globals {
    /// `Globals.version` (`OpenConnectionSecure` compares the client's string with it)
    pub version: String,
    /// `Globals.BadPing`
    pub bad_ping: i32,
    pub maps: Vec<MapInfo>,
    /// `Globals.expTable` (`UserInfo.getLevel`)
    pub exp_table: Vec<i64>,
    /// the whole globals object, for the later phases
    pub raw: Value,
    /// `Globals.I.weapons`: the `setting/getWeapons<Lang>` table, one `Dictionary<string, object>` per weapon index
    pub weapons: Vec<Value>,
    /// `Globals.ReloadScheme` (Globals.cs:736-738; `ReloadScheme`: 0 OldSynchronous, 1 Synchronous, 2 Asynchronous)
    pub reload_scheme: i32,
    /// `Globals.DisableHardcoreFriendlyFire` (Globals.cs:728)
    pub disable_hardcore_friendly_fire: bool,
    /// `Globals.LegendaryKill` (Globals.cs:725, key "legendaryKill")
    pub legendary_kill: bool,
    /// `Globals.BeaconExp` (Globals.cs:121, 30; key "beaconExp")
    pub beacon_exp: f32,
    /// `Globals.I.skills` (`setting/getSkills<Lang>`, key "skills") as `new SkillInfo(dict, k)` reads them
    pub skills: Vec<crate::userinfo::SkillDef>,
    /// `Globals.I.ClanSkills` (`setting/getClanSkills<Lang>`, key "clan_skills")
    pub clan_skills: Vec<Value>,
    /// `Globals.I.achievements` (`setting/getAchievements<Lang>`, key "achievements")
    pub achievements: Vec<Value>,
    /// `new AchievementInfo(Globals.I.achievements[i], i)`: the definitions every profile's `achievementsInfos` is built from
    pub achievement_defs: Vec<crate::progress::AchievementDef>,
    /// `new ContractsState(Globals.I.contracts)`: `easy` / `normal` / `hard`
    pub contract_defs: [Vec<crate::progress::ContractDef>; 3],
    /// `Globals.I.contracts` (`setting/getTask<Lang>`, key "tasks": `easy` / `normal` / `hard`)
    pub contracts: Option<Value>,
    /// what `UserInfo.Convert` reads from `weaponsStates[i].CurrentWeapon` (the server's GUI weapon: `LoadTable(Globals.I.weapons[i])`)
    pub weapon_meta: Vec<WeaponMeta>,
    /// `Globals.masteringTable` (Globals.cs:710)
    pub mastering_table: Vec<i32>,
    /// `Globals.MasteringExpToNextPoint` (Globals.cs:129 default 10000, key "expForMp" Globals.cs:726)
    pub mastering_exp_to_next_point: i32,
    /// `Language.ProfileNotLoaded`, `Language.SUITE`, `Language.ClansDefaultMessage` in the server's language (UserInfo defaults)
    pub profile_not_loaded: String,
    pub suite: String,
    pub clans_default_message: String,
    /// the `[CVar]` statics after `CVars.Convert(dict)` (Globals.cs:739)
    pub cvars: crate::cvars::CVars,
}

/// one weapon's fields `UserInfo.Convert` reads (`type`, `weaponUseType`, `isPremium`, `wtask.count`)
#[derive(Clone, Debug, Default)]
pub struct WeaponMeta { pub type_: i32, pub weapon_use_type: i32, pub is_premium: bool, /** `skillReq - 1` (-1 without the key) */ pub skill_req: i32, pub durability: i32, pub wtask_count: i32, pub wtask: crate::progress::Wtask, pub armory_block: i32, pub force_enable_wtask: bool }

/// `ReloadScheme` (ReloadScheme.cs)
pub const RELOAD_OLD_SYNCHRONOUS: i32 = 0;
pub const RELOAD_SYNCHRONOUS: i32 = 1;
pub const RELOAD_ASYNCHRONOUS: i32 = 2;

pub fn text_of(v: &Value) -> String { match v { Value::String(s) => s.clone(), o => o.to_string() } }

impl Globals {
    /// `Globals.Convert(dataglobals.Data)` for the fields used here (`JSON.ReadWrite` keeps the default when the key is missing).
    /// `text` is the `setting/getGlobals` answer. The `{"result":0,"data":{..}}` wrapper of the recorded answers is unwrapped when
    /// present (the game's `GlobalData` parses the top-level object of whatever the URL returns).
    pub fn read_globals(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("globals json: {e}"))?;
        let d = if v.get("version").is_none() { v.get("data").unwrap_or(&v) } else { &v };
        if let Some(s) = d.get("version") { self.version = text_of(s); }
        if let Some(n) = d.get("badPing").and_then(|n| n.as_f64()) { self.bad_ping = n as i32; }
        if let Some(a) = d.get("expTable").and_then(|a| a.as_array()) { self.exp_table = a.iter().filter_map(|n| n.as_f64()).map(|n| n as i64).collect(); }
        // `JSON.ReadWrite(dict, "ReloadScheme", ref int)`: `Convert.ToInt32`; `ReadWrite(ref bool)`: a `(bool)` cast (a non-bool is
        // an InvalidCastException, logged, the default kept)
        if let Some(n) = d.get("ReloadScheme").and_then(crate::weapon::convert_to_int32) { self.reload_scheme = n; }
        if let Some(b) = d.get("legendaryKill").and_then(|b| b.as_bool()) { self.legendary_kill = b; }
        if let Some(x) = d.get("beaconExp").and_then(crate::weapon::convert_to_single) { self.beacon_exp = x; }
        if let Some(b) = d.get("DisableHardcoreFriendlyFire").and_then(|b| b.as_bool()) { self.disable_hardcore_friendly_fire = b; }
        if let Some(a) = d.get("masteringTable").and_then(|a| a.as_array()) { self.mastering_table = a.iter().filter_map(crate::weapon::convert_to_int32).collect(); }
        if let Some(n) = d.get("expForMp").and_then(crate::weapon::convert_to_int32) { self.mastering_exp_to_next_point = n; }
        // `CVars.Convert(dict, isWrite)` (Globals.cs:739)
        for e in self.cvars.convert(d) { eprintln!("[globals] {e}"); }
        for e in crate::cvars::fixed_cvar_overrides(d) { eprintln!("[globals] not applied: {e}"); }
        self.raw = d.clone();
        Ok(())
    }

    /// `ParseMaps(dataMaps.Data)` (`GlobalData` key "maps"); `Map.Read`: `name`, then the `Modes` object, `ParseMode` per mode
    pub fn read_maps(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("maps json: {e}"))?;
        let arr = v.get("maps").or_else(|| v.get("data").and_then(|d| d.get("maps"))).and_then(|m| m.as_array()).ok_or("maps: no \"maps\" array")?;
        self.maps = arr.iter().map(|m| {
            let name = m.get("name").map(text_of).unwrap_or_default();
            let mut modes = Vec::new();
            if let Some(md) = m.get("Modes") {
                for (id, key) in [(MODE_DEATHMATCH, "Deathmatch"), (MODE_TARGET_DESIGNATION, "TargetDesignation"), (MODE_TEAM_ELIMINATION, "TeamElimination"), (MODE_TACTICAL_CONQUEST, "TacticalConquest")] {
                    if let Some(x) = md.get(key) { if !x.is_null() { modes.push((id, x.clone())); } }
                }
            }
            MapInfo { name, modes }
        }).collect();
        Ok(())
    }

    /// `GlobalData<Dictionary<string, object>[]>(.., "weapons")`: the `weapons` member of the answer (`{"result":0,"data":{..}}`
    /// wrapped or not)
    pub fn read_weapons(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("weapons json: {e}"))?;
        let arr = v.get("weapons").or_else(|| v.get("data").and_then(|d| d.get("weapons"))).and_then(|m| m.as_array()).ok_or("weapons: no \"weapons\" array")?;
        self.weapons = arr.clone();
        self.build_weapon_meta();
        Ok(())
    }

    /// `UserInfo.getLevel(exp)` (UserInfo.cs:673)
    pub fn get_level(&self, exp: f32) -> i32 {
        for (i, t) in self.exp_table.iter().enumerate() { if exp < *t as f32 { return i as i32 - 1; } }
        self.exp_table.len() as i32 - 1
    }
    pub fn new() -> Self {
        Self { bad_ping: crate::cvars::BAD_PING_DEFAULT, mastering_exp_to_next_point: 10000, beacon_exp: 30.0, profile_not_loaded: "Профиль не загружен".into(),
               suite: "НАБОР".into(), clans_default_message: "Кликните для редактирования сообщения".into(), ..Default::default() }
    }

    /// the language strings `UserInfo` starts with (BaseLanguage.cs / ENGLang.cs)
    pub fn set_language(&mut self, lang: crate::lang::Lang) {
        let en = lang == crate::lang::Lang::En;
        self.profile_not_loaded = if en { "Profile load failed" } else { "Профиль не загружен" }.into();
        self.suite = if en { "KIT" } else { "НАБОР" }.into();
        self.clans_default_message = if en { "Click to edit" } else { "Кликните для редактирования сообщения" }.into();
    }

    /// `weaponsStates[i].CurrentWeapon.weaponUseType` (an index past the table is an IndexOutOfRangeException)
    pub fn weapon_use_type(&self, i: i32) -> Result<i32, String> {
        usize::try_from(i).ok().and_then(|i| self.weapon_meta.get(i)).map(|m| m.weapon_use_type).ok_or_else(|| "IndexOutOfRangeException".into())
    }

    /// the `{"result":0,"data":{key: ..}}` / `{key: ..}` member of a table answer
    fn member<'a>(v: &'a Value, key: &str) -> Option<&'a Value> { v.get(key).or_else(|| v.get("data").and_then(|d| d.get(key))) }

    /// `GlobalData<Dictionary<string, object>[]>(.., "skills")` + `new SkillInfo(dict, k)` (SkillInfo.cs: `type`, `class` by `Enum.Parse`,
    /// `SP` as `Int`)
    pub fn read_skills(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("skills json: {e}"))?;
        let arr = Self::member(&v, "skills").and_then(|m| m.as_array()).ok_or("skills: no \"skills\" array")?;
        self.skills = arr.iter().map(|d| {
            let mut type_ = 0; let mut class_type = crate::enums::weapon_specific::none; let mut sp = 0;
            if let Some(t) = d.get("type") { if let Some(x) = crate::enums::skills::parse(&text_of(t)) { type_ = x; } }
            if let Some(t) = d.get("class") { if let Some(x) = crate::enums::weapon_specific::parse(&text_of(t)) { class_type = x; } }
            if let Some(n) = d.get("SP").and_then(|n| n.as_i64()) { sp = n as i32; }
            crate::userinfo::SkillDef { type_, class_type, sp, raw: d.clone() }
        }).collect();
        Ok(())
    }
    pub fn read_clan_skills(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("clan skills json: {e}"))?;
        self.clan_skills = Self::member(&v, "clan_skills").and_then(|m| m.as_array()).ok_or("clan skills: no \"clan_skills\" array")?.clone();
        Ok(())
    }
    pub fn read_achievements(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("achievements json: {e}"))?;
        self.achievements = Self::member(&v, "achievements").and_then(|m| m.as_array()).ok_or("achievements: no \"achievements\" array")?.clone();
        self.achievement_defs = self.achievements.iter().map(|a| crate::progress::AchievementDef::read(a).0).collect();
        Ok(())
    }
    pub fn read_tasks(&mut self, text: &str) -> Result<(), String> {
        let v: Value = serde_json::from_str(text).map_err(|e| format!("tasks json: {e}"))?;
        self.contracts = Some(Self::member(&v, "tasks").ok_or("tasks: no \"tasks\" object")?.clone());
        self.contract_defs = crate::progress::read_contracts(self.contracts.as_ref().unwrap())?.0;
        Ok(())
    }

    /// `weapon_meta` from `weapons`: `LoadTable`'s `type`, `weaponUseType`, `isPremium`, `skillReq`, `durability` and `wtask.Read(dict["Wtask"])` (`count` only
    /// for an `AchievementType.kill` task, the default type)
    pub fn build_weapon_meta(&mut self) {
        self.weapon_meta = self.weapons.iter().map(|w| {
            let mut m = WeaponMeta { type_: 0, weapon_use_type: crate::enums::weapon_use_type::none, is_premium: false, skill_req: -1, durability: 0, wtask_count: 0, wtask: Default::default(), armory_block: 0, force_enable_wtask: false };
            if let Some(x) = w.get("skillReq").and_then(crate::weapon::convert_to_int32) { m.skill_req = x - 1; }
            if let Some(x) = w.get("durability").and_then(crate::weapon::convert_to_int32) { m.durability = x; }
            if let Some(b) = w.get("block").and_then(crate::weapon::convert_to_int32) { m.armory_block = b; }
            if let Some(b) = w.get("forceEnableWtask").and_then(|b| b.as_bool()) { m.force_enable_wtask = b; }
            if let Some(serde_json::Value::Object(o)) = w.get("Wtask") { m.wtask = crate::progress::Wtask::read(o).0; }
            if let Some(t) = w.get("type") { if let Some(x) = crate::enums::weapons::parse(&text_of(t)) { m.type_ = x; } }
            if let Some(t) = w.get("weaponUseType") { if let Some(x) = crate::enums::weapon_use_type::parse(&text_of(t)) { m.weapon_use_type = x; } }
            if let Some(b) = w.get("isPremium").and_then(|b| b.as_bool()) { m.is_premium = b; }
            if let Some(wt) = w.get("Wtask") {
                let ty = wt.get("type").and_then(|t| crate::enums2::achievement_type::parse(&text_of(t))).unwrap_or(crate::enums2::achievement_type::kill);
                if ty == crate::enums2::achievement_type::kill { if let Some(c) = wt.get("count").and_then(crate::weapon::convert_to_int32) { m.wtask_count = c; } }
            }
            m
        }).collect();
    }
}
