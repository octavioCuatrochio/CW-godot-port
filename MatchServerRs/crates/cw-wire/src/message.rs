//! The GameNet message layer (`Port/Net/GameNet.cs`: `Handle`, `SendRpc`, `SendState`, `WriteArgs`/`ReadArgs`,
//! `WriteViewId`/`ReadViewId`). Message types: Welcome=1 (server clock as a double), Rpc=2, State=3, Kick=4.
use crate::buffer::{WireError, WireReader, WireWriter};
use cw_math::{Quaternion, Vector3};

pub const MSG_WELCOME: u8 = 1;
pub const MSG_RPC: u8 = 2;
pub const MSG_STATE: u8 = 3;
pub const MSG_KICK: u8 = 4;

/// `NetViewId` (Port/Engine/Network.cs): id, owner, scene flag. Wire: i32, i32, u8.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash, Default)]
pub struct NetViewId { pub id: i32, pub owner: i32, pub scene: bool }

/// `GameNet.ServerId` = `MultiplayerPeer.TargetPeerServer` (1)
pub const SERVER_ID: i32 = 1;
/// `GameNet.Norm`: player 0 is the server (id 1)
pub fn norm(p: i32) -> i32 { if p == 0 { SERVER_ID } else { p } }

impl NetViewId {
    /// `NetViewId.Owner` (Port/Net/GameNet.cs): `GameNet.Norm(owner)`
    pub fn owner_norm(&self) -> i32 { norm(self.owner) }
    /// `NetViewId.operator ==` (GameNet.cs): `a.id == b.id && (a.id == 0 || (a.Owner == b.Owner && a.scene == b.scene))`
    pub fn net_eq(&self, o: &NetViewId) -> bool {
        self.id == o.id && (self.id == 0 || (self.owner_norm() == o.owner_norm() && self.scene == o.scene))
    }
    pub fn write(&self, w: &mut WireWriter) { w.put32(self.id); w.put32(self.owner); w.put_u8(self.scene as u8); }
    pub fn read(r: &mut WireReader) -> Self { let id = r.get32(); let owner = r.get32(); let scene = r.get_u8() != 0; Self { id, owner, scene } }
}

/// A network argument (tags 0..15 of `WriteArgs`)
#[derive(Clone, Debug, PartialEq)]
pub enum Arg {
    Null,                // 0
    Bool(bool),          // 1
    Int(i32),            // 2
    Float(f32),          // 3
    Str(String),         // 4
    Vec3(Vector3),       // 5
    Quat(Quaternion),    // 6
    View(NetViewId),     // 7
    Bytes(Vec<u8>),      // 9
    Short(i16),          // 10
    Char(u16),           // 11
    Double(f64),         // 12
    Long(i64),           // 13
    MessageInfo,         // 14: filled in by the receiver
    Ints(Vec<i32>),      // 15: ClientNetPlayer SendAdditionalData
}

impl Arg {
    pub fn write(&self, w: &mut WireWriter) {
        match self {
            Arg::Null => w.put_u8(0),
            Arg::Bool(b) => { w.put_u8(1); w.put_u8(*b as u8); }
            Arg::Int(i) => { w.put_u8(2); w.put32(*i); }
            Arg::Float(f) => { w.put_u8(3); w.put_float(*f); }
            Arg::Str(s) => { w.put_u8(4); w.put_utf8_string(s); }
            Arg::Vec3(v) => { w.put_u8(5); w.put_float(v.x); w.put_float(v.y); w.put_float(v.z); }
            Arg::Quat(q) => { w.put_u8(6); w.put_float(q.x); w.put_float(q.y); w.put_float(q.z); w.put_float(q.w); }
            Arg::View(id) => { w.put_u8(7); id.write(w); }
            Arg::Bytes(b) => { w.put_u8(9); w.put32(b.len() as i32); w.put_data(b); }
            Arg::Short(s) => { w.put_u8(10); w.put16(*s); }
            Arg::Char(c) => { w.put_u8(11); w.put_u16(*c); }
            Arg::Double(d) => { w.put_u8(12); w.put_double(*d); }
            Arg::Long(l) => { w.put_u8(13); w.put64(*l); }
            Arg::MessageInfo => w.put_u8(14),
            Arg::Ints(v) => { w.put_u8(15); w.put32(v.len() as i32); for x in v { w.put32(*x); } }
        }
    }
}

/// `WriteArgs`
pub fn write_args(w: &mut WireWriter, args: &[Arg]) {
    w.put32(args.len() as i32);
    for a in args { a.write(w); }
}

/// `ReadArgs`. A negative count / array length throws in the C# (`new object[n]`), an unknown tag throws IOException.
pub fn read_args(r: &mut WireReader) -> Result<Vec<Arg>, WireError> {
    let n = r.get32();
    if n < 0 { return Err(WireError::BadData("negative argument count")); }
    // the C# allocates `new object[n]` up front; n comes from the wire, so cap the pre-allocation only
    let mut a = Vec::with_capacity((n as usize).min(1024));
    for _ in 0..n {
        let t = r.get_u8();
        a.push(match t {
            0 => Arg::Null,
            1 => Arg::Bool(r.get_u8() != 0),
            2 => Arg::Int(r.get32()),
            3 => Arg::Float(r.get_float()),
            4 => Arg::Str(r.get_utf8_string()?),
            5 => { let x = r.get_float(); let y = r.get_float(); let z = r.get_float(); Arg::Vec3(Vector3::new(x, y, z)) }
            6 => { let x = r.get_float(); let y = r.get_float(); let z = r.get_float(); let w = r.get_float(); Arg::Quat(Quaternion::new(x, y, z, w)) }
            7 => Arg::View(NetViewId::read(r)),
            9 => { let n = r.get32(); Arg::Bytes(r.get_data(n)?) }
            10 => Arg::Short(r.get16()),
            11 => Arg::Char(r.get_u16()),
            12 => Arg::Double(r.get_double()),
            13 => Arg::Long(r.get64()),
            14 => Arg::MessageInfo,
            15 => {
                let n = r.get32();
                if n < 0 { return Err(WireError::BadData("negative int[] length")); }
                let mut v = Vec::with_capacity((n as usize).min(1024));
                for _ in 0..n { v.push(r.get32()); }
                Arg::Ints(v)
            }
            _ => return Err(WireError::BadData("bad arg type")),
        });
    }
    Ok(a)
}

/// One GameNet packet (the payload of a `NetReliable` / `NetUnreliable` RPC)
#[derive(Clone, Debug, PartialEq)]
pub enum Message {
    /// `MsgWelcome`: the server's clock (`GameNet.Clock`, seconds as a double)
    Welcome { clock: f64 },
    /// `MsgRpc`: sender, target, view, method name, sender's `GameNet.Time`, arguments
    Rpc { sender: i32, target: i32, view: NetViewId, name: String, time: f64, args: Vec<Arg> },
    /// `MsgState`: sender, view, time, reliable flag, and the payload (the NetStream bytes starting at `payloadAt`)
    State { sender: i32, view: NetViewId, time: f64, reliable: bool, payload: Vec<u8> },
    /// `MsgKick`
    Kick,
    /// any other first byte: `Handle`'s switch ignores it (an empty packet reads as 0)
    Unknown(u8),
}

impl Message {
    pub fn encode(&self) -> Vec<u8> {
        let mut w = WireWriter::new();
        match self {
            Message::Welcome { clock } => { w.put_u8(MSG_WELCOME); w.put_double(*clock); }
            Message::Rpc { sender, target, view, name, time, args } => {
                w.put_u8(MSG_RPC); w.put32(*sender); w.put32(*target); view.write(&mut w);
                w.put_utf8_string(name); w.put_double(*time); write_args(&mut w, args);
            }
            Message::State { sender, view, time, reliable, payload } => {
                w.put_u8(MSG_STATE); w.put32(*sender); view.write(&mut w); w.put_double(*time); w.put_u8(*reliable as u8); w.put_data(payload);
            }
            Message::Kick => w.put_u8(MSG_KICK),
            Message::Unknown(t) => w.put_u8(*t),
        }
        w.into_vec()
    }

    /// `GameNet.Handle`'s reads (the routing rules live in cw-net)
    pub fn decode(data: &[u8]) -> Result<Message, WireError> {
        let mut r = WireReader::new(data);
        Ok(match r.get_u8() {
            MSG_WELCOME => Message::Welcome { clock: r.get_double() },
            MSG_KICK => Message::Kick,
            MSG_RPC => {
                let sender = r.get32(); let target = r.get32(); let view = NetViewId::read(&mut r);
                let name = r.get_utf8_string()?; let time = r.get_double();
                Message::Rpc { sender, target, view, name, time, args: read_args(&mut r)? }
            }
            MSG_STATE => {
                let sender = r.get32(); let view = NetViewId::read(&mut r); let time = r.get_double(); let reliable = r.get_u8() != 0;
                let at = r.position();
                Message::State { sender, view, time, reliable, payload: data[at..].to_vec() }
            }
            t => Message::Unknown(t),
        })
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn sample_args() -> Vec<Arg> {
        vec![Arg::Null, Arg::Bool(true), Arg::Int(-7), Arg::Float(1.25), Arg::Str("привет".into()),
             Arg::Vec3(Vector3::new(1.0, -2.0, 3.5)), Arg::Quat(Quaternion::new(0.0, 0.5, 0.0, 0.5)),
             Arg::View(NetViewId { id: 5, owner: 2, scene: true }), Arg::Bytes(vec![1, 2, 3]), Arg::Short(-3), Arg::Char(65),
             Arg::Double(2.5), Arg::Long(-1 << 50), Arg::MessageInfo, Arg::Ints(vec![1, -1, 70000])]
    }
    #[test]
    fn rpc_round_trip_and_layout() {
        let m = Message::Rpc { sender: 3, target: 1, view: NetViewId { id: 9, owner: 3, scene: false }, name: "Foo".into(), time: 12.5, args: sample_args() };
        let b = m.encode();
        assert_eq!(b[0], 2);
        assert_eq!(&b[1..5], &3i32.to_le_bytes());
        assert_eq!(&b[5..9], &1i32.to_le_bytes());
        assert_eq!(&b[9..22], &[9, 0, 0, 0, 3, 0, 0, 0, 0, 3, 0, 0, 0][..13]); // view id (i32,i32,u8) then name length starts
        assert_eq!(Message::decode(&b).unwrap(), m);
    }
    #[test]
    fn state_welcome_kick() {
        let s = Message::State { sender: 2, view: NetViewId { id: 1, owner: 2, scene: false }, time: 3.0, reliable: true, payload: vec![9, 8, 7] };
        assert_eq!(Message::decode(&s.encode()).unwrap(), s);
        assert_eq!(Message::decode(&Message::Welcome { clock: 42.5 }.encode()).unwrap(), Message::Welcome { clock: 42.5 });
        assert_eq!(Message::decode(&[4]).unwrap(), Message::Kick);
        assert_eq!(Message::decode(&[]).unwrap(), Message::Unknown(0));
    }
    #[test]
    fn bad_tag_and_negative_counts() {
        assert!(read_args(&mut WireReader::new(&[1, 0, 0, 0, 8])).is_err());
        assert!(read_args(&mut WireReader::new(&(-1i32).to_le_bytes())).is_err());
    }
}
