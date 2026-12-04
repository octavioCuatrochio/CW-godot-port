//! The progression tables' definitions and their match checks: `Wtask` (Wtask.cs), `AchievementInfo` (AchievementInfo.cs, the
//! table half: the profile keeps only `current`, in `UserInfo.achievements_current`) and `ContractInfo` (ContractInfo.cs, built by
//! `ContractsState(Globals.I.contracts)` for every profile: the same arrays for everyone, so they live in `Globals`).
use crate::enums::{player_class, weapon_nature, weapon_specific};
use crate::enums2::{achievement_kill_type as akt, achievement_target as at, achievement_type, contract_task_type, contract_type, game_mode, kill_streak_enum as kse, maps, match_result_info, unlock_classified, weapon_block_unlocked};
use crate::weapon::Reader;
use serde_json::Value;

fn and(f: i32, s: i32) -> bool { (f & s) != 0 }

/// `JSON.ReadWrite(dict, name, ref int[])` from the table: an empty array (`object[]`) is skipped, an array of ints is
/// `(int[])value` (JsonFx types an all-int array `int[]`), anything else an `InvalidCastException` logged by name
fn read_int_arr(r: &mut Reader, name: &str, f: &mut Option<Vec<i32>>) {
    let Some(v) = r.d.get(name) else { return };
    match v {
        Value::Array(a) if a.is_empty() => {}
        Value::Array(a) => {
            let ints: Option<Vec<i32>> = a.iter().map(|x| x.as_i64().filter(|n| i32::try_from(*n).is_ok()).map(|n| n as i32)).collect();
            match ints { Some(c) => crate::convert::adjust_struct(f, &c), None => r.errors.push(format!("Object Name: {name}")) }
        }
        _ => r.errors.push(format!("Object Name: {name}")),
    }
}

// ================================================================================================ Wtask
/// `Wtask` (Wtask.cs): read by `BaseWeapon.LoadTable` from `dict["Wtask"]`
#[derive(Clone, Debug)]
pub struct Wtask {
    pub count: i32,
    pub type_: i32,
    beef: i32,
    kill_type: i32,
    difficult: i32,
    weapon_type: i32,
    at_death: bool,
    last_clip: bool,
}
impl Default for Wtask {
    fn default() -> Self { Self { count: 0, type_: achievement_type::kill, beef: at::any, kill_type: akt::kill, difficult: kse::none, weapon_type: weapon_specific::none, at_death: false, last_clip: false } }
}
impl Wtask {
    /// `Convert(dict, isWrite: false)`
    pub fn read(d: &serde_json::Map<String, Value>) -> (Self, Vec<String>) {
        let mut w = Self::default();
        let mut r = Reader { d, errors: Vec::new() };
        r.enum_("type", &mut w.type_, achievement_type::parse);
        if w.type_ == achievement_type::kill {
            r.int("count", &mut w.count);
            r.enum_("beef", &mut w.beef, at::parse);
            r.enum_("killType", &mut w.kill_type, akt::parse);
            r.enum_("difficult", &mut w.difficult, kse::parse);
            r.enum_("weaponType", &mut w.weapon_type, weapon_specific::parse);
            r.bool("atDeath", &mut w.at_death);
            r.bool("lastClip", &mut w.last_clip);
        }
        (w, r.errors)
    }
    /// `Kill(iBeef, iKillType, iDifficult, iAtDeath, iLastClip, iWeaponType)`
    pub fn kill(&self, i_beef: i32, i_kill_type: i32, i_difficult: i32, i_at_death: bool, i_last_clip: bool, i_weapon_type: i32) -> bool {
        if self.beef != at::any && !and(self.beef, i_beef) { return false; }
        if self.kill_type != akt::kill && !and(self.kill_type, i_kill_type) { return false; }
        if self.difficult != kse::none && !and(self.difficult, i_difficult) { return false; }
        if self.at_death && !i_at_death { return false; }
        if self.last_clip && !i_last_clip { return false; }
        if self.weapon_type != weapon_specific::none && !and(self.weapon_type, i_weapon_type) { return false; }
        true
    }
}

// ================================================================================================ AchievementInfo
/// What `AchievementInfo.Kill` reads from a weapon (`BaseWeapon.weaponSpecific`, `type`, and the mod getters' non-modable branch:
/// the server's weapons are never modable, `Utility.IsModableWeapon` reads the GUI weapon's `unlockBySkill`)
#[derive(Clone, Copy, Debug, Default)]
pub struct KillWeapon { pub weapon_specific: i32, pub type_: i32, pub optic: bool, pub ltp: bool, pub kolimator: bool, pub grip: bool, pub ss: bool, pub compensator: bool, pub slug: bool }

/// The definition half of `AchievementInfo` (constructor `AchievementInfo(dict, index)`)
#[derive(Clone, Debug)]
pub struct AchievementDef {
    pub type_: i32,
    pub count: i32,
    pub prize: i32,
    target: i32,
    kill_type: i32,
    pub difficult: i32,
    weapon_specific: i32,
    pub weapon_nature: i32,
    weapons_id: Option<Vec<i32>>,
    has_optic: bool, has_ltp: bool, has_kolimator: bool, has_grip: bool, has_ss: bool, has_compensator: bool, has_slug: bool,
    enemy_weapon_specific: i32,
    at_death: bool,
    last_clip: bool,
    mode: i32,
    match_result: i32,
    no_deaths: bool,
    block: i32,
    classifier: i32,
    pub name: String,
}
impl Default for AchievementDef {
    fn default() -> Self {
        Self {
            type_: achievement_type::kill, count: 1, prize: 0, target: at::any, kill_type: akt::kill, difficult: kse::none, weapon_specific: weapon_specific::none,
            weapon_nature: weapon_nature::none, weapons_id: None, has_optic: false, has_ltp: false, has_kolimator: false, has_grip: false, has_ss: false,
            has_compensator: false, has_slug: false, enemy_weapon_specific: weapon_specific::none, at_death: false, last_clip: false, mode: game_mode::none,
            match_result: match_result_info::none, no_deaths: false, block: weapon_block_unlocked::none, classifier: unlock_classified::none, name: String::new(),
        }
    }
}

/// `info.weaponsStates[i]` as `ArmoryUnlock` reads it: the GUI weapon's `armoryBlock` / `weaponUseType`, and `Unlocked`
#[derive(Clone, Copy, Debug)]
pub struct ArmoryWeapon { pub armory_block: i32, pub weapon_use_type: i32, pub unlocked: bool }

impl AchievementDef {
    pub fn read(v: &Value) -> (Self, Vec<String>) {
        let mut a = Self::default();
        let Some(d) = v.as_object() else { return (a, vec!["InvalidCastException: achievements item".into()]) };
        let mut r = Reader { d, errors: Vec::new() };
        r.enum_("type", &mut a.type_, achievement_type::parse);
        r.int("prize", &mut a.prize);
        if a.type_ == achievement_type::kill {
            r.enum_("target", &mut a.target, at::parse);
            r.enum_("killType", &mut a.kill_type, akt::parse);
            r.enum_("difficult", &mut a.difficult, kse::parse);
            r.enum_("weaponType", &mut a.weapon_specific, weapon_specific::parse);
            r.enum_("weaponNature", &mut a.weapon_nature, weapon_nature::parse);
            read_int_arr(&mut r, "weaponsId", &mut a.weapons_id);
            r.bool("hasOptic", &mut a.has_optic);
            r.bool("hasLTP", &mut a.has_ltp);
            r.bool("hasKolimator", &mut a.has_kolimator);
            r.bool("hasGrip", &mut a.has_grip);
            r.bool("hasSS", &mut a.has_ss);
            r.bool("hasCompensator", &mut a.has_compensator);
            r.bool("hasSlug", &mut a.has_slug);
            r.enum_("enemyWeaponType", &mut a.enemy_weapon_specific, weapon_specific::parse);
            r.bool("atDeath", &mut a.at_death);
            r.bool("lastClip", &mut a.last_clip);
            r.int("count", &mut a.count);
        } else if a.type_ == achievement_type::matchResult {
            r.enum_("GameMode", &mut a.mode, game_mode::parse);
            r.enum_("MatchResultInfo", &mut a.match_result, match_result_info::parse);
            r.int("count", &mut a.count);
        } else if a.type_ == achievement_type::wtaskComplete || a.type_ == achievement_type::sonarDetection {
            r.int("count", &mut a.count);
        } else if a.type_ == achievement_type::armoryUnlock {
            r.enum_("WeaponBlockUnlocked", &mut a.block, weapon_block_unlocked::parse);
            r.enum_("UnlockClassified", &mut a.classifier, unlock_classified::parse);
            r.int("count", &mut a.count);
        } else if a.type_ == achievement_type::onlineTime {
            r.int("timeNeeded_Seconds", &mut a.count);
        }
        if let Some(Value::String(n)) = d.get("name") { a.name = n.clone(); }
        (a, r.errors)
    }

    /// `Kill(weaponNature, killerWeapon, iEnemyWeapon, iBeef, iKillType, iDifficult, iAtDeath, iLastClip)`
    #[allow(clippy::too_many_arguments)]
    pub fn kill(&self, nature: i32, killer: Option<&KillWeapon>, enemy: Option<&KillWeapon>, i_beef: i32, i_kill_type: i32, i_difficult: i32, i_at_death: bool, i_last_clip: bool) -> bool {
        let flag = self.weapon_nature == weapon_nature::none || and(self.weapon_nature, nature);
        if nature == weapon_nature::knife && !flag { return false; }
        if nature == weapon_nature::grenade && !flag { return false; }
        if self.weapon_nature != weapon_nature::none && !flag { return false; }
        if let Some(k) = killer {
            if self.weapon_specific != weapon_specific::none && !and(self.weapon_specific, k.weapon_specific) { return false; }
            if let Some(ids) = &self.weapons_id { if !ids.contains(&k.type_) { return false; } }
            if self.has_optic && !k.optic { return false; }
            if self.has_ltp && !k.ltp { return false; }
            if self.has_kolimator && !k.kolimator { return false; }
            if self.has_grip && !k.grip { return false; }
            if self.has_ss && !k.ss { return false; }
            if self.has_compensator && !k.compensator { return false; }
            if self.has_slug && !k.slug { return false; }
        }
        if let Some(e) = enemy { if self.enemy_weapon_specific != weapon_specific::none && !and(self.enemy_weapon_specific, e.weapon_specific) { return false; } }
        if self.target != at::any && !and(self.target, i_beef) { return false; }
        if self.kill_type != akt::kill && !and(self.kill_type, i_kill_type) { return false; }
        if self.difficult != kse::none && !and(self.difficult, i_difficult) { return false; }
        if self.at_death && !i_at_death { return false; }
        if self.last_clip && !i_last_clip { return false; }
        true
    }

    /// `MatchResult(iMode, iMatchResult, iNoDeaths)`
    pub fn match_result(&self, i_mode: i32, i_match_result: i32, i_no_deaths: bool) -> bool {
        if self.mode != game_mode::none && self.mode != i_mode { return false; }
        if self.match_result != match_result_info::none && !and(self.match_result, i_match_result) { return false; }
        !self.no_deaths || i_no_deaths
    }
    /// `WtaskComplete(iWtaskOpenedCount)`
    pub fn wtask_complete(&self, opened: i32) -> bool { self.count == 0 || opened >= self.count }
    /// `OnlineTime(ITimeSeconds)`
    pub fn online_time(&self, secs: i32) -> bool { !(self.count != 0 && secs < self.count) }

    /// `ArmoryUnlock(iBlock, info)`. The C# counts every weapon it passes over (`num2++` runs for each index until a locked one
    /// breaks the loop), so `count != num` compares with the array length when nothing is locked.
    pub fn armory_unlock(&self, i_block: i32, ws: &[ArmoryWeapon]) -> bool {
        if self.block != weapon_block_unlocked::none && i_block < self.block { return false; }
        let blk = self.block;
        let pass = |use_type: i32| -> (bool, i32) {
            let mut n = 0;
            for w in ws {
                if w.armory_block == blk && w.weapon_use_type == use_type && !w.unlocked { return (false, n); }
                n += 1;
            }
            (true, n)
        };
        use crate::enums::weapon_use_type as wut;
        if self.classifier != unlock_classified::none {
            if self.classifier == unlock_classified::pistols {
                let (ok, n) = pass(wut::Secondary);
                if self.count != 0 && self.count != n { return false; }
                if !ok { return false; }
            }
            if self.classifier == unlock_classified::automatic {
                let (ok, n) = pass(wut::Primary);
                if self.count != 0 && self.count != n { return false; }
                if !ok { return false; }
            }
        } else {
            // `int num4 = 0; if (count != 0 && num4 < count) return false;`
            if self.count != 0 && 0 < self.count { return false; }
            let (ok, n) = pass(wut::Secondary);
            if self.count != 0 && self.count != n { return false; }
            if !ok { return false; }
            let (ok, n) = pass(wut::Primary);
            if self.count != 0 && self.count != n { return false; }
            if !ok { return false; }
        }
        true
    }
}

// ================================================================================================ ContractInfo
/// `ContractInfo(dict, name, index)` (the table half; `current` / `task_order` / `contractEndTime` are never read on the server)
#[derive(Clone, Debug)]
pub struct ContractDef {
    pub diffclty: i32,
    pub task_type: i32,
    pub map: i32,
    pub game_mode: i32,
    pub weapon_type: i32,
    pub victim_class: i32,
    pub victim_lvl: i32,
    pub kill_type: i32,
    pub task_counter: i32,
    pub prize_cr: i32,
    pub prize_sp: i32,
    pub prize_gp: i32,
    weapon_id: i32,
    pub id: i32,
    pub imgidx: i32,
    pub task_order: i32,
}
impl Default for ContractDef {
    fn default() -> Self {
        Self {
            diffclty: contract_task_type::EasyTask, task_type: contract_type::Kill, map: maps::none, game_mode: game_mode::none, weapon_type: weapon_nature::any,
            victim_class: weapon_specific::any, victim_lvl: 0, kill_type: kse::none, task_counter: 1, prize_cr: 0, prize_sp: 0, prize_gp: 0, weapon_id: -1, id: 0, imgidx: 0, task_order: 0,
        }
    }
}

impl ContractDef {
    pub fn read(v: &Value) -> (Self, Vec<String>) {
        let mut c = Self::default();
        let Some(d) = v.as_object() else { return (c, vec!["InvalidCastException: contract item".into()]) };
        let mut r = Reader { d, errors: Vec::new() };
        r.int("id", &mut c.id);
        r.enum_("difficulty", &mut c.diffclty, contract_task_type::parse);
        r.int("task_order", &mut c.task_order);
        r.int("task_counter", &mut c.task_counter);
        r.enum_("task_type", &mut c.task_type, contract_type::parse);
        r.enum_("kill_type", &mut c.kill_type, kse::parse);
        r.int("victim_lvl", &mut c.victim_lvl);
        r.enum_("victim_class", &mut c.victim_class, weapon_specific::parse);
        r.enum_("weapon_type", &mut c.weapon_type, weapon_nature::parse);
        r.enum_("game_mode", &mut c.game_mode, game_mode::parse);
        r.int("prize_cr", &mut c.prize_cr);
        r.int("prize_gp", &mut c.prize_gp);
        r.int("prize_sp", &mut c.prize_sp);
        r.int("imgidx", &mut c.imgidx);
        r.int("weapon_id", &mut c.weapon_id);
        r.enum_("task_map", &mut c.map, maps::parse);
        (c, r.errors)
    }

    fn is_same_map(&self, map: i32) -> bool {
        if self.map == maps::old_sawmill { return map == maps::old_sawmill || map == maps::old_sawmill2; }
        if self.map == maps::evac { return map == maps::evac || map == maps::evac2; }
        false
    }

    /// `Kill(weaponNature, player, target, iBeef, iKillType, iDifficult, map, mode, victimLvl, victimClass)`; `killer_type` is
    /// `player.Ammo.CurrentWeapon.type` when the killer is alive
    #[allow(clippy::too_many_arguments)]
    pub fn kill(&self, nature: i32, killer_type: Option<i32>, i_kill_type: i32, i_difficult: i32, map: i32, mode: i32, victim_lvl: i32, victim_class: i32) -> bool {
        // `(KillStreakEnum)(1 << (kill_type - 1))`: C# masks the shift count to 5 bits
        let streak = if self.kill_type != kse::none { 1i32.wrapping_shl(((self.kill_type - 1) & 31) as u32) } else { kse::none };
        if self.map != maps::none && self.map != map && !self.is_same_map(map) { return false; }
        if self.game_mode != game_mode::any && self.game_mode != mode { return false; }
        if self.victim_lvl > victim_lvl { return false; }
        if self.victim_class != weapon_specific::any && translate_player_class(victim_class) != self.victim_class { return false; }
        if self.weapon_type != weapon_nature::any && self.weapon_type != nature { return false; }
        if self.weapon_id != -1 { if let Some(t) = killer_type { if self.weapon_id != t { return false; } } }
        if self.weapon_id != -1 && (nature == weapon_nature::knife || nature == weapon_nature::grenade) { return false; }
        if streak == kse::kill { return true; }
        if streak == kse::headshot && i_kill_type == akt::headshot { return true; }
        if streak == kse::headshot && i_difficult == kse::doubleHeadshot { return true; }
        if streak != kse::kill && !and(streak, i_difficult) { return false; }
        true
    }
    /// `DisarmExplode(map)`
    pub fn disarm_explode(&self, map: i32) -> bool { !(self.map != maps::none && self.map != map && !self.is_same_map(map)) }
    /// `MatchResult(player, mode, matchResult, map)`
    pub fn match_result(&self, mode: i32, match_result: i32, map: i32, team_game: bool) -> bool {
        if self.map != maps::none && self.map != map && !self.is_same_map(map) { return false; }
        if self.game_mode != game_mode::any && self.game_mode != mode { return false; }
        if self.task_type == contract_type::WinMatch {
            if team_game { if !and(match_result, match_result_info::TeamWin) { return false; } }
            else if !and(match_result, match_result_info::FirstPlace) { return false; }
        }
        true
    }
}

/// `Utility.TranslatePlayerClass(PlayerClass) -> int`
pub fn translate_player_class(c: i32) -> i32 {
    match c {
        player_class::careerist => 5,
        player_class::destroyer => 2,
        player_class::gunsmith => 4,
        player_class::scout => 0,
        player_class::sniper => 3,
        player_class::storm_trooper => 1,
        _ => 0,
    }
}

/// `ContractsState(Globals.I.contracts)`: `easy` / `normal` / `hard` from `(Dictionary<string, object>[])dict[name]` (a missing
/// key throws `KeyNotFoundException` out of `UserInfo.Convert`'s `contractsInfo = new ContractsState(...)`)
pub fn read_contracts(v: &Value) -> Result<([Vec<ContractDef>; 3], Vec<String>), String> {
    let mut log = Vec::new();
    let mut arr = |name: &str| -> Result<Vec<ContractDef>, String> {
        let a = v.get(name).ok_or_else(|| format!("KeyNotFoundException: {name}"))?;
        let a = a.as_array().ok_or("InvalidCastException: contracts")?;
        Ok(a.iter().map(|x| { let (c, mut e) = ContractDef::read(x); log.append(&mut e); c }).collect())
    };
    let r = [arr("easy")?, arr("normal")?, arr("hard")?];
    Ok((r, log))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn contract_kill_streak_bits() {
        let (c, _) = ContractDef::read(&serde_json::json!({"task_type": 0, "kill_type": 2, "game_mode": -1, "weapon_type": 0, "victim_class": 0}));
        // kill_type 2 -> 1 << 1 = headshot
        assert!(c.kill(weapon_nature::pistol, Some(1), akt::headshot, kse::none, maps::bay5, game_mode::Deathmatch, 1, player_class::none));
        assert!(!c.kill(weapon_nature::pistol, Some(1), akt::kill, kse::none, maps::bay5, game_mode::Deathmatch, 1, player_class::none));
        let (k, _) = ContractDef::read(&serde_json::json!({"task_type": 0, "kill_type": 1, "game_mode": -1}));
        assert!(k.kill(weapon_nature::knife, None, akt::kill, kse::none, maps::bay5, game_mode::Deathmatch, 1, player_class::none));
    }
    #[test]
    fn wtask_filters() {
        let (w, e) = Wtask::read(serde_json::json!({"type": 0, "count": 30, "killType": 2}).as_object().unwrap());
        assert!(e.is_empty());
        assert_eq!(w.count, 30);
        assert!(w.kill(at::any, akt::headshot, kse::none, false, false, 0));
        assert!(!w.kill(at::any, akt::kill, kse::none, false, false, 0));
    }
}
