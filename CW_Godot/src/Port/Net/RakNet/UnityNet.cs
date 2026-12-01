using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using CW.Net.RakNet;
using CW.Port;
using GD = Godot;

// Unity 4's legacy networking on top of RakNet, wire compatible with CWClient.exe (--cw-transport raknet): join
// (FUN_00626000 / FUN_00626460), script RPCs (FUN_0062b250 / FUN_0062b760), state sync (FUN_00622440 / FUN_0062ac80),
// view IDs (FUN_0062c4c0 / FUN_0062c870). Layouts: HISTORY.md (RAKNET). Port player ids: server = ServerId, Unity player n = n + 1.
namespace CW.Net
{
	public static partial class GameNet
	{
		const byte IdRpcMap = 0x07, IdRpc = 0x0b, IdTimestamp = 0x1b, IdStateUpdate = 0x7f, IdInitialState = 0x80,
			IdInitClient = 0x81, IdRemoveRpcs = 0x82, IdClientInit = 0x83;
		const uint UnityProtocol = 1;
		const int BatchSize = 50;
		const int MinViewIds = 10;   // Main: Network.minimumAllocatableViewIDs = 10
		const string RequestBatch = "__RPCRequestViewIDBatch", ReceiveBatch = "__RPCReceiveViewIDBatch";

		/// --cw-transport raknet on the command line (both server and client); a client also uses RakNet for one connection
		/// when Options > Legacy servers is on (decided per Connect, while disconnected)
		internal static readonly bool RaknetSwitch = TransportSwitch();
		internal static bool Raknet = RaknetSwitch;
		static bool TransportSwitch()
		{
			var args = GD.OS.GetCmdlineUserArgs();
			int i = Array.IndexOf(args, "--cw-transport");
			return i >= 0 && i + 1 < args.Length && args[i + 1] == "raknet";
		}

		static RakPeer s_Rak;
		static int s_RakServer, s_LastPlayer;
		static readonly Dictionary<int, int> s_RakOf = new(), s_PlayerOf = new();   // player <-> RakNet peer (server)
		// view ID batches: the server knows every batch's owner, a client only its own
		static readonly List<int> s_BatchOwner = new();
		static readonly HashSet<int> s_MyBatches = new();
		static readonly List<(int next, int count)> s_FreeIds = new();
		static int s_PendingBatches;
		/// (view, player) pairs whose initial state has been sent
		static readonly HashSet<(NetView view, int player)> s_Initialised = new();

		static void RakShutdown()
		{
			var p = s_Rak; s_Rak = null;
			p?.Dispose();
			s_RakServer = 0; s_LastPlayer = 0; s_PendingBatches = 0;
			s_RakOf.Clear(); s_PlayerOf.Clear(); s_BatchOwner.Clear(); s_MyBatches.Clear(); s_FreeIds.Clear(); s_Initialised.Clear();
		}

		static void RakListen(int maxConnections, int port)
		{
			if (s_Trace) RakPeer.Trace = Trace;
			RakShutdown();
			Session++;
			AddServerBatch();   // the server's own batch 0
			try { s_Rak = RakPeer.Listen(port, maxConnections); CW.Port.Log.Info($"[net] RakNet server listening on {port}"); }
			catch (SocketException e) { CW.Port.Log.Warning($"[net] port {port} unavailable ({e.SocketErrorCode}): in-process server only"); }
		}

		static NetError RakConnect(string ip, int port)
		{
			RakShutdown();
			Session++;
			PeerType = NetPeerType.Connecting;
			if (s_Trace) RakPeer.Trace = Trace;
			try { s_Rak = RakPeer.Connect(ip, port, "", out s_RakServer); }
			catch (Exception e) when (e is SocketException || e is InvalidOperationException || e is ArgumentException)
			{
				CW.Port.Log.Warning($"[net] connect {ip}:{port} failed: {e.Message}");
				Enqueue('f', 0, null);
			}
			return NetError.NoError;
		}

		static bool RakPeerFor(int player, out int rak)
		{
			rak = s_RakServer;
			return IsServer ? s_RakOf.TryGetValue(player, out rak) : player == ServerId && s_Rak != null;
		}
		static void RakClose(int target, bool notify)
		{
			if (s_Rak == null || !RakPeerFor(target, out int rak)) return;
			s_Rak.Close(rak, notify);
			Forget(target);
		}
		static void Forget(int player)
		{
			if (s_RakOf.Remove(player, out int rak)) s_PlayerOf.Remove(rak);
			s_Initialised.RemoveWhere(x => x.player == player);
		}
		static int RakAveragePing(int peer) => s_Rak != null && RakPeerFor(peer, out int rak) ? s_Rak.AveragePing(rak) : -1;
		static string RakAddress(int peer) => s_Rak != null && RakPeerFor(peer, out int rak) ? s_Rak.Address(rak)?.Address.ToString() ?? "" : "";

		// ------------------------------------------------------------------ view IDs
		static void AddBatch(int batch) => s_FreeIds.Add(batch == 0 ? (1, BatchSize - 1) : (batch * BatchSize, BatchSize));
		static int NewBatch(int owner) { s_BatchOwner.Add(owner); return s_BatchOwner.Count - 1; }
		static void AddServerBatch() => AddBatch(NewBatch(ServerId));

		static NetViewId RakAllocateViewId()
		{
			int available = s_FreeIds.Sum(r => r.count) + s_PendingBatches * BatchSize;
			for (int n = available < MinViewIds ? (MinViewIds - available - 1) / BatchSize + 1 : 0; n > 0; n--)
			{
				if (IsServer) AddServerBatch();
				else { s_PendingBatches++; RakInternalRpc(ServerId, RequestBatch, new RakBits()); }
			}
			if (s_FreeIds.Count == 0) { CW.Port.Log.Error("[net] no view ID left to allocate"); return default; }
			var (next, count) = s_FreeIds[0];
			if (count == 1) s_FreeIds.RemoveAt(0); else s_FreeIds[0] = (next + 1, count - 1);
			return new NetViewId { id = next, owner = s_Local };
		}

		static int ViewOwner(int id)
		{
			int batch = id / BatchSize;
			if (IsServer) return batch >= 0 && batch < s_BatchOwner.Count ? s_BatchOwner[batch] : -1;
			return s_MyBatches.Contains(batch) ? Player : ServerId;
		}

		/// NetworkViewID: 16 or 32 bits, the numbers little-endian
		internal static void WriteViewId(RakBits w, NetViewId v)
		{
			void Number(int value, int n) => w.WriteBits(BitConverter.GetBytes(value), n);
			if (v.scene)
			{
				bool large = v.id >= 0x400;
				w.WriteBit(large); w.WriteBit(false); if (large) w.WriteBit(false);
				Number(0, large ? 15 : 4); Number(v.id, large ? 14 : 10);   // level prefix 0: the only scene view (Peer) exists before the original sets prefix 1
			}
			else
			{
				bool large = v.id >= 0x4000;
				w.WriteBit(large); if (large) w.WriteBit(false); w.WriteBit(true);
				Number(v.id, large ? 29 : 14);
			}
		}
		internal static NetViewId ReadViewId(RakBits r)
		{
			int Number(int n) { var a = r.ReadBits(n); Array.Resize(ref a, 4); return BitConverter.ToInt32(a, 0); }
			bool large = r.ReadBit();
			if (large && r.ReadBit()) throw new RakException("64-bit view ID");
			if (!r.ReadBit()) { Number(large ? 15 : 4); return new NetViewId { id = Number(large ? 14 : 10), owner = ServerId, scene = true }; }
			int id = Number(large ? 29 : 14);
			return new NetViewId { id = id, owner = id == 0 ? 0 : ViewOwner(id) };
		}

		// ------------------------------------------------------------------ sending
		static void RakSend(int player, RakBits message, RakReliabilityType reliability = RakReliabilityType.ReliableOrdered)
		{
			if (s_Rak != null && RakPeerFor(player, out int rak)) s_Rak.Send(rak, message.ToArray(), message.BitLength, reliability);
		}

		static RakBits Timestamped(double time)
		{
			var w = new RakBits();
			w.WriteByte(IdTimestamp); w.WriteUInt64((ulong)(time * 1000));
			return w;
		}

		/// RakPeer::RPC with the name sent in full (the original accepts that on every call)
		static void RpcBody(RakBits w, string name, RakBits payload)
		{
			w.WriteByte(IdRpc);
			w.WriteBit(true); w.WriteString(name, 0x100);
			w.WriteBit(false);                                  // not blocking
			w.WriteCompressedUInt32((uint)payload.BitLength);
			w.WriteBit(false);                                  // no NetworkID
			if (payload.BitLength > 0) w.WriteBits(payload.ToArray(), payload.BitLength, false);
			else w.WriteCompressedUInt32(0);
		}
		static void RakInternalRpc(int target, string name, RakBits payload)
		{
			var w = new RakBits(); RpcBody(w, name, payload);
			RakSend(target, w);
		}

		/// RPC arguments are in the original game's world on the wire (WireSpace). Every Vector3 the game's RPCs carry is a position or a
		/// force direction (x mirrored) except SpawnFromServer's second one, the spawn's Euler angles, which cross unchanged.
		/// `index` counts the call's Vector3 arguments in order; the reflection is its own inverse, so one call serves both sides.
		static Vector3 WireVector(string rpc, int index, Vector3 v)
		{
			if (!WireSpace.On || (rpc == "SpawnFromServer" && index == 1)) return v;
			return WireSpace.Pos(v);
		}

		static void RakSendRpc(int target, NetViewId view, string name, object[] args)
		{
			var p = new RakBits();
			WriteViewId(p, view);
			p.WriteBits(new byte[] { 3 }, 3);                   // mode: one player
			bool relayed = !IsServer && target != ServerId;     // the server passes it on
			p.WriteBit(relayed);
			if (relayed) p.WriteInt32(target - 1);
			int vecIndex = 0;   // which Vector3 argument this is (WireVector)
			foreach (var a in args)
			{
				switch (a)
				{
					case bool b: p.WriteBit(b); break;
					case int i: p.WriteInt32(i); break;
					case float f: p.WriteSingle(f); break;
					case string s: p.WriteString(s, 0x1000); break;
					case Vector3 v: { var wv = WireVector(name, vecIndex++, v); p.WriteSingle(wv.x); p.WriteSingle(wv.y); p.WriteSingle(wv.z); break; }
					case Quaternion q: p.WriteSingle(q.x); p.WriteSingle(q.y); p.WriteSingle(q.z); p.WriteSingle(q.w); break;
					case NetViewId id: WriteViewId(p, id); break;
					case byte[] bytes: p.WriteInt32(bytes.Length); p.WriteBytes(bytes); break;
					// original quirk: the element count, then that many bytes of the array
					case int[] ints:
						p.WriteInt32(ints.Length);
						var raw = new byte[ints.Length]; Buffer.BlockCopy(ints, 0, raw, 0, raw.Length); p.WriteBytes(raw);
						break;
					case NetMessageInfo: break;                 // filled in by the receiver
					default: CW.Port.Log.Error($"RPC {name}: unsupported parameter {a?.GetType().Name ?? "null"}"); return;
				}
			}
			var w = Timestamped(Time); RpcBody(w, name, p);
			RakSend(IsServer ? target : ServerId, w);
		}

		/// the first state a player gets of a view is reliable (0x80), later ones unreliable sequenced
		static void RakSendState(NetView v, RakBits values)
		{
			if (v.StateSync != NetSync.Unreliable) { WarnOnce("reliable delta state sync is not implemented (the game uses unreliable)"); return; }
			var targets = IsServer ? Connections.Where(c => v.InScope(c) && SendAllowedTo(c, v.Group)).ToArray() : new[] { ServerId };
			foreach (var t in targets) RakStateTo(t, v, v.ViewId, values, Time);
		}
		static void RakStateTo(int target, NetView v, NetViewId id, RakBits values, double time)
		{
			bool first = v != null && s_Initialised.Add((v, target));
			var w = Timestamped(time);
			w.WriteByte(first ? IdInitialState : IdStateUpdate);
			WriteViewId(w, id);
			var rest = values.Fork();
			int n = rest.Remaining;
			w.WriteBits(rest.ReadBits(n, false), n, false);
			RakSend(target, w, first ? RakReliabilityType.ReliableOrdered : RakReliabilityType.UnreliableSequenced);
		}

		static readonly HashSet<string> s_Warned = new();
		static void WarnOnce(string text) { if (s_Warned.Add(text)) CW.Port.Log.Warning("[net] " + text); }

		internal static NetStream NewStateStream() => Raknet ? new NetStream(new RakBits(), true) : new NetStream();

		// ------------------------------------------------------------------ receiving (main thread, from Poll)
		static void RakPoll()
		{
			var p = s_Rak;
			for (int budget = 4096; p != null && p == s_Rak && IsMessageQueueRunning && budget > 0 && p.TryReceive(out var e); budget--)
			{
				switch (e.Type)
				{
					case RakEventType.Connected:
						if (IsServer) break;                       // the client announces its protocol version next
						var init = new RakBits(); init.WriteByte(IdClientInit); init.WriteUInt32(UnityProtocol);
						RakSend(ServerId, init);
						break;
					case RakEventType.ConnectFailed:
						Trace($"connect failed: {e.Failure}");
						UnityRuntime.BroadcastAll("OnFailedToConnect", e.Failure > 0 ? (NetError)(int)e.Failure : NetError.ConnectionFailed);
						SetDisconnected();
						break;
					case RakEventType.Disconnected:
						RakLost(e.Peer, e.Lost);
						break;
					case RakEventType.Message:
						try { RakMessage(e.Peer, new RakBits(e.Data, 0, e.Bits)); }
						catch (RakException ex) { CW.Port.Log.Warning($"[net] bad message from peer {e.Peer}: {ex.Message}"); }
						break;
				}
			}
		}

		static void RakLost(int rak, bool lost)
		{
			if (IsServer)
			{
				if (!s_PlayerOf.TryGetValue(rak, out int player)) return;
				Trace($"connection {player} closed");
				Forget(player);
				Connections = Connections.Where(c => c != player).ToArray();
				UnityRuntime.BroadcastAll("OnPlayerDisconnected", player);
				return;
			}
			bool joined = IsClient;
			if (!joined) UnityRuntime.BroadcastAll("OnFailedToConnect", NetError.ConnectionFailed);
			SetDisconnected();
			if (joined) UnityRuntime.BroadcastAll("OnDisconnectedFromServer", lost ? NetDisconnection.LostConnection : NetDisconnection.Disconnected);
		}

		static void RakMessage(int rak, RakBits r)
		{
			byte id = r.ReadByte();
			double time = Time;
			if (id == IdTimestamp) { time = r.ReadUInt64() / 1000.0; id = r.ReadByte(); }
			if (IsServer && id == IdClientInit) { RakAccept(rak, r); return; }
			int sender = ServerId;
			if (IsServer && !s_PlayerOf.TryGetValue(rak, out sender)) return;
			switch (id)
			{
				case IdInitClient when !IsServer && PeerType == NetPeerType.Connecting: RakJoined(r); break;
				case IdRpc: RakRpc(sender, r, time); break;
				case IdStateUpdate or IdInitialState when IsServer || IsClient: RakState(sender, r, time); break;
				case IdRpcMap or IdRemoveRpcs: break;       // names are always sent in full; nothing is buffered
				default: WarnOnce($"unhandled message 0x{id:x2}"); break;
			}
		}

		/// server: a client's protocol version arrives; give it a player number and view IDs
		static void RakAccept(int rak, RakBits r)
		{
			if (s_PlayerOf.ContainsKey(rak)) return;
			Trace($"network protocol version {r.ReadUInt32()} connected");
			int number = ++s_LastPlayer, player = number + 1;
			s_PlayerOf[rak] = player; s_RakOf[player] = rak;
			int batches = (MinViewIds - 1) / BatchSize + 1;
			var w = new RakBits();
			w.WriteByte(IdInitClient); w.WriteUInt32(UnityProtocol); w.WriteUInt32(0); w.WriteUInt32((uint)number);
			w.WriteUInt32(BatchSize); w.WriteUInt32((uint)batches);
			for (int i = 0; i < batches; i++) w.WriteUInt32((uint)NewBatch(player));
			RakSend(player, w);
			Connections = Connections.Append(player).ToArray();
			UnityRuntime.BroadcastAll("OnPlayerConnected", player);
		}

		static void RakJoined(RakBits r)
		{
			r.ReadUInt32(); r.ReadUInt32();               // protocol version, the server's player number (0)
			int number = r.ReadInt32(), size = r.ReadInt32(), batches = r.ReadInt32();
			if (size != BatchSize || batches < 0 || batches > 64) throw new RakException($"view ID batches {batches} x {size}");
			s_Local = number + 1;
			for (int i = 0; i < batches; i++) { int b = r.ReadInt32(); s_MyBatches.Add(b); AddBatch(b); }
			PeerType = NetPeerType.Client;
			Connections = new[] { ServerId };
			UnityRuntime.BroadcastAll("OnConnectedToServer");
		}

		static void RakRpc(int sender, RakBits r, double time)
		{
			if (!r.ReadBit()) { WarnOnce("RPC with a name index that was never announced"); return; }
			string name = r.ReadString(0x100);
			r.ReadBit();                                    // blocking
			uint length = r.ReadCompressedUInt32();
			if (r.ReadBit()) { WarnOnce("RPC with a NetworkID"); return; }
			if (length > (uint)r.Remaining) throw new RakException("RPC length");
			var p = new RakBits(r.ReadBits((int)length, false), 0, (int)length);

			if (name == RequestBatch)
			{
				if (!IsServer) return;
				var reply = new RakBits(); reply.WriteUInt32((uint)NewBatch(sender));
				RakInternalRpc(sender, ReceiveBatch, reply);
				return;
			}
			if (name == ReceiveBatch)
			{
				if (IsServer) return;
				int b = p.ReadInt32(); s_MyBatches.Add(b); AddBatch(b); s_PendingBatches--;
				return;
			}
			if (name.StartsWith("__RPC")) { WarnOnce(name + " is not implemented (the game never calls it)"); return; }

			var view = ReadViewId(p);
			int mode = p.ReadBits(3)[0] & 3;
			if (mode == 3 && p.ReadBit())
			{
				int target = p.ReadInt32() + 1;             // pass on to the player it names
				if (!IsServer || !s_RakOf.ContainsKey(target)) return;
				var forward = new RakBits();
				WriteViewId(forward, view); forward.WriteBits(new byte[] { 3 }, 3); forward.WriteBit(false);
				int n = p.Remaining; forward.WriteBits(p.ReadBits(n, false), n, false);
				var w = Timestamped(time); RpcBody(w, name, forward);
				RakSend(target, w);
				return;
			}
			if (IsServer && (mode == 1 || mode == 2))       // "others" / "all": the server relays
				foreach (var c in Connections)
				{
					if (c == sender) continue;
					var w = Timestamped(time); RpcBody(w, name, p.Whole());
					RakSend(c, w);
				}

			// the wire carries no types: they are the receiving method's
			var method = NetView.All.Where(v => v.ViewId == view)
				.SelectMany(v => v.gameObject.m_Components.OfType<MonoBehaviour>())
				.Select(c => UnityRuntime.Method(c.GetType(), name)).FirstOrDefault(m => m != null);
			if (method == null) { CW.Port.Log.Warning($"[net] RPC {name}: no NetworkView {view} (owner {view.Owner}) with that method"); return; }
			var parameters = method.GetParameters();
			var args = new object[parameters.Length];
			int vecIn = 0;
			for (int i = 0; i < parameters.Length; i++)
			{
				var t = parameters[i].ParameterType;
				if (t == typeof(bool)) args[i] = p.ReadBit();
				else if (t == typeof(int)) args[i] = p.ReadInt32();
				else if (t == typeof(float)) args[i] = p.ReadSingle();
				else if (t == typeof(string)) args[i] = p.ReadString(0x1000);
				else if (t == typeof(Vector3)) args[i] = WireVector(name, vecIn++, new Vector3(p.ReadSingle(), p.ReadSingle(), p.ReadSingle()));
				else if (t == typeof(Quaternion)) args[i] = new Quaternion(p.ReadSingle(), p.ReadSingle(), p.ReadSingle(), p.ReadSingle());
				else if (t == typeof(NetViewId)) args[i] = ReadViewId(p);
				else if (t == typeof(byte[])) args[i] = p.ReadBytes(p.ReadInt32());
				else if (t == typeof(int[])) { p.ReadBytes(p.ReadInt32()); args[i] = Array.Empty<int>(); }   // SendAdditionalData is empty
				else if (t != typeof(NetMessageInfo)) { CW.Port.Log.Error($"RPC {name}: unsupported parameter {t.Name}"); return; }
			}
			if (s_Trace) Trace($"rpc in {name} from {sender} view {view.id}/{view.Owner} args [{string.Join(", ", args.Select(x => x is string t ? (t.Length > 160 ? t[..160] : t) : x?.ToString()))}]");
			NetView.DeliverRemote(view, name, args, new NetMessageInfo { sender = sender, time = time, view = view });
		}

		static void RakState(int sender, RakBits r, double time)
		{
			var view = ReadViewId(r);
			if (IsServer)
			{
				if (view.Owner != sender) return;           // only a view's owner sends its state
				var v = NetView.Find(view);
				if (v != null) foreach (var c in Connections) if (c != sender && v.InScope(c)) RakStateTo(c, v, view, r, time);
			}
			CountState("in", view);
			NetView.ReceiveState(view, () => new NetStream(r.Fork(), false), new NetMessageInfo { sender = sender, time = time, view = view });
		}
	}
}
