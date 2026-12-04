//! The server-relevant values of `CVars` / `Globals` / the player classes, each with its C# source
//! (`CW_Godot/src/Game/Assembly-CSharp/`). Nothing here is invented: a value that the backend can override
//! (`CVars.Convert(dict)` reads the `setting/getGlobals` answer) is the C# default, and `Globals` holds the live one.

/// `CVars.g_tickrate` (CVars.cs:238): FixedUpdate rate, `fixedDeltaTime = 1f / g_tickrate` (Globals.cs:486)
pub const G_TICKRATE: i32 = 55;
/// `CVars.s_tfr` (CVars.cs:415): the dedicated server's `App.targetFrameRate` (Globals.cs:489)
pub const S_TFR: i32 = 20;
/// `CVars.n_updaterate` (CVars.cs:439): `GameNet.SendRate` of the server (Peer.InitServer), `eNetworkView.sendRate` of the server's views
pub const N_UPDATERATE: i32 = 10;
/// `CVars.n_cmdrate` (CVars.cs:442): the clients' send rate (Peer.JoinGame); a server never uses it, kept for the table
pub const N_CMDRATE: i32 = 20;
/// `CVars.n_serverMaxConnections` (CVars.cs:391): `GameNet.InitializeServer(maxConnections, port)`
pub const N_SERVER_MAX_CONNECTIONS: i32 = 30;
/// `CVars.g_baseHealthAmount` (CVars.cs:250)
pub const G_BASE_HEALTH_AMOUNT: f32 = 100.0;
/// `CVars.earlyExitSave` (CVars.cs:29): `BaseServerGame.PlayerDisconnected(player, reason)` saves first
pub const EARLY_EXIT_SAVE: bool = true;
/// `CVars.KickAtDBFail` (CVars.cs:106)
pub const KICK_AT_DB_FAIL: bool = false;
/// `CVars.g_floodTimer` (CVars.cs:124)
pub const G_FLOOD_TIMER: f32 = 10.0;
/// `CVars.g_floodCounter` (CVars.cs:127)
pub const G_FLOOD_COUNTER: i32 = 3;
/// `CVars.n_maxMatches` (CVars.cs:~400)
pub const N_MAX_MATCHES: i32 = 10;
/// `CVars.realm` default (CVars.cs:299); `Main.ParseCommandLineArgs` (Main.cs:306-372) overrides it from the game's switches
pub const REALM_DEFAULT: &str = "release";
/// `Globals.BadPing` default (Globals.cs:111), read from `badPing` of the globals table (Globals.cs:717)
pub const BAD_PING_DEFAULT: i32 = 300;
/// `Slot()` (Slot.cs): groups 1..=30
pub const SLOT_COUNT: i32 = 30;
/// `HostInfo.MaxPlayers` setter clamps to 30 (HostInfo.cs), default `_maxPlayers` 30, `_maxLevel` 70
pub const HOST_MAX_PLAYERS_CAP: i32 = 30;
/// `BaseServerGame.AddPlayer`: `PoolItem.AutoDespawn(60f)` (BaseServerGame.cs:689)
pub const AUTO_DESPAWN_SECONDS: f32 = 60.0;
/// `Peer.SendReason`: `CloseConnection(new eNetworkPlayer(msg), 0.5f)` (Peer.cs)
pub const CLOSE_CONNECTION_DELAY: f32 = 0.5;
/// `ServerNetPlayer.Disconnect(string)`: `Wait.Seconds(2f)` then `WaitForRealTimeSeconds(0.1f)` (ServerNetPlayer.cs)
pub const DISCONNECT_WAIT_SECONDS: f32 = 2.0;
pub const DISCONNECT_REAL_WAIT_SECONDS: f32 = 0.1;
/// `ServerNetPlayer.TIMER_VALUE` / `KeepaliveTimerValue` (ServerNetPlayer.cs:13-15)
pub const TIMER_VALUE: f32 = 60.0;
pub const KEEPALIVE_TIMER_VALUE: f32 = 5.0;
/// `CVars.StartSuspectCooldownTime` / `SuspectCooldownTime` (CVars.cs:35, 38; `int` fields read into the players' `float`s)
pub const START_SUSPECT_COOLDOWN_TIME: f32 = 30.0;
pub const SUSPECT_COOLDOWN_TIME: f32 = 15.0;
/// `ServerNetPlayer.CallFixedUpdate` (ServerNetPlayer.cs:1467-): spectator idle 300 s, playing idle 90 s, bad ping 5 s (Phase 8)
pub const SPECTATOR_IDLE_SECONDS: f32 = 300.0;
pub const IDLE_KICK_SECONDS: f32 = 90.0;
pub const BAD_PING_KICK_SECONDS: f32 = 5.0;
/// `Peer.RepeatRegisterEverySeconds` (Peer.cs): 30 s, 10 s while a league match is stopped (league is Phase 10)
pub const REGISTER_EVERY_SECONDS: f32 = 30.0;
/// `ServerNetPlayer._saveProfileTimout` (ServerNetPlayer.cs:~62)
pub const SAVE_PROFILE_TIMEOUT: f32 = 10.0;
/// `LegacyServers.Protocol` (Port/Net/LegacyServers.cs:19): HostInfo `proto` of this port's own servers
pub const PROTOCOL: &str = "cw-enet/1";
/// `IDUtil` ids (IDUtil.cs): admin, guest, bot, none
pub const ADMIN_ID: i32 = -13;
pub const GUEST_ID: i32 = -777;
pub const BOT_ID: i32 = -999;
pub const NO_ID: i32 = -1;
/// the `server_user` pool's items: 16 inactive `server_user` GameObjects (PoolItem + ServerNetPlayer) under the pool object
/// in the converted `maps/server_add/Scenes/buildplayer-server_add.unity.json` (`Pool.objects`, grown by 2 in `Pool.Expand`)
pub const SERVER_USER_POOL_SIZE: usize = 16;
/// `Skills.car_respawn` (Skills.cs: `none = -1`, then implicit values; car_respawn is the 152nd member = 151)
pub const SKILL_CAR_RESPAWN: usize = 151;
/// `UserInfo.skillsInfos[52]` (ServerNetPlayer.OnCustomizationLoaded: the hardcore level-range exemption)
pub const SKILL_HARDCORE_LEVEL_EXEMPT: usize = 52;
/// `ChatInfo` (ChatInfo.cs)
pub const CHAT_ENEMY: i32 = 0;
pub const CHAT_RADIO: i32 = 1;
pub const CHAT_TEAMMATE: i32 = 2;
pub const CHAT_SPECTACTOR: i32 = 3;
pub const CHAT_NETWORK: i32 = 5;
pub const CHAT_RADIO_AT_HIT: i32 = 7;
/// `UpdateType` (UpdateType.cs)
pub const UPDATE_FULL: i32 = 2;
pub const UPDATE_UPDATE: i32 = 4;
/// `Buffs` bits the join flow touches (Buffs.cs): `db_load` 256, `db_save` 512, `exp_disabled` 4194304, `tasks_disabled` 8388608
pub const BUFF_DB_LOAD: i32 = 256;
pub const BUFF_DB_SAVE: i32 = 512;
pub const BUFF_EXP_DISABLED: i32 = 4194304;
pub const BUFF_TASKS_DISABLED: i32 = 8388608;
/// `ServerNetPlayer.SetRespawnTime`: 5 s in TeamElimination, else 3 s; halved with `car_respawn`
pub const RESPAWN_TE: f32 = 5.0;
pub const RESPAWN_OTHER: f32 = 3.0;
/// `BaseServerGame.HaveSlot`: `AllPlayersCount >= 30`
pub const ALL_PLAYERS_CAP: usize = 30;
/// `Skills.fall` (Skills.cs: the 28th member after `analyze1` = 0, no explicit values)
pub const SKILL_FALL: usize = 27;
/// `Skills.regen1` / `regen2` / `car_night2` / `car_night`
pub const SKILL_REGEN1: usize = 28;
pub const SKILL_REGEN2: usize = 29;
pub const SKILL_CAR_NIGHT2: usize = 135;
pub const SKILL_CAR_NIGHT: usize = 148;

// ------------------------------------------------------------------------------------------------ CVars.Convert
macro_rules! cvars_struct {
    ($( $(#[$doc:meta])* $field:ident : $ty:ident = $name:literal, $default:expr; )*) => {
        /// The `[CVar]` fields of `CVars` (CVars.cs) the game reads, with the values `CVars.Convert(dict, isWrite: false)`
        /// leaves in them: `Globals.Read` calls it with the `setting/getGlobals` object (Globals.cs:739), and every key that
        /// names a `[CVar]` field overwrites the static (`Convert.ToInt32` / `ToSingle` / `ToBoolean` by the field's type).
        /// The recorded globals set, among others, `FlyControl` false, `px_windpower` 13 and the hardcore coefficients.
        #[derive(Clone, Copy, Debug, PartialEq)]
        pub struct CVars { $( $(#[$doc])* pub $field: $ty, )* }
        impl Default for CVars { fn default() -> Self { Self { $( $field: $default, )* } } }
        impl CVars {
            /// `CVars.Convert(dict, false)`; a value `System.Convert` rejects throws in C# (the rest of `Globals.Read` is
            /// skipped): here it is reported and the field keeps its value
            pub fn convert(&mut self, dict: &serde_json::Value) -> Vec<String> {
                let mut errors = Vec::new();
                $( if let Some(v) = dict.get($name) {
                    match cvars_struct!(@conv $ty, v) { Some(x) => self.$field = x, None => errors.push(format!("CVars.{}: cannot convert {v}", $name)) }
                } )*
                errors
            }
            /// the `(name, value)` of every field, for the startup log
            pub fn entries(&self) -> Vec<(&'static str, String)> { vec![ $( ($name, format!("{:?}", self.$field)), )* ] }
        }
    };
    (@conv f32, $v:expr) => { crate::weapon::convert_to_single($v) };
    (@conv i32, $v:expr) => { crate::weapon::convert_to_int32($v) };
    (@conv bool, $v:expr) => { convert_to_boolean($v) };
}

/// `Convert.ToBoolean(object)`: a bool as is, a number `!= 0`, a string `bool.Parse` ("True"/"False", any case, trimmed)
pub fn convert_to_boolean(v: &serde_json::Value) -> Option<bool> {
    use serde_json::Value;
    match v {
        Value::Null => Some(false),
        Value::Bool(b) => Some(*b),
        Value::Number(n) => n.as_f64().map(|f| f != 0.0),
        Value::String(s) => match s.trim().to_ascii_lowercase().as_str() { "true" => Some(true), "false" => Some(false), _ => None },
        _ => None,
    }
}

cvars_struct! {
    /// `FlyControl` (CVars.cs:112): `BaseMoveController.Move` steers in the air too
    fly_control: bool = "FlyControl", crate::movement::FLY_CONTROL;
    px_windpower: f32 = "px_windpower", crate::movement::PX_WINDPOWER;
    g_run_speed: f32 = "g_runSpeed", crate::movement::G_RUN_SPEED;
    g_walk_mult: f32 = "g_walkMult", crate::movement::G_WALK_MULT;
    g_seat_mult: f32 = "g_seatMult", crate::movement::G_SEAT_MULT;
    g_jump_height: f32 = "g_jumpHeight", crate::movement::G_JUMP_HEIGHT;
    g_assistexp: f32 = "g_assistexp", crate::exp::G_ASSIST_EXP;
    g_vipassistexp: f32 = "g_vipassistexp", crate::exp::G_VIP_ASSIST_EXP;
    g_capturexp: f32 = "g_capturexp", crate::exp::G_CAPTURE_XP;
    g_neutralizexp: f32 = "g_neutralizexp", crate::tactical_conquest::G_NEUTRALIZE_XP;
    g_hardcorexp_coef: f32 = "g_hardcorexpCoef", crate::exp::G_HARDCORE_XP_COEF;
    g_is_defender_exp_mult: f32 = "g_isDefenderExpMult", crate::exp::G_IS_DEFENDER_EXP_MULT;
    g_clan_leader_exp_buff_mult: f32 = "g_ClanLeaderExpBuffMult", crate::exp::G_CLAN_LEADER_EXP_BUFF_MULT;
    g_global_exp_mult: f32 = "g_globalExpMult", crate::exp::G_GLOBAL_EXP_MULT;
    g_hardcore_damage_coef: f32 = "g_hardcoreDamageCoef", crate::weapon::G_HARDCORE_DAMAGE_COEF;
    g_hardcore_accuracy_increase: f32 = "g_hardcoreAccuracyIncrease", crate::weapon::G_HARDCORE_ACCURACY_INCREASE;
    g_hardcore_mobility_increase: f32 = "g_hardcoreMobilityIncrease", crate::weapon::G_HARDCORE_MOBILITY_INCREASE;
    g_hardcore_recoil_increase: f32 = "g_hardcoreRecoilIncrease", crate::weapon::G_HARDCORE_RECOIL_INCREASE;
    g_vip_required_players: i32 = "g_VIPRequiredPlayers", crate::modes::G_VIP_REQUIRED_PLAYERS;
    vip_test: bool = "VIP_test", crate::modes::VIP_TEST;
    g_match_max_time: f32 = "g_matchMaxTime", crate::modes::G_MATCH_MAX_TIME;
    random_spawn: bool = "RandomSpawn", crate::modes::RANDOM_SPAWN;
    g_kill_delay: f32 = "g_killDelay", crate::ammo::G_KILL_DELAY;
    pl_marker_idle_to_out: f32 = "pl_marker_idle_to_out", crate::ammo::PL_MARKER_IDLE_TO_OUT;
    pl_marker_out_to_idle: f32 = "pl_marker_out_to_idle", crate::ammo::PL_MARKER_OUT_TO_IDLE;
    pl_marker_idle_to_charge: f32 = "pl_marker_idle_to_charge", crate::ammo::PL_MARKER_IDLE_TO_CHARGE;
    pl_marker_charge_to_out: f32 = "pl_marker_charge_to_out", crate::ammo::PL_MARKER_CHARGE_TO_OUT;
    p_interpolate_time: f32 = "p_interpolateTime", crate::ammo::P_INTERPOLATE_TIME;
    g_friendlyfire: bool = "g_friendlyfire", crate::ammo::G_FRIENDLYFIRE;
    f_bigrigs: bool = "f_bigrigs", crate::ammo::F_BIGRIGS;
    is_aim_test: bool = "IsAimTest", crate::ammo::IS_AIM_TEST;
    /// `g_radio` (CVars.cs:121): `Stats.OnKill`'s Target Designation kill-confirmed radio
    g_radio: bool = "g_radio", false;
    g_flood_timer: f32 = "g_floodTimer", G_FLOOD_TIMER;
    g_flood_counter: i32 = "g_floodCounter", G_FLOOD_COUNTER;
    early_exit_save: bool = "earlyExitSave", EARLY_EXIT_SAVE;
    kick_at_db_fail: bool = "KickAtDBFail", KICK_AT_DB_FAIL;
    aimbot_button_ratio: f32 = "AimbotButtonRatio", crate::report::AIMBOT_BUTTON_RATIO;
    suspect_cooldown_time: i32 = "SuspectCooldownTime", SUSPECT_COOLDOWN_TIME as i32;
    start_suspect_cooldown_time: i32 = "StartSuspectCooldownTime", START_SUSPECT_COOLDOWN_TIME as i32;
    g_base_health_amount: f32 = "g_baseHealthAmount", G_BASE_HEALTH_AMOUNT;
    vip_health: i32 = "VIP_health", crate::modes::VIP_HEALTH as i32;
}

/// `[CVar]` fields this port still reads as constants (wired in at boot, in other crates, or in code paths not ported
/// because the C# default keeps them off). If the globals set one to another value, the server says so at startup.
pub const FIXED_CVARS: &[(&str, &str)] = &[
    ("g_tickrate", "55"), ("s_tfr", "20"), ("n_updaterate", "10"), ("n_cmdrate", "20"), ("n_serverMaxConnections", "30"),
    ("n_maxMatches", "10"), ("s_cmdTune", "-2"), ("px_capsuleradius", "0.3"), ("pl_stand_height", "0.65"),
    ("pl_seat_height", "0.2"), ("e_move", "1"), ("e_movelerk", "0.25"), ("g_grenadeTimeout", "1.5"),
    ("g_shotsToDamageWeapon", "20"), ("g_DamageWeaponReducer", "1"), ("TCAutoBalance", "false"),
    ("TEAutoBalance", "false"), ("a_grenade", "false"), ("n_ping", "0"),
];

/// the `FIXED_CVARS` the globals object sets to something other than this port's constant
pub fn fixed_cvar_overrides(dict: &serde_json::Value) -> Vec<String> {
    FIXED_CVARS.iter().filter_map(|(name, def)| {
        let v = dict.get(*name)?;
        let same = match v {
            serde_json::Value::Bool(b) => b.to_string() == *def,
            serde_json::Value::Number(n) => n.as_f64().zip(def.parse::<f64>().ok()).map(|(a, b)| a == b).unwrap_or(false),
            serde_json::Value::String(s) => s.trim().eq_ignore_ascii_case(def),
            _ => false,
        };
        (!same).then(|| format!("{name} = {v} (this port uses {def})"))
    }).collect()
}
