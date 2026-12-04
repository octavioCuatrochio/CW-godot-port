//! `Routine` / `Invokes` (Port/Runtime/Routine.cs, Invokes.cs, UnityRuntime.cs): each coroutine of the join and quit paths is an
//! explicit state machine on a list kept in start order, resumed in the slot the C# resumes it in: invokes then non-end-of-frame
//! coroutines in `FrameMid`, end-of-frame coroutines at `EndOfFrame`. A routine runs synchronously up to its first `await`
//! (`RoutineBuilder.Start`), a routine started while a slot runs is not visited by that slot (`RunAll` iterates a snapshot),
//! and routines of an inactive owner wait (they are stopped when the owner is despawned: `OnDisable` -> `StopAll`).
use crate::player::PlayerKey;
use crate::world::{BackendApi, World};
use cw_backend::Answer;
use cw_net::Transport;

/// what a suspended routine waits for (Routine.cs `Wait`)
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Wait { Frame, Seconds(f32), EndOfFrame, Routine(u64) }

/// the `MonoBehaviour` that owns a routine / invoke (`Routine.Start(owner, ...)`)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Owner { Peer, HtmlLayer, Player(PlayerKey), PoolItem(PlayerKey), Game, Entity(crate::entities::EntityRef), /** the level's spawned `Placement` */ Placement }

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum WebKind { Verify, Profile, Mastering, Save }

#[derive(Clone, Debug)]
pub enum Step {
    /// `Peer.CloseConnection(player, delay)`: `await Routine.Start(this, WaitForRealTimeSeconds(delay)); eNetwork.CloseConnection(player, "", "")`
    CloseConnection { owner: Option<i32>, nested: u64 },
    /// `ServerNetPlayer.Disconnect(string reason)` (the 2 s routine)
    PlayerDisconnect { key: PlayerKey, reason: String, stage: u8, nested: u64 },
    /// `MonoExtensionMethods.WaitForRealTimeSeconds(duration)`
    RealWait { duration: f32, last: f32, delta: f32 },
    /// `HtmlLayer.AsyncRequest(...)`: `while (!isDone) await EndOfFrame;` (failed callback if it failed), `await EndOfFrame`, then `finished`
    Web { key: PlayerKey, load_sent_id: i32, kind: WebKind, ticket: u64, stage: u8, answer: Option<Answer> },
    /// a `ServerEntity` routine (`GrenadeExplosion`, `MortarStart`, `SonarStart`) after an await
    Entity { e: crate::entities::EntityRef, stage: crate::entities::EntityStage, end_time: f32 },
    /// `BaseServerGame.MortarExplosionEnum(player, poses)` (started with the name "MortarExplosionEnum")
    MortarBarrage { player: PlayerKey, poses: Vec<cw_math::Vector3>, i: usize, stage: u8 },
    /// `ServerEntity.PlacementStartEnum()` (stage n: after the n-th wait)
    PlacementEntity { e: crate::entities::EntityRef, stage: u8 },
    /// `Placement.Launch()` (stage n: after the n-th wait)
    PlacementLaunch { stage: u8 },
}

#[derive(Clone, Debug)]
pub struct Routine { pub id: u64, pub owner: Owner, pub wait: Wait, pub step: Step, pub done: bool }

/// the method an `Invoke` calls by name
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum InvokeMethod { PoolDespawn(PlayerKey), PlayerDisconnect(PlayerKey), UpdateNight }

#[derive(Clone, Debug)]
pub struct InvokeEntry { pub owner: Owner, pub method: InvokeMethod, pub at: f32, /** `repeat` (< 0: a one-shot `Invoke`) */ pub repeat: f32 }

impl<T: Transport, B: BackendApi> World<T, B> {
    fn owner_active(&self, o: Owner) -> bool {
        match o { Owner::Peer | Owner::HtmlLayer => true, Owner::Game => self.game.is_some(), Owner::Player(k) | Owner::PoolItem(k) => self.players.get(k).map(|p| p.active).unwrap_or(false), Owner::Entity(e) => self.entity_active(e), Owner::Placement => self.placement().is_some() }
    }

    /// `Routine.Start(owner, routine)`: registers a routine whose first step already ran and suspended
    pub(crate) fn start_routine(&mut self, owner: Owner, wait: Wait, step: Step) -> u64 {
        let id = self.next_routine;
        self.next_routine += 1;
        self.routines.push(Routine { id, owner, wait, step, done: false });
        id
    }

    /// `WaitForRealTimeSeconds(duration)`: runs to its first await synchronously, like every routine
    pub(crate) fn start_real_wait(&mut self, owner: Owner, duration: f32) -> u64 {
        let now = self.now_f();
        let mut step = Step::RealWait { duration, last: now, delta: 0.0 };
        let done = Self::real_wait_resume(&mut step, now, self.time.time_scale);
        let id = self.start_routine(owner, Wait::Frame, step);
        if done { self.finish(id); }
        id
    }

    /// the loop body of `WaitForRealTimeSeconds`; true when the routine ended
    fn real_wait_resume(step: &mut Step, now: f32, time_scale: f32) -> bool {
        if let Step::RealWait { duration, last, delta } = step {
            if *delta < *duration {
                *delta += time_scale * (now - *last);
                *last = now;
                return false;
            }
        }
        true
    }

    fn finish(&mut self, id: u64) { if let Some(r) = self.routines.iter_mut().find(|r| r.id == id) { r.done = true; } }
    /// the routine ended (its last step ran)
    pub(crate) fn finish_routine(&mut self, id: u64) { self.finish(id); }
    /// the routine awaits `wait`, then resumes at `step`
    pub(crate) fn set_routine(&mut self, id: u64, wait: Wait, step: Step) { self.set_step(id, step); self.set_wait(id, wait); }
    fn routine_done(&self, id: u64) -> bool { self.routines.iter().find(|r| r.id == id).map(|r| r.done).unwrap_or(true) }

    /// `Routine.StopAll(owner)`
    pub(crate) fn stop_all(&mut self, owner: Owner) { for r in self.routines.iter_mut() { if r.owner == owner { r.done = true; } } }
    /// `Invokes.CancelInvoke(owner, method?)` for one owner
    pub(crate) fn cancel_invokes(&mut self, owner: Owner, only: Option<InvokeMethod>) { self.invokes.retain(|e| !(e.owner == owner && only.map(|m| m == e.method).unwrap_or(true))); }
    /// `Invokes.Invoke(owner, method, time)`
    pub(crate) fn invoke(&mut self, owner: Owner, method: InvokeMethod, delay: f32) {
        let at = self.time.time + delay;
        self.invokes.push(InvokeEntry { owner, method, at, repeat: -1.0 });
    }
    /// `InvokeRepeating(method, time, repeatRate)`
    pub(crate) fn invoke_repeating(&mut self, owner: Owner, method: InvokeMethod, time: f32, repeat: f32) {
        let at = self.time.time + time;
        self.invokes.push(InvokeEntry { owner, method, at, repeat });
    }

    fn ready(&self, r: &Routine, end_of_frame: bool) -> bool {
        match r.wait {
            Wait::Frame => !end_of_frame,
            Wait::EndOfFrame => end_of_frame,
            _ if end_of_frame => false,
            Wait::Seconds(until) => self.time.time >= until,
            Wait::Routine(id) => self.routine_done(id),
        }
    }

    /// `UnityRuntime.FrameMid`'s invoke loop: due entries in list order, removed before they run
    pub(crate) fn run_invokes(&mut self) {
        let snapshot = self.invokes.clone();
        for e in snapshot {
            let Some(pos) = self.invokes.iter().position(|x| x.owner == e.owner && x.method == e.method && x.at == e.at) else { continue };
            if self.time.time < e.at { continue; }
            // Unity schedules a repeat from the previous target time (UnityRuntime.cs:384)
            if e.repeat >= 0.0 { self.invokes[pos].at += if e.repeat <= 0.0 { 0.0 } else { e.repeat }; } else { self.invokes.remove(pos); }
            // `e.target.isActiveAndEnabled || e.repeat < 0`: a one-shot runs even on an inactive owner
            if !(self.owner_active(e.owner) || e.repeat < 0.0) { continue; }
            match e.method {
                InvokeMethod::PoolDespawn(k) => self.pool_despawn(k),
                InvokeMethod::PlayerDisconnect(k) => self.player_disconnect_no_arg(k),
                InvokeMethod::UpdateNight => self.update_night(),
            }
        }
    }

    /// `Routine.RunAll(endOfFrame)`
    pub(crate) fn run_routines(&mut self, end_of_frame: bool) {
        let snapshot: Vec<u64> = self.routines.iter().map(|r| r.id).collect();
        for id in snapshot {
            let Some(r) = self.routines.iter().find(|r| r.id == id).cloned() else { continue };
            if r.done || !self.owner_active(r.owner) || !self.ready(&r, end_of_frame) { continue; }
            self.step_routine(r);
        }
        self.routines.retain(|r| !r.done);
    }

    fn set_wait(&mut self, id: u64, w: Wait) { if let Some(r) = self.routines.iter_mut().find(|r| r.id == id) { r.wait = w; } }
    fn set_step(&mut self, id: u64, s: Step) { if let Some(r) = self.routines.iter_mut().find(|r| r.id == id) { r.step = s; } }

    /// `Routine.Step()`: resume after the await
    fn step_routine(&mut self, r: Routine) {
        let id = r.id;
        match r.step {
            Step::RealWait { .. } => {
                let mut s = r.step.clone();
                let now = self.now_f();
                if Self::real_wait_resume(&mut s, now, self.time.time_scale) { self.finish(id); } else { self.set_step(id, s); self.set_wait(id, Wait::Frame); }
            }
            Step::CloseConnection { owner, .. } => {
                self.finish(id);
                self.e_network_close_connection(owner);
            }
            Step::PlayerDisconnect { key, reason, stage, .. } => {
                if stage == 0 {
                    // after `Wait.Seconds(2f)`
                    self.disconnect_after_wait(key, &reason, id);
                } else {
                    // after the nested real-time wait: `PoolManager.Despawn(gameObject)`
                    self.finish(id);
                    self.pool_despawn(key);
                }
            }
            Step::Entity { e, stage, end_time } => self.entity_routine_step(id, e, stage, end_time),
            Step::MortarBarrage { player, poses, i, stage } => self.mortar_barrage_step(id, player, poses, i, stage),
            Step::PlacementEntity { e, stage } => self.placement_entity_step(id, e, stage),
            Step::PlacementLaunch { stage } => self.placement_launch_step(id, stage),
            Step::Web { key, load_sent_id, kind, ticket, stage, answer } => {
                if stage == 0 {
                    // `while (!request.isDone) await Wait.EndOfFrame;`
                    let Some(a) = self.answers.remove(&ticket) else { return };
                    if !a.ok() {
                        // `request.exception != null`: `failed(request.exception, url)` and the routine ends
                        self.finish(id);
                        self.web_failed(key, load_sent_id, kind, &a);
                        return;
                    }
                    self.set_step(id, Step::Web { key, load_sent_id, kind, ticket, stage: 1, answer: Some(a) });
                    self.set_wait(id, Wait::EndOfFrame);
                } else {
                    self.finish(id);
                    if let Some(a) = answer { self.web_finished(key, load_sent_id, kind, &a.body); }
                }
            }
        }
    }

    /// `ServerNetPlayer.Disconnect(string)` after its 2 s: the tail up to the nested wait
    fn disconnect_after_wait(&mut self, key: PlayerKey, reason: &str, id: u64) {
        self.despawn_player_object(key);
        self.kill_player(key);
        self.game_remove_player(key);
        self.disable_views(key);
        self.destroy_views(key);
        let np = self.players.get(key).and_then(|p| p.network_player);
        match np {
            Some(n) => self.e_network_close_connection(n.owner),
            None => { self.print(format!("[cw] exception: Disconnect({reason}): networkPlayer is null")); self.finish(id); return; }
        }
        let nested = self.start_real_wait(Owner::Player(key), crate::cvars::DISCONNECT_REAL_WAIT_SECONDS);
        self.set_step(id, Step::PlayerDisconnect { key, reason: reason.to_string(), stage: 1, nested });
        self.set_wait(id, Wait::Routine(nested));
    }

    /// `Routine.Start(this, Disconnect(reason))` (ServerNetPlayer.cs): runs to `await Wait.Seconds(2f)`
    pub(crate) fn start_disconnect_routine(&mut self, key: PlayerKey, reason: &str) {
        let until = self.time.time + crate::cvars::DISCONNECT_WAIT_SECONDS;
        self.start_routine(Owner::Player(key), Wait::Seconds(until), Step::PlayerDisconnect { key, reason: reason.to_string(), stage: 0, nested: 0 });
    }

    /// `Routine.Start(this, CloseConnection(new eNetworkPlayer(msg), delay))` (Peer.cs)
    pub(crate) fn start_close_connection_routine(&mut self, owner: Option<i32>, delay: f32) {
        let nested = self.start_real_wait(Owner::Peer, delay);
        self.start_routine(Owner::Peer, Wait::Routine(nested), Step::CloseConnection { owner, nested });
    }

    /// the start of `HtmlLayer.AsyncRequest`: the request is sent, `isDone` is false, `await EndOfFrame`
    pub(crate) fn start_web_routine(&mut self, key: PlayerKey, load_sent_id: i32, kind: WebKind, ticket: u64) {
        self.start_routine(Owner::HtmlLayer, Wait::EndOfFrame, Step::Web { key, load_sent_id, kind, ticket, stage: 0, answer: None });
    }
}
