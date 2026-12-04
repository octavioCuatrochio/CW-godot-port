//! `GameNet` (server side) and the routing half of `NetView` (Port/Net/GameNet.cs).
use crate::transport::Transport;
use cw_enet::NetEvent;
use cw_wire::{norm, Arg, Message, NetViewId, WireError, WireWriter, SERVER_ID};
use std::collections::{HashMap, HashSet, VecDeque};

/// `NetSync` (GameNet.cs)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum NetSync { Off = 0, ReliableDeltaCompressed = 1, Unreliable = 2 }

/// `NetPeerType` (server side only)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PeerType { Disconnected, Server }

/// `NetMessageInfo` (GameNet.cs): `sender` is raw; `sender()` is `Sender` (`Norm`)
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct NetMessageInfo { pub time: f64, pub sender: i32, pub view: NetViewId }
impl NetMessageInfo { pub fn sender(&self) -> i32 { norm(self.sender) } }

/// Identifies one `NetView` in the registry (its position in `s_All` is its creation order)
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub struct ViewHandle(pub u32);

/// What the game sets on a `NetView` (GameNet.cs: `ViewId`, `Group`, `Observed`, `StateSync`)
#[derive(Clone, Copy, Debug)]
pub struct ViewSpec {
    pub view_id: NetViewId,
    pub group: i32,
    /// `Observed is MonoBehaviour`: the script whose `OnSerializeNetworkView` reads and writes the state
    pub observed: bool,
    /// default `NetSync.ReliableDeltaCompressed`
    pub state_sync: NetSync,
}
impl ViewSpec {
    pub fn new(view_id: NetViewId) -> Self { Self { view_id, group: 0, observed: false, state_sync: NetSync::ReliableDeltaCompressed } }
}

struct ViewEntry {
    handle: ViewHandle,
    id: NetViewId,
    group: i32,
    observed: bool,
    state_sync: NetSync,
    /// `m_OutOfScope`
    out_of_scope: HashSet<i32>,
    /// `m_ScopeForLocal`
    scope_for_local: bool,
}

/// What the C# does by calling into game code
#[derive(Clone, Debug, PartialEq)]
pub enum GameEvent {
    /// `UnityRuntime.BroadcastAll("OnServerInitialized")`
    ServerInitialized,
    /// `BroadcastAll("OnPlayerConnected", peer)`
    PlayerConnected(i32),
    /// `BroadcastAll("OnPlayerDisconnected", peer)`
    PlayerDisconnected(i32),
    /// `BroadcastAll("OnDisconnectedFromServer", Disconnected)`
    DisconnectedFromServer,
    /// `NetView.Deliver(name, args, info, keepPassedInfo)` on `view` (every component of its GameObject is tried by the game).
    /// `keep_passed_info` is true for a local RPC (an `Arg::MessageInfo` in the args is kept) and false for a remote one
    /// (it is replaced by `info`).
    Rpc { view: ViewHandle, name: String, args: Vec<Arg>, info: NetMessageInfo, keep_passed_info: bool },
    /// `NetView.Serialize(mb, reader(), info)`: `payload` is the NetStream bytes after the state header
    State { view: ViewHandle, payload: Vec<u8>, info: NetMessageInfo },
}

/// the direction for the oracle's wire log (`Oracle.Wire("in" | "out", peer, reliable, bytes)`)
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum WireDir { In, Out }

/// `GameNet.s_In` entries
enum InKind { Connected, Disconnected, Message(Vec<u8>) }
struct InItem { kind: InKind, peer: i32, session: i32 }

/// `GameNet.Poll`'s `budget`
const POLL_BUDGET: i32 = 4096;
/// `GameNet.ConfigurePeer`: `ThrottleConfigure(5000, 32, 0)`
const THROTTLE: (u32, u32, u32) = (5000, 32, 0);

pub struct GameNet<T: Transport> {
    transport: Option<T>,
    clock: Box<dyn Fn() -> f64>,
    peer_type: PeerType,
    /// `Connections`
    connections: Vec<i32>,
    /// `Live`: the peers ENet has right now
    live: HashSet<i32>,
    s_in: VecDeque<InItem>,
    out: VecDeque<GameEvent>,
    session: i32,
    budget: i32,
    views: Vec<ViewEntry>,
    next_handle: u32,
    s_next_view: i32,
    /// `s_Send` / `s_Recv`: (player, group) -> enabled
    s_send: HashMap<(i32, i32), bool>,
    s_recv: HashMap<(i32, i32), bool>,
    // (`s_SendGroup` is never written in the C#, so every group is enabled.)
    send_rate: f32,
    s_next_send: f64,
    s_next_frame: f64,
    pub last_pace_wait: f64,
    pub is_message_queue_running: bool,
    local_addresses: Vec<String>,
    wire_tap: Option<Box<dyn FnMut(WireDir, i32, bool, &[u8])>>,
    /// `Log.Info/Warning/Error` lines
    pub log: Vec<String>,
}

impl<T: Transport> GameNet<T> {
    /// `clock` is `GameNet.Clock` (seconds, `double`). `Time` = `Clock + s_TimeOffset` and a server's offset is 0.
    pub fn new(clock: Box<dyn Fn() -> f64>) -> Self {
        Self {
            transport: None, clock, peer_type: PeerType::Disconnected, connections: Vec::new(), live: HashSet::new(), s_in: VecDeque::new(),
            out: VecDeque::new(), session: 0, budget: 0, views: Vec::new(), next_handle: 0, s_next_view: 1, s_send: HashMap::new(),
            s_recv: HashMap::new(),
            // `public static float SendRate { get; set; } = 15f;`
            send_rate: 15.0,
            s_next_send: 0.0, s_next_frame: 0.0, last_pace_wait: 0.0, is_message_queue_running: true, local_addresses: Vec::new(),
            wire_tap: None, log: Vec::new(),
        }
    }

    // ---------------------------------------------------------------- state
    /// `GameNet.Player`: the server's own id
    pub fn player(&self) -> i32 { SERVER_ID }
    pub fn peer_type(&self) -> PeerType { self.peer_type }
    pub fn is_server(&self) -> bool { self.peer_type == PeerType::Server }
    pub fn connections(&self) -> &[i32] { &self.connections }
    pub fn send_rate(&self) -> f32 { self.send_rate }
    /// `GameNet.SendRate = ...` (`Peer.cs`: `CVars.n_updaterate` / `n_cmdrate`)
    pub fn set_send_rate(&mut self, r: f32) { self.send_rate = r; }
    /// `GameNet.Time` (server: `Clock`)
    pub fn time(&self) -> f64 { (self.clock)() }
    /// `GameNet.Clock`
    pub fn clock(&self) -> f64 { (self.clock)() }
    /// `GameNet.Active` (`s_Peer != null`)
    pub fn active(&self) -> bool { self.transport.is_some() }
    pub fn transport(&self) -> Option<&T> { self.transport.as_ref() }
    pub fn transport_mut(&mut self) -> Option<&mut T> { self.transport.as_mut() }
    /// the addresses `GD.IP.GetLocalAddresses()` would return (for `Address(Player)`)
    pub fn set_local_addresses(&mut self, a: Vec<String>) { self.local_addresses = a; }
    /// the oracle's `Oracle.Wire(...)` hook (TODO(oracle): format as wire.jsonl)
    pub fn set_wire_tap(&mut self, f: Option<Box<dyn FnMut(WireDir, i32, bool, &[u8])>>) { self.wire_tap = f; }
    /// the next event for the game, if the poll has produced one (see [`GameNet::next_event`])
    pub fn pending_events(&self) -> usize { self.out.len() }

    /// `GameNet.Norm`
    pub fn norm(p: i32) -> i32 { norm(p) }

    // ---------------------------------------------------------------- lifecycle
    /// `GameNet.InitializeServer(maxConnections, port)` after the listening peer was created (`None`: the port was
    /// unavailable and the server runs in-process only). Queues `OnServerInitialized`.
    pub fn initialize_server(&mut self, transport: Option<T>) {
        if transport.is_some() { self.session += 1; self.live.clear(); }
        self.transport = transport;
        self.peer_type = PeerType::Server;
        self.out.push_back(GameEvent::ServerInitialized);
    }

    /// `GameNet.Shutdown`
    fn shutdown(&mut self) {
        self.transport = None;
        self.session += 1; // anything still queued or deferred for this peer is dropped
        self.s_in.clear();
    }

    /// `GameNet.Disconnect`
    pub fn disconnect(&mut self) {
        let was_server = self.is_server();
        self.shutdown();
        self.connections.clear();
        self.peer_type = PeerType::Disconnected;
        if was_server { self.out.push_back(GameEvent::DisconnectedFromServer); }
    }

    /// `GameNet.CloseConnection(target, ...)`: the server drops the connection (`MsgKick`, then the ENet disconnect, then
    /// `OnPlayerDisconnected`)
    pub fn close_connection(&mut self, target: i32) {
        let target = norm(target);
        if self.is_server() && target != SERVER_ID && self.transport.is_some() {
            self.send(target, &Message::Kick.encode(), true);
            if let Some(t) = self.transport.as_mut() { t.disconnect_peer(target); }
        }
        let before = self.connections.len();
        self.connections.retain(|&c| c != target);
        if self.connections.len() == before { return; }
        if self.is_server() { self.out.push_back(GameEvent::PlayerDisconnected(target)); }
        if target == self.player() {
            self.peer_type = PeerType::Disconnected;
            self.out.push_back(GameEvent::DisconnectedFromServer);
        }
    }

    // ---------------------------------------------------------------- peers
    /// `GameNet.RemotePeer`: only connected remote peers
    fn remote_peer(&self, peer: i32) -> Option<i32> {
        let peer = norm(peer);
        if self.transport.is_some() && peer != self.player() && self.connections.contains(&peer) && self.live.contains(&peer) { Some(peer) } else { None }
    }
    /// `GameNet.GetAveragePing`: ENet's mean round-trip time (ms)
    pub fn get_average_ping(&self, peer: i32) -> i32 {
        match (self.remote_peer(peer), self.transport.as_ref()) { (Some(p), Some(t)) => t.round_trip_time_ms(p) as i32, _ => 0 }
    }
    /// `GameNet.Address`: the remote address; for the local player the first non-loopback IPv4 address, else "127.0.0.1"
    pub fn address(&self, peer: i32) -> String {
        let peer = norm(peer);
        if peer == self.player() {
            return self.local_addresses.iter().find(|a| a.contains('.') && !a.starts_with("127.")).cloned().unwrap_or_else(|| "127.0.0.1".to_string());
        }
        match (self.remote_peer(peer), self.transport.as_ref()) { (Some(p), Some(t)) => t.remote_address(p), _ => String::new() }
    }

    // ---------------------------------------------------------------- groups
    /// `GameNet.SendAllowed`
    pub fn send_allowed(&self, group: i32) -> bool { self.send_allowed_to(self.player(), group) }
    /// `GameNet.SendAllowedTo` (`s_SendGroup` is never written, so only the per-player flag counts)
    pub fn send_allowed_to(&self, target: i32, group: i32) -> bool { self.s_send.get(&(target, group)).copied().unwrap_or(true) }
    /// `GameNet.RecvAllowedFrom`
    pub fn recv_allowed_from(&self, sender: i32, group: i32) -> bool { self.s_recv.get(&(sender, group)).copied().unwrap_or(true) }
    /// `GameNet.RecvAllowed`
    pub fn recv_allowed(&self, group: i32) -> bool { self.recv_allowed_from(self.player(), group) }
    /// `GameNet.SetSendingEnabled`
    pub fn set_sending_enabled(&mut self, player: i32, group: i32, enabled: bool) { self.s_send.insert((norm(player), group), enabled); }
    /// `GameNet.SetReceivingEnabled`
    pub fn set_receiving_enabled(&mut self, player: i32, group: i32, enabled: bool) { self.s_recv.insert((norm(player), group), enabled); }

    // ---------------------------------------------------------------- views
    /// `GameNet.AllocateViewId` (ENet): `{ id = s_NextView++, owner = s_Local }`
    pub fn allocate_view_id(&mut self) -> NetViewId { let id = self.s_next_view; self.s_next_view += 1; NetViewId { id, owner: self.player(), scene: false } }
    /// `GameNet.SceneViewId`
    pub fn scene_view_id(id: i32, scene: bool) -> NetViewId { NetViewId { id, owner: SERVER_ID, scene } }

    /// a `NetView` is created (`s_All.Add(this)`)
    pub fn add_view(&mut self, spec: ViewSpec) -> ViewHandle {
        let handle = ViewHandle(self.next_handle);
        self.next_handle += 1;
        self.views.push(ViewEntry { handle, id: spec.view_id, group: spec.group, observed: spec.observed, state_sync: spec.state_sync,
            out_of_scope: HashSet::new(), scope_for_local: true });
        handle
    }
    /// `NetView.DestroyNow` (`s_All.Remove(this)`)
    pub fn remove_view(&mut self, h: ViewHandle) { self.views.retain(|v| v.handle != h); }
    fn view(&self, h: ViewHandle) -> Option<&ViewEntry> { self.views.iter().find(|v| v.handle == h) }
    fn view_mut(&mut self, h: ViewHandle) -> Option<&mut ViewEntry> { self.views.iter_mut().find(|v| v.handle == h) }
    /// `NetView.ViewId = ...`
    pub fn set_view_id(&mut self, h: ViewHandle, id: NetViewId) { if let Some(v) = self.view_mut(h) { v.id = id; } }
    pub fn view_id(&self, h: ViewHandle) -> Option<NetViewId> { self.view(h).map(|v| v.id) }
    /// `NetView.Group = ...`
    pub fn set_group(&mut self, h: ViewHandle, group: i32) { if let Some(v) = self.view_mut(h) { v.group = group; } }
    pub fn set_observed(&mut self, h: ViewHandle, observed: bool) { if let Some(v) = self.view_mut(h) { v.observed = observed; } }
    pub fn set_state_sync(&mut self, h: ViewHandle, s: NetSync) { if let Some(v) = self.view_mut(h) { v.state_sync = s; } }
    /// `NetView.IsMine`: `Owner == GameNet.Player`
    pub fn view_is_mine(&self, h: ViewHandle) -> bool { self.view(h).map(|v| v.id.owner_norm() == self.player()).unwrap_or(false) }
    /// `NetView.Find(id)`: the first live view with this id
    pub fn find_view(&self, id: NetViewId) -> Option<ViewHandle> { self.views.iter().find(|v| v.id.net_eq(&id)).map(|v| v.handle) }
    /// `NetView.SetScope(player, relevancy)`
    pub fn set_scope(&mut self, h: ViewHandle, player: i32, relevancy: bool) {
        let player = norm(player);
        let local = self.player();
        if let Some(v) = self.view_mut(h) {
            if player == local { v.scope_for_local = relevancy; }
            if relevancy { v.out_of_scope.remove(&player); } else { v.out_of_scope.insert(player); }
        }
    }
    /// `NetView.InScope(player)`
    pub fn in_scope(&self, h: ViewHandle, player: i32) -> bool { self.view(h).map(|v| !v.out_of_scope.contains(&player)).unwrap_or(true) }

    /// `NetView.Matching(id, remoteOnly)`: the live views with the id, in `s_All` order
    fn matching(&self, id: NetViewId, remote_only: bool) -> Vec<ViewHandle> {
        let me = self.player();
        self.views.iter().filter(|v| v.id.net_eq(&id) && (!remote_only || v.id.owner_norm() != me)).map(|v| v.handle).collect()
    }

    // ---------------------------------------------------------------- polling
    /// `GameNet.ConfigurePeer`
    fn configure_peer(&mut self, id: i32) {
        if let Some(t) = self.transport.as_mut() { t.throttle_configure(id, THROTTLE.0, THROTTLE.1, THROTTLE.2); }
    }

    /// `SceneMultiplayer.Poll()` and the `NetNode` handlers: the transport's events are queued for `Poll`. A connect puts the
    /// peer in `Live` and configures it, a disconnect takes it out of `Live` at once; both happen before the game sees any
    /// message of this poll, and the disconnect itself is queued after them (`CallDeferred`).
    pub fn pump(&mut self) {
        let Some(t) = self.transport.as_mut() else { return };
        let events = t.poll();
        let session = self.session;
        for e in events {
            match e {
                NetEvent::Connected(id) => {
                    self.live.insert(id);
                    self.configure_peer(id);
                    self.s_in.push_back(InItem { kind: InKind::Connected, peer: id, session });
                }
                NetEvent::Message { from, data } => self.s_in.push_back(InItem { kind: InKind::Message(data), peer: from, session }),
                NetEvent::Disconnected(id) => {
                    self.live.remove(&id);
                    self.s_in.push_back(InItem { kind: InKind::Disconnected, peer: id, session });
                }
            }
        }
    }

    /// the start of `GameNet.Poll`: serve the transport, and (while the message queue runs) allow up to 4096 queue entries
    pub fn poll_begin(&mut self) {
        self.pump();
        self.budget = if self.is_message_queue_running { POLL_BUDGET } else { 0 };
    }

    /// the loop of `GameNet.Poll`, one game-visible event at a time: processes queue entries (up to the budget of this
    /// poll) until one yields an event. `None`: the poll is over.
    pub fn next_event(&mut self) -> Option<GameEvent> {
        loop {
            if let Some(e) = self.out.pop_front() { return Some(e); }
            if self.budget <= 0 { return None; }
            self.budget -= 1;
            let item = self.s_in.pop_front()?;
            if item.session != self.session { continue; }
            match item.kind {
                InKind::Connected => {
                    if self.is_server() {
                        self.send(item.peer, &Message::Welcome { clock: self.clock() }.encode(), true);
                        if !self.connections.contains(&item.peer) { self.connections.push(item.peer); }
                        self.out.push_back(GameEvent::PlayerConnected(item.peer));
                    }
                }
                InKind::Disconnected => {
                    if self.is_server() {
                        let n = self.connections.len();
                        self.connections.retain(|&c| c != item.peer);
                        if self.connections.len() != n { self.out.push_back(GameEvent::PlayerDisconnected(item.peer)); }
                    }
                }
                InKind::Message(data) => self.handle(item.peer, &data),
            }
        }
    }

    /// `GameNet.Poll` run to the end (for callers without game code in between)
    pub fn poll(&mut self) -> Vec<GameEvent> {
        self.poll_begin();
        let mut v = Vec::new();
        while let Some(e) = self.next_event() { v.push(e); }
        v
    }

    /// `GameNet.Handle(from, data)` (server side)
    fn handle(&mut self, from: i32, data: &[u8]) {
        if let Some(tap) = self.wire_tap.as_mut() { tap(WireDir::In, from, true, data); }
        let msg = match Message::decode(data) {
            Ok(m) => m,
            Err(e) => {
                // C#: the exception (ReadArgs / GetUtf8String) leaves Poll; the rest of its queue waits for the next frame
                self.log.push(format!("[net] bad message from {from}: {}", describe(&e)));
                self.budget = 0;
                return;
            }
        };
        let server = self.is_server();
        match msg {
            // C#: a MsgWelcome would turn this process into a client (offset, PeerType, Connections). Only a server's own peers
            // can send one here, so it is ignored. TODO(oracle): the Godot server flips to client mode on it.
            Message::Welcome { .. } => {}
            // C#: `s_Kicked = true` (only read by a client)
            Message::Kick => {}
            Message::Unknown(_) => {}
            Message::Rpc { sender, target, view, name, time, args } => {
                if server && from != sender { return; } // clients can't speak for others
                if server && target != SERVER_ID { self.send(target, data, true); return; }
                self.deliver_remote(view, name, args, NetMessageInfo { time, sender, view });
            }
            Message::State { sender, view, time, reliable, payload } => {
                if server {
                    if from != sender || view.owner_norm() != sender { return; } // only a view's owner sends its state
                    let v = self.find_view(view);
                    let conns = self.connections.clone();
                    for c in conns {
                        if c != sender && v.map(|h| self.in_scope(h, c)).unwrap_or(true) { self.send(c, data, reliable); }
                    }
                }
                self.receive_state(view, payload, NetMessageInfo { time, sender, view });
            }
        }
    }

    /// `NetView.DeliverRemote`: every view with this id whose receiving group is enabled for the sender
    fn deliver_remote(&mut self, id: NetViewId, name: String, args: Vec<Arg>, info: NetMessageInfo) {
        let views = self.matching(id, false);
        if views.is_empty() {
            self.log.push(format!("[net] RPC {name}: no NetworkView ViewID {} (owner {})", id.id, id.owner_norm()));
            return;
        }
        for h in views {
            let group = self.view(h).map(|v| v.group).unwrap_or(0);
            if self.recv_allowed_from(info.sender(), group) {
                self.out.push_back(GameEvent::Rpc { view: h, name: name.clone(), args: args.clone(), info, keep_passed_info: false });
            }
        }
    }

    /// `NetView.ReceiveState`: the views with this id that are not ours and observe a script
    fn receive_state(&mut self, id: NetViewId, payload: Vec<u8>, info: NetMessageInfo) {
        for h in self.matching(id, true) {
            let (group, observed) = match self.view(h) { Some(v) => (v.group, v.observed), None => continue };
            if !self.recv_allowed_from(info.sender(), group) || !observed { continue; }
            self.out.push_back(GameEvent::State { view: h, payload: payload.clone(), info });
        }
    }

    // ---------------------------------------------------------------- sending
    /// `GameNet.Send(peer, packet, reliable)`: dropped unless ENet has the peer right now
    fn send(&mut self, peer: i32, packet: &[u8], reliable: bool) {
        if self.transport.is_none() || !self.live.contains(&peer) { return; }
        if let Some(tap) = self.wire_tap.as_mut() { tap(WireDir::Out, peer, reliable, packet); }
        if let Some(t) = self.transport.as_mut() { t.send(peer, packet, reliable); }
    }

    /// `GameNet.SendRpc`: from the server, straight to `target`
    fn send_rpc(&mut self, target: i32, view: NetViewId, name: &str, args: Vec<Arg>) {
        let packet = Message::Rpc { sender: self.player(), target, view, name: name.to_string(), time: self.time(), args }.encode();
        let to = if self.is_server() { target } else { SERVER_ID };
        self.send(to, &packet, true);
    }

    /// `NetView.RPC(name, target, args)`: a local delivery when the target is the server (or there is no peer), else a
    /// `MsgRpc` to the target
    pub fn rpc(&mut self, h: ViewHandle, name: &str, target: i32, args: Vec<Arg>) {
        let target = norm(target);
        let Some(v) = self.view(h) else { return };
        let (id, group, scope_local) = (v.id, v.group, v.scope_for_local);
        if target == self.player() || !self.active() {
            if !self.send_allowed(group) || !self.recv_allowed(group) || !scope_local { return; }
            let info = NetMessageInfo { time: self.time(), sender: self.player(), view: id };
            for m in self.matching(id, false) {
                self.out.push_back(GameEvent::Rpc { view: m, name: name.to_string(), args: args.clone(), info, keep_passed_info: true });
            }
            return;
        }
        if !self.send_allowed_to(target, group) { return; }
        self.send_rpc(target, id, name, args);
    }

    /// the views the next `send_states` call visits, in order (empty when no send is due): lets the caller build the
    /// payloads before handing them over, without moving the schedule
    pub fn due_state_views(&self) -> Vec<ViewHandle> {
        if !self.active() || self.connections.is_empty() || self.send_rate <= 0.0 { return Vec::new(); }
        if self.clock() < self.s_next_send { return Vec::new(); }
        let me = self.player();
        self.views.iter().filter(|v| v.observed && v.state_sync != NetSync::Off && v.id.owner_norm() == me && v.id.id != 0).map(|v| v.handle).collect()
    }

    /// `GameNet.SendStates`, the schedule: every `1/SendRate` s on schedule. `serialize(view, writer)` is the observed
    /// script's `OnSerializeNetworkView` (it writes the `eNetworkStream`; nothing written = nothing sent). Views are visited in
    /// `s_All` order when they are observed, `StateSync != Off`, ours and have a non-zero id.
    pub fn send_states(&mut self, mut serialize: impl FnMut(ViewHandle, &mut WireWriter)) {
        if !self.active() || self.connections.is_empty() || self.send_rate <= 0.0 { return; }
        let now = self.clock();
        let period = 1.0 / self.send_rate as f64;
        if now < self.s_next_send { return; }
        // on schedule, not "now + period"
        self.s_next_send = if now - self.s_next_send > period { now + period } else { self.s_next_send + period };
        let me = self.player();
        let list: Vec<ViewHandle> = self.views.iter().map(|v| v.handle).collect();
        for h in list {
            let Some(v) = self.view(h) else { continue };
            if !v.observed || v.state_sync == NetSync::Off || v.id.owner_norm() != me || v.id.id == 0 { continue; }
            let mut w = WireWriter::new();
            serialize(h, &mut w);
            if w.size() > 0 { self.send_state(h, w.written()); }
        }
        if let Some(t) = self.transport.as_mut() { t.flush(); } // out now, not at the next frame's poll
    }

    /// `GameNet.SendState(view, stream)`: the server sends to every client in scope with its group enabled
    fn send_state(&mut self, h: ViewHandle, payload: &[u8]) {
        let Some(v) = self.view(h) else { return };
        let (id, group, sync) = (v.id, v.group, v.state_sync);
        let reliable = sync != NetSync::Unreliable;
        let packet = Message::State { sender: self.player(), view: id, time: self.time(), reliable, payload: payload.to_vec() }.encode();
        if self.is_server() {
            for c in self.connections.clone() {
                if self.in_scope(h, c) && self.send_allowed_to(c, group) { self.send(c, &packet, reliable); }
            }
        } else {
            self.send(SERVER_ID, &packet, reliable);
        }
    }

    /// `GameNet.PaceFrame` (dedicated server): waits out the rest of the frame serving the transport. `fps` is
    /// `App.targetFrameRate`; `net_paced` is `App.NetPaced`; `oracle_clock` is `--cw-oracle-clock` (no waiting); `sleep` is
    /// `Thread.Sleep(1)`.
    pub fn pace_frame(&mut self, fps: i32, net_paced: bool, oracle_clock: bool, mut sleep: impl FnMut()) {
        if !net_paced || fps <= 0 || oracle_clock { return; }
        let period = 1.0 / fps as f64;
        let now = self.clock();
        self.s_next_frame += period;
        if self.s_next_frame < now || self.s_next_frame > now + period { self.s_next_frame = now; } // late (or first frame): no catch-up burst
        loop {
            if self.transport.is_some() {
                self.pump();
                if let Some(t) = self.transport.as_mut() { t.flush(); }
            }
            if self.clock() >= self.s_next_frame { break; }
            sleep();
        }
        self.last_pace_wait = self.clock() - now;
    }
}

fn describe(e: &WireError) -> String { match e { WireError::OutOfRange => "out of range".into(), WireError::BadData(s) => (*s).to_string() } }

#[cfg(test)]
mod tests {
    use super::*;
    use std::cell::Cell;
    use std::rc::Rc;

    #[derive(Default)]
    struct Fake {
        incoming: Vec<NetEvent>,
        sent: Vec<(i32, Vec<u8>, bool)>,
        disconnected: Vec<i32>,
        throttled: Vec<(i32, u32, u32, u32)>,
        flushes: usize,
    }
    impl Transport for Fake {
        fn poll(&mut self) -> Vec<NetEvent> { std::mem::take(&mut self.incoming) }
        fn send(&mut self, peer: i32, msg: &[u8], reliable: bool) { self.sent.push((peer, msg.to_vec(), reliable)); }
        fn disconnect_peer(&mut self, peer: i32) { self.disconnected.push(peer); }
        fn flush(&mut self) { self.flushes += 1; }
        fn throttle_configure(&mut self, p: i32, i: u32, a: u32, d: u32) { self.throttled.push((p, i, a, d)); }
        fn round_trip_time_ms(&self, peer: i32) -> u32 { peer as u32 * 10 }
        fn remote_address(&self, peer: i32) -> String { format!("10.0.0.{peer}") }
    }

    fn net() -> (GameNet<Fake>, Rc<Cell<f64>>) {
        let t = Rc::new(Cell::new(100.0));
        let t2 = t.clone();
        let mut n = GameNet::new(Box::new(move || t2.get()));
        n.initialize_server(Some(Fake::default()));
        (n, t)
    }
    fn connect(n: &mut GameNet<Fake>, ids: &[i32]) {
        for &i in ids { n.transport_mut().unwrap().incoming.push(NetEvent::Connected(i)); }
        let ev = n.poll();
        assert_eq!(ev[0], GameEvent::ServerInitialized);
        n.transport_mut().unwrap().sent.clear();
    }
    fn msg(n: &mut GameNet<Fake>, from: i32, m: &Message) { n.transport_mut().unwrap().incoming.push(NetEvent::Message { from, data: m.encode() }); }
    fn vid(id: i32, owner: i32) -> NetViewId { NetViewId { id, owner, scene: false } }
    fn rpc(sender: i32, target: i32, view: NetViewId) -> Message {
        Message::Rpc { sender, target, view, name: "Hello".into(), time: 5.0, args: vec![Arg::Int(3)] }
    }

    #[test]
    fn norm_and_view_equality() {
        assert_eq!(norm(0), 1);
        assert_eq!(norm(7), 7);
        assert!(vid(4, 0).net_eq(&vid(4, 1)));
        assert!(!vid(4, 2).net_eq(&vid(4, 1)));
        assert!(vid(0, 2).net_eq(&vid(0, 9)));
        assert!(!NetViewId { id: 4, owner: 1, scene: true }.net_eq(&vid(4, 1)));
    }

    #[test]
    fn connect_sends_welcome_configures_throttle_and_announces() {
        let (mut n, _) = net();
        n.transport_mut().unwrap().incoming.push(NetEvent::Connected(5));
        let ev = n.poll();
        assert_eq!(ev, vec![GameEvent::ServerInitialized, GameEvent::PlayerConnected(5)]);
        assert_eq!(n.connections(), &[5]);
        let t = n.transport().unwrap();
        assert_eq!(t.throttled, vec![(5, 5000, 32, 0)]);
        assert_eq!(t.sent, vec![(5, Message::Welcome { clock: 100.0 }.encode(), true)]);
    }

    #[test]
    fn rpc_with_foreign_sender_is_dropped() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3]);
        let h = n.add_view(ViewSpec::new(vid(10, 2)));
        msg(&mut n, 2, &rpc(3, 1, vid(10, 2)));
        assert!(n.poll().is_empty());
        msg(&mut n, 2, &rpc(2, 1, vid(10, 2)));
        let ev = n.poll();
        assert_eq!(ev.len(), 1);
        match &ev[0] {
            GameEvent::Rpc { view, name, args, info, keep_passed_info } => {
                assert_eq!((*view, name.as_str(), args.clone(), *keep_passed_info), (h, "Hello", vec![Arg::Int(3)], false));
                assert_eq!((info.sender(), info.time), (2, 5.0));
            }
            e => panic!("{e:?}"),
        }
    }

    #[test]
    fn rpc_for_another_peer_is_relayed_byte_for_byte() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3]);
        let m = rpc(2, 3, vid(10, 2));
        msg(&mut n, 2, &m);
        assert!(n.poll().is_empty()); // not delivered locally even though no view exists
        assert_eq!(n.transport().unwrap().sent, vec![(3, m.encode(), true)]);
        // a relay to a peer ENet no longer has is dropped
        n.transport_mut().unwrap().sent.clear();
        msg(&mut n, 2, &rpc(2, 9, vid(10, 2)));
        assert!(n.poll().is_empty());
        assert!(n.transport().unwrap().sent.is_empty());
    }

    #[test]
    fn rpc_delivery_honours_receiving_groups_and_missing_views() {
        let (mut n, _) = net();
        connect(&mut n, &[2]);
        let mut s = ViewSpec::new(vid(10, 2)); s.group = 4;
        let h = n.add_view(s);
        let h2 = n.add_view(ViewSpec::new(vid(10, 2))); // a second view with the same id gets it too (group 0)
        n.set_receiving_enabled(2, 4, false);
        msg(&mut n, 2, &rpc(2, 1, vid(10, 2)));
        let ev = n.poll();
        assert_eq!(ev.len(), 1);
        assert!(matches!(&ev[0], GameEvent::Rpc { view, .. } if *view == h2));
        n.set_receiving_enabled(2, 4, true);
        msg(&mut n, 2, &rpc(2, 1, vid(10, 2)));
        assert_eq!(n.poll().len(), 2);
        let _ = h;
        msg(&mut n, 2, &rpc(2, 1, vid(99, 2)));
        assert!(n.poll().is_empty());
        assert!(n.log.last().unwrap().contains("no NetworkView"));
    }

    #[test]
    fn state_only_from_the_views_owner_and_forwarded_in_scope() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3, 4]);
        let v = vid(20, 2);
        let mut s = ViewSpec::new(v); s.observed = true;
        let h = n.add_view(s);
        n.set_scope(h, 4, false);
        let st = |sender, view, reliable| Message::State { sender, view, time: 7.5, reliable, payload: vec![1, 2, 3] };
        // wrong connection / wrong owner: dropped, nothing forwarded
        msg(&mut n, 3, &st(2, v, true));
        msg(&mut n, 3, &st(3, v, true));
        assert!(n.poll().is_empty());
        assert!(n.transport().unwrap().sent.is_empty());
        // the owner: forwarded to the other connections in scope, with the sender's reliability, unchanged bytes
        let m = st(2, v, false);
        msg(&mut n, 2, &m);
        let ev = n.poll();
        assert_eq!(n.transport().unwrap().sent, vec![(3, m.encode(), false)]);
        // the server has a (remote) view with the id: it receives the state too
        assert_eq!(ev.len(), 1);
        assert!(matches!(&ev[0], GameEvent::State { view, payload, info } if *view == h && payload == &vec![1, 2, 3] && info.time == 7.5));
        // a view the server owns never receives remote state
        let own = n.add_view(ViewSpec { observed: true, ..ViewSpec::new(vid(30, 0)) });
        assert!(n.view_is_mine(own));
        msg(&mut n, 1, &st(1, vid(30, 0), true));
        // from == 1 is no connection; the owner check passes but nothing is delivered to our own view
        assert!(n.poll().is_empty());
        // owner compared normalised: view owner 0 = server; a client claiming it is dropped
        msg(&mut n, 2, &st(2, vid(30, 0), true));
        assert!(n.poll().is_empty());
        // group disabled for the sender: no delivery, forwarding still happens
        n.set_receiving_enabled(2, 0, false);
        n.transport_mut().unwrap().sent.clear();
        msg(&mut n, 2, &st(2, v, true));
        assert!(n.poll().is_empty());
        assert_eq!(n.transport().unwrap().sent.len(), 1);
        // an unobserved view receives nothing
        n.set_receiving_enabled(2, 0, true);
        n.set_observed(h, false);
        msg(&mut n, 2, &st(2, v, true));
        assert!(n.poll().is_empty());
    }

    #[test]
    fn state_for_unknown_view_is_forwarded_to_everyone_else() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3, 4]);
        msg(&mut n, 2, &Message::State { sender: 2, view: vid(50, 2), time: 1.0, reliable: true, payload: vec![] });
        n.poll();
        let to: Vec<i32> = n.transport().unwrap().sent.iter().map(|s| s.0).collect();
        assert_eq!(to, vec![3, 4]);
    }

    #[test]
    fn local_rpc_and_remote_rpc() {
        let (mut n, _) = net();
        connect(&mut n, &[2]);
        let h = n.add_view(ViewSpec::new(vid(10, 1)));
        n.rpc(h, "Local", 0, vec![Arg::Null]); // target 0 = the server
        let ev = n.poll();
        assert!(matches!(&ev[0], GameEvent::Rpc { name, keep_passed_info: true, info, .. } if name == "Local" && info.sender() == 1));
        n.set_sending_enabled(1, 0, false);
        n.rpc(h, "Local", 1, vec![]);
        assert!(n.poll().is_empty());
        n.set_sending_enabled(1, 0, true);
        n.set_scope(h, 1, false);
        n.rpc(h, "Local", 1, vec![]);
        assert!(n.poll().is_empty());
        // remote: a MsgRpc to the target, sender = the server, reliable
        n.rpc(h, "Remote", 2, vec![Arg::Bool(true)]);
        let (peer, bytes, reliable) = n.transport().unwrap().sent.last().cloned().unwrap();
        assert_eq!((peer, reliable), (2, true));
        assert_eq!(Message::decode(&bytes).unwrap(), Message::Rpc { sender: 1, target: 2, view: vid(10, 1), name: "Remote".into(), time: 100.0, args: vec![Arg::Bool(true)] });
        // sending disabled to that player: nothing goes out
        let n_sent = n.transport().unwrap().sent.len();
        n.set_sending_enabled(2, 0, false);
        n.rpc(h, "Remote", 2, vec![]);
        assert_eq!(n.transport().unwrap().sent.len(), n_sent);
    }

    #[test]
    fn close_connection_kicks_then_disconnects_then_notifies() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3]);
        n.close_connection(2);
        let t = n.transport().unwrap();
        assert_eq!(t.sent, vec![(2, vec![4], true)]);
        assert_eq!(t.disconnected, vec![2]);
        assert_eq!(n.connections(), &[3]);
        assert_eq!(n.poll(), vec![GameEvent::PlayerDisconnected(2)]);
        // closing an unknown connection: kick attempt is dropped (not live is not true here, but nothing is announced)
        n.close_connection(9);
        assert!(n.poll().is_empty());
    }

    #[test]
    fn disconnect_comes_after_the_packets_of_the_same_poll() {
        let (mut n, _) = net();
        connect(&mut n, &[2, 3]);
        let h = n.add_view(ViewSpec::new(vid(10, 2)));
        // peer 2 sends an RPC to the server and one to peer 3, then its connection drops, all in one poll
        n.transport_mut().unwrap().incoming.push(NetEvent::Message { from: 2, data: rpc(2, 1, vid(10, 2)).encode() });
        n.transport_mut().unwrap().incoming.push(NetEvent::Message { from: 2, data: rpc(2, 3, vid(10, 2)).encode() });
        n.transport_mut().unwrap().incoming.push(NetEvent::Disconnected(2));
        n.transport_mut().unwrap().incoming.push(NetEvent::Message { from: 3, data: rpc(3, 2, vid(10, 2)).encode() });
        let ev = n.poll();
        assert!(matches!(&ev[0], GameEvent::Rpc { view, .. } if *view == h));
        assert_eq!(ev[1], GameEvent::PlayerDisconnected(2));
        assert_eq!(ev.len(), 2);
        // the relay to 3 happened (3 is live); the one to the already gone peer 2 was dropped
        assert_eq!(n.transport().unwrap().sent.iter().map(|s| s.0).collect::<Vec<_>>(), vec![3]);
        assert_eq!(n.connections(), &[3]);
    }

    #[test]
    fn message_queue_not_running_holds_events() {
        let (mut n, _) = net();
        connect(&mut n, &[2]);
        n.add_view(ViewSpec::new(vid(10, 2)));
        n.is_message_queue_running = false;
        msg(&mut n, 2, &rpc(2, 1, vid(10, 2)));
        assert!(n.poll().is_empty());
        n.is_message_queue_running = true;
        assert_eq!(n.poll().len(), 1);
    }

    #[test]
    fn ping_and_address() {
        let (mut n, _) = net();
        connect(&mut n, &[2]);
        assert_eq!(n.get_average_ping(2), 20);
        assert_eq!(n.get_average_ping(1), 0);
        assert_eq!(n.get_average_ping(8), 0);
        assert_eq!(n.address(2), "10.0.0.2");
        assert_eq!(n.address(8), "");
        assert_eq!(n.address(0), "127.0.0.1");
        n.set_local_addresses(vec!["::1".into(), "127.0.0.1".into(), "192.168.1.5".into()]);
        assert_eq!(n.address(1), "192.168.1.5");
    }

    #[test]
    fn send_states_schedule_and_filters() {
        let (mut n, t) = net();
        connect(&mut n, &[2, 3]);
        n.set_send_rate(10.0); // period 0.1
        let mine = n.add_view(ViewSpec { observed: true, ..ViewSpec::new(vid(1, 1)) });
        let _other = n.add_view(ViewSpec { observed: true, ..ViewSpec::new(vid(2, 2)) });
        let _unobserved = n.add_view(ViewSpec::new(vid(3, 1)));
        let _off = n.add_view(ViewSpec { observed: true, state_sync: NetSync::Off, ..ViewSpec::new(vid(4, 1)) });
        let _zero = n.add_view(ViewSpec { observed: true, ..ViewSpec::new(vid(0, 1)) });
        n.set_scope(mine, 3, false);
        let mut calls = 0;
        t.set(100.0);
        n.send_states(|h, w| { calls += 1; assert_eq!(h, mine); w.put_u8(9); });
        assert_eq!(calls, 1);
        let sent = n.transport().unwrap().sent.clone();
        assert_eq!(sent.len(), 1);
        assert_eq!(sent[0].0, 2);
        assert_eq!(Message::decode(&sent[0].1).unwrap(), Message::State { sender: 1, view: vid(1, 1), time: 100.0, reliable: true, payload: vec![9] });
        assert_eq!(n.transport().unwrap().flushes, 1);
        // next_send was 0: 100 - 0 > period, so it is now + period = 100.1
        t.set(100.05);
        n.send_states(|_, _| calls += 100);
        assert_eq!(calls, 1);
        t.set(100.1);
        n.send_states(|_, w| { calls += 1; w.put_u8(1); });
        assert_eq!(calls, 2);
        // on schedule: next = 100.2 (not now + period); at 100.21 it fires and the next is 100.3
        t.set(100.21);
        n.send_states(|_, w| { calls += 1; w.put_u8(1); });
        assert_eq!(calls, 3);
        t.set(100.25);
        n.send_states(|_, _| calls += 100);
        assert_eq!(calls, 3);
        // more than a period behind: reset to now + period
        t.set(101.0);
        n.send_states(|_, w| { calls += 1; w.put_u8(1); });
        t.set(101.05);
        n.send_states(|_, _| calls += 100);
        assert_eq!(calls, 4);
        // an unreliable view sends unreliably; an empty serialization sends nothing
        n.set_state_sync(mine, NetSync::Unreliable);
        t.set(101.1);
        n.transport_mut().unwrap().sent.clear();
        n.send_states(|_, w| { w.put_u8(1); });
        assert!(!n.transport().unwrap().sent[0].2);
        t.set(101.3);
        n.transport_mut().unwrap().sent.clear();
        n.send_states(|_, _| {});
        assert!(n.transport().unwrap().sent.is_empty());
    }

    #[test]
    fn view_ids_and_registry() {
        let (mut n, _) = net();
        assert_eq!(n.allocate_view_id(), NetViewId { id: 1, owner: 1, scene: false });
        assert_eq!(n.allocate_view_id().id, 2);
        let h = n.add_view(ViewSpec::new(vid(7, 0)));
        assert_eq!(n.find_view(vid(7, 1)), Some(h));
        n.remove_view(h);
        assert_eq!(n.find_view(vid(7, 1)), None);
    }

    #[test]
    fn pace_frame_serves_transport_until_the_frame_ends() {
        let (mut n, t) = net();
        connect(&mut n, &[2]);
        let t2 = t.clone();
        let mut sleeps = 0;
        n.transport_mut().unwrap().incoming.push(NetEvent::Message { from: 2, data: vec![9] });
        t.set(10.0);
        n.pace_frame(20, true, false, || { sleeps += 1; t2.set(t2.get() + 0.01); });
        assert_eq!(sleeps, 0); // first frame: s_NextFrame is behind, reset to now, no wait
        n.pace_frame(20, true, false, || { sleeps += 1; t2.set(t2.get() + 0.01); });
        assert!((5..=6).contains(&sleeps), "{sleeps}"); // the rest of a 50 ms frame
        assert!(n.transport().unwrap().flushes >= 2);
        // the message was queued by the wait; the game gets it at the next Poll
        assert_eq!(n.pending_events(), 0);
        n.pace_frame(20, false, false, || sleeps += 100); // not net paced: returns at once
        assert!(sleeps < 100);
    }
}
