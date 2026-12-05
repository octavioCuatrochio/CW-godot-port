//! `ServerNetPlayer` / `BaseRpcNetPlayer` / `BaseNetPlayer` (Game/Assembly-CSharp): the fields the join, load, spawn and quit
//! paths use, and the pool lifecycle (`PoolItem` / `Pool`): `OnPoolSpawn` / `OnPoolDespawn` resets are behaviour (PLAN.md 7).
use crate::cvars;
use crate::userinfo::UserInfo;
use cw_net::ViewHandle;
use cw_wire::serializables::PlayerInfo;
use cw_wire::NetViewId;
use std::collections::VecDeque;

/// the slab index of a pooled player object (`Pool.objects[i]`), the Rust form of the C# object reference
pub type PlayerKey = usize;

/// `eNetworkPlayer` (eNetworkPlayer.cs): `owner` is `None` for the virtual (local) player
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub struct NetPlayer { pub owner: Option<i32> }
impl NetPlayer {
    pub fn is_virtual(&self) -> bool { self.owner.is_none() }
}

/// `LoadingState` (LoadingState.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum LoadingState { #[default] None, ClientLoading, ClientFinishedLoading }

/// `eTimer` (eTimer.cs): `startTime` is the wall clock as `float` seconds (`Godot.Time.GetTicksUsec() / 1e6f`)
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct ETimer { enabled: bool, start_time: f32 }
impl ETimer {
    pub fn start(&mut self, now: f32) { self.start_time = now; self.enabled = true; }
    pub fn stop(&mut self) { self.enabled = false; }
    pub fn enabled(&self) -> bool { self.enabled }
    pub fn elapsed(&self, now: f32) -> f32 { if self.enabled { now - self.start_time } else { 0.0 } }
}

/// `ServerNetPlayer`'s queued `Action`s (`actions.Enqueue(ActionSave)` ...)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Action { Save, Load, Disconnect }

/// `Stats` (CW.Server.Statistic / Stats.cs): the per-match counters; the full class is Phase 11
#[derive(Clone, Debug, Default, PartialEq)]
pub struct Stats {
    pub kills: i32, pub deaths: i32, pub wins: i32, pub loses: i32, pub obtained_xp: f32, /** `IsWinner` (1 won, -1 lost, 0 none) */ pub is_winner: i32,
    pub suicides: i32, pub ongoing_kills: i32, pub team_kill_buffer: i32, pub team_kills: i32, pub bear_kills: i32, pub usec_kills: i32,
    pub knife_kills: i32, pub total_ammo: i32, pub total_damage: i32, pub total_hits: i32, pub assists: i32,
    /// `killStreak` (`KillStreakEnum` flags)
    pub kill_streak: i32,
    /// `weaponKills[(int)Weapons]` (sized by `Weapons.lastWeapon` + the specials up to `all`)
    pub weapon_kills: Vec<i32>,
    pub head_shots: i32, pub long_shots: i32, pub grenade_kills: i32, pub double_kills: i32, pub double_head_shots: i32, pub triple_kills: i32,
    pub quad_kills: i32, pub rage_kills: i32, pub storm_kills: i32, pub pro_kills: i32, pub legendary_kills: i32, pub armstreaks_earned: i32, pub armstreaks_used: i32,
    pub double_kill_timer: ETimer, pub double_headshots_timer: ETimer, pub triple_kill_timer: ETimer, pub quad_kill_timer: ETimer,
    pub received_mortar_earlier: bool, pub received_sonar_earlier: bool,
    /// `KillCheatButtons`
    pub kill_cheat_buttons: Vec<i32>,
    // ---- the rest of Stats.cs (profile counters and the match's progression)
    /// `killDelta` (`Int`)
    pub kill_delta: i32,
    pub time_online: i32, pub time_hardcore: i32, pub fav_gun: i32, pub credits_spent: i32, pub matches_started: i32, pub matches_ended: i32,
    pub sitkills: i32, pub peepkills: i32, pub vipkills: i32,
    /// `timeStart` (`ServerTime` at `new Stats(forceInit: true)`, -1 otherwise)
    pub time_start: f32,
    pub timer_online: i32,
    pub achiv_cr: i32, pub obtained_sp: i32, pub obtained_cr: i32, pub obtained_mp: i32,
    /// `MasteringWeaponStats` (`Dictionary<string, float>`: insertion order)
    pub mastering_weapon_stats: indexmap::IndexMap<String, f32>,
}
impl Stats {
    /// `new Stats()`: `timeStart = -1`
    pub fn new() -> Self { Self { time_start: -1.0, ..Default::default() } }
    /// `new Stats(forceInit: true)`: `weaponKills` sized by the weapons table, `timeStart = Peer.ServerGame.ServerTime` (when there is
    /// a game)
    pub fn force_init(n_weapons: usize, server_time: Option<f32>) -> Self {
        Self { weapon_kills: vec![0; n_weapons], time_start: server_time.unwrap_or(-1.0), ..Default::default() }
    }
}

/// `Timer` (Timer.cs): `GameTime.time` based
#[derive(Clone, Copy, Debug)]
pub struct GTimer { time: f32 }
impl Default for GTimer { fn default() -> Self { Self { time: -1.0 } } }
impl GTimer {
    pub fn time(&self, now: f32) -> f32 { if self.time < 0.0 { 0.0 } else { now - self.time } }
    pub fn is_started(&self) -> bool { self.time >= 0.0 }
    pub fn start(&mut self, now: f32) { self.time = now; }
    pub fn stop(&mut self) { self.time = -1.0; }
}

/// `DamageByWeapon` (DamageByWeapon.cs)
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct DamageByWeapon { pub damage: f32, pub type_: i32, pub is_modable: bool }

#[derive(Clone, Debug)]
pub struct ServerNetPlayer {
    /// `PoolItem.itemActive`
    pub active: bool,
    // ---- BaseNetPlayer
    pub player_info: PlayerInfo,
    /// `update` (`UpdateType`, raw): `NoUpdate` = 1
    pub update: i32,
    pub loading_state: LoadingState,
    pub primary_mods: String,
    pub secondary_mods: String,
    pub weapon_kit: i32,
    pub secondary_index: i32,
    pub primary_index: i32,
    pub secondary_mod: bool,
    pub primary_mod: bool,
    pub exp_mult: i32,
    pub weapon_exp_mult: i32,
    pub boots: f32,
    pub frog: f32,
    pub explosive_damage_mult: f32,
    pub grenade_damage_mult: f32,
    pub grenade_explosion_radius_mult: f32,
    pub f_talk_time: f32,
    pub i_chat_message_counter: i32,
    pub plant_mult: f32,
    pub difuse_mult: f32,
    pub wtask_mult: f32,
    pub achievements_mult: f32,
    pub immortality_time: f32,
    pub immortal_timer: ETimer,
    pub regen: ETimer,
    pub is_first_spawn: bool,
    /// `StartSuspectCooldown` / `SuspectCooldown` (BaseNetPlayer field initialisers only: a pooled player keeps them)
    pub start_suspect_cooldown: f32,
    pub suspect_cooldown: f32,
    pub packet_num: i32,
    pub clan_buff_distance: i32,
    pub clan_buff_self: i32,
    pub clan_buff_teammate: i32,
    pub clan_composite_buff: i32,
    pub clan_composite_buff_item: i32,
    pub user_info: Option<UserInfo>,
    /// `playerObject != null`: Phase 8 owns the object (controller, ammo, animations)
    pub player_object: bool,
    // ---- BaseRpcNetPlayer
    pub network_player: Option<NetPlayer>,
    pub my_id: NetViewId,
    pub target_id: NetViewId,
    pub my_view: Option<ViewHandle>,
    pub target_view: Option<ViewHandle>,
    pub group: i32,
    pub remote_client_loaded: bool,
    pub is_loading_finished: bool,
    // ---- ServerNetPlayer
    pub guid: String,
    pub hash: String,
    pub kick_by_idle: bool,
    pub kick_by_ping: bool,
    pub add_mag_once: bool,
    pub spectator_timer: ETimer,
    pub idle_timer: ETimer,
    pub ping_time: f32,
    pub stats: Option<Stats>,
    /// `ServerNetPlayer.matchExpBonus` (TacticalConquest `AddExpForMatchEnd`; read by `MatchResultData`)
    pub match_exp_bonus: i32,
    /// `ServerNetPlayer.vip` (this life's VIP)
    pub vip: bool,
    /// `addHealthOnceByLife` / `setDamageWeaponReducer`
    pub add_health_once_by_life: bool,
    pub set_damage_weapon_reducer: bool,
    /// `BaseNetPlayer.BleedingTimer`
    pub bleeding_timer: ETimer,
    pub disconnect_after_save: bool,
    pub can_spawn: bool,
    pub save_profile_timer: f32,
    pub actions: VecDeque<Action>,
    pub free_to_actions: bool,
    pub profile_loaded: bool,
    pub keepalive_disconnected: bool,
    pub keepalive_timer: f32,
    pub ac_emu: i32,
    pub ac_violation: i32,
    pub disconnecting: bool,
    pub respawn_time: i32,
    pub set_respawn_time_first_time: bool,
    pub cheat_buttons: i32,
    pub player_state: i32,
    pub is_bot: bool,
    /// events.rs (not in the game): when the join was logged (`now_f`), None = not in yet / a bot
    pub joined_at: Option<f32>,
    // ---- Phase 8: commands, input, the object's state
    /// `UC` (`ServerCmdCollector`)
    pub uc: crate::movement::CmdCollector,
    /// `UInput`
    pub u_input: crate::movement::CwInput,
    /// `cached_cmd` (the idle check's last command)
    pub cached_cmd: cw_wire::serializables::PlayerCmd,
    // ---- Phase 9: aim / fire input and the hit bookkeeping
    /// `getTime`, `cTime` (`ChangeAim`'s aim start, wall clock)
    pub get_time: bool,
    pub c_time: f32,
    /// `rightClick`
    pub right_click: crate::gfx::Alpha,
    /// `_shotTimer` (the AN-94 burst)
    pub shot_timer: GTimer,
    /// `_reloadStartTime`, `_sendOne`, `_sendTwo` (`SendAdditionalReload`)
    pub reload_start_time: f32,
    pub send_one: bool,
    pub send_two: bool,
    /// `equiped` (the last `Ammo.state.equiped`, kept by `KillPlayer`)
    pub equiped: i32,
    /// `lastHitted`
    pub last_hitted: Option<PlayerKey>,
    /// `assistData` (insertion order: the C# only adds and clears)
    pub assist_data: Vec<(PlayerKey, DamageByWeapon)>,
    /// `_totalTakenDamage`
    pub total_taken_damage: f32,
    /// `victimList`
    pub victim_list: VecDeque<i32>,
    /// `fullBag`
    pub full_bag: i32,
    /// `LastExpMult` (`Skills`)
    pub last_exp_mult: i32,
    /// `hasAntiFlareLens`
    pub has_anti_flare_lens: bool,
    /// `_reviveTime`
    pub revive_time: f32,
    /// `_hightlitedTime`
    pub hightlited_time: f32,
}

impl ServerNetPlayer {
    /// a freshly instantiated pool object (field initializers of the three classes + `PoolItem.itemActive = false`)
    pub fn new_inactive() -> Self {
        Self {
            active: false, joined_at: None, player_info: PlayerInfo::default(), update: 1, loading_state: LoadingState::None,
            primary_mods: String::new(), secondary_mods: String::new(), weapon_kit: 0, secondary_index: 127, primary_index: 127,
            secondary_mod: false, primary_mod: false, exp_mult: 1, weapon_exp_mult: 1, boots: 1.0, frog: 1.0, explosive_damage_mult: 1.0,
            grenade_damage_mult: 1.0, grenade_explosion_radius_mult: 1.0, f_talk_time: 0.0, i_chat_message_counter: 0, plant_mult: 1.0,
            difuse_mult: 1.0, wtask_mult: 1.0, achievements_mult: 1.0, immortality_time: 2.0, immortal_timer: ETimer::default(), regen: ETimer::default(),
            is_first_spawn: true, start_suspect_cooldown: cvars::START_SUSPECT_COOLDOWN_TIME, suspect_cooldown: cvars::SUSPECT_COOLDOWN_TIME, packet_num: 0, clan_buff_distance: 0, clan_buff_self: 0, clan_buff_teammate: 0, clan_composite_buff: 0,
            clan_composite_buff_item: 0, user_info: None, player_object: false,
            network_player: None, my_id: NetViewId::default(), target_id: NetViewId::default(), my_view: None, target_view: None,
            group: cvars::NO_ID, remote_client_loaded: false, is_loading_finished: false,
            guid: String::new(), hash: String::new(), kick_by_idle: false, kick_by_ping: false, add_mag_once: false, spectator_timer: ETimer::default(),
            idle_timer: ETimer::default(), ping_time: -1.0, stats: None, match_exp_bonus: 0, vip: false, add_health_once_by_life: false, set_damage_weapon_reducer: false, bleeding_timer: ETimer::default(), disconnect_after_save: false, can_spawn: false, save_profile_timer: 0.0,
            actions: VecDeque::new(), free_to_actions: true, profile_loaded: false, keepalive_disconnected: false, keepalive_timer: cvars::KEEPALIVE_TIMER_VALUE,
            ac_emu: 0, ac_violation: 0, disconnecting: false, respawn_time: -1, set_respawn_time_first_time: true, cheat_buttons: 0, player_state: 0, is_bot: false,
            uc: Default::default(), u_input: Default::default(), cached_cmd: Default::default(), revive_time: 0.0, hightlited_time: 0.0,
            get_time: false, c_time: 0.0, right_click: Default::default(), shot_timer: GTimer::default(), reload_start_time: -1.0, send_one: false,
            send_two: false, equiped: 2, last_hitted: None, assist_data: Vec::new(), total_taken_damage: 0.0, victim_list: VecDeque::new(), full_bag: 0, last_exp_mult: crate::enums::skills::none, has_anti_flare_lens: false,
        }
    }

    /// `ServerNetPlayer.OnPoolSpawn` (ServerNetPlayer.cs, `Pool.Next` runs it before `itemActive = true`): `time` is `GameTime.time`
    pub fn on_pool_spawn(&mut self, time: f32) {
        self.save_profile_timer = time + cvars::SAVE_PROFILE_TIMEOUT;
        self.user_info = Some(UserInfo::new());
        self.stats = Some(Stats::new());
        self.active = true;
    }

    /// `ServerNetPlayer.OnPoolDespawn` -> `BaseRpcNetPlayer.OnPoolDespawn` -> `BaseNetPlayer.OnPoolDespawn`, in the C# order. The
    /// views are destroyed by the caller (`DestroyViews` needs `GameNet`); fields the C# does not reset are not reset here either
    /// (`guid`, `profile_loaded`, `actions`, `respawn_time`, `set_respawn_time_first_time`, `primary_mods`, `secondary_mods`,
    /// `weapon_kit`, `player_state`, `save_profile_timer`, ...: a pooled player reused for the next join keeps them).
    pub fn on_pool_despawn_resets(&mut self) {
        // ServerNetPlayer.OnPoolDespawn, before base
        self.hash.clear();
        // BestWeaponStatistic.Clear(): Phase 11
        self.spectator_timer = ETimer::default();
        self.victim_list = VecDeque::new();
        self.kick_by_idle = false;
        self.kick_by_ping = false;
        self.ping_time = -1.0;
        self.stats = None;
        self.user_info = None;
        self.idle_timer = ETimer::default();
        // hitBody = null; cached_cmd.Clear() (below)
        self.vip = false;
        self.total_taken_damage = 0.0;
        self.assist_data.clear();
        self.keepalive_disconnected = false;
        self.keepalive_timer = cvars::KEEPALIVE_TIMER_VALUE;
        self.ac_emu = 0;
        self.ac_violation = 0;
        self.disconnecting = false;
        self.disconnect_after_save = false;
        self.can_spawn = false;
        self.add_mag_once = false;
        // BaseRpcNetPlayer.OnPoolDespawn (DestroyViews done by the caller)
        self.remote_client_loaded = false;
        if let Some(np) = self.network_player {
            if np.is_virtual() { self.my_id = NetViewId::default(); self.target_id = NetViewId::default(); }
            self.network_player = None;
        }
        self.my_view = None;
        self.target_view = None;
        self.group = cvars::NO_ID;
        // BaseNetPlayer.OnPoolDespawn
        self.packet_num = 0;
        // DespawnPlayerObject() runs first in the C#: see World::despawn_player_object (`FreeToActions = true` is part of it)
        self.clan_composite_buff = 0;
        self.clan_composite_buff_item = 0;
        self.clan_buff_self = 0;
        self.clan_buff_distance = 0;
        self.clan_buff_teammate = 0;
        self.player_object = false;
        self.player_info.clear();
        self.update = 1;
        self.loading_state = LoadingState::None;
        self.equiped = 2;
        self.secondary_index = 127;
        self.primary_index = 127;
        self.secondary_mod = false;
        self.primary_mod = false;
        self.exp_mult = 1;
        self.weapon_exp_mult = 1;
        self.boots = 1.0;
        self.frog = 1.0;
        self.explosive_damage_mult = 1.0;
        self.grenade_damage_mult = 1.0;
        self.grenade_explosion_radius_mult = 1.0;
        self.right_click = Default::default();
        self.f_talk_time = 0.0;
        self.i_chat_message_counter = 0;
        self.plant_mult = 1.0;
        self.difuse_mult = 1.0;
        self.wtask_mult = 1.0;
        self.achievements_mult = 1.0;
        self.immortality_time = 2.0;
        self.immortal_timer = ETimer::default();
        self.regen = ETimer::default();
        self.is_first_spawn = true;
        // back in ServerNetPlayer.OnPoolDespawn
        self.user_info = Some(UserInfo::new());
        self.stats = Some(Stats::new());
        self.cheat_buttons = 0;
        self.is_bot = false;
        self.cached_cmd.clear();
        self.hightlited_time = 0.0;
        self.active = false;
    }

    pub fn is_spectactor(&self) -> bool { self.player_info.player_type == cw_wire::serializables::consts::PLAYER_TYPE_SPECTACTOR }
    pub fn is_bear(&self) -> bool { self.player_info.player_type == cw_wire::serializables::consts::PLAYER_TYPE_BEAR }
    pub fn is_alive(&self) -> bool { !self.player_info.dead }
    pub fn is_dead_or_spectactor(&self) -> bool { !self.is_alive() || self.is_spectactor() }
    /// `ServerNetPlayer.ShouldDisconnect`
    pub fn should_disconnect(&self) -> bool { self.disconnect_after_save }
    /// `ServerNetPlayer.CanSpawn` getter
    pub fn can_spawn(&self) -> bool { self.can_spawn && !self.should_disconnect() }
    /// `BaseNetPlayer.Nick`
    pub fn nick(&self) -> String { if self.player_info.nick == "unknown" { String::new() } else { self.player_info.nick.clone() } }
    /// `BaseNetPlayer.UserID` (`-1` while the nick is still "unknown")
    pub fn user_id(&self) -> i32 { if self.player_info.nick == "unknown" { -1 } else { self.player_info.user_id } }
    /// `BaseNetPlayer.Points`: 0 while the nick is still "unknown"
    pub fn points(&self) -> i32 { if self.player_info.nick != "unknown" { self.player_info.points } else { 0 } }
    /// `BaseNetPlayer.ID`
    pub fn id(&self) -> i32 { self.player_info.player_id }
}
