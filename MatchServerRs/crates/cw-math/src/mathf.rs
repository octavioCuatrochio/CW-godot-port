//! `Port/Engine/Mathf.cs` (UnityEngine.Mathf over Godot.Mathf = System.MathF).
//! Float to int: .NET 9+ conversions saturate and map NaN to 0, exactly like Rust's `as`.

pub const PI: f32 = 3.14159274;
pub const INFINITY: f32 = f32::INFINITY;
pub const NEG_INFINITY: f32 = f32::NEG_INFINITY;
pub const DEG2RAD: f32 = PI * 2.0 / 360.0;
pub const RAD2DEG: f32 = 1.0 / DEG2RAD;
/// `float.Epsilon` (Mathf.Epsilon in Mathf.cs), the smallest denormal.
pub const EPSILON: f32 = f32::from_bits(1);
/// Godot.Mathf.Epsilon (MathfEx.cs EpsilonF), used by GodotSharp's IsNormalized etc.
pub const GODOT_EPSILON: f32 = 1e-06;
/// Godot.Mathf.Tau (MathfEx.cs)
pub const TAU: f32 = 6.2831855;

// MathF.* on Linux .NET goes to glibc; Rust's f32 methods call the same libm functions.
pub fn sin(f: f32) -> f32 { f.sin() }
pub fn cos(f: f32) -> f32 { f.cos() }
pub fn tan(f: f32) -> f32 { f.tan() }
pub fn asin(f: f32) -> f32 { f.asin() }
pub fn acos(f: f32) -> f32 { f.acos() }
pub fn atan(f: f32) -> f32 { f.atan() }
pub fn atan2(y: f32, x: f32) -> f32 { y.atan2(x) }
pub fn sqrt(f: f32) -> f32 { f.sqrt() }
pub fn abs(f: f32) -> f32 { f.abs() }
pub fn min(a: f32, b: f32) -> f32 { if a < b { a } else { b } }
pub fn max(a: f32, b: f32) -> f32 { if a > b { a } else { b } }
pub fn min_i(a: i32, b: i32) -> i32 { if a < b { a } else { b } }
pub fn max_i(a: i32, b: i32) -> i32 { if a > b { a } else { b } }
pub fn pow(f: f32, p: f32) -> f32 { f.powf(p) }
pub fn exp(p: f32) -> f32 { p.exp() }
pub fn log(f: f32) -> f32 { f.ln() }
/// `(float)Math.Log(f, p)`: .NET computes Log(f) / Log(p) in double (with NaN / base 1 special cases).
pub fn log_base(f: f32, p: f32) -> f32 {
    let (a, b) = (f as f64, p as f64);
    if a.is_nan() { return a as f32; }
    if b.is_nan() { return b as f32; }
    if b == 1.0 { return f64::NAN as f32; }
    if a != 1.0 && (b == 0.0 || b.is_infinite()) { return f64::NAN as f32; }
    (a.ln() / b.ln()) as f32
}
pub fn log10(f: f32) -> f32 { f.log10() }
pub fn ceil(f: f32) -> f32 { f.ceil() }
pub fn floor(f: f32) -> f32 { f.floor() }
/// MathF.Round: half to even
pub fn round(f: f32) -> f32 { f.round_ties_even() }
pub fn ceil_to_int(f: f32) -> i32 { f.ceil() as i32 }
pub fn floor_to_int(f: f32) -> i32 { f.floor() as i32 }
pub fn round_to_int(f: f32) -> i32 { f.round_ties_even() as i32 }
pub fn sign(f: f32) -> f32 { if f >= 0.0 { 1.0 } else { -1.0 } }
/// System.Math.Clamp(float,float,float) (NaN value passes through; min > max throws in .NET, not reproduced).
pub fn clamp(value: f32, min: f32, max: f32) -> f32 {
    if value < min { min } else if value > max { max } else { value }
}
pub fn clamp_i(value: i32, min: i32, max: i32) -> i32 { if value < min { min } else if value > max { max } else { value } }
pub fn clamp01(value: f32) -> f32 { if value < 0.0 { 0.0 } else if value > 1.0 { 1.0 } else { value } }
/// Godot.Mathf.Lerp
fn godot_lerp(from: f32, to: f32, weight: f32) -> f32 { from + ((to - from) * weight) }
pub fn lerp(a: f32, b: f32, t: f32) -> f32 { godot_lerp(a, b, clamp01(t)) }
pub fn lerp_unclamped(a: f32, b: f32, t: f32) -> f32 { godot_lerp(a, b, t) }
pub fn lerp_angle(a: f32, b: f32, t: f32) -> f32 {
    let mut delta = repeat(b - a, 360.0);
    if delta > 180.0 { delta -= 360.0; }
    a + delta * clamp01(t)
}
/// Godot.Mathf.MoveToward (Math.Sign is -1/0/1 as int; throws on NaN in .NET, here NaN gives 0)
pub fn move_towards(current: f32, target: f32, max_delta: f32) -> f32 {
    if (target - current).abs() <= max_delta { return target; }
    let d = target - current;
    let s: i32 = if d > 0.0 { 1 } else if d < 0.0 { -1 } else { 0 };
    current + (s as f32 * max_delta)
}
pub fn move_towards_angle(current: f32, mut target: f32, max_delta: f32) -> f32 {
    let delta_angle = delta_angle(current, target);
    if -max_delta < delta_angle && delta_angle < max_delta { return target; }
    target = current + delta_angle;
    move_towards(current, target, max_delta)
}
pub fn smooth_step(from: f32, to: f32, t: f32) -> f32 {
    let t = clamp01(t);
    let t = -2.0 * t * t * t + 3.0 * t * t;
    to * t + from * (1.0 - t)
}
pub fn gamma(value: f32, absmax: f32, gamma: f32) -> f32 {
    let negative = value < 0.0;
    let absval = abs(value);
    if absval > absmax { return if negative { -absval } else { absval }; }
    let result = pow(absval / absmax, gamma) * absmax;
    if negative { -result } else { result }
}
pub fn approximately(a: f32, b: f32) -> bool {
    abs(b - a) < max(0.000001 * max(abs(a), abs(b)), EPSILON * 8.0)
}
/// `Mathf.SmoothDamp(..., deltaTime)`; the overloads without a delta pass `GameTime.deltaTime`.
pub fn smooth_damp(current: f32, mut target: f32, current_velocity: &mut f32, smooth_time: f32, max_speed: f32, delta_time: f32) -> f32 {
    let smooth_time = max(0.0001, smooth_time);
    let omega = 2.0 / smooth_time;
    let x = omega * delta_time;
    let exp = 1.0 / (1.0 + x + 0.48 * x * x + 0.235 * x * x * x);
    let mut change = current - target;
    let original_to = target;
    let max_change = max_speed * smooth_time;
    change = clamp(change, -max_change, max_change);
    target = current - change;
    let temp = (*current_velocity + omega * change) * delta_time;
    *current_velocity = (*current_velocity - omega * temp) * exp;
    let mut output = target + (change + temp) * exp;
    if (original_to - current > 0.0) == (output > original_to) {
        output = original_to;
        *current_velocity = (output - original_to) / delta_time;
    }
    output
}
pub fn smooth_damp_angle(current: f32, target: f32, current_velocity: &mut f32, smooth_time: f32, max_speed: f32, delta_time: f32) -> f32 {
    let target = current + delta_angle(current, target);
    smooth_damp(current, target, current_velocity, smooth_time, max_speed, delta_time)
}
pub fn repeat(t: f32, length: f32) -> f32 { clamp(t - floor(t / length) * length, 0.0, length) }
pub fn ping_pong(t: f32, length: f32) -> f32 { let t = repeat(t, length * 2.0); length - abs(t - length) }
/// Unity clamps; a == b gives 0 (Mathf.cs InverseLerp over Godot's (weight - from) / (to - from))
pub fn inverse_lerp(a: f32, b: f32, value: f32) -> f32 {
    if a != b { clamp01((value - a) / (b - a)) } else { 0.0 }
}
pub fn delta_angle(current: f32, target: f32) -> f32 {
    let mut delta = repeat(target - current, 360.0);
    if delta > 180.0 { delta -= 360.0; }
    delta
}
pub fn is_power_of_two(value: i32) -> bool { (value & value.wrapping_sub(1)) == 0 }
pub fn next_power_of_two(mut value: i32) -> i32 {
    value = value.wrapping_sub(1);
    value |= value >> 16; value |= value >> 8; value |= value >> 4; value |= value >> 2; value |= value >> 1;
    value.wrapping_add(1)
}
pub fn closest_power_of_two(value: i32) -> i32 {
    let n = next_power_of_two(value);
    let p = n >> 1;
    if value.wrapping_sub(p) < n.wrapping_sub(value) { p } else { n }
}
pub fn linear_to_gamma_space(value: f32) -> f32 {
    if value <= 0.0031308 { value * 12.92 } else { 1.055 * pow(value, 1.0 / 2.4) - 0.055 }
}
pub fn gamma_to_linear_space(value: f32) -> f32 {
    if value <= 0.04045 { value / 12.92 } else { pow((value + 0.055) / 1.055, 2.4) }
}
/// Godot.Mathf.IsEqualApprox(float, float)
pub fn is_equal_approx(a: f32, b: f32) -> bool {
    if a == b { return true; }
    let mut tolerance = GODOT_EPSILON * a.abs();
    if tolerance < GODOT_EPSILON { tolerance = GODOT_EPSILON; }
    (a - b).abs() < tolerance
}
/// Godot.Mathf.IsEqualApprox(float, float, float tolerance) (MathfEx.cs): the form IsNormalized uses
pub fn is_equal_approx_tol(a: f32, b: f32, tolerance: f32) -> bool {
    if a == b { return true; }
    (a - b).abs() < tolerance
}
