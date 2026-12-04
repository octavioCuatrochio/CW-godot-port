//! `AnimationClip` and `ClipBake`. Ported from `CW_Godot/src/Port/Engine/Animation.cs` (`AnimationClip`),
//! `Port/Loading/UnityLoader.References.cs` (`LoadClip`: JSON -> curves, with the Unity -> Godot space signs) and
//! `Port/Animation/ClipBake.cs` (the clip's curves sampled once into rows; a pose at time t is one cubic Hermite between two rows).
use crate::curve::{infinity_to_wrap, AnimationCurve, Keyframe, WrapMode};
use cw_data::jv;
use serde_json::Value;

/// `AnimationClip.TransformCurve`: `kind` 0 position (3 components), 1 rotation (4), 2 scale (3).
#[derive(Clone, Debug)]
pub struct TransformCurve { pub path: String, pub kind: i32, pub c: Vec<AnimationCurve> }

/// `AnimationClip` (transform curves only: the floats and events of the shipped player clips are empty).
#[derive(Debug)]
pub struct AnimationClip {
    pub name: String,
    pub wrap_mode: WrapMode,
    pub frame_rate: f32,
    pub curves: Vec<TransformCurve>,
    length: f32,
    bake: ClipBake,
}

fn wrap_from_i32(i: i32) -> WrapMode {
    match i { 1 => WrapMode::Once, 2 => WrapMode::Loop, 4 => WrapMode::PingPong, 8 => WrapMode::ClampForever, _ => WrapMode::Default }
}

impl AnimationClip {
    /// `UnityLoader.LoadClip`: the clip JSON (`name`, `wrapMode`, `sampleRate`, `rotation` / `position` / `scale` curve lists with
    /// `path`, `pre`, `post` and `keys` rows `[time, values(n), inSlopes(n), outSlopes(n)]`). Unity -> Godot space: position x
    /// and rotation y, z change sign (values and slopes). The order of the curves is rotation, position, scale.
    pub fn from_json(d: &Value) -> Self {
        let name = jv::s(d, "name").unwrap_or("").to_string();
        let wrap_mode = wrap_from_i32(jv::i(d, "wrapMode", 0));
        let frame_rate = jv::f(d, "sampleRate");
        let mut curves = Vec::new();
        let mut add = |key: &str, kind: i32, n: usize| {
            let Some(list) = d.get(key).and_then(|v| v.as_array()) else { return };
            for c in list {
                let keys = c.get("keys").and_then(|k| k.as_array());
                let empty = Vec::new();
                let keys = keys.unwrap_or(&empty);
                let mut comps = Vec::with_capacity(n);
                for comp in 0..n {
                    let sg: f32 = if (kind == 0 && comp == 0) || (kind == 1 && (comp == 1 || comp == 2)) { -1.0 } else { 1.0 };
                    let ks: Vec<Keyframe> = keys.iter().map(|k| {
                        let k = k.as_array().map(|a| a.as_slice()).unwrap_or(&[]);
                        let g = |i: usize| k.get(i).map(|v| jv::num(v) as f32).unwrap_or(0.0);
                        Keyframe { time: k.first().map(|v| jv::num(v) as f32).unwrap_or(0.0), value: sg * g(1 + comp), in_tangent: sg * g(1 + n + comp), out_tangent: sg * g(1 + 2 * n + comp) }
                    }).collect();
                    comps.push(AnimationCurve::new(ks, infinity_to_wrap(jv::i(c, "pre", 2)), infinity_to_wrap(jv::i(c, "post", 2))));
                }
                curves.push(TransformCurve { path: jv::s(c, "path").unwrap_or("").to_string(), kind, c: comps });
            }
        };
        add("rotation", 1, 4);
        add("position", 0, 3);
        add("scale", 2, 3);
        // `AnimationClip.length`: the largest last-key time over every curve component (0 when there is none).
        let mut length = 0.0f32;
        let mut any = false;
        for tc in &curves { for c in &tc.c { if c.length() > 0 { let t = c.keys[c.length() - 1].time; if !any || t > length { length = t; any = true; } } } }
        let mut clip = Self { name, wrap_mode, frame_rate, curves, length, bake: ClipBake::empty() };
        clip.bake = ClipBake::build(&clip);
        clip
    }
    /// `AnimationClip.length`.
    pub fn length(&self) -> f32 { self.length }
    /// `AnimationClip.Bake`.
    pub fn bake(&self) -> &ClipBake { &self.bake }
    /// The exact Unity value of a transform curve at t (`AnimationClip.Sample`): reference path, used by the bake's checks.
    pub fn sample_exact(&self, ci: usize, t: f32) -> [f32; 4] {
        let tc = &self.curves[ci];
        let comp = |i: usize| tc.c.get(i).map(|c| c.evaluate(t)).unwrap_or(0.0);
        [comp(0), comp(1), comp(2), if tc.c.len() > 3 { comp(3) } else { 0.0 }]
    }
}

/// `ClipBake`: rows `[values][out slopes * h][in slopes * h]` per frame for every animated component; constants kept as values.
#[derive(Debug)]
pub struct ClipBake {
    pub rate: f32,
    pub frames: i32,
    pub stride: usize,
    pub animated: usize,
    pub constants: usize,
    rows: Vec<f32>,
    const_vals: Vec<f32>,
    /// curve -> first component entry in `slot`.
    pub curve_base: Vec<usize>,
    /// component -> index in a sample buffer (animated: < stride, constant: >= stride).
    pub slot: Vec<usize>,
    pub max_error: f32,
    pub mult: i32,
}

/// `Vector<float>.Count` of the C# build is hardware dependent; it only pads `Stride`, the values do not depend on it.
const W: usize = 8;
const TOLERANCE: f32 = 0.01;
const RANGE_FLOOR: f32 = 0.01;
const MAX_MULT: i32 = 8;

/// Unity's Hermite basis (`ClipBake.Basis`).
fn basis(s: f32) -> (f32, f32, f32, f32) {
    let s2 = s * s;
    let s3 = s2 * s;
    (2.0 * s3 - 3.0 * s2 + 1.0, s3 - 2.0 * s2 + s, -2.0 * s3 + 3.0 * s2, s3 - s2)
}
/// `Math.Min` / `Math.Max` on floats: NaN propagates.
fn net_min(a: f32, b: f32) -> f32 { if a.is_nan() || b.is_nan() { f32::NAN } else if a < b { a } else if b < a { b } else if a.is_sign_negative() { a } else { b } }
fn net_max(a: f32, b: f32) -> f32 { if a.is_nan() || b.is_nan() { f32::NAN } else if a > b { a } else if b > a { b } else if a.is_sign_negative() { b } else { a } }

impl ClipBake {
    fn empty() -> Self {
        Self { rate: 0.0, frames: 0, stride: W, animated: 0, constants: 0, rows: Vec::new(), const_vals: Vec::new(), curve_base: Vec::new(), slot: Vec::new(), max_error: 0.0, mult: 1 }
    }
    pub fn buffer_length(&self) -> usize { self.stride + self.constants }

    /// `ClipBake.Build`: components in clip order; the rate starts at the clip's sample rate and doubles (up to x8) while any
    /// animated component misses the 1 % tolerance between rows.
    pub fn build(clip: &AnimationClip) -> Self {
        let curves = &clip.curves;
        let len = net_max(clip.length, 0.0);
        let base_rate = if clip.frame_rate > 0.0 { clip.frame_rate } else { 30.0 };
        let comps = |tc: &TransformCurve| if tc.kind == 1 { 4usize } else { 3usize };
        let mut n = 0usize;
        let mut curve_base = Vec::with_capacity(curves.len());
        for tc in curves { curve_base.push(n); n += comps(tc); }
        let mut curve_of = vec![0usize; n];
        let mut comp_of = vec![0usize; n];
        let mut k = 0;
        for (ci, tc) in curves.iter().enumerate() { for j in 0..comps(tc) { curve_of[k] = ci; comp_of[k] = j; k += 1; } }
        let curve = |k: usize| -> Option<&AnimationCurve> { curves[curve_of[k]].c.get(comp_of[k]) };
        let exact = |k: usize, t: f32| -> f32 { match curve(k) { Some(c) => c.evaluate(t), None => 0.0 } };

        let mut mult = 1i32;
        loop {
            let rate = base_rate * mult as f32;
            let frames = std::cmp::max(2, ((len * rate - 1e-3f32) as f64).ceil() as i32 + 1);
            let fr = frames as usize;
            let mut grid = vec![Vec::new(); n];
            let mut gout = vec![Vec::new(); n];
            let mut gin = vec![Vec::new(); n];
            let mut animated = vec![false; n];
            let mut range = vec![0.0f32; n];
            let h = 1.0f32 / rate;
            for k in 0..n {
                let mut g = vec![0.0f32; fr];
                let mut go = vec![0.0f32; fr];
                let mut gi = vec![0.0f32; fr];
                if let Some(cv) = curve(k) {
                    for f in 0..fr {
                        let (si, so) = cv.slopes(f as f32 / rate, h * 1e-3f32);
                        gi[f] = si * h;
                        go[f] = so * h;
                    }
                }
                let mut lo = f32::INFINITY;
                let mut hi = f32::NEG_INFINITY;
                for f in 0..fr {
                    let v = exact(k, f as f32 / rate);
                    g[f] = v;
                    lo = net_min(lo, v);
                    hi = net_max(hi, v);
                }
                for f in 0..fr.saturating_sub(1) {
                    for q in 1..=3 {
                        let v = exact(k, (f as f32 + q as f32 * 0.25f32) / rate);
                        lo = net_min(lo, v);
                        hi = net_max(hi, v);
                    }
                }
                range[k] = hi - lo;
                animated[k] = hi != lo;
                grid[k] = g;
                gout[k] = go;
                gin[k] = gi;
            }
            // tolerance check of the Hermite rows
            let mut worst = 0.0f32;
            for k in 0..n {
                if !animated[k] { continue; }
                let scale = 1.0f32 / net_max(range[k], RANGE_FLOOR);
                let (g, go, gi) = (&grid[k], &gout[k], &gin[k]);
                for f in 0..fr.saturating_sub(1) {
                    for q in 1..=3 {
                        let a = q as f32 * 0.25f32;
                        let (h00, h10, h01, h11) = basis(a);
                        let v = h00 * g[f] + h10 * go[f] + h01 * g[f + 1] + h11 * gi[f + 1];
                        let e = (v - exact(k, (f as f32 + a) / rate)).abs() * scale;
                        if e > worst { worst = e; }
                    }
                }
            }
            if worst > TOLERANCE && mult < MAX_MULT { mult *= 2; continue; }
            let mut b = ClipBake { rate, frames, mult, max_error: worst, curve_base, slot: vec![0; n], ..Self::empty() };
            for k in 0..n { if animated[k] { b.animated += 1; } else { b.constants += 1; } }
            b.stride = std::cmp::max(W, (b.animated + W - 1) / W * W);
            b.rows = vec![0.0; fr * 3 * b.stride];
            b.const_vals = vec![0.0; b.constants];
            let (mut ai, mut ki) = (0usize, 0usize);
            for k in 0..n {
                if animated[k] {
                    for f in 0..fr {
                        let r = f * 3 * b.stride + ai;
                        b.rows[r] = grid[k][f];
                        b.rows[r + b.stride] = gout[k][f];
                        b.rows[r + 2 * b.stride] = gin[k][f];
                    }
                    b.slot[k] = ai;
                    ai += 1;
                } else {
                    b.const_vals[ki] = grid[k][0];
                    b.slot[k] = b.stride + ki;
                    ki += 1;
                }
            }
            return b;
        }
    }

    /// `ClipBake.NewBuffer`: a sample buffer with the constants in place.
    pub fn new_buffer(&self) -> Vec<f32> {
        let mut buf = vec![0.0f32; self.buffer_length()];
        buf[self.stride..self.stride + self.constants].copy_from_slice(&self.const_vals);
        buf
    }

    /// `ClipBake.Sample`: the clip at time t (already wrapped to [0, length]) into buf's animated block.
    pub fn sample(&self, t: f32, buf: &mut [f32]) {
        if self.animated == 0 { return; }
        let x = t * self.rate;
        let mut i: i32 = if x <= 0.0 { 0 } else { x as i32 };
        if i > self.frames - 2 { i = self.frames - 2; }
        let mut a = x - i as f32;
        if a < 0.0 { a = 0.0; } else if a > 1.0 { a = 1.0; }
        let (h00, h10, h01, h11) = basis(a);
        let st = self.stride;
        let r0 = i as usize * 3 * st;
        let r1 = r0 + 3 * st;
        let rows = &self.rows;
        for j in 0..st {
            buf[j] = h00 * rows[r0 + j] + h10 * rows[r0 + st + j] + h01 * rows[r1 + j] + h11 * rows[r1 + 2 * st + j];
        }
    }
}
