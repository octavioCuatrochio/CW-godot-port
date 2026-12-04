//! The frame clock: `Port/Runtime/GameTime.cs` (Unity Time semantics) and the fixed-step loop of
//! `UnityRuntime.FrameBegin` (accumulator, at most 8 steps per frame), plus `GameNet.PaceFrame`'s schedule.
//! Float widths follow the C#: `time`, `deltaTime`, `fixedTime`, the accumulator are `float` (f32).

/// `CVars.g_tickrate` (Game/Assembly-CSharp/CVars.cs)
pub const G_TICKRATE: i32 = 55;
/// `CVars.s_tfr`: the dedicated server's target frame rate (Globals.Login sets App.targetFrameRate)
pub const S_TFR: i32 = 20;

#[derive(Clone, Debug)]
pub struct GameTime {
    pub time: f32,
    /// the frame's delta (`GameTime.Advance`); read it through [`GameTime::delta_time`]
    pub frame_delta_time: f32,
    pub unscaled_delta_time: f32,
    pub unscaled_time: f32,
    pub fixed_time: f32,
    pub fixed_unscaled_time: f32,
    pub fixed_delta_time: f32,
    pub maximum_delta_time: f32,
    pub time_scale: f32,
    pub frame_count: i32,
    pub in_fixed_time_step: bool,
    // UnityRuntime.s_FixedAccum
    fixed_accum: f32,
}

impl Default for GameTime {
    /// GameTime.cs defaults (deltaTime 0.02, fixedDeltaTime 0.02 "Unity default TimeManager", maximumDeltaTime 0.3333333)
    fn default() -> Self {
        Self { time: 0.0, frame_delta_time: 0.02, unscaled_delta_time: 0.0, unscaled_time: 0.0, fixed_time: 0.0, fixed_unscaled_time: 0.0,
               fixed_delta_time: 0.02, maximum_delta_time: 0.3333333, time_scale: 1.0, frame_count: 0, in_fixed_time_step: false, fixed_accum: 0.0 }
    }
}

impl GameTime {
    /// A dedicated server after `Globals.Login`: `fixedDeltaTime = 1f / (float)CVars.g_tickrate`
    pub fn dedicated() -> Self { let mut t = Self::default(); t.fixed_delta_time = 1.0 / G_TICKRATE as f32; t }

    /// `Time.deltaTime`: the fixed step inside FixedUpdate (Unity), else the frame's delta. (The port's GameTime returned
    /// the frame delta inside FixedUpdate too, 0.05 s at 20 fps, until 2026-12-04; both servers now follow Unity.)
    pub fn delta_time(&self) -> f32 { if self.in_fixed_time_step { self.fixed_delta_time } else { self.frame_delta_time } }

    /// `GameTime.Advance(realDelta)` (captureFramerate is 0 on the server): `deltaTime = Math.Min(realDelta, maximumDeltaTime) * timeScale`
    pub fn advance(&mut self, real_delta: f32) {
        self.unscaled_delta_time = real_delta;
        self.unscaled_time += real_delta;
        let d = (if real_delta < self.maximum_delta_time { real_delta } else { self.maximum_delta_time }) * self.time_scale;
        self.frame_delta_time = d;
        self.time += d;
        self.frame_count = self.frame_count.wrapping_add(1);
    }

    /// `UnityRuntime.FrameBegin`: `GameTime.Advance((float)delta)`, then the FixedUpdate steps. Returns the number of
    /// fixed steps to run this frame; `step(self)` is called once per step with `fixed_time` already advanced and
    /// `in_fixed_time_step` set (the caller runs FixedUpdate, the physics event, the PhysX controller step).
    pub fn frame_begin(&mut self, delta: f64, mut step: impl FnMut(&mut GameTime)) -> u32 {
        self.advance(delta as f32);
        self.fixed_accum += self.frame_delta_time;
        let mut steps = 0u32;
        while self.fixed_accum >= self.fixed_delta_time && steps < 8 {
            self.fixed_accum -= self.fixed_delta_time;
            steps += 1;
            self.in_fixed_time_step = true;
            self.fixed_time += self.fixed_delta_time;
            self.fixed_unscaled_time += self.fixed_delta_time;
            step(self);
            self.in_fixed_time_step = false;
        }
        steps
    }
}

/// `GameNet.PaceFrame` schedule: the next frame's start; a late (or first) frame resets the schedule, no catch-up burst.
#[derive(Default, Debug)]
pub struct FramePacer { next_frame: f64 }
impl FramePacer {
    /// returns the instant (same clock as `now`) at which the frame must end. `fps <= 0` = no pacing.
    pub fn schedule(&mut self, fps: i32, now: f64) -> Option<f64> {
        if fps <= 0 { return None; }
        let period = 1.0 / fps as f64;
        self.next_frame += period;
        if self.next_frame < now || self.next_frame > now + period { self.next_frame = now; }
        Some(self.next_frame)
    }
}

/// `GameNet.SendStates` schedule (state send every 1/SendRate s): `s_NextSend += period`, reset when more than a period late
/// (PLAN.md 7). Implemented with the network layer in phase 3; the pacing rule lives next to `FramePacer` for the tests.
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn fixed_steps_at_20fps_with_55hz() {
        let mut t = GameTime::dedicated();
        let mut total = 0;
        let mut per_frame = vec![];
        for _ in 0..200 { let n = t.frame_begin(0.05, |_| {}); per_frame.push(n); total += n; }
        // 55 Hz * 10 s = 550 steps (float accumulation may differ by one at the end)
        assert!((549..=551).contains(&total), "total {total}");
        assert!(per_frame.iter().all(|&n| n == 2 || n == 3), "{per_frame:?}");
    }
    #[test]
    fn long_frame_is_clamped_and_capped_at_8_steps() {
        let mut t = GameTime::dedicated();
        let n = t.frame_begin(5.0, |_| {});
        assert_eq!(t.delta_time(), 0.3333333);
        assert_eq!(n, 8.min((0.3333333f32 / (1.0 / 55.0f32)) as u32));
    }
    #[test]
    fn pacer_resets_when_late() {
        let mut p = FramePacer::default();
        assert_eq!(p.schedule(20, 10.0), Some(10.0));
        assert_eq!(p.schedule(20, 10.05), Some(10.05)); // 10.05 vs next 10.05: not late, not early
        assert_eq!(p.schedule(20, 11.0), Some(11.0));   // late: reset to now
        assert_eq!(p.schedule(0, 0.0), None);
    }
}
