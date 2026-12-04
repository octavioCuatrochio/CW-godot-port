//! The legacy `Animation` component: states, play / cross-fade, the per-frame state update and the pose blend.
//! Ported from `Port/Engine/Animation.cs` (`Animation`, `AnimationState`: `Play`, `CrossFade`, `Stop`, `TickStates`, `StateTime`,
//! `Mixes`) and `Port/Animation/AnimationRig.cs` (`Evaluate`, `Write`) with `AnimationBlend.cs` (`Normalized4`, `UnityInverse`,
//! `Slerp`). The pose is blended from the clips' baked rows ([`crate::clip::ClipBake`]), written back to the Transforms' local
//! poses (`SetGodotLocal`); world transforms follow from [`crate::rig::Rig::sync`].
use crate::clip::AnimationClip;
use crate::curve::WrapMode;
use crate::rig::{unit, Rig};
use cw_math::godot::{GQuat, GVec3};
use cw_math::{mathf, Quaternion, Vector3, Vector4};
use std::sync::Arc;

/// `AnimationBlendMode`.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum BlendMode { Blend = 0, Additive = 1 }
/// `PlayMode` (`StopSameLayer = 0`, `StopAll = 4`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PlayMode { StopSameLayer, StopAll }

/// `AnimationState`.
#[derive(Debug)]
pub struct AnimationState {
    pub name: String,
    pub clip: Arc<AnimationClip>,
    /// `m_Time`, `m_Enabled`, `m_Weight`.
    pub time: f32,
    pub enabled: bool,
    pub weight: f32,
    fade_target: f32,
    fade_speed: f32,
    stop_after_fade: bool,
    pub wrap_mode: WrapMode,
    pub speed: f32,
    pub layer: i32,
    pub blend_mode: BlendMode,
    /// `m_Mixing` (None = a null Transform, which mixes nothing); empty = every curve mixes.
    mixing: Vec<Option<usize>>,
    /// Per node: the node is `AddMixingTransform`'s or below it (recursive).
    mix_mask: Vec<bool>,
    /// Curve -> the Transform it drives (`Animation.Resolve` of its path).
    curve_nodes: Vec<Option<usize>>,
    buf: Vec<f32>,
    buf_t: f32,
    buf0: Option<Vec<f32>>,
}

impl AnimationState {
    /// `AnimationState.length`.
    pub fn length(&self) -> f32 { self.clip.length() }
    /// `AnimationState.EffectiveWrap` (the Animation's own wrap mode last).
    fn effective_wrap(&self, owner: WrapMode) -> WrapMode {
        if self.wrap_mode != WrapMode::Default { self.wrap_mode } else if self.clip.wrap_mode != WrapMode::Default { self.clip.wrap_mode } else { owner }
    }
    pub fn fade_target(&self) -> f32 { self.fade_target }
}

/// `AnimationBlend.Pose`.
#[derive(Clone, Copy, Debug)]
struct Pose { pos: GVec3, scl: GVec3, rot: GQuat, has_pos: bool, has_rot: bool, has_scl: bool }

#[derive(Clone, Copy)]
struct Entry { ch: usize, head: i64, tail: i64, wsum: f32 }
#[derive(Clone, Copy)]
struct Val { w: f32, v: Vector4, next: i64 }
#[derive(Clone, Copy)]
struct Acc { pos: GVec3, scl: GVec3, rot: Vector4, wp: f32, wr: f32, ws: f32, first: GQuat, has_rot: bool }

/// The reused scratch of `AnimationRig` (stamps instead of clearing).
#[derive(Debug, Default)]
struct Scratch {
    n_targets: usize,
    res_stamp: Vec<u64>,
    res_slot: Vec<usize>,
    lay_stamp: Vec<u64>,
    lay_entry: Vec<usize>,
    acc_stamp: Vec<u64>,
    acc_slot: Vec<usize>,
    con_stamp: Vec<u64>,
    consumed: Vec<f32>,
    eval_stamp: u64,
    layer_stamp: u64,
}

/// `Animation` (the component on the `model` Transform).
#[derive(Debug)]
pub struct Animation {
    pub states: Vec<AnimationState>,
    /// `Animation.wrapMode` (Default).
    pub wrap_mode: WrapMode,
    /// The Transform the component sits on (`Animation.transform`): the root of the curve paths.
    pub model: usize,
    scratch: Scratch,
}

fn v4_dot_normalized(v: Vector4) -> Vector4 {
    // AnimationBlend.Normalized4: `m = (float)Math.Sqrt(v.Dot(v)); return m > Vector4.kEpsilon ? v / m : Vector4.Zero`
    let m = (Vector4::dot(v, v) as f64).sqrt() as f32;
    if m > cw_math::vectors::K_EPSILON { v / m } else { Vector4::ZERO }
}
/// `AnimationBlend.UnityInverse`: conjugate / |q|^2, any length.
fn unity_inverse(q: GQuat) -> GQuat {
    let n = q.dot(q);
    if n <= 0.0 { return GQuat::new(0.0, 0.0, 0.0, 1.0); }
    let inv = 1.0 / n;
    GQuat::new(-q.x * inv, -q.y * inv, -q.z * inv, q.w * inv)
}
/// `AnimationBlend.Slerp`: clamped t; Godot's slerp when both are normalised, else Unity's `SlerpUnclamped`.
fn blend_slerp(a: GQuat, b: GQuat, t: f32) -> GQuat {
    let t = mathf::clamp01(t);
    let q = Quaternion::slerp_unclamped(Quaternion::new(a.x, a.y, a.z, a.w), Quaternion::new(b.x, b.y, b.z, b.w), t);
    GQuat::new(q.x, q.y, q.z, q.w)
}
fn v3_of(v: Vector4) -> GVec3 { GVec3::new(v.x, v.y, v.z) }
fn q_of(v: Vector4) -> GQuat { GQuat::new(v.x, v.y, v.z, v.w) }
fn v4_of_q(q: GQuat) -> Vector4 { Vector4::new(q.x, q.y, q.z, q.w) }

impl Animation {
    /// An Animation on node `model` of `rig` with no states.
    pub fn new(model: usize) -> Self { Self { states: Vec::new(), wrap_mode: WrapMode::Default, model, scratch: Scratch::default() } }

    /// `Animation.AddClip(clip, name)`: the state is created (or its clip replaced); the curve paths are resolved against the
    /// model Transform (`Animation.Resolve`: "" is the model itself, else `Transform.Find`).
    pub fn add_clip(&mut self, rig: &Rig, clip: Arc<AnimationClip>, name: &str) {
        let curve_nodes: Vec<Option<usize>> = clip.curves.iter().map(|c| if c.path.is_empty() { Some(self.model) } else { rig.find(self.model, &c.path) }).collect();
        if let Some(s) = self.states.iter_mut().find(|s| s.name == name) {
            s.clip = clip;
            s.curve_nodes = curve_nodes;
            s.buf = Vec::new();
            s.buf0 = None;
            return;
        }
        self.states.push(AnimationState {
            name: name.to_string(), clip, time: 0.0, enabled: false, weight: 0.0, fade_target: -1.0, fade_speed: 0.0, stop_after_fade: false,
            wrap_mode: WrapMode::Default, speed: 1.0, layer: 0, blend_mode: BlendMode::Blend, mixing: Vec::new(), mix_mask: Vec::new(),
            curve_nodes, buf: Vec::new(), buf_t: f32::NAN, buf0: None,
        });
    }
    /// `Animation[name]` (first state of that name).
    pub fn state_index(&self, name: &str) -> Option<usize> { self.states.iter().position(|s| s.name == name) }
    pub fn state(&self, name: &str) -> Option<&AnimationState> { self.state_index(name).map(|i| &self.states[i]) }
    pub fn state_mut(&mut self, name: &str) -> Option<&mut AnimationState> { let i = self.state_index(name)?; Some(&mut self.states[i]) }

    /// `AnimationState.AddMixingTransform(mix)` (recursive): the curves below `mix` take part; a null `mix` mixes nothing.
    pub fn add_mixing_transform(&mut self, rig: &Rig, state: usize, mix: Option<usize>) {
        let s = &mut self.states[state];
        if !s.mixing.contains(&mix) { s.mixing.push(mix); }
        s.mix_mask = (0..rig.len()).map(|n| s.mixing.iter().any(|m| m.map(|m| rig.is_under(n, m)).unwrap_or(false))).collect();
    }

    // ---------------------------------------------------------------- play / fade
    /// `Animation.StopState`.
    fn stop_state(s: &mut AnimationState) { s.enabled = false; s.weight = 0.0; s.time = 0.0; s.fade_target = -1.0; }
    /// `Animation.Fade`.
    fn fade(s: &mut AnimationState, target: f32, length: f32, stop_after: bool) {
        s.fade_target = target;
        s.fade_speed = (target - s.weight).abs() / if length > 1e-5 { length } else { 1e-5 };
        s.stop_after_fade = stop_after;
    }
    /// `Animation.Stop(name)`.
    pub fn stop(&mut self, name: &str) { if let Some(i) = self.state_index(name) { Self::stop_state(&mut self.states[i]); } }
    /// `Animation.Play(name, mode)`: false when the clip does not exist (the C# logs "no clip").
    pub fn play(&mut self, name: &str, mode: PlayMode) -> bool {
        let Some(si) = self.state_index(name) else { return false };
        let layer = self.states[si].layer;
        for (i, o) in self.states.iter_mut().enumerate() { if i != si && (mode == PlayMode::StopAll || o.layer == layer) { Self::stop_state(o); } }
        let s = &mut self.states[si];
        if !s.enabled { s.time = if s.speed < 0.0 { s.length() } else { 0.0 }; }
        s.enabled = true;
        s.weight = 1.0;
        s.fade_target = -1.0;
        true
    }
    /// `Animation.CrossFade(name, fadeLength, mode)`.
    pub fn cross_fade(&mut self, name: &str, fade_length: f32, mode: PlayMode) {
        let Some(si) = self.state_index(name) else { return };
        if fade_length <= 0.0 { self.play(name, mode); return; }
        let layer = self.states[si].layer;
        for (i, o) in self.states.iter_mut().enumerate() {
            if i != si && o.enabled && (mode == PlayMode::StopAll || o.layer == layer) { Self::fade(o, 0.0, fade_length, true); }
        }
        let s = &mut self.states[si];
        if !s.enabled { s.time = if s.speed < 0.0 { s.length() } else { 0.0 }; s.weight = 0.0; }
        s.enabled = true;
        Self::fade(s, 1.0, fade_length, false);
    }

    // ---------------------------------------------------------------- per-frame update
    /// `Animation.StateTime`: the state's time wrapped by its effective wrap mode (`WrapTime`).
    pub fn state_time(&self, s: &AnimationState) -> f32 {
        let (t, len) = (s.time, s.length());
        if len <= 0.0 { return 0.0; }
        match s.effective_wrap(self.wrap_mode) {
            WrapMode::Loop => mathf::repeat(t, len),
            WrapMode::PingPong => mathf::ping_pong(t, len),
            _ => mathf::clamp(t, 0.0, len),
        }
    }

    /// One Unity Animation update (`Animation.HostTick` -> `Tick` -> `TickStates`, then the pose `Defer`/`Flush` -> `Apply`)
    /// with `dt` = `GameTime.deltaTime`: fades, state times, the `Once` end (final sample, then stop), then the blended pose is
    /// written to the rig. Clip events are not fired (the shipped player clips have none).
    pub fn tick(&mut self, rig: &mut Rig, dt: f32) {
        for i in 0..self.states.len() {
            if !self.states[i].enabled { continue; }
            {
                let s = &mut self.states[i];
                if s.fade_target >= 0.0 {
                    s.weight = mathf::move_towards(s.weight, s.fade_target, s.fade_speed * dt);
                    if s.weight == s.fade_target {
                        if s.stop_after_fade && s.fade_target <= 0.0 { Self::stop_state(s); continue; }
                        s.fade_target = -1.0;
                    }
                }
                s.time += dt * s.speed;
            }
            let w = self.states[i].effective_wrap(self.wrap_mode);
            let len = self.states[i].length();
            let (speed, time) = (self.states[i].speed, self.states[i].time);
            if (w == WrapMode::Once || w == WrapMode::Default) && len > 0.0 && (if speed >= 0.0 { time >= len } else { time <= 0.0 }) {
                // Once: sample the last frame, then stop
                self.states[i].time = if speed >= 0.0 { len } else { 0.0 };
                self.apply(rig);
                Self::stop_state(&mut self.states[i]);
            }
        }
        self.apply(rig);
    }

    /// `AnimationBlend.Apply`: `Evaluate` then `Write`.
    pub fn apply(&mut self, rig: &mut Rig) {
        let res = self.evaluate(rig);
        for (node, p) in res {
            let n = &mut rig.nodes[node];
            if p.has_pos { n.pos = p.pos; }
            if p.has_rot { n.rot = unit(p.rot); }
            if p.has_scl { n.scl = p.scl; }
            rig.mark_changed();
        }
    }

    fn mixes(&self, s: &AnimationState, node: usize) -> bool { s.mixing.is_empty() || s.mix_mask[node] }

    /// `AnimationRig.Evaluate`: Unity 4's legacy blend. Layers from highest to lowest, each taking the weight the higher layers
    /// left per channel; inside a layer the states' samples in state order, normalised when the layer's weights sum above 1;
    /// rotations sign-aligned to the channel's first sample, summed and normalised; the leftover weight keeps the current pose;
    /// additive states on top. Returns the written poses in first-written order.
    fn evaluate(&mut self, rig: &Rig) -> Vec<(usize, Pose)> {
        let n = rig.len();
        let sc = &mut self.scratch;
        if sc.n_targets != n {
            *sc = Scratch { n_targets: n, res_stamp: vec![0; n], res_slot: vec![0; n], lay_stamp: vec![0; n * 3], lay_entry: vec![0; n * 3], acc_stamp: vec![0; n * 3], acc_slot: vec![0; n * 3], con_stamp: vec![0; n * 3], consumed: vec![0.0; n * 3], eval_stamp: 0, layer_stamp: 0 };
        }
        sc.eval_stamp += 1;
        let eval_stamp = sc.eval_stamp;
        let mut res: Vec<(usize, Pose)> = Vec::new();
        let active: Vec<usize> = (0..self.states.len()).filter(|&i| { let s = &self.states[i]; s.enabled && s.weight > 0.0 }).collect();
        if active.is_empty() { return res; }
        let mut layers: Vec<i32> = Vec::new();
        for &i in &active { let s = &self.states[i]; if s.blend_mode != BlendMode::Additive && !layers.contains(&s.layer) { layers.push(s.layer); } }
        layers.sort_by(|a, b| b.cmp(a));
        // sample buffers (`SampleBuffer`): the state's clip at its wrapped time, reused while unchanged
        let times: Vec<f32> = (0..self.states.len()).map(|i| self.state_time(&self.states[i])).collect();
        for &i in &active {
            let s = &mut self.states[i];
            let bake = s.clip.bake();
            if s.buf.is_empty() { s.buf = bake.new_buffer(); s.buf_t = f32::NAN; }
            if !(times[i] == s.buf_t) { bake.sample(times[i], &mut s.buf); s.buf_t = times[i]; }
            if s.blend_mode == BlendMode::Additive && s.buf0.is_none() { let mut b0 = bake.new_buffer(); bake.sample(0.0, &mut b0); s.buf0 = Some(b0); }
        }
        let sc = &mut self.scratch;
        let mut accs: Vec<(usize, Acc)> = Vec::new(); // (channel, acc), first-touched order

        // `Now(target)`: the pose written so far this evaluation, else the Transform's current local pose
        fn now(sc: &Scratch, res: &[(usize, Pose)], rig: &Rig, target: usize) -> Pose {
            if sc.res_stamp[target] == sc.eval_stamp { return res[sc.res_slot[target]].1; }
            let nd = &rig.nodes[target];
            Pose { pos: nd.pos, rot: nd.rot, scl: nd.scl, has_pos: false, has_rot: false, has_scl: false }
        }
        fn set_res(sc: &mut Scratch, res: &mut Vec<(usize, Pose)>, target: usize, p: Pose) {
            if sc.res_stamp[target] == sc.eval_stamp { let k = sc.res_slot[target]; res[k].1 = p; return; }
            let k = res.len();
            res.push((target, p));
            sc.res_stamp[target] = sc.eval_stamp;
            sc.res_slot[target] = k;
        }

        for &layer in &layers {
            sc.layer_stamp += 1;
            let layer_stamp = sc.layer_stamp;
            let mut entries: Vec<Entry> = Vec::new();
            let mut vals: Vec<Val> = Vec::new();
            for &i in &active {
                let s = &self.states[i];
                if s.blend_mode == BlendMode::Additive || s.layer != layer { continue; }
                let clip = &s.clip;
                let bake = clip.bake();
                let sw = s.weight;
                for (ci, tc) in clip.curves.iter().enumerate() {
                    let Some(tr) = s.curve_nodes[ci] else { continue };
                    let ch = tr * 3 + tc.kind as usize;
                    let mixes = s.mixing.is_empty() || s.mix_mask[tr];
                    if !mixes { continue; }
                    let k = bake.curve_base[ci];
                    let slot = &bake.slot;
                    let b = &s.buf;
                    let v = if tc.kind == 1 { v4_dot_normalized(Vector4::new(b[slot[k]], b[slot[k + 1]], b[slot[k + 2]], b[slot[k + 3]])) }
                            else { Vector4::new(b[slot[k]], b[slot[k + 1]], b[slot[k + 2]], 0.0) };
                    let e = if sc.lay_stamp[ch] == layer_stamp { sc.lay_entry[ch] } else {
                        let e = entries.len();
                        entries.push(Entry { ch, head: -1, tail: -1, wsum: 0.0 });
                        sc.lay_stamp[ch] = layer_stamp;
                        sc.lay_entry[ch] = e;
                        e
                    };
                    let kv = vals.len() as i64;
                    vals.push(Val { w: sw, v, next: -1 });
                    if entries[e].head < 0 { entries[e].head = kv; } else { let t = entries[e].tail as usize; vals[t].next = kv; }
                    entries[e].tail = kv;
                    entries[e].wsum += sw;
                }
            }
            for e in &entries {
                let ch = e.ch;
                let left = 1.0 - if sc.con_stamp[ch] == eval_stamp { sc.consumed[ch] } else { 0.0 };
                if left <= 0.0 { continue; }
                let wsum = e.wsum;
                let norm = if wsum > 1.0 { 1.0 / wsum } else { 1.0 };
                let a = if sc.acc_stamp[ch] == eval_stamp { sc.acc_slot[ch] } else {
                    let a = accs.len();
                    accs.push((ch, Acc { pos: GVec3::new(0.0, 0.0, 0.0), scl: GVec3::new(0.0, 0.0, 0.0), rot: Vector4::ZERO, wp: 0.0, wr: 0.0, ws: 0.0, first: GQuat::new(0.0, 0.0, 0.0, 0.0), has_rot: false }));
                    sc.acc_stamp[ch] = eval_stamp;
                    sc.acc_slot[ch] = a;
                    a
                };
                let kind = ch % 3;
                let mut used = 0.0f32;
                let mut k = e.head;
                while k >= 0 {
                    let val = vals[k as usize];
                    let w = val.w * norm * left;
                    used += w;
                    let acc = &mut accs[a].1;
                    if kind == 0 { acc.pos = acc.pos.add(v3_of(val.v).mul(w)); acc.wp += w; }
                    else if kind == 2 { acc.scl = acc.scl.add(v3_of(val.v).mul(w)); acc.ws += w; }
                    else {
                        let q = q_of(val.v);
                        let mut vv = val.v;
                        if !acc.has_rot { acc.first = q; acc.has_rot = true; } else if acc.first.dot(q) < 0.0 { vv = -val.v; }
                        acc.rot = acc.rot + vv * w;
                        acc.wr += w;
                    }
                    k = val.next;
                }
                sc.consumed[ch] = (if sc.con_stamp[ch] == eval_stamp { sc.consumed[ch] } else { 0.0 }) + used;
                sc.con_stamp[ch] = eval_stamp;
            }
        }
        for (ch, a) in &accs {
            let target = ch / 3;
            let mut p = now(sc, &res, rig, target);
            match ch % 3 {
                0 => { p.pos = if a.wp >= 1.0 - 1e-5 { a.pos } else { a.pos.add(p.pos.mul(1.0 - a.wp)) }; p.has_pos = true; }
                2 => { p.scl = if a.ws >= 1.0 - 1e-5 { a.scl } else { a.scl.add(p.scl.mul(1.0 - a.ws)) }; p.has_scl = true; }
                _ => {
                    let mut r = a.rot;
                    if a.wr < 1.0 - 1e-5 {
                        let mut cv = v4_of_q(p.rot);
                        if Vector4::dot(cv, r) < 0.0 { cv = -cv; }
                        r = r + cv * (1.0 - a.wr);
                    }
                    p.rot = unit(q_of(v4_dot_normalized(r)));
                    p.has_rot = true;
                }
            }
            set_res(sc, &mut res, target, p);
        }
        // additive: value(t) - value(0) of the state, on top of the blended result
        for &i in &active {
            let s = &self.states[i];
            if s.blend_mode != BlendMode::Additive { continue; }
            let clip = &s.clip;
            let bake = clip.bake();
            let buf = &s.buf;
            let buf0 = s.buf0.as_ref().unwrap();
            for (ci, tc) in clip.curves.iter().enumerate() {
                let Some(tr) = s.curve_nodes[ci] else { continue };
                if !(s.mixing.is_empty() || s.mix_mask[tr]) { continue; }
                let k = bake.curve_base[ci];
                let slot = &bake.slot;
                let rotk = tc.kind == 1;
                let v0 = Vector4::new(buf0[slot[k]], buf0[slot[k + 1]], buf0[slot[k + 2]], if rotk { buf0[slot[k + 3]] } else { 0.0 });
                let v = Vector4::new(buf[slot[k]], buf[slot[k + 1]], buf[slot[k + 2]], if rotk { buf[slot[k + 3]] } else { 0.0 });
                let mut p = now(sc, &res, rig, tr);
                if tc.kind == 0 { p.pos = p.pos.add(v3_of(v).sub(v3_of(v0)).mul(s.weight)); p.has_pos = true; }
                else if tc.kind == 2 { p.scl = p.scl.add(v3_of(v).sub(v3_of(v0)).mul(s.weight)); p.has_scl = true; }
                else {
                    let mut d = q_of(v).mul_q(unity_inverse(q_of(v0)));
                    if d.w < 0.0 { d = d.neg(); }
                    p.rot = unit(p.rot.mul_q(blend_slerp(GQuat::new(0.0, 0.0, 0.0, 1.0), d, s.weight)));
                    p.has_rot = true;
                }
                set_res(sc, &mut res, tr, p);
            }
        }
        res
    }
}

#[allow(dead_code)]
fn _unused(_: Vector3) {}
