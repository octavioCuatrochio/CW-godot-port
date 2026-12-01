using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// The part of RakNet 3.7x's RakPeer that Unity 4 uses, wire compatible with CWClient.exe: offline handshake
// (FUN_0098d50c / FUN_0098c267), connection messages, pings and clock offset, timeouts. Own thread; events are queued.
namespace CW.Net.RakNet
{
	public enum RakEventType { Connected, Disconnected, ConnectFailed, Message }
	/// the offline/connection message that refused a connection; NoResponse = nothing came back
	public enum RakFailure { None = 0, NoResponse = -1, AlreadyConnected = 0x10, Full = 0x12, WrongPassword = 0x17, WrongVersion = 0x18, Refused = 0x19 }
	public readonly record struct RakEvent(RakEventType Type, int Peer, byte[] Data, int Bits, bool Lost, RakFailure Failure);

	public sealed class RakPeer : IDisposable
	{
		const byte ProtocolVersion = 0x0b;
		const byte Ping = 0x00, PingOpenOnly = 0x02, Pong = 0x03, ConnectionRequest = 0x04, OfflinePing = 0x01,
			OpenRequest = 0x09, OpenReply = 0x0a, Accepted = 0x0e, NewIncoming = 0x11, Disconnect = 0x13, Timestamp = 0x1b, OfflinePong = 0x1c;
		static readonly byte[] Magic = { 0x00, 0xff, 0xff, 0x00, 0xfe, 0xfe, 0xfe, 0xfe, 0xfd, 0xfd, 0xfd, 0xfd, 0x12, 0x34, 0x56, 0x78 };
		static readonly int[] MtuSizes = { 1492, 1200, 576 };
		const int Attempts = 12, AttemptInterval = 500, ConnectTimeout = 10000, PingInterval = 5000, KeepAlive = 5000;

		enum State { Probing, Unverified, Requested, Accepting, Connected, Closing, ClosedByPeer }
		sealed class Connection
		{
			public int Id; public IPEndPoint Address; public State State; public bool Incoming;
			public RakReliability Rel; public long Since, LastPing; public int Attempt; public byte[] Password;
			// five ping samples (ms) and the clock difference measured with each
			public readonly int[] Pings = { -1, -1, -1, -1, -1 }; public readonly long[] Offsets = new long[5]; public int PingIndex;
		}

		readonly Socket m_Socket;
		readonly Thread m_Thread;
		readonly object m_Lock = new();
		readonly Dictionary<IPEndPoint, Connection> m_ByAddress = new();
		readonly Dictionary<int, Connection> m_ById = new();
		readonly Queue<RakEvent> m_Events = new();
		readonly byte[] m_Guid = RandomNumberGenerator.GetBytes(8);
		readonly byte[] m_Password;
		readonly int m_MaxIncoming;
		readonly byte[] m_Buffer = new byte[65536];
		int m_NextId = 1;
		volatile bool m_Running = true;

		/// diagnostics (CW_NETLOG): connection state changes
		public static Action<string> Trace;
		void Note(Connection c, string what)
			=> Trace?.Invoke($"raknet {NowMs} peer {c.Id}: {what} (state {c.State}{(c.Rel == null ? "" : ", " + c.Rel.Summary(NowUs))})");

		/// RakNet time: microseconds / milliseconds on this machine's monotonic clock
		public static long NowUs => (long)(Stopwatch.GetTimestamp() * (1e6 / Stopwatch.Frequency));
		public static long NowMs => NowUs / 1000;
		public int Port => ((IPEndPoint)m_Socket.LocalEndPoint).Port;

		RakPeer(int port, int maxIncoming, string password)
		{
			m_MaxIncoming = maxIncoming;
			m_Password = Encoding.UTF8.GetBytes(password ?? "");
			m_Socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 };
			try { m_Socket.Bind(new IPEndPoint(IPAddress.Any, port)); }
			catch { m_Socket.Dispose(); throw; }
			m_Thread = new Thread(Run) { IsBackground = true, Name = "raknet" };
		}

		/// throws SocketException if the port is taken
		public static RakPeer Listen(int port, int maxConnections, string password = "")
		{
			var p = new RakPeer(port, maxConnections, password);
			p.m_Thread.Start();
			return p;
		}

		/// the single outgoing connection (peer id in <paramref name="id"/>); throws SocketException on a bad host
		public static RakPeer Connect(string host, int port, string password, out int id)
		{
			var ip = IPAddress.TryParse(host, out var a) ? a : Dns.GetHostAddresses(host).First(x => x.AddressFamily == AddressFamily.InterNetwork);
			var p = new RakPeer(0, 0, "");
			var c = p.Add(new IPEndPoint(ip, port), State.Probing, false);
			c.Password = Encoding.UTF8.GetBytes(password ?? "");
			c.Since = NowMs - AttemptInterval;
			id = c.Id;
			p.m_Thread.Start();
			return p;
		}

		// ------------------------------------------------------------------ API (any thread)
		public bool TryReceive(out RakEvent e) { lock (m_Lock) return m_Events.TryDequeue(out e); }

		public void Send(int peer, byte[] data, int bits, RakReliabilityType reliability, int channel = 0)
		{
			lock (m_Lock)
				if (m_ById.TryGetValue(peer, out var c) && c.State == State.Connected) c.Rel.Send(data, bits, reliability, channel);
		}

		/// CloseConnection: with notify the peer gets ID_DISCONNECTION_NOTIFICATION first. No event is raised for it.
		public void Close(int peer, bool notify)
		{
			lock (m_Lock)
			{
				if (!m_ById.TryGetValue(peer, out var c)) return;
				if (notify && c.State == State.Connected) BeginClose(c);
				else Remove(c);
			}
		}

		/// RakPeer::GetAveragePing in ms, -1 without a sample
		public int AveragePing(int peer)
		{
			lock (m_Lock)
			{
				if (!m_ById.TryGetValue(peer, out var c)) return -1;
				var s = c.Pings.Where(p => p >= 0).ToArray();
				return s.Length == 0 ? -1 : s.Sum() / s.Length;
			}
		}

		/// remote clock minus local clock (ms), from the sample with the lowest ping
		public long ClockDifference(int peer) { lock (m_Lock) return m_ById.TryGetValue(peer, out var c) ? Difference(c) : 0; }
		public IPEndPoint Address(int peer) { lock (m_Lock) return m_ById.TryGetValue(peer, out var c) ? c.Address : null; }

		/// notifies every peer, waits up to waitMs for the acknowledgements, closes the socket
		public void Dispose()
		{
			if (!m_Running) return;
			lock (m_Lock)
				foreach (var c in m_ById.Values.ToArray())
					if (c.State == State.Connected) BeginClose(c); else if (c.State != State.Closing) Remove(c);
			long end = NowMs + 200;
			while (NowMs < end) { lock (m_Lock) if (m_ById.Count == 0) break; Thread.Sleep(5); }
			m_Running = false;
			m_Thread.Join(500);
			m_Socket.Dispose();
		}

		// ------------------------------------------------------------------ network thread
		void Run()
		{
			while (m_Running)
			{
				try
				{
					bool readable = m_Socket.Poll(5000, SelectMode.SelectRead);
					lock (m_Lock)
					{
						for (int budget = 512; readable && budget > 0 && m_Socket.Available > 0; budget--)
						{
							EndPoint from = new IPEndPoint(IPAddress.Any, 0);
							int n;
							try { n = m_Socket.ReceiveFrom(m_Buffer, ref from); }
							catch (SocketException) { continue; }   // ICMP errors of earlier sends
							if (n > 0) Datagram(m_Buffer.AsSpan(0, n).ToArray(), (IPEndPoint)from);
						}
						foreach (var c in m_ById.Values.ToArray()) Update(c);
					}
				}
				catch (ObjectDisposedException) { return; }
				catch (Exception e) { CW.Port.Log.Error("[raknet] " + e); Thread.Sleep(100); }
			}
		}

		Connection Add(IPEndPoint address, State state, bool incoming)
		{
			var c = new Connection { Id = m_NextId++, Address = address, State = state, Incoming = incoming, Since = NowMs };
			m_ById[c.Id] = c; m_ByAddress[address] = c;
			return c;
		}
		void Remove(Connection c) { m_ById.Remove(c.Id); m_ByAddress.Remove(c.Address); }
		void Raise(RakEventType type, Connection c, byte[] data = null, int bits = 0, bool lost = false, RakFailure failure = RakFailure.None)
			=> m_Events.Enqueue(new RakEvent(type, c.Id, data, bits, lost, failure));
		/// drop a connection and report it: an unfinished outgoing one failed, a connected one was lost or closed
		void Drop(Connection c, bool lost, RakFailure failure = RakFailure.NoResponse)
		{
			Note(c, $"dropped, lost={lost} failure={failure}");
			if (c.State == State.Connected) Raise(RakEventType.Disconnected, c, lost: lost);
			else if (!c.Incoming && (c.State == State.Probing || c.State == State.Requested)) Raise(RakEventType.ConnectFailed, c, failure: failure);
			Remove(c);
		}

		void SendTo(IPEndPoint to, byte[] data)
		{
			try { m_Socket.SendTo(data, to); }
			catch (SocketException e) { CW.Port.Log.Warning($"[raknet] send {to}: {e.SocketErrorCode}"); }
		}

		void StartReliability(Connection c, int mtu)
		{
			var to = c.Address;
			c.Rel = new RakReliability(mtu, NowUs, d => SendTo(to, d));
		}

		void Update(Connection c)
		{
			long now = NowMs;
			if (c.State == State.Probing) { Probe(c, now); return; }
			c.Rel.Update(NowUs);
			switch (c.State)
			{
				case State.Unverified:
				case State.Requested:
				case State.Accepting:
					if (now - c.Since > ConnectTimeout) Drop(c, true);
					return;
				case State.ClosedByPeer:
					if (!c.Rel.AcksPending) Remove(c);   // the notification has been acknowledged
					return;
				case State.Closing:
					if (c.Rel.Idle || now - c.Since > ConnectTimeout) Remove(c);
					return;
			}
			if (c.Rel.TimedOut(NowUs)) { Drop(c, true); return; }
			if (now - c.Rel.LastReliableSend / 1000 > KeepAlive && !c.Rel.HasUnacked) { SendPing(c, RakReliabilityType.Reliable); c.Rel.LastReliableSend = NowUs; }
			if (now - c.LastPing > PingInterval) SendPing(c, RakReliabilityType.Unreliable);
		}

		void Probe(Connection c, long now)
		{
			if (now - c.Since < AttemptInterval) return;
			while (c.Attempt < Attempts)
			{
				var w = new RakBits();
				w.WriteByte(OpenRequest); w.WriteByte(ProtocolVersion); w.WriteBytes(m_Guid); w.WriteBytes(Magic); w.WriteAddress(c.Address);
				var d = new byte[MtuSizes[c.Attempt / 4] - 28];
				var head = w.ToArray(); Array.Copy(head, d, head.Length);
				c.Attempt++; c.Since = now;
				try
				{
					m_Socket.DontFragment = true;
					m_Socket.SendTo(d, c.Address);
				}
				catch (SocketException e) when (e.SocketErrorCode == SocketError.MessageSize) { c.Attempt = (c.Attempt + 3) / 4 * 4; continue; }
				catch (SocketException e) { CW.Port.Log.Warning($"[raknet] connect {c.Address}: {e.SocketErrorCode}"); }
				finally { try { m_Socket.DontFragment = false; } catch (SocketException) { } }
				return;
			}
			Drop(c, false);
		}

		void Datagram(byte[] d, IPEndPoint from)
		{
			try
			{
				if (Offline(d, from)) return;
				if (!m_ByAddress.TryGetValue(from, out var c) || c.Rel == null) return;
				var messages = new List<(byte[] data, int bits)>();
				c.Rel.Receive(d, NowUs, messages);
				foreach (var (data, bits) in messages)
				{
					if (!m_ById.ContainsKey(c.Id)) break;
					Message(c, data, bits);
				}
			}
			catch (RakException e) { CW.Port.Log.Warning($"[raknet] bad datagram from {from}: {e.Message}"); }
		}

		static bool HasMagic(byte[] d, int at) => d.Length >= at + 16 && d.AsSpan(at, 16).SequenceEqual(Magic);

		/// ProcessOfflineNetworkPacket: true if the datagram was an offline message
		bool Offline(byte[] d, IPEndPoint from)
		{
			byte id = d[0];
			m_ByAddress.TryGetValue(from, out var c);
			if ((id == OfflinePing || id == PingOpenOnly) && d.Length == 25 && HasMagic(d, 9))
			{
				if (m_MaxIncoming == 0 || (id == PingOpenOnly && Incoming >= m_MaxIncoming)) return true;
				var w = new RakBits();
				w.WriteByte(OfflinePong); w.WriteBytes(d.AsSpan(1, 8).ToArray()); w.WriteBytes(m_Guid); w.WriteBytes(Magic);
				SendTo(from, w.ToArray());
				return true;
			}
			if (id == OpenRequest && d.Length > 25 && HasMagic(d, 10))
			{
				if (m_MaxIncoming == 0) return true;
				if (d[1] != ProtocolVersion) { Refuse(from, 0x18, true); return true; }
				if (c != null && c.State != State.Unverified) { Refuse(from, 0x10); return true; }
				if (c == null)
				{
					if (Incoming >= m_MaxIncoming) { Refuse(from, 0x12); return true; }
					c = Add(from, State.Unverified, true);
					StartReliability(c, Math.Clamp(d.Length + 28, MtuSizes[^1], MtuSizes[0]));
				}
				var w = new RakBits();
				w.WriteByte(OpenReply); w.WriteBytes(Magic); w.WriteBytes(m_Guid); w.WriteAddress(from);
				var reply = new byte[d.Length];
				var head = w.ToArray(); Array.Copy(head, reply, head.Length);
				SendTo(from, reply);
				return true;
			}
			if (id == OpenReply && HasMagic(d, 1))
			{
				if (c == null || c.State != State.Probing) return true;
				StartReliability(c, Math.Clamp(d.Length + 28, MtuSizes[^1], MtuSizes[0]));
				c.State = State.Requested; c.Since = NowMs;
				var w = new RakBits();
				w.WriteByte(ConnectionRequest); w.WriteBytes(Magic); w.WriteBytes(m_Guid); w.WriteBytes(c.Password);
				c.Rel.Send(w.ToArray(), w.BitLength, RakReliabilityType.Reliable, 0);
				return true;
			}
			if ((id is 0x10 or 0x12 or 0x19 && HasMagic(d, 1)) || (id == 0x18 && HasMagic(d, 2)))
			{
				if (c != null && !c.Incoming && (c.State == State.Probing || c.State == State.Requested)) Drop(c, false, (RakFailure)id);
				return true;
			}
			return id < 0x80;   // connected datagrams always have the top "valid" bit set
		}

		int Incoming => m_ById.Values.Count(x => x.Incoming);

		void Refuse(IPEndPoint to, byte id, bool version = false)
		{
			var w = new RakBits();
			w.WriteByte(id); if (version) w.WriteByte(ProtocolVersion); w.WriteBytes(Magic); w.WriteBytes(m_Guid);
			SendTo(to, w.ToArray());
		}

		/// a complete message from the reliability layer
		void Message(Connection c, byte[] d, int bits)
		{
			if (d.Length == 0) return;
			byte id = d[0];
			if (id == Ping && d.Length == 9)
			{
				var w = new RakBits();
				w.WriteByte(Pong); w.WriteBytes(d.AsSpan(1, 8).ToArray()); w.WriteUInt64((ulong)NowMs);
				c.Rel.Send(w.ToArray(), w.BitLength, RakReliabilityType.Unreliable, 0);
				return;
			}
			if (id == Pong && d.Length == 17) { var r = new RakBits(d, 1); Sample(c, (long)r.ReadUInt64(), (long)r.ReadUInt64()); return; }

			if (c.State == State.Unverified)
			{
				// [04][magic 16][guid 8][password]; anything else drops the connection
				if (id != ConnectionRequest || d.Length < 25) { Remove(c); return; }
				if (d.AsSpan(25).SequenceEqual(m_Password))
				{
					c.State = State.Accepting;
					var w = new RakBits();
					w.WriteByte(Accepted); w.WriteAddress(c.Address); w.WriteUInt16((ushort)(c.Id & 0xffff)); WriteOwnAddresses(w);
					c.Rel.Send(w.ToArray(), w.BitLength, RakReliabilityType.ReliableOrdered, 0);
				}
				else
				{
					var w = new RakBits();
					w.WriteByte((byte)RakFailure.WrongPassword); w.WriteBytes(m_Guid);
					c.Rel.Send(w.ToArray(), w.BitLength, RakReliabilityType.Reliable, 0);
					c.State = State.Closing; c.Since = NowMs;
				}
				return;
			}
			if (c.State == State.Requested)
			{
				if (id == (byte)RakFailure.WrongPassword) { Drop(c, false, RakFailure.WrongPassword); return; }
				if (id != Accepted) return;
				c.State = State.Connected;
				var w = new RakBits();
				w.WriteByte(NewIncoming); w.WriteAddress(c.Address); WriteOwnAddresses(w);
				c.Rel.Send(w.ToArray(), w.BitLength, RakReliabilityType.ReliableOrdered, 0);
				Raise(RakEventType.Connected, c);
				SendPing(c, RakReliabilityType.Unreliable);
				return;
			}
			if (c.State == State.Accepting)
			{
				c.State = State.Connected;
				Raise(RakEventType.Connected, c);
				SendPing(c, RakReliabilityType.Unreliable);
			}
			if (c.State != State.Connected) return;
			if (id == NewIncoming || id == ConnectionRequest || id == Accepted) return;
			if (id == Disconnect) { Note(c, "received the disconnection notification"); Raise(RakEventType.Disconnected, c); c.State = State.ClosedByPeer; return; }
			// ID_TIMESTAMP: move the sender's time onto this machine's clock
			if (id == Timestamp && d.Length >= 9)
			{
				var r = new RakBits(d, 1);
				var w = new RakBits(); w.WriteUInt64((ulong)((long)r.ReadUInt64() - Difference(c)));
				Array.Copy(w.ToArray(), 0, d, 1, 8);
			}
			Raise(RakEventType.Message, c, d, bits);
		}

		void BeginClose(Connection c)
		{
			c.Rel.Send(new[] { Disconnect }, 8, RakReliabilityType.ReliableOrdered, 0);
			c.State = State.Closing; c.Since = NowMs;
			c.Rel.Update(NowUs);
		}

		void SendPing(Connection c, RakReliabilityType reliability)
		{
			var w = new RakBits();
			w.WriteByte(Ping); w.WriteUInt64((ulong)NowMs);
			c.Rel.Send(w.ToArray(), w.BitLength, reliability, 0);
			c.LastPing = NowMs;
		}

		static void Sample(Connection c, long sent, long remote)
		{
			long now = NowMs, ping = Math.Max(now - sent, 0);
			int slot = c.Pings[c.PingIndex];
			if (slot >= 0 && !(ping < slot * 3 && ping < 1200)) return;
			c.Pings[c.PingIndex] = (int)Math.Min(ping, 0xfffe);
			c.Offsets[c.PingIndex] = remote - sent / 2 - now / 2;
			c.PingIndex = (c.PingIndex + 1) % 5;
		}
		static long Difference(Connection c)
		{
			int best = -1;
			for (int i = 0; i < 5; i++) if (c.Pings[i] >= 0 && (best < 0 || c.Pings[i] < c.Pings[best])) best = i;
			return best < 0 ? 0 : c.Offsets[best];
		}

		/// RakNet's ten own addresses: the IPv4 ones, the rest unassigned
		void WriteOwnAddresses(RakBits w)
		{
			IPAddress[] own;
			try { own = Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork).Take(10).ToArray(); }
			catch (SocketException) { own = Array.Empty<IPAddress>(); }
			for (int i = 0; i < 10; i++) w.WriteAddress(i < own.Length ? new IPEndPoint(own[i], Port) : null);
		}
	}
}
