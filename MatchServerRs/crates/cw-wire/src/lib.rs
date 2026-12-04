//! Wire formats of the game's networking layer (PLAN.md phase 3, part 1): `WireBuffer` and the GameNet messages.
//! The eNetworkStream layer and the cwNetworkSerializable types follow in this crate (see PROGRESS.md).
pub mod buffer;
pub mod message;
pub mod network_stream;
pub mod serializables;

pub use buffer::{WireError, WireReader, WireWriter};
pub use network_stream::{BoolToInt, ENetworkStream, UpdateType, CwNetworkSerializable};
pub use message::{norm, SERVER_ID, Arg, Message, NetViewId, MSG_KICK, MSG_RPC, MSG_STATE, MSG_WELCOME};
