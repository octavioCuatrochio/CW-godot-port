//! `JsonFx.Json` as the game uses it (Lib/JsonFx.Json/JsonFx/Json/JsonReader.cs, JsonWriter.cs): the untyped
//! `JsonReader.Deserialize(text)` (objects become `Dictionary<string, object>`, arrays typed arrays when every item has the
//! first item's type, numbers `int` / `long` / `decimal` / `double`) and `JsonWriter.Serialize(object)` (compact, insertion
//! order, `float` / `double` with "r"). The value tree keeps the .NET runtime types, because the game's casts depend on them
//! (`(int[])value`, `(int)value`, `Convert.ToInt32(value)`).
use indexmap::IndexMap;

/// `Dictionary<string, object>`
pub type Dict = IndexMap<String, Jv>;

/// the runtime type of an array's items (`ArrayList.ToArray(type)`); `Object` = `object[]`
#[derive(Clone, Debug, PartialEq)]
pub enum ArrT { Object, Bool, Int, Long, Decimal, Double, Single, Str, Dict, Array(Box<ArrT>) }

/// a boxed .NET value
#[derive(Clone, Debug, PartialEq)]
pub enum Jv {
    Null,
    Bool(bool),
    Int(i32),
    Long(i64),
    /// a `decimal` integer outside `long` (19+ digits never reach here: those parse as `double`)
    Decimal(i128),
    Double(f64),
    /// a boxed `float` (only on the write side: the game boxes `float` fields as `double`, `JSON.ReadWrite(ref float)`)
    Single(f32),
    Str(String),
    Arr(ArrT, Vec<Jv>),
    Obj(Dict),
}

impl Jv {
    /// the item type `ReadArray` compares (`obj.GetType()`)
    fn type_tag(&self) -> Option<ArrT> {
        Some(match self {
            Jv::Null => return None,
            Jv::Bool(_) => ArrT::Bool,
            Jv::Int(_) => ArrT::Int,
            Jv::Long(_) => ArrT::Long,
            Jv::Decimal(_) => ArrT::Decimal,
            Jv::Double(_) => ArrT::Double,
            Jv::Single(_) => ArrT::Single,
            Jv::Str(_) => ArrT::Str,
            Jv::Obj(_) => ArrT::Dict,
            Jv::Arr(t, _) => ArrT::Array(Box::new(t.clone())),
        })
    }
    pub fn as_dict(&self) -> Option<&Dict> { if let Jv::Obj(d) = self { Some(d) } else { None } }
    pub fn as_dict_mut(&mut self) -> Option<&mut Dict> { if let Jv::Obj(d) = self { Some(d) } else { None } }
    /// `value is object[]`
    pub fn is_object_array(&self) -> bool { matches!(self, Jv::Arr(ArrT::Object, _)) }
    pub fn int_array(v: &[i32]) -> Jv { Jv::Arr(ArrT::Int, v.iter().map(|x| Jv::Int(*x)).collect()) }
    pub fn bool_array(v: &[bool]) -> Jv { Jv::Arr(ArrT::Bool, v.iter().map(|x| Jv::Bool(*x)).collect()) }
    pub fn dict_array(v: Vec<Dict>) -> Jv { Jv::Arr(ArrT::Dict, v.into_iter().map(Jv::Obj).collect()) }
}

/// `value_type`: `ReadArray`'s "type.IsValueType" (a null item resets the item type only for value types)
fn is_value_type(t: &ArrT) -> bool { matches!(t, ArrT::Bool | ArrT::Int | ArrT::Long | ArrT::Decimal | ArrT::Double | ArrT::Single) }

/// `char.IsWhiteSpace` for the code units JSON text carries
fn is_ws(c: u16) -> bool {
    matches!(c, 0x09..=0x0d | 0x20 | 0x85 | 0xa0 | 0x1680 | 0x2000..=0x200a | 0x2028 | 0x2029 | 0x202f | 0x205f | 0x3000)
}
fn is_digit(c: u16) -> bool { (b'0' as u16..=b'9' as u16).contains(&c) }

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum Tok { End, ArrayStart, ArrayEnd, ObjectStart, ObjectEnd, Str, ValueDelim, NameDelim, Number, False, True, Null, NaN, PosInf, NegInf, Undefined }

/// `JsonDeserializationException` (message, index)
#[derive(Clone, Debug, PartialEq)]
pub struct JsonError(pub String, pub usize);
impl std::fmt::Display for JsonError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result { write!(f, "{} ({})", self.0, self.1) }
}

struct Reader { s: Vec<u16>, i: usize }

impl Reader {
    fn err<T>(&self, m: &str) -> Result<T, JsonError> { Err(JsonError(m.into(), self.i)) }
    fn at(&self, i: usize) -> u16 { self.s[i] }
    fn match_lit(&self, lit: &str) -> bool {
        // MatchLiteral: true when the source ends before the literal does (the C#'s loop stops at SourceLength)
        let mut j = self.i;
        for c in lit.encode_utf16() {
            if j >= self.s.len() { return true; }
            if self.s[j] != c { return false; }
            j += 1;
        }
        true
    }
    fn tokenize(&mut self) -> Result<Tok, JsonError> {
        let n = self.s.len();
        if self.i >= n { return Ok(Tok::End); }
        while is_ws(self.at(self.i)) { self.i += 1; if self.i >= n { return Ok(Tok::End); } }
        if self.at(self.i) == b'/' as u16 {
            if self.i + 1 >= n { return self.err("Illegal JSON sequence."); }
            self.i += 1;
            let block = if self.at(self.i) == b'*' as u16 { true } else if self.at(self.i) != b'/' as u16 { return self.err("Illegal JSON sequence."); } else { false };
            self.i += 1;
            if block {
                let start = self.i - 2;
                if self.i + 1 >= n { return Err(JsonError("Unterminated comment block.".into(), start)); }
                while self.at(self.i) != b'*' as u16 || self.at(self.i + 1) != b'/' as u16 {
                    self.i += 1;
                    if self.i + 1 >= n { return Err(JsonError("Unterminated comment block.".into(), start)); }
                }
                self.i += 2;
                if self.i >= n { return Ok(Tok::End); }
            } else {
                while self.at(self.i) != b'\r' as u16 && self.at(self.i) != b'\n' as u16 { self.i += 1; if self.i >= n { return Ok(Tok::End); } }
            }
            while is_ws(self.at(self.i)) { self.i += 1; if self.i >= n { return Ok(Tok::End); } }
        }
        if self.at(self.i) == b'+' as u16 { self.i += 1; if self.i >= n { return Ok(Tok::End); } }
        let c = self.at(self.i);
        Ok(match c {
            0x5b => Tok::ArrayStart, 0x5d => Tok::ArrayEnd, 0x7b => Tok::ObjectStart, 0x7d => Tok::ObjectEnd,
            0x22 | 0x27 => Tok::Str, 0x2c => Tok::ValueDelim, 0x3a => Tok::NameDelim,
            _ => {
                if is_digit(c) || (c == b'-' as u16 && self.i + 1 < n && is_digit(self.at(self.i + 1))) { Tok::Number }
                else if self.match_lit("false") { Tok::False }
                else if self.match_lit("true") { Tok::True }
                else if self.match_lit("null") { Tok::Null }
                else if self.match_lit("NaN") { Tok::NaN }
                else if self.match_lit("Infinity") { Tok::PosInf }
                else if self.match_lit("-Infinity") { Tok::NegInf }
                else if self.match_lit("undefined") { Tok::Undefined }
                else { return self.err("Illegal JSON sequence."); }
            }
        })
    }
    fn read(&mut self) -> Result<Jv, JsonError> {
        Ok(match self.tokenize()? {
            Tok::ObjectStart => self.read_object()?,
            Tok::ArrayStart => self.read_array()?,
            Tok::Str => Jv::Str(self.read_string()?),
            Tok::Number => self.read_number()?,
            Tok::False => { self.i += 5; Jv::Bool(false) }
            Tok::True => { self.i += 4; Jv::Bool(true) }
            Tok::Null => { self.i += 4; Jv::Null }
            Tok::NaN => { self.i += 3; Jv::Double(f64::NAN) }
            Tok::PosInf => { self.i += 8; Jv::Double(f64::INFINITY) }
            Tok::NegInf => { self.i += 9; Jv::Double(f64::NEG_INFINITY) }
            Tok::Undefined => { self.i += 9; Jv::Null }
            _ => Jv::Null,
        })
    }
    fn read_object(&mut self) -> Result<Jv, JsonError> {
        let mut d = Dict::new();
        let mut t;
        loop {
            self.i += 1;
            if self.i >= self.s.len() { return self.err("Unterminated JSON object."); }
            t = self.tokenize()?;
            match t {
                Tok::Str => {
                    let key = self.read_string()?;
                    if self.tokenize()? != Tok::NameDelim { return self.err("Expected JSON object property name delimiter."); }
                    self.i += 1;
                    if self.i >= self.s.len() { return self.err("Unterminated JSON object."); }
                    let v = self.read()?;
                    d.insert(key, v); // `dict[text] = obj2`: a repeated key keeps its first position
                    t = self.tokenize()?;
                    if t != Tok::ValueDelim { break; }
                }
                Tok::ObjectEnd => break,
                _ => return self.err("Expected JSON object property name."),
            }
        }
        if t != Tok::ObjectEnd { return self.err("Unterminated JSON object."); }
        self.i += 1;
        Ok(Jv::Obj(d))
    }
    fn read_array(&mut self) -> Result<Jv, JsonError> {
        let mut items = Vec::new();
        let mut flag = false;
        let mut ty: Option<ArrT> = None;
        let mut t;
        loop {
            self.i += 1;
            if self.i >= self.s.len() { return self.err("Unterminated JSON array."); }
            t = self.tokenize()?;
            if t == Tok::ArrayEnd { break; }
            let obj = self.read()?;
            match obj.type_tag() {
                None => { if ty.as_ref().map(is_value_type).unwrap_or(false) { ty = None; } flag = true; }
                Some(ot) => {
                    if let Some(cur) = &ty { if *cur != ot { ty = None; flag = true; } }
                    else if !flag { ty = Some(ot); flag = true; }
                }
            }
            items.push(obj);
            t = self.tokenize()?;
            if t != Tok::ValueDelim { break; }
        }
        if t != Tok::ArrayEnd { return self.err("Unterminated JSON array."); }
        self.i += 1;
        Ok(Jv::Arr(ty.unwrap_or(ArrT::Object), items))
    }
    fn read_string(&mut self) -> Result<String, JsonError> {
        let n = self.s.len();
        let q = self.at(self.i);
        self.i += 1;
        if self.i >= n { return self.err("Unterminated JSON string."); }
        let mut start = self.i;
        let mut out: Vec<u16> = Vec::new();
        while self.at(self.i) != q {
            if self.at(self.i) == b'\\' as u16 {
                out.extend_from_slice(&self.s[start..self.i]);
                self.i += 1;
                if self.i >= n { return self.err("Unterminated JSON string."); }
                match self.at(self.i) {
                    0x62 => out.push(0x08), 0x66 => out.push(0x0c), 0x6e => out.push(0x0a), 0x72 => out.push(0x0d), 0x74 => out.push(0x09),
                    0x75 => {
                        let hex = if self.i + 4 < n { String::from_utf16(&self.s[self.i + 1..self.i + 5]).ok() } else { None };
                        match hex.and_then(|h| u32::from_str_radix(&h, 16).ok().filter(|_| h.chars().all(|c| c.is_ascii_hexdigit()))) {
                            Some(cp) => {
                                // char.ConvertFromUtf32: a surrogate code point is an ArgumentOutOfRangeException
                                if (0xd800..=0xdfff).contains(&cp) { return self.err("ConvertFromUtf32: surrogate"); }
                                out.push(cp as u16);
                                self.i += 4;
                            }
                            None => out.push(self.at(self.i)),
                        }
                    }
                    0x30 => {}
                    c => out.push(c),
                }
                self.i += 1;
                if self.i >= n { return self.err("Unterminated JSON string."); }
                start = self.i;
            } else {
                self.i += 1;
                if self.i >= n { return self.err("Unterminated JSON string."); }
            }
        }
        out.extend_from_slice(&self.s[start..self.i]);
        self.i += 1;
        Ok(String::from_utf16_lossy(&out))
    }
    fn read_number(&mut self) -> Result<Jv, JsonError> {
        let n = self.s.len();
        let start = self.i;
        let mut frac = false;
        let mut exp = false;
        if self.at(self.i) == b'-' as u16 {
            self.i += 1;
            if self.i >= n || !is_digit(self.at(self.i)) { return self.err("Illegal JSON number."); }
        }
        while self.i < n && is_digit(self.at(self.i)) { self.i += 1; }
        if self.i < n && self.at(self.i) == b'.' as u16 {
            frac = true;
            self.i += 1;
            if self.i >= n || !is_digit(self.at(self.i)) { return self.err("Illegal JSON number."); }
            while self.i < n && is_digit(self.at(self.i)) { self.i += 1; }
        }
        let digits = self.i - start - if frac { 1 } else { 0 };
        if self.i < n && (self.at(self.i) == b'e' as u16 || self.at(self.i) == b'E' as u16) {
            exp = true;
            self.i += 1;
            if self.i >= n { return self.err("Illegal JSON number."); }
            if self.at(self.i) == b'-' as u16 || self.at(self.i) == b'+' as u16 {
                self.i += 1;
                if self.i >= n || !is_digit(self.at(self.i)) { return self.err("Illegal JSON number."); }
            } else if !is_digit(self.at(self.i)) { return self.err("Illegal JSON number."); }
            while self.i < n && is_digit(self.at(self.i)) { self.i += 1; }
        }
        let text = String::from_utf16_lossy(&self.s[start..self.i]);
        if !frac && !exp && digits < 19 {
            let v: i128 = text.parse().map_err(|_| JsonError("Illegal JSON number.".into(), start))?;
            if (i32::MIN as i128..=i32::MAX as i128).contains(&v) { return Ok(Jv::Int(v as i32)); }
            if (i64::MIN as i128..=i64::MAX as i128).contains(&v) { return Ok(Jv::Long(v as i64)); }
            return Ok(Jv::Decimal(v));
        }
        // double.Parse(s, NumberStyles.Float, InvariantInfo): correctly rounded, as Rust's parse
        let v: f64 = text.parse().map_err(|_| JsonError("Illegal JSON number.".into(), start))?;
        Ok(Jv::Double(v))
    }
}

/// `JsonReader.Deserialize(text)`
pub fn deserialize(text: &str) -> Result<Jv, JsonError> {
    let mut r = Reader { s: text.encode_utf16().collect(), i: 0 };
    r.read()
}

/// `ArrayUtility.FromJSON(text, "")`: the top-level object (a non-object is an InvalidCastException in the C#)
pub fn from_json(text: &str) -> Result<Dict, String> {
    match deserialize(text) {
        Ok(Jv::Obj(d)) => Ok(d),
        Ok(other) => Err(format!("InvalidCastException: top level is {other:?}")),
        Err(e) => Err(format!("JsonDeserializationException: {e}")),
    }
}

/// `JsonWriter.Write(string)`; `Err` where `char.ConvertToUtf32` throws (a low surrogate is reached as its own char after
/// the high surrogate's code point was written)
pub fn write_string(out: &mut String, s: &str) -> Result<(), String> {
    out.push('"');
    let u: Vec<u16> = s.encode_utf16().collect();
    let mut i = 0;
    while i < u.len() {
        let c = u[i];
        if c <= 0x1f || c >= 0x7f || c == b'<' as u16 || c == b'"' as u16 || c == b'\\' as u16 {
            match c {
                0x22 => out.push_str("\\\""),
                0x5c => out.push_str("\\\\"),
                0x08 => out.push_str("\\b"),
                0x0c => out.push_str("\\f"),
                0x0a => out.push_str("\\n"),
                0x0d => out.push_str("\\r"),
                0x09 => out.push_str("\\t"),
                _ => {
                    let cp = if (0xd800..0xdc00).contains(&c) {
                        match u.get(i + 1) { Some(&lo) if (0xdc00..0xe000).contains(&lo) => 0x10000 + (((c as u32) - 0xd800) << 10) + (lo as u32 - 0xdc00), _ => return Err("ArgumentException: ConvertToUtf32".into()) }
                    } else if (0xdc00..0xe000).contains(&c) { return Err("ArgumentException: ConvertToUtf32".into()); } else { c as u32 };
                    out.push_str(&format!("\\u{cp:04X}"));
                }
            }
        } else { out.push(c as u8 as char); }
        i += 1;
    }
    out.push('"');
    Ok(())
}

/// `JsonWriter.Serialize(value)`
pub fn serialize(v: &Jv) -> Result<String, String> {
    let mut o = String::new();
    write(&mut o, v)?;
    Ok(o)
}

fn write(o: &mut String, v: &Jv) -> Result<(), String> {
    match v {
        Jv::Null => o.push_str("null"),
        Jv::Bool(b) => o.push_str(if *b { "true" } else { "false" }),
        Jv::Int(n) => o.push_str(&n.to_string()),
        Jv::Long(n) => o.push_str(&n.to_string()),
        Jv::Decimal(n) => o.push_str(&n.to_string()),
        Jv::Double(d) => { if d.is_nan() || d.is_infinite() { o.push_str("null") } else { o.push_str(&cw_dotnet::fmt::f64_to_string(*d)) } }
        Jv::Single(f) => { if f.is_nan() || f.is_infinite() { o.push_str("null") } else { o.push_str(&cw_dotnet::fmt::f32_to_string(*f)) } }
        Jv::Str(s) => write_string(o, s)?,
        Jv::Arr(_, items) => {
            o.push('[');
            for (i, x) in items.iter().enumerate() { if i > 0 { o.push(','); } write(o, x)?; }
            o.push(']');
        }
        Jv::Obj(d) => {
            o.push('{');
            for (i, (k, x)) in d.iter().enumerate() { if i > 0 { o.push(','); } write_string(o, k)?; o.push(':'); write(o, x)?; }
            o.push('}');
        }
    }
    Ok(())
}

// ====================================================================== System.Convert on boxed values
/// `Convert.ToInt32(object)`: `double` rounds half to even then range-checks; strings parse with the current culture
/// (invariant here); `bool` is 0/1; null is 0
pub fn convert_to_int32(v: &Jv) -> Result<i32, String> {
    match v {
        Jv::Null => Ok(0),
        Jv::Bool(b) => Ok(*b as i32),
        Jv::Int(n) => Ok(*n),
        Jv::Long(n) => i32::try_from(*n).map_err(|_| "OverflowException".into()),
        Jv::Decimal(n) => i32::try_from(*n).map_err(|_| "OverflowException".into()),
        Jv::Double(d) => round_even_to_i32(*d),
        Jv::Single(f) => round_even_to_i32(*f as f64),
        Jv::Str(s) => parse_int32(s),
        _ => Err("InvalidCastException".into()),
    }
}
fn round_even_to_i32(d: f64) -> Result<i32, String> {
    // Convert.ToInt32(double): `value >= -2147483648.5 && value < 2147483647.5`, then round to even
    if !(d >= -2147483648.5 && d < 2147483647.5) { return Err("OverflowException".into()); }
    let r = d.round_ties_even();
    Ok(r as i32)
}
/// `int.Parse(s)` (NumberStyles.Integer: leading/trailing white space, a sign)
pub fn parse_int32(s: &str) -> Result<i32, String> {
    let t = s.trim_matches(|c: char| matches!(c, '\t' | '\n' | '\x0b' | '\x0c' | '\r' | ' '));
    let (neg, body) = if let Some(r) = t.strip_prefix('-') { (true, r) } else if let Some(r) = t.strip_prefix('+') { (false, r) } else { (false, t) };
    if body.is_empty() || !body.bytes().all(|b| b.is_ascii_digit()) { return Err("FormatException".into()); }
    let v: i128 = body.parse().map_err(|_| "OverflowException".to_string())?;
    let v = if neg { -v } else { v };
    i32::try_from(v).map_err(|_| "OverflowException".into())
}
/// `Convert.ToInt64(object)`
pub fn convert_to_int64(v: &Jv) -> Result<i64, String> {
    match v {
        Jv::Long(n) => Ok(*n),
        Jv::Decimal(n) => i64::try_from(*n).map_err(|_| "OverflowException".into()),
        Jv::Double(d) => { if !(*d >= -9223372036854775808.5 && *d < 9223372036854775807.5) { Err("OverflowException".into()) } else { Ok(d.round_ties_even() as i64) } }
        other => convert_to_int32(other).map(|n| n as i64),
    }
}
/// `Convert.ToSingle(object)`
pub fn convert_to_single(v: &Jv) -> Result<f32, String> {
    match v {
        Jv::Null => Ok(0.0),
        Jv::Bool(b) => Ok(if *b { 1.0 } else { 0.0 }),
        Jv::Int(n) => Ok(*n as f32),
        Jv::Long(n) => Ok(*n as f32),
        Jv::Decimal(n) => Ok(*n as f64 as f32),
        Jv::Double(d) => Ok(*d as f32),
        Jv::Single(f) => Ok(*f),
        Jv::Str(s) => s.trim().parse::<f32>().map_err(|_| "FormatException".into()),
        _ => Err("InvalidCastException".into()),
    }
}
/// `value.ToString()` of a boxed value (`Enum.Parse(type, value.ToString())`)
pub fn to_string(v: &Jv) -> String {
    match v {
        Jv::Null => String::new(),
        Jv::Bool(b) => if *b { "True".into() } else { "False".into() },
        Jv::Int(n) => n.to_string(),
        Jv::Long(n) => n.to_string(),
        Jv::Decimal(n) => n.to_string(),
        Jv::Double(d) => cw_dotnet::fmt::f64_to_string(*d),
        Jv::Single(f) => cw_dotnet::fmt::f32_to_string(*f),
        Jv::Str(s) => s.clone(),
        Jv::Arr(t, _) => format!("{t:?}[]"),
        Jv::Obj(_) => "System.Collections.Generic.Dictionary`2[System.String,System.Object]".into(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn typed_arrays_and_numbers() {
        let v = deserialize(r#"{"a":[1,2],"b":[1,2.5],"c":[],"d":[{"x":1}],"e":12345678901,"f":1.0,"g":["1","2"],"h":[null,1],"i":["a",null]}"#).unwrap();
        let d = v.as_dict().unwrap();
        assert!(matches!(&d["a"], Jv::Arr(ArrT::Int, x) if x.len() == 2));
        assert!(matches!(&d["b"], Jv::Arr(ArrT::Object, _)));
        assert!(matches!(&d["c"], Jv::Arr(ArrT::Object, x) if x.is_empty()));
        assert!(matches!(&d["d"], Jv::Arr(ArrT::Dict, _)));
        assert_eq!(d["e"], Jv::Long(12345678901));
        assert_eq!(d["f"], Jv::Double(1.0));
        assert!(matches!(&d["g"], Jv::Arr(ArrT::Str, _)));
        assert!(matches!(&d["h"], Jv::Arr(ArrT::Object, _)));
        assert!(matches!(&d["i"], Jv::Arr(ArrT::Str, _)));
    }
    #[test]
    fn writer_matches_jsonfx() {
        let mut d = Dict::new();
        d.insert("x".into(), Jv::Double(0.1f32 as f64));
        d.insert("y".into(), Jv::Str("a<b\u{e9}\"".into()));
        d.insert("z".into(), Jv::int_array(&[1, -2]));
        d.insert("w".into(), Jv::Double(1.0));
        assert_eq!(serialize(&Jv::Obj(d)).unwrap(), r#"{"x":0.10000000149011612,"y":"a\u003Cb\u00E9\"","z":[1,-2],"w":1}"#);
        assert!(serialize(&Jv::Str("\u{1F600}".into())).is_err());
    }
    #[test]
    fn convert_semantics() {
        assert_eq!(convert_to_int32(&Jv::Double(2.5)), Ok(2));
        assert_eq!(convert_to_int32(&Jv::Double(3.5)), Ok(4));
        assert_eq!(convert_to_int32(&Jv::Str(" 7 ".into())), Ok(7));
        assert!(convert_to_int32(&Jv::Long(1 << 40)).is_err());
    }
}
