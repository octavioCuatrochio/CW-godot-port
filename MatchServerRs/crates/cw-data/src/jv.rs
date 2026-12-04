//! Scalar readers over a JSON tree. Ported from `UnityLoader.Scalars.cs` (`Num`, `F`, `I`, `AsInt`, `V3`, `Q`) and
//! `UnityLoader.cs` (`Str`). The C# reads `System.Text.Json` elements; here `serde_json::Value` (with `preserve_order` and
//! `float_roundtrip`, so objects enumerate in file order and doubles are correctly rounded like .NET).
use cw_math::{Quaternion, Vector3};
use serde_json::Value;

/// `UnityLoader.Num`: number -> double; string -> double.TryParse (else "inf"/"Infinity"/"-inf"/"-Infinity", else 0); true -> 1; else 0.
pub fn num(v: &Value) -> f64 {
    match v {
        Value::Number(n) => n.as_f64().unwrap_or(0.0),
        Value::String(s) => match s.trim().parse::<f64>() {
            Ok(d) => d,
            Err(_) => match s.as_str() {
                "inf" | "Infinity" => f64::INFINITY,
                "-inf" | "-Infinity" => f64::NEG_INFINITY,
                _ => 0.0,
            },
        },
        Value::Bool(true) => 1.0,
        _ => 0.0,
    }
}
/// `UnityLoader.AsInt`: `unchecked((int)(long)Num(v))`.
pub fn as_int(v: &Value) -> i32 { (num(v) as i64) as i32 }
/// `UnityLoader.F`: object member as float, 0 when absent / not an object.
pub fn f(e: &Value, k: &str) -> f32 { match e.as_object().and_then(|o| o.get(k)) { Some(v) => num(v) as f32, None => 0.0 } }
/// `UnityLoader.I`: object member as int, `def` when absent / not an object.
pub fn i(e: &Value, k: &str, def: i32) -> i32 { match e.as_object().and_then(|o| o.get(k)) { Some(v) => as_int(v), None => def } }
/// `UnityLoader.V3`: `{x,y,z}` (Unity space, not mirrored).
pub fn v3(e: &Value) -> Vector3 { Vector3::new(f(e, "x"), f(e, "y"), f(e, "z")) }
/// `UnityLoader.Q`: `{x,y,z,w}` (Unity space, not mirrored).
pub fn q(e: &Value) -> Quaternion { Quaternion::new(f(e, "x"), f(e, "y"), f(e, "z"), f(e, "w")) }
/// `UnityLoader.Str`: string member or None.
pub fn s<'a>(e: &'a Value, k: &str) -> Option<&'a str> { e.as_object().and_then(|o| o.get(k)).and_then(|v| v.as_str()) }
/// `fileID.GetRawText()`: the key under which an object is stored in a scene / asset file.
pub fn fid_key(v: &Value) -> String {
    match v { Value::Number(n) => n.to_string(), Value::String(s) => s.clone(), o => o.to_string() }
}
/// `UnityLoader.Ref`'s `fileID` read: Some(key) unless the reference is missing or `"0"`.
pub fn ref_fid(r: &Value) -> Option<String> {
    let o = r.as_object()?;
    let k = fid_key(o.get("fileID")?);
    if k == "0" { None } else { Some(k) }
}
