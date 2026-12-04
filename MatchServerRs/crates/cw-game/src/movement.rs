//! Phase 8: a player's commands, input and movement.
//! - `Balancer`, `BaseCmdCollector` + `ServerCmdCollector` (the `UC` of a server player)
//! - `CWInput` (`UInput`)
//! - `BaseMoveController` + `ServerMoveController` on cw-physics (Jolt `CharacterController`)
//!
//! The server half of `ServerMoveController.OnGrounded` (zone and fall damage, which go through `PlayerHit` / `Kill`) is
//! the World's (`objects.rs`); it runs before [`MoveController::base_on_grounded`], as in the C# override.
use crate::level_physics::LevelPhysics;
use crate::player::ETimer;
use cw_anim::player::PlayerObject;
use cw_math::{Quaternion, Vector2, Vector3};
use cw_physics::{CollisionFlags, ColliderId};
use cw_wire::ENetworkStream;
use cw_wire::serializables::consts::{JUMP_NONE, JUMP_UP, NO_ID};
use cw_wire::serializables::{MoveState, PlayerCmd};
use cw_wire::{CwNetworkSerializable, WireError};
use std::collections::{BTreeMap, VecDeque};

// ------------------------------------------------------------------------------------------------ constants
/// `CVars.g_tickrate` (CVars.cs:238)
pub const G_TICKRATE: i32 = 55;
/// `CVars.s_cmdTune` (CVars.cs:285)
pub const S_CMD_TUNE: i32 = -2;
/// `CVars.g_runSpeed` (CVars.cs:199)
pub const G_RUN_SPEED: f32 = 3.9;
/// `CVars.g_walkMult` (CVars.cs:211)
pub const G_WALK_MULT: f32 = 0.6;
/// `CVars.g_seatMult` (CVars.cs:214)
pub const G_SEAT_MULT: f32 = 0.4;
/// `CVars.g_jumpHeight` (CVars.cs:220)
pub const G_JUMP_HEIGHT: f32 = 0.8;
/// `CVars.px_windpower` (CVars.cs:169)
pub const PX_WINDPOWER: f32 = 8.0;
/// `CVars.px_capsuleheight` (CVars.cs:364)
pub const PX_CAPSULEHEIGHT: f32 = 1.74;
/// `CVars.px_capsuleradius` (CVars.cs:367)
pub const PX_CAPSULERADIUS: f32 = 0.3;
/// `CVars.FlyControl` (CVars.cs:112)
pub const FLY_CONTROL: bool = true;
/// `CVars.h_v3infinity` (CVars.cs:405)
pub const H_V3INFINITY: Vector3 = Vector3::new(9999999.0, 9999999.0, 9999999.0);
/// `Physics.gravity` (Port/Engine/Physics.cs:209)
pub const GRAVITY: Vector3 = Vector3::new(0.0, -9.81, 0.0);
/// `Physics.DefaultRaycastLayers` = `~IgnoreRaycastLayer` (Port/Engine/Physics.cs:204)
pub const DEFAULT_RAYCAST_LAYERS: i32 = !(1 << 2);

/// `UKeyCode` (UKeyCode.cs)
pub mod ukey {
    pub const LEFT: i32 = 1;
    pub const RIGHT: i32 = 2;
    pub const UP: i32 = 4;
    pub const DOWN: i32 = 8;
    pub const JUMP: i32 = 0x10;
    pub const SIT: i32 = 0x20;
    pub const WALK: i32 = 0x40;
    pub const INTERACTION: i32 = 0x200;
    pub const KNIFE: i32 = 0x400;
    pub const SECONDARY_WEAPON: i32 = 0x800;
    pub const PRIMARY_WEAPON: i32 = 0x1000;
    pub const SONAR: i32 = 0x2000;
    pub const MORTAR: i32 = 0x4000;
    pub const FLASHLIGHT: i32 = 0x8000;
    pub const TOGGLE: i32 = 0x20000;
    pub const RELOAD: i32 = 0x40000;
    pub const AUTO: i32 = 0x80000;
    pub const FIRE: i32 = 0x100000;
    pub const AIM: i32 = 0x200000;
    pub const GRENADE: i32 = 0x400000;
    pub const MENU: i32 = 0x800000;
    pub const CLAN_SPECIAL_ABILITY: i32 = 0x1000000;
    pub const FULLSCREEN: i32 = 0x2000000;
    pub const TEAM_CHOOSE: i32 = 0x4000000;
    pub const RADIO: i32 = 0x10000000;
    pub const SYSTEM_HIT: i32 = 0x20000000;
    pub const HIDE_INTERFACE: i32 = 0x40000000;
}

/// `Buffs` (Buffs.cs)
pub mod buffs {
    pub const NONE: i32 = 1;
    pub const FIRE: i32 = 2;
    pub const IMMORTAL: i32 = 4;
    pub const HEALTH_BOOST: i32 = 8;
    pub const PLACEMENT: i32 = 0x10;
    pub const BEACON_USER: i32 = 0x20;
    pub const IS_NIGHT: i32 = 0x40;
    pub const VIP: i32 = 0x80;
    pub const HILIGHTED: i32 = 0x1000;
    pub const BRUNO_HELIX: i32 = 0x8000;
    pub const BEAR_BASE_HURT: i32 = 0x20000;
    pub const USEC_BASE_HURT: i32 = 0x40000;
    pub const BROKEN_LEG: i32 = 0x80000;
    pub const BROKEN_HAND: i32 = 0x100000;
    pub const BLEED: i32 = 0x200000;
    pub const CLAN_SQUAD: i32 = 0x20000000;
}

// ------------------------------------------------------------------------------------------------ Balancer
/// `Balancer` (Balancer.cs): how many commands to run this fixed step. `Count` reads the wall clock
/// (`Godot.Time.GetTicksUsec() / 1e6f`), passed in as `now`.
#[derive(Clone, Debug)]
pub struct Balancer { grow: bool, step_delay: i32, current_height: i32, max_height: i32, ticked: i32, game_start_time_since_startup: f32 }
impl Default for Balancer {
    fn default() -> Self { Self { grow: false, step_delay: 0, current_height: 0, max_height: 0, ticked: 0, game_start_time_since_startup: -1.0 } }
}
impl Balancer {
    const RATE: i32 = G_TICKRATE;
    /// `Count` (a getter with side effects)
    pub fn count(&mut self, now: f32) -> i32 {
        let mut result = 0;
        if self.game_start_time_since_startup == -1.0 { self.game_start_time_since_startup = now; }
        if now > self.game_start_time_since_startup + 1.0 {
            self.game_start_time_since_startup += 1.0;
            self.ticked -= Self::RATE;
        }
        let num = ((now - self.game_start_time_since_startup) / (1.0 / Self::RATE as f32)) as i32;
        let num2 = num - self.ticked;
        if num2 > 0 {
            if self.step_delay == 0 {
                self.max_height = if num2 > Self::RATE / 2 { 3 } else if num2 > Self::RATE / 4 { 2 } else if num2 > 2 { 1 } else { 0 };
                self.step_delay = self.max_height;
                if self.step_delay != 0 { self.grow = true; }
            }
            if self.grow { self.current_height += 1; } else if self.current_height != 0 { self.current_height -= 1; }
            if self.current_height == self.max_height && self.grow { self.grow = false; }
            if self.current_height == 0 && self.step_delay != 0 { self.step_delay -= 1; }
            result = self.current_height + 1;
        }
        result
    }
    pub fn advance_tick(&mut self) { self.ticked += 1; }
    pub fn clear(&mut self) { *self = Self::default(); }
}

// ------------------------------------------------------------------------------------------------ ClassArray
/// `ClassArray<T>(capacity)`: an ordered list that drops its oldest item when full (`Add` -> `RemoveAt(0)`)
#[derive(Clone, Debug)]
pub struct ClassArray<T> { items: VecDeque<T>, capacity: usize }
impl<T: Clone> ClassArray<T> {
    pub fn new(capacity: usize) -> Self { Self { items: VecDeque::with_capacity(capacity), capacity } }
    pub fn len(&self) -> usize { self.items.len() }
    pub fn is_empty(&self) -> bool { self.items.is_empty() }
    pub fn add(&mut self, t: &T) { if self.items.len() == self.capacity { self.items.pop_front(); } self.items.push_back(t.clone()); }
    pub fn remove_at(&mut self, i: usize) { if i < self.items.len() { self.items.remove(i); } }
    pub fn clear(&mut self) { self.items.clear(); }
    pub fn get(&self, i: usize) -> &T { &self.items[i] }
    pub fn iter(&self) -> impl Iterator<Item = &T> { self.items.iter() }
}

// ------------------------------------------------------------------------------------------------ CmdCollector
/// `ServerCmdCollector` (with `BaseCmdCollector`)
#[derive(Clone, Debug)]
pub struct CmdCollector {
    pub balancer: Balancer,
    buffer: ClassArray<PlayerCmd>,
    cmds: ClassArray<PlayerCmd>,
    allcmds: ClassArray<PlayerCmd>,
    number_id: BTreeMap<i32, i32>,
    pub debug_count: i32,
}
impl Default for CmdCollector {
    fn default() -> Self {
        let n = G_TICKRATE as usize;
        Self { balancer: Balancer::default(), buffer: ClassArray::new(n), cmds: ClassArray::new(n), allcmds: ClassArray::new(n), number_id: BTreeMap::new(), debug_count: 0 }
    }
}
impl CmdCollector {
    pub fn count(&mut self, now: f32) -> i32 { self.balancer.count(now) }
    pub fn cmds_count(&self) -> usize { self.cmds.len() }

    /// `BaseCmdCollector.Deserialize`: each command's `packetLatency += (v + s_cmdTune) / g_tickrate`, then `Push`
    pub fn deserialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        let mut v = 0;
        s.ser_int(&mut v);
        for _ in 0..v {
            let mut c = PlayerCmd::default();
            c.clear();
            c.deserialize(s)?;
            c.packet_latency += (v + S_CMD_TUNE) as f32 / G_TICKRATE as f32;
            self.push(&c);
        }
        Ok(())
    }

    /// `ServerCmdCollector.Push` (`base.Push`: `cmds.Add`, cleared above `g_tickrate`)
    pub fn push(&mut self, cmd: &PlayerCmd) {
        self.cmds.add(cmd);
        if self.cmds.len() > G_TICKRATE as usize { self.cmds.clear(); }
        self.allcmds.add(cmd);
        if self.cmds.is_empty() { self.allcmds.clear(); }
    }

    /// `BaseCmdCollector.Pop`: up to `balancer.Count` commands, oldest first, one tick each
    pub fn pop(&mut self, now: f32) -> Vec<PlayerCmd> {
        self.buffer.clear();
        let count = self.balancer.count(now);
        if count == 0 { return Vec::new(); }
        while !self.cmds.is_empty() {
            let c = self.cmds.get(0).clone();
            self.buffer.add(&c);
            self.cmds.remove_at(0);
            self.balancer.advance_tick();
            if self.buffer.len() as i32 == count { break; }
        }
        self.buffer.iter().cloned().collect()
    }

    /// `ServerCmdCollector.Serialize`: the commands newer than the last one sent on a stream of this `ID`
    pub fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> {
        self.buffer.clear();
        let mut v = 0;
        if s.id != NO_ID {
            let num = *self.number_id.entry(s.id).or_insert(-1);
            for c in self.allcmds.iter() { if c.number > num { self.buffer.add(c); } }
            v = self.buffer.len() as i32;
            if v != 0 { self.number_id.insert(s.id, self.buffer.get(self.buffer.len() - 1).number); }
        }
        self.debug_count = v;
        s.ser_int(&mut v);
        for j in 0..v as usize { let mut c = self.buffer.get(j).clone(); c.serialize(s)?; }
        Ok(())
    }

    /// `ServerCmdCollector.Clear`
    pub fn clear(&mut self) { self.balancer.clear(); self.buffer.clear(); self.cmds.clear(); self.allcmds.clear(); }
}

// ------------------------------------------------------------------------------------------------ CWInput
/// `CWInput`: the server only loads the buttons of each command
#[derive(Clone, Copy, Debug, Default)]
pub struct CwInput { buttons: i32, update_buttons: i32, lastbuttons: i32 }
impl CwInput {
    pub fn buttons(&self) -> i32 { self.buttons }
    pub fn load(&mut self, buttons: i32) { self.lastbuttons = self.buttons; self.buttons = buttons; }
    /// `SetKey(UKeyCode, KeyState)`: `released` clears the bit, anything else sets it
    pub fn set_key_state(&mut self, ukey: i32, released: bool) {
        if released { if self.buttons & ukey != 0 { self.buttons -= ukey; } } else if self.buttons & ukey == 0 { self.buttons |= ukey; }
    }
    pub fn set_key(&mut self, ukey: i32) { self.update_buttons |= ukey; }
    pub fn get_key_down(&self, ukey: i32) -> bool { self.buttons & ukey != 0 && self.lastbuttons & ukey == 0 }
    pub fn get_key(&self, ukey: i32) -> bool { self.buttons & ukey != 0 }
    pub fn get_key_up(&self, ukey: i32) -> bool { self.buttons & ukey == 0 && self.lastbuttons & ukey != 0 }
    pub fn clear(&mut self) { self.buttons = 0; self.update_buttons = 0; }
}

// ------------------------------------------------------------------------------------------------ MoveController
/// What `Move` reads from the player (`BaseNetPlayer` fields, `Peer` switches, the clock)
pub struct MoveInput<'a> {
    pub input: &'a CwInput,
    pub boots: f32,
    pub frog: f32,
    pub buffs: i32,
    /// `Peer.Info.Hardcore`
    pub hardcore: bool,
    /// `player.Ammo.SpeedReducer`
    pub speed_reducer: f32,
    /// `GameTime.fixedTime`
    pub fixed_time: f32,
    /// `GameTime.deltaTime`: the frame's delta even inside the FixedUpdate steps (the port's GameTime has no fixed-step
    /// override), which `PhysicsBridge.MoveControllerInner` divides the move by for `CharacterController.velocity`
    pub delta_time: f32,
    pub player_id: i32, // TEMP-CMDLOG
    /// `Main.UserInfo.settings.binds.holdWalk` of the server's own (default) settings
    pub hold_walk: bool,
    /// the `CVars` statics (`FlyControl`, `px_windpower`, `g_runSpeed`, ...) after `CVars.Convert` of the globals
    pub cvars: &'a crate::cvars::CVars,
}

/// `ServerMoveController` (with `BaseMoveController`)
/// `MoveController::pool_keep`
#[derive(Clone, Copy, Debug)]
pub struct KeptMover { pub time_since_last_jump: f32, pub collision_flags: CollisionFlags, pub velocity: Vector3 }

#[derive(Clone, Debug)]
pub struct MoveController {
    pub state: MoveState,
    pub seat_bonus_mult: f32,
    pub sit: bool,
    pub prev_position: Vector3,
    time_since_last_jump: f32,
    pub last_grounded_pos: Vector3,
    pub fire_damage: ETimer,
    /// `CollisionDetector.IsCollides`: the port never delivers `OnTriggerEnter` (no Godot area signal is connected), so
    /// it stays false in the C# as well
    pub detector_collides: bool,
    /// the `CharacterController` in the physics world
    pub controller: ColliderId,
}

impl MoveController {
    /// `BaseMoveController.Init` + `ServerMoveController.Init` (the rig part is `PlayerObject::init_controller`)
    pub fn init(phys: &mut LevelPhysics, layer: u32, obj: &mut PlayerObject, position: Vector3) -> Self {
        let p = cw_anim::player::CharacterControllerParams::ADDED_BY_INIT;
        // the body is written where the transform is when `Init` runs (AddComponent on the first spawn, `controller.enabled =
        // true` -> PhysicsBridge.Refresh -> SyncTransform on a pooled one): the pool's spot, before `Position = position`
        let mut cc = cw_physics::CharacterController::new(obj.root_position(), cw_math::godot::GQuat::new(0.0, 0.0, 0.0, 1.0));
        cc.slope_limit = p.slope_limit; cc.step_offset = p.step_offset; cc.radius = p.radius; cc.height = p.height;
        cc.center = p.center; cc.skin_width = p.skin_width; cc.min_move_distance = p.min_move_distance;
        let controller = phys.bridge.add_controller(layer, cc);
        let mut m = Self { state: MoveState::default(), seat_bonus_mult: 1.0, sit: false, prev_position: H_V3INFINITY, time_since_last_jump: 0.0,
            last_grounded_pos: Vector3::ZERO, fire_damage: ETimer::default(), detector_collides: false, controller };
        m.set_position(phys, obj, position);
        obj.init_controller(m.state.euler);
        m
    }

    /// `Position = value`: the transform and, as Unity moves a CharacterController with its transform, the body
    /// (`PhysicsBridge.SyncTransform(controller)`)
    pub fn set_position(&mut self, phys: &mut LevelPhysics, obj: &mut PlayerObject, value: Vector3) {
        if let Some(cc) = phys.bridge.controller_mut(self.controller) { cc.position = value; }
        phys.bridge.sync_transform(self.controller);
        self.state.pos = value;
        obj.set_position(value);
    }

    fn flags(phys: &LevelPhysics, id: ColliderId) -> CollisionFlags { phys.bridge.controller(id).map(|c| c.collision_flags).unwrap_or(CollisionFlags::NONE) }
    /// `IsGrounded => controller.isGrounded || (controller.collisionFlags & Below) != 0`
    pub fn is_grounded(&self, phys: &LevelPhysics) -> bool { Self::flags(phys, self.controller).has(CollisionFlags::BELOW) }
    /// `isMoving`: the horizontal controller velocity above 0.2
    pub fn is_moving(&self, phys: &LevelPhysics) -> bool {
        let v = phys.bridge.controller(self.controller).map(|c| c.velocity).unwrap_or(Vector3::ZERO);
        Vector3::new(v.x, 0.0, v.z).magnitude() > 0.2
    }
    /// `DownCap`
    fn down_cap(&self, phys: &LevelPhysics) -> Vector3 {
        let p = phys.bridge.controller(self.controller).map(|c| c.position).unwrap_or(self.state.pos);
        p - Vector3::UP * (PX_CAPSULEHEIGHT / 2.0 - PX_CAPSULERADIUS)
    }

    /// `ServerMoveController.Tick` (rotations, then `BaseMoveController.Tick` = `Move`). Returns `speed` for `OnGrounded`.
    pub fn tick(&mut self, phys: &mut LevelPhysics, obj: &mut PlayerObject, inp: &MoveInput, dt: f32) -> Vector3 {
        obj.tick_rotations(self.state.euler);
        self.move_(phys, obj, inp, dt)
    }

    /// `RayCastGroundCheck`: a ray down from the bottom of `collider.bounds` (the controller's capsule AABB)
    fn ray_cast_ground_check(&self, phys: &LevelPhysics, fixed_time: f32) -> bool {
        let Some((center, extents)) = phys.bridge.controller_bounds(self.controller) else { return false };
        let origin = center - Vector3::new(0.0, extents.y, 0.0);
        let dbg = phys.bridge.raycast(origin, Vector3::new(0.0, -1.0, 0.0), f32::INFINITY, DEFAULT_RAYCAST_LAYERS);
        if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; println!("[ground] {} origin {} {} {} hit {} dist {} point {}", f(fixed_time), f(origin.x), f(origin.y), f(origin.z), dbg.is_some(), dbg.as_ref().map(|h| f(h.distance)).unwrap_or("-1".into()), dbg.as_ref().map(|h| f(h.point.y)).unwrap_or("0".into())); } // TEMP-CMDLOG
        if let Some(hit) = phys.bridge.raycast(origin, Vector3::new(0.0, -1.0, 0.0), f32::INFINITY, DEFAULT_RAYCAST_LAYERS) {
            let flag = fixed_time - self.time_since_last_jump >= 1.0;
            return (hit.distance as f64) <= 0.5 && flag;
        }
        false
    }

    /// `ServerMoveController.SitCheck`: the client decides; `state.isSeat` comes from `Recieve`
    fn sit_check(&mut self, obj: &mut PlayerObject) {
        if self.state.is_seat {
            if !self.sit { self.sit = true; obj.on_seat(); }
        } else if self.sit { self.sit = false; obj.on_stand(); }
    }

    /// `BaseMoveController.Move` up to (not including) `OnGrounded`
    fn move_(&mut self, phys: &mut LevelPhysics, obj: &mut PlayerObject, inp: &MoveInput, dt: f32) -> Vector3 {
        let u = inp.input;
        let mut num = 0.0f32;
        let mut num2 = 0.0f32;
        let flag = self.ray_cast_ground_check(phys, inp.fixed_time);
        if self.is_grounded(phys) || inp.cvars.fly_control || flag {
            if u.get_key(ukey::UP) { num += 1.0; }
            if u.get_key(ukey::DOWN) { num -= 1.0; }
            if u.get_key(ukey::RIGHT) { num2 += 1.0; }
            if u.get_key(ukey::LEFT) { num2 -= 1.0; }
        }
        let vector = Vector2::new(num2, num).normalized();
        let quaternion = Quaternion::euler(270.0, self.state.euler.y, 0.0);
        // REWRITE 4.1b-2: strafe is Unity local +x = Godot -x
        let vector2 = quaternion * Vector3::new(0.0 - vector.x, 0.0 - vector.y, 0.0);
        self.sit_check(obj);
        if inp.hold_walk { self.state.is_walk = u.get_key(ukey::WALK); } else if u.get_key_down(ukey::WALK) { self.state.is_walk = !self.state.is_walk; }
        if self.is_grounded(phys) { self.state.velocity.y = 0.0; }
        let flag2 = (self.state.is_grounded || self.is_grounded(phys) || flag) && !self.state.is_seat;
        if u.get_key_down(ukey::JUMP) && flag2 {
            self.state.move_dir = vector2;
            if self.is_grounded(phys) {
                // OnJumpUp: empty on the server
                self.state.jump_state = JUMP_UP;
            }
            self.state.velocity.y = calculate_jump_vertical_speed(inp.cvars.g_jump_height);
            self.state.velocity.y *= inp.frog;
            self.time_since_last_jump = inp.fixed_time;
        }
        if self.state.is_grounded { self.state.move_dir = vector2; } else { self.state.move_dir = self.state.move_dir + vector2 * 0.01; }
        // PrepareVelocity
        self.state.speed_reducer = inp.speed_reducer;
        let c = inp.cvars;
        let mut speed = self.state.move_dir * c.g_run_speed * self.state.speed_reducer * inp.boots * self.state.jump_reducer;
        if self.state.is_seat { speed = speed * (c.g_seat_mult * self.seat_bonus_mult); }
        else if self.state.is_walk { speed = speed * c.g_walk_mult; }
        else if num < 0.0 || (num == 0.0 && (num2 > 0.0 || num2 < 0.0)) { speed = speed * 0.85; }
        if (inp.buffs & 524288 != 0 || inp.buffs & 2097152 != 0) && inp.hardcore { speed = speed * (c.g_walk_mult / 2.0); }
        if inp.buffs & 32768 != 0 { speed = speed * (c.g_walk_mult * 0.7); }
        // PostVelocity: empty on the server
        if self.state.velocity.y < -10.0 { self.state.velocity.y = -10.0; }
        self.state.velocity.y -= 9.81 * dt;
        speed.y = self.state.velocity.y;
        let mut flag3 = false;
        let triggers = phys.triggers_layer;
        let down_cap = self.down_cap(phys);
        let hits = phys.bridge.overlap_sphere(down_cap, PX_CAPSULERADIUS, 1 << triggers);
        for c in hits {
            if let Some(lc) = phys.colliders.get(&c) {
                if lc.name == "wind" {
                    flag3 = true;
                    self.state.wind = self.state.wind + lc.forward * dt * inp.cvars.px_windpower;
                }
            }
        }
        self.state.wind = self.state.wind * 0.95;
        if flag3 { self.state.wind.y = 0.0; speed = speed + self.state.wind; }
        else if self.state.wind.magnitude() < dt { self.state.wind = Vector3::ZERO; }
        phys.bridge.delta_time = inp.delta_time;
        phys.bridge.sweep_log = cw_dotnet::dbg::sweep_pid() == Some(inp.player_id); // TEMP-CMDLOG
        if phys.bridge.sweep_log { use cw_dotnet::fmt::f32_to_string as f; let p = phys.bridge.controller(self.controller).map(|c| c.position).unwrap_or_default(); println!("[sweep] move {} from {} {} {}", f(inp.fixed_time), f(p.x), f(p.y), f(p.z)); } // TEMP-CMDLOG
        phys.bridge.move_controller(self.controller, speed * dt, &mut |_, _| {});
        phys.bridge.sweep_log = false; // TEMP-CMDLOG
        self.state.pos = phys.bridge.controller(self.controller).map(|c| c.position).unwrap_or(self.state.pos);
        if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; let m = speed * dt; let p = self.state.pos; let d = self.state.move_dir; println!("[move] {} keys {} {} grounded {} moveDir {} {} {} motion {} {} {} pos {} {} {}", f(inp.fixed_time), f(num), f(num2), self.is_grounded(phys), f(d.x), f(d.y), f(d.z), f(m.x), f(m.y), f(m.z), f(p.x), f(p.y), f(p.z)); } // TEMP-CMDLOG
        let g = self.is_grounded(phys);
        self.state.is_grounded = g;
        self.state.is_fly = !g;
        self.prev_position = self.state.pos;
        obj.set_position(self.state.pos);
        speed
    }

    /// `BaseMoveController.OnGrounded` (after the server part)
    pub fn base_on_grounded(&mut self, dt: f32) {
        if self.state.is_grounded {
            self.state.velocity.y = 0.0;
            if self.state.jump_state != JUMP_NONE { self.state.jump_reducer *= 0.25; }
            self.state.jump_state = JUMP_NONE;
        }
        if self.state.jump_state == JUMP_NONE { self.state.jump_reducer = cw_math::mathf::min(self.state.jump_reducer + dt / 1.0, 1.0); }
        // `if (state.hiPos == float.NaN)`: never true (NaN compares unequal), kept as written
        if !self.state.is_grounded {
            if self.state.hi_pos < self.state.pos.y { self.state.hi_pos = self.state.pos.y; }
        } else {
            self.state.hi_pos = self.state.pos.y;
        }
    }

    /// `ServerMoveController.OnGrounded`'s first part: the fall-out-of-the-world reset and `lastGroundedPos`
    pub fn server_on_grounded_reset(&mut self, phys: &mut LevelPhysics, obj: &mut PlayerObject) {
        if self.state.pos.y < -100.0 {
            let p = self.last_grounded_pos + Vector3::new(0.0, 0.1, 0.0);
            self.set_position(phys, obj, p);
            self.state.velocity.y = 0.0;
        } else if self.state.is_grounded {
            self.last_grounded_pos = self.state.pos;
        }
    }

    /// `OnPoolDespawn`: `controller.enabled = false` (the controller leaves the physics world)
    pub fn despawn(&mut self, phys: &mut LevelPhysics) { phys.bridge.remove_collider(self.controller); }

    /// What the pooled `server_player` object keeps for its next spawn: `BaseMoveController.OnPoolDespawn` leaves
    /// `_timeSinceLastJump` alone, and the `CharacterController` component (only disabled) keeps the `collisionFlags` and
    /// `velocity` of its last `Move` (`IsGrounded` reads the flags on the first tick of the next life).
    pub fn pool_keep(&self, phys: &LevelPhysics) -> KeptMover {
        let (flags, velocity) = phys.bridge.controller(self.controller).map(|c| (c.collision_flags, c.velocity)).unwrap_or((CollisionFlags::NONE, Vector3::ZERO));
        KeptMover { time_since_last_jump: self.time_since_last_jump, collision_flags: flags, velocity }
    }
    /// the `pool_keep` values back on a new life's controller (after `Init`)
    pub fn pool_restore(&mut self, phys: &mut LevelPhysics, k: &KeptMover) {
        self.time_since_last_jump = k.time_since_last_jump;
        if let Some(c) = phys.bridge.controller_mut(self.controller) { c.collision_flags = k.collision_flags; c.velocity = k.velocity; }
    }

    pub fn serialize(&mut self, s: &mut ENetworkStream) -> Result<(), WireError> { self.state.serialize(s) }
}

/// `Utility.CalculateJumpVerticalSpeed`: `Godot.Mathf.Sqrt(2 * g_jumpHeight * Physics.gravity.magnitude)`
pub fn calculate_jump_vertical_speed(g_jump_height: f32) -> f32 { ((2.0 * g_jump_height * GRAVITY.magnitude()) as f64).sqrt() as f32 }

/// C# `Math.Max(float, float)`
fn cs_max(x: f32, y: f32) -> f32 {
    if x != y { if !x.is_nan() { if x > y { x } else { y } } else { x } } else if x.is_sign_negative() { y } else { x }
}

/// `UKeyCode`s `UpdatePlacementInput` releases while planting
pub const PLACEMENT_RELEASED: [i32; 22] = [ukey::UP, ukey::DOWN, ukey::LEFT, ukey::RIGHT, ukey::SIT, ukey::WALK, ukey::KNIFE, ukey::PRIMARY_WEAPON,
    ukey::SECONDARY_WEAPON, ukey::SONAR, ukey::MORTAR, ukey::CLAN_SPECIAL_ABILITY, ukey::FLASHLIGHT, ukey::HIDE_INTERFACE, ukey::TEAM_CHOOSE,
    ukey::TOGGLE, ukey::RELOAD, ukey::AUTO, ukey::FIRE, ukey::AIM, ukey::JUMP, ukey::GRENADE];

