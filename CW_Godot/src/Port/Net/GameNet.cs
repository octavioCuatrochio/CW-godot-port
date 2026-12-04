using System;
using System.Collections.Generic;
using System.Linq;
using CW.Port;
using CW.Net.RakNet;
using CW.UI;
using GD = Godot;

// NATIVE_PLAN 3.1: the game's networking on Godot ENet (replaces the CW.Port.Network emulation + its TCP transport).
// Semantics stay Unity 4 legacy networking: server-authoritative relay, RPCs by view id + method name, owner-sent state
// at Network.sendRate, per-player scope, send/receive groups. Peers are Godot peer ids: the server is
// MultiplayerPeer.TargetPeerServer (1, Unity's player index 0); clients get ENet's ids. 0 = unset (Unity's default
// NetworkPlayer, which is the server), normalised to the server wherever a peer is read back.
// --cw-transport raknet replaces ENet with the original's RakNet protocol (RakNet/UnityNet.cs).
namespace CW.Net
{
	public enum NetPeerType { Disconnected = 0, Server = 1, Client = 2, Connecting = 3 }
	public enum NetError { NoError = 0, ConnectionFailed = 15, AlreadyConnectedToAnotherServer = -1, CreateSocketOrThreadFailure = -2 }
	public enum NetDisconnection { LostConnection = 20, Disconnected = 19 }
	/// Unity NetworkStateSynchronization; Unreliable state goes on an unreliable-ordered ENet channel, the rest reliable
	public enum NetSync { Off = 0, ReliableDeltaCompressed = 1, Unreliable = 2 }

	public struct NetViewId : IEquatable<NetViewId>
	{
		internal int id, owner;
		/// a scene view (serialized m_ViewID.m_Type 1): its own id space, owned by the server
		internal bool scene;
		public static NetViewId Unassigned => default;
		public int Owner => GameNet.Norm(owner);
		public bool IsMine => Owner == GameNet.Player;
		public static bool operator ==(NetViewId a, NetViewId b) => a.id == b.id && (a.id == 0 || (a.Owner == b.Owner && a.scene == b.scene));
		public static bool operator !=(NetViewId a, NetViewId b) => !(a == b);
		public bool Equals(NetViewId o) => this == o;
		public override bool Equals(object o) => o is NetViewId v && this == v;
		public override int GetHashCode() => id * 31 + Owner * 2 + (scene ? 1 : 0);
		public override string ToString() => $"ViewID {id}";
	}

	public struct NetMessageInfo
	{
		internal double time; internal int sender; internal NetViewId view;
		public double Timestamp => time;
		public int Sender => GameNet.Norm(sender);
		public NetView View => NetView.Find(view);
	}

	/// Unity BitStream: OnSerializeNetworkView writes values in order on the owner and reads them back in the same order.
	public sealed class NetStream
	{
		internal readonly WireBuffer buf;   // HOTSPOTS S02: C# (was a Godot StreamPeerBuffer: an engine call per value)
		public bool IsWriting { get; internal set; } = true;
		public bool IsReading => !IsWriting;
		/// RakNet transport: values go into Unity's own BitStream layout instead of <see cref="buf"/>
		internal readonly RakBits bits;
		internal NetStream() { buf = new WireBuffer(); }
		internal NetStream(byte[] data, int offset = 0) { IsWriting = false; buf = new WireBuffer(data, offset); }
		internal NetStream(RakBits bits, bool writing) { this.bits = bits; IsWriting = writing; }
		internal int Size => bits != null ? bits.BitLength : buf.Size;
		/// Bits left to read in the current message (a message may carry a trailer the reader does not know).
		internal int RemainingBits => bits != null ? bits.Remaining : (buf.Size - buf.Position) * 8;
		public void Serialize(ref bool v)
		{
			if (bits != null) { if (IsWriting) bits.WriteBit(v); else v = bits.ReadBit(); }
			else if (IsWriting) buf.PutU8(v ? (byte)1 : (byte)0); else v = buf.GetU8() != 0;
		}
		public void Serialize(ref char v)
		{
			if (bits != null) { if (IsWriting) bits.WriteByte((byte)v); else v = (char)bits.ReadByte(); }   // Unity 4 sends 8 bits
			else if (IsWriting) buf.PutU16(v); else v = (char)buf.GetU16();
		}
		public void Serialize(ref short v)
		{
			if (bits != null) { if (IsWriting) bits.WriteUInt16((ushort)v); else v = (short)bits.ReadUInt16(); }
			else if (IsWriting) buf.Put16(v); else v = buf.Get16();
		}
		public void Serialize(ref int v)
		{
			if (bits != null) { if (IsWriting) bits.WriteInt32(v); else v = bits.ReadInt32(); }
			else if (IsWriting) buf.Put32(v); else v = buf.Get32();
		}
		public void Serialize(ref float v)
		{
			if (bits != null) { if (IsWriting) bits.WriteSingle(v); else v = bits.ReadSingle(); }
			else if (IsWriting) buf.PutFloat(v); else v = buf.GetFloat();
		}
		public void Serialize(ref float v, float maxDelta) => Serialize(ref v);
		public void Serialize(ref Vector3 v)
		{
			float x = v.x, y = v.y, z = v.z;
			Serialize(ref x); Serialize(ref y); Serialize(ref z);
			if (IsReading) v = new Vector3(x, y, z);
		}
		public void Serialize(ref Vector3 v, float maxDelta) => Serialize(ref v);
		public void Serialize(ref Quaternion v)
		{
			float x = v.x, y = v.y, z = v.z, w = v.w;
			Serialize(ref x); Serialize(ref y); Serialize(ref z); Serialize(ref w);
			if (IsReading) v = new Quaternion(x, y, z, w);
		}
		public void Serialize(ref Quaternion v, float maxDelta) => Serialize(ref v);
		public void Serialize(ref NetViewId v)
		{
			if (bits != null) { if (IsWriting) GameNet.WriteViewId(bits, v); else v = GameNet.ReadViewId(bits); }
			else if (IsWriting) GameNet.WriteViewId(buf, v); else v = GameNet.ReadViewId(buf);
		}
	}

	/// Unity NetworkView (class 148): routes RPCs to the methods of the components on its GameObject and
	/// sends/receives the observed script's OnSerializeNetworkView state.
	public sealed class NetView : Behaviour
	{
		static readonly List<NetView> s_All = new();
		NetViewId m_ID;
		public NetView() { s_All.Add(this); }
		// perf (HOTSPOTS H12): per-packet view lookups were LINQ + ToArray. The same snapshots (live views with the id, in
		// s_All order, taken before any delivery) now go into pooled lists: delivery runs game code, which can send or
		// receive again (nested), so each call takes its own list.
		static readonly Stack<List<NetView>> s_ViewPool = new();
		static List<NetView> Matching(NetViewId id, bool remoteOnly)
		{
			var l = s_ViewPool.Count > 0 ? s_ViewPool.Pop() : new List<NetView>();
			foreach (var v in s_All) if (v && v.m_ID == id && (!remoteOnly || !v.IsMine)) l.Add(v);
			return l;
		}
		static void Return(List<NetView> l) { l.Clear(); s_ViewPool.Push(l); }
		internal override void DestroyNow() { s_All.Remove(this); base.DestroyNow(); }
		public Component Observed { get; set; }
		public NetSync StateSync { get; set; } = NetSync.ReliableDeltaCompressed;
		public NetViewId ViewId { get => m_ID; set => m_ID = value; }
		public int Group { get; set; }
		public bool IsMine => m_ID.IsMine;
		public int Owner => m_ID.Owner;
		public static NetView Find(NetViewId id) { foreach (var v in s_All) if (v && v.m_ID == id) return v; return null; }   // HOTSPOTS S04: no LINQ (per relayed state)
		public static NetView[] All => s_All.Where(v => v).ToArray();

		/// NetworkView.RPC(name, NetworkPlayer target, args)
		public void RPC(string name, int target, params object[] args)
		{
			target = GameNet.Norm(target);
			CW.Dev.Oracle.Rpc("out", name, m_ID.id);   // oracle
			if (target == GameNet.Player || !GameNet.Active)
			{
				if (!GameNet.SendAllowed(Group) || !GameNet.RecvAllowed(Group) || !m_ScopeForLocal) return;
				if (CW.Dev.DevHarness.Instance != null) CWBoot.Event("rpc " + name);   // dev switches: "@rpc <name>" also on local delivery (single player); HOTSPOTS S12: only with the dev harness
				var info = new NetMessageInfo { time = GameNet.Time, sender = GameNet.Player, view = m_ID };
				var local = Matching(m_ID, false);
				try { foreach (var v in local) v.Deliver(name, args, info, keepPassedInfo: true); }
				finally { Return(local); }
				return;
			}
			if (!GameNet.SendAllowedTo(target, Group)) return;
			GameNet.SendRpc(target, m_ID, name, args);
		}

		/// an RPC from another peer: every view with this id, receiving group enabled for the sender
		internal static void DeliverRemote(NetViewId id, string name, object[] args, NetMessageInfo info)
		{
			CW.Dev.Oracle.Rpc("in", name, id.id);   // oracle
			if (CW.Dev.DevHarness.Instance != null) CWBoot.Event("rpc " + name);   // dev switches: "@rpc <name>+<s>" triggers (HOTSPOTS S12: only with the dev harness)
			var views = Matching(id, false);
			try
			{
				if (views.Count == 0) { CW.Port.Log.Warning($"[net] RPC {name}: no NetworkView {id} (owner {id.Owner})"); return; }
				foreach (var v in views) if (GameNet.RecvAllowedFrom(info.Sender, v.Group)) v.Deliver(name, args, info, keepPassedInfo: false);
			}
			finally { Return(views); }
		}

		/// state from the view's owner: OnSerializeNetworkView(reading stream, info) on the observed script
		internal static void ReceiveState(NetViewId id, Func<NetStream> reader, NetMessageInfo info)
		{
			var views = Matching(id, true);
			try
			{
				if (views.Count == 0) GameNet.CountState("in-noview", id);
				foreach (var v in views)
				{
					if (!GameNet.RecvAllowedFrom(info.Sender, v.Group) || v.Observed is not MonoBehaviour mb) continue;
					v.Serialize(mb, reader(), info);
				}
			}
			finally { Return(views); }
		}

		/// owner side, every 1/sendRate s: OnSerializeNetworkView(writing stream); nothing written = nothing sent
		void SendState()
		{
			if (Observed is not MonoBehaviour mb || StateSync == NetSync.Off || !IsMine || m_ID.id == 0)
			{
				if (m_ID.id != 0 && IsMine) GameNet.CountState(Observed == null ? "skip-noobserved" : "skip-" + Observed.GetType().Name, m_ID);
				return;
			}
			var st = GameNet.NewStateStream();
			Serialize(mb, st, new NetMessageInfo { time = GameNet.Time, sender = GameNet.Player, view = m_ID });
			if (st.Size > 0) GameNet.SendState(this, st);
		}
		// HOTSPOTS S03: the observed script's OnSerializeNetworkView as a delegate bound once per script (was MethodInfo.Invoke
		// with a new object[] and a boxed NetMessageInfo per view per send and per received state). The method's own
		// exceptions are logged as Invoke's were (unwrapped).
		MonoBehaviour m_SerTarget; Action<NetStream, NetMessageInfo> m_Ser; System.Reflection.MethodInfo m_SerMethod;
		void Serialize(MonoBehaviour mb, NetStream st, NetMessageInfo info)
		{
			if (!ReferenceEquals(mb, m_SerTarget))
			{
				m_SerTarget = mb; m_Ser = null;
				m_SerMethod = UnityRuntime.Method(mb.GetType(), "OnSerializeNetworkView");
				if (m_SerMethod != null)
					try { m_Ser = (Action<NetStream, NetMessageInfo>)Delegate.CreateDelegate(typeof(Action<NetStream, NetMessageInfo>), mb, m_SerMethod); }
					catch (ArgumentException) { }   // another signature: reflection, as before
			}
			if (m_SerMethod == null) return;
			if (m_Ser != null) { try { m_Ser(st, info); } catch (Exception ex) { CW.Port.Log.Exception(ex); } return; }
			try { m_SerMethod.Invoke(mb, new object[] { st, info }); }
			catch (System.Reflection.TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
		}
		internal static void SendAllStates()
		{
			var l = s_ViewPool.Count > 0 ? s_ViewPool.Pop() : new List<NetView>();
			l.AddRange(s_All);
			try { foreach (var v in l) if (v) v.SendState(); }
			finally { Return(l); }
		}

		void Deliver(string name, object[] args, NetMessageInfo info, bool keepPassedInfo)
		{
			var comps = s_CompPool.Count > 0 ? s_CompPool.Pop() : new List<Component>();
			comps.AddRange(gameObject.m_Components);
			try { foreach (var c in comps) DeliverTo(c, name, args, info, keepPassedInfo); }
			finally { comps.Clear(); s_CompPool.Push(comps); }
		}
		static readonly Stack<List<Component>> s_CompPool = new();
		static void DeliverTo(Component c, string name, object[] args, NetMessageInfo info, bool keepPassedInfo)
		{
			{
				if (c is not MonoBehaviour mb) return;
				var m = UnityRuntime.Method(mb.GetType(), name); if (m == null) return;
				var ps = UnityRuntime.Params(m);   // HOTSPOTS H12: cached (GetParameters() allocates per call)
				var a = new object[ps.Length];
				for (int i = 0; i < ps.Length; i++)
				{
					bool nmi = ps[i].ParameterType == typeof(NetMessageInfo);
					a[i] = nmi && (!keepPassedInfo || i >= args.Length) ? info : i < args.Length ? args[i] : null;
				}
				try { m.Invoke(mb, a); } catch (System.Reflection.TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
			}
		}

		// NetworkView.SetScope: per-player relevance (the local player's flag gates local delivery)
		readonly HashSet<int> m_OutOfScope = new();
		internal bool InScope(int player) => !m_OutOfScope.Contains(player);
		bool m_ScopeForLocal = true;
		public void SetScope(int player, bool relevancy)
		{
			player = GameNet.Norm(player);
			if (player == GameNet.Player) m_ScopeForLocal = relevancy;
			if (relevancy) m_OutOfScope.Remove(player); else m_OutOfScope.Add(player);
		}
	}

	/// CW.Port.Network on ENetMultiplayerPeer. Polled on the main thread before Update (UnityRuntime), held while
	/// IsMessageQueueRunning is false; states sent after LateUpdate.
	public static partial class GameNet
	{
		public const int ServerId = (int)GD.MultiplayerPeer.TargetPeerServer;
		const byte MsgWelcome = 1, MsgRpc = 2, MsgState = 3, MsgKick = 4;

		static GD.ENetMultiplayerPeer s_Peer;
		static bool s_ClientLinked, s_Kicked, s_FailQueued;
		static int s_Local = ServerId, s_NextView = 1;
		static double s_TimeOffset, s_NextSend;
		// main-thread queue in arrival order: 'c' connected, 'd' disconnected, 'f' connect failed, 'm' message (NetNode RPC);
		// each entry carries the peer session it belongs to (a deferred disconnect of a closed peer must not hit the next one)
		static readonly Queue<(char kind, int peer, byte[] data, int session)> s_In = new();
		internal static int Session { get; private set; }
		internal static void Enqueue(char kind, int peer, byte[] data, int session = -1) => s_In.Enqueue((kind, peer, data, session < 0 ? Session : session));

		public static NetPeerType PeerType { get; private set; } = NetPeerType.Disconnected;
		public static bool IsServer => PeerType == NetPeerType.Server;
		public static bool IsClient => PeerType == NetPeerType.Client;
		public static int Player => s_Local;
		public static int[] Connections { get; private set; } = Array.Empty<int>();
		static double Clock => CW.Dev.Oracle.Clock ? CW.Dev.Oracle.VirtualSeconds : GD.Time.GetTicksUsec() / 1e6;   // --cw-oracle-clock: virtual (MatchServerRs oracle)
		/// clients: the server's clock (offset from the welcome)
		/// (RakNet: this machine's RakNet clock in seconds, incoming timestamps are converted to it)
		public static double Time => Raknet ? RakPeer.NowMs / 1000.0 : Clock + s_TimeOffset;
		public static float SendRate { get; set; } = 15f;
		public static bool IsMessageQueueRunning { get; set; } = true;
		internal static bool Active => s_Peer != null || s_Rak != null;
		internal static int Norm(int p) => p == 0 ? ServerId : p;

		public static NetViewId AllocateViewId()
			=> Raknet && PeerType != NetPeerType.Disconnected ? RakAllocateViewId() : new NetViewId { id = s_NextView++, owner = s_Local };
		internal static NetViewId SceneViewId(int id, bool scene) => new NetViewId { id = id, owner = ServerId, scene = scene };

		// ------------------------------------------------------------------ lifecycle
		/// Network.InitializeServer. If the port can't be opened the server still runs in-process (the local player +
		/// bots), so a single-player match never fails on a busy port.
		public static NetError InitializeServer(int maxConnections, int port)
		{
			Raknet = RaknetSwitch;   // hosting stays ENet unless --cw-transport raknet (a legacy session set it for its client)
			if (Raknet) RakListen(maxConnections, port);
			else
			{
				var p = new GD.ENetMultiplayerPeer();
				var err = p.CreateServer(port, maxConnections);
				if (err == GD.Error.Ok) { Attach(p); CW.Port.Log.Info($"[net] server listening on {port}"); }
				else CW.Port.Log.Warning($"[net] port {port} unavailable ({err}): in-process server only");
			}
			s_Local = ServerId; s_TimeOffset = 0;
			PeerType = NetPeerType.Server;
			UnityRuntime.BroadcastAll("OnServerInitialized");
			return NetError.NoError;
		}

		/// asynchronous like Unity: NoError now, then OnConnectedToServer or OnFailedToConnect
		/// legacy: what the host announced (HostInfo "proto" absent = original protocol). A join by address alone uses the last
		/// host list's entry for it, else --cw-transport raknet / Options > Legacy servers for a host not on this machine.
		public static NetError Connect(string ip, int port, bool? legacy = null)
		{
			if (PeerType != NetPeerType.Disconnected) return NetError.AlreadyConnectedToAnotherServer;
			Raknet = legacy ?? LegacyServers.KnownLegacy(ip, port) ?? (RaknetSwitch || (LegacyServers.Enabled && !IsLoopback(ip)));
			CW.Port.Log.Info($"[net] connect {ip}:{port}: {(Raknet ? "legacy (RakNet + PhysX)" : "new (ENet + Jolt)")}{(legacy.HasValue ? " as listed" : "")}");
			if (Raknet) return RakConnect(ip, port);
			var p = new GD.ENetMultiplayerPeer();
			var err = p.CreateClient(ip, port);
			PeerType = NetPeerType.Connecting;
			if (err != GD.Error.Ok)
			{
				CW.Port.Log.Warning($"[net] connect {ip}:{port} failed: {err}");
				Enqueue('f', 0, null);
				return NetError.NoError;
			}
			s_ClientLinked = false; s_Kicked = false; s_FailQueued = false;
			s_Local = p.GetUniqueId();   // ENet picks the client id at creation; view ids allocated from now on are ours
			Attach(p);
			return NetError.NoError;
		}
		static bool IsLoopback(string ip) => ip == "127.0.0.1" || ip == "localhost" || ip == "::1";
		/// NAT punch-through (GUID) is not available
		public static NetError ConnectGuid(string guid) => NetError.ConnectionFailed;

		static void Attach(GD.ENetMultiplayerPeer p)
		{
			Session++;
			s_Peer = p; Live.Clear();
			NetNode.I.Multiplayer.MultiplayerPeer = p;   // events and messages arrive through NetNode
		}

		static void Shutdown()
		{
			if (s_Trace) Trace("shutdown from " + string.Join(" < ", new System.Diagnostics.StackTrace(1).GetFrames().Take(12).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name)));
			var p = s_Peer; s_Peer = null;
			Session++;   // anything still queued or deferred for this peer is dropped
			if (p != null && NetNode.I.Multiplayer.MultiplayerPeer == p) NetNode.I.Multiplayer.MultiplayerPeer = null;
			p?.Close();
			RakShutdown();
			s_Local = ServerId; s_TimeOffset = 0;
			s_In.Clear();
		}

		public static void Disconnect()
		{
			bool wasServer = IsServer;
			Shutdown();
			Connections = Array.Empty<int>();
			PeerType = NetPeerType.Disconnected;
			if (wasServer) UnityRuntime.BroadcastAll("OnDisconnectedFromServer", NetDisconnection.Disconnected);   // Unity notifies the server itself too
		}

		/// Network.CloseConnection: the server drops the connection (OnPlayerDisconnected here, OnDisconnectedFromServer on that client)
		public static void CloseConnection(int target, bool sendDisconnectionNotification)
		{
			target = Norm(target);
			if (IsServer && target != ServerId && s_Peer != null)
			{
				Trace($"kick {target}");
				Send(target, Packet(MsgKick, _ => { }), true);
				s_Peer.DisconnectPeer(target);
			}
			RakClose(target, sendDisconnectionNotification);
			var list = Connections.Where(c => c != target).ToArray();
			if (list.Length == Connections.Length) return;
			Connections = list;
			if (IsServer) UnityRuntime.BroadcastAll("OnPlayerDisconnected", target);
			if (target == Player) { PeerType = NetPeerType.Disconnected; UnityRuntime.BroadcastAll("OnDisconnectedFromServer", NetDisconnection.Disconnected); }
		}

		static void SetDisconnected() { PeerType = NetPeerType.Disconnected; Connections = Array.Empty<int>(); Shutdown(); }

		// ------------------------------------------------------------------ peers
		/// Network.GetAveragePing: ENet's mean round-trip time (ms)
		public static int GetAveragePing(int peer)
		{
			if (Raknet) return RakAveragePing(Norm(peer));
			var pp = RemotePeer(peer);
			return pp == null ? 0 : (int)pp.GetStatistic(GD.ENetPacketPeer.PeerStatistic.RoundTripTime);
		}
		/// NetworkPlayer.ipAddress: the remote address; for the local player, its first non-loopback IPv4 address
		public static string Address(int peer)
		{
			peer = Norm(peer);
			if (peer == Player)
				return GD.IP.GetLocalAddresses().FirstOrDefault(a => a.Contains('.') && !a.StartsWith("127.")) ?? "127.0.0.1";
			if (Raknet) return RakAddress(peer);
			return RemotePeer(peer)?.GetRemoteAddress() ?? "";
		}
		/// only connected remote peers (ENet errors on any other id, e.g. the server asking about itself)
		static GD.ENetPacketPeer RemotePeer(int peer)
		{
			peer = Norm(peer);
			return s_Peer != null && peer != Player && Connections.Contains(peer) && Live.Contains(peer) ? s_Peer.GetPeer(peer) : null;
		}

		// ------------------------------------------------------------------ groups
		// level load: eNetwork switches groups off so stale RPCs from the previous level are dropped. Unity's default is
		// "everything enabled"; a local delivery has the local player as sender and receiver, so both directions are checked.
		static readonly Dictionary<int, bool> s_SendGroup = new();
		static readonly Dictionary<(int player, int group), bool> s_Send = new(), s_Recv = new();
		internal static bool SendAllowed(int group) => SendAllowedTo(Player, group);
		internal static bool SendAllowedTo(int target, int group)
			=> (!s_SendGroup.TryGetValue(group, out var g) || g) && (!s_Send.TryGetValue((target, group), out var v) || v);
		internal static bool RecvAllowedFrom(int sender, int group) => !s_Recv.TryGetValue((sender, group), out var v) || v;
		internal static bool RecvAllowed(int group) => RecvAllowedFrom(Player, group);
		public static void SetSendingEnabled(int player, int group, bool enabled) => s_Send[(Norm(player), group)] = enabled;
		public static void SetReceivingEnabled(int player, int group, bool enabled) => s_Recv[(Norm(player), group)] = enabled;

		// ------------------------------------------------------------------ main thread

		/// Unity processes incoming network messages before Update
		internal static void Poll()
		{
			var p = s_Peer;
			if (p != null)
			{
				if (s_Peer == p && PeerType == NetPeerType.Connecting && !s_ClientLinked
					&& !s_FailQueued && p.GetConnectionStatus() == GD.MultiplayerPeer.ConnectionStatus.Disconnected)
				{ s_FailQueued = true; Enqueue('f', 0, null); }
			}
			if (!IsMessageQueueRunning) return;
			RakPoll();
			int budget = 4096;
			while (budget-- > 0 && s_In.TryDequeue(out var e))
			{
				if (e.session != Session) continue;
				switch (e.kind)
				{
					case 'c':
						if (IsServer)
						{
							Trace($"accepted client {e.peer}");
							CW.Dev.Oracle.ClientJoined(e.peer);   // oracle
							Send(e.peer, Packet(MsgWelcome, w => w.PutDouble(Clock)), true);
							if (!Connections.Contains(e.peer)) Connections = Connections.Append(e.peer).ToArray();
							UnityRuntime.BroadcastAll("OnPlayerConnected", e.peer);
						}
						else s_ClientLinked = true;   // OnConnectedToServer waits for the welcome (clock)
						break;
					case 'f':
						UnityRuntime.BroadcastAll("OnFailedToConnect", NetError.ConnectionFailed);
						SetDisconnected();
						break;
					case 'd':
						if (IsServer)
						{
							Trace($"connection {e.peer} closed");
							int n = Connections.Length;
							Connections = Connections.Where(c => c != e.peer).ToArray();
							if (Connections.Length != n) UnityRuntime.BroadcastAll("OnPlayerDisconnected", e.peer);
						}
						else if (e.peer == ServerId)
						{
							bool wasConnected = IsClient, kicked = s_Kicked;
							SetDisconnected();
							if (wasConnected) UnityRuntime.BroadcastAll("OnDisconnectedFromServer", kicked ? NetDisconnection.Disconnected : NetDisconnection.LostConnection);
						}
						break;
					case 'm':
						Handle(e.peer, e.data);
						break;
				}
			}
		}

		static void Handle(int from, byte[] data)
		{
			if (CW.Dev.Oracle.Dumping) CW.Dev.Oracle.Wire("in", from, true, data);
			var r = new WireBuffer(data);   // HOTSPOTS S02
			byte type = r.GetU8();
			switch (type)
			{
				case MsgWelcome:
					s_TimeOffset = r.GetDouble() - Clock;
					PeerType = NetPeerType.Client;
					Connections = new[] { ServerId };
					UnityRuntime.BroadcastAll("OnConnectedToServer");
					break;
				case MsgKick:
					Trace("kicked by the server");
					s_Kicked = true;
					break;
				case MsgRpc:
				{
					int sender = r.Get32(), target = r.Get32();
					var view = ReadViewId(r);
					string name = r.GetUtf8String(); double time = r.GetDouble();
					var args = ReadArgs(r);
					if (s_Trace) Trace($"rpc in {name} from {sender} to {target} view {view.id}/{view.Owner} args [{string.Join(", ", args.Select(x => x is string str ? (str.Length > 80 ? str[..80] : str) : x?.ToString()))}]");
					if (IsServer && from != sender) return;   // clients can't speak for others
					if (IsServer && target != ServerId) { Send(target, data, true); return; }
					NetView.DeliverRemote(view, name, args, new NetMessageInfo { sender = sender, time = time, view = view });
					break;
				}
				case MsgState:
				{
					int sender = r.Get32();
					var view = ReadViewId(r);
					double time = r.GetDouble();
					bool reliable = r.GetU8() != 0;
					int payloadAt = r.Position;
					if (IsServer)
					{
						if (from != sender || view.Owner != sender) return;   // only a view's owner sends its state
						var v = NetView.Find(view);
						// HOTSPOTS S04: the packet converted for the engine once, not once per receiving player
						var wire = Prepared(data);
						try { foreach (var c in Connections) if (c != sender && (v == null || v.InScope(c))) Send(c, wire, reliable); }
						finally { wire.Dispose(); }
					}
					CountState("in", view);
					NetView.ReceiveState(view, () => new NetStream(data, payloadAt), new NetMessageInfo { sender = sender, time = time, view = view });
					break;
				}
			}
		}

		// ------------------------------------------------------------------ sending
		/// one message to one peer as a NetNode RPC (reliable: channel 0; otherwise unreliable-ordered on channel 1)
		/// peers ENet has right now (the disconnect event reaches Connections a frame later, see NetNode)
		internal static readonly HashSet<int> Live = new();
		static void Send(int peer, byte[] packet, bool reliable)
		{
			if (s_Peer == null || !Live.Contains(peer)) return;
			if (CW.Dev.Oracle.Dumping) CW.Dev.Oracle.Wire("out", peer, reliable, packet);
			NetNode.I.Send(peer, packet, reliable);
		}
		/// HOTSPOTS S04: a packet sent to several peers is converted to a Godot PackedByteArray once (Dispose after)
		static GD.Variant Prepared(byte[] packet) => GD.Variant.CreateFrom(packet);
		static void Send(int peer, GD.Variant packet, bool reliable)
		{
			if (s_Peer == null || !Live.Contains(peer)) return;
			if (CW.Dev.Oracle.Dumping) CW.Dev.Oracle.Wire("out", peer, reliable, packet.AsByteArray());
			NetNode.I.Send(peer, packet, reliable);
		}

		internal static void SendRpc(int target, NetViewId view, string name, object[] args)
		{
			Trace($"rpc out {name} to {target} view {view.id}/{view.Owner}");
			if (Raknet) { RakSendRpc(Norm(target), view, name, args); return; }
			byte[] packet;
			try
			{
				packet = Packet(MsgRpc, w =>
				{
					w.Put32(Player); w.Put32(target); WriteViewId(w, view); w.PutUtf8String(name); w.PutDouble(Time);
					WriteArgs(w, args);
				});
			}
			catch (NotSupportedException e)
			{
				// Unity 4 logs an unsupported RPC parameter and drops that call; the caller carries on
				CW.Port.Log.Error($"RPC {name}: {e.Message}");
				return;
			}
			// clients only talk to the server, which relays
			Send(IsServer ? target : ServerId, packet, true);
		}

		/// owner -> others: the server sends to every client in scope, a client to the server (which forwards)
		internal static void SendState(NetView v, NetStream st)
		{
			CountState("out", v.ViewId);
			if (Raknet) { RakSendState(v, st.bits); return; }
			bool reliable = v.StateSync != NetSync.Unreliable;
			var w = s_Scratch; w.Clear();
			w.PutU8(MsgState); w.Put32(Player); WriteViewId(w, v.ViewId); w.PutDouble(Time); w.PutU8(reliable ? (byte)1 : (byte)0); w.PutData(st.buf.Written);
			var packet = w.ToArray();
			if (IsServer)
			{
				var wire = Prepared(packet);   // HOTSPOTS S04: once per state, not per player
				try { foreach (var c in Connections) if (v.InScope(c) && SendAllowedTo(c, v.Group)) Send(c, wire, reliable); }
				finally { wire.Dispose(); }
			}
			else Send(ServerId, packet, reliable);
		}

		/// state sync tick (after LateUpdate): every 1/sendRate s each owned, observed view sends its state
		internal static void SendStates()
		{
			if (!Active || Connections.Length == 0 || SendRate <= 0) return;
			double now = Clock, period = 1.0 / SendRate;
			if (now < s_NextSend) return;
			// on schedule, not "now + period": a server frame of 50 ms (20 fps) turned 10 updates/s into ~6.7 (every 3rd frame)
			s_NextSend = now - s_NextSend > period ? now + period : s_NextSend + period;
			NetView.SendAllStates();
			s_Peer?.Host?.Flush();   // out now, not at the next frame's poll (up to a whole server frame later)
		}

		/// ENet's packet throttle drops unreliable packets (the state updates) on purpose while the round trip rises above
		/// its average; a server frame spike did that, and the client showed "high packet loss" for packets that never left.
		/// Unity/RakNet sent every update, so the throttle stays at full (deceleration 0).
		internal static void ConfigurePeer(int id)
		{
			if (Raknet || s_Peer == null) return;
			try { s_Peer.GetPeer(id)?.ThrottleConfigure(5000, 32, 0); }
			catch (Exception e) { CW.Port.Log.Warning($"[net] throttle config for {id}: {e.Message}"); }
		}

		/// --cw-debug client readout every 5 s: `[net-stat]` ENet round trip, the server updates received / missed (sequence
		/// gaps, what the "high packet loss" icon reacts to), prediction drops (the icon's other trigger), the game's halfPing
		internal static class Stat
		{
			internal static int MoveDrops;
			static int s_Last = -1, s_Got, s_Missed, s_Late;
			static double s_Next, s_HalfPingMax;
			internal static void Update(int seq, float halfPing)
			{
				if (s_Last >= 0 && seq > s_Last + 1) s_Missed += seq - s_Last - 1;
				else if (s_Last >= 0 && seq <= s_Last) s_Late++;
				s_Last = seq; s_Got++;
				s_HalfPingMax = Math.Max(s_HalfPingMax, halfPing);
				if (!CW.CWBoot.DebugMode || Clock < s_Next) return;
				if (s_Next > 0)
					CW.Port.Log.Info($"[net-stat] rtt {GetAveragePing(ServerId)} ms, updates {s_Got} missed {s_Missed} out-of-order {s_Late}, prediction drops {MoveDrops}, halfPing max {s_HalfPingMax * 1000:F0} ms");
				s_Next = Clock + 5; s_Got = s_Missed = s_Late = MoveDrops = 0; s_HalfPingMax = 0;
			}
		}

		static double s_NextFrame;
		/// the last frame's wait in PaceFrame (s): the [cw-fps] "cpu process" readout leaves it out
		internal static double LastPaceWait;
		/// Dedicated server (App.NetPaced): waits out the rest of the frame (App.targetFrameRate, 20 fps) itself instead of
		/// Godot's MaxFps sleep, serving ENet meanwhile, so incoming packets are read and acknowledged within ~1 ms instead
		/// of waiting up to a whole frame (the original ran RakNet on its own thread: its ping was the network's). Messages
		/// read here are only queued; the game still gets them at the next frame's Poll, as before.
		internal static void PaceFrame()
		{
			int fps = CW.Port.App.targetFrameRate;
			if (!CW.Port.App.NetPaced || fps <= 0 || CW.Dev.Oracle.Clock) return;   // --cw-oracle-clock: no waiting
			double period = 1.0 / fps, now = Clock;
			s_NextFrame += period;
			if (s_NextFrame < now || s_NextFrame > now + period) s_NextFrame = now;   // late (or first frame): no catch-up burst
			// HOTSPOTS S16: the multiplayer API and the ENet host fetched once per wait, not once per 1 ms poll (each fetch is an
			// engine call plus a wrapper lookup); the receive handlers only queue, so neither changes during the wait
			var peer = s_Peer; var mp = peer != null ? NetNode.I?.Multiplayer : null; var host = peer?.Host;
			while (true)
			{
				if (mp != null && ReferenceEquals(peer, s_Peer)) { mp.Poll(); host?.Flush(); }
				if (Clock >= s_NextFrame) break;
				System.Threading.Thread.Sleep(1);
			}
			LastPaceWait = Clock - now;
		}

		// ------------------------------------------------------------------ wire format
		// HOTSPOTS S02: packets are built in one reused C# buffer (main thread) and copied out at their exact size
		static readonly WireBuffer s_Scratch = new(256);
		static byte[] Packet(byte type, Action<WireBuffer> body)
		{
			var w = s_Scratch; w.Clear();
			w.PutU8(type); body(w);
			return w.ToArray();
		}

		internal static void WriteViewId(WireBuffer w, NetViewId v) { w.Put32(v.id); w.Put32(v.Owner); w.PutU8(v.scene ? (byte)1 : (byte)0); }
		internal static NetViewId ReadViewId(WireBuffer r) => new NetViewId { id = r.Get32(), owner = r.Get32(), scene = r.GetU8() != 0 };

		/// the types Unity 4 RPCs accept (+ a few more the game passes)
		static void WriteArgs(WireBuffer w, object[] args)
		{
			w.Put32(args.Length);
			foreach (var a in args)
			{
				switch (a)
				{
					case null: w.PutU8(0); break;
					case bool b: w.PutU8(1); w.PutU8(b ? (byte)1 : (byte)0); break;
					case int i: w.PutU8(2); w.Put32(i); break;
					case float f: w.PutU8(3); w.PutFloat(f); break;
					case string s: w.PutU8(4); w.PutUtf8String(s); break;
					case Vector3 v: w.PutU8(5); w.PutFloat(v.x); w.PutFloat(v.y); w.PutFloat(v.z); break;
					case Quaternion q: w.PutU8(6); w.PutFloat(q.x); w.PutFloat(q.y); w.PutFloat(q.z); w.PutFloat(q.w); break;
					case NetViewId id: w.PutU8(7); WriteViewId(w, id); break;
					case byte[] bytes: w.PutU8(9); w.Put32(bytes.Length); w.PutData(bytes); break;
					case short sh: w.PutU8(10); w.Put16(sh); break;
					case char ch: w.PutU8(11); w.PutU16(ch); break;
					case double d: w.PutU8(12); w.PutDouble(d); break;
					case long l: w.PutU8(13); w.Put64(l); break;
					case NetMessageInfo: w.PutU8(14); break;   // filled in by the receiver
					case int[] ints: w.PutU8(15); w.Put32(ints.Length); foreach (int x in ints) w.Put32(x); break;   // ClientNetPlayer SendAdditionalData
					default: throw new NotSupportedException("network argument type " + a.GetType());
				}
			}
		}

		static object[] ReadArgs(WireBuffer r)
		{
			int n = r.Get32();
			var a = new object[n];
			for (int i = 0; i < n; i++)
			{
				byte t = r.GetU8();
				a[i] = t switch
				{
					0 => null, 1 => r.GetU8() != 0, 2 => r.Get32(), 3 => r.GetFloat(), 4 => r.GetUtf8String(),
					5 => new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()),
					6 => new Quaternion(r.GetFloat(), r.GetFloat(), r.GetFloat(), r.GetFloat()),
					7 => ReadViewId(r), 9 => ReadBytes(r, r.Get32()),
					10 => r.Get16(), 11 => (char)r.GetU16(), 12 => r.GetDouble(), 13 => r.Get64(), 14 => (object)default(NetMessageInfo), 15 => ReadInts(r),
					_ => throw new System.IO.IOException("bad arg type " + t),
				};
			}
			return a;
		}
		static int[] ReadInts(WireBuffer r)
		{
			var v = new int[r.Get32()];
			for (int i = 0; i < v.Length; i++) v[i] = r.Get32();
			return v;
		}
		static byte[] ReadBytes(WireBuffer r, int n) => r.GetData(n);

		// ------------------------------------------------------------------ CW_NETLOG=1 trace
		static readonly bool s_Trace = CW.Dev.DevFlags.NetLog;
		internal static void Trace(string msg) { if (s_Trace) CW.Port.Log.Info($"[net] {RakNet.RakPeer.NowMs % 1000000} {msg}"); }
		static readonly Dictionary<string, int> s_StateCount = new();
		/// the flags ClientNetPlayer.Recieve requires before it applies server state
		static string GateFlags()
		{
			try { return $" gameLoading={Main.IsGameLoading} addLoaded={PrefabFactory.AddLoaded} loaderLoaded={SingletoneForm<Loader>.Instance?.IsGameLoaded}"; }
			catch (Exception e) { return " flags: " + e.GetType().Name; }
		}
		internal static void CountState(string what, NetViewId id)
		{
			if (!s_Trace) return;
			string k = what + " " + id.id + "/" + id.Owner;
			s_StateCount.TryGetValue(k, out int n); s_StateCount[k] = ++n;
			if (n == 1 || n == 50 || n % 500 == 0) Trace($"state {k} x{n}" + (what == "in" ? GateFlags() : ""));
		}
	}
}
