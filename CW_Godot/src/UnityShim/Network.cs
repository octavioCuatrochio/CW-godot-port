using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
	public enum NetworkPeerType { Disconnected = 0, Server = 1, Client = 2, Connecting = 3 }
	public enum NetworkConnectionError { NoError = 0, RSAPublicKeyMismatch = 21, InvalidPassword = 23, ConnectionFailed = 15, TooManyConnectedPlayers = 18, ConnectionBanned = 22, AlreadyConnectedToServer = 16, AlreadyConnectedToAnotherServer = -1, CreateSocketOrThreadFailure = -2, IncorrectParameters = -3, EmptyConnectTarget = -4, InternalDirectConnectFailed = -5, NATTargetNotConnected = 69, NATTargetConnectionLost = 71, NATPunchthroughFailed = 73 }
	public enum NetworkDisconnection { LostConnection = 20, Disconnected = 19 }
	public enum MasterServerEvent { RegistrationFailedGameName = 0, RegistrationFailedGameType = 1, RegistrationFailedNoServer = 2, RegistrationSucceeded = 3, HostListReceived = 4 }
	public enum NetworkStateSynchronization { Off = 0, ReliableDeltaCompressed = 1, Unreliable = 2 }
	public enum RPCMode { Server = 0, Others = 1, OthersBuffered = 5, All = 2, AllBuffered = 6 }
	public enum NetworkLogLevel { Off = 0, Informational = 1, Full = 3 }
	public enum ConnectionTesterStatus { Error = -2, Undetermined = -1, PrivateIPNoNATPunchthrough = 0, PrivateIPHasNATPunchThrough = 1, PublicIPIsConnectable = 2, PublicIPPortBlocked = 3, PublicIPNoServerStarted = 4, LimitedNATPunchthroughPortRestricted = 5, LimitedNATPunchthroughSymmetric = 6, NATpunchthroughFullCone = 7, NATpunchthroughAddressRestrictedCone = 8 }

	public struct NetworkPlayer : IEquatable<NetworkPlayer>
	{
		internal int index;
		public NetworkPlayer(string ip, int port) { index = 0; }
		public string ipAddress => "127.0.0.1";
		public int port => 0;
		public string guid => index.ToString();
		public string externalIP => "127.0.0.1";
		public int externalPort => 0;
		public static bool operator ==(NetworkPlayer a, NetworkPlayer b) => a.index == b.index;
		public static bool operator !=(NetworkPlayer a, NetworkPlayer b) => a.index != b.index;
		public bool Equals(NetworkPlayer o) => index == o.index;
		public override bool Equals(object o) => o is NetworkPlayer p && p.index == index;
		public override int GetHashCode() => index;
		public override string ToString() => index.ToString();
	}

	public struct NetworkViewID : IEquatable<NetworkViewID>
	{
		internal int id; internal int ownerIndex;
		/// a scene view (serialized m_ViewID.m_Type 1): its own id space, owned by the server (Unity: SceneViewID vs
		/// allocated ids)
		internal bool scene;
		public static NetworkViewID unassigned => new NetworkViewID { id = 0 };
		public bool isMine => ownerIndex == Network.player.index;
		public NetworkPlayer owner => new NetworkPlayer { index = ownerIndex };
		public static bool operator ==(NetworkViewID a, NetworkViewID b) => a.id == b.id && (a.id == 0 || (a.ownerIndex == b.ownerIndex && a.scene == b.scene));
		public static bool operator !=(NetworkViewID a, NetworkViewID b) => !(a == b);
		public bool Equals(NetworkViewID o) => this == o;
		public override bool Equals(object o) => o is NetworkViewID v && this == v;
		public override int GetHashCode() => id * 31 + ownerIndex * 2 + (scene ? 1 : 0);
		public override string ToString() => $"ViewID {id}";
	}

	public struct NetworkMessageInfo
	{
		internal double m_TimeStamp; internal NetworkPlayer m_Sender; internal NetworkViewID m_ViewID;
		public double timestamp => m_TimeStamp;
		public NetworkPlayer sender => m_Sender;
		public NetworkView networkView => NetworkView.Find(m_ViewID);
	}

	public sealed class BitStream
	{
		internal readonly List<object> m_Data = new(); internal int m_Read; internal bool m_Writing = true;
		public bool isReading => !m_Writing;
		public bool isWriting => m_Writing;
		void S<T>(ref T v) { if (m_Writing) m_Data.Add(v); else v = (T)m_Data[m_Read++]; }
		public void Serialize(ref bool v) => S(ref v);
		public void Serialize(ref char v) => S(ref v);
		public void Serialize(ref short v) => S(ref v);
		public void Serialize(ref int v) => S(ref v);
		public void Serialize(ref float v) => S(ref v);
		public void Serialize(ref float v, float maxDelta) => S(ref v);
		public void Serialize(ref Quaternion v) => S(ref v);
		public void Serialize(ref Quaternion v, float maxDelta) => S(ref v);
		public void Serialize(ref Vector3 v) => S(ref v);
		public void Serialize(ref Vector3 v, float maxDelta) => S(ref v);
		public void Serialize(ref NetworkPlayer v) => S(ref v);
		public void Serialize(ref NetworkViewID v) => S(ref v);
	}

	/// In-process network: every RPC is delivered locally to the NetworkView(s) with the same view ID.
	public sealed class NetworkView : Behaviour
	{
		static readonly List<NetworkView> s_All = new();
		NetworkViewID m_ID;
		public NetworkView() { s_All.Add(this); }
		internal override void DestroyNow() { s_All.Remove(this); base.DestroyNow(); }
		public Component observed { get; set; }
		public NetworkStateSynchronization stateSynchronization { get; set; } = NetworkStateSynchronization.ReliableDeltaCompressed;
		public NetworkViewID viewID { get => m_ID; set => m_ID = value; }
		public int group { get; set; }
		public bool isMine => m_ID.isMine;
		public NetworkPlayer owner => m_ID.owner;
		public static NetworkView Find(NetworkViewID viewID) => s_All.FirstOrDefault(v => v && v.m_ID == viewID);
		public void RPC(string name, RPCMode mode, params object[] args)
		{
			// local copy (All*, or Server while being the server) + remote targets
			bool self = mode == RPCMode.All || mode == RPCMode.AllBuffered || (mode == RPCMode.Server && Network.isServer);
			if (self && Network.SendAllowed(group) && Network.RecvAllowed(group) && m_ScopeForLocal) DeliverLocal(name, args);
			if (!NetTransport.Active) return;
			// client: the server is its only connection (Others/All relay to further clients is not used by the game)
			if (Network.isClient) { NetTransport.SendRpc(0, m_ID, name, args); return; }
			if (Network.isServer && mode != RPCMode.Server)
				foreach (var c in Network.connections) if (InScope(c.index) && Network.SendAllowedTo(c.index, group)) NetTransport.SendRpc(c.index, m_ID, name, args);
		}
		public void RPC(string name, NetworkPlayer target, params object[] args)
		{
			if (target.index == Network.player.index || !NetTransport.Active)
			{
				if (!Network.SendAllowed(group) || !Network.RecvAllowed(group) || !m_ScopeForLocal) return;
				DeliverLocal(name, args);
				return;
			}
			if (!Network.SendAllowedTo(target.index, group)) return;
			NetTransport.SendRpc(target.index, m_ID, name, args);
		}
		void DeliverLocal(string name, object[] args)
		{
			var info = new NetworkMessageInfo { m_TimeStamp = Network.time, m_Sender = Network.player, m_ViewID = m_ID };
			foreach (var v in s_All.Where(v => v && v.m_ID == m_ID).ToArray()) v.Deliver(name, args, info, keepPassedInfo: true);
		}
		/// an RPC from another peer (NetTransport.Pump): every NetworkView with this ID, receiving group enabled for the sender
		internal static void DeliverRemote(NetworkViewID id, string name, object[] args, NetworkMessageInfo info)
		{
			CW.CWBoot.Event("rpc " + name);   // dev switches: "@rpc <name>+<s>" triggers
			var views = s_All.Where(v => v && v.m_ID == id).ToArray();
			if (views.Length == 0) { Debug.LogWarning($"[net] RPC {name}: no NetworkView {id} (owner {id.ownerIndex})"); return; }
			foreach (var v in views) if (Network.RecvAllowedFrom(info.sender.index, v.group)) v.Deliver(name, args, info, keepPassedInfo: false);
		}
		/// state from the view's owner: OnSerializeNetworkView(BitStream reading, info) on the observed script
		internal static void ReceiveState(NetworkViewID id, object[] values, NetworkMessageInfo info)
		{
			if (!s_All.Any(v => v && v.m_ID == id && !v.isMine)) NetTransport.CountState("in-noview", id);
			foreach (var v in s_All.Where(v => v && v.m_ID == id && !v.isMine).ToArray())
			{
				if (!Network.RecvAllowedFrom(info.sender.index, v.group) || v.observed is not MonoBehaviour mb) continue;
				var st = new BitStream { m_Writing = false };
				st.m_Data.AddRange(values);
				v.Serialize(mb, st, info);
			}
		}
		/// owner side, every 1/sendRate s (Network.SendStates): OnSerializeNetworkView(BitStream writing)
		internal void SendState()
		{
			if (observed is not MonoBehaviour mb || stateSynchronization == NetworkStateSynchronization.Off || !isMine || m_ID.id == 0)
			{
				if (m_ID.id != 0 && isMine) NetTransport.CountState(observed == null ? "skip-noobserved" : "skip-" + observed.GetType().Name, m_ID);
				return;
			}
			var st = new BitStream { m_Writing = true };
			Serialize(mb, st, new NetworkMessageInfo { m_TimeStamp = Network.time, m_Sender = Network.player, m_ViewID = m_ID });
			if (st.m_Data.Count > 0) NetTransport.SendState(this, st.m_Data);
		}
		void Serialize(MonoBehaviour mb, BitStream st, NetworkMessageInfo info)
		{
			var m = UnityRuntime.Method(mb.GetType(), "OnSerializeNetworkView");
			if (m == null) return;
			try { m.Invoke(mb, new object[] { st, info }); }
			catch (System.Reflection.TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
		}
		internal static void SendAllStates() { foreach (var v in s_All.ToArray()) if (v) v.SendState(); }
		readonly HashSet<int> m_OutOfScope = new();
		internal bool InScope(int player) => !m_OutOfScope.Contains(player);
		void Deliver(string name, object[] args, NetworkMessageInfo info, bool keepPassedInfo)
		{
			foreach (var c in gameObject.m_Components.ToArray())
			{
				if (c is not MonoBehaviour mb) continue;
				var m = UnityRuntime.Method(mb.GetType(), name); if (m == null) continue;
				var ps = m.GetParameters();
				var a = new object[ps.Length];
				for (int i = 0; i < ps.Length; i++)
				{
					bool nmi = ps[i].ParameterType == typeof(NetworkMessageInfo);
					a[i] = nmi && (!keepPassedInfo || i >= args.Length) ? info : i < args.Length ? args[i] : null;
				}
				try { m.Invoke(mb, a); } catch (System.Reflection.TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex); }
			}
		}
		/// NetworkView.SetScope: per-player relevance. The loopback has one receiver (the local player), so only its flag is
		/// kept: a view scoped away from the local player does not deliver its RPCs/serialization here.
		internal bool m_ScopeForLocal = true;
		public void SetScope(NetworkPlayer player, bool relevancy)
		{
			if (player.index == Network.player.index) m_ScopeForLocal = relevancy;
			if (relevancy) m_OutOfScope.Remove(player.index); else m_OutOfScope.Add(player.index);
		}
		internal bool RelevantToLocal => m_ScopeForLocal;
	}

	public static class Network
	{
		static int s_NextView = 1;
		public static NetworkPeerType peerType { get; internal set; } = NetworkPeerType.Disconnected;
		public static bool isServer => peerType == NetworkPeerType.Server;
		public static bool isClient => peerType == NetworkPeerType.Client;
		public static NetworkPlayer player => new NetworkPlayer { index = NetTransport.LocalIndex };
		public static NetworkPlayer[] connections { get; internal set; } = Array.Empty<NetworkPlayer>();
		public static double time => NetTransport.Clock + NetTransport.TimeOffset;   // clients: the server's clock (offset from the welcome)
		public static float sendRate { get; set; } = 15f;
		public static bool isMessageQueueRunning { get; set; } = true;
		public static string incomingPassword { get; set; } = "";
		public static NetworkLogLevel logLevel { get; set; }
		public static int minimumAllocatableViewIDs { get; set; } = 100;
		public static int maxConnections { get; set; } = 32;
		public static string natFacilitatorIP { get; set; } = "";
		public static int natFacilitatorPort { get; set; }
		public static string connectionTesterIP { get; set; } = "";
		public static int connectionTesterPort { get; set; }
		public static string proxyIP { get; set; } = "";
		public static int proxyPort { get; set; }
		public static bool useProxy { get; set; }
		public static NetworkViewID AllocateViewID() => new NetworkViewID { id = s_NextView++, ownerIndex = player.index };
		/// listens for port clients (NetTransport). If the socket can't be opened the server still runs in-process
		/// (the local player + bots, as before), so a single-player match never fails on a busy port.
		public static NetworkConnectionError InitializeServer(int connections, int listenPort)
		{
			maxConnections = connections;
			if (NetTransport.Listen(listenPort) != NetworkConnectionError.NoError) Debug.LogWarning($"[net] port {listenPort} unavailable: in-process server only");
			peerType = NetworkPeerType.Server;
			UnityRuntime.BroadcastAll("OnServerInitialized");
			return NetworkConnectionError.NoError;
		}
		public static NetworkConnectionError InitializeServer(int connections, int listenPort, bool useNat) => InitializeServer(connections, listenPort);
		/// asynchronous like Unity: NoError now, then OnConnectedToServer or OnFailedToConnect
		public static NetworkConnectionError Connect(string IP, int remotePort)
		{
			if (peerType != NetworkPeerType.Disconnected) return NetworkConnectionError.AlreadyConnectedToAnotherServer;
			peerType = NetworkPeerType.Connecting;
			NetTransport.Connect(IP, remotePort);
			return NetworkConnectionError.NoError;
		}
		public static NetworkConnectionError Connect(string IP, int remotePort, string password) => Connect(IP, remotePort);
		public static NetworkConnectionError Connect(string GUID) => NetworkConnectionError.ConnectionFailed;   // NAT punch-through: not available
		public static NetworkConnectionError Connect(string GUID, string password) => NetworkConnectionError.ConnectionFailed;
		public static NetworkConnectionError Connect(string[] IPs, int remotePort) => IPs != null && IPs.Length > 0 ? Connect(IPs[0], remotePort) : NetworkConnectionError.ConnectionFailed;
		public static NetworkConnectionError Connect(HostData hostData) => Connect(hostData.ip, hostData.port);
		public static NetworkConnectionError Connect(HostData hostData, string password) => Connect(hostData.ip, hostData.port);
		public static void Disconnect()
		{
			bool wasServer = isServer;
			NetTransport.Shutdown();
			connections = Array.Empty<NetworkPlayer>();
			peerType = NetworkPeerType.Disconnected;
			if (wasServer) UnityRuntime.BroadcastAll("OnDisconnectedFromServer", NetworkDisconnection.Disconnected);   // Unity notifies the server itself too
		}
		internal static void AddConnection(NetworkPlayer p) { if (!connections.Contains(p)) connections = connections.Append(p).ToArray(); }
		internal static bool RemoveConnection(NetworkPlayer p) { int n = connections.Length; connections = connections.Where(c => c != p).ToArray(); return connections.Length != n; }
		internal static void SetClient() { peerType = NetworkPeerType.Client; connections = new[] { new NetworkPlayer { index = 0 } }; }
		internal static void SetDisconnected() { peerType = NetworkPeerType.Disconnected; connections = Array.Empty<NetworkPlayer>(); NetTransport.Shutdown(); }
		/// state sync tick (after LateUpdate): every 1/sendRate s each owned, observed view sends OnSerializeNetworkView data
		static double s_NextSend;
		internal static void SendStates()
		{
			if (!NetTransport.Active || connections.Length == 0 || sendRate <= 0) return;
			if (NetTransport.Clock < s_NextSend) return;
			s_NextSend = NetTransport.Clock + 1.0 / sendRate;
			NetworkView.SendAllStates();
		}
		public static void Disconnect(int timeout) => Disconnect();
		public static void CloseConnection(NetworkPlayer target, bool sendDisconnectionNotification)
		{
			// Unity: the server drops the connection (OnPlayerDisconnected on the server, OnDisconnectedFromServer on that
			// client). The offline loopback has no entries in Network.connections, so this runs only if one is added.
			if (isServer && target.index != 0) NetTransport.Kick(target.index);
			var list = connections.Where(c => c != target).ToArray();
			if (list.Length == connections.Length) return;
			connections = list;
			if (isServer) UnityRuntime.BroadcastAll("OnPlayerDisconnected", target);
			if (target.index == player.index) { peerType = NetworkPeerType.Disconnected; UnityRuntime.BroadcastAll("OnDisconnectedFromServer", NetworkDisconnection.Disconnected); }
		}
		// RPC group gating (level-load: eNetwork switches groups off so stale RPCs from the previous level are dropped).
		// Unity's defaults are "everything enabled"; the loopback delivers each RPC once, so the local player is both sender
		// and receiver and both directions are checked.
		static readonly Dictionary<int, bool> s_SendGroup = new();
		static readonly Dictionary<(int player, int group), bool> s_Send = new(), s_Recv = new();
		internal static bool SendAllowed(int group)
			=> (!s_SendGroup.TryGetValue(group, out var g) || g) && (!s_Send.TryGetValue((player.index, group), out var v) || v);
		internal static bool SendAllowedTo(int target, int group)
			=> (!s_SendGroup.TryGetValue(group, out var g) || g) && (!s_Send.TryGetValue((target, group), out var v) || v);
		internal static bool RecvAllowedFrom(int sender, int group)
			=> !s_Recv.TryGetValue((sender, group), out var v) || v;
		internal static bool RecvAllowed(int group)
			=> !s_Recv.TryGetValue((player.index, group), out var v) || v;
		public static void SetSendingEnabled(int group, bool enabled) => s_SendGroup[group] = enabled;
		public static void SetSendingEnabled(NetworkPlayer p, int group, bool enabled) => s_Send[(p.index, group)] = enabled;
		public static void SetReceivingEnabled(NetworkPlayer p, int group, bool enabled) => s_Recv[(p.index, group)] = enabled;
		public static void SetLevelPrefix(int prefix) { }
		public static void RemoveRPCs(NetworkPlayer playerToRemove) { }
		public static void RemoveRPCs(NetworkViewID viewID) { }
		public static void RemoveRPCsInGroup(int group) { }
		public static void DestroyPlayerObjects(NetworkPlayer playerToDestroy) { }
		public static void Destroy(NetworkViewID viewID) { var v = NetworkView.Find(viewID); if (v) Object.Destroy(v.gameObject); }
		public static void Destroy(GameObject gameObject) => Object.Destroy(gameObject);
		public static Object Instantiate(Object prefab, Vector3 position, Quaternion rotation, int group) => Object.Instantiate(prefab, position, rotation);
		public static int GetAveragePing(NetworkPlayer player) => 0;
		public static int GetLastPing(NetworkPlayer player) => 0;
		public static bool HavePublicAddress() => false;
		public static ConnectionTesterStatus TestConnection() => ConnectionTesterStatus.PublicIPIsConnectable;
		public static ConnectionTesterStatus TestConnection(bool forceTest) => ConnectionTesterStatus.PublicIPIsConnectable;
	}

	public sealed class HostData
	{
		public bool useNat { get; set; }
		public string gameType { get; set; } = "";
		public string gameName { get; set; } = "";
		public int connectedPlayers { get; set; }
		public int playerLimit { get; set; }
		public string[] ip { get; set; } = Array.Empty<string>();
		public int port { get; set; }
		public bool passwordProtected { get; set; }
		public string comment { get; set; } = "";
		public string guid { get; set; } = "";
	}
	public static class MasterServer
	{
		public static string ipAddress { get; set; } = "";
		public static int port { get; set; }
		public static int updateRate { get; set; }
		public static bool dedicatedServer { get; set; }
		public static void RequestHostList(string gameTypeName) { }
		public static HostData[] PollHostList() => Array.Empty<HostData>();
		public static void RegisterHost(string gameTypeName, string gameName, string comment = "") { }
		public static void UnregisterHost() { }
		public static void ClearHostList() { }
	}
	public sealed class Ping
	{
		public Ping(string address) { ip = address; }
		public bool isDone => true;
		public int time => 0;
		public string ip { get; }
		public void DestroyPing() { }
	}
}
