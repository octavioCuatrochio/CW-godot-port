//! `GameNet` / `NetView` semantics (PLAN.md phase 3, part 2): a port of `Port/Net/GameNet.cs` and `Port/Net/NetNode.cs`
//! for the server side of the ENet path (no RakNet, no WireSpace, no client mode).
//!
//! The game layer owns the views' components; this crate owns the routing. Where the C# calls into game code
//! (`UnityRuntime.BroadcastAll`, `NetView.Deliver`, `OnSerializeNetworkView`) this crate yields a [`GameEvent`] that the
//! main thread drains with [`GameNet::next_event`] (one at a time, so game code that runs between events can call back
//! into `GameNet` exactly as it can in the C#), or hands a closure ([`GameNet::send_states`]).
pub mod game_net;
pub mod transport;

pub use game_net::{GameEvent, GameNet, NetMessageInfo, NetSync, PeerType, ViewHandle, ViewSpec, WireDir};
pub use transport::Transport;
