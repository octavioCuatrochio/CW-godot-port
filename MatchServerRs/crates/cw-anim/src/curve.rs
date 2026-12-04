//! `AnimationCurve` (Unity Hermite keys). Ported from `CW_Godot/src/Port/Engine/AnimationCurve.cs`.
use cw_math::mathf;

/// `WrapMode` (`Port/Engine/Core.cs`): `Once = 1, Loop = 2, PingPong = 4, Default = 0, ClampForever = 8` (`Clamp = 1`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum WrapMode { Default = 0, Once = 1, Loop = 2, PingPong = 4, ClampForever = 8 }

/// `UnityLoader.InfinityToWrap`: Unity's internal curve wrap enum, 0 PingPong, 1 Repeat, 2 Clamp.
pub fn infinity_to_wrap(i: i32) -> WrapMode {
    match i { 0 => WrapMode::PingPong, 1 => WrapMode::Loop, _ => WrapMode::ClampForever }
}

/// `Keyframe` (tangent mode is not used by the evaluation).
#[derive(Clone, Copy, Debug)]
pub struct Keyframe { pub time: f32, pub value: f32, pub in_tangent: f32, pub out_tangent: f32 }

/// `AnimationCurve`: keys sorted by time (the loader hands them over sorted), wrap modes.
#[derive(Clone, Debug)]
pub struct AnimationCurve {
    pub keys: Vec<Keyframe>,
    pub pre_wrap: WrapMode,
    pub post_wrap: WrapMode,
}

impl AnimationCurve {
    pub fn new(keys: Vec<Keyframe>, pre: WrapMode, post: WrapMode) -> Self { Self { keys, pre_wrap: pre, post_wrap: post } }
    pub fn length(&self) -> usize { self.keys.len() }

    /// `AnimationCurve.Evaluate`: wrap modes first, then Unity's Hermite on the segment (binary search for the last key at or
    /// before the time, at most n-2); a stepped segment (infinite tangent) holds the left key's value.
    pub fn evaluate(&self, mut time: f32) -> f32 {
        let keys = &self.keys;
        let n = keys.len();
        if n == 0 { return 0.0; }
        if n == 1 { return keys[0].value; }
        let t0 = keys[0].time;
        let t1 = keys[n - 1].time;
        let len = t1 - t0;
        if time < t0 { time = wrap(time, t0, len, self.pre_wrap, true); }
        else if time > t1 { time = wrap(time, t0, len, self.post_wrap, false); }
        if time <= t0 { return keys[0].value; }
        if time >= t1 { return keys[n - 1].value; }
        let (mut lo, mut hi) = (0usize, n - 2);
        while lo < hi {
            let mid = (lo + hi + 1) >> 1;
            if keys[mid].time <= time { lo = mid; } else { hi = mid - 1; }
        }
        let ka = keys[lo];
        let kb = keys[lo + 1];
        let dt = kb.time - ka.time;
        if ka.out_tangent.is_infinite() || kb.in_tangent.is_infinite() { return ka.value; }
        let s = (time - ka.time) / dt;
        let s2 = s * s;
        let s3 = s2 * s;
        let h00 = 2.0 * s3 - 3.0 * s2 + 1.0;
        let h10 = s3 - 2.0 * s2 + s;
        let h01 = -2.0 * s3 + 3.0 * s2;
        let h11 = s3 - s2;
        h00 * ka.value + h10 * dt * ka.out_tangent + h01 * kb.value + h11 * dt * kb.in_tangent
    }

    /// `AnimationCurve.Slopes` (ClipBake): the curve's slope (value per second) just before (`in_s`) and just after
    /// (`out_s`) `time`, within the keys' span (0 outside, 0 in a stepped segment). A key within `snap` seconds counts as at `time`.
    pub fn slopes(&self, mut time: f32, snap: f32) -> (f32, f32) {
        let (mut in_s, mut out_s) = (0.0f32, 0.0f32);
        let keys = &self.keys;
        let n = keys.len();
        if n < 2 { return (in_s, out_s); }
        if snap > 0.0 {
            let (mut lo, mut hi) = (0usize, n - 1);
            while lo < hi {
                let mid = (lo + hi + 1) >> 1;
                if keys[mid].time <= time { lo = mid; } else { hi = mid - 1; }
            }
            if (keys[lo].time - time).abs() <= snap { time = keys[lo].time; }
            else if lo + 1 < n && (keys[lo + 1].time - time).abs() <= snap { time = keys[lo + 1].time; }
        }
        if time < keys[0].time || time > keys[n - 1].time { return (in_s, out_s); }
        if time < keys[n - 1].time {
            let (mut lo, mut hi) = (0usize, n - 2);
            while lo < hi {
                let mid = (lo + hi + 1) >> 1;
                if keys[mid].time <= time { lo = mid; } else { hi = mid - 1; }
            }
            out_s = seg_slope(&keys[lo], &keys[lo + 1], time);
        }
        if time > keys[0].time {
            let (mut lo, mut hi) = (0usize, n - 2);
            while lo < hi {
                let mid = (lo + hi + 1) >> 1;
                if keys[mid].time < time { lo = mid; } else { hi = mid - 1; }
            }
            in_s = seg_slope(&keys[lo], &keys[lo + 1], time);
        }
        (in_s, out_s)
    }
}

/// `AnimationCurve.SegSlope`.
fn seg_slope(ka: &Keyframe, kb: &Keyframe, time: f32) -> f32 {
    let dt = kb.time - ka.time;
    if !(dt > 0.0) || ka.out_tangent.is_infinite() || kb.in_tangent.is_infinite() { return 0.0; }
    let s = mathf::clamp((time - ka.time) / dt, 0.0, 1.0);
    let s2 = s * s;
    let d00 = 6.0 * s2 - 6.0 * s;
    let d10 = 3.0 * s2 - 4.0 * s + 1.0;
    let d01 = -6.0 * s2 + 6.0 * s;
    let d11 = 3.0 * s2 - 2.0 * s;
    (d00 * ka.value + d01 * kb.value) / dt + d10 * ka.out_tangent + d11 * kb.in_tangent
}

/// `AnimationCurve.Wrap`.
fn wrap(time: f32, t0: f32, len: f32, mode: WrapMode, pre: bool) -> f32 {
    if len <= 0.0 { return t0; }
    match mode {
        WrapMode::Loop => t0 + mathf::repeat(time - t0, len),
        WrapMode::PingPong => t0 + mathf::ping_pong(time - t0, len),
        _ => if pre { t0 } else { t0 + len },
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn hermite_matches_the_closed_form_and_clamps() {
        // 0 -> 1 over one second with zero tangents: smoothstep
        let c = AnimationCurve::new(vec![Keyframe { time: 0.0, value: 0.0, in_tangent: 0.0, out_tangent: 0.0 }, Keyframe { time: 1.0, value: 1.0, in_tangent: 0.0, out_tangent: 0.0 }], WrapMode::ClampForever, WrapMode::ClampForever);
        assert_eq!(c.evaluate(-1.0), 0.0);
        assert_eq!(c.evaluate(2.0), 1.0);
        assert_eq!(c.evaluate(0.5), 0.5);
        let s = 0.25f32;
        assert!((c.evaluate(s) - (3.0 * s * s - 2.0 * s * s * s)).abs() < 1e-6);
        // stepped segment holds the left value
        let st = AnimationCurve::new(vec![Keyframe { time: 0.0, value: 3.0, in_tangent: 0.0, out_tangent: f32::INFINITY }, Keyframe { time: 1.0, value: 7.0, in_tangent: f32::INFINITY, out_tangent: 0.0 }], WrapMode::ClampForever, WrapMode::ClampForever);
        assert_eq!(st.evaluate(0.9), 3.0);
        // loop wrap
        let lp = AnimationCurve::new(c.keys.clone(), WrapMode::Loop, WrapMode::Loop);
        assert_eq!(lp.evaluate(1.5), lp.evaluate(0.5));
    }
}
