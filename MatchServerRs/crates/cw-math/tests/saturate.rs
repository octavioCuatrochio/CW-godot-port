//! PLAN.md 2.2: float to int conversions saturate (NaN -> 0) in .NET 10 as in Rust `as`; checked against the runtime.
use cw_math::mathf;
#[test]
fn saturating_conversions_match_dotnet() {
    let p = std::path::PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../../fixtures/math/saturate.txt");
    let Ok(t) = std::fs::read_to_string(p) else { eprintln!("SKIP: fixtures/math/saturate.txt missing"); return; };
    let mut n = 0;
    for l in t.lines() {
        let f: Vec<&str> = l.split(' ').collect();
        let v = f32::from_bits(u32::from_str_radix(f[0], 16).unwrap());
        assert_eq!(v as i32, f[1].parse::<i32>().unwrap(), "{l}");
        assert_eq!(v as u32, f[2].parse::<u32>().unwrap(), "{l}");
        assert_eq!(v as i64, f[3].parse::<i64>().unwrap(), "{l}");
        assert_eq!((v as i32) as u8, f[4].parse::<u8>().unwrap(), "{l}");
        assert_eq!(mathf::round_to_int(v), f[5].parse::<i32>().unwrap(), "{l}");
        assert_eq!(mathf::floor_to_int(v), f[6].parse::<i32>().unwrap(), "{l}");
        assert_eq!(mathf::ceil_to_int(v), f[7].parse::<i32>().unwrap(), "{l}");
        assert_eq!((v as f64) as i32, f[8].parse::<i32>().unwrap(), "{l}");
        n += 1;
    }
    assert!(n > 10);
}
