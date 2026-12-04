//! `Port/Net/WireBuffer.cs`: little-endian integers and IEEE floats, `PutUtf8String` = u32 byte length + UTF-8,
//! `PutData` = the raw bytes. Writing appends. Reading moves a cursor; reading past the end gives zeros and stops at the
//! end (StreamPeerBuffer reports an error and returns zeros). `Take`'s `m_Pos + n > m_Len` is evaluated in 32-bit
//! arithmetic like the C#: an `n` that overflows it reaches `new ReadOnlySpan(...)`, which throws.

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum WireError {
    /// `ArgumentOutOfRangeException` from `new ReadOnlySpan<byte>(m_Data, m_Pos, n)` (32-bit overflow in the bounds check)
    OutOfRange,
    /// `OverflowException` / `IOException` of ReadArgs: negative array length, unknown argument tag
    BadData(&'static str),
}

#[derive(Default, Clone, Debug)]
pub struct WireWriter { data: Vec<u8> }

impl WireWriter {
    pub fn new() -> Self { Self::default() }
    pub fn size(&self) -> usize { self.data.len() }
    pub fn clear(&mut self) { self.data.clear(); }
    pub fn written(&self) -> &[u8] { &self.data }
    pub fn to_vec(&self) -> Vec<u8> { self.data.clone() }
    pub fn into_vec(self) -> Vec<u8> { self.data }
    pub fn put_u8(&mut self, v: u8) { self.data.push(v); }
    pub fn put16(&mut self, v: i16) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put_u16(&mut self, v: u16) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put32(&mut self, v: i32) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put64(&mut self, v: i64) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put_float(&mut self, v: f32) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put_double(&mut self, v: f64) { self.data.extend_from_slice(&v.to_le_bytes()); }
    pub fn put_data(&mut self, d: &[u8]) { self.data.extend_from_slice(d); }
    pub fn put_utf8_string(&mut self, s: &str) { self.put32(s.len() as i32); self.data.extend_from_slice(s.as_bytes()); }
}

#[derive(Clone, Debug)]
pub struct WireReader<'a> { data: &'a [u8], pos: i32 }

impl<'a> WireReader<'a> {
    pub fn new(data: &'a [u8]) -> Self { Self { data, pos: 0 } }
    /// a reader over data[offset..]; offset clamped into [0, len]
    pub fn at(data: &'a [u8], offset: i32) -> Self { Self { data, pos: offset.clamp(0, data.len() as i32) } }
    pub fn position(&self) -> usize { self.pos as usize }
    pub fn size(&self) -> usize { self.data.len() }

    fn take(&mut self, n: i32) -> Result<&'a [u8], WireError> {
        let len = self.data.len() as i32;
        // C#: if (n < 0 || m_Pos + n > m_Len) { m_Pos = m_Len; return default; }   (m_Pos + n wraps in int)
        if n < 0 || self.pos.wrapping_add(n) > len { self.pos = len; return Ok(&[]); }
        // (unreachable from the check above: a wrapped sum is negative and passes, then the span constructor throws)
        if self.pos as i64 + n as i64 > len as i64 { return Err(WireError::OutOfRange); }
        let s = &self.data[self.pos as usize..(self.pos + n) as usize];
        self.pos += n;
        Ok(s)
    }
    pub fn get_u8(&mut self) -> u8 { match self.take(1) { Ok(s) if s.len() == 1 => s[0], _ => 0 } }
    pub fn get16(&mut self) -> i16 { match self.take(2) { Ok(s) if s.len() == 2 => i16::from_le_bytes(s.try_into().unwrap()), _ => 0 } }
    pub fn get_u16(&mut self) -> u16 { match self.take(2) { Ok(s) if s.len() == 2 => u16::from_le_bytes(s.try_into().unwrap()), _ => 0 } }
    pub fn get32(&mut self) -> i32 { match self.take(4) { Ok(s) if s.len() == 4 => i32::from_le_bytes(s.try_into().unwrap()), _ => 0 } }
    pub fn get64(&mut self) -> i64 { match self.take(8) { Ok(s) if s.len() == 8 => i64::from_le_bytes(s.try_into().unwrap()), _ => 0 } }
    pub fn get_float(&mut self) -> f32 { match self.take(4) { Ok(s) if s.len() == 4 => f32::from_le_bytes(s.try_into().unwrap()), _ => 0.0 } }
    pub fn get_double(&mut self) -> f64 { match self.take(8) { Ok(s) if s.len() == 8 => f64::from_le_bytes(s.try_into().unwrap()), _ => 0.0 } }
    /// `GetUtf8String`: u32... read as int `n`; invalid UTF-8 becomes U+FFFD (`new UTF8Encoding(false, false)`)
    pub fn get_utf8_string(&mut self) -> Result<String, WireError> {
        let n = self.get32();
        let s = self.take(n)?;
        Ok(if s.is_empty() { String::new() } else { String::from_utf8_lossy(s).into_owned() })
    }
    pub fn get_data(&mut self, n: i32) -> Result<Vec<u8>, WireError> { Ok(self.take(n)?.to_vec()) }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn round_trip_and_past_end() {
        let mut w = WireWriter::new();
        w.put_u8(7); w.put16(-2); w.put_u16(65535); w.put32(-5); w.put64(1 << 40); w.put_float(1.5); w.put_double(-2.25); w.put_utf8_string("héllo");
        assert_eq!(&w.written()[..1], &[7]);
        let mut r = WireReader::new(w.written());
        assert_eq!((r.get_u8(), r.get16(), r.get_u16(), r.get32(), r.get64(), r.get_float(), r.get_double()), (7, -2, 65535, -5, 1 << 40, 1.5, -2.25));
        assert_eq!(r.get_utf8_string().unwrap(), "héllo");
        assert_eq!(r.get32(), 0); // past the end: zeros
        assert_eq!(r.position(), w.size());
    }
    #[test]
    fn partial_read_stops_at_end() {
        let mut r = WireReader::new(&[1, 2, 3]);
        assert_eq!(r.get32(), 0);
        assert_eq!(r.position(), 3);
    }
    #[test]
    fn string_length_overflow_throws_negative_is_empty() {
        let mut w = WireWriter::new(); w.put32(-1);
        assert_eq!(WireReader::new(w.written()).get_utf8_string().unwrap(), "");
        let mut r = WireReader::at(&[0, 0, 0, 0, 0x7f, 0xff, 0xff, 0xff, 1], 4);
        // n = i32::MAX, pos = 8: pos + n wraps negative: passes the check, the span constructor throws
        let mut w = WireWriter::new(); w.put_u8(0); w.put32(i32::MAX);
        let mut r2 = WireReader::at(w.written(), 1);
        assert_eq!(r2.get_utf8_string(), Err(WireError::OutOfRange));
        let _ = &mut r;
    }
}
