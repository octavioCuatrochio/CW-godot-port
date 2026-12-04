//! Phase 8: the live player object (`server_player` pool item: rig + `ServerMoveController` + `AnimationsThird` + `HitBody`)
//! and the per-player network state:
//! - `ServerNetPlayer.SpawnPlayerObject` / `BaseNetPlayer.SpawnPlayerObject`
//! - `ServerNetPlayer.CallFixedUpdate` / `BaseNetPlayer.CallFixedUpdate`
//! - `ServerNetPlayer.Recieve`, `ServerNetPlayer.Send` -> `BaseServerGame.Serialize` -> `BaseNetPlayer.Serialize`
//! - `ServerMoveController.OnGrounded` / `CallLateUpdate`, `BaseNetPlayer.CallLateUpdate`'s object part
//!
//! The weapons, `UpdateInput`, `ParseSkill`, `PlayerHit` and `Kill` are in `ammo` (Phase 9).
use crate::cvars;
use crate::level_physics::LevelPhysics;
use crate::movement::{buffs, ukey, MoveController, MoveInput, PLACEMENT_RELEASED};
use crate::player::PlayerKey;
use crate::world::{MatchState, SpawnRequest, World};
use cw_anim::player::{PlayerObject, PlayerPrefab};
use crate::world::BackendApi;
use cw_net::{NetMessageInfo, Transport};
use cw_wire::serializables::consts::ENTITY_PLAYER;
use cw_wire::{CwNetworkSerializable, ENetworkStream, WireError, WireReader, WireWriter};

/// one live `server_player` object
pub struct PlayerObj {
    pub obj: PlayerObject,
    pub mover: MoveController,
    /// the `server_player` pool item (`World.player_pool`): the ammunition and the bones' `DamageX`
    pub slot: usize,
}

/// the level's physics and the player prefab (loaded with the level)
pub struct Scene {
    pub physics: LevelPhysics,
    pub prefab: PlayerPrefab,
    /// the `server_grenade` / `server_marker` prefabs of `server_add`
    pub entities: crate::entities::EntityPrefabs,
}


impl<T: Transport, B: BackendApi> World<T, B> {
    /// the level and the player prefab are ready (`Loader.DownloadGameData` + the `server_add` pools)
    pub fn attach_scene(&mut self, scene: Scene) {
        let slot = crate::ammo::PlayerSlot::new(&scene.prefab.hit_damage_x);
        self.player_pool = crate::pool::Pool::new("server_player", vec![slot; crate::ammo::SERVER_PLAYER_POOL_SIZE]);
        use crate::entities::*;
        for (pool, n) in [(EntityPool::Grenade, SERVER_GRENADE_POOL_SIZE), (EntityPool::Marker, SERVER_MARKER_POOL_SIZE), (EntityPool::Placement, SERVER_PLACEMENT_POOL_SIZE), (EntityPool::Beacon, SERVER_BEACON_POOL_SIZE)] {
            if let Some(r) = scene.entities.rotation(pool) { *self.epool_mut(pool) = crate::pool::Pool::new(pool.name(), vec![ServerEntity::new(r); n]); }
        }
        self.scene = Some(scene);
    }

    /// `Peer.Info.Hardcore` / `Peer.HardcoreMode`
    fn hardcore(&self) -> bool { self.info.hardcore }

    // ================================================================== spawn / despawn
    /// `ServerNetPlayer.SpawnPlayerObject` after its `DespawnPlayerObject()` (the caller's): the pool object, then
    /// `BaseNetPlayer.SpawnPlayerObject`
    pub(crate) fn spawn_player_object_native(&mut self, k: PlayerKey, req: &SpawnRequest) {
        let time = self.time.time;
        let now = self.now_f();
        // SingletoneForm<PoolManager>.Instance["server_player"].Spawn() (with the level loaded); DamageX.player = this
        let slot = if self.scene.is_some() {
            match self.player_pool.spawn(|it| it.ammo.reset_on_pool_despawn_pub()) {
                Ok(s) => { self.player_pool.items[s].dx_player = Some(k); Some(s) }
                Err(e) => { self.print(format!("[cw] exception: {e}")); return; }
            }
        } else { None };
        // BaseNetPlayer.SpawnPlayerObject: RevivePlayer
        {
            let p = &mut self.players[k];
            p.player_info.dead = false;
            p.player_info.health = self.globals.cvars.g_base_health_amount;
            p.player_info.buffs = buffs::NONE;
            p.player_info.armor = 0.0;
            p.revive_time = time;
            p.u_input.clear();
            p.uc.clear();
        }
        // ServerNetPlayer.RevivePlayer: the VIP, spectator_timer.Stop()
        self.revive_vip(k);
        self.players[k].spectator_timer.stop();
        let secondary = if req.secondary_index == -1 { 0 } else { req.secondary_index };
        let primary = if req.primary_index == -1 { 127 } else { req.primary_index };
        let Some(s) = slot else { self.hooks.spawn_player_object(k, req); return };
        {
            let a = &mut self.player_pool.items[s].ammo.state;
            a.primary_index = primary;
            a.secondary_index = secondary;
            a.primary_mod = req.primary_mod;
            a.secondary_mod = req.secondary_mod;
            a.primary_state.repair_info = req.primary_repair_info;
            a.secondary_state.repair_info = req.secondary_repair_info;
            a.primary_state.mods = req.primary_mods.clone();
            a.secondary_state.mods = req.secondary_mods.clone();
            a.weapon_kit = req.weapon_kit;
        }
        // ammo.Init(this); ammo.AfterInit(); CheckBinoculars()
        self.ammo_init(k, s);
        // PoolManager["server_player"].Spawn(): the item's GameObject, instantiated on its first spawn only
        let pooled = self.player_pool.items[s].obj.0.take();
        let scene = self.scene.as_mut().unwrap();
        let mut obj = match pooled {
            Some(o) => o,
            None => match scene.prefab.instantiate(crate::movement::G_TICKRATE as usize) {
                Ok(o) => o,
                Err(e) => { self.print(format!("[cw] exception: server_player: {e}")); return; }
            },
        };
        let layer = scene.prefab.layer.clamp(0, 31) as u32;
        // controller.Init(this, pos); controller.state.euler = euler; controller.Position = pos
        let mut mover = MoveController::init(&mut scene.physics, layer, &mut obj, req.pos);
        mover.state.euler = req.euler;
        mover.set_position(&mut scene.physics, &mut obj, req.pos);
        if let Some(k) = self.player_pool.items[s].mover_kept { mover.pool_restore(&mut scene.physics, &k); }
        self.objs.insert(k, PlayerObj { obj, mover, slot: s });
        // controller.CallLateUpdate(); animationsThird.CallLateUpdate()
        self.controller_call_late_update(k);
        self.animations_third_late_update(k);
        // ParseSkill / ParseClanSkill, or EnableHardCoreSkills
        self.apply_spawn_skills(k);
        self.players[k].immortal_timer.start(now);
        if let Some(w) = self.player_pool.items[s].ammo.c_primary {
            if self.weapon_pool.items[w].is_abakan() { self.weapon_pool.items[w].abakan_first_shot = true; }
        }
        if self.players[k].is_first_spawn {
            self.players[k].start_suspect_cooldown = self.globals.cvars.start_suspect_cooldown_time as f32;
            self.players[k].is_first_spawn = false;
        }
        // ServerNetPlayer: hitBody; fullBag = cPrimary.bagSize; AddMagOnce = false
        if let Some(w) = self.player_pool.items[s].ammo.c_primary { self.players[k].full_bag = self.weapon_pool.items[w].bag_size; }
        self.players[k].add_mag_once = false;
    }

    /// the object half of `BaseNetPlayer.DespawnPlayerObject`: the pool item goes back (`OnPoolDespawn`: `controller.enabled = false`)
    pub(crate) fn despawn_player_object_native(&mut self, k: PlayerKey) {
        if let Some(mut o) = self.objs.remove(&k) {
            // ServerNetPlayer.DespawnPlayerObject: the DamageX resets (Pelvis and Spine1 keep their X)
            {
                use cw_anim::hitbody::HitBone as B;
                let dx = &mut self.player_pool.items[o.slot].dx;
                for b in [B::Spine1, B::Pelvis, B::Head, B::RUpperArm, B::LUpperArm] { dx[b.index()].armor = false; }
                for (b, x) in [(B::Head, 10.0), (B::LCalf, 0.6), (B::LThigh, 0.8), (B::RCalf, 0.6), (B::RThigh, 0.8), (B::LUpperArm, 0.7),
                               (B::LForearm, 0.5), (B::RUpperArm, 0.7), (B::RForearm, 0.5)] { dx[b.index()].x = x; }
            }
            if let Some(scene) = self.scene.as_mut() {
                self.player_pool.items[o.slot].mover_kept = Some(o.mover.pool_keep(&scene.physics));
                o.mover.despawn(&mut scene.physics);
            }
            // Pool.Despawn -> OnPoolDespawn of the object's components; the GameObject goes back to the pool item
            o.obj.on_pool_despawn();
            self.player_pool.items[o.slot].obj.0 = Some(o.obj);
            self.player_slot_despawn(o.slot);
        }
        self.hooks.despawn_player_object(k);
    }

    // ================================================================== FixedUpdate
    /// `ServerNetPlayer.CallFixedUpdate`
    pub(crate) fn player_call_fixed_update(&mut self, k: PlayerKey) {
        let Some(g) = self.game.as_ref() else { return };
        let (state, rounded, td) = (g.state, g.is_rouned_game(), g.mode == crate::globals::MODE_TARGET_DESIGNATION);
        let now = self.now_f();
        let loaded = self.is_game_loaded();
        {
            let p = &mut self.players[k];
            if !rounded && state == MatchState::RoundGoing && p.spectator_timer.elapsed(now) > 300.0 { p.kick_by_idle = true; }
        }
        let ping = match self.players[k].network_player {
            Some(np) if !np.is_virtual() => self.net.get_average_ping(np.owner.unwrap_or(0)),
            _ => 0, // `CVars.n_ping` = 0 (CVars.cs:448)
        };
        self.players[k].player_info.ping = ping;
        if self.players[k].is_spectactor() { return; }
        let cmds = self.players[k].uc.pop(now);
        let length = cmds.len();
        for cmd in &cmds {
            if let Some(o) = self.objs.get_mut(&k) { o.mover.state.euler = cmd.euler; }
            {
                let p = &mut self.players[k];
                p.player_info.packet_latency = cmd.packet_latency;
                p.player_info.number = cmd.number;
                if state == MatchState::RoundGoing {
                    if !p.idle_timer.enabled() && loaded {
                        p.idle_timer.start(now);
                        p.cached_cmd = cmd.clone();
                    } else if p.idle_timer.elapsed(now) > 10.0 && (p.cached_cmd.buttons != cmd.buttons || p.cached_cmd.euler != cmd.euler) {
                        p.idle_timer.start(now);
                        p.cached_cmd = cmd.clone();
                    }
                    if p.idle_timer.elapsed(now) > 90.0 { p.kick_by_idle = true; }
                }
                p.u_input.load(cmd.buttons);
                p.cheat_buttons = 0;
                p.cheat_buttons |= cmd.cheat_buttons;
            }
            self.base_call_fixed_update(k);
            if self.players[k].is_dead_or_spectactor() { break; }
            if td && self.placement().is_some() && self.players[k].player_info.buffs & buffs::PLACEMENT != 0 {
                let difuse = self.players[k].is_bear() ^ self.is_bear_placement();
                self.player_placement(k, difuse);
            }
        }
        let bad_ping = self.globals.bad_ping;
        let p = &mut self.players[k];
        if state == MatchState::RoundGoing {
            if length == 0 && !p.idle_timer.enabled() { p.idle_timer.start(now); }
            if !td && !p.is_alive() && p.idle_timer.elapsed(now) > 90.0 { p.kick_by_idle = true; }
        }
        if p.player_info.ping >= bad_ping && p.ping_time < 0.0 { p.ping_time = now; }
        else if p.player_info.ping < bad_ping { p.ping_time = -1.0; }
        else if p.ping_time + 5.0 < now { p.kick_by_ping = true; }
    }

    /// `BaseNetPlayer.CallFixedUpdate`
    fn base_call_fixed_update(&mut self, k: PlayerKey) {
        let time = self.time.time;
        if self.players[k].is_dead_or_spectactor() { self.players[k].shot_timer.stop(); }
        if !self.players[k].is_alive() { return; }
        {
            let p = &mut self.players[k];
            if p.hightlited_time > time { p.player_info.buffs |= buffs::HILIGHTED; }
            else if p.player_info.buffs & 4096 != 0 { p.player_info.buffs ^= buffs::HILIGHTED; }
        }
        if !self.objs.contains_key(&k) { return; }
        // UpdatePlacementInput
        {
            let p = &mut self.players[k];
            let beacon_user = p.player_info.buffs & 32 != 0;
            let in_zone = p.player_info.buffs & 16 != 0;
            if p.u_input.get_key(ukey::INTERACTION) && beacon_user && in_zone {
                for key in PLACEMENT_RELEASED { p.u_input.set_key_state(key, true); }
            }
        }
        // CVars.g_one_div_tickrate
        let dt = 1.0 / crate::movement::G_TICKRATE as f32;
        self.player_update_input(k);
        self.ammo_tick(k, dt);
        if self.objs.contains_key(&k) { self.controller_tick(k, dt); }
    }

    /// `controller.Tick(dt)` -> `ServerMoveController.Tick` -> `Move` -> `ServerMoveController.OnGrounded`
    fn controller_tick(&mut self, k: PlayerKey, dt: f32) {
        let speed_reducer = self.ammo_speed_reducer(k);
        let Some(mut o) = self.objs.remove(&k) else { return };
        let Some(scene) = self.scene.as_mut() else { self.objs.insert(k, o); return };
        let p = &self.players[k];
        let inp = MoveInput {
            input: &p.u_input, boots: p.boots, frog: p.frog, buffs: p.player_info.buffs, hardcore: self.info.hardcore,
            speed_reducer, fixed_time: self.time.fixed_time, delta_time: self.time.delta_time(), player_id: p.player_info.player_id,
            // `Main.UserInfo.settings.binds.holdWalk`: the server's own settings keep the default (UserBinds.cs:75)
            hold_walk: true, cvars: &self.globals.cvars,
        };
        let _speed = o.mover.tick(&mut scene.physics, &mut o.obj, &inp, dt);
        // ServerMoveController.OnGrounded
        o.mover.server_on_grounded_reset(&mut scene.physics, &mut o.obj);
        let now = self.now_f();
        let mut zones = Vec::new();
        {
            let b = self.players[k].player_info.buffs;
            let fd = o.mover.fire_damage.elapsed(now);
            if b & 2 != 0 && fd > 0.5 { zones.push(buffs::FIRE); }
            if (b & 131072 != 0 && fd > 0.5) || (b & 262144 != 0 && fd > 0.5) {
                let bear = self.players[k].is_bear();
                zones.push(if !bear { buffs::BEAR_BASE_HURT } else { buffs::USEC_BASE_HURT });
            }
            if (b & 32768 != 0 && fd > 0.5) || o.mover.detector_collides { zones.push(buffs::BRUNO_HELIX); }
        }
        // the fall test reads the controller's state, which a kill (the object despawned) leaves as it is
        let (hi_pos, pos_y, grounded) = (o.mover.state.hi_pos, o.mover.state.pos.y, o.mover.state.is_grounded);
        self.objs.insert(k, o);
        let mut dead = false;
        for buff in zones {
            // InZoneDamage: re-checks the buff and the timer (an earlier hit stops the timer)
            let elapsed = self.objs.get(&k).map(|o| o.mover.fire_damage.elapsed(now)).unwrap_or(0.0);
            if self.players[k].player_info.buffs & buff != 0 && !(elapsed <= 0.5) {
                if let Some(o) = self.objs.get_mut(&k) { o.mover.fire_damage.stop(); }
                if self.self_damage(k, 10.0, 0.0) { dead = true; }
            }
        }
        // the fall damage
        let p = &self.players[k];
        if hi_pos - pos_y > 3.5 && grounded && p.frog == 1.0 && p.boots == 1.0 {
            let mut num = (hi_pos - pos_y - 3.0) / 5.4 * 100.0;
            if self.pi_skill(k, crate::enums::skills::fall) { num /= 2.0; }
            if self.self_damage(k, num, 0.0) { return; }
            if self.hardcore() && num > 60.0 && !self.immortal(k) { self.players[k].player_info.buffs |= buffs::BROKEN_LEG; }
        }
        // base.OnGrounded (a despawned controller keeps no state here)
        if dead { return; }
        if let Some(o) = self.objs.get_mut(&k) { o.mover.base_on_grounded(dt); }
    }

    // ================================================================== LateUpdate
    /// `ServerMoveController.CallLateUpdate`: the trigger buffs
    pub(crate) fn controller_call_late_update(&mut self, k: PlayerKey) {
        let now = self.now_f();
        let mode = self.game.as_ref().map(|g| g.mode).unwrap_or(-1);
        // the Target Designation cases read `Peer.ServerGame.Placement` (null: the C# throws; the triggers only exist while it is set)
        let td = mode == crate::globals::MODE_TARGET_DESIGNATION;
        let bear_placement = self.is_bear_placement();
        let (pl_ready, pl_waiting) = self.placement().map(|p| (p.is_ready_or_placing(), p.is_waiting_or_deplacing())).unwrap_or((false, false));
        let pl_user = self.placement_player_id() == self.players[k].id();
        let on_placement_team = self.players[k].is_bear() == bear_placement;
        let Some(scene) = self.scene.as_mut() else { return };
        let Some(o) = self.objs.get_mut(&k) else { return };
        let p = &mut self.players[k];
        let b = &mut p.player_info.buffs;
        for bit in [2, 16, 32, 32768, 131072, 262144] { if *b & bit != 0 { *b -= bit; } }
        if o.mover.detector_collides {
            *b |= buffs::BRUNO_HELIX;
            if !o.mover.fire_damage.enabled() { o.mover.fire_damage.start(now); }
        }
        let triggers = scene.physics.triggers_layer;
        let hits = scene.physics.bridge.overlap_sphere(o.mover.state.pos, 1.0, 1 << triggers);
        for c in hits {
            let Some(lc) = scene.physics.colliders.get(&c) else { continue };
            match lc.name.as_str() {
                "fire" => { *b |= buffs::FIRE; if !o.mover.fire_damage.enabled() { o.mover.fire_damage.start(now); } }
                "bearBaseHurt" if mode == crate::globals::MODE_TACTICAL_CONQUEST => { *b |= buffs::BEAR_BASE_HURT; if !o.mover.fire_damage.enabled() { o.mover.fire_damage.start(now); } }
                "usecBaseHurt" if mode == crate::globals::MODE_TACTICAL_CONQUEST => { *b |= buffs::USEC_BASE_HURT; if !o.mover.fire_damage.enabled() { o.mover.fire_damage.start(now); } }
                "bruno_helix" => { *b |= buffs::BRUNO_HELIX; if !o.mover.fire_damage.enabled() { o.mover.fire_damage.start(now); } }
                "diffuse" => {
                    if td && !on_placement_team && pl_waiting { *b |= buffs::PLACEMENT; if pl_user { *b |= buffs::BEACON_USER; } }
                }
                "placement_0" | "placement_1" | "placement_2" => {
                    if td && on_placement_team && pl_ready { *b |= buffs::PLACEMENT; if pl_user { *b |= buffs::BEACON_USER; } }
                }
                _ => {}
            }
        }
    }

    /// `animationsThird.CallLateUpdate()` (the server's `AnimationsThird` on the pool object)
    pub(crate) fn animations_third_late_update(&mut self, k: PlayerKey) {
        let Some(st) = self.third_state(k) else { return };
        let Some(o) = self.objs.get_mut(&k) else { return };
        o.obj.animations_late_update(&st);
    }

    /// `BaseNetPlayer.CallLateUpdate` (alive with an object) and the `hitBody.Add` / buff upkeep of `ServerNetPlayer.CallLateUpdate`
    pub(crate) fn player_object_late_update(&mut self, k: PlayerKey) {
        // BaseNetPlayer.CallLateUpdate: the report cooldowns tick for every player
        let dt = self.time.delta_time();
        self.players[k].start_suspect_cooldown -= dt;
        self.players[k].suspect_cooldown -= dt;
        if !(self.players[k].is_alive() && self.objs.contains_key(&k)) { return; }
        self.controller_call_late_update(k);
        self.animations_third_late_update(k);
        self.ammo_call_late_update(k);
        let st = self.server_time();
        let now = self.now_f();
        if let Some(o) = self.objs.get_mut(&k) { o.obj.hit_add(st); }
        let p = &mut self.players[k];
        if p.player_info.buffs & 4 != 0 { p.player_info.buffs -= 4; }
        let immortal = p.immortal_timer.enabled() && p.immortal_timer.elapsed(now) < p.immortality_time;
        if immortal { p.player_info.buffs |= buffs::IMMORTAL; }
        if p.player_info.buffs & 64 != 0 { p.player_info.buffs -= 64; }
        let is_night = self.game.as_ref().map(|g| g.flow.is_night).unwrap_or(false);
        let hardcore = self.info.hardcore;
        let p = &mut self.players[k];
        // `UserInfo` is read without a check in the C# (a player object implies a loaded profile)
        let (night_skill, regen1, regen2, officer) = match p.user_info.as_ref() {
            Some(u) => (u.skill_unlocked(cvars::SKILL_CAR_NIGHT) || u.skill_unlocked(cvars::SKILL_CAR_NIGHT2),
                u.skill_unlocked(cvars::SKILL_REGEN1), u.skill_unlocked(cvars::SKILL_REGEN2), u.clan_role() <= 2),
            None => (false, false, false, true),
        };
        if night_skill && is_night { p.player_info.buffs |= buffs::IS_NIGHT; }
        if p.player_info.buffs & 8 != 0 { p.player_info.buffs -= 8; }
        let mut num = 0.0f32;
        if regen1 { num = 40.0; }
        if regen2 { num = 60.0; }
        if num > 0.0 && p.player_info.health < num {
            if p.regen.enabled() {
                if p.regen.elapsed(now) > 0.33 {
                    p.player_info.health += 1.0;
                    if p.player_info.health > num { p.player_info.health = num; }
                    p.regen.stop();
                }
            } else { p.regen.start(now); }
            p.player_info.buffs |= buffs::HEALTH_BOOST;
        }
        if !p.add_health_once_by_life && p.player_info.buffs & 0x2000000 != 0 {
            p.add_health_once_by_life = true;
            p.player_info.health += 20.0;
        }
        if p.player_info.buffs & 0x4000000 != 0 && p.player_info.health < 75.0 {
            if p.regen.enabled() {
                if p.regen.elapsed(now) > if officer { 1.0 } else { 2.0 } {
                    p.player_info.health += 5.0;
                    if p.player_info.health >= 75.0 { p.player_info.health = 75.0; }
                    p.regen.stop();
                }
            } else { p.regen.start(now); }
        }
        // `if (!BIT(buffs, 0x8000000) || AddMagOnce || !Ammo.CurrentWeapon.IsPrimary || ...) {}`: an empty body in the C#
        if !p.set_damage_weapon_reducer {
            if p.player_info.buffs & 0x10000000 != 0 {
                p.set_damage_weapon_reducer = true;
                self.g_damage_weapon_reducer *= 0.5;
            } else {
                self.g_damage_weapon_reducer = 1.0;
            }
        }
        let p = &mut self.players[k];
        if hardcore && p.player_info.health < 10.0 && p.is_alive() {
            p.player_info.buffs |= buffs::BLEED;
            if p.player_info.health < 1.0 {
                if p.player_info.buffs & buffs::BLEED != 0 { p.player_info.buffs -= buffs::BLEED; }
                let id = p.id();
                match p.last_hitted.filter(|&lh| self.players.get(lh).is_some()) {
                    Some(lh) => {
                        self.stats_safe_kill(lh, false, false, k, crate::enums::weapon_nature::knife, None);
                        let idx = self.weapon_equiped_index(lh);
                        let wk = self.players[lh].stats.as_ref().and_then(|s| usize::try_from(idx).ok().and_then(|i| s.weapon_kills.get(i).copied())).unwrap_or(0);
                        self.player_kill(k, lh, idx, false, id, "legs", cw_math::Vector3::ZERO, wk);
                    }
                    None => {
                        self.stats_suicide(k, k);
                        self.player_kill(k, k, 123, false, id, "legs", cw_math::Vector3::ZERO, 0);
                    }
                }
            } else if p.bleeding_timer.enabled() && p.is_alive() {
                if p.bleeding_timer.elapsed(now) > 2.0 { p.player_info.health -= 1.0; p.bleeding_timer.stop(); }
            } else {
                p.bleeding_timer.start(now);
            }
        }
        let p = &mut self.players[k];
        if p.player_info.buffs & buffs::VIP != 0 { p.player_info.buffs -= buffs::VIP; }
        if p.vip { p.player_info.buffs |= buffs::VIP; }
    }

    /// `BaseNetPlayer.WeaponEquipedIndex` (alive: `equiped` follows the ammunition)
    pub(crate) fn weapon_equiped_index(&mut self, k: PlayerKey) -> i32 {
        if self.players[k].is_alive() {
            if let Some(s) = self.slot_of(k) { self.players[k].equiped = self.player_pool.items[s].ammo.state.equiped; }
        }
        let p = &self.players[k];
        if p.equiped == crate::weapon::equiped::SECONDARY { p.secondary_index } else { p.primary_index }
    }

    // ================================================================== network state
    /// `ServerNetPlayer.Recieve` (the player's client state: loading, commands, `playerState`, the anti-cheat trailer)
    pub(crate) fn player_recieve(&mut self, k: PlayerKey, payload: &[u8], info: &NetMessageInfo) {
        let game_time = self.net.time();
        let mut s = ENetworkStream::new_reader(WireReader::new(payload), game_time, info.time);
        if s.is_no_update() { return; }
        if let Err(e) = self.player_recieve_inner(k, &mut s) { self.print(format!("[cw] exception: {e:?}")); }
    }

    fn player_recieve_inner(&mut self, k: PlayerKey, s: &mut ENetworkStream) -> Result<(), WireError> {
        let anti_cheat = self.anti_cheat_server;
        let slot = self.slot_of(k);
        let p = &mut self.players[k];
        let mut v: i16 = 0;
        s.ser_short(&mut v);
        if v & 4 != 0 { s.ser_int(&mut p.player_info.loading); }
        if v & 2 != 0 { p.uc.deserialize(s)?; }
        s.ser_int(&mut p.player_state);
        if let Some(sl) = slot {
            let ps = p.player_state;
            let num = ps >> 5;
            let a = &mut self.player_pool.items[sl].ammo;
            if !a.state.support_ready && num != 0 && num != a.state.equiped {
                a.state.equiped = num;
                self.ammo_break_reload(sl);
            }
            if let Some(o) = self.objs.get_mut(&k) { o.mover.state.is_seat = (ps & 4) != 0; }
            self.ammo_auto_change_aim_mode(sl, (ps & 2) != 0);
        }
        let p = &mut self.players[k];
        if anti_cheat && s.remaining_ints() >= 2 {
            let (mut violation, mut emu) = (0, 0);
            s.ser_int(&mut violation);
            s.ser_int(&mut emu);
            p.ac_violation = violation;
            p.ac_emu = emu;
            if emu != 0 { p.keepalive_timer = cvars::KEEPALIVE_TIMER_VALUE; }
        }
        Ok(())
    }

    /// `OnSerializeNetworkView` writing: `new eNetworkStream(update, stream, time)` (the update int), then `Send` unless NoUpdate
    pub(crate) fn player_serialize_view(&mut self, k: PlayerKey, w: &mut WireWriter) {
        let update = self.players[k].update;
        let mut s = ENetworkStream::new_writer_raw(update);
        if !s.is_no_update() {
            if let Err(e) = self.player_send(k, &mut s) { self.print(format!("[cw] exception: {e:?}")); }
        }
        w.put_data(s.written());
    }

    /// `ServerNetPlayer.Send`
    fn player_send(&mut self, k: PlayerKey, s: &mut ENetworkStream) -> Result<(), WireError> {
        {
            let p = &mut self.players[k];
            if let Some(st) = p.stats.as_ref() {
                p.player_info.points = st.obtained_xp as i32;
                p.player_info.kill_count = st.kills;
                p.player_info.death_count = st.deaths;
            }
            s.id = p.id();
        }
        self.server_game_serialize(s);
        let p = &mut self.players[k];
        p.packet_num += 1;
        s.ser_int(&mut p.packet_num);
        Ok(())
    }

    /// `BaseServerGame.Serialize`: `SerializeList(serverNetPlayers)`, `SerializeList(serverEntities)` (exceptions are logged)
    fn server_game_serialize(&mut self, s: &mut ENetworkStream) {
        let keys: Vec<PlayerKey> = self.game.as_ref().map(|g| g.server_net_players.clone()).unwrap_or_default();
        let mut v = keys.len() as i16;
        s.ser_short(&mut v);
        let mut err = None;
        for k in keys {
            let mut id = self.players[k].id();
            s.ser_int(&mut id);
            let mut et = ENTITY_PLAYER;
            s.ser_enum(&mut et);
            if let Err(e) = self.base_net_player_serialize(k, s) { err = Some(e); break; }
        }
        // the exception ends BaseServerGame.Serialize's try block; the mode's tail is still written
        if let Some(e) = err { self.print(format!("[cw] exception: {e:?}")); self.mode_serialize_tail(s); return; }
        self.serialize_entities(s);
        self.mode_serialize_tail(s);
    }

    /// `BaseNetPlayer.Serialize`
    fn base_net_player_serialize(&mut self, k: PlayerKey, s: &mut ENetworkStream) -> Result<(), WireError> {
        let p = &mut self.players[k];
        p.player_info.serialize(s)?;
        if p.is_alive() {
            let slot = match self.objs.get_mut(&k) {
                Some(o) => { o.mover.serialize(s)?; o.slot }
                // a live player without an object (the C# throws a NullReferenceException on `controller`)
                None => return Err(WireError::BadData("NullReferenceException: controller")),
            };
            self.player_pool.items[slot].ammo.state.serialize(s)?;
            self.players[k].uc.serialize(s)?;
        }
        Ok(())
    }
}

impl MoveController {
    /// `BaseMoveController.SpeedMult`
    pub fn speed_mult(&self, boots: f32, c: &crate::cvars::CVars) -> f32 {
        let mut v = self.state.move_dir * c.g_run_speed * self.state.speed_reducer * boots * self.state.jump_reducer;
        if self.state.is_seat { v = v * (c.g_seat_mult * 1.9 * self.seat_bonus_mult); }
        else if self.state.is_walk { v = v * (c.g_walk_mult * 2.5); }
        else { v = v * 1.4; }
        v.magnitude() / c.g_run_speed
    }
}
