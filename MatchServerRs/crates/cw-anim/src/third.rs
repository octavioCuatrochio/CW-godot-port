//! `AnimationsThird`: which clips, layers, weights, cross-fades, speeds and times the server drives for a player, as a pure
//! function of [`ThirdState`] (what `_player.*` supplies). Ported from `Game/Assembly-CSharp/AnimationsThird.cs` (`Awake`,
//! `PlayMoving`, `PlayReload` ..., `CallLateUpdate`) and `SumArray.cs`. The Animation component update itself is
//! [`crate::anim::Animation::tick`].
use crate::anim::{Animation, BlendMode, PlayMode};
use crate::curve::WrapMode;
use crate::rig::Rig;
use cw_math::{mathf, Vector2, Vector3};

/// `CVars.e_move`.
pub const E_MOVE: f32 = 1.0;
/// `CVars.e_movelerk`.
pub const E_MOVELERK: f32 = 0.25;

/// `SumArray` (ring of the last `Length` values and their sum).
#[derive(Clone, Debug)]
pub struct SumArray { vals: Vec<f32>, last_index: i32, full: bool, pub sum: f32 }
impl SumArray {
    pub fn new(length: usize) -> Self { Self { vals: vec![0.0; length], last_index: -1, full: false, sum: 0.0 } }
    /// `SumArray.AddValue`.
    pub fn add_value(&mut self, val: f32) {
        let len = self.vals.len() as i32;
        self.last_index += 1;
        if !self.full {
            if self.last_index == len { self.last_index = 0; self.full = true; }
        } else if self.last_index == len { self.last_index = 0; }
        let i = self.last_index as usize;
        self.sum -= self.vals[i];
        self.vals[i] = val;
        self.sum += val;
    }
}

/// The player values `AnimationsThird` reads each late update (`_player.*`).
#[derive(Clone, Copy, Debug)]
pub struct ThirdState {
    /// `GameTime.deltaTime` and `GameTime.time` of the frame.
    pub delta_time: f32,
    pub time: f32,
    /// `_player.Euler` = `Controller.state.euler`.
    pub euler: Vector3,
    /// `Controller.state.isSeat`, `.isWalk`.
    pub is_seat: bool,
    pub is_walk: bool,
    /// `_player.Controller.IsGrounded`.
    pub is_grounded: bool,
    /// `_player.Controller.SpeedMult`.
    pub speed_mult: f32,
    /// `_player.Ammo.CurrentWeapon`: None = no current weapon (AsRifle); Some(true) = `weaponUseType == Secondary` (Pistol).
    pub weapon_secondary: Option<bool>,
    /// `BIT.AND((int)_player.playerInfo.buffs, 524288)`.
    pub buff_524288: bool,
    /// `_player.isPlayer` (false on the server).
    pub is_player: bool,
    /// `_player.GetType() == typeof(EntityNetPlayer)` (false for `ServerNetPlayer`); when true and airborne the caller must
    /// supply the ground ray distance (`Physics.Raycast`, level layers) in `entity_ground_distance`.
    pub is_entity_player: bool,
    pub entity_ground_distance: Option<f32>,
}

/// `AnimWeapon` of `PlayIdleOut(AnimWeapon, time)`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum AnimWeapon { Pistol, AsRifle }

/// `AnimationsThird` fields that live across frames.
#[derive(Clone, Debug)]
pub struct AnimationsThird {
    /// The Transform of `NPC_Spine1` (`ServerMoveController.spine`).
    pub spine: usize,
    last_pos: Vector3,
    sum_x: SumArray,
    sum_y: SumArray,
    current_angle: f32,
    last_angle: f32,
    current_time: f32,
    last_time: f32,
    time_delta: f32,
}

fn weapon_string(st: &ThirdState) -> &'static str { if st.weapon_secondary == Some(true) { "Pistol" } else { "AsRifle" } }
fn pose_string(st: &ThirdState) -> &'static str { if !st.is_seat { "_Stand" } else { "_Seat" } }
fn walk_string(st: &ThirdState) -> &'static str { if !st.is_walk && !st.is_seat { "_Run" } else { "_Walk" } }
/// `AnimationsThird.DirectionString`.
fn direction_string(mut dir: Vector2) -> &'static str {
    dir.y *= 0.98;
    if dir.y > dir.x { if !(dir.y > 0.0 - dir.x) { "_Left" } else { "_Front" } } else if !(dir.y > 0.0 - dir.x) { "_Back" } else { "_Right" }
}

impl AnimationsThird {
    /// `AnimationsThird.Awake`: layer, wrap mode, mixing transform and blend mode of every state (a missing clip is a null
    /// reference in the C#: an error here).
    pub fn awake(anim: &mut Animation, rig: &Rig, spine: usize) -> Result<Self, String> {
        let model = anim.model;
        let mix = rig.find(model, "NPC_ROOT/NPC_Orientation/NPC_Pelvis/NPC_Spine");
        let mut set = |name: &str, layer: i32, wrap: WrapMode, blend: BlendMode, mixing: bool| -> Result<(), String> {
            let i = anim.state_index(name).ok_or_else(|| format!("AnimationsThird.Awake: no clip '{name}'"))?;
            anim.states[i].layer = layer;
            anim.states[i].wrap_mode = wrap;
            if mixing { anim.add_mixing_transform(rig, i, mix); }
            anim.states[i].blend_mode = blend;
            Ok(())
        };
        for w in ["Pistol", "AsRifle"] {
            let pistol = w == "Pistol";
            let loops: &[&str] = &["Stand_Run_Front", "Stand_Run_Back", "Stand_Run_Left", "Stand_Run_Right", "Stand_Walk_Front", "Stand_Walk_Back", "Stand_Walk_Left", "Stand_Walk_Right", "Stand_Wait",
                "Seat_Walk_Front", "Seat_Walk_Back", "Seat_Walk_Left", "Seat_Walk_Right", "Seat_Wait",
                "Stand_Rotate_45Right", "Stand_Rotate_45Left", "Stand_Rotate_90Right", "Stand_Rotate_90Left",
                "Seat_Rotate_45Right", "Seat_Rotate_45Left", "Seat_Rotate_90Right", "Seat_Rotate_90Left"];
            for l in loops { set(&format!("{w}_{l}"), 0, WrapMode::Loop, BlendMode::Blend, false)?; }
            // SetOnceAdditive (layer 1): Attack_Shot, Hit_Body; SetOnce (layer 1, mixing): Grenade, Reload
            for (c, add) in [("Stand_Attack_Shot", true), ("Stand_Grenade", false), ("Stand_Reload", false), ("Stand_Hit_Body", true),
                             ("Seat_Attack_Shot", true), ("Seat_Grenade", false), ("Seat_Reload", false), ("Seat_Hit_Body", true)] {
                let n = format!("{w}_{c}");
                if add { set(&n, 1, WrapMode::Once, BlendMode::Additive, false)?; } else { set(&n, 1, WrapMode::Once, BlendMode::Blend, true)?; }
            }
            // SetOnceHigh (layer 2, mixing)
            set(&format!("{w}_Stand_Knife"), 2, WrapMode::Once, BlendMode::Blend, true)?;
            set(&format!("{w}_Stand_Smena"), 2, WrapMode::Once, BlendMode::Blend, true)?;
            // SetOnceAll(.., 0), SetLoopAll(.., 0), SetOnceAll(.., 0)
            set(&format!("{w}_Stand_Jump_Up"), 0, WrapMode::Once, BlendMode::Blend, false)?;
            set(&format!("{w}_Stand_Jump_Fly"), 0, WrapMode::Loop, BlendMode::Blend, false)?;
            set(&format!("{w}_Stand_Jump_Land"), 0, WrapMode::Once, BlendMode::Blend, false)?;
            let _ = pistol;
        }
        Ok(Self {
            spine, last_pos: Vector3::ZERO, sum_x: SumArray::new(8), sum_y: SumArray::new(8),
            current_angle: 0.0, last_angle: 0.0, current_time: 0.0, last_time: 0.0, time_delta: 0.0,
        })
    }

    /// `PlayJump`.
    pub fn play_jump(&self, anim: &mut Animation, st: &ThirdState) {
        anim.cross_fade(&format!("{}{}_Jump_Fly", weapon_string(st), pose_string(st)), 0.25, PlayMode::StopSameLayer);
    }
    /// `PlayIdleOut(time)`.
    pub fn play_idle_out(&self, anim: &mut Animation, st: &ThirdState, time: f32) {
        let text = format!("{}{}_Smena", weapon_string(st), pose_string(st));
        let Some(s) = anim.state_mut(&text) else { return };
        s.speed = s.length() / time;
        anim.cross_fade(&text, 0.05, PlayMode::StopSameLayer);
    }
    /// `PlayIdleOut(AnimWeapon, time)`.
    pub fn play_idle_out_weapon(&self, anim: &mut Animation, st: &ThirdState, weapon: AnimWeapon, time: f32) {
        let w = match weapon { AnimWeapon::Pistol => "Pistol", AnimWeapon::AsRifle => "AsRifle" };
        let text = format!("{}{}_Smena", w, pose_string(st));
        let Some(s) = anim.state_mut(&text) else { return };
        s.speed = s.length() / time;
        anim.cross_fade(&text, 0.05, PlayMode::StopSameLayer);
    }
    /// `PlayGrenade(time)`: speed = length / time * 0.45.
    pub fn play_grenade(&self, anim: &mut Animation, st: &ThirdState, time: f32) {
        let text = format!("{}{}_Grenade", weapon_string(st), pose_string(st));
        if let Some(s) = anim.state_mut(&text) { s.speed = s.length() / time * 0.45; }
        anim.cross_fade(&text, 0.05, PlayMode::StopSameLayer);
    }
    /// `PlayKnife(time)`: `CrossFade(text, 0.05, StopAll)`.
    pub fn play_knife(&self, anim: &mut Animation, st: &ThirdState, time: f32) {
        let text = format!("{}{}_Knife", weapon_string(st), pose_string(st));
        if let Some(s) = anim.state_mut(&text) { s.speed = s.length() / time; }
        anim.cross_fade(&text, 0.05, PlayMode::StopAll);
    }
    /// `PlayReload(time)`.
    pub fn play_reload(&self, anim: &mut Animation, st: &ThirdState, time: f32) {
        let text = format!("{}{}_Reload", weapon_string(st), pose_string(st));
        if let Some(s) = anim.state_mut(&text) { s.speed = s.length() / time; }
        anim.cross_fade(&text, 0.05, PlayMode::StopSameLayer);
    }
    /// `PlayFire`: `Stop` then `Play` the additive shot.
    pub fn play_fire(&self, anim: &mut Animation, st: &ThirdState) {
        let text = format!("{}{}_Attack_Shot", weapon_string(st), pose_string(st));
        anim.stop(&text);
        anim.play(&text, PlayMode::StopSameLayer);
    }
    /// `PlayHit`: speed 0.8, `Stop`, `CrossFade(text, 0.1)`.
    pub fn play_hit(&self, anim: &mut Animation, st: &ThirdState) {
        let text = format!("{}{}_Hit_Body", weapon_string(st), pose_string(st));
        if let Some(s) = anim.state_mut(&text) { s.speed = 0.8; }
        anim.stop(&text);
        anim.cross_fade(&text, 0.1, PlayMode::StopSameLayer);
    }
    /// `PlayRotate(angle, direction)`: `CrossFade(text, CVars.e_movelerk, StopSameLayer)`.
    pub fn play_rotate(&self, anim: &mut Animation, st: &ThirdState, angle: &str, direction: &str) {
        let text = format!("{}{}_Rotate{}{}", weapon_string(st), pose_string(st), angle, direction);
        anim.cross_fade(&text, E_MOVELERK, PlayMode::StopSameLayer);
    }

    /// `PlayMoving`: the smoothed local velocity picks the walk / run / wait clip and its speed; `CrossFade(.., 0.3)`.
    /// `player_pos` / `world_to_local` are `PlayerTransform.position` and its `worldToLocalMatrix`: pass the rig's player root
    /// ([`crate::player::PlayerRig::player_transform`]).
    pub fn play_moving(&mut self, anim: &mut Animation, st: &ThirdState, player_pos: Vector3, world_to_local: &[[f32; 4]; 3]) {
        let mut vector = player_pos - self.last_pos;
        self.last_pos = player_pos;
        // `worldToLocalMatrix * vector` (Matrix4x4 * Vector4 with w = 0, Godot Projection order)
        let m = world_to_local;
        let (x, y, z) = (vector.x, vector.y, vector.z);
        vector = Vector3::new(
            m[0][0] * x + m[0][1] * y + m[0][2] * z + m[0][3] * 0.0,
            m[1][0] * x + m[1][1] * y + m[1][2] * z + m[1][3] * 0.0,
            m[2][0] * x + m[2][1] * y + m[2][2] * z + m[2][3] * 0.0,
        );
        self.sum_x.add_value(0.0 - vector.x);
        self.sum_y.add_value(vector.z);
        let dir = Vector2::new(self.sum_x.sum / 8.0, self.sum_y.sum / 8.0);
        let num = dir.magnitude() / st.delta_time;
        let flag = num < 0.01;
        let mut flag2 = !st.is_grounded;
        let mut hit_distance = 0.0f32;
        if flag2 && st.is_entity_player {
            // the caller's ray from `lastPos.y - (renderer.bounds.extents.y - 0.05)` straight down, 10.1 m, level layers
            if let Some(d) = st.entity_ground_distance { hit_distance = d; flag2 = d > 0.2; }
        }
        let text = if !flag { format!("{}{}", walk_string(st), direction_string(dir)) } else { "_Wait".to_string() };
        let text2 = format!("{}{}{}", weapon_string(st), pose_string(st), text);
        let speed = if flag2 {
            mathf::max(1.0 - hit_distance * 0.1, 0.0) * E_MOVE * st.speed_mult / 2.7
        } else if flag {
            E_MOVE * 0.4
        } else if st.buff_524288 {
            E_MOVE * st.speed_mult / 2.7
        } else {
            E_MOVE * st.speed_mult
        };
        if let Some(s) = anim.state_mut(&text2) { s.speed = speed; }
        anim.cross_fade(&text2, 0.3, PlayMode::StopSameLayer);
    }

    /// `CallLateUpdate` (after the `_player == null` check): `PlayMoving`, then, for a player that is not the local one, the
    /// spine is turned to the aim pitch: `spine.eulerAngles.z -= 90 + clamp(lerp(last, current angle, t), 210, 330)`.
    pub fn late_update(&mut self, anim: &mut Animation, rig: &mut Rig, st: &ThirdState, player_pos: Vector3, world_to_local: &[[f32; 4]; 3]) {
        self.play_moving(anim, st, player_pos, world_to_local);
        let euler = st.euler;
        if !st.is_player {
            if self.current_angle != euler.x {
                self.last_angle = self.current_angle;
                self.current_angle = euler.x;
                self.last_time = self.current_time;
                self.current_time = st.time;
                self.time_delta = self.current_time - self.last_time;
                self.time_delta = mathf::min(self.time_delta, 0.5);
            }
            let t = (st.time - self.current_time) / self.time_delta;
            let value = mathf::lerp(self.last_angle, self.current_angle, t);
            let mut euler_angles = rig.euler_angles(self.spine);
            euler_angles.z -= 90.0 + mathf::clamp(value, 210.0, 330.0);
            rig.set_euler_angles(self.spine, euler_angles);
        }
    }
}
