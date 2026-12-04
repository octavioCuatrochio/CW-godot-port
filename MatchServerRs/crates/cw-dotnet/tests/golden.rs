//! cw-dotnet against the real .NET runtime (fixtures/math from tools/dotnet-gen).
use cw_dotnet::{fmt, random::Random, sort};
use std::path::PathBuf;
fn dir() -> PathBuf { PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../fixtures/math") }
fn rd(b: &[u8], p: &mut usize, n: usize) -> Vec<u8> { let r = b[*p..*p + n].to_vec(); *p += n; r }

#[test]
fn system_random_matches_dotnet() {
    let Ok(b) = std::fs::read(dir().join("system_random.bin")) else { eprintln!("SKIP system_random"); return; };
    let mut p = 0;
    let i32r = |p: &mut usize| i32::from_le_bytes(rd(&b, p, 4).try_into().unwrap());
    let f64r = |p: &mut usize| f64::from_le_bytes(rd(&b, p, 8).try_into().unwrap());
    let f32r = |p: &mut usize| f32::from_le_bytes(rd(&b, p, 4).try_into().unwrap());
    let n = i32r(&mut p);
    for _ in 0..n {
        let seed = i32r(&mut p);
        let mut r = Random::new(seed);
        for k in 0..20 { assert_eq!(r.next(), i32r(&mut p), "Next seed {seed} #{k}"); }
        for k in 0..20 { assert_eq!(r.next_max(100), i32r(&mut p), "Next(100) seed {seed} #{k}"); }
        for k in 0..20 { assert_eq!(r.next_range(-50, 1234), i32r(&mut p), "Next(a,b) seed {seed} #{k}"); }
        for k in 0..10 { assert_eq!(r.next_range(i32::MIN, i32::MAX), i32r(&mut p), "large range seed {seed} #{k}"); }
        for k in 0..20 { assert_eq!(r.next_double().to_bits(), f64r(&mut p).to_bits(), "NextDouble seed {seed} #{k}"); }
        for k in 0..20 { assert_eq!(r.next_single().to_bits(), f32r(&mut p).to_bits(), "NextSingle seed {seed} #{k}"); }
        let mut buf = [0u8; 16]; r.next_bytes(&mut buf);
        assert_eq!(buf.to_vec(), rd(&b, &mut p, 16));
    }
}

#[test]
fn number_formatting_matches_dotnet() {
    for (file, is32) in [("format_f32.txt", true), ("format_f64.txt", false)] {
        let Ok(t) = std::fs::read_to_string(dir().join(file)) else { eprintln!("SKIP {file}"); continue; };
        let mut n = 0;
        for l in t.lines() {
            let (hex, want) = l.split_once(' ').unwrap();
            let got = if is32 { fmt::f32_to_string(f32::from_bits(u32::from_str_radix(hex, 16).unwrap())) }
                      else { fmt::f64_to_string(f64::from_bits(u64::from_str_radix(hex, 16).unwrap())) };
            assert_eq!(got, want, "{file} bits {hex}");
            n += 1;
        }
        assert!(n >= 300000);
    }
}

#[test]
fn introsort_matches_dotnet_with_ties() {
    let Ok(t) = std::fs::read_to_string(dir().join("sort.txt")) else { eprintln!("SKIP sort"); return; };
    let mut n = 0;
    for l in t.lines() {
        let f: Vec<&str> = l.split(' ').collect();
        let len: usize = f[0].parse().unwrap();
        let keys: Vec<i32> = if len == 0 { vec![] } else { f[1].split(',').map(|x| x.parse().unwrap()).collect() };
        let want: Vec<usize> = if len == 0 { vec![] } else { f[2].split(',').map(|x| x.parse().unwrap()).collect() };
        let mut idx: Vec<usize> = (0..len).collect();
        sort::sort_by(&mut idx, |a, b| keys[*a].cmp(&keys[*b]) as i32);
        assert_eq!(idx, want, "case {n} len {len}");
        n += 1;
    }
    assert!(n == 3000);
}
