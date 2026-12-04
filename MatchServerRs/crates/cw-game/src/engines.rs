//! `WtasksEngine` (WtasksEngine.cs), `AchievementsEngine` (AchievementsEngine.cs), `ContractsEngine` (ContractsEngine.cs) and the
//! `ServerNetPlayer.RaiseWtask` / `RaiseAchievement` / `RaiseContract` they report through (ServerNetPlayer.cs:1007-1028).
//! An `Err` is an exception thrown outside the engines' own `try` blocks (the contract list built from `easy[CurrentEasyIndex]`,
//! `weaponsStates[(int)type]`): it leaves the caller the way the C#'s does.
use crate::enums2::{achievement_type, contract_task_type as ctt, contract_type};
use crate::lang::Str;
use crate::player::PlayerKey;
use crate::progress::{ArmoryWeapon, KillWeapon};
use crate::world::{BackendApi, World};
use cw_net::Transport;
use cw_wire::Arg;

const IOOR: &str = "IndexOutOfRangeException: Index was outside the bounds of the array.";
const NRE: &str = "NullReferenceException: Object reference not set to an instance of an object.";

impl<T: Transport, B: BackendApi> World<T, B> {
    // ================================================================== ServerNetPlayer.Raise*
    pub(crate) fn raise_wtask(&mut self, k: PlayerKey, index: i32, count: i32, farm: bool) {
        self.to_client(k, "RaiseWtaskFromServer", vec![Arg::Int(index), Arg::Int(count), Arg::Bool(farm)]);
    }
    pub(crate) fn raise_achievement(&mut self, k: PlayerKey, index: usize, count: i32, money: i32, farm: bool) {
        if money >= 0 { if let Some(st) = self.players[k].stats.as_mut() { st.achiv_cr += money; } }
        self.to_client(k, "RaiseAchievementFromServer", vec![Arg::Int(index as i32), Arg::Int(count), Arg::Bool(farm)]);
        let Some(def) = self.globals.achievement_defs.get(index) else { return };
        if count == def.count {
            let msg = format!("{} {}", self.lang.s(Str::PlayerGainedAchivment), def.name.to_lowercase());
            let nick = self.players[k].player_info.nick.clone();
            self.event_message(&nick, crate::ammo::CHAT_GAMEFLOW, &msg);
        }
    }
    pub(crate) fn raise_contract(&mut self, k: PlayerKey, difficulty: i32, count: i32, farm: bool) {
        self.to_client(k, "RaiseContractFromServer", vec![Arg::Int(difficulty), Arg::Int(count), Arg::Bool(farm)]);
    }

    /// `player.Ammo.CurrentWeapon` as the engines read it
    pub(crate) fn kill_weapon(&self, k: PlayerKey) -> Option<KillWeapon> {
        let s = self.slot_of(k)?;
        let w = self.player_pool.items[s].ammo.current_weapon()?;
        let w = &self.weapon_pool.items[w];
        Some(KillWeapon { weapon_specific: w.weapon_specific, type_: w.type_, optic: w.optic(), ltp: w.ltp(), kolimator: w.kolimator(), grip: w.grip(), ss: w.ss(), compensator: w.compensator(), slug: w.slug() })
    }

    /// `BaseServerGame.Top1InMatch()`: the first of the most points (`serverNetPlayers[0]` when no one has more)
    pub(crate) fn top1_in_match(&self) -> Option<PlayerKey> {
        let list = &self.game.as_ref()?.server_net_players;
        let mut best = *list.first()?;
        for &k in list { if self.players[k].points() > self.players[best].points() { best = k; } }
        Some(best)
    }
    /// `TopNMinus1InMatch()`
    pub(crate) fn top_n_minus1_in_match(&self) -> Option<PlayerKey> {
        let list = &self.game.as_ref()?.server_net_players;
        let mut worst = *list.first()?;
        for &k in list { if !self.players[k].is_spectactor() && self.players[k].points() < self.players[worst].points() { worst = k; } }
        Some(worst)
    }

    // ================================================================== WtasksEngine
    /// `WtasksEngine.Kill(iKiller, beef, killType, difficult, atDeath, lastClip, weaponType, farmDetected)`
    #[allow(clippy::too_many_arguments)]
    pub(crate) fn wtasks_kill(&mut self, k: PlayerKey, beef: i32, kill_type: i32, difficult: i32, at_death: bool, last_clip: bool, weapon_type: i32, farm: bool) -> Result<(), String> {
        let s = self.slot_of(k).ok_or(NRE)?;
        let w = self.player_pool.items[s].ammo.current_weapon().ok_or(NRE)?;
        let (wt, premium) = { let w = &self.weapon_pool.items[w]; (w.type_, w.is_premium) };
        let meta = self.globals.weapon_meta.iter().find(|m| m.type_ == wt).cloned().ok_or(IOOR)?;
        let mult = self.players[k].wtask_mult;
        let ui = self.players[k].user_info.as_mut().ok_or(NRE)?;
        let st = ui.weapons_states.as_mut().ok_or(NRE)?.get_mut(wt as usize).ok_or(IOOR)?.as_mut().ok_or(NRE)?;
        let unlocked = st.wtask_current >= meta.wtask_count as f32 || st.wtask_current == -77.0;
        if (premium && !meta.force_enable_wtask) || unlocked || !meta.wtask.kill(beef, kill_type, difficult, at_death, last_clip, weapon_type) { return Ok(()); }
        if !farm {
            let mut i = 0;
            while (i as f32) < mult {
                st.wtask_current += 1.0;
                if st.wtask_current == meta.wtask_count as f32 { break; }
                i += 1;
            }
        }
        let cur = st.wtask_current as i32;
        self.raise_wtask(k, wt, cur, farm);
        Ok(())
    }

    // ================================================================== AchievementsEngine
    fn ach_mult(&self, k: PlayerKey) -> f32 { self.players[k].achievements_mult }
    fn ach_cur(&mut self, k: PlayerKey, i: usize) -> Result<&mut i32, String> {
        self.players[k].user_info.as_mut().ok_or(NRE)?.achievements_current.get_mut(i).ok_or_else(|| IOOR.to_string())
    }

    /// `AchievementsEngine.Kill(player, target, achivTarget, killType, difficult, weaponNature, atDeath, lastClip, farmDetected)`
    #[allow(clippy::too_many_arguments)]
    pub(crate) fn achievements_kill(&mut self, k: PlayerKey, t: PlayerKey, beef: i32, kill_type: i32, difficult: i32, nature: i32, at_death: bool, last_clip: bool, farm: bool) {
        if self.players[k].is_dead_or_spectactor() || self.players[t].is_dead_or_spectactor() { return; }
        let (kw, tw) = (self.kill_weapon(k), self.kill_weapon(t));
        let mult = self.ach_mult(k);
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            if def.type_ != achievement_type::kill { continue; }
            let (count, prize) = (def.count, def.prize);
            let hit = def.kill(nature, kw.as_ref(), tw.as_ref(), beef, kill_type, difficult, at_death, last_clip);
            let cur = match self.ach_cur(k, i) { Ok(c) => c, Err(e) => { self.print(format!("[cw] exception: {e}")); break; } };
            if *cur >= count || !hit { continue; }
            if !farm {
                *cur = ((*cur as f32 + mult) as i32).min(count);
                let c = *cur;
                self.raise_achievement(k, i, c, if c == count { prize } else { 0 }, false);
            } else {
                let c = *cur;
                self.raise_achievement(k, i, c, 0, true);
            }
        }
    }

    /// `AchievementsEngine.MatchResult(player, mode, matchResult, noDeaths)`: the C#'s `break` once a counter completes comes
    /// before its prize check, so completing one here never pays (and ends the loop)
    pub(crate) fn achievements_match_result(&mut self, k: PlayerKey, mode: i32, match_result: i32, no_deaths: bool) -> Result<(), String> {
        let mult = self.ach_mult(k);
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            let (ty, count, prize, hit) = (def.type_, def.count, def.prize, def.match_result(mode, match_result, no_deaths));
            let cur = self.ach_cur(k, i)?;
            if ty == achievement_type::matchResult && *cur < count && hit {
                *cur = ((*cur as f32 + mult) as i32).min(count);
                if *cur > count { *cur = count; }
                if *cur == count { break; }
                let c = *cur;
                self.raise_achievement(k, i, c, if c == count { prize } else { 0 }, false);
            }
        }
        Ok(())
    }

    /// `OverviewInfo.wtaskOpenedCount`
    pub(crate) fn wtask_opened_count(&self, k: PlayerKey) -> i32 {
        let Some(ws) = self.players[k].user_info.as_ref().and_then(|u| u.weapons_states.as_ref()) else { return 0 };
        ws.iter().enumerate().filter(|(i, w)| {
            let Some(w) = w else { return false };
            let c = self.globals.weapon_meta.get(*i).map(|m| m.wtask_count).unwrap_or(0);
            w.wtask_current >= c as f32 || w.wtask_current == -77.0
        }).count() as i32
    }

    /// `AchievementsEngine.WtaskComplete(player)`
    pub(crate) fn achievements_wtask_complete(&mut self, k: PlayerKey) -> Result<(), String> {
        let opened = self.wtask_opened_count(k);
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            let (ty, count, prize, hit) = (def.type_, def.count, def.prize, def.wtask_complete(opened));
            let cur = self.ach_cur(k, i)?;
            if ty == achievement_type::wtaskComplete && *cur < count && hit {
                *cur = count;
                self.raise_achievement(k, i, count, prize, false);
            }
        }
        Ok(())
    }

    /// `AchievementsEngine.ArmoryUnlock(player)`: `(WeaponBlockUnlocked)(currentLevel / 10)`; the C#'s `break` comes before the
    /// prize check as in `MatchResult`
    pub(crate) fn achievements_armory_unlock(&mut self, k: PlayerKey) -> Result<(), String> {
        let ui = self.players[k].user_info.as_ref().ok_or(NRE)?;
        let block = ui.current_level(&self.globals) / 10;
        let ws: Vec<ArmoryWeapon> = ui.weapons_states.as_ref().ok_or(NRE)?.iter().enumerate().map(|(i, w)| {
            let m = self.globals.weapon_meta.get(i);
            ArmoryWeapon { armory_block: m.map(|m| m.armory_block).unwrap_or(0), weapon_use_type: m.map(|m| m.weapon_use_type).unwrap_or(crate::enums::weapon_use_type::none), unlocked: w.as_ref().map(|w| w.unlocked).unwrap_or(false) }
        }).collect();
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            let (ty, count, prize) = (def.type_, def.count, def.prize);
            let pass = ty == achievement_type::armoryUnlock && def.armory_unlock(block, &ws);
            let cur = self.ach_cur(k, i)?;
            if pass && *cur < count {
                *cur += 1;
                if *cur == count { break; }
                let c = *cur;
                self.raise_achievement(k, i, count, if c == count { prize } else { 0 }, false);
            }
        }
        Ok(())
    }

    /// `AchievementsEngine.OnlineTime(player, totalSeconds)`
    pub(crate) fn achievements_online_time(&mut self, k: PlayerKey, secs: i32) -> Result<(), String> {
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            let (ty, count, prize, hit) = (def.type_, def.count, def.prize, def.online_time(secs));
            let cur = self.ach_cur(k, i)?;
            if ty == achievement_type::onlineTime && *cur < count && hit {
                *cur = count;
                self.raise_achievement(k, i, count, prize, false);
            }
        }
        Ok(())
    }

    /// `AchievementsEngine.SonarDetect(player)`
    pub(crate) fn achievements_sonar_detect(&mut self, k: PlayerKey) -> Result<(), String> {
        let mult = self.ach_mult(k);
        for i in 0..self.globals.achievement_defs.len() {
            let def = &self.globals.achievement_defs[i];
            if def.type_ != achievement_type::sonarDetection { continue; }
            let (count, prize) = (def.count, def.prize);
            let cur = self.ach_cur(k, i)?;
            if *cur < count {
                *cur = ((*cur as f32 + mult) as i32).min(count);
                if *cur > count { *cur = count; }
                let c = *cur;
                self.raise_achievement(k, i, c, if c == count { prize } else { 0 }, false);
            }
        }
        Ok(())
    }

    // ================================================================== ContractsEngine
    /// the three current contracts (`easy[CurrentEasyIndex]`, ...): an index out of range throws
    fn current_contracts(&self, k: PlayerKey) -> Result<[crate::progress::ContractDef; 3], String> {
        let cs = self.players[k].user_info.as_ref().ok_or(NRE)?.contracts_info.as_ref().ok_or(NRE)?;
        let d = &self.globals.contract_defs;
        let get = |a: &Vec<crate::progress::ContractDef>, i: i32| usize::try_from(i).ok().and_then(|i| a.get(i)).cloned().ok_or_else(|| IOOR.to_string());
        Ok([get(&d[0], cs.easy_index)?, get(&d[1], cs.normal_index)?, get(&d[2], cs.hard_index)?])
    }
    fn contracts_mut(&mut self, k: PlayerKey) -> Option<&mut crate::userinfo::ContractsState> { self.players[k].user_info.as_mut()?.contracts_info.as_mut() }
    fn current_count(&self, k: PlayerKey, i: i32) -> i32 { self.players[k].user_info.as_ref().and_then(|u| u.contracts_info.as_ref()).map(|c| c.current_count(i)).unwrap_or(0) }
    /// `!Peer.HardcoreMode && player.UserInfo.skillsInfos[139].Unlocked`
    fn contract_double(&self, k: PlayerKey) -> bool { !self.info.hardcore && self.ui_skill(k, 139) }

    /// `ContractsEngine.Kill(player, target, achivTarget, killType, difficult, weaponNature, map, mode, farmDetected)`
    #[allow(clippy::too_many_arguments)]
    pub(crate) fn contracts_kill(&mut self, k: PlayerKey, t: PlayerKey, kill_type: i32, difficult: i32, nature: i32, map: i32, mode: i32, farm: bool) -> Result<(), String> {
        if farm || (self.info.hardcore && self.is_team(k, t)) { return Ok(()); }
        let list = self.current_contracts(k)?;
        let killer_type = if self.players[k].is_alive() { self.kill_weapon(k).map(|w| w.type_) } else { None };
        let victim_lvl = self.players[t].player_info.level;
        let victim_class = self.players[t].user_info.as_ref().map(|u| u.player_class).unwrap_or(0);
        for (i, c) in list.iter().enumerate() {
            if c.task_type != contract_type::Kill { continue; }
            if self.current_count(k, i as i32) < c.task_counter && c.kill(nature, killer_type, kill_type, difficult, map, mode, victim_lvl, victim_class) {
                self.increase_contract_counter(k, c, false, false);
            }
        }
        Ok(())
    }

    /// `ContractsEngine.DisarmExplode(player, map, action)` (`disarm`: true for `BeaconAction.disarm`)
    pub(crate) fn contracts_disarm_explode(&mut self, k: PlayerKey, map: i32, disarm: bool) -> Result<(), String> {
        let list = self.current_contracts(k)?;
        for (i, c) in list.iter().enumerate() {
            if !((c.task_type == contract_type::Disarm && disarm) || (c.task_type == contract_type::Explode && !disarm)) { continue; }
            if self.current_count(k, i as i32) < c.task_counter && c.disarm_explode(map) { self.increase_contract_counter(k, c, false, false); }
        }
        Ok(())
    }

    /// `ContractsEngine.MatchResult(player, mode, matchResult, map)`
    pub(crate) fn contracts_match_result(&mut self, k: PlayerKey, mode: i32, match_result: i32, map: i32) -> Result<(), String> {
        let list = self.current_contracts(k)?;
        let team = self.is_team_game();
        for (i, c) in list.iter().enumerate() {
            if c.task_type == contract_type::WinMatch && self.current_count(k, i as i32) < c.task_counter && c.match_result(mode, match_result, map, team) {
                let xp = c.task_type == contract_type::ExpMatch || c.task_type == contract_type::EarnExp;
                self.increase_contract_counter(k, c, xp, c.task_type == contract_type::ExpMatch);
            }
        }
        Ok(())
    }

    /// `ContractsEngine.ClearPointsAtEarnExpMatch(player)` (its own try: exceptions are logged)
    pub(crate) fn contracts_clear_points_at_earn_exp_match(&mut self, k: PlayerKey) {
        let d = self.globals.contract_defs.clone();
        let Some(cs) = self.contracts_mut(k) else { return };
        let idx = [cs.easy_index, cs.normal_index, cs.hard_index];
        for j in 0..3 {
            let Ok(i) = usize::try_from(idx[j]) else { continue };
            if let Some(c) = d[j].get(i) {
                let cnt = match j { 0 => &mut cs.easy_counter, 1 => &mut cs.normal_counter, _ => &mut cs.hard_counter };
                if c.task_type == contract_type::ExpMatch && c.task_counter > *cnt { *cnt = 0; }
            }
        }
    }

    /// `ContractsEngine.OnEarnExpShowAtMatchEnd(player)`
    pub(crate) fn contracts_on_earn_exp_show_at_match_end(&mut self, k: PlayerKey) -> Result<(), String> {
        let list = self.current_contracts(k)?;
        for (j, c) in list.iter().enumerate() {
            let cnt = self.current_count(k, j as i32);
            if c.task_type == contract_type::ExpMatch && c.task_counter > cnt { self.raise_contract(k, j as i32, cnt, false); }
        }
        Ok(())
    }

    /// `ContractsEngine.OnEarnExp(player, mode, perKillExp, obtainedExp, map)`
    pub(crate) fn contracts_on_earn_exp(&mut self, k: PlayerKey, mode: i32, mut per_kill: i32, mut obtained: i32, map: i32) -> Result<(), String> {
        if per_kill <= 0 { return Ok(()); }
        if self.contract_double(k) { per_kill *= 2; obtained *= 2; }
        let list = self.current_contracts(k)?;
        for c in &list { self.rise_on_earn_exp(k, c, mode, per_kill, obtained, map); }
        Ok(())
    }

    fn rise_on_earn_exp(&mut self, k: PlayerKey, c: &crate::progress::ContractDef, mode: i32, per_kill: i32, obtained: i32, map: i32) {
        use crate::enums2::{game_mode, maps};
        if (c.game_mode != mode && c.game_mode != game_mode::any) || (c.task_type != contract_type::EarnExp && c.task_type != contract_type::ExpMatch)
            || (map != c.map && c.map != maps::none) || (c.map != maps::none && c.map != maps::all && map != c.map) { return; }
        let Some(cs) = self.contracts_mut(k) else { return };
        let mut num = 0;
        for (diff, cnt) in [(ctt::EasyTask, &mut cs.easy_counter), (ctt::NormalTask, &mut cs.normal_counter), (ctt::HardTask, &mut cs.hard_counter)] {
            if c.diffclty != diff { continue; }
            if c.task_counter == *cnt { return; }
            if c.task_type != contract_type::ExpMatch { num = *cnt; *cnt += per_kill; } else { *cnt = 0; }
        }
        num += if c.task_type == contract_type::ExpMatch { obtained } else { per_kill };
        if num >= c.task_counter {
            num = c.task_counter;
            if c.diffclty == ctt::EasyTask { cs.easy_counter = c.task_counter; }
            if c.diffclty == ctt::NormalTask { cs.normal_counter = c.task_counter; }
            if c.diffclty == ctt::HardTask { cs.hard_counter = c.task_counter; }
        }
        if (per_kill > 0 || obtained > 0) && c.task_counter >= num { self.raise_contract(k, c.diffclty, num, false); }
    }

    /// `ContractsEngine.IncreaseContractCounter(contract, player, useXP, matchOnly)`: the cap is the current contract of the
    /// difficulty (`easy[CurrentEasyIndex]`, `CurrentNormal`, `hard[CurrentHardIndex]`), the one `contract` came from
    fn increase_contract_counter(&mut self, k: PlayerKey, c: &crate::progress::ContractDef, use_xp: bool, match_only: bool) {
        let mut num = if use_xp { self.players[k].points() } else { 1 };
        if self.contract_double(k) { num *= 2; }
        let Some(cs) = self.contracts_mut(k) else { return };
        let cnt = match c.diffclty { ctt::EasyTask => &mut cs.easy_counter, ctt::NormalTask => &mut cs.normal_counter, ctt::HardTask => &mut cs.hard_counter, _ => return };
        let n = (*cnt + num).min(c.task_counter);
        *cnt = n;
        if !match_only || n == c.task_counter { self.raise_contract(k, c.diffclty, n, false); }
    }
}
