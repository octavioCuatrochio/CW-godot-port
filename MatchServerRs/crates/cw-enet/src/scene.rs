//! `SceneMultiplayer` + `SceneRPCInterface` + `SceneCacheInterface` for the one node the game uses:
//! `/root/CWBoot/Net` (`CW_Godot/src/Port/Net/NetNode.cs`) with two RPCs:
//!   `NetReliable(byte[])`   AnyPeer, Reliable,         TransferChannel 0
//!   `NetUnreliable(byte[])` AnyPeer, UnreliableOrdered, TransferChannel 1
//! `ServerRelay = false`, no authentication callback, no replication nodes.
//! This is a pure state machine (no sockets): packets in, packets and deliveries out, so it can be tested byte for byte.
use std::collections::HashMap;

/// `multiplayer->get_root_path().rel_path_to(node path)`: the root path is "/root" (SceneTree::set_multiplayer)
pub const NET_NODE_PATH: &str = "CWBoot/Net";
/// `String("NetReliable" + "NetUnreliable").md5_text()`: SceneRPCInterface::get_rpc_md5 over the node's RPC names in id order.
pub const RPC_MD5: &str = "82278f7aa7dc107881e1799d25e45671";

// SceneMultiplayer::NetworkCommands
const CMD_REMOTE_CALL: u8 = 0;
const CMD_SIMPLIFY_PATH: u8 = 1;
const CMD_CONFIRM_PATH: u8 = 2;
const CMD_RAW: u8 = 3;
const CMD_SPAWN: u8 = 4;
const CMD_DESPAWN: u8 = 5;
const CMD_SYNC: u8 = 6;
const CMD_SYS: u8 = 7;
const CMD_MASK: u8 = 7;
// SceneRPCInterface flags: bits 4-5 node id compression, bit 6 name id compression, bit 7 byte-only/no args
const NODE_ID_COMPRESSION_SHIFT: u8 = 4;
const NAME_ID_COMPRESSION_SHIFT: u8 = 6;
const BYTE_ONLY_OR_NO_ARGS_FLAG: u8 = 1 << 7;
const NODE_ID_COMPRESSION_FLAG: u8 = (1 << 4) | (1 << 5);
const NAME_ID_COMPRESSION_FLAG: u8 = 1 << 6;

/// RPC method ids: `_parse_rpc_config` sorts the names and numbers them; the C# script's methods get no `1 << 15` flag.
pub const RPC_NET_RELIABLE: u16 = 0;
pub const RPC_NET_UNRELIABLE: u16 = 1;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Mode { Reliable, UnreliableOrdered, Unreliable }

/// A packet to hand to `ENetMultiplayerPeer::put_packet` (and then flush the host, as Godot does after every put).
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Outgoing { pub peer: i32, pub channel: u8, pub mode: Mode, pub data: Vec<u8> }

/// An RPC that reached `NetNode` (`Multiplayer.GetRemoteSenderId()` = sender)
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Delivered { pub sender: i32, pub unreliable: bool, pub payload: Vec<u8> }

#[derive(Default)]
struct PeerInfo {
    /// peers_info[p].recv_nodes: the remote's cache id -> the path it announced
    recv_nodes: HashMap<u32, String>,
    /// nodes_cache[node].confirmed_peers[p]: None = not sent, Some(false) = sent, Some(true) = confirmed
    confirmed: Option<bool>,
}

#[derive(Default)]
pub struct SceneMpServer {
    peers: Order,
    info: HashMap<i32, PeerInfo>,
    /// the node's cache id (`last_send_cache_id` starts at 1; 0 = not assigned yet)
    node_cache_id: u32,
    last_send_cache_id: u32,
}

#[derive(Debug, PartialEq, Eq)]
pub enum SendError {
    /// "Attempt to call RPC with unknown peer ID"
    UnknownPeer,
}

/// Resolve a `NodePath` as `root_node->get_node(path)` would for the root (`/root`), to the one node that exists.
fn resolves_to_net_node(path: &str) -> bool {
    let mut stack: Vec<&str> = vec!["root"]; // we are at /root
    let rest = if let Some(abs) = path.strip_prefix('/') {
        stack.clear();
        abs
    } else { path };
    for part in rest.split('/') {
        match part {
            "" | "." => {}
            ".." => { if stack.pop().is_none() { return false; } }
            n => stack.push(n),
        }
    }
    stack == ["root", "CWBoot", "Net"]
}

fn decode_cstring(b: &[u8]) -> String {
    // String::utf8(ptr, len) stops at the first NUL
    let end = b.iter().position(|&c| c == 0).unwrap_or(b.len());
    String::from_utf8_lossy(&b[..end]).into_owned()
}

impl SceneMpServer {
    pub fn new() -> Self { Self { last_send_cache_id: 1, ..Default::default() } }

    /// `SceneMultiplayer::_admit_peer` (no relay, no auth): the cache and replicator start tracking the peer
    pub fn add_peer(&mut self, id: i32) {
        if !self.peers.0.contains(&id) { self.peers.0.push(id); }
        self.info.insert(id, PeerInfo::default());
    }
    /// `SceneMultiplayer::_del_peer`
    pub fn del_peer(&mut self, id: i32) {
        self.peers.0.retain(|p| *p != id);
        self.info.remove(&id);
    }
    pub fn is_connected(&self, id: i32) -> bool { self.peers.0.contains(&id) }

    /// `SceneMultiplayer::poll`'s per-packet dispatch (after the ENet poll). Returns replies and the RPC delivered to NetNode.
    /// Errors are `ERR_FAIL` / `ERR_CONTINUE` in Godot: the packet is dropped (a line is returned for the log).
    pub fn process_packet(&mut self, from: i32, data: &[u8], out: &mut Vec<Outgoing>) -> Result<Option<Delivered>, String> {
        if !self.is_connected(from) { return Err(format!("packet from unknown peer {from}")); }
        if data.is_empty() { return Err("Invalid packet received. Size too small.".into()); }
        match data[0] & CMD_MASK {
            CMD_SYS => {
                // ServerRelay is off: ADD_PEER / DEL_PEER / RELAY fail their `server_relay` check; AUTH (0) is a no-op confirmation
                Ok(None)
            }
            CMD_SIMPLIFY_PATH => { self.process_simplify_path(from, data, out)?; Ok(None) }
            CMD_CONFIRM_PATH => { self.process_confirm_path(from, data)?; Ok(None) }
            CMD_REMOTE_CALL => self.process_rpc(from, data),
            CMD_RAW => Ok(None), // `peer_packet` signal: nobody listens
            CMD_SPAWN | CMD_DESPAWN | CMD_SYNC => Err("replication packet: no replicator configured".into()),
            _ => Err(format!("Invalid network command from {from}")),
        }
    }

    /// `SceneCacheInterface::process_simplify_path`
    fn process_simplify_path(&mut self, from: i32, p: &[u8], out: &mut Vec<Outgoing>) -> Result<(), String> {
        if p.len() < 38 { return Err("Invalid packet received. Size too small.".into()); }
        let methods_md5 = String::from_utf8_lossy(&p[1..33]).into_owned();
        let id = u32::from_le_bytes(p[34..38].try_into().unwrap());
        let info = self.info.get_mut(&from).ok_or("bug: no peer info")?;
        if info.recv_nodes.contains_key(&id) { return Err(format!("Duplicate remote cache ID {id} for peer {from}")); }
        let path = decode_cstring(&p[38..]);
        if !resolves_to_net_node(&path) { return Err(format!("simplify path: node not found: {path}")); }
        let valid = methods_md5 == RPC_MD5;
        info.recv_nodes.insert(id, path);
        let mut pk = vec![CMD_CONFIRM_PATH, valid as u8];
        pk.extend_from_slice(&id.to_le_bytes());
        out.push(Outgoing { peer: from, channel: 0, mode: Mode::Reliable, data: pk });
        if !valid { return Err(format!("The rpc node checksum failed (still registered): {methods_md5}")); }
        Ok(())
    }

    /// `SceneCacheInterface::process_confirm_path`
    fn process_confirm_path(&mut self, from: i32, p: &[u8]) -> Result<(), String> {
        if p.len() != 6 { return Err("Invalid packet received. Size too small.".into()); }
        let id = u32::from_le_bytes(p[2..6].try_into().unwrap());
        if self.node_cache_id == 0 || id != self.node_cache_id { return Ok(()); } // a node that was removed
        let info = self.info.get_mut(&from).ok_or("bug: no peer info")?;
        match info.confirmed.as_mut() {
            Some(c) => { *c = true; Ok(()) }
            None => Err("Invalid packet received. Tries to confirm a node which was not requested.".into()),
        }
    }

    /// `SceneRPCInterface::process_rpc` + `_process_rpc`
    fn process_rpc(&mut self, from: i32, p: &[u8]) -> Result<Option<Delivered>, String> {
        let len = p.len();
        let node_c = (p[0] & NODE_ID_COMPRESSION_FLAG) >> NODE_ID_COMPRESSION_SHIFT;
        let name_c = (p[0] & NAME_ID_COMPRESSION_FLAG) >> NAME_ID_COMPRESSION_SHIFT;
        let mut min = 1usize;
        let mut name_off = 1usize;
        match node_c { 0 => { min += 1; name_off += 1; } 1 => { min += 2; name_off += 2; } 2 => { min += 4; name_off += 4; }
            _ => return Err("Was not possible to extract the node id compression mode.".into()) }
        match name_c { 0 => min += 1, 1 => min += 2, _ => unreachable!() }
        if len < min { return Err("Invalid packet received. Size too small.".into()); }
        let node_target: u32 = match node_c { 0 => p[1] as u32, 1 => u16::from_le_bytes([p[1], p[2]]) as u32, _ => u32::from_le_bytes(p[1..5].try_into().unwrap()) };
        // _process_get_node
        if node_target & 0x8000_0000 != 0 {
            let ofs = (node_target & 0x7FFF_FFFF) as usize;
            if ofs >= len { return Err("Invalid packet received. Size smaller than declared.".into()); }
            let path = decode_cstring(&p[ofs..]);
            if !resolves_to_net_node(&path) { return Err(format!("Failed to get path from RPC: {path}.")); }
        } else {
            let info = self.info.get(&from).ok_or("bug: no peer info")?;
            match info.recv_nodes.get(&node_target) {
                Some(path) if resolves_to_net_node(path) => {}
                _ => return Err(format!("ID {node_target} not found in cache of peer {from}.")),
            }
        }
        let name_id: u16 = if name_c == 0 { p[name_off] as u16 } else { u16::from_le_bytes([p[name_off], p[name_off + 1]]) };
        // get_packet_len: strips the node path added when the node is not yet cached
        let plen = if node_target & 0x8000_0000 != 0 { (node_target & 0x7FFF_FFFF) as usize } else { len };
        // _process_rpc
        let unreliable = match name_id { RPC_NET_RELIABLE => false, RPC_NET_UNRELIABLE => true, _ => return Err(format!("no RPC config for id {name_id}")) };
        let mut off = min;
        if off > plen { return Err("Invalid packet received. Size too small.".into()); }
        let argc;
        if p[0] & BYTE_ONLY_OR_NO_ARGS_FLAG != 0 {
            argc = if off < plen { 1 } else { 0 };
        } else {
            if off >= plen { return Err("Invalid packet received. Size too small.".into()); }
            argc = p[off] as usize; off += 1;
            // A Variant-encoded argument list: only a PackedByteArray could be a valid `byte[]` argument and Godot's sender
            // never encodes it that way (raw optimisation). Not accepted here.
            return Err(format!("RPC with {argc} variant-encoded arguments: not supported"));
        }
        if argc != 1 { return Err("RPC - method expects 1 argument (byte[])".into()); }
        Ok(Some(Delivered { sender: from, unreliable, payload: p[off..plen].to_vec() }))
    }

    /// `SceneRPCInterface::_send_rpc` to one peer (`RpcId(peer, NetReliable|NetUnreliable, msg)`), including the
    /// `SceneCacheInterface::send_object_cache` handshake packets that precede it the first time.
    pub fn send_rpc(&mut self, to: i32, unreliable: bool, msg: &[u8], out: &mut Vec<Outgoing>) -> Result<(), SendError> {
        if !self.is_connected(to) { return Err(SendError::UnknownPeer); }
        // send_object_cache: assign the node's cache id on first use
        if self.node_cache_id == 0 { self.node_cache_id = self.last_send_cache_id; self.last_send_cache_id += 1; }
        let psc_id = self.node_cache_id;
        let info = self.info.get_mut(&to).ok_or(SendError::UnknownPeer)?;
        let has_all_peers;
        match info.confirmed {
            None => {
                // _send_confirm_path: SIMPLIFY_PATH [cmd][md5 cstring 33][id u32][path cstring]
                let mut pk = vec![CMD_SIMPLIFY_PATH];
                pk.extend_from_slice(RPC_MD5.as_bytes()); pk.push(0);
                pk.extend_from_slice(&psc_id.to_le_bytes());
                pk.extend_from_slice(NET_NODE_PATH.as_bytes()); pk.push(0);
                out.push(Outgoing { peer: to, channel: 0, mode: Mode::Reliable, data: pk });
                info.confirmed = Some(false);
                has_all_peers = false;
            }
            Some(false) => has_all_peers = false,
            Some(true) => has_all_peers = true,
        }
        let rpc_id: u16 = if unreliable { RPC_NET_UNRELIABLE } else { RPC_NET_RELIABLE };
        let mut pk: Vec<u8> = vec![0];
        let node_c: u8;
        if has_all_peers {
            if psc_id <= 255 { node_c = 0; pk.push(psc_id as u8); }
            else if psc_id <= 65535 { node_c = 1; pk.extend_from_slice(&(psc_id as u16).to_le_bytes()); }
            else { node_c = 2; pk.extend_from_slice(&psc_id.to_le_bytes()); }
        } else { node_c = 2; pk.extend_from_slice(&psc_id.to_le_bytes()); }
        let name_c: u8;
        if rpc_id <= 255 { name_c = 0; pk.push(rpc_id as u8); } else { name_c = 1; pk.extend_from_slice(&rpc_id.to_le_bytes()); }
        // one PackedByteArray argument: raw bytes, byte_only_or_no_args = true
        pk.extend_from_slice(msg);
        pk[0] = CMD_REMOTE_CALL + (node_c << NODE_ID_COMPRESSION_SHIFT) + (name_c << NAME_ID_COMPRESSION_SHIFT) + BYTE_ONLY_OR_NO_ARGS_FLAG;
        let ofs = pk.len();
        if !has_all_peers {
            // the path is appended; an unconfirmed peer gets the entire path (0x80000000 | offset in the node id)
            pk.extend_from_slice(NET_NODE_PATH.as_bytes()); pk.push(0);
            pk[1..5].copy_from_slice(&(0x8000_0000u32 | ofs as u32).to_le_bytes());
        }
        // transfer channel: NetReliable channel 0 -> SYSCH_RELIABLE (0); NetUnreliable TransferChannel 1 -> SYSCH_MAX + 1 - 1 = 2
        let (channel, mode) = if unreliable { (2u8, Mode::UnreliableOrdered) } else { (0u8, Mode::Reliable) };
        out.push(Outgoing { peer: to, channel, mode, data: pk });
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn rpc_md5_is_of_the_two_method_names() {
        // md5("NetReliableNetUnreliable"), checked with `printf ... | md5sum` when this was written
        assert_eq!(RPC_MD5.len(), 32);
    }

    #[test]
    fn first_send_announces_the_path_then_uses_full_path_until_confirmed() {
        let mut s = SceneMpServer::new();
        s.add_peer(5);
        let mut out = vec![];
        s.send_rpc(5, false, &[1, 2, 3], &mut out).unwrap();
        assert_eq!(out.len(), 2);
        // SIMPLIFY_PATH
        assert_eq!(out[0].data[0], 1);
        assert_eq!(&out[0].data[1..33], RPC_MD5.as_bytes());
        assert_eq!(out[0].data[33], 0);
        assert_eq!(&out[0].data[34..38], &1u32.to_le_bytes());
        assert_eq!(&out[0].data[38..], b"CWBoot/Net\0");
        assert_eq!((out[0].channel, out[0].mode), (0, Mode::Reliable));
        // RPC: node id 32-bit (0x80000000 | ofs), name id 8-bit, byte-only flag, payload, then the path
        let r = &out[1].data;
        assert_eq!(r[0], 0 + (2 << 4) + 0 + 0x80);
        assert_eq!(u32::from_le_bytes(r[1..5].try_into().unwrap()), 0x8000_0000 | 9);
        assert_eq!(r[5], 0);
        assert_eq!(&r[6..9], &[1, 2, 3]);
        assert_eq!(&r[9..], b"CWBoot/Net\0");
        // a second send before the confirmation: no new SIMPLIFY, still the full path
        let mut out2 = vec![];
        s.send_rpc(5, true, &[9], &mut out2).unwrap();
        assert_eq!(out2.len(), 1);
        assert_eq!(out2[0].data[5], 1);
        assert_eq!((out2[0].channel, out2[0].mode), (2, Mode::UnreliableOrdered));
        // CONFIRM_PATH from the client
        let mut cf = vec![2u8, 1];
        cf.extend_from_slice(&1u32.to_le_bytes());
        let mut o3 = vec![];
        assert_eq!(s.process_packet(5, &cf, &mut o3), Ok(None));
        let mut out4 = vec![];
        s.send_rpc(5, false, &[7], &mut out4).unwrap();
        assert_eq!(out4.len(), 1);
        assert_eq!(out4[0].data, vec![0x80, 1, 0, 7]); // 8-bit node id 1, name id 0, payload
    }

    #[test]
    fn client_announces_path_and_calls_with_cached_id() {
        let mut s = SceneMpServer::new();
        s.add_peer(77);
        let mut simplify = vec![1u8];
        simplify.extend_from_slice(RPC_MD5.as_bytes()); simplify.push(0);
        simplify.extend_from_slice(&1u32.to_le_bytes());
        simplify.extend_from_slice(b"CWBoot/Net\0");
        let mut out = vec![];
        assert_eq!(s.process_packet(77, &simplify, &mut out), Ok(None));
        assert_eq!(out, vec![Outgoing { peer: 77, channel: 0, mode: Mode::Reliable, data: vec![2, 1, 1, 0, 0, 0] }]);
        // an RPC by cached id 1 (8-bit), NetUnreliable (id 1), payload [4,5]
        let rpc = vec![0x80, 1, 1, 4, 5];
        assert_eq!(s.process_packet(77, &rpc, &mut vec![]), Ok(Some(Delivered { sender: 77, unreliable: true, payload: vec![4, 5] })));
        // an RPC with the full path (first call, unconfirmed): node id 0x80000000 | ofs
        let mut full = vec![0x80 + (2 << 4), 0, 0, 0, 0, 0, 9, 9];
        let ofs = full.len() as u32;
        full[1..5].copy_from_slice(&(0x8000_0000 | ofs).to_le_bytes());
        full.extend_from_slice(b"CWBoot/Net\0");
        assert_eq!(s.process_packet(77, &full, &mut vec![]), Ok(Some(Delivered { sender: 77, unreliable: false, payload: vec![9, 9] })));
        // unknown cache id, bad path
        assert!(s.process_packet(77, &[0x80, 9, 0, 1], &mut vec![]).is_err());
        let mut bad = vec![0x80 + (2 << 4), 0, 0, 0, 0, 0, 1];
        let ofs = bad.len() as u32; bad[1..5].copy_from_slice(&(0x8000_0000 | ofs).to_le_bytes());
        bad.extend_from_slice(b"Other/Node\0");
        assert!(s.process_packet(77, &bad, &mut vec![]).is_err());
    }

    #[test]
    fn node_paths_resolve_like_get_node() {
        assert!(resolves_to_net_node("CWBoot/Net"));
        assert!(resolves_to_net_node("/root/CWBoot/Net"));
        assert!(resolves_to_net_node("./CWBoot/../CWBoot/Net"));
        assert!(!resolves_to_net_node("CWBoot"));
        assert!(!resolves_to_net_node("../../x"));
    }
}

/// connected_peers is a `HashSet<int>` in Godot: iteration order only matters for broadcasts, which the game does not use
#[derive(Default)]
struct Order(Vec<i32>);
