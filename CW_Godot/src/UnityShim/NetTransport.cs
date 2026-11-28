using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace UnityEngine
{
	/// Real transport for UnityEngine.Network (Unity 4 legacy networking semantics, own wire format; port-to-port only).
	/// Server = player 0, clients get 1..n. Clients only talk to the server; the server relays client-to-client RPCs and
	/// forwards client-owned state to the other clients, like Unity's server-authoritative relay. One TCP connection per
	/// client (ordered + reliable; the game's state sync tolerates that). Socket threads only queue; everything game-visible
	/// (events, RPC delivery, OnSerializeNetworkView) runs on the main thread in Pump(), before Update, as in Unity.
	internal static class NetTransport
	{
		const byte MsgWelcome = 1, MsgRpc = 2, MsgState = 3, MsgKick = 4;

		sealed class Conn
		{
			public int Index; public TcpClient Tcp; public NetworkStream Stream; public readonly object WriteLock = new();
			public void Send(byte[] frame)
			{
				try { lock (WriteLock) { Stream.Write(frame, 0, frame.Length); } }
				catch (Exception) { Close(); }
			}
			public void Close() { try { Tcp?.Close(); } catch { } }
		}

		// main-thread queue: (kind, conn, payload). kind: 'c' connected, 'd' disconnected, 'm' message, 'f' connect failed
		static readonly ConcurrentQueue<(char kind, Conn conn, byte[] data)> s_In = new();
		static TcpListener s_Listener;
		static readonly Dictionary<int, Conn> s_Clients = new();      // server side
		static Conn s_Server;                                           // client side
		static int s_NextIndex = 1;
		internal static int LocalIndex;
		internal static double TimeOffset;
		static readonly System.Diagnostics.Stopwatch s_Clock = System.Diagnostics.Stopwatch.StartNew();
		internal static double Clock => s_Clock.Elapsed.TotalSeconds;
		internal static bool Active => s_Listener != null || s_Server != null;

		// ------------------------------------------------------------------ lifecycle
		internal static NetworkConnectionError Listen(int port)
		{
			try
			{
				s_Listener = new TcpListener(IPAddress.Any, port);
				s_Listener.Start();
			}
			catch (SocketException) { s_Listener = null; return NetworkConnectionError.CreateSocketOrThreadFailure; }
			LocalIndex = 0; TimeOffset = 0; s_NextIndex = 1;
			var l = s_Listener;
			new Thread(() =>
			{
				while (true)
				{
					TcpClient t;
					try { t = l.AcceptTcpClient(); } catch { return; }
					t.NoDelay = true;
					var c = new Conn { Tcp = t, Stream = t.GetStream() };
					lock (s_Clients) { c.Index = s_NextIndex++; s_Clients[c.Index] = c; }
					c.Send(Frame(MsgWelcome, w => { w.Write(c.Index); w.Write(Clock); }));
					s_In.Enqueue(('c', c, null));
					Trace($"accepted client {c.Index}");
					new Thread(() => ReadLoop(c)) { IsBackground = true, Name = "net-read-" + c.Index }.Start();
				}
			}) { IsBackground = true, Name = "net-accept" }.Start();
			Debug.Log($"[net] server listening on {port}");
			return NetworkConnectionError.NoError;
		}

		internal static void Connect(string host, int port)
		{
			new Thread(() =>
			{
				var c = new Conn();
				try
				{
					c.Tcp = new TcpClient { NoDelay = true };
					c.Tcp.Connect(host, port);
					c.Stream = c.Tcp.GetStream();
				}
				catch (Exception e) { Debug.LogWarning($"[net] connect {host}:{port} failed: {e.Message}"); s_In.Enqueue(('f', c, null)); return; }
				s_Server = c;
				ReadLoop(c);
			}) { IsBackground = true, Name = "net-connect" }.Start();
		}

		internal static void Shutdown()
		{
			if (s_Trace) Trace("shutdown from " + string.Join(" < ", new System.Diagnostics.StackTrace(1).GetFrames().Take(12).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name)));
			try { s_Listener?.Stop(); } catch { }
			s_Listener = null;
			lock (s_Clients) { foreach (var c in s_Clients.Values) c.Close(); s_Clients.Clear(); }
			s_Server?.Close(); s_Server = null;
			LocalIndex = 0; TimeOffset = 0;
			while (s_In.TryDequeue(out _)) { }
		}

		internal static void Kick(int index)
		{
			Trace($"kick {index}");
			Conn c; lock (s_Clients) s_Clients.TryGetValue(index, out c);
			if (c == null) return;
			c.Send(Frame(MsgKick, _ => { }));
			c.Close();
		}

		static void ReadLoop(Conn c)
		{
			var len = new byte[4];
			try
			{
				while (true)
				{
					ReadExact(c.Stream, len, 4);
					int n = BitConverter.ToInt32(len, 0);
					if (n <= 0 || n > 16 << 20) throw new IOException("bad frame");
					var buf = new byte[n];
					ReadExact(c.Stream, buf, n);
					s_In.Enqueue(('m', c, buf));
				}
			}
			catch (Exception e) { Trace($"connection {c.Index} closed: {e.Message}"); s_In.Enqueue(('d', c, null)); }
		}

		static readonly bool s_Trace = Environment.GetEnvironmentVariable("CW_NETLOG") == "1";
		internal static void Trace(string msg) { if (s_Trace) Debug.Log("[net] " + msg); }

		static void ReadExact(Stream s, byte[] b, int n)
		{
			int got = 0;
			while (got < n) { int k = s.Read(b, got, n - got); if (k <= 0) throw new IOException("closed"); got += k; }
		}

		// ------------------------------------------------------------------ main thread
		/// Unity processes incoming network messages before Update (and holds them while isMessageQueueRunning is false)
		internal static void Pump()
		{
			if (!Network.isMessageQueueRunning) return;
			int budget = 4096;
			while (budget-- > 0 && s_In.TryDequeue(out var e))
			{
				switch (e.kind)
				{
					case 'c':   // server: new client
						Network.AddConnection(new NetworkPlayer { index = e.conn.Index });
						UnityRuntime.BroadcastAll("OnPlayerConnected", new NetworkPlayer { index = e.conn.Index });
						break;
					case 'f':
						UnityRuntime.BroadcastAll("OnFailedToConnect", NetworkConnectionError.ConnectionFailed);
						Network.SetDisconnected();
						break;
					case 'd':
						if (Network.isServer)
						{
							lock (s_Clients) s_Clients.Remove(e.conn.Index);
							if (Network.RemoveConnection(new NetworkPlayer { index = e.conn.Index }))
								UnityRuntime.BroadcastAll("OnPlayerDisconnected", new NetworkPlayer { index = e.conn.Index });
						}
						else if (e.conn == s_Server)
						{
							s_Server = null;
							bool wasConnected = Network.isClient;
							Network.SetDisconnected();
							if (wasConnected) UnityRuntime.BroadcastAll("OnDisconnectedFromServer", NetworkDisconnection.LostConnection);
						}
						break;
					case 'm':
						Handle(e.conn, e.data);
						break;
				}
			}
		}

		static void Handle(Conn from, byte[] data)
		{
			var r = new BinaryReader(new MemoryStream(data));
			byte type = r.ReadByte();
			switch (type)
			{
				case MsgWelcome:
				{
					LocalIndex = r.ReadInt32();
					TimeOffset = r.ReadDouble() - Clock;
					Network.SetClient();
					UnityRuntime.BroadcastAll("OnConnectedToServer");
					break;
				}
				case MsgKick:
					Trace("kicked by the server");
					from.Close();
					break;
				case MsgRpc:
				{
					int sender = r.ReadInt32(), target = r.ReadInt32();
					var view = ReadViewID(r);
					string name = r.ReadString(); double time = r.ReadDouble();
					var args = ReadArgs(r);
					if (s_Trace) Trace($"rpc in {name} from {sender} to {target} view {view.id}/{view.ownerIndex} args [{string.Join(", ", args.Select(x => x is string str ? (str.Length > 80 ? str[..80] : str) : x?.ToString()))}]");
					if (Network.isServer && from.Index != sender) return;   // clients can't speak for others
					if (Network.isServer && target != 0)
					{
						Conn to; lock (s_Clients) s_Clients.TryGetValue(target, out to);
						to?.Send(Frame(data));
						return;
					}
					NetworkView.DeliverRemote(view, name, args, new NetworkMessageInfo { m_Sender = new NetworkPlayer { index = sender }, m_TimeStamp = time, m_ViewID = view });
					break;
				}
				case MsgState:
				{
					int sender = r.ReadInt32();
					var view = ReadViewID(r);
					double time = r.ReadDouble();
					var values = ReadArgs(r);
					if (Network.isServer)
					{
						if (from.Index != sender || view.ownerIndex != sender) return;   // only a view's owner sends its state
						Conn[] others; lock (s_Clients) others = s_Clients.Values.Where(c => c.Index != sender).ToArray();
						var v = NetworkView.Find(view);
						foreach (var c in others) if (v == null || v.InScope(c.Index)) c.Send(Frame(data));
					}
					CountState("in", view);
					NetworkView.ReceiveState(view, values, new NetworkMessageInfo { m_Sender = new NetworkPlayer { index = sender }, m_TimeStamp = time, m_ViewID = view });
					break;
				}
			}
		}

		// ------------------------------------------------------------------ sending
		internal static void SendRpc(int target, NetworkViewID view, string name, object[] args)
		{
			Trace($"rpc out {name} to {target} view {view.id}/{view.ownerIndex}");
			byte[] frame;
			try
			{
				frame = Frame(MsgRpc, w =>
				{
					w.Write(LocalIndex); w.Write(target); WriteViewID(w, view); w.Write(name); w.Write(Network.time);
					WriteArgs(w, args);
				});
			}
			catch (NotSupportedException e)
			{
				// Unity 4 logs an unsupported RPC parameter and drops that call; the caller carries on
				Debug.LogError($"RPC {name}: {e.Message}");
				return;
			}
			if (Network.isServer) { Conn c; lock (s_Clients) s_Clients.TryGetValue(target, out c); c?.Send(frame); }
			else s_Server?.Send(frame);
		}

		/// owner -> others: server sends to every client in scope, a client to the server (which forwards)
		static readonly Dictionary<string, int> s_StateCount = new();
		/// the flags ClientNetPlayer.Recieve requires before it applies server state (main thread only)
		static string GateFlags()
		{
			try
			{
				return $" gameLoading={Main.IsGameLoading} addLoaded={PrefabFactory.AddLoaded} loaderLoaded={SingletoneForm<Loader>.Instance?.IsGameLoaded}";
			}
			catch (System.Exception e) { return " flags: " + e.GetType().Name; }
		}
		internal static void CountState(string what, NetworkViewID id)
		{
			if (!s_Trace) return;
			string k = what + " " + id.id + "/" + id.ownerIndex;
			lock (s_StateCount) { s_StateCount.TryGetValue(k, out int n); s_StateCount[k] = ++n; if (n == 1 || n == 50 || n % 500 == 0) Trace($"state {k} x{n}" + (what == "in" ? GateFlags() : "")); }
		}
		internal static void SendState(NetworkView v, List<object> values)
		{
			CountState("out", v.viewID);
			var frame = Frame(MsgState, w => { w.Write(LocalIndex); WriteViewID(w, v.viewID); w.Write(Network.time); WriteArgs(w, values.ToArray()); });
			if (Network.isServer)
			{
				Conn[] all; lock (s_Clients) all = s_Clients.Values.ToArray();
				foreach (var c in all) if (v.InScope(c.Index) && Network.SendAllowedTo(c.Index, v.group)) c.Send(frame);
			}
			else s_Server?.Send(frame);
		}

		// ------------------------------------------------------------------ wire format
		static byte[] Frame(byte type, Action<BinaryWriter> body)
		{
			var ms = new MemoryStream();
			var w = new BinaryWriter(ms);
			w.Write(0); w.Write(type); body(w); w.Flush();
			var b = ms.ToArray();
			BitConverter.GetBytes(b.Length - 4).CopyTo(b, 0);
			return b;
		}
		static byte[] Frame(byte[] payload)
		{
			var b = new byte[payload.Length + 4];
			BitConverter.GetBytes(payload.Length).CopyTo(b, 0);
			payload.CopyTo(b, 4);
			return b;
		}

		static void WriteViewID(BinaryWriter w, NetworkViewID v) { w.Write(v.id); w.Write(v.ownerIndex); w.Write(v.scene); }
		static NetworkViewID ReadViewID(BinaryReader r) => new NetworkViewID { id = r.ReadInt32(), ownerIndex = r.ReadInt32(), scene = r.ReadBoolean() };

		/// the types Unity 4 RPCs and BitStream accept (+ a few the shim's BitStream holds)
		static void WriteArgs(BinaryWriter w, object[] args)
		{
			w.Write(args.Length);
			foreach (var a in args)
			{
				switch (a)
				{
					case null: w.Write((byte)0); break;
					case bool b: w.Write((byte)1); w.Write(b); break;
					case int i: w.Write((byte)2); w.Write(i); break;
					case float f: w.Write((byte)3); w.Write(f); break;
					case string s: w.Write((byte)4); w.Write(s); break;
					case Vector3 v: w.Write((byte)5); w.Write(v.x); w.Write(v.y); w.Write(v.z); break;
					case Quaternion q: w.Write((byte)6); w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); break;
					case NetworkViewID id: w.Write((byte)7); WriteViewID(w, id); break;
					case NetworkPlayer p: w.Write((byte)8); w.Write(p.index); break;
					case byte[] bytes: w.Write((byte)9); w.Write(bytes.Length); w.Write(bytes); break;
					case short sh: w.Write((byte)10); w.Write(sh); break;
					case char ch: w.Write((byte)11); w.Write(ch); break;
					case double d: w.Write((byte)12); w.Write(d); break;
					case long l: w.Write((byte)13); w.Write(l); break;
					case NetworkMessageInfo: w.Write((byte)14); break;   // filled in by the receiver
					default: throw new NotSupportedException("network argument type " + a.GetType());
				}
			}
		}

		static object[] ReadArgs(BinaryReader r)
		{
			int n = r.ReadInt32();
			var a = new object[n];
			for (int i = 0; i < n; i++)
			{
				byte t = r.ReadByte();
				a[i] = t switch
				{
					0 => null, 1 => r.ReadBoolean(), 2 => r.ReadInt32(), 3 => r.ReadSingle(), 4 => r.ReadString(),
					5 => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
					6 => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
					7 => ReadViewID(r), 8 => new NetworkPlayer { index = r.ReadInt32() }, 9 => r.ReadBytes(r.ReadInt32()),
					10 => r.ReadInt16(), 11 => r.ReadChar(), 12 => r.ReadDouble(), 13 => r.ReadInt64(), 14 => (object)default(NetworkMessageInfo),
					_ => throw new IOException("bad arg type " + t),
				};
			}
			return a;
		}
	}
}
