//! `System.Random(seed)` = .NET `Net5CompatSeedImpl` (Knuth subtractive generator, Numerical Recipes in C 2nd ed.).
//! Same algorithm and constants as dotnet/runtime `Random.Net5CompatImpl.cs`; verified against the runtime in the tests.
//! Unseeded `new Random()` (BotManager.s_Rng) only needs the same distribution: use `Random::new(seed)` with any seed.

const MSEED: i32 = 161803398;

pub struct Random { seed_array: [i32; 56], inext: i32, inextp: i32 }

impl Random {
    pub fn new(seed: i32) -> Self {
        let mut a = [0i32; 56];
        let subtraction = if seed == i32::MIN { i32::MAX } else { seed.abs() };
        let mut mj = MSEED.wrapping_sub(subtraction);
        a[55] = mj;
        let mut mk = 1i32;
        let mut ii = 0usize;
        for _ in 1..55 {
            ii += 21;
            if ii >= 55 { ii -= 55; }
            a[ii] = mk;
            mk = mj.wrapping_sub(mk);
            if mk < 0 { mk = mk.wrapping_add(i32::MAX); }
            mj = a[ii];
        }
        for _ in 1..5 {
            for i in 1..56usize {
                let mut n = i + 30;
                if n >= 55 { n -= 55; }
                a[i] = a[i].wrapping_sub(a[1 + n]);
                if a[i] < 0 { a[i] = a[i].wrapping_add(i32::MAX); }
            }
        }
        Self { seed_array: a, inext: 0, inextp: 21 }
    }
    fn internal_sample(&mut self) -> i32 {
        let mut loc_inext = self.inext + 1;
        if loc_inext >= 56 { loc_inext = 1; }
        let mut loc_inextp = self.inextp + 1;
        if loc_inextp >= 56 { loc_inextp = 1; }
        let mut ret = self.seed_array[loc_inext as usize].wrapping_sub(self.seed_array[loc_inextp as usize]);
        if ret == i32::MAX { ret -= 1; }
        if ret < 0 { ret = ret.wrapping_add(i32::MAX); }
        self.seed_array[loc_inext as usize] = ret;
        self.inext = loc_inext;
        self.inextp = loc_inextp;
        ret
    }
    fn sample(&mut self) -> f64 { self.internal_sample() as f64 * (1.0 / i32::MAX as f64) }
    fn get_sample_for_large_range(&mut self) -> f64 {
        let mut result = self.internal_sample();
        let negative = self.internal_sample() % 2 == 0;
        if negative { result = -result; }
        let mut d = result as f64;
        d += (i32::MAX - 1) as f64;
        d /= 2.0 * (i32::MAX as u32) as f64 - 1.0;
        d
    }
    /// `Next()`
    pub fn next(&mut self) -> i32 { self.internal_sample() }
    /// `Next(maxValue)` (maxValue < 0 throws in .NET; not reproduced)
    pub fn next_max(&mut self, max: i32) -> i32 { (self.sample() * max as f64) as i32 }
    /// `Next(minValue, maxValue)`
    pub fn next_range(&mut self, min: i32, max: i32) -> i32 {
        let range = max as i64 - min as i64;
        if range <= i32::MAX as i64 { (self.sample() * range as f64) as i32 + min }
        else { (((self.get_sample_for_large_range() * range as f64) as i64) + min as i64) as i32 }
    }
    pub fn next_double(&mut self) -> f64 { self.sample() }
    /// `NextSingle()` (compat impl: `(float)Sample()`; checked against the runtime)
    pub fn next_single(&mut self) -> f32 { self.sample() as f32 }
    pub fn next_bytes(&mut self, buf: &mut [u8]) { for b in buf { *b = self.internal_sample() as u8; } }
}
