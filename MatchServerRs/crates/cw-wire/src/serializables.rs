//! The `cwNetworkSerializable` types the server reads or writes (Game/Assembly-CSharp/*.cs), field order and widths as
//! in the C#. Enum fields are kept as raw ints (a client can send any value; the C# casts without checking), with the
//! names in [`consts`]. Fields that never reach the wire are kept so the game layer can use these as its state types.
use crate::buffer::WireError;
use crate::network_stream::{BoolToInt, CwNetworkSerializable, ENetworkStream, UpdateType};
use cw_math::Vector3;

/// enum values (Game/Assembly-CSharp/*.cs)
pub mod consts {
    /// `IDUtil.NoID` (IDUtil.cs)
    pub const NO_ID: i32 = -1;
    /// `PlayerType` (PlayerType.cs)
    pub const PLAYER_TYPE_BEAR: i32 = 0;
    pub const PLAYER_TYPE_USEC: i32 = 1;
    pub const PLAYER_TYPE_SPECTACTOR: i32 = 2;
    /// `EntityType` (EntityType.cs)
    pub const ENTITY_NONE: i32 = -1;
    pub const ENTITY_PLAYER: i32 = 0;
    pub const ENTITY_GRENADE: i32 = 1;
    pub const ENTITY_MORTAR: i32 = 2;
    pub const ENTITY_SONAR: i32 = 3;
    pub const ENTITY_PLACEMENT: i32 = 4;
    pub const ENTITY_BEACON: i32 = 5;
    pub const ENTITY_TACTICAL_POINT: i32 = 6;
    /// `JumpState` (JumpState.cs)
    pub const JUMP_UP: i32 = 0;
    pub const JUMP_NONE: i32 = 3;
    /// `PlacementType.end` (PlacementType.cs)
    pub const PLACEMENT_TYPE_END: i32 = 3;
    /// `TacticalPointState.neutral` (TacticalPointState.cs)
    pub const TACTICAL_POINT_NEUTRAL: i32 = 1;
    /// `Buffs.none` (Buffs.cs)
    pub const BUFFS_NONE: i32 = 1;
    /// the "no weapon" index of `AmmoState.primaryIndex` / `secondaryIndex` (AmmoState.cs)
    pub const NO_WEAPON_INDEX: i32 = 127;
    /// `CVars.g_baseHealthAmount` (CVars.cs)
    pub const G_BASE_HEALTH_AMOUNT: f32 = 100.0;
}
use consts::*;

/// C# `(short)floatValue`: the saturating float -> int conversion (.NET 9+), then truncation to 16 bits
fn float_to_short(f: f32) -> i16 { (f as i32) as i16 }

// ------------------------------------------------------------------------------------------------ InvokerState
/// `InvokerStateKey` (InvokerStateKey.cs)
#[derive(Clone, Debug, Default, PartialEq)]
pub struct InvokerStateKey { pub name: String, pub elapsed: f32 }

impl CwNetworkSerializable for InvokerStateKey {
    /// InvokerStateKey.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { s.ser_string(&mut self.name)?; s.ser_float(&mut self.elapsed); Ok(()) }
    /// InvokerStateKey.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { s.ser_string(&mut self.name)?; s.ser_float(&mut self.elapsed); Ok(()) }
}

/// `InvokerState` (InvokerState.cs): `keys` is a `ClassArray<InvokerStateKey>(16)`, a 16-slot ring: `Add` on a full array
/// first removes index 0. `Length` is the number of used slots.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct InvokerState { pub keys: Vec<InvokerStateKey> }

/// `ClassArray<T>` capacity used by `InvokerState` (`new ClassArray<InvokerStateKey>(16)`)
pub const INVOKER_KEYS_CAPACITY: usize = 16;

impl InvokerState {
    /// `ClassArray.Add` (ClassArray.cs): drops the oldest entry when full
    pub fn add_key(&mut self, k: InvokerStateKey) {
        if self.keys.len() == INVOKER_KEYS_CAPACITY { self.keys.remove(0); }
        self.keys.push(k);
    }
    /// InvokerState.Clear
    pub fn clear(&mut self) { self.keys.clear(); }
}

impl CwNetworkSerializable for InvokerState {
    /// InvokerState.Serialize: `short v = keys.Length`, then `Serialize(ref ClassArray)` writes each key
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut v = self.keys.len() as i16;
        s.ser_short(&mut v);
        for k in self.keys.iter_mut() { k.serialize(s)?; }
        Ok(())
    }
    /// InvokerState.Deserialize: `short v` is read, `keys` is cleared and refilled with `v` cleared entries (a ring of 16:
    /// at most the last 16 stay), then `Serialize(ref keys)` reads `keys.Length` entries
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut v = self.keys.len() as i16;
        s.ser_short(&mut v);
        self.keys.clear();
        for _ in 0..v.max(0) { self.add_key(InvokerStateKey::default()); }
        for k in self.keys.iter_mut() { k.deserialize(s)?; }
        Ok(())
    }
}

// ------------------------------------------------------------------------------------------------ WeaponState
/// `WeaponState` (WeaponState.cs)
#[derive(Clone, Debug, Default, PartialEq)]
pub struct WeaponState {
    pub is_mod: bool, pub single_shot: bool, pub bag_size: i32, pub clips: i32, pub repair_info: f32, pub need_reload: bool,
    pub mods: String, pub g: InvokerState,
}

impl CwNetworkSerializable for WeaponState {
    /// WeaponState.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_bool(&mut self.is_mod);
        s.ser_bool(&mut self.single_shot);
        let mut sb = self.bag_size as i16; s.ser_short(&mut sb);
        let mut sc = self.clips as i16; s.ser_short(&mut sc);
        s.ser_float(&mut self.repair_info);
        s.ser_bool(&mut self.need_reload);
        s.ser_string(&mut self.mods)?;
        if s.is_full_update() { self.g.serialize(s)?; }
        Ok(())
    }
    /// WeaponState.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_bool(&mut self.is_mod);
        s.ser_bool(&mut self.single_shot);
        let mut sb = 0i16; s.ser_short(&mut sb); self.bag_size = sb as i32;
        let mut sc = 0i16; s.ser_short(&mut sc); self.clips = sc as i32;
        s.ser_float(&mut self.repair_info);
        s.ser_bool(&mut self.need_reload);
        s.ser_string(&mut self.mods)?;
        if s.is_full_update() { self.g.deserialize(s)?; }
        Ok(())
    }
}
impl WeaponState {
    /// WeaponState.Clear
    pub fn clear(&mut self) { *self = Self::default(); }
}

// ------------------------------------------------------------------------------------------------ AmmoState
/// `AmmoState` (AmmoState.cs). `equiped` / `pre_support_equiped` are `WeaponEquipedState` ints.
#[derive(Clone, Debug, PartialEq)]
pub struct AmmoState {
    pub equiped: i32, pub pre_support_equiped: i32,
    pub primary_index: i32, pub primary_mod: bool, pub primary_state: WeaponState,
    pub secondary_index: i32, pub secondary_mod: bool, pub secondary_state: WeaponState,
    pub random_seed: i32, pub grenade_count: i32, pub is_aim: bool, pub support_ready: bool,
    pub server_reload_start: bool, pub block_fire_by_server: bool, pub weapon_kit: i32, pub g: InvokerState,
}
impl Default for AmmoState {
    fn default() -> Self {
        Self { equiped: 0, pre_support_equiped: 0, primary_index: NO_WEAPON_INDEX, primary_mod: false, primary_state: WeaponState::default(),
            secondary_index: NO_WEAPON_INDEX, secondary_mod: false, secondary_state: WeaponState::default(), random_seed: 0,
            grenade_count: 0, is_aim: false, support_ready: false, server_reload_start: false, block_fire_by_server: false,
            weapon_kit: 0, g: InvokerState::default() }
    }
}
impl AmmoState {
    /// AmmoState.Clear
    pub fn clear(&mut self) { *self = Self::default(); }
}
impl CwNetworkSerializable for AmmoState {
    /// AmmoState.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut b = BoolToInt::new(0);
        let mut v = self.equiped as u16; s.ser_char(&mut v);
        let mut s_sec = self.secondary_index as i16; s.ser_short(&mut s_sec);
        b.push(self.secondary_mod); b.push(self.primary_mod); b.push(self.is_aim); b.push(self.support_ready); b.push(self.server_reload_start);
        s.ser_int(&mut b.compressed);
        if self.secondary_index != NO_WEAPON_INDEX { self.secondary_state.serialize(s)?; }
        let mut s_pri = self.primary_index as i16; s.ser_short(&mut s_pri);
        if self.primary_index != NO_WEAPON_INDEX { self.primary_state.serialize(s)?; }
        s.ser_int(&mut self.random_seed);
        let mut s_gren = self.grenade_count as i16; s.ser_short(&mut s_gren);
        let mut s_kit = self.weapon_kit as i16; s.ser_short(&mut s_kit);
        if s.is_full_update() { self.g.serialize(s)?; }
        Ok(())
    }
    /// AmmoState.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut b = BoolToInt::new(5);
        let mut v = self.equiped as u16; s.ser_char(&mut v);
        self.equiped = v as i32;
        let mut s_sec = 0i16; s.ser_short(&mut s_sec); self.secondary_index = s_sec as i32;
        s.ser_int(&mut b.compressed);
        self.server_reload_start = b.pop();
        self.support_ready = b.pop();
        self.is_aim = b.pop();
        self.primary_mod = b.pop();
        self.secondary_mod = b.pop();
        if self.secondary_index != NO_WEAPON_INDEX { self.secondary_state.clear(); self.secondary_state.deserialize(s)?; }
        let mut s_pri = 0i16; s.ser_short(&mut s_pri); self.primary_index = s_pri as i32;
        if self.primary_index != NO_WEAPON_INDEX { self.primary_state.clear(); self.primary_state.deserialize(s)?; }
        s.ser_int(&mut self.random_seed);
        let mut s_gren = 0i16; s.ser_short(&mut s_gren); self.grenade_count = s_gren as i32;
        let mut s_kit = 0i16; s.ser_short(&mut s_kit); self.weapon_kit = s_kit as i32;
        if s.is_full_update() { self.g.deserialize(s)?; }
        Ok(())
    }
}

// ------------------------------------------------------------------------------------------------ MoveState
/// `MoveState` (MoveState.cs). `jump_state`: `JumpState` int. `speed_reducer`, `sprint_delay`, `wind` are not serialized.
#[derive(Clone, Debug, PartialEq)]
pub struct MoveState {
    pub pos: Vector3, pub euler: Vector3, pub velocity: Vector3, pub jump_reducer: f32, pub speed_reducer: f32, pub sprint_delay: f32,
    pub is_sprint: bool, pub is_walk: bool, pub is_seat: bool, pub is_grounded: bool, pub is_fly: bool, pub sit_time: f32,
    pub move_dir: Vector3, pub hi_pos: f32, pub jump_state: i32, pub wind: Vector3,
}
impl Default for MoveState {
    /// the field initializers (= `Clear`)
    fn default() -> Self {
        Self { pos: Vector3::ZERO, euler: Vector3::new(270.0, 0.0, 0.0), velocity: Vector3::ZERO, jump_reducer: 1.0, speed_reducer: 1.0,
            sprint_delay: 1.0, is_sprint: false, is_walk: false, is_seat: false, is_grounded: false, is_fly: false, sit_time: 0.1,
            move_dir: Vector3::ZERO, hi_pos: f32::NAN, jump_state: JUMP_NONE, wind: Vector3::ZERO }
    }
}
impl MoveState {
    /// MoveState.Clear
    pub fn clear(&mut self) { *self = Self::default(); }
}
impl CwNetworkSerializable for MoveState {
    /// MoveState.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut b = BoolToInt::new(0);
        s.serialize_pos(&mut self.pos);
        s.ser_vector3(&mut self.euler);
        s.serialize_pos(&mut self.velocity);
        s.ser_float(&mut self.jump_reducer);
        b.push(self.is_sprint); b.push(self.is_seat); b.push(self.is_walk); b.push(self.is_grounded); b.push(self.is_fly);
        s.ser_int(&mut b.compressed);
        s.ser_float(&mut self.sit_time);
        s.serialize_pos(&mut self.move_dir);
        s.ser_float(&mut self.hi_pos);
        let mut v = self.jump_state; s.ser_int(&mut v);
        Ok(())
    }
    /// MoveState.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut b = BoolToInt::new(5);
        s.serialize_pos(&mut self.pos);
        s.ser_vector3(&mut self.euler);
        s.serialize_pos(&mut self.velocity);
        s.ser_float(&mut self.jump_reducer);
        s.ser_int(&mut b.compressed);
        self.is_fly = b.pop(); self.is_grounded = b.pop(); self.is_walk = b.pop(); self.is_seat = b.pop(); self.is_sprint = b.pop();
        s.ser_float(&mut self.sit_time);
        s.serialize_pos(&mut self.move_dir);
        s.ser_float(&mut self.hi_pos);
        let mut v = 0; s.ser_int(&mut v); self.jump_state = v;
        Ok(())
    }
}

// ------------------------------------------------------------------------------------------------ PlayerCmd
/// `PlayerCmd` (PlayerCmd.cs)
#[derive(Clone, Debug, PartialEq)]
pub struct PlayerCmd { pub number: i32, pub buttons: i32, pub cheat_buttons: i32, pub half_ping: f32, pub packet_latency: f32, pub euler: Vector3 }
impl Default for PlayerCmd {
    fn default() -> Self { Self { number: NO_ID, buttons: 0, cheat_buttons: 0, half_ping: 0.0, packet_latency: 0.0, euler: Vector3::ZERO } }
}
impl PlayerCmd {
    /// PlayerCmd.Clear (note: `number = 0`, unlike the field initializer)
    pub fn clear(&mut self) { *self = PlayerCmd { number: 0, ..Default::default() }; }
}
impl CwNetworkSerializable for PlayerCmd {
    /// PlayerCmd.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_int(&mut self.number); s.ser_vector3(&mut self.euler); s.ser_int(&mut self.buttons);
        s.ser_int(&mut self.cheat_buttons); s.ser_float(&mut self.half_ping);
        Ok(())
    }
    /// PlayerCmd.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_int(&mut self.number); s.ser_vector3(&mut self.euler); s.ser_int(&mut self.buttons);
        s.ser_int(&mut self.cheat_buttons); s.ser_float(&mut self.half_ping);
        self.packet_latency = self.half_ping + s.half_ping;
        Ok(())
    }
}

/// BaseCmdCollector.Serialize's wire part (BaseCmdCollector.cs): an int count, then each cmd. (The C# then calls
/// `cmds.Clear()`; that is the caller's.)
pub fn base_cmd_collector_serialize(s: &mut ENetworkStream, cmds: &mut [PlayerCmd]) -> Result<(), WireError> {
    let mut v = cmds.len() as i32;
    s.ser_int(&mut v);
    for c in cmds.iter_mut() { c.serialize(s)?; }
    Ok(())
}
/// BaseCmdCollector.Deserialize's wire part: reads the count, then each cmd into a cleared `PlayerCmd` and adds
/// `(float)(v + CVars.s_cmdTune) / (float)CVars.g_tickrate` to its `packetLatency`. `g_tickrate` (55) and `s_cmdTune` (-2)
/// are `CVars` values the caller passes. Returns the cmds in order, for `Push`.
pub fn base_cmd_collector_deserialize(s: &mut ENetworkStream, g_tickrate: i32, s_cmd_tune: i32) -> Result<Vec<PlayerCmd>, WireError> {
    let mut v = 0;
    s.ser_int(&mut v);
    let mut out = Vec::new();
    for _ in 0..v.max(0) {
        let mut c = PlayerCmd::default();
        c.clear();
        c.deserialize(s)?;
        c.packet_latency = c.packet_latency + v.wrapping_add(s_cmd_tune) as f32 / g_tickrate as f32;
        out.push(c);
    }
    Ok(out)
}

// ------------------------------------------------------------------------------------------------ EntityState
/// `EntityState` (EntityState.cs). `type_`: `EntityType` int, `placement_state`: `PlacementState` int, `point_type`:
/// `PlacementType` int, `tactical_point_state`: `TacticalPointState` int.
#[derive(Clone, Debug, PartialEq)]
pub struct EntityState {
    pub id: i32, pub type_: i32, pub pos: Vector3, pub euler: Vector3, pub marker: bool, pub is_bear: bool, pub placement_state: i32,
    pub plaecement_progress: f32, pub player_id: i32, pub sonar_time: i32, pub point_type: i32, pub usec_count: i32, pub bear_count: i32,
    pub players_needed: i32, pub tactical_point_state: i32, pub tactical_point_num: i32, pub capture_progress: f32,
    pub seconds_for_next_point_add: f32, pub time: f32,
}
impl Default for EntityState {
    fn default() -> Self {
        Self { id: NO_ID, type_: ENTITY_NONE, pos: Vector3::ZERO, euler: Vector3::ZERO, marker: false, is_bear: false, placement_state: 0,
            plaecement_progress: 0.0, player_id: NO_ID, sonar_time: 0, point_type: PLACEMENT_TYPE_END, usec_count: 0, bear_count: 0,
            players_needed: 0, tactical_point_state: TACTICAL_POINT_NEUTRAL, tactical_point_num: 0, capture_progress: 0.0,
            seconds_for_next_point_add: 0.0, time: 0.0 }
    }
}
impl EntityState {
    fn ser_placement_like(&mut self, s: &mut ENetworkStream) {
        s.serialize_pos(&mut self.pos); s.ser_vector3(&mut self.euler); s.ser_bool(&mut self.marker); s.ser_bool(&mut self.is_bear);
        s.ser_int(&mut self.player_id);
    }
}
impl CwNetworkSerializable for EntityState {
    /// EntityState.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_int(&mut self.id);
        let mut v = self.type_; s.ser_int(&mut v);
        if self.type_ == ENTITY_PLACEMENT {
            self.ser_placement_like(s);
            let mut v2 = self.placement_state as u16; s.ser_char(&mut v2);
            s.ser_float(&mut self.plaecement_progress);
            s.ser_int(&mut self.sonar_time);
            s.ser_enum(&mut self.point_type);
        }
        if self.type_ == ENTITY_TACTICAL_POINT {
            let mut v3 = self.tactical_point_state;
            s.ser_int(&mut self.tactical_point_num); s.ser_float(&mut self.capture_progress); s.ser_int(&mut v3);
            s.ser_int(&mut self.usec_count); s.ser_int(&mut self.bear_count); s.ser_int(&mut self.players_needed);
        }
        if self.type_ == ENTITY_GRENADE || self.type_ == ENTITY_MORTAR || self.type_ == ENTITY_SONAR || self.type_ == ENTITY_BEACON {
            self.ser_placement_like(s);
            s.ser_int(&mut self.sonar_time);
        }
        Ok(())
    }
    /// EntityState.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_int(&mut self.id);
        let mut v = 0; s.ser_int(&mut v); self.type_ = v;
        if self.type_ == ENTITY_PLACEMENT {
            self.ser_placement_like(s);
            let mut v2 = 0u16; s.ser_char(&mut v2); self.placement_state = v2 as i32;
            s.ser_float(&mut self.plaecement_progress);
            s.ser_int(&mut self.sonar_time);
            s.ser_enum(&mut self.point_type);
        }
        if self.type_ == ENTITY_TACTICAL_POINT {
            let mut v3 = 0;
            s.ser_int(&mut self.tactical_point_num); s.ser_float(&mut self.capture_progress); s.ser_int(&mut v3);
            self.tactical_point_state = v3;
            s.ser_int(&mut self.usec_count); s.ser_int(&mut self.bear_count); s.ser_int(&mut self.players_needed);
        }
        if self.type_ == ENTITY_GRENADE || self.type_ == ENTITY_MORTAR || self.type_ == ENTITY_SONAR || self.type_ == ENTITY_BEACON {
            self.ser_placement_like(s);
            s.ser_int(&mut self.sonar_time);
        }
        Ok(())
    }
}

// ------------------------------------------------------------------------------------------------ PlayerInfo
/// `PlayerInfo` (PlayerInfo.cs). `_nick` / `_health` are the `ObscuredString` / `ObscuredFloat` values.
/// `camouflages` is `null` in the C# until set (`Clear` sets it empty); writing a null string throws there, so it
/// is a plain `String` here.
#[derive(Clone, Debug, PartialEq)]
pub struct PlayerInfo {
    pub nick: String, pub nick_color: String, pub clan_tag: String, pub is_host: bool, pub user_id: i32, pub player_id: i32,
    pub player_type: i32, pub player_class: i32, pub ping: i32, pub client_half_ping: f32, pub packet_latency: f32, pub is_suspected: bool,
    pub camouflages: String, pub health: f32, pub armor: f32, pub kill_count: i32, pub death_count: i32, pub level: i32, pub points: i32,
    pub buffs: i32, pub temporary_buff: i32, pub loading: i32, pub dead: bool, pub has_mortar: bool, pub has_sonar: bool,
    pub is_moderator: bool, pub number: i32, pub skills_infos: Vec<bool>, pub clan_skills_infos: Vec<bool>,
}
impl Default for PlayerInfo {
    /// the field initializers: nick "unknown", `NickColor` "#FFFFFF", `playerType = spectactor`, `dead = true`,
    /// health `CVars.g_baseHealthAmount`
    fn default() -> Self {
        Self { nick: "unknown".into(), nick_color: "#FFFFFF".into(), clan_tag: String::new(), is_host: false, user_id: NO_ID, player_id: NO_ID,
            player_type: PLAYER_TYPE_SPECTACTOR, player_class: 0, ping: 0, client_half_ping: 0.0, packet_latency: 0.0, is_suspected: false,
            camouflages: String::new(), health: G_BASE_HEALTH_AMOUNT, armor: 0.0, kill_count: 0, death_count: 0, level: 0, points: 0,
            buffs: BUFFS_NONE, temporary_buff: BUFFS_NONE, loading: 0, dead: true, has_mortar: false, has_sonar: false, is_moderator: false,
            number: NO_ID, skills_infos: Vec::new(), clan_skills_infos: Vec::new() }
    }
}
impl PlayerInfo {
    /// PlayerInfo.Clear
    pub fn clear(&mut self) { *self = Self::default(); }
}
impl CwNetworkSerializable for PlayerInfo {
    /// PlayerInfo.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        use UpdateType::FullUpdate as F;
        s.ser_obscured_int(&mut self.player_id);
        let mut c_player_type = self.player_type as u16; s.ser_char(&mut c_player_type);
        let mut b = BoolToInt::new(0);
        b.push(self.dead); b.push(self.has_mortar); b.push(self.has_sonar); b.push(self.is_moderator);
        s.ser_int(&mut b.compressed);
        s.ser_string_u(F, &mut self.nick)?;
        s.ser_string_u(F, &mut self.nick_color)?;
        s.ser_string_u(F, &mut self.clan_tag)?;
        s.ser_enum_u(F, &mut self.player_class);
        s.ser_bool_u(F, &mut self.is_host);
        s.ser_obscured_int_u(F, &mut self.user_id);
        s.ser_bool_array_u(F, &mut self.skills_infos)?;
        s.ser_bool_array_u(F, &mut self.clan_skills_infos)?;
        let mut clevel = self.level as u16; s.ser_char(&mut clevel);
        let mut c_ping = self.ping as u16; s.ser_char(&mut c_ping);
        if self.player_type != PLAYER_TYPE_SPECTACTOR {
            let mut s_health = float_to_short(self.health); s.ser_short(&mut s_health);
            let mut s_armor = float_to_short(self.armor); s.ser_short(&mut s_armor);
            let mut s_kill = self.kill_count as i16; s.ser_short(&mut s_kill);
            let mut s_death = self.death_count as i16; s.ser_short(&mut s_death);
            let mut cache_points = self.points; s.ser_int(&mut cache_points);
            s.ser_enum(&mut self.buffs);
            s.ser_int(&mut self.number);
        } else {
            s.ser_int(&mut self.loading);
        }
        s.ser_bool_u(F, &mut self.is_suspected);
        s.ser_string_u(F, &mut self.camouflages)?;
        Ok(())
    }
    /// PlayerInfo.Deserialize (the trailing `IsSuspected` / `Camouflages` reads sit in a `try { } catch (Exception) { }`)
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        use UpdateType::FullUpdate as F;
        s.ser_obscured_int(&mut self.player_id);
        let mut c_player_type = 0u16; s.ser_char(&mut c_player_type);
        self.player_type = c_player_type as i32;
        let mut b = BoolToInt::new(4);
        s.ser_int(&mut b.compressed);
        self.is_moderator = b.pop(); self.has_sonar = b.pop(); self.has_mortar = b.pop(); self.dead = b.pop();
        s.ser_string_u(F, &mut self.nick)?;
        s.ser_string_u(F, &mut self.nick_color)?;
        s.ser_string_u(F, &mut self.clan_tag)?;
        s.ser_enum_u(F, &mut self.player_class);
        s.ser_bool_u(F, &mut self.is_host);
        s.ser_obscured_int_u(F, &mut self.user_id);
        s.ser_bool_array_u(F, &mut self.skills_infos)?;
        s.ser_bool_array_u(F, &mut self.clan_skills_infos)?;
        let mut clevel = 0u16; s.ser_char(&mut clevel); self.level = clevel as i32;
        let mut c_ping = 0u16; s.ser_char(&mut c_ping); self.ping = c_ping as i32;
        if self.player_type != PLAYER_TYPE_SPECTACTOR {
            let mut s_health = 0i16; s.ser_short(&mut s_health); self.health = s_health as f32;
            let mut s_armor = 0i16; s.ser_short(&mut s_armor); self.armor = s_armor as f32;
            let mut s_kill = 0i16; s.ser_short(&mut s_kill); self.kill_count = s_kill as i32;
            let mut s_death = 0i16; s.ser_short(&mut s_death); self.death_count = s_death as i32;
            let mut cache_points = 0; s.ser_int(&mut cache_points); self.points = cache_points;
            s.ser_enum(&mut self.buffs);
            s.ser_int(&mut self.number);
        } else {
            s.ser_int(&mut self.loading);
        }
        // C#: try { ... } catch (Exception) { }
        s.ser_bool_u(F, &mut self.is_suspected);
        let _ = s.ser_string_u(F, &mut self.camouflages);
        Ok(())
    }
}

// ------------------------------------------------------------------------------------------------ EntityPacket
/// `EntityPacket` (EntityPacket.cs): not serializable itself; the three parts go through their own streams
#[derive(Clone, Debug, Default, PartialEq)]
pub struct EntityPacket { pub player_info: PlayerInfo, pub move_state: MoveState, pub ammo_state: AmmoState, pub time: f32 }
impl EntityPacket {
    /// EntityPacket.Clear
    pub fn clear(&mut self) { self.player_info.clear(); self.move_state.clear(); self.ammo_state.clear(); self.time = 0.0; }
}

// ------------------------------------------------------------------------------------------------ small ones
/// `SkillInfo.Serialize/Deserialize` (SkillInfo.cs) and `ClanSkillInfo` (ClanSkillInfo.cs): one bool (`unlocked`)
pub fn skill_info_serialize(s: &mut ENetworkStream, unlocked: &mut bool) { s.ser_bool(unlocked); }

/// `TacticalPoint` (TacticalPoint.cs `Serialize`/`Deserialize`): the synced fields. `point_state`: `TacticalPointState` int.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct TacticalPointSync { pub bear_in: i32, pub usec_in: i32, pub capture_progress: f32, pub point_state: i32 }
impl CwNetworkSerializable for TacticalPointSync {
    /// TacticalPoint.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut v = self.bear_in as i16; let mut v2 = self.usec_in as i16;
        s.ser_short(&mut v); s.ser_short(&mut v2); s.ser_float(&mut self.capture_progress);
        let mut v3 = self.point_state; s.ser_int(&mut v3);
        Ok(())
    }
    /// TacticalPoint.Deserialize (`lastState = pointState` is the game's)
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let (mut v, mut v2) = (0i16, 0i16);
        s.ser_short(&mut v); self.bear_in = v as i32;
        s.ser_short(&mut v2); self.usec_in = v2 as i32;
        s.ser_float(&mut self.capture_progress);
        let mut v3 = 0; s.ser_int(&mut v3); self.point_state = v3;
        Ok(())
    }
}

/// `BoolArray` (DataTypes/BoolArray.cs). Both directions write/read `_intCapacity` ints from `mass`, whatever its length:
/// a `_intCapacity` larger than `mass` is an IndexOutOfRangeException (an error here).
#[derive(Clone, Debug, PartialEq)]
pub struct BoolArray { size: i32, mass: Vec<i32>, int_capacity: i32 }
impl BoolArray {
    /// `BoolArray(int size)`: `_intCapacity = 32`, `ceil(size / 32)` ints
    pub fn new(size: i32) -> Self {
        let mut n = size / 32;
        if size % 32 != 0 { n += 1; }
        Self { size, mass: vec![0; n.max(0) as usize], int_capacity: 32 }
    }
    /// `Lenght`
    pub fn len(&self) -> i32 { self.size }
    pub fn mass(&self) -> &[i32] { &self.mass }
    pub fn mass_mut(&mut self) -> &mut Vec<i32> { &mut self.mass }
}
impl CwNetworkSerializable for BoolArray {
    /// BoolArray.Serialize
    fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        s.ser_int(&mut self.int_capacity);
        for i in 0..self.int_capacity.max(0) as usize {
            match self.mass.get_mut(i) { Some(m) => s.ser_int(m), None => return Err(WireError::BadData("IndexOutOfRange")) }
        }
        Ok(())
    }
    /// BoolArray.Deserialize
    fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { self.serialize(s) }
}

/// An entity with an id and a type, for `ArrayUtility.SerializeList` (`cwID`, `cwEntityType`)
pub trait EntityListItem: CwNetworkSerializable { fn id(&self) -> i32; fn entity_type(&self) -> i32; }

/// `ArrayUtility.SerializeList` (ArrayUtility.cs): short count, then per item its id (int), its `EntityType` (int) and its
/// own serialization. (`DeserializeList` creates and destroys game objects: the game layer's, on top of
/// `ENetworkStream`.)
pub fn serialize_list<T: EntityListItem>(s: &mut ENetworkStream, list: &mut [T]) -> Result<(), WireError> {
    let mut v = list.len() as i16;
    s.ser_short(&mut v);
    for item in list.iter_mut() {
        let mut v2 = item.id(); s.ser_int(&mut v2);
        let mut v3 = item.entity_type(); s.ser_enum(&mut v3);
        item.serialize(s)?;
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::buffer::WireReader;

    fn write<T: CwNetworkSerializable>(t: &mut T, u: UpdateType) -> Vec<u8> {
        let mut s = ENetworkStream::new_writer(u);
        t.serialize(&mut s).unwrap();
        s.into_written()
    }
    fn reader(b: &[u8]) -> ENetworkStream<'_> { ENetworkStream::new_reader(WireReader::new(b), 10.0, 9.5) }

    #[test]
    fn bool_to_int_push_pop() {
        let mut b = BoolToInt::new(0);
        for v in [true, false, true, true, false] { b.push(v); }
        assert_eq!(b.compressed, 0b01101);
        let mut r = BoolToInt::new(5); r.compressed = b.compressed;
        assert_eq!([r.pop(), r.pop(), r.pop(), r.pop(), r.pop()], [false, true, true, false, true]);
        assert_eq!(r.compressed, 0b10010); // Pop XORs the bit (C# quirk): a 0 bit becomes 1
        let mut f = BoolToInt::new(32); assert!(f.is_full() && !f.push(true));
        assert!(!BoolToInt::new(0).pop());
    }
    #[test]
    fn update_header_and_gates() {
        let b = ENetworkStream::new_writer(UpdateType::FullUpdate).into_written();
        assert_eq!(b, vec![2, 0, 0, 0]);
        let s = reader(&b);
        assert!(s.is_full_update() && !s.is_no_update());
        assert!((s.half_ping - 0.5).abs() < 1e-6);
        let b = ENetworkStream::new_writer(UpdateType::NoUpdate).into_written();
        assert!(reader(&b).is_no_update());
    }
    #[test]
    fn string_layout_and_round_trip() {
        let mut w = ENetworkStream::new_writer(UpdateType::NoUpdate);
        let mut a = "Añ😀".to_string(); w.ser_string(&mut a).unwrap();
        let bytes = w.into_written();
        // 4 update + 4 byte count (A, n-tilde, surrogate pair = 8 bytes) + 8 chars of 2 bytes
        assert_eq!(&bytes[4..8], &8i32.to_le_bytes());
        assert_eq!(&bytes[8..12], &[0x41, 0, 0, 0]); // 'A' = bytes 0x41,0x00 each as a u16
        assert_eq!(bytes.len(), 8 + 16);
        let mut r = reader(&bytes); let mut o = String::new(); r.ser_string(&mut o).unwrap();
        assert_eq!(o, "Añ😀");
        // the reader unescapes
        let mut w = ENetworkStream::new_writer(UpdateType::NoUpdate);
        let mut a = "a%20b%C3%A9%FF".to_string(); w.ser_string(&mut a).unwrap();
        let b = w.into_written();
        let mut o = String::new(); reader(&b).ser_string(&mut o).unwrap();
        assert_eq!(o, "a bé%FF");
        // negative length
        let mut raw = vec![1, 0, 0, 0]; raw.extend_from_slice(&(-1i32).to_le_bytes());
        assert!(reader(&raw).ser_string(&mut String::new()).is_err());
    }
    #[test]
    fn move_state_round_trip() {
        let mut m = MoveState { pos: Vector3::new(1.0, 2.0, 3.0), euler: Vector3::new(4.0, 5.0, 6.0), velocity: Vector3::new(-1.0, 0.5, 2.0),
            jump_reducer: 0.5, is_sprint: true, is_seat: false, is_walk: true, is_grounded: true, is_fly: false, sit_time: 0.25,
            move_dir: Vector3::new(0.0, 0.0, 1.0), hi_pos: 1.75, jump_state: 1, ..Default::default() };
        let b = write(&mut m, UpdateType::Update);
        assert_eq!(b.len(), 4 + 3*4 + 3*4 + 3*4 + 4 + 4 + 4 + 3*4 + 4 + 4);
        assert_eq!(&b[4 + 36 + 4..4 + 36 + 8], &0b01101i32.to_le_bytes()); // sprint, walk, grounded: bits 0, 2, 3
        let mut o = MoveState::default();
        o.deserialize(&mut reader(&b)).unwrap();
        // speed_reducer, sprint_delay, wind are not on the wire
        assert_eq!(o, m);
        let mut n = MoveState::default(); assert!(n.hi_pos.is_nan());
        let b = write(&mut n, UpdateType::Update);
        let mut o = MoveState::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert!(o.hi_pos.is_nan() && o.euler == Vector3::new(270.0, 0.0, 0.0));
    }
    #[test]
    fn player_cmd_and_collector() {
        let mut c = PlayerCmd { number: 7, buttons: 5, cheat_buttons: 1, half_ping: 0.125, packet_latency: 9.0, euler: Vector3::new(1.0, 2.0, 3.0) };
        let b = write(&mut c, UpdateType::NoUpdate);
        let mut o = PlayerCmd::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!((o.number, o.buttons, o.cheat_buttons, o.half_ping, o.euler), (7, 5, 1, 0.125, c.euler));
        assert_eq!(o.packet_latency, 0.125 + 0.5);
        let mut s = ENetworkStream::new_writer(UpdateType::NoUpdate);
        let mut cmds = vec![c.clone(), c.clone()];
        base_cmd_collector_serialize(&mut s, &mut cmds).unwrap();
        let b = s.into_written();
        let got = base_cmd_collector_deserialize(&mut reader(&b), 55, -2).unwrap();
        assert_eq!(got.len(), 2);
        assert_eq!(got[0].packet_latency, (0.125f32 + 0.5) + 0.0 / 55.0); // (2 + -2) / 55
    }
    #[test]
    fn entity_state_round_trip_each_type() {
        for t in [ENTITY_PLACEMENT, ENTITY_TACTICAL_POINT, ENTITY_GRENADE, ENTITY_MORTAR, ENTITY_SONAR, ENTITY_BEACON, ENTITY_PLAYER] {
            let mut e = EntityState { id: 12, type_: t, pos: Vector3::new(1.0, 2.0, 3.0), euler: Vector3::new(0.0, 90.0, 0.0), marker: true,
                is_bear: true, placement_state: 3, plaecement_progress: 0.5, player_id: 4, sonar_time: 9, point_type: 1, usec_count: 2,
                bear_count: 3, players_needed: 4, tactical_point_state: 7, tactical_point_num: 2, capture_progress: 0.75, ..Default::default() };
            let b = write(&mut e, UpdateType::Update);
            let mut o = EntityState::default(); o.deserialize(&mut reader(&b)).unwrap();
            // fields of other types stay at their defaults on the reader
            let mut want = EntityState { id: 12, type_: t, ..Default::default() };
            match t {
                ENTITY_PLACEMENT => { want.pos = e.pos; want.euler = e.euler; want.marker = true; want.is_bear = true; want.player_id = 4; want.placement_state = 3; want.plaecement_progress = 0.5; want.sonar_time = 9; want.point_type = 1; }
                ENTITY_TACTICAL_POINT => { want.tactical_point_num = 2; want.capture_progress = 0.75; want.tactical_point_state = 7; want.usec_count = 2; want.bear_count = 3; want.players_needed = 4; }
                ENTITY_PLAYER => {}
                _ => { want.pos = e.pos; want.euler = e.euler; want.marker = true; want.is_bear = true; want.player_id = 4; want.sonar_time = 9; }
            }
            assert_eq!(o, want, "type {t}");
        }
    }
    #[test]
    fn weapon_and_ammo_state_round_trip() {
        let key = InvokerStateKey { name: "reload".into(), elapsed: 0.5 };
        let ws = WeaponState { is_mod: true, single_shot: false, bag_size: 30, clips: 4, repair_info: 0.9, need_reload: true, mods: "a,b".into(),
            g: InvokerState { keys: vec![key.clone()] } };
        let mut a = AmmoState { equiped: 1, primary_index: 3, primary_mod: true, primary_state: ws.clone(), secondary_index: 127, secondary_mod: true,
            random_seed: -99, grenade_count: 2, is_aim: true, support_ready: false, server_reload_start: true, weapon_kit: 5,
            g: InvokerState { keys: vec![key.clone(), key.clone()] }, ..Default::default() };
        for u in [UpdateType::FullUpdate, UpdateType::Update] {
            let b = write(&mut a, u);
            let mut o = AmmoState::default(); o.deserialize(&mut reader(&b)).unwrap();
            let mut want = a.clone();
            if u == UpdateType::Update { want.g = InvokerState::default(); want.primary_state.g = InvokerState::default(); }
            assert_eq!(o, want);
        }
        // secondary_index != 127 serializes the secondary state, bit layout: secondaryMod bit0, primaryMod bit1, aim bit2, ..., reload bit4
        a.secondary_index = 1; a.secondary_state = ws.clone();
        let b = write(&mut a, UpdateType::FullUpdate);
        let mut o = AmmoState::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!(o.secondary_state, ws);
        assert_eq!(&b[4 + 2 + 2..4 + 2 + 2 + 4], &0b10111i32.to_le_bytes());
    }
    #[test]
    fn invoker_state_ring_of_16() {
        let mut g = InvokerState::default();
        for i in 0..20 { g.add_key(InvokerStateKey { name: format!("k{i}"), elapsed: i as f32 }); }
        assert_eq!(g.keys.len(), 16);
        assert_eq!(g.keys[0].name, "k4");
        let mut s = ENetworkStream::new_writer(UpdateType::NoUpdate);
        g.serialize(&mut s).unwrap();
        let b = s.into_written();
        let mut o = InvokerState::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!(o, g);
    }
    #[test]
    fn player_info_round_trip_player_and_spectator() {
        let mut p = PlayerInfo { nick: "Zoë".into(), nick_color: "#FF0000".into(), clan_tag: "CW".into(), is_host: true, user_id: 123456, player_id: 3,
            player_type: PLAYER_TYPE_USEC, player_class: 4, level: 40, ping: 77, health: 87.9, armor: 12.0, kill_count: 5, death_count: 2, points: 1234,
            buffs: 2 | 4, number: 9, dead: false, has_mortar: true, has_sonar: false, is_moderator: true, is_suspected: true,
            camouflages: "c1".into(), skills_infos: vec![true, false, true], clan_skills_infos: vec![false], ..Default::default() };
        let b = write(&mut p, UpdateType::FullUpdate);
        let mut o = PlayerInfo::default(); o.deserialize(&mut reader(&b)).unwrap();
        let mut want = p.clone(); want.health = 87.0; // (short)87.9f
        assert_eq!(o, want);
        // Update (not full): the gated strings / arrays are skipped; the reader keeps its own
        let b2 = write(&mut p, UpdateType::Update);
        assert!(b2.len() < b.len());
        let mut o = PlayerInfo::default(); o.deserialize(&mut reader(&b2)).unwrap();
        assert_eq!((o.nick.as_str(), o.level, o.ping, o.kill_count, o.points, o.dead, o.is_moderator), ("unknown", 40, 77, 5, 1234, false, true));
        // spectator: `loading` instead of the combat block
        let mut sp = PlayerInfo { player_type: PLAYER_TYPE_SPECTACTOR, loading: 55, nick: "s".into(), ..Default::default() };
        let b = write(&mut sp, UpdateType::FullUpdate);
        let mut o = PlayerInfo::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!((o.loading, o.player_type, o.nick.as_str(), o.kill_count), (55, 2, "s", 0));
    }
    #[test]
    fn remaining_ints_counts_the_trailer() {
        let mut m = MoveState::default();
        let mut b = write(&mut m, UpdateType::Update);
        b.extend_from_slice(&[0; 9]);
        let mut s = reader(&b);
        m.deserialize(&mut s).unwrap();
        assert_eq!(s.remaining_ints(), 2); // 9 bytes = 72 bits / 32
    }
    #[test]
    fn tactical_point_bool_array_and_list() {
        let mut t = TacticalPointSync { bear_in: 2, usec_in: 3, capture_progress: 0.4, point_state: 5 };
        let b = write(&mut t, UpdateType::Update);
        let mut o = TacticalPointSync::default(); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!(o, t);
        let mut a = BoolArray::new(40);
        a.mass_mut()[0] = 5; a.mass_mut()[1] = -1;
        let mut s = ENetworkStream::new_writer(UpdateType::NoUpdate);
        assert!(a.serialize(&mut s).is_err()); // _intCapacity (32) ints from a 2-int array: IndexOutOfRange as in the C#
        let mut a = BoolArray::new(32 * 32);
        a.mass_mut()[3] = 77;
        let b = write(&mut a, UpdateType::NoUpdate);
        let mut o = BoolArray::new(32 * 32); o.deserialize(&mut reader(&b)).unwrap();
        assert_eq!(o, a);
        struct E(i32, i32, TacticalPointSync);
        impl CwNetworkSerializable for E {
            fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { self.2.serialize(s) }
            fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { self.2.deserialize(s) }
        }
        impl EntityListItem for E { fn id(&self) -> i32 { self.0 } fn entity_type(&self) -> i32 { self.1 } }
        let mut s = ENetworkStream::new_writer(UpdateType::NoUpdate);
        serialize_list(&mut s, &mut [E(7, ENTITY_TACTICAL_POINT, t.clone())]).unwrap();
        let b = s.into_written();
        assert_eq!(&b[4..6], &1i16.to_le_bytes());
        assert_eq!(&b[6..10], &7i32.to_le_bytes());
        assert_eq!(&b[10..14], &6i32.to_le_bytes());
    }
    #[test]
    fn arrays_generic() {
        let mut v = vec![TacticalPointSync { bear_in: 1, ..Default::default() }, TacticalPointSync { bear_in: 2, ..Default::default() }];
        let mut s = ENetworkStream::new_writer(UpdateType::FullUpdate);
        s.ser_array(&mut v).unwrap();
        s.ser_array_u(UpdateType::FullUpdate, &mut v).unwrap();
        s.ser_array_u(UpdateType::Update, &mut v).unwrap(); // gated off
        let b = s.into_written();
        let mut s = reader(&b);
        let mut o: Vec<TacticalPointSync> = vec![]; s.ser_array(&mut o).unwrap();
        let mut o2: Vec<TacticalPointSync> = vec![]; s.ser_array_u(UpdateType::FullUpdate, &mut o2).unwrap();
        assert_eq!((o, o2), (v.clone(), v));
        assert_eq!(s.remaining_ints(), 0);
    }
    #[test]
    fn short_conversion_matches_cast_then_truncate() {
        assert_eq!(float_to_short(87.9), 87);
        assert_eq!(float_to_short(-1.5), -1);
        assert_eq!(float_to_short(70000.0), 4464);
        assert_eq!(float_to_short(f32::NAN), 0);
    }
}
