//! Invariant-culture `float.ToString()` / `double.ToString()` (shortest round-trip, "G" rules of .NET Core 3.0+):
//! scientific notation when the decimal point position is above the type's precision (9 for float, 17 for
//! double) or below -3, exponent as `E+XX` / `E-XX` with at least two digits (dotnet/runtime Number.Formatting.cs
//! `FormatGeneral`). Backend strings (profile JSON, saves) depend on this.

fn shortest(digits_exp: &str) -> (String, i32) {
    // Rust `{:e}`: "d.ddde-5" / "de3" with the shortest round-trip digits
    let (m, e) = digits_exp.split_once('e').unwrap();
    let digits: String = m.chars().filter(|c| *c != '.').collect();
    (digits, e.parse::<i32>().unwrap())
}

/// Rust's shortest digits break an exact decimal tie upwards, .NET's Dragon4 keeps the even digit: take the digit
/// count from the shortest form and re-render the exact value at that count (correctly rounded, half to even).
fn shortest_rounded(exact: f64, shortest_e: &str) -> (String, i32) {
    let (d, e) = shortest(shortest_e);
    let n = d.len();
    let exact_str = format!("{:.*e}", n - 1, exact);
    let (d2, e2) = shortest(&exact_str);
    let t = d2.trim_end_matches('0'); (if t.is_empty() { "0".into() } else { t.to_string() }, e2)
}

fn general(neg: bool, digits: &str, exp10: i32, max_digits: i32) -> String {
    let mut out = String::new();
    if neg { out.push('-'); }
    let scale = exp10 + 1; // number.Scale
    let n = digits.len() as i32;
    if scale > max_digits || scale < -3 {
        out.push_str(&digits[..1]);
        if n > 1 { out.push('.'); out.push_str(&digits[1..]); }
        let e = scale - 1;
        out.push('E');
        out.push(if e < 0 { '-' } else { '+' });
        let a = e.abs();
        if a < 10 { out.push('0'); }
        out.push_str(&a.to_string());
    } else if scale <= 0 {
        out.push_str("0.");
        for _ in 0..(-scale) { out.push('0'); }
        out.push_str(digits);
    } else if n <= scale {
        out.push_str(digits);
        for _ in 0..(scale - n) { out.push('0'); }
    } else {
        out.push_str(&digits[..scale as usize]);
        out.push('.');
        out.push_str(&digits[scale as usize..]);
    }
    out
}

pub fn f32_to_string(x: f32) -> String {
    if x.is_nan() { return "NaN".into(); }
    if x.is_infinite() { return if x < 0.0 { "-Infinity".into() } else { "Infinity".into() }; }
    if x == 0.0 { return if x.is_sign_negative() { "-0".into() } else { "0".into() }; }
    let (d, e) = shortest_rounded(x.abs() as f64, &format!("{:e}", x.abs()));
    general(x < 0.0, &d, e, 9)
}

pub fn f64_to_string(x: f64) -> String {
    if x.is_nan() { return "NaN".into(); }
    if x.is_infinite() { return if x < 0.0 { "-Infinity".into() } else { "Infinity".into() }; }
    if x == 0.0 { return if x.is_sign_negative() { "-0".into() } else { "0".into() }; }
    let (d, e) = shortest_rounded(x.abs(), &format!("{:e}", x.abs()));
    general(x < 0.0, &d, e, 17)
}

/// `float.ToString("0.00")`-style custom fixed formats (.NET Core 3.0+): the float is first taken to
/// `SinglePrecisionCustomFormat` = 7 significant digits, then that digit string is rounded half away from zero at `decimals`
/// places (`Number.RoundNumber`). Invariant culture ('.' separator, '-' sign; "-0.00" prints as "0.00").
pub fn f32_custom_fixed(x: f32, decimals: usize) -> String {
    if x.is_nan() { return "NaN".into(); }
    if x.is_infinite() { return if x > 0.0 { "Infinity".into() } else { "-Infinity".into() }; }
    let neg = x.is_sign_negative() && x != 0.0;
    let s = format!("{:.6e}", (x as f64).abs());
    let (mant, exp) = s.split_once('e').unwrap();
    let exp: i32 = exp.parse().unwrap();
    let mut digits: Vec<u8> = mant.bytes().filter(|b| b.is_ascii_digit()).map(|b| b - b'0').collect();
    // the decimal point sits after digit index `exp` (digits[0] is 10^exp); integer digits = exp + 1
    let mut int_len = exp + 1;
    // keep int_len + decimals digits, rounding half away from zero on the next one
    let keep = int_len + decimals as i32;
    if keep < 0 {
        digits.clear();
    } else {
        let keep = keep as usize;
        if keep < digits.len() {
            let up = digits[keep] >= 5;
            digits.truncate(keep);
            if up {
                let mut i = keep;
                loop {
                    if i == 0 { digits.insert(0, 1); int_len += 1; break; }
                    i -= 1;
                    if digits[i] == 9 { digits[i] = 0; } else { digits[i] += 1; break; }
                }
            }
        }
    }
    let at = |i: i32| -> u8 { if i >= 0 && (i as usize) < digits.len() { digits[i as usize] } else { 0 } };
    let mut out = String::new();
    if int_len <= 0 { out.push('0'); } else { for i in 0..int_len { out.push((b'0' + at(i)) as char); } }
    if decimals > 0 {
        out.push('.');
        for j in 0..decimals as i32 { out.push((b'0' + at(int_len + j)) as char); }
    }
    let zero = out.bytes().all(|b| b == b'0' || b == b'.');
    if neg && !zero { out.insert(0, '-'); }
    out
}

#[cfg(test)]
mod custom_fixed_tests {
    use super::f32_custom_fixed as f;
    #[test]
    fn dotnet_0_00() {
        assert_eq!(f(0.125, 2), "0.13");
        assert_eq!(f(2.0 / 3.0, 2), "0.67");
        assert_eq!(f(0.0, 2), "0.00");
        assert_eq!(f(15.0, 2), "15.00");
        assert_eq!(f(9.999, 2), "10.00");
        assert_eq!(f(1.005, 2), "1.01"); // 7 digits: 1.005000 -> half up (the binary value is below 1.005)
        assert_eq!(f(0.001, 2), "0.00");
        assert_eq!(f(123.456, 2), "123.46");
    }
}
