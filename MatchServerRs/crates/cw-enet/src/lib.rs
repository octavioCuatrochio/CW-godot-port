//! Godot 4.7.2 ENet + SceneMultiplayer framing, server side (PLAN.md phase 2).
//! Spec: godot 4.7.2-stable `modules/enet/enet_multiplayer_peer.cpp`, `modules/multiplayer/scene_multiplayer.cpp`,
//! `scene_rpc_interface.cpp`, `scene_cache_interface.cpp`, `thirdparty/enet` (ENet 1.3.18; `rusty_enet` is a transpile of it).
pub mod scene;
pub mod server;

pub use scene::{Delivered, Mode, Outgoing, SceneMpServer, NET_NODE_PATH};
pub use server::{EnetServer, NetEvent};
