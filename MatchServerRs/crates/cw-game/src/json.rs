//! `JsonFx.Json.JsonWriter.Serialize` for the shapes the game writes (Lib/JsonFx.Json/JsonFx/Json/JsonWriter.cs): compact,
//! `Dictionary` order, `true`/`false`, strings escaped exactly as `Write(string)` does.
use indexmap::IndexMap;

/// a value of `Dictionary<string, object>` the host data uses
#[derive(Clone, Debug, PartialEq)]
pub enum J { Str(String), Int(i64), Bool(bool) }

/// `JsonWriter.Write(string)`: chars `<= 0x1f`, `>= 0x7f`, `<`, `"`, `\` are escaped (`\uXXXX` upper-case hex of the code unit)
pub fn write_string(out: &mut String, s: &str) {
    out.push('"');
    for u in s.encode_utf16() {
        let c = u as u32;
        if c <= 0x1f || c >= 0x7f || c == '<' as u32 || c == '"' as u32 || c == '\\' as u32 {
            match u {
                0x22 => out.push_str("\\\""),
                0x5c => out.push_str("\\\\"),
                0x08 => out.push_str("\\b"),
                0x0c => out.push_str("\\f"),
                0x0a => out.push_str("\\n"),
                0x0d => out.push_str("\\r"),
                0x09 => out.push_str("\\t"),
                _ => out.push_str(&format!("\\u{u:04X}")),
            }
        } else { out.push(u as u8 as char); }
    }
    out.push('"');
}

/// `JsonWriter.Serialize(Dictionary<string, object>)`
pub fn serialize(d: &IndexMap<&str, J>) -> String {
    let mut o = String::from("{");
    for (i, (k, v)) in d.iter().enumerate() {
        if i > 0 { o.push(','); }
        write_string(&mut o, k);
        o.push(':');
        match v { J::Str(s) => write_string(&mut o, s), J::Int(n) => o.push_str(&n.to_string()), J::Bool(b) => o.push_str(if *b { "true" } else { "false" }) }
    }
    o.push('}');
    o
}
