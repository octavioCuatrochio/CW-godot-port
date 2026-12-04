//! The clan buffs: `BaseRpcNetPlayer.AddClanBuffs` / `ClearClanBuffs` (BaseRpcNetPlayer.cs:198-241, from `ChooseTeamFromClientBase`
//! outside hardcore) and `BaseServerGame.ClanBuffLogic` (BaseServerGame.cs:1469-1505, once per `OnLateUpdate` for each living
//! player with the rotating `indexBuffGiver` as giver).
use crate::enums::{cl_skills, player_class};
use crate::player::PlayerKey;
use crate::weapon::equiped;
use crate::world::{BackendApi, World};
use cw_net::Transport;

/// `Buffs.leader_regen` (0x4000000) / `clanAllProfs` (0x2000) (Buffs.cs)
const LEADER_REGEN: i32 = 0x4000000;
const CLAN_ALL_PROFS: i32 = 0x2000;
/// `ClanBuffDistance` bit of `cl_dest3`: the extra magazine
const DIST_MAG: i32 = 134217728;

impl<T: Transport, B: BackendApi> World<T, B> {
    /// `AddClanBuffs(player)` (on the player itself)
    pub(crate) fn add_clan_buffs(&mut self, k: PlayerKey) {
        let hcm = self.info.hardcore;
        let Some(u) = self.players[k].user_info.as_ref() else { return };
        // `UserInfo.clanSkillUnlocked`: false in hardcore
        let cs = |c: i32| !hcm && u.clan_skill_unlocked(c as usize);
        let (clan, pc, role) = (u.clan_id, u.player_class, u.clan_role());
        let mut dist = 0; let mut mate = 0; let mut slf = 0; let mut item = 0;
        if clan != 0 && pc == player_class::destroyer && cs(cl_skills::cl_dest3) { dist |= DIST_MAG; }
        if clan != 0 && pc == player_class::sniper && cs(cl_skills::cl_sni2) { mate |= 1024; }
        if clan != 0 && pc == player_class::gunsmith && cs(cl_skills::cl_repair) { mate |= 268435456; }
        if clan != 0 && cs(cl_skills::cl_squad) { item |= 1i32.wrapping_shl((pc & 31) as u32); }
        // `ClanRole >= Role.lt` (4)
        if role >= 4 {
            if cs(cl_skills::cl_lead1) { mate |= 16777216; slf |= 16777216; }
            if cs(cl_skills::cl_lead2) { mate |= 33554432; slf |= 33554432; }
            if cs(cl_skills::cl_lead3) { dist |= LEADER_REGEN; slf |= LEADER_REGEN; }
        }
        let p = &mut self.players[k];
        p.clan_buff_distance |= dist;
        p.clan_buff_teammate |= mate;
        p.clan_buff_self |= slf;
        p.clan_composite_buff_item |= item;
    }

    /// `ClearClanBuffs()`
    pub(crate) fn clear_clan_buffs(&mut self, k: PlayerKey) {
        let p = &mut self.players[k];
        p.clan_buff_distance = 0;
        p.clan_buff_self = 0;
        p.clan_buff_teammate = 0;
    }

    /// `reciever.Ammo.state.equiped == Primary && CurrentWeapon.state.bagSize <= limit(CurrentWeapon)` then `bagSize += magSize`
    fn clan_add_mag(&mut self, r: PlayerKey, limit: impl Fn(&crate::weapon::BaseWeapon) -> i32) {
        let Some(s) = self.slot_of(r) else { return };
        let a = &self.player_pool.items[s].ammo;
        if a.state.equiped != equiped::PRIMARY { return; }
        let Some(w) = a.current_weapon() else { return };
        let wp = &mut self.weapon_pool.items[w];
        if wp.state.bag_size <= limit(wp) {
            wp.state.bag_size += wp.mag_size;
            self.players[r].add_mag_once = true;
        }
    }

    /// `ClanBuffLogic(reciever, giver)`
    pub(crate) fn clan_buff_logic(&mut self, r: PlayerKey, g: PlayerKey) {
        let clan = |w: &Self, k: PlayerKey| w.players[k].user_info.as_ref().map(|u| u.clan_id).unwrap_or(0);
        if clan(self, r) != clan(self, g) || self.players[r].player_info.player_type != self.players[g].player_info.player_type { return; }
        if self.players[r].player_info.buffs & LEADER_REGEN != 0 { self.players[r].player_info.buffs ^= LEADER_REGEN; }
        let (mate, slf, dist, item) = { let p = &self.players[g]; (p.clan_buff_teammate, p.clan_buff_self, p.clan_buff_distance, p.clan_composite_buff_item) };
        self.players[r].player_info.buffs |= mate;
        self.players[g].player_info.buffs |= slf;
        if g == r && dist & DIST_MAG != 0 && !self.players[r].add_mag_once { self.clan_add_mag(r, |w| w.mag_size); }
        if g != r && self.players[g].player_info.player_type == self.players[r].player_info.player_type {
            let num = (self.player_position(g) - self.player_position(r)).magnitude();
            if num < 1.0 && dist & DIST_MAG != 0 && !self.players[r].add_mag_once { self.clan_add_mag(r, |w| w.bag_size - w.mag_size); }
            let composite = self.game.as_ref().map(|g| g.clan_buff_composite).unwrap_or(0);
            let p = &mut self.players[r];
            p.clan_composite_buff |= item;
            p.clan_composite_buff |= p.clan_composite_buff_item;
            if p.clan_composite_buff == composite { p.player_info.buffs |= CLAN_ALL_PROFS; }
            if num < 2.0 && dist & LEADER_REGEN != 0 { p.player_info.buffs |= LEADER_REGEN; }
        }
    }
}
