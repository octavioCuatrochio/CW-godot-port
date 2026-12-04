//! Experience: `ServerNetPlayer.Exp` / `AddExpClean` (ServerNetPlayer.cs:1063-1157), `Stats.AddExpToWeapon` (Stats.cs:888),
//! `BaseNetPlayer.GetKillBonus` (BaseNetPlayer.cs:681), `IsAssist` / `AssistInvestment` / `TransferAssistKill`
//! (ServerNetPlayer.cs:1328-1375) and `BaseServerGame.VIPMakeKill` (BaseServerGame.cs:843).
//!
//! `Exp` gives the `car_health` bonus only when `Environment.StackTrace` contains "kill" (any case): the C# call chain decides
//! it, so each caller passes `in_kill` for its own stack (`Stats.Kill`, `SafeKill`, `ExternKill`, `GrenadeKill`,
//! `TransferAssistKill`, `VIPMakeKill` are on the kill stacks; a "Skill" method name would count too).
use crate::enums::{cl_skills, skills};
use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use cw_net::Transport;
use cw_wire::Arg;

/// `CVars.g_hardcorexpCoef` (CVars.cs:154)
pub const G_HARDCORE_XP_COEF: f32 = 2.0;
/// `CVars.g_isDefenderExpMult` (CVars.cs:184)
pub const G_IS_DEFENDER_EXP_MULT: f32 = 1.5;
/// `CVars.g_ClanLeaderExpBuffMult` (CVars.cs:187)
pub const G_CLAN_LEADER_EXP_BUFF_MULT: f32 = 1.2;
/// `CVars.g_globalExpMult` (CVars.cs:181)
pub const G_GLOBAL_EXP_MULT: f32 = 1.0;
/// `CVars.g_assistexp` / `g_vipassistexp` / `g_capturexp` (CVars.cs:142-148)
pub const G_ASSIST_EXP: f32 = 5.0;
pub const G_VIP_ASSIST_EXP: f32 = 200.0;
pub const G_CAPTURE_XP: f32 = 50.0;
/// `Buffs` bits `Exp` reads (Buffs.cs): the TE defender 65536, the clan leader buff 16777216, `IsVip` 128
const BUFF_DEFENDER: i32 = 65536;
const BUFF_CLAN_LEADER: i32 = 16777216;
const BUFF_VIP: i32 = 128;

impl<T: Transport, B: BackendApi> World<T, B> {
    fn is_vip(&self, k: PlayerKey) -> bool { self.players[k].player_info.buffs & BUFF_VIP != 0 }
    /// `LifeTime` = `GameTime.time - _reviveTime`; `LifeTimeExpCoef` (BaseNetPlayer.cs:168)
    fn life_time_exp_coef(&self, k: PlayerKey) -> f32 {
        if !self.is_vip(k) { return 1.0; }
        let life = self.time.time - self.players[k].revive_time;
        2.5f32.min(1.0 + ((life / 20.0) as i32) as f32 / 10.0)
    }
    fn level_of(&self, xp: f32) -> i32 { self.globals.get_level(xp) }

    /// `GetKillBonus(enemy)`
    pub(crate) fn get_kill_bonus(&self, k: PlayerKey, enemy: PlayerKey) -> i32 {
        let (a, b) = (self.players[k].player_info.level as f32, self.players[enemy].player_info.level as f32);
        if a >= b { return 0; }
        ((b - a) / 10.0).ceil() as i32 * 2
    }

    /// the level-up half of `Exp` / `AddExpClean`
    fn level_up(&mut self, k: PlayerKey, before: f32, after: f32) {
        if self.level_of(after) == self.level_of(before) { return; }
        let level = self.players[k].player_info.level;
        let new_level = self.level_of(after);
        self.players[k].player_info.level = new_level;
        let mut n = new_level - level;
        let car_sp = self.ui_skill(k, skills::car_sp);
        for i in (level + 1)..(new_level + 1) { if car_sp && i % 5 == 0 { n += 1; } }
        let sp = {
            let st = self.players[k].stats.as_mut().unwrap();
            st.obtained_sp += n;
            st.obtained_sp
        };
        let base_sp = self.players[k].user_info.as_ref().map(|u| u.sp).unwrap_or(0);
        self.to_client(k, "LevelUpFromServer", vec![Arg::Float(after), Arg::Int(base_sp + sp), Arg::Int(n)]);
    }

    fn can_farm_tasks_for(&self, k: PlayerKey) -> bool {
        self.can_farm_tasks || self.players[k].user_info.as_ref().map(|u| u.current_level(&self.globals)).unwrap_or(0) < 10
    }

    /// `ServerNetPlayer.Exp(exp, bonusExp, useExpMult)` (`useExpMult` is never read): the experience given
    pub(crate) fn exp(&mut self, k: PlayerKey, mut exp: f32, mut bonus: f32, in_kill: bool) -> f32 {
        let Some(ui) = self.players[k].user_info.as_ref() else { return 0.0 };
        if !self.can_farm_exp && ui.current_level(&self.globals) > 9 { return 0.0; }
        if self.players[k].stats.is_none() { self.print("[cw] exception: Exp: NullReferenceException"); return 0.0; }
        let cur_xp = ui.current_xp;
        if self.info.hardcore { exp *= self.globals.cvars.g_hardcorexp_coef; }
        let num = self.players[k].stats.as_ref().unwrap().obtained_xp + cur_xp;
        if self.game.as_ref().map(|g| g.mode == crate::globals::MODE_TEAM_ELIMINATION).unwrap_or(false) {
            if self.info.test_vip {
                if let Some(v) = self.game.as_ref().and_then(|g| g.vip) {
                    if self.is_team(v, k) { exp *= 1f32.max(self.life_time_exp_coef(v)); }
                }
            } else if self.players[k].player_info.buffs & BUFF_DEFENDER != 0 && exp > 0.0 {
                exp *= self.globals.cvars.g_is_defender_exp_mult;
            }
        }
        if self.players[k].player_info.buffs & BUFF_CLAN_LEADER != 0 && exp > 0.0 { exp *= self.globals.cvars.g_clan_leader_exp_buff_mult; }
        if exp > 0.0 {
            let mut num2 = 1.0f32;
            let health = self.players[k].player_info.health;
            if self.ui_skill(k, skills::car_health) && health > 0.0 && health < 20.0 && in_kill { num2 = (1.0 - health / 20.0) * 1.1 + 1.1; }
            let coef = self.mode_info_float("expCoef", 0.0);
            let mult = self.players[k].exp_mult as f32;
            let gm = self.globals.cvars.g_global_exp_mult;
            exp = num2 * exp * gm * coef * mult;
            bonus = num2 * bonus * gm * coef * mult;
        } else {
            let ui = self.players[k].user_info.as_ref().unwrap();
            let min = ui.min_xp(&self.globals, num);
            if num + exp + bonus < min { exp = min - num; bonus = 0.0; }
        }
        let obtained = {
            let st = self.players[k].stats.as_mut().unwrap();
            st.obtained_xp = st.obtained_xp + exp + bonus;
            if st.obtained_xp < 0.0 { st.obtained_xp = 0.0; }
            st.obtained_xp
        };
        let num3 = num + exp + bonus;
        if self.can_farm_tasks_for(k) {
            let (mode, map) = (self.info.game_mode, self.info.map_index);
            if let Err(e) = self.contracts_on_earn_exp(k, mode, (exp + bonus) as i32, obtained as i32, map) { self.print(format!("[cw] exception: Exp: {e}")); return 0.0; }
        }
        self.to_client(k, "ExpFromServer", vec![Arg::Float(num3), Arg::Float(exp), Arg::Float(bonus)]);
        self.level_up(k, num, num3);
        exp + bonus
    }

    /// `ServerNetPlayer.AddExpClean(exp)`
    pub(crate) fn add_exp_clean(&mut self, k: PlayerKey, exp: f32) {
        let Some(cur_xp) = self.players[k].user_info.as_ref().map(|u| u.current_xp) else { self.print("[cw] exception: AddExpClean: NullReferenceException"); return };
        let Some(st) = self.players[k].stats.as_mut() else { self.print("[cw] exception: AddExpClean: NullReferenceException"); return };
        let num = cur_xp + st.obtained_xp;
        let num2 = cur_xp + st.obtained_xp + exp;
        st.obtained_xp += exp;
        if st.obtained_xp < 0.0 { st.obtained_xp = 0.0; }
        let obtained = st.obtained_xp;
        if self.can_farm_tasks_for(k) {
            let (mode, map) = (self.info.game_mode, self.info.map_index);
            if let Err(e) = self.contracts_on_earn_exp(k, mode, exp as i32, obtained as i32, map) { self.print(format!("[cw] exception: AddExpClean: {e}")); return; }
        }
        self.to_client(k, "ExpFromServer", vec![Arg::Float(num2), Arg::Float(exp), Arg::Int(0)]);
        self.level_up(k, num, num2);
    }

    /// `Stats.AddExpToWeapon(player, type, isModable, exp)`
    pub(crate) fn add_exp_to_weapon(&mut self, k: PlayerKey, type_: i32, is_modable: bool, exp: f32) {
        let num = exp.ceil() as i32 * self.players[k].weapon_exp_mult;
        let next = self.globals.mastering_exp_to_next_point;
        let Some(ui) = self.players[k].user_info.as_mut() else { return };
        ui.current_mp_exp += num;
        self.to_client(k, "MasteringExpFromServer", vec![Arg::Int(num)]);
        let ui = self.players[k].user_info.as_mut().unwrap();
        if ui.current_mp_exp >= next {
            ui.current_mp_exp -= next;
            let cur = ui.current_mp_exp;
            if let Some(st) = self.players[k].stats.as_mut() { st.obtained_mp += 1; }
            self.to_client(k, "MpFromServer", vec![Arg::Int(cur)]);
        }
        let Some(st) = self.players[k].stats.as_mut() else { return };
        *st.mastering_weapon_stats.entry("general_exp".into()).or_insert(0.0) += num as f32;
        if type_ != crate::enums::weapons::none && is_modable {
            *st.mastering_weapon_stats.entry(type_.to_string()).or_insert(0.0) += num as f32;
        }
    }

    /// `target.IsAssist(player)`
    pub(crate) fn is_assist(&self, target: PlayerKey, player: PlayerKey) -> bool {
        let ad = &self.players[target].assist_data;
        ad.len() > 1 && ad.iter().any(|(a, _)| *a == player)
    }

    /// `target.AssistInvestment(player, damage)`
    fn assist_investment(&self, target: PlayerKey, player: PlayerKey, damage: f32) -> f32 {
        if self.pi_clan_skill(player, cl_skills::cl_train4) { return 1.0; }
        let t = self.players[target].total_taken_damage;
        damage / if t > 0.0 { t } else { damage }
    }

    /// `target.TransferAssistKill(player)`: every other damager (with a weapon) gets an assist
    pub(crate) fn transfer_assist_kill(&mut self, target: PlayerKey, player: PlayerKey) {
        let mut flag = false;
        let data = self.players[target].assist_data.clone();
        let t_vip = self.is_vip(target);
        for (a, d) in data {
            if !self.players[a].active || self.players[a].stats.is_none() { flag = true; break; }
            if a == player || d.type_ == crate::enums::weapons::none { continue; }
            if self.players[a].id() != -1 {
                self.players[a].stats.as_mut().unwrap().assists += 1;
                let exp = (if !t_vip { 5.0 } else { self.globals.cvars.g_vipassistexp }) * self.assist_investment(target, a, d.damage);
                let bonus = self.get_kill_bonus(a, target) as f32;
                let exp = self.exp(a, exp, bonus, true);
                self.add_exp_to_weapon(a, d.type_, d.is_modable, exp);
                self.to_client(a, "KillStreakFromServer", vec![Arg::Int(crate::enums2::kill_streak_enum::assist)]);
            } else {
                flag = true;
            }
        }
        if flag { self.players[target].assist_data.clear(); }
    }

    /// `BaseServerGame.VIPMakeKill(exp)`: the VIP's team mates get a fifth
    pub(crate) fn vip_make_kill(&mut self, exp: f32) {
        let Some(vip) = self.game.as_ref().and_then(|g| g.vip) else { return };
        let list = self.game.as_ref().unwrap().server_net_players.clone();
        for k in list {
            if k != vip && self.is_team(k, vip) && !self.players[k].is_spectactor() { self.exp(k, exp / 5.0, 0.0, true); }
        }
    }

    /// `playerInfo.clanSkillUnlocked(skill)`
    pub(crate) fn pi_clan_skill(&self, k: PlayerKey, skill: i32) -> bool { self.skill_ctx(k).clan_skill_unlocked(skill) }
}
