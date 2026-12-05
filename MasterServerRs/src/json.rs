//! JSON written the way the C# server (System.Text.Json) writes it, so the files and answers are byte-identical:
//! - strings escaped like JavaScriptEncoder.Default: `"` -> \u0022, `& ' + < > \`` and every non-ASCII char (and DEL) as
//!   \uXXXX (uppercase hex, UTF-16 surrogate pairs), \b \t \n \f \r short, other controls \u00XX, `\` -> \\;
//! - numbers as parsed (serde_json `arbitrary_precision` keeps their text, as JsonNode does);
//! - compact (`ToJsonString()`) or indented with 2 spaces (`WriteIndented`), `{}` / `[]` when empty.
use serde::Serialize;
use serde_json::ser::{CharEscape, Formatter};
use serde_json::{Map, Value};
use std::io::{self, Write};

pub type Obj = Map<String, Value>;

pub struct Stj {
	pretty: bool,
	level: usize,
	has_value: bool,
}

fn hex4(w: &mut (impl Write + ?Sized), u: u16) -> io::Result<()> {
	write!(w, "\\u{:04X}", u)
}

impl Stj {
	fn indent<W: Write + ?Sized>(&self, w: &mut W) -> io::Result<()> {
		for _ in 0..self.level {
			w.write_all(b"  ")?;
		}
		Ok(())
	}
}

impl Formatter for Stj {
	fn write_string_fragment<W: Write + ?Sized>(&mut self, w: &mut W, fragment: &str) -> io::Result<()> {
		let bytes = fragment.as_bytes();
		let mut start = 0;
		for (i, c) in fragment.char_indices() {
			let esc = matches!(c, '&' | '\'' | '+' | '<' | '>' | '`') || c as u32 >= 0x7F;
			if !esc {
				continue;
			}
			w.write_all(&bytes[start..i])?;
			let mut buf = [0u16; 2];
			for u in c.encode_utf16(&mut buf) {
				hex4(w, *u)?;
			}
			start = i + c.len_utf8();
		}
		w.write_all(&bytes[start..])
	}

	fn write_char_escape<W: Write + ?Sized>(&mut self, w: &mut W, e: CharEscape) -> io::Result<()> {
		match e {
			CharEscape::Quote => w.write_all(b"\\u0022"),
			CharEscape::ReverseSolidus => w.write_all(b"\\\\"),
			CharEscape::Solidus => w.write_all(b"/"),
			CharEscape::Backspace => w.write_all(b"\\b"),
			CharEscape::FormFeed => w.write_all(b"\\f"),
			CharEscape::LineFeed => w.write_all(b"\\n"),
			CharEscape::CarriageReturn => w.write_all(b"\\r"),
			CharEscape::Tab => w.write_all(b"\\t"),
			CharEscape::AsciiControl(b) => hex4(w, b as u16),
		}
	}

	// indented layout (serde_json's PrettyFormatter, 2 spaces), only when `pretty`
	fn begin_array<W: Write + ?Sized>(&mut self, w: &mut W) -> io::Result<()> {
		self.level += 1;
		self.has_value = false;
		w.write_all(b"[")
	}
	fn end_array<W: Write + ?Sized>(&mut self, w: &mut W) -> io::Result<()> {
		self.level -= 1;
		if self.pretty && self.has_value {
			w.write_all(b"\n")?;
			self.indent(w)?;
		}
		w.write_all(b"]")
	}
	fn begin_array_value<W: Write + ?Sized>(&mut self, w: &mut W, first: bool) -> io::Result<()> {
		if !first {
			w.write_all(b",")?;
		}
		if self.pretty {
			w.write_all(b"\n")?;
			self.indent(w)?;
		}
		Ok(())
	}
	fn end_array_value<W: Write + ?Sized>(&mut self, _w: &mut W) -> io::Result<()> {
		self.has_value = true;
		Ok(())
	}
	fn begin_object<W: Write + ?Sized>(&mut self, w: &mut W) -> io::Result<()> {
		self.level += 1;
		self.has_value = false;
		w.write_all(b"{")
	}
	fn end_object<W: Write + ?Sized>(&mut self, w: &mut W) -> io::Result<()> {
		self.level -= 1;
		if self.pretty && self.has_value {
			w.write_all(b"\n")?;
			self.indent(w)?;
		}
		w.write_all(b"}")
	}
	fn begin_object_key<W: Write + ?Sized>(&mut self, w: &mut W, first: bool) -> io::Result<()> {
		if !first {
			w.write_all(b",")?;
		}
		if self.pretty {
			w.write_all(b"\n")?;
			self.indent(w)?;
		}
		Ok(())
	}
	fn begin_object_value<W: Write + ?Sized>(&mut self, w: &mut W) -> io::Result<()> {
		w.write_all(if self.pretty { b": " } else { b":" })
	}
	fn end_object_value<W: Write + ?Sized>(&mut self, _w: &mut W) -> io::Result<()> {
		self.has_value = true;
		Ok(())
	}
}

fn write<T: Serialize + ?Sized>(v: &T, pretty: bool) -> String {
	let mut out = Vec::new();
	let mut ser = serde_json::Serializer::with_formatter(&mut out, Stj { pretty, level: 0, has_value: false });
	v.serialize(&mut ser).expect("JSON serialization");
	String::from_utf8(out).expect("JSON is UTF-8")
}

/// JsonNode.ToJsonString()
pub fn compact<T: Serialize + ?Sized>(v: &T) -> String {
	write(v, false)
}

/// JsonSerializer with WriteIndented = true
pub fn pretty<T: Serialize + ?Sized>(v: &T) -> String {
	write(v, true)
}

/// JsonNode.Parse(text); None on a JSON error
pub fn parse(text: &str) -> Option<Value> {
	serde_json::from_str(text).ok()
}

/// JsonNode.Parse(text) as JsonObject
pub fn parse_obj(text: &str) -> Option<Obj> {
	match parse(text)? {
		Value::Object(o) => Some(o),
		_ => None,
	}
}

/// node?.ToString() for a value read out of a request or profile: strings unquoted, numbers as written, bools
/// lowercase; None for a missing key or JSON null (C#: `?.ToString() ?? ""` then gives "")
pub fn text(v: Option<&Value>) -> Option<String> {
	match v? {
		Value::Null => None,
		Value::String(s) => Some(s.clone()),
		Value::Number(n) => Some(n.to_string()),
		Value::Bool(b) => Some(if *b { "true" } else { "false" }.into()),
		other => Some(pretty(other)),
	}
}

/// `node is JsonValue v && v.TryGetValue(out int i)`: a JSON number that is an Int32
pub fn int32(v: Option<&Value>) -> Option<i32> {
	match v? {
		Value::Number(n) => n.as_i64().and_then(|i| i32::try_from(i).ok()),
		_ => None,
	}
}

/// GameData.Num: the value's text (quotes trimmed) as a double; "true" = 1; anything else 0
pub fn num(v: Option<&Value>) -> f64 {
	let t = match v {
		Some(Value::Number(n)) => n.to_string(),
		Some(Value::String(s)) => s.clone(),
		Some(Value::Bool(true)) => return 1.0,
		_ => return 0.0,
	};
	let t = t.trim();
	if t == "true" {
		return 1.0;
	}
	t.parse::<f64>().unwrap_or(0.0)
}

/// a number value with this exact text (an integer the server computes)
pub fn int(i: i64) -> Value {
	Value::Number(i.into())
}

/// a double as System.Text.Json writes it (shortest round-trip text)
pub fn float(d: f64) -> Value {
	if !d.is_finite() {
		return Value::Null;
	}
	serde_json::from_str::<serde_json::Number>(&format!("{d}")).map(Value::Number).unwrap_or(Value::Null)
}

/// a float (C# `float`) as System.Text.Json writes it
pub fn float32(f: f32) -> Value {
	if !f.is_finite() {
		return Value::Null;
	}
	serde_json::from_str::<serde_json::Number>(&format!("{f}")).map(Value::Number).unwrap_or(Value::Null)
}

/// (int)GameData.Num(v), kept wide for the arithmetic
pub fn int_of(v: Option<&Value>) -> i64 {
	num(v) as i32 as i64
}

/// Rules/Clans `I(n, k)`: (int)Num(n?[k]), 0 when missing
pub fn field(n: Option<&Value>, k: &str) -> i64 {
	int_of(n.and_then(|n| n.get(k)))
}

/// `node?["unlocked"]?.GetValue<bool>() == true`
pub fn is_true(n: Option<&Value>, k: &str) -> bool {
	n.and_then(|n| n.get(k)) == Some(&Value::Bool(true))
}

/// remove keeping the order of the others (JsonObject.Remove; serde_json's `remove` would swap)
pub fn remove(o: &mut Obj, key: &str) -> Option<Value> {
	o.shift_remove(key)
}

#[cfg(test)]
mod tests {
	use super::*;

	#[test]
	fn escapes_like_system_text_json() {
		let mut s = String::new();
		for c in 0u32..0x100 {
			s.push(char::from_u32(c).unwrap());
		}
		s.push_str("\u{E9}\u{20AC}\u{1F600}\u{2028}\u{FFFD}");
		let mut o = Obj::new();
		o.insert("s".into(), Value::String(s));
		// the output of the C# probe (README.md: JSON)
		let want = r##"{"s":"\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\t\n\u000B\f\r\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F !\u0022#$%\u0026\u0027()*\u002B,-./0123456789:;\u003C=\u003E?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_\u0060abcdefghijklmnopqrstuvwxyz{|}~\u007F\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F\u00A0\u00A1\u00A2\u00A3\u00A4\u00A5\u00A6\u00A7\u00A8\u00A9\u00AA\u00AB\u00AC\u00AD\u00AE\u00AF\u00B0\u00B1\u00B2\u00B3\u00B4\u00B5\u00B6\u00B7\u00B8\u00B9\u00BA\u00BB\u00BC\u00BD\u00BE\u00BF\u00C0\u00C1\u00C2\u00C3\u00C4\u00C5\u00C6\u00C7\u00C8\u00C9\u00CA\u00CB\u00CC\u00CD\u00CE\u00CF\u00D0\u00D1\u00D2\u00D3\u00D4\u00D5\u00D6\u00D7\u00D8\u00D9\u00DA\u00DB\u00DC\u00DD\u00DE\u00DF\u00E0\u00E1\u00E2\u00E3\u00E4\u00E5\u00E6\u00E7\u00E8\u00E9\u00EA\u00EB\u00EC\u00ED\u00EE\u00EF\u00F0\u00F1\u00F2\u00F3\u00F4\u00F5\u00F6\u00F7\u00F8\u00F9\u00FA\u00FB\u00FC\u00FD\u00FE\u00FF\u00E9\u20AC\uD83D\uDE00\u2028\uFFFD"}"##;
		assert_eq!(compact(&o), want);
	}

	#[test]
	fn numbers_and_layout() {
		let v = parse(r#"{"a":1.50,"b":1e+5,"c":-0,"d":"x\u00e9\/","e":[ ],"f":{ }}"#).unwrap();
		assert_eq!(compact(&v), r#"{"a":1.50,"b":1e+5,"c":-0,"d":"x\u00E9/","e":[],"f":{}}"#);
		let v = parse(r#"{"a":"2026-12-04T01:02:03Z","c":null,"d":{},"e":[],"f":[1]}"#).unwrap();
		assert_eq!(pretty(&v), "{\n  \"a\": \"2026-12-04T01:02:03Z\",\n  \"c\": null,\n  \"d\": {},\n  \"e\": [],\n  \"f\": [\n    1\n  ]\n}");
	}
}
