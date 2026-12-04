//! What `GameNet` needs from `ENetMultiplayerPeer` + `NetNode` (Port/Net/NetNode.cs). `cw_enet::EnetServer` is the real one;
//! tests use a fake.
use cw_enet::{EnetServer, NetEvent};

pub trait Transport {
    /// `SceneMultiplayer.Poll()`: connects, then the packets of the poll, then (deferred by `NetNode`) the disconnects
    fn poll(&mut self) -> Vec<NetEvent>;
    /// `NetNode.Send(peer, msg, reliable)`: reliable on channel 0, otherwise unreliable-ordered on channel 1
    fn send(&mut self, peer: i32, msg: &[u8], reliable: bool);
    /// `ENetMultiplayerPeer.DisconnectPeer(peer)`
    fn disconnect_peer(&mut self, peer: i32);
    /// `ENetMultiplayerPeer.Host.Flush()`
    fn flush(&mut self);
    /// `GetPeer(id).ThrottleConfigure(interval, acceleration, deceleration)`
    fn throttle_configure(&mut self, peer: i32, interval: u32, acceleration: u32, deceleration: u32);
    /// `GetStatistic(RoundTripTime)`
    fn round_trip_time_ms(&self, peer: i32) -> u32;
    /// `GetRemoteAddress()`
    fn remote_address(&self, peer: i32) -> String;
}

impl Transport for EnetServer {
    fn poll(&mut self) -> Vec<NetEvent> { EnetServer::poll(self) }
    fn send(&mut self, peer: i32, msg: &[u8], reliable: bool) { EnetServer::send(self, peer, msg, reliable) }
    fn disconnect_peer(&mut self, peer: i32) { EnetServer::disconnect_peer(self, peer) }
    fn flush(&mut self) { EnetServer::flush(self) }
    fn throttle_configure(&mut self, peer: i32, i: u32, a: u32, d: u32) { EnetServer::throttle_configure(self, peer, i, a, d) }
    fn round_trip_time_ms(&self, peer: i32) -> u32 { EnetServer::round_trip_time_ms(self, peer) }
    fn remote_address(&self, peer: i32) -> String { EnetServer::remote_address(self, peer) }
}
