//! `eNetworkStream` (Game/Assembly-CSharp/eNetworkStream.cs) over the ENet `NetStream` (Port/Net/GameNet.cs), i.e. the
//! `WireBuffer` layout: bool = u8, char = u16, short = i16, int = i32, float = f32, Vector3 = 3 floats, Quaternion = 4
//! floats, all little-endian. One type serves both directions like the C# (`isWriting` / `isReading`): each `ser_*`
//! method writes the value when writing and overwrites it when reading.
//!
//! Not ported (outside the ENet path / server): the RakNet `RakBits` stream, `WireSpace` mirroring (`SerializePos` is
//! plain `Serialize(ref Vector3)` here, `WireMirror` is false), and the virtual players' `ListStream`.
use crate::buffer::{WireError, WireReader, WireWriter};
use cw_math::{Quaternion, Vector3};

/// `UpdateType` (Game/Assembly-CSharp/UpdateType.cs), a flags enum
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(i32)]
pub enum UpdateType {
    NoUpdate = 1,
    FullUpdate = 2,
    Update = 4,
    OneSecondUpdate = 8,
    TwoSecondUpdate = 0x10,
    FiveSecondUpdate = 0x20,
    TenSecondUpdate = 0x40,
}

/// `cwNetworkSerializable` (cwNetworkSerializable.cs). `&mut self` on both because the C# bodies update cached fields.
pub trait CwNetworkSerializable {
    fn serialize(&mut self, stream: &mut ENetworkStream) -> Result<(), WireError>;
    fn deserialize(&mut self, stream: &mut ENetworkStream) -> Result<(), WireError>;
}

/// `BoolToInt` (Game/Assembly-CSharp/BoolToInt.cs)
#[derive(Clone, Copy, Debug)]
pub struct BoolToInt { pub compressed: i32, size: u8, index: u8 }

impl BoolToInt {
    /// `BoolToInt(byte count)`: `index = count`, `size = 32`
    pub fn new(count: u8) -> Self { Self { compressed: 0, size: 32, index: count } }
    pub fn count(&self) -> i32 { self.index as i32 }
    pub fn is_full(&self) -> bool { self.index >= self.size }
    /// `BoolToInt.Push` (`index >= 0` always holds for a byte)
    pub fn push(&mut self, b: bool) -> bool {
        if self.index < self.size {
            // C#: `(b ? 1 : 0) << (int)index` (shift count masked to 5 bits; index < 32 here)
            self.compressed |= (b as i32).wrapping_shl(self.index as u32);
            self.index += 1;
            true
        } else { false }
    }
    /// `BoolToInt.Pop`
    pub fn pop(&mut self) -> bool {
        if self.index <= self.size && self.index > 0 {
            let bit = 1i32.wrapping_shl(self.index as u32 - 1);
            let result = (self.compressed & bit) != 0;
            self.compressed ^= bit;
            self.index -= 1;
            result
        } else { false }
    }
}

enum Io<'a> { Write(WireWriter), Read(WireReader<'a>) }

pub struct ENetworkStream<'a> {
    io: Io<'a>,
    pub half_ping: f32,
    /// `ID` (default `IDUtil.NoID` = -1)
    pub id: i32,
    update: i32,
}

/// the largest string / array a reader will allocate for (the C# would run out of memory long before this)
const MAX_ALLOC: i32 = 1 << 24;

impl<'a> ENetworkStream<'a> {
    /// `eNetworkStream(NetStream, double)` / `eNetworkStream(UpdateType, NetStream, double)` for a writing stream:
    /// `Serialize(ref update)` writes the update flags as an int (the one-argument form uses the field default `NoUpdate`).
    pub fn new_writer(update: UpdateType) -> ENetworkStream<'static> {
        let mut s = ENetworkStream { io: Io::Write(WireWriter::new()), half_ping: 0.0, id: -1, update: update as i32 };
        let mut u = s.update;
        s.ser_int(&mut u);
        s
    }
    /// `new_writer` with the raw `UpdateType` bits of a player's `update` field
    pub fn new_writer_raw(update: i32) -> ENetworkStream<'static> {
        let mut s = ENetworkStream { io: Io::Write(WireWriter::new()), half_ping: 0.0, id: -1, update };
        let mut u = s.update;
        s.ser_int(&mut u);
        s
    }
    /// the same constructors for a reading stream: `halfPing = (float)(GameNet.Time - timestamp)`, then the update flags
    /// are read from the stream (overwriting any passed `UpdateType`).
    pub fn new_reader(reader: WireReader<'a>, game_time: f64, timestamp: f64) -> Self {
        let mut s = ENetworkStream { io: Io::Read(reader), half_ping: (game_time - timestamp) as f32, id: -1, update: 1 };
        let mut u = 0;
        s.ser_int(&mut u);
        s.update = u;
        s
    }
    /// bytes written so far (the `NetStream.buf.Written` that `SendState` appends to the state header)
    pub fn written(&self) -> &[u8] { match &self.io { Io::Write(w) => w.written(), Io::Read(_) => &[] } }
    pub fn into_written(self) -> Vec<u8> { match self.io { Io::Write(w) => w.into_vec(), Io::Read(_) => Vec::new() } }
    pub fn update(&self) -> i32 { self.update }

    /// `RemainingInts`: `bitStream.RemainingBits / 32` with `RemainingBits = (buf.Size - buf.Position) * 8`
    pub fn remaining_ints(&self) -> i32 {
        match &self.io {
            Io::Read(r) => ((r.size() as i32 - r.position() as i32).wrapping_mul(8)) / 32,
            Io::Write(_) => 0, // a writing buffer has Position == Size: nothing left to read
        }
    }
    pub fn is_reading(&self) -> bool { matches!(self.io, Io::Read(_)) }
    pub fn is_writing(&self) -> bool { !self.is_reading() }
    /// `isFullUpdate => BIT.AND((int)update, 2)`
    pub fn is_full_update(&self) -> bool { (self.update & 2) != 0 }
    /// `isNoUpdate => BIT.AND((int)update, 1)`
    pub fn is_no_update(&self) -> bool { (self.update & 1) != 0 }
    /// `BIT.AND((int)this.update, (int)update)`: the gate of every `Serialize(UpdateType, ref ...)` overload
    pub fn gate(&self, update: UpdateType) -> bool { (self.update & update as i32) != 0 }

    // ---- NetStream primitives
    /// `NetStream.Serialize(ref bool)`
    pub fn ser_bool(&mut self, v: &mut bool) {
        match &mut self.io { Io::Write(w) => w.put_u8(*v as u8), Io::Read(r) => *v = r.get_u8() != 0 }
    }
    /// `Serialize(ref char)`: u16
    pub fn ser_char(&mut self, v: &mut u16) {
        match &mut self.io { Io::Write(w) => w.put_u16(*v), Io::Read(r) => *v = r.get_u16() }
    }
    pub fn ser_short(&mut self, v: &mut i16) {
        match &mut self.io { Io::Write(w) => w.put16(*v), Io::Read(r) => *v = r.get16() }
    }
    pub fn ser_int(&mut self, v: &mut i32) {
        match &mut self.io { Io::Write(w) => w.put32(*v), Io::Read(r) => *v = r.get32() }
    }
    pub fn ser_float(&mut self, v: &mut f32) {
        match &mut self.io { Io::Write(w) => w.put_float(*v), Io::Read(r) => *v = r.get_float() }
    }
    /// `eNetworkStream.Serialize(ref ObscuredInt)`: the plain int on the wire (the ObscuredInt only hides it in memory)
    pub fn ser_obscured_int(&mut self, v: &mut i32) { self.ser_int(v) }
    /// `Serialize<T>(ref T) where T : struct, IConvertible` for an enum: written and read as an int
    pub fn ser_enum(&mut self, v: &mut i32) { self.ser_int(v) }
    /// `NetStream.Serialize(ref Vector3)`: x, y, z
    pub fn ser_vector3(&mut self, v: &mut Vector3) {
        let (mut x, mut y, mut z) = (v.x, v.y, v.z);
        self.ser_float(&mut x); self.ser_float(&mut y); self.ser_float(&mut z);
        if self.is_reading() { *v = Vector3::new(x, y, z); }
    }
    /// `NetStream.Serialize(ref Quaternion)`: x, y, z, w
    pub fn ser_quaternion(&mut self, v: &mut Quaternion) {
        let (mut x, mut y, mut z, mut w) = (v.x, v.y, v.z, v.w);
        self.ser_float(&mut x); self.ser_float(&mut y); self.ser_float(&mut z); self.ser_float(&mut w);
        if self.is_reading() { *v = Quaternion::new(x, y, z, w); }
    }
    /// `eNetworkStream.SerializePos`: without `WireSpace` (`WireMirror` false) it is `Serialize(ref Vector3)`
    pub fn serialize_pos(&mut self, v: &mut Vector3) { self.ser_vector3(v) }

    /// `Serialize(ref string)`: the UTF-16LE bytes of the string, as an int byte count then each BYTE as a u16 char;
    /// reading decodes UTF-16LE (an odd trailing byte becomes U+FFFD) and then `Uri.UnescapeDataString`.
    /// Writing does not escape. A negative count is `new byte[n]` -> OverflowException.
    pub fn ser_string(&mut self, v: &mut String) -> Result<(), WireError> {
        if self.is_writing() {
            let bytes: Vec<u8> = v.encode_utf16().flat_map(|u| u.to_le_bytes()).collect();
            let mut n = bytes.len() as i32;
            self.ser_int(&mut n);
            for b in bytes { let mut c = b as u16; self.ser_char(&mut c); }
            return Ok(());
        }
        let mut n = 0;
        self.ser_int(&mut n);
        if n < 0 { return Err(WireError::BadData("negative string length")); }
        if n > MAX_ALLOC { return Err(WireError::BadData("string too long")); }
        let mut array = Vec::with_capacity(n as usize);
        for _ in 0..n { let mut c = b' ' as u16; self.ser_char(&mut c); array.push(c as u8); }
        *v = uri_unescape_data_string(&decode_utf16le_lossy(&array));
        Ok(())
    }

    // ---- UpdateType-gated overloads: `if (!BIT.AND((int)this.update, (int)update)) return;`
    pub fn ser_bool_u(&mut self, u: UpdateType, v: &mut bool) { if self.gate(u) { self.ser_bool(v) } }
    pub fn ser_char_u(&mut self, u: UpdateType, v: &mut u16) { if self.gate(u) { self.ser_char(v) } }
    pub fn ser_short_u(&mut self, u: UpdateType, v: &mut i16) { if self.gate(u) { self.ser_short(v) } }
    pub fn ser_int_u(&mut self, u: UpdateType, v: &mut i32) { if self.gate(u) { self.ser_int(v) } }
    pub fn ser_float_u(&mut self, u: UpdateType, v: &mut f32) { if self.gate(u) { self.ser_float(v) } }
    pub fn ser_obscured_int_u(&mut self, u: UpdateType, v: &mut i32) { if self.gate(u) { self.ser_int(v) } }
    pub fn ser_enum_u(&mut self, u: UpdateType, v: &mut i32) { if self.gate(u) { self.ser_int(v) } }
    pub fn ser_vector3_u(&mut self, u: UpdateType, v: &mut Vector3) { if self.gate(u) { self.ser_vector3(v) } }
    pub fn ser_quaternion_u(&mut self, u: UpdateType, v: &mut Quaternion) { if self.gate(u) { self.ser_quaternion(v) } }
    pub fn ser_string_u(&mut self, u: UpdateType, v: &mut String) -> Result<(), WireError> {
        if self.gate(u) { self.ser_string(v) } else { Ok(()) }
    }

    /// `Serialize<T>(ref T[]) where T : cwNetworkSerializable`: a short count, then each element
    pub fn ser_array<T: CwNetworkSerializable + Default>(&mut self, v: &mut Vec<T>) -> Result<(), WireError> {
        if self.is_writing() {
            let mut n = v.len() as i16;
            self.ser_short(&mut n);
            for i in 0..n.max(0) as usize { v[i].serialize(self)?; }
            return Ok(());
        }
        let mut n = 0i16;
        self.ser_short(&mut n);
        if n < 0 { return Err(WireError::BadData("negative array length")); }
        if v.len() != n as usize { *v = (0..n).map(|_| T::default()).collect(); }
        for e in v.iter_mut() { e.deserialize(self)?; }
        Ok(())
    }
    /// `Serialize<T>(UpdateType, ref T[])`: gated; an int count (the C# passes the `update` through `Serialize(update, ref int)`)
    pub fn ser_array_u<T: CwNetworkSerializable + Default>(&mut self, u: UpdateType, v: &mut Vec<T>) -> Result<(), WireError> {
        if !self.gate(u) { return Ok(()); }
        if self.is_writing() {
            let mut n = v.len() as i32;
            self.ser_int_u(u, &mut n);
            for e in v.iter_mut() { e.serialize(self)?; }
            return Ok(());
        }
        let mut n = 0;
        self.ser_int_u(u, &mut n);
        if n < 0 { return Err(WireError::BadData("negative array length")); }
        if n > MAX_ALLOC { return Err(WireError::BadData("array too long")); }
        if v.len() != n as usize { *v = (0..n).map(|_| T::default()).collect(); }
        for e in v.iter_mut() { e.deserialize(self)?; }
        Ok(())
    }
    /// `Serialize(UpdateType, ref bool[])`: gated; an int count, then each bool as a u8 (reading allocates a new array)
    pub fn ser_bool_array_u(&mut self, u: UpdateType, v: &mut Vec<bool>) -> Result<(), WireError> {
        if !self.gate(u) { return Ok(()); }
        if self.is_writing() {
            let mut n = v.len() as i32;
            self.ser_int_u(u, &mut n);
            for e in v.iter_mut() { self.ser_bool(e); }
            return Ok(());
        }
        let mut n = 0;
        self.ser_int_u(u, &mut n);
        if n < 0 { return Err(WireError::BadData("negative array length")); }
        if n > MAX_ALLOC { return Err(WireError::BadData("array too long")); }
        *v = vec![false; n as usize];
        for e in v.iter_mut() { self.ser_bool(e); }
        Ok(())
    }
}

/// `Encoding.Unicode.GetString`: UTF-16LE, invalid data (lone surrogates, an odd trailing byte) -> U+FFFD
fn decode_utf16le_lossy(b: &[u8]) -> String {
    let units: Vec<u16> = b.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect();
    let mut s = String::from_utf16_lossy(&units);
    if b.len() % 2 == 1 { s.push('\u{FFFD}'); }
    s
}

fn hex(c: u8) -> Option<u8> { (c as char).to_digit(16).map(|d| d as u8) }

/// `Uri.UnescapeDataString` (used by `WebRequest.UnEscapeURL`): `%XX` runs are decoded as UTF-8; a byte sequence that is
/// not valid UTF-8 stays escaped as written. TODO(oracle): compare with the .NET result on odd inputs.
pub fn uri_unescape_data_string(s: &str) -> String {
    let b = s.as_bytes();
    let mut out = String::with_capacity(s.len());
    let mut i = 0;
    while i < b.len() {
        if b[i] == b'%' && i + 2 < b.len() && hex(b[i + 1]).is_some() && hex(b[i + 2]).is_some() {
            let start = i;
            let mut bytes = Vec::new();
            while i + 2 < b.len() && b[i] == b'%' && hex(b[i + 1]).is_some() && hex(b[i + 2]).is_some() {
                bytes.push(hex(b[i + 1]).unwrap_or(0) * 16 + hex(b[i + 2]).unwrap_or(0));
                i += 3;
            }
            let mut pos = 0;
            while pos < bytes.len() {
                match std::str::from_utf8(&bytes[pos..]) {
                    Ok(t) => { out.push_str(t); pos = bytes.len(); }
                    Err(e) => {
                        let good = e.valid_up_to();
                        if good > 0 { out.push_str(std::str::from_utf8(&bytes[pos..pos + good]).unwrap_or("")); pos += good; }
                        else {
                            // the invalid byte stays as its original %XX text
                            let at = start + pos * 3;
                            out.push_str(&s[at..at + 3]);
                            pos += 1;
                        }
                    }
                }
            }
        } else {
            let ch_len = s[i..].chars().next().map(|c| c.len_utf8()).unwrap_or(1);
            out.push_str(&s[i..i + ch_len]);
            i += ch_len;
        }
    }
    out
}
