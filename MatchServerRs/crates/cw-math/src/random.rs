//! `UnityEngine.Random` of the port (`Port/Engine/Matrix.cs` class `Random`): xorshift128 seeded with the
//! Mersenne-Twister style init (1812433253). Distinct from `System.Random` (see cw-dotnet).
use crate::vectors::{Quaternion, Vector2, Vector3};

pub struct UnityRandom { s0: u32, s1: u32, s2: u32, s3: u32 }

impl UnityRandom {
    pub fn new(seed: i32) -> Self { let mut r = Self { s0: 0, s1: 0, s2: 0, s3: 0 }; r.init_state(seed); r }
    pub fn init_state(&mut self, seed: i32) {
        self.s0 = seed as u32;
        self.s1 = self.s0.wrapping_mul(1812433253).wrapping_add(1);
        self.s2 = self.s1.wrapping_mul(1812433253).wrapping_add(1);
        self.s3 = self.s2.wrapping_mul(1812433253).wrapping_add(1);
    }
    pub fn seed(&self) -> i32 { self.s0 as i32 }
    fn next(&mut self) -> u32 {
        let t = self.s0 ^ (self.s0 << 11);
        self.s0 = self.s1; self.s1 = self.s2; self.s2 = self.s3;
        self.s3 = self.s3 ^ (self.s3 >> 19) ^ t ^ (t >> 8);
        self.s3
    }
    fn next01(&mut self) -> f32 { (self.next() & 0x007FFFFF) as f32 / 8388607.0f32 }
    pub fn value(&mut self) -> f32 { self.next01() }
    pub fn range_f(&mut self, min: f32, max: f32) -> f32 { let t = self.next01(); t * min + (1.0 - t) * max }
    pub fn range_i(&mut self, min: i32, max: i32) -> i32 {
        if min == max { return min; }
        let r = self.next();
        if max > min { min.wrapping_add((r % (max.wrapping_sub(min) as u32)) as i32) }
        else { min.wrapping_sub((r % (min.wrapping_sub(max) as u32)) as i32) }
    }
    pub fn inside_unit_sphere(&mut self) -> Vector3 {
        loop {
            let (x, y, z) = (self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0));
            let v = Vector3::new(x, y, z);
            if !(v.sqr_magnitude() > 1.0) { return v; }
        }
    }
    pub fn on_unit_sphere(&mut self) -> Vector3 { self.inside_unit_sphere().normalized() }
    pub fn inside_unit_circle(&mut self) -> Vector2 {
        loop {
            let (x, y) = (self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0));
            let v = Vector2::new(x, y);
            if !(v.sqr_magnitude() > 1.0) { return v; }
        }
    }
    pub fn rotation(&mut self) -> Quaternion {
        let (x, y, z, w) = (self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0), self.range_f(-1.0, 1.0));
        Quaternion::normalize(Quaternion::new(x, y, z, w))
    }
}
