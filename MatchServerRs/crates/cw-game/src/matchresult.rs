//! The match result: `MatchResultPlayerData` (MatchResultPlayerData.cs), `MatchResultData` (MatchResultData.cs), the
//! `ServerNetPlayer.matchInfo` / `matchResultData` getters (ServerNetPlayer.cs:121-164), `Stats.StreaksIndexes` /
//! `StreaksArray` (Stats.cs:122-) and `ServerNetPlayer.MatchEnd(data)` (ServerNetPlayer.cs:1190-1243), which sends
//! `MatchEndFromServer(UTF8(ToJSON()))`.
use crate::convert::{Convertible, Cv};
use crate::enums::{cl_skills, skills};
use crate::enums2::{kill_streak_enum as kse, match_result_info as mri};
use crate::jsonfx::{self, Dict, Jv};
use crate::player::PlayerKey;
use crate::userinfo::{ConvCtx, Social, MAIN_SOCIAL_ID};
use crate::world::{BackendApi, World};
use cw_net::Transport;
use cw_wire::Arg;

/// `Mathf.RoundToInt` (Godot: `(int)Math.Round(f)`, midpoints to even)
fn round_to_int(f: f32) -> i32 { f.round_ties_even() as i32 }

#[derive(Clone, Debug, Default)]
pub struct MatchResultPlayerData {
    pub user_id: i32,
    pub social_id: String,
    pub reputation: f32,
    pub nick: String,
    pub nick_color: String,
    pub clan_tag: String,
    pub is_bear: bool,
    pub spectactor: bool,
    pub level: i32,
    pub kill_count: i32,
    pub death_count: i32,
    pub expa: i32,
    pub kd_string: String,
    pub social_info: Option<Social>,
}
impl Convertible for MatchResultPlayerData {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.int(d, "userID", &mut self.user_id);
        cv.string(d, "socialID", &mut self.social_id);
        cv.float(d, "reputation", &mut self.reputation);
        cv.string(d, "nick", &mut self.nick);
        cv.string(d, "nickColor", &mut self.nick_color);
        cv.string(d, "clanTag", &mut self.clan_tag);
        cv.bool(d, "spectactor", &mut self.spectactor);
        cv.bool(d, "isBear", &mut self.is_bear);
        cv.int(d, "level", &mut self.level);
        cv.int(d, "killCount", &mut self.kill_count);
        cv.int(d, "deathCount", &mut self.death_count);
        cv.int(d, "expa", &mut self.expa);
        cv.string(d, "kd_string", &mut self.kd_string);
        cv.obj(d, "socialInfo", &mut self.social_info);
        Ok(())
    }
}

#[derive(Clone, Debug, Default)]
pub struct MatchResultData {
    pub old_xp: f32,
    pub new_xp: f32,
    pub gained_cr: i32,
    pub achievement_cr: i32,
    pub xp_player_mult: f32,
    pub xp_map_mult: f32,
    pub cr_map_mult: f32,
    pub player_info: Option<MatchResultPlayerData>,
    pub team_win: bool,
    pub record: i32,
    pub record_values: Option<Vec<i32>>,
    pub players: Option<Vec<Option<MatchResultPlayerData>>>,
    pub best_player: Option<Box<MatchResultData>>,
    pub worst_player: Option<Box<MatchResultData>>,
    pub game_total_time: i32,
    pub game_total_deaths: i32,
    pub game_total_kills: i32,
    pub tax: i32,
    pub sp_gained: i32,
    pub is_night: bool,
    pub match_end_bonus: i32,
    pub clan_earn_proc: f32,
    pub mp_gained: i32,
}
impl Convertible for MatchResultData {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String> {
        cv.float(d, "oldXP", &mut self.old_xp);
        cv.float(d, "newXP", &mut self.new_xp);
        cv.int(d, "AchievementCR", &mut self.achievement_cr);
        cv.int(d, "gainedCR", &mut self.gained_cr);
        cv.float(d, "XP_player_mult", &mut self.xp_player_mult);
        cv.float(d, "XP_map_mult", &mut self.xp_map_mult);
        cv.float(d, "CR_map_mult", &mut self.cr_map_mult);
        cv.obj(d, "playerInfo", &mut self.player_info);
        cv.bool(d, "teamWin", &mut self.team_win);
        cv.int(d, "record", &mut self.record);
        cv.int_arr(d, "recordValues", &mut self.record_values);
        cv.obj_arr(d, "players", &mut self.players);
        // `ReadWrite<MatchResultData>`: a nested Convertible
        let mut b = self.best_player.take().map(|b| *b);
        cv.obj(d, "bestPlayer", &mut b);
        self.best_player = b.map(Box::new);
        let mut w = self.worst_player.take().map(|b| *b);
        cv.obj(d, "worstPlayer", &mut w);
        self.worst_player = w.map(Box::new);
        cv.int(d, "gameTotalTime", &mut self.game_total_time);
        cv.int(d, "gameTotalDeaths", &mut self.game_total_deaths);
        cv.int(d, "gameTotalKills", &mut self.game_total_kills);
        cv.bool(d, "isNight", &mut self.is_night);
        cv.int(d, "tax", &mut self.tax);
        cv.int(d, "sp_gained", &mut self.sp_gained);
        cv.int(d, "matchEndBonus", &mut self.match_end_bonus);
        cv.float(d, "ClanEarnProc", &mut self.clan_earn_proc);
        cv.int(d, "MpGained", &mut self.mp_gained);
        Ok(())
    }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `BaseServerGame.BearWin`: false in DeathMatch, `bearWinCount > usecWinCount` in the team modes
    pub(crate) fn bear_win(&self) -> bool {
        let Some(g) = self.game.as_ref() else { return false };
        g.mode != crate::globals::MODE_DEATHMATCH && g.flow.bear_win_count > g.flow.usec_win_count
    }

    /// `UserInfo.clanSkillUnlocked` (false in hardcore)
    fn ui_clan_skill(&self, k: PlayerKey, c: i32) -> bool {
        !self.info.hardcore && self.players[k].user_info.as_ref().map(|u| u.clan_skill_unlocked(c as usize)).unwrap_or(false)
    }

    /// `new MatchResultPlayerData(player)`
    pub(crate) fn match_result_player_data(&self, k: PlayerKey) -> Result<MatchResultPlayerData, String> {
        let p = &self.players[k];
        let u = p.user_info.as_ref().ok_or("NullReferenceException")?;
        let st = p.stats.as_ref().ok_or("NullReferenceException")?;
        use cw_wire::serializables::consts::{PLAYER_TYPE_BEAR, PLAYER_TYPE_SPECTACTOR};
        let (kills, deaths) = (st.kills, st.deaths);
        let kd = if deaths == 0 { kills as f32 } else { kills as f32 / deaths as f32 };
        Ok(MatchResultPlayerData {
            user_id: u.user_id, social_id: u.social_id.clone(), reputation: u.repa, nick: u.nick.clone(), nick_color: u.nick_color.clone(),
            clan_tag: u.clan_tag.clone(), spectactor: p.player_info.player_type == PLAYER_TYPE_SPECTACTOR, is_bear: p.player_info.player_type == PLAYER_TYPE_BEAR,
            level: p.player_info.level, kill_count: kills, death_count: deaths, expa: p.player_info.points,
            kd_string: cw_dotnet::fmt::f32_custom_fixed(kd, 2), social_info: u.social.clone(),
        })
    }

    /// `ClanEarnProc` with the `cl_bonus3` / `cl_bonus2` / `cl_bonus1` factors
    fn clan_earn_proc(&self, k: PlayerKey) -> f32 {
        let mut c = self.players[k].user_info.as_ref().map(|u| u.clan_earn_proc).unwrap_or(0.0);
        if self.ui_clan_skill(k, cl_skills::cl_bonus3) { c *= 1.2; }
        else if self.ui_clan_skill(k, cl_skills::cl_bonus2) { c *= 1.1; }
        else if self.ui_clan_skill(k, cl_skills::cl_bonus1) { c *= 1.05; }
        c
    }

    /// `new MatchResultData(player)` (`IsNight` is still false when the constructor reads it)
    fn match_result_data_of(&self, k: PlayerKey) -> Result<MatchResultData, String> {
        let p = &self.players[k];
        let u = p.user_info.as_ref().ok_or("NullReferenceException")?;
        let st = p.stats.as_ref().ok_or("NullReferenceException")?;
        let income = self.mode_info_float("incomeCoef", 0.0);
        Ok(MatchResultData {
            old_xp: u.current_xp, new_xp: u.current_xp + st.obtained_xp, achievement_cr: st.achiv_cr,
            gained_cr: round_to_int(st.obtained_xp * income).max(0),
            xp_player_mult: p.exp_mult as f32, xp_map_mult: self.mode_info_float("expCoef", 0.0), cr_map_mult: income,
            player_info: Some(self.match_result_player_data(k)?), match_end_bonus: p.match_exp_bonus, clan_earn_proc: self.clan_earn_proc(k),
            ..Default::default()
        })
    }

    /// `Stats.StreaksArray`
    fn streaks_array(st: &crate::player::Stats) -> Vec<i32> {
        vec![st.kills, st.head_shots, st.double_kills, st.triple_kills, st.long_shots, st.grenade_kills, st.rage_kills, st.storm_kills, st.suicides,
             st.assists, st.pro_kills, st.sitkills, st.peepkills, st.double_head_shots, st.vipkills, st.quad_kills]
    }

    /// `Stats.StreaksIndexes`: the streak kinds this player has, less the first one another player beats (then `break`)
    fn streaks_indexes(&self, k: PlayerKey) -> Result<i32, String> {
        let st = self.players[k].stats.as_ref().ok_or("NullReferenceException")?;
        let mut e = kse::none;
        for (n, bit) in [(st.kills, kse::kill), (st.head_shots, kse::headshot), (st.double_kills, kse::doubleKill), (st.triple_kills, kse::trippleKill),
                         (st.quad_kills, kse::quadkill), (st.long_shots, kse::longShot), (st.grenade_kills, kse::grenade), (st.rage_kills, kse::rage),
                         (st.storm_kills, kse::storm), (st.suicides, kse::suicide), (st.pro_kills, kse::prokill), (st.assists, kse::assist),
                         (st.vipkills, kse::vipkill), (st.double_head_shots, kse::doubleHeadshot)] {
            if n > 0 { e |= bit; }
        }
        for &q in &self.game.as_ref().unwrap().server_net_players {
            let o = self.players[q].stats.as_ref().ok_or("NullReferenceException")?;
            // the C#'s order and its rageKills-vs-doubleKills comparison
            let checks = [(o.kills > st.kills && st.kills != 0, 1), (o.head_shots > st.head_shots && st.head_shots != 0, 2),
                (o.double_kills > st.double_kills && st.double_kills != 0, 4), (o.triple_kills > st.triple_kills && st.triple_kills != 0, 8),
                (o.quad_kills > st.quad_kills && st.quad_kills != 0, 32768), (o.long_shots > st.long_shots && st.long_shots != 0, 16),
                (o.grenade_kills > st.grenade_kills && st.grenade_kills != 0, 32), (o.rage_kills > st.double_kills && st.double_kills != 0, 64),
                (o.storm_kills > st.storm_kills && st.storm_kills != 0, 128), (o.suicides > st.suicides && st.suicides != 0, 256),
                (o.pro_kills > st.pro_kills && st.pro_kills != 0, 1024), (o.assists > st.assists && st.assists != 0, 512),
                (o.vipkills > st.vipkills && st.vipkills != 0, 16384), (o.double_head_shots > st.double_head_shots && st.double_head_shots != 0, 8192)];
            if let Some((_, b)) = checks.iter().find(|(c, _)| *c) { e -= b; break; }
        }
        Ok(e)
    }

    /// `player.matchResultData`
    pub(crate) fn player_match_result_data(&self, k: PlayerKey) -> Result<MatchResultData, String> {
        let mut d = self.match_result_data_of(k)?;
        if !self.players[k].is_spectactor() {
            d.record = self.streaks_indexes(k)?;
            d.record_values = Some(Self::streaks_array(self.players[k].stats.as_ref().unwrap()));
        }
        Ok(d)
    }

    /// `matchInfo` (a getter with side effects: each read counts a team win / loss again)
    fn match_info(&mut self, k: PlayerKey) -> i32 {
        let mut m = mri::none;
        if self.top1_in_match() == Some(k) { m |= mri::FirstPlace; }
        if self.top_n_minus1_in_match() == Some(k) { m |= mri::LastPlace; }
        if self.is_team_game() {
            let (bear, bw) = (self.players[k].is_bear(), self.bear_win());
            if bear ^ !bw {
                if let Some(st) = self.players[k].stats.as_mut() { st.wins += 1; }
                m |= mri::TeamWin;
                if let Some(u) = self.players[k].user_info.as_mut() { u.is_winner = true; }
            }
            if bear ^ bw {
                if let Some(st) = self.players[k].stats.as_mut() { st.loses += 1; }
                m |= mri::TeamLose;
            }
        }
        m
    }

    /// `ServerNetPlayer.MatchEnd(data)`
    pub(crate) fn player_match_end(&mut self, k: PlayerKey, data: &mut MatchResultData) {
        self.despawn_player_object(k);
        self.kill_player(k);
        if self.pi_skill(k, skills::car_expbonus2) && self.players[k].player_info.kill_count > 4 {
            let uid = self.players[k].player_info.user_id;
            let mut num = 0.0f32;
            for p in data.players.iter().flatten().flatten() { if uid != p.user_id { num += p.expa as f32; } }
            num *= 0.015;
            if num >= 1.0 {
                self.exp(k, round_to_int(num) as f32, 0.0, false);
                data.tax = round_to_int(num);
            }
        }
        if !self.players[k].is_spectactor() {
            let t = self.server_time();
            let hcm = self.info.hardcore;
            if let Some(st) = self.players[k].stats.as_mut() {
                if hcm { st.time_hardcore += (t - st.time_start) as i32; }
                st.time_online += (t - st.time_start) as i32;
                st.time_start = t;
            }
            if let Err(e) = self.match_end_engines(k) { self.print(format!("[cw] exception: {e}")); }
            // `Main.UserInfo.Permission >= EPermission.Admin`: SaveProfile(); the server's own UserInfo is a Player
        }
        let json = match self.match_end_json(k, data) { Ok(j) => j, Err(e) => { self.print(format!("[cw] exception: MatchEnd: {e}")); return; } };
        self.to_client(k, "MatchEndFromServer", vec![Arg::Bytes(json.into_bytes())]);
    }

    /// the engines in `MatchEnd`'s try block
    fn match_end_engines(&mut self, k: PlayerKey) -> Result<(), String> {
        let (mode, map) = (self.info.game_mode, self.info.map_index);
        self.contracts_clear_points_at_earn_exp_match(k);
        self.contracts_on_earn_exp_show_at_match_end(k)?;
        let mi = self.match_info(k);
        self.contracts_match_result(k, mode, mi, map)?;
        let secs = { let p = &self.players[k]; p.user_info.as_ref().map(|u| u.user_stats.time_online).unwrap_or(0) + p.stats.as_ref().map(|s| s.time_online).unwrap_or(0) };
        self.achievements_online_time(k, secs)?;
        let mi = self.match_info(k);
        let no_deaths = self.players[k].player_info.death_count == 0;
        self.achievements_match_result(k, mode, mi, no_deaths)?;
        self.achievements_armory_unlock(k)?;
        self.achievements_wtask_complete(k)?;
        Ok(())
    }

    /// `new MatchResultData(data, player).ToJSON()`
    fn match_end_json(&mut self, k: PlayerKey, data: &MatchResultData) -> Result<String, String> {
        let pd = self.player_match_result_data(k)?;
        let p = &self.players[k];
        let u = p.user_info.as_ref().ok_or("NullReferenceException")?;
        let st = p.stats.as_ref().ok_or("NullReferenceException")?;
        let income = self.mode_info_float("incomeCoef", 0.0);
        let night = self.game.as_ref().map(|g| g.flow.is_night).unwrap_or(false);
        let mut gained = ((st.obtained_xp * income).ceil() as i32).max(0);
        if night && self.ui_skill(k, skills::car_night) { gained = (gained as f32 * 1.3).ceil() as i32; }
        let mut d = MatchResultData {
            old_xp: u.current_xp, new_xp: u.current_xp + st.obtained_xp, achievement_cr: st.achiv_cr, gained_cr: gained, sp_gained: st.obtained_sp,
            is_night: night && (self.ui_skill(k, skills::car_night) || self.ui_skill(k, skills::car_night2)),
            xp_player_mult: p.exp_mult as f32, xp_map_mult: self.mode_info_float("expCoef", 0.0), cr_map_mult: income,
            player_info: Some(self.match_result_player_data(k)?), team_win: pd.team_win, record: pd.record, record_values: pd.record_values,
            best_player: data.best_player.clone(), worst_player: data.worst_player.clone(), players: data.players.clone(), tax: data.tax,
            match_end_bonus: p.match_exp_bonus, clan_earn_proc: self.clan_earn_proc(k), mp_gained: st.obtained_mp,
            game_total_time: data.game_total_time, game_total_deaths: data.game_total_deaths, game_total_kills: data.game_total_kills,
        };
        let utc = self.server_utc();
        let ctx = ConvCtx { g: &self.globals, server_utc: utc, main_social_id: MAIN_SOCIAL_ID, clans_default_message: &self.globals.clans_default_message };
        let mut cv = Cv::new(true, &ctx);
        let mut dict = Dict::new();
        d.convert(&mut dict, &mut cv)?;
        jsonfx::serialize(&Jv::Obj(dict))
    }

    /// `BaseServerGame.MatchEnd`'s result part: `OnMatchEndAppyToPlayer`, the shared data, `SaveMasteringStats`, then each
    /// player's `MatchEnd(data)` (the team swap after each is the caller's)
    pub(crate) fn match_end_result(&mut self, keys: &[PlayerKey]) -> Result<MatchResultData, String> {
        let mut data = MatchResultData::default();
        let mut arr = Vec::with_capacity(keys.len());
        let night = self.game.as_ref().map(|g| g.flow.is_night).unwrap_or(false);
        for &k in keys {
            // `is_night && player.UnlockSkill(car_night2)`: AddExpClean(ObtainedExp * 0.3)
            if night && self.ui_skill(k, skills::car_night2) {
                let o = self.players[k].stats.as_ref().map(|s| s.obtained_xp).unwrap_or(0.0);
                self.add_exp_clean(k, o * 0.3);
            }
            let pd = self.match_result_player_data(k)?;
            data.game_total_kills += pd.kill_count;
            data.game_total_deaths += pd.death_count;
            arr.push(Some(pd));
        }
        let start = self.game.as_ref().map(|g| g.flow.match_start_time).unwrap_or(0.0);
        data.game_total_time = (self.now_f() - start) as i32;
        if !keys.is_empty() {
            let best = self.top1_in_match().unwrap();
            let worst = self.top_n_minus1_in_match().unwrap();
            data.best_player = Some(Box::new(self.player_match_result_data(best)?));
            data.worst_player = Some(Box::new(self.player_match_result_data(worst)?));
            data.players = Some(arr);
        }
        Ok(data)
    }
}

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `BaseServerGame.SaveMasteringStats(players)`: `{userID: Stats.MasteringWeaponStats}` (floats written as `float`, JsonFx "r")
    /// for every human, sent once (`adm.php?q=customization/player/save`). The `/v1` route is per account: the body goes to the
    /// first player's (MasterServer answers `{"result":0}` and keeps nothing, as the game API did). With no human nothing is sent.
    pub(crate) fn save_mastering_stats(&mut self, players: &[PlayerKey]) {
        let mut d = Dict::new();
        let mut first: Option<i32> = None;
        for &k in players {
            let p = &self.players[k];
            if p.is_bot { continue; }
            let Some(u) = p.user_info.as_ref() else { self.print("[cw] exception: SaveMasteringStats: NullReferenceException"); return };
            let key = u.user_id.to_string();
            if d.contains_key(&key) { continue; }
            let Some(st) = p.stats.as_ref() else { self.print("[cw] exception: SaveMasteringStats: NullReferenceException"); return };
            let m: Dict = st.mastering_weapon_stats.iter().map(|(k, v)| (k.clone(), Jv::Single(*v))).collect();
            d.insert(key, Jv::Obj(m));
            first.get_or_insert(u.user_id);
        }
        let body = match jsonfx::serialize(&Jv::Obj(d)) { Ok(b) => b, Err(e) => { self.print(format!("[cw] exception: SaveMasteringStats: {e}")); return } };
        if let Some(id) = first { self.backend.save_mastering(id as i64, &body); }
    }
}
