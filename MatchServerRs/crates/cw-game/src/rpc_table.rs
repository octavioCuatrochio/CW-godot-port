//! The RPCs the server receives and sends (PLAN.md 4.2). Parameter tags are what the client's `GameNet.WriteArgs` produces for
//! the C# argument type (`int` -> tag 2, `bool` 1, `float` 3, `string` 4, `Vector3` 5, `NetViewId` 7, `byte[]` 9, `short` 10,
//! `int[]` 15, `NetMessageInfo` 14). A received call is bound like `NetView.DeliverTo` does (GameNet.cs:225-): method found by
//! name, arguments by position, a missing argument is `null` (value types get their default), a `NetMessageInfo` parameter is
//! replaced by the delivery info, reflection's widening (short/char -> int, short/int -> float) applies, any other mismatch is an
//! `ArgumentException` that is logged and drops the call.
use cw_net::NetMessageInfo;
use cw_wire::{Arg, NetViewId};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Tag { Int, Bool, Float, Str, Vec3, View, Bytes, Short, Ints, Info }

impl Tag {
    /// the `WriteArgs` tag byte of a value of this type
    pub fn wire_tag(self) -> u8 { match self { Tag::Bool => 1, Tag::Int => 2, Tag::Float => 3, Tag::Str => 4, Tag::Vec3 => 5, Tag::View => 7, Tag::Bytes => 9, Tag::Short => 10, Tag::Info => 14, Tag::Ints => 15 } }
}

/// the object an RPC is delivered to
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Component { Peer, Player }

/// what runs
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Handler {
    GetHostDataFromClient, OpenConnection, OpenConnectionSecure, AddBot,
    Aim, Sit, ChangePlayerWeapon, SendAdditionalData, ChooseTeamFromClient, ChooseAmmunitionFromClient, SpawnFromClient, SpawnFromClientAt,
    ChatFromClient, AdminCommandFromClient, VoteFromClient, SuspectFromClient, QuitFromClient, SyncFromClient, SyncFinishedFromClient,
    FullUpdateRequestFromClient, FullUpdateRequestFinishedFromClient, StartLoadingFromClient, FinishedLoadingFromClient, RadioFromClient,
    MarkPlayer, PlayerHilight, ServerReload,
}

#[derive(Clone, Copy, Debug)]
pub struct RpcDef { pub name: &'static str, pub on: Component, pub params: &'static [Tag], pub handler: Handler }

use Tag::*;
/// the RPCs a client can send, with the C# declaration each comes from
pub const RECEIVED: &[RpcDef] = &[
    // Peer.cs
    RpcDef { name: "GetHostDataFromClient", on: Component::Peer, params: &[Info], handler: Handler::GetHostDataFromClient },
    RpcDef { name: "OpenConnection", on: Component::Peer, params: &[Int, Str, Str, Int, View, Info], handler: Handler::OpenConnection },
    RpcDef { name: "OpenConnectionSecure", on: Component::Peer, params: &[Int, Str, Str, Int, Str, View, Info], handler: Handler::OpenConnectionSecure },
    RpcDef { name: "AddBot", on: Component::Peer, params: &[Str, Str, Int, View, Info], handler: Handler::AddBot },
    // BaseRpcNetPlayer.cs
    RpcDef { name: "Aim", on: Component::Player, params: &[], handler: Handler::Aim },
    RpcDef { name: "Sit", on: Component::Player, params: &[], handler: Handler::Sit },
    RpcDef { name: "ChangePlayerWeapon", on: Component::Player, params: &[Int], handler: Handler::ChangePlayerWeapon },
    RpcDef { name: "SendAdditionalData", on: Component::Player, params: &[Ints], handler: Handler::SendAdditionalData },
    RpcDef { name: "ChooseTeamFromClient", on: Component::Player, params: &[Int], handler: Handler::ChooseTeamFromClient },
    RpcDef { name: "ChooseAmmunitionFromClient", on: Component::Player, params: &[Int, Int, Int, Bool, Bool, Str, Str, Int, Int], handler: Handler::ChooseAmmunitionFromClient },
    RpcDef { name: "SpawnFromClient", on: Component::Player, params: &[], handler: Handler::SpawnFromClient },
    RpcDef { name: "SpawnFromClientAt", on: Component::Player, params: &[Int], handler: Handler::SpawnFromClientAt },
    RpcDef { name: "ChatFromClient", on: Component::Player, params: &[Str, Int], handler: Handler::ChatFromClient },
    RpcDef { name: "AdminCommandFromClient", on: Component::Player, params: &[Str, Int], handler: Handler::AdminCommandFromClient },
    RpcDef { name: "VoteFromClient", on: Component::Player, params: &[Str], handler: Handler::VoteFromClient },
    RpcDef { name: "SuspectFromClient", on: Component::Player, params: &[Int, Int], handler: Handler::SuspectFromClient },
    RpcDef { name: "QuitFromClient", on: Component::Player, params: &[Str], handler: Handler::QuitFromClient },
    RpcDef { name: "SyncFromClient", on: Component::Player, params: &[], handler: Handler::SyncFromClient },
    RpcDef { name: "SyncFinishedFromClient", on: Component::Player, params: &[], handler: Handler::SyncFinishedFromClient },
    RpcDef { name: "FullUpdateRequestFromClient", on: Component::Player, params: &[], handler: Handler::FullUpdateRequestFromClient },
    RpcDef { name: "FullUpdateRequestFinishedFromClient", on: Component::Player, params: &[], handler: Handler::FullUpdateRequestFinishedFromClient },
    RpcDef { name: "StartLoadingFromClient", on: Component::Player, params: &[], handler: Handler::StartLoadingFromClient },
    RpcDef { name: "FinishedLoadingFromClient", on: Component::Player, params: &[], handler: Handler::FinishedLoadingFromClient },
    RpcDef { name: "RadioFromClient", on: Component::Player, params: &[Int], handler: Handler::RadioFromClient },
    RpcDef { name: "MarkPlayer", on: Component::Player, params: &[Int], handler: Handler::MarkPlayer },
    RpcDef { name: "PlayerHilight", on: Component::Player, params: &[Int], handler: Handler::PlayerHilight },
    RpcDef { name: "ServerReload", on: Component::Player, params: &[], handler: Handler::ServerReload },
];

/// the RPCs this phase sends (the argument tags `WriteArgs` produces for the C# values at the `eNetwork.RPC` / `ToClient` call)
pub const SENT: &[(&str, &[Tag])] = &[
    ("GetHostDataFromServer", &[Str]),
    ("OpenConnectionFailed", &[Str]),
    // Peer.OpenConnectionFinished(int userID, NetViewId myID, NetViewId targetID, int playerID, int group, float serverTime, bool isSnow)
    ("OpenConnectionFinished", &[Int, View, View, Int, Int, Float, Bool]),
    ("QuitFromServer", &[]),
    ("UpdateInfo", &[]),
    ("ChooseTeamFromServer", &[Int]),
    // Phase 9: ServerNetPlayer.PlayerHit / Kill / KillInfo / AddAttacker / KillStreak / ArmStreak
    ("PlayHit", &[Int, Int, Float, Float, Float]),
    ("KillFromServer", &[Str, Vec3]),
    ("KillInfoFromServer", &[Int, Int, Bool, Int, Str, Vec3, Int]),
    ("AddAttackerFromServer", &[Int]),
    ("KillStreakFromServer", &[Int]),
    ("ArmStreakFromServer", &[Int]),
    // Phase 11: AdminCommandFromClient
    ("InfoFromServer", &[Bytes]),
    ("CaptureScreenFromServer", &[Str, Int]),
    // SpawnFromServer(int playerType, Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool, bool, float, float, string, string, int)
    ("SpawnFromServer", &[Int, Vec3, Vec3, Int, Int, Bool, Bool, Float, Float, Str, Str, Int]),
    ("ChatFromServer", &[Int, Str, Int, Str]),
    ("GameEventMessageFromServer", &[Str, Int, Str]),
    ("RadioFromServer", &[Int]),
    // Phase 11: ServerNetPlayer.RaiseWtask / RaiseAchievement / RaiseContract (int, int, bool)
    ("RaiseWtaskFromServer", &[Int, Int, Bool]),
    ("RaiseAchievementFromServer", &[Int, Int, Bool]),
    ("RaiseContractFromServer", &[Int, Int, Bool]),
];

pub fn find(name: &str, on: Component) -> Option<&'static RpcDef> { RECEIVED.iter().find(|d| d.name == name && d.on == on) }
/// `NetView.Deliver` tries every component of the object; the Peer object and the player object have different method sets
pub fn find_any(name: &str) -> Option<&'static RpcDef> { RECEIVED.iter().find(|d| d.name == name) }

/// a bound parameter
#[derive(Clone, Debug, PartialEq)]
pub enum Val { Int(i32), Bool(bool), Float(f32), Str(String), Vec3(cw_math::Vector3), View(NetViewId), Bytes(Vec<u8>), Short(i16), Ints(Vec<i32>), Info(NetMessageInfo) }
impl Val {
    pub fn int(&self) -> i32 { if let Val::Int(i) = self { *i } else { 0 } }
    pub fn bool(&self) -> bool { matches!(self, Val::Bool(true)) }
    pub fn str(&self) -> &str { if let Val::Str(s) = self { s } else { "" } }
    pub fn view(&self) -> NetViewId { if let Val::View(v) = self { *v } else { NetViewId::default() } }
    pub fn info(&self) -> NetMessageInfo { if let Val::Info(i) = self { *i } else { NetMessageInfo { time: 0.0, sender: 0, view: NetViewId::default() } } }
    pub fn ints(&self) -> &[i32] { if let Val::Ints(v) = self { v } else { &[] } }
}

/// `DeliverTo`'s binding of `args` to `def.params`. `keep_passed_info`: a local call keeps an `Arg::MessageInfo` it was given.
pub fn bind(def: &RpcDef, args: &[Arg], info: NetMessageInfo, keep_passed_info: bool) -> Result<Vec<Val>, String> {
    let mut out = Vec::with_capacity(def.params.len());
    for (i, tag) in def.params.iter().enumerate() {
        if *tag == Tag::Info { out.push(Val::Info(info)); let _ = keep_passed_info; continue; }
        let a = args.get(i).unwrap_or(&Arg::Null);
        out.push(match (tag, a) {
            (Tag::Int, Arg::Null) => Val::Int(0),
            (Tag::Int, Arg::Int(v)) => Val::Int(*v),
            (Tag::Int, Arg::Short(v)) => Val::Int(*v as i32),
            (Tag::Int, Arg::Char(v)) => Val::Int(*v as i32),
            (Tag::Bool, Arg::Null) => Val::Bool(false),
            (Tag::Bool, Arg::Bool(v)) => Val::Bool(*v),
            (Tag::Float, Arg::Null) => Val::Float(0.0),
            (Tag::Float, Arg::Float(v)) => Val::Float(*v),
            (Tag::Float, Arg::Int(v)) => Val::Float(*v as f32),
            (Tag::Float, Arg::Short(v)) => Val::Float(*v as f32),
            (Tag::Str, Arg::Null) => Val::Str(String::new()), // C#: null reference; the string handlers here treat null as ""
            (Tag::Str, Arg::Str(v)) => Val::Str(v.clone()),
            (Tag::Vec3, Arg::Null) => Val::Vec3(cw_math::Vector3::new(0.0, 0.0, 0.0)),
            (Tag::Vec3, Arg::Vec3(v)) => Val::Vec3(*v),
            (Tag::View, Arg::Null) => Val::View(NetViewId::default()),
            (Tag::View, Arg::View(v)) => Val::View(*v),
            (Tag::Bytes, Arg::Null) => Val::Bytes(Vec::new()),
            (Tag::Bytes, Arg::Bytes(v)) => Val::Bytes(v.clone()),
            (Tag::Short, Arg::Null) => Val::Short(0),
            (Tag::Short, Arg::Short(v)) => Val::Short(*v),
            (Tag::Ints, Arg::Null) => Val::Ints(Vec::new()),
            (Tag::Ints, Arg::Ints(v)) => Val::Ints(v.clone()),
            (t, a) => return Err(format!("{}: argument {i} is {a:?}, the method wants tag {}", def.name, t.wire_tag())),
        });
    }
    Ok(out)
}

#[cfg(test)]
mod tests {
    use super::*;
    fn nmi() -> NetMessageInfo { NetMessageInfo { time: 1.0, sender: 5, view: NetViewId::default() } }
    #[test]
    fn tags_match_client_write_args() {
        // what the client's WriteArgs makes of the calls in Peer.GetHostDataFromServer / ClientNetPlayer (int -> 2, string -> 4, ...)
        let def = find("OpenConnectionSecure", Component::Peer).unwrap();
        assert_eq!(def.params.iter().map(|t| t.wire_tag()).collect::<Vec<_>>(), vec![2, 4, 4, 2, 4, 7, 14]);
        let def = find("ChooseAmmunitionFromClient", Component::Player).unwrap();
        assert_eq!(def.params.iter().map(|t| t.wire_tag()).collect::<Vec<_>>(), vec![2, 2, 2, 1, 1, 4, 4, 2, 2]);
        assert_eq!(find("SendAdditionalData", Component::Player).unwrap().params[0].wire_tag(), 15);
        assert_eq!(find("QuitFromClient", Component::Player).unwrap().params, &[Tag::Str]);
        assert!(find("OpenConnectionFailed", Component::Peer).is_none());
        // every name is unique per component
        for d in RECEIVED { assert_eq!(RECEIVED.iter().filter(|e| e.name == d.name && e.on == d.on).count(), 1, "{}", d.name); }
        let f = SENT.iter().find(|(n, _)| *n == "OpenConnectionFinished").unwrap().1;
        assert_eq!(f.iter().map(|t| t.wire_tag()).collect::<Vec<_>>(), vec![2, 7, 7, 2, 2, 3, 1]);
    }
    #[test]
    fn bind_follows_deliver_to() {
        let def = find("OpenConnectionSecure", Component::Peer).unwrap();
        let v = NetViewId { id: 3, owner: 5, scene: false };
        let args = vec![Arg::Int(2), Arg::Str("v".into()), Arg::Str("".into()), Arg::Int(42), Arg::Str("h".into()), Arg::View(v), Arg::MessageInfo];
        let b = bind(def, &args, nmi(), false).unwrap();
        assert_eq!((b[0].int(), b[1].str(), b[3].int(), b[4].str(), b[5].view(), b[6].info().sender), (2, "v", 42, "h", v, 5));
        // missing arguments are null/default; a wrong type is an error; short widens to int
        let b = bind(find("AdminCommandFromClient", Component::Player).unwrap(), &[Arg::Str("x".into())], nmi(), false).unwrap();
        assert_eq!(b[1].int(), 0);
        assert!(bind(find("ChatFromClient", Component::Player).unwrap(), &[Arg::Int(1), Arg::Int(2)], nmi(), false).is_err());
        assert_eq!(bind(find("ChooseTeamFromClient", Component::Player).unwrap(), &[Arg::Short(2)], nmi(), false).unwrap()[0].int(), 2);
    }
}
