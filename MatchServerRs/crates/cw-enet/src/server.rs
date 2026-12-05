//! `ENetMultiplayerPeer` (server mode) + `SceneMultiplayer::poll` on a UDP socket.
//! Event order matches Godot: `ENetMultiplayerPeer::poll` drains the host first (connects become `peer_connected`
//! immediately, packets are stored), then `SceneMultiplayer::poll` dispatches the stored packets; a disconnect is queued by
//! `NetNode` *after* the packets of the same poll (`CallDeferred`), so it comes last here.
use crate::scene::{Delivered, Mode, Outgoing, SceneMpServer};
use rusty_enet as enet;
use std::collections::HashMap;
use std::net::{SocketAddr, UdpSocket};

/// What `NetNode` enqueues for `GameNet` (`'c'`, `'m'`, `'d'`)
#[derive(Debug, PartialEq, Eq)]
pub enum NetEvent {
    Connected(i32),
    /// an RPC to NetNode: `from` = `Multiplayer.GetRemoteSenderId()`
    Message { from: i32, data: Vec<u8> },
    Disconnected(i32),
}

pub struct EnetServer {
    host: enet::Host<UdpSocket>,
    /// ENet peer by Godot unique id (`peers`)
    by_id: HashMap<i32, enet::PeerID>,
    /// Godot unique id by ENet peer (`_net_id` meta)
    by_peer: HashMap<enet::PeerID, i32>,
    scene: SceneMpServer,
    /// `ThrottleConfigure(interval, acceleration, deceleration)` applied to every new peer (GameNet.ConfigurePeer)
    pub throttle_on_connect: Option<(u32, u32, u32)>,
    pub log: Vec<String>,
    /// for the connect/disconnect log lines (not in Godot): each peer's address and when it connected
    seen: HashMap<i32, (String, std::time::Instant)>,
}

fn packet_for(mode: Mode, data: &[u8]) -> enet::Packet {
    // put_packet: UNRELIABLE = UNSEQUENCED | UNRELIABLE_FRAGMENT, UNRELIABLE_ORDERED = UNRELIABLE_FRAGMENT, RELIABLE = RELIABLE
    match mode {
        Mode::Reliable => enet::Packet::reliable(data),
        Mode::UnreliableOrdered => enet::Packet::always_unreliable(data),
        Mode::Unreliable => enet::Packet::always_unreliable_unsequenced(data),
    }
}

impl EnetServer {
    /// `ENetMultiplayerPeer.CreateServer(port, maxClients)`: max_channels 0 = 255, no bandwidth limit, bound to the wildcard.
    pub fn bind(port: u16, max_clients: usize) -> Result<Self, String> {
        // TODO(oracle): Godot binds a dual-stack IPv6 wildcard (enet_godot.cpp); std's UdpSocket gives IPv4 only here.
        let sock = UdpSocket::bind(SocketAddr::from(([0, 0, 0, 0], port))).map_err(|e| format!("bind {port}: {e}"))?;
        // ENet sets the socket non-blocking; rusty_enet's Socket impl for UdpSocket expects that.
        sock.set_nonblocking(true).map_err(|e| e.to_string())?;
        let host = enet::Host::new(sock, enet::HostSettings {
            peer_limit: max_clients,
            channel_limit: 255,
            incoming_bandwidth_limit: None,
            outgoing_bandwidth_limit: None,
            ..Default::default()
        }).map_err(|e| format!("enet host: {e:?}"))?;
        Ok(Self { host, by_id: HashMap::new(), by_peer: HashMap::new(), scene: SceneMpServer::new(), throttle_on_connect: None, log: vec![], seen: HashMap::new() })
    }

    pub fn local_port(&self) -> u16 { self.host.socket().local_addr().map(|a| a.port()).unwrap_or(0) }

    /// `SceneMultiplayer.Poll()` = `ENetMultiplayerPeer::poll` then the packet dispatch.
    pub fn poll(&mut self) -> Vec<NetEvent> {
        let mut events = vec![];
        let mut stored: Vec<(i32, Vec<u8>)> = vec![];
        let mut disconnected: Vec<i32> = vec![];
        // ENetMultiplayerPeer::poll: `ret = service(0)` ONCE, then `do { handle } while (check_events(...) > 0)`
        let first = match self.host.service() { Ok(e) => e.map(|e| e.no_ref()), Err(e) => { self.log.push(format!("[net] socket error: {e}")); None } };
        let mut next = first;
        while let Some(ev) = next.take() {
            match ev {
                enet::EventNoRef::Connect { peer, data } => {
                    // refuse: id < 2 or already used ("Client joined with invalid ID"): reset, no notification
                    let id = data as i32;
                    let addr = self.host.peer_mut(peer).address().map_or("?".to_string(), |a| a.to_string());
                    if id < 2 || self.by_id.contains_key(&id) {
                        self.log.push(format!("[net] refused a connection from {addr}: invalid or duplicate peer id {id}"));
                        self.host.peer_mut(peer).reset();
                    } else {
                        self.log.push(format!("[net] peer {id} connected from {addr} ({} connected)", self.by_id.len() + 1));
                        self.seen.insert(id, (addr, std::time::Instant::now()));
                        self.by_id.insert(id, peer);
                        self.by_peer.insert(peer, id);
                        if let Some((i, a, d)) = self.throttle_on_connect { self.host.peer_mut(peer).set_throttle(i, a, d); }
                        self.scene.add_peer(id);
                        events.push(NetEvent::Connected(id));
                    }
                }
                enet::EventNoRef::Disconnect { peer, .. } => {
                    if let Some(id) = self.by_peer.remove(&peer) {
                        self.by_id.remove(&id);
                        let (addr, t) = self.seen.remove(&id).unwrap_or_else(|| ("?".into(), std::time::Instant::now()));
                        self.log.push(format!("[net] peer {id} ({addr}) disconnected after {:.1} min ({} connected)", t.elapsed().as_secs_f64() / 60.0, self.by_id.len()));
                        disconnected.push(id);
                    }
                }
                enet::EventNoRef::Receive { peer, packet, .. } => {
                    if let Some(&id) = self.by_peer.get(&peer) { stored.push((id, packet.data().to_vec())); }
                }
            }
            next = self.host.check_events().map(|e| e.no_ref());
        }
        // SceneMultiplayer::_del_peer for dropped peers happens on the signal, before packets are dispatched; packets from a
        // peer that is already gone fail `connected_peers.has(sender)` and are dropped.
        for id in &disconnected { self.scene.del_peer(*id); }
        let mut out = vec![];
        for (from, data) in stored {
            match self.scene.process_packet(from, &data, &mut out) {
                Ok(Some(Delivered { sender, payload, .. })) => events.push(NetEvent::Message { from: sender, data: payload }),
                Ok(None) => {}
                Err(e) => self.log.push(format!("[net] {e}")),
            }
        }
        for o in out { self.put(o); }
        for id in disconnected { events.push(NetEvent::Disconnected(id)); }
        events
    }

    /// `ENetMultiplayerPeer::put_packet` for a target peer: queue on the ENet peer, then `hosts[0]->flush()` (every packet leaves at once)
    fn put(&mut self, o: Outgoing) {
        let Some(&pid) = self.by_id.get(&o.peer) else { return };
        let pk = packet_for(o.mode, &o.data);
        if let Err(e) = self.host.peer_mut(pid).send(o.channel, &pk) { self.log.push(format!("[net] send to {}: {e:?}", o.peer)); }
        self.host.flush();
    }

    /// `NetNode.Send(peer, msg, reliable)` = `RpcId(peer, NetReliable | NetUnreliable, msg)`
    pub fn send(&mut self, peer: i32, msg: &[u8], reliable: bool) {
        let mut out = vec![];
        if self.scene.send_rpc(peer, !reliable, msg, &mut out).is_err() { self.log.push(format!("[net] Attempt to call RPC with unknown peer ID: {peer}.")); return; }
        for o in out { self.put(o); }
    }

    /// `ENetMultiplayerPeer.DisconnectPeer(peer)` (not forced): `peer_disconnect(0)` + flush; removed at the next poll
    pub fn disconnect_peer(&mut self, peer: i32) {
        if let Some(&pid) = self.by_id.get(&peer) { self.host.peer_mut(pid).disconnect(0); self.host.flush(); }
    }
    pub fn flush(&mut self) { self.host.flush(); }
    /// `GetPeer(id).ThrottleConfigure(interval, acceleration, deceleration)`
    pub fn throttle_configure(&mut self, peer: i32, interval: u32, acceleration: u32, deceleration: u32) {
        if let Some(&pid) = self.by_id.get(&peer) { self.host.peer_mut(pid).set_throttle(interval, acceleration, deceleration); }
    }
    /// `GetStatistic(RoundTripTime)`: ENet's mean round trip time in ms
    pub fn round_trip_time_ms(&self, peer: i32) -> u32 {
        self.by_id.get(&peer).and_then(|p| self.host.get_peer(*p)).map(|p| p.round_trip_time().as_millis() as u32).unwrap_or(0)
    }
    /// `GetRemoteAddress()`
    pub fn remote_address(&self, peer: i32) -> String {
        self.by_id.get(&peer).and_then(|p| self.host.get_peer(*p)).and_then(|p| p.address()).map(|a| a.ip().to_string()).unwrap_or_default()
    }
    pub fn is_connected(&self, peer: i32) -> bool { self.by_id.contains_key(&peer) }
}
