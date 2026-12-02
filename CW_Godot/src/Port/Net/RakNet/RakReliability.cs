using System;
using System.Collections.Generic;

// One connection's ReliabilityLayer + CCRakNetUDT, from CWClient.exe (ReliabilityLayer: FUN_00993ca1 receive,
// FUN_009930ee update; CCRakNetUDT: 0x996000-0x9972b0). Times are microseconds. Layouts: HISTORY.md (RAKNET).
namespace CW.Net.RakNet
{
	public enum RakReliabilityType { Unreliable = 0, UnreliableSequenced = 1, Reliable = 2, ReliableOrdered = 3, ReliableSequenced = 4 }

	sealed class RakReliability
	{
		const int Mask = 0xffffff, Half = 0x800000;
		const int ResendWindow = 512;                   // reliable messages in flight, slot = number & 511
		const long ResendTime = 1_000_000;              // the RTT estimate is never set in this build: RTO stays 1 s
		const long TimeoutTime = 10_000_000;            // RakPeer default 10000 ms
		const long HistoryTime = 1_000_000;             // how long a datagram's message list is kept
		const int MaxHole = 1_000_000;
		const int MaxSplitParts = 8192, MaxSplits = 64, MaxHeld = 4096;   // port's own limits against hostile input

		sealed class Msg
		{
			public byte[] Data; public int Bits;
			public int Reliability; public uint Number; public uint OrderIndex; public byte Channel;
			public uint SplitCount, SplitIndex; public ushort SplitId;
			public long NextSend; public int Bytes => (Bits + 7) >> 3;
			public bool IsReliable => Reliability >= 2 && Reliability <= 4;
			public bool IsOrdered => Reliability == 1 || Reliability == 3 || Reliability == 4;
			public int HeaderBits => (IsReliable ? 48 : 24) + (IsOrdered ? 32 : 0) + (SplitCount != 0 ? 80 : 0);
		}

		readonly int m_Mss, m_MaxBytes;                 // MTU - 28; minus the 17 bytes reserved for the datagram header
		readonly Action<byte[]> m_Out;
		long m_LastUpdate, m_LastReceive;

		// ------------------------------------------------------------------ send state
		readonly Queue<Msg> m_Queue = new();
		readonly Msg[] m_Window = new Msg[ResendWindow];
		readonly LinkedList<Msg> m_Resend = new();
		readonly uint[] m_OrderedOut = new uint[32], m_SequencedOut = new uint[32];
		readonly Dictionary<uint, (long time, List<uint> numbers)> m_History = new();
		readonly Queue<(long time, uint datagram)> m_HistoryOrder = new();
		uint m_NextNumber, m_NextDatagram; ushort m_NextSplit;
		int m_Unacked; long m_AckedBytes; bool m_Backlog;
		public long LastReliableSend;
		public bool HasUnacked => m_Unacked > 0;
		public bool Idle => m_Queue.Count == 0 && m_Resend.Count == 0;
		public bool AcksPending => m_Acks.Count > 0;

		// ------------------------------------------------------------------ receive state
		uint m_ExpectedDatagram, m_ReceivedBase;
		readonly HashSet<uint> m_Received = new();
		readonly SortedSet<uint> m_Acks = new(), m_Naks = new();
		long m_AckTime; bool m_RemoteNeedsAS;
		readonly uint[] m_OrderedIn = new uint[32], m_SequencedIn = new uint[32];
		readonly Dictionary<uint, (byte[], int)>[] m_Held = new Dictionary<uint, (byte[], int)>[32];
		sealed class Split { public byte[][] Parts; public int[] Bits; public int Count; }
		readonly Dictionary<ushort, Split> m_Splits = new();

		// ------------------------------------------------------------------ congestion control (CCRakNetUDT)
		bool m_SlowStart = true, m_HadLoss;
		double m_Window2 = 2.0;                         // CWND in datagrams, 2..512
		double m_SendPeriod = 277.77777777777777;       // microseconds per byte
		double m_RemoteAS;                              // bytes per microsecond
		int m_Carry; uint m_NextBlock;
		readonly Queue<long> m_RttHistory = new();
		// arrival rate of the data we receive, sent back to the peer
		readonly double[] m_Rates = new double[64]; int m_RateCount, m_RateIndex; long m_LastArrival;

		public RakReliability(int mtu, long now, Action<byte[]> send)
		{
			m_Mss = mtu - 28; m_MaxBytes = m_Mss - 17; m_Out = send;
			m_LastUpdate = m_LastReceive = LastReliableSend = now;
		}

		static bool Newer(uint a, uint b) => a != b && ((a - b) & Mask) < Half;
		/// FUN_00990407: index before the one waited for, in the circular 24-bit space
		static bool Older(uint index, uint waiting)
			=> waiting < Half ? index >= ((waiting - Half) & Mask) || index < waiting
							  : index >= ((waiting - 0x7ffffe) & Mask) && index < waiting;

		public bool TimedOut(long now) => HasUnacked && now - m_LastReceive > TimeoutTime;
		int m_Resends, m_NaksIn, m_Datagrams;
		/// diagnostics
		public string Summary(long now)
			=> $"in {m_Datagrams} dgrams, last {(now - m_LastReceive) / 1000} ms ago, out {m_NextDatagram}, resends {m_Resends}, naks {m_NaksIn}, unacked {m_Unacked} B, queued {m_Queue.Count}";

		// ================================================================== send
		public void Send(byte[] data, int bits, RakReliabilityType type, int channel)
		{
			var m = new Msg { Data = data, Bits = bits, Reliability = (int)type, Channel = (byte)(channel & 31) };
			// split packets carry the longest header: reliable, ordered and split (20 bytes)
			int chunk = m_MaxBytes - 20;
			bool split = m.Bytes > chunk;
			if (split) m.Reliability = m.Reliability switch { 0 => 2, 1 => 4, _ => m.Reliability };
			if (m.Reliability == 1 || m.Reliability == 4) { m.OrderIndex = m_SequencedOut[m.Channel]; m_SequencedOut[m.Channel] = (m.OrderIndex + 1) & Mask; }
			else if (m.Reliability == 3) { m.OrderIndex = m_OrderedOut[m.Channel]; m_OrderedOut[m.Channel] = (m.OrderIndex + 1) & Mask; }
			if (!split) { m_Queue.Enqueue(m); return; }
			int count = (m.Bytes - 1) / chunk + 1;
			ushort id = m_NextSplit++;
			for (int i = 0; i < count; i++)
			{
				int len = Math.Min(chunk, m.Bytes - i * chunk);
				var part = new byte[len]; Array.Copy(data, i * chunk, part, 0, len);
				m_Queue.Enqueue(new Msg
				{
					Data = part, Bits = i == count - 1 ? bits - chunk * 8 * i : len * 8, Reliability = m.Reliability, Channel = m.Channel,
					OrderIndex = m.OrderIndex, SplitCount = (uint)count, SplitIndex = (uint)i, SplitId = id,
				});
			}
		}

		public void Update(long now)
		{
			if (now <= m_LastUpdate) return;
			long dt = Math.Min(now - m_LastUpdate, 100_000);
			m_LastUpdate = now;
			while (m_HistoryOrder.Count > 0 && now > m_HistoryOrder.Peek().time + HistoryTime) m_History.Remove(m_HistoryOrder.Dequeue().datagram);
			SendAcks(now);
			SendNaks();

			// byte budgets: window based in slow start, rate based after it
			int resendBudget, newBudget;
			if (m_SlowStart)
			{
				resendBudget = (int)(m_Mss * m_Window2);
				newBudget = (int)(m_Mss * m_Window2 - m_Unacked);
			}
			else
			{
				if (m_Carry > 0) m_Carry = 0;
				m_Carry += (int)(dt * (1.0 / m_SendPeriod));
				resendBudget = newBudget = Math.Max(m_Carry, 0);
			}
			if (resendBudget <= 0 && newBudget <= 0) { m_Backlog = m_Queue.Count > 0; return; }

			// perf (HOTSPOTS H13): the datagram lists are this connection's, reused from send to send (Update is called by
			// one thread per connection, and nothing keeps them past this call)
			var datagrams = m_OutDgrams;
			for (int i = 0; i < datagrams.Count; i++) { datagrams[i].Clear(); m_DgPool.Push(datagrams[i]); }
			datagrams.Clear();
			List<Msg> current = null; int bits = 0, pushed = 0;
			void Push(Msg m)
			{
				int size = m.HeaderBits + m.Bits;
				if (current != null && bits + size > m_MaxBytes * 8) current = null;
				if (current == null) { datagrams.Add(current = m_DgPool.Count > 0 ? m_DgPool.Pop() : new List<Msg>()); bits = 0; }
				current.Add(m); bits = (bits + m.HeaderBits + m.Bits + 7) & ~7; pushed += (size + 7) >> 3;
			}

			if (resendBudget > 0)
				for (var node = m_Resend.First; node != null && pushed < resendBudget;)
				{
					var next = node.Next; var m = node.Value;
					if (m.NextSend <= now)
					{
						Push(m); OnLoss(); m_Resends++;
						m.NextSend = now + ResendTime;
						m_Resend.Remove(node); m_Resend.AddLast(node);
						if (next == null) break;
					}
					node = next;
				}
			bool extra = pushed == 0 && m_History.Count == 0;
			while (m_Queue.Count > 0 && (pushed < newBudget || extra))
			{
				var m = m_Queue.Peek();
				if (m.IsReliable)
				{
					if (m_Window[m_NextNumber & (ResendWindow - 1)] != null) break;
					m.Number = m_NextNumber; m_NextNumber = (m_NextNumber + 1) & Mask;
					m.NextSend = now + ResendTime;
					m_Window[m.Number & (ResendWindow - 1)] = m; m_Resend.AddLast(m); m_Unacked += m.Bytes;
				}
				m_Queue.Dequeue(); Push(m); extra = false;
			}

			for (int i = 0; i < datagrams.Count; i++)
			{
				uint number = m_NextDatagram; m_NextDatagram = (m_NextDatagram + 1) & Mask;
				var w = new RakBits();
				w.WriteBit(true); w.WriteBit(false); w.WriteBit(false);        // valid, ACK, NAK
				w.WriteBit(false);                                              // packet pair
				w.WriteBit(i > 0 || m_Backlog); w.WriteBit(m_SlowStart);        // continuous send, needs B and AS
				w.AlignWrite(); w.WriteUInt64((ulong)now); w.WriteUInt24(number);
				var reliable = new List<uint>();
				foreach (var m in datagrams[i])
				{
					Write(w, m);
					if (m.IsReliable) { reliable.Add(m.Number); LastReliableSend = now; }
				}
				m_History[number] = (now, reliable); m_HistoryOrder.Enqueue((now, number));
				var bytes = w.ToArray();
				if (!m_SlowStart) m_Carry -= bytes.Length;
				m_Out(bytes);
			}
			m_Backlog = m_Queue.Count > 0;
			for (int i = 0; i < datagrams.Count; i++) { datagrams[i].Clear(); m_DgPool.Push(datagrams[i]); }   // no Msg kept alive
			datagrams.Clear();
		}
		readonly List<List<Msg>> m_OutDgrams = new();
		readonly Stack<List<Msg>> m_DgPool = new();
		[ThreadStatic] static byte[] t_RelByte;

		static void Write(RakBits w, Msg m)
		{
			w.AlignWrite();
			var rb = t_RelByte ??= new byte[1]; rb[0] = (byte)m.Reliability;   // HOTSPOTS H13: no 1-byte array per message
			w.WriteBits(rb, 3);
			w.WriteBit(m.SplitCount != 0);
			w.AlignWrite(); w.WriteUInt16((ushort)m.Bits);
			if (m.IsReliable) w.WriteUInt24(m.Number);
			w.AlignWrite();
			if (m.IsOrdered) { w.WriteUInt24(m.OrderIndex); w.WriteByte(m.Channel); }
			if (m.SplitCount != 0) { w.WriteUInt32(m.SplitCount); w.WriteUInt16(m.SplitId); w.WriteUInt32(m.SplitIndex); }
			w.AlignWrite();
			if (m.Data.Length == m.Bytes) w.WriteBytes(m.Data);
			else w.WriteBytes(m.Data, m.Bytes);   // HOTSPOTS H13: no copy of the payload
		}

		void SendAcks(long now)
		{
			if (m_Acks.Count == 0) return;
			bool hasAS = false; float rate = 0;
			if (m_RemoteNeedsAS && now > 10000) { rate = (float)ArrivalRate(); hasAS = rate != 0; }
			while (m_Acks.Count > 0)
			{
				var w = new RakBits();
				w.WriteBit(true); w.WriteBit(true); w.WriteBit(hasAS);
				w.AlignWrite(); w.WriteUInt64((ulong)m_AckTime);
				if (hasAS) w.WriteSingle(rate);
				WriteRanges(w, m_Acks);
				m_Out(w.ToArray());
			}
		}
		void SendNaks()
		{
			while (m_Naks.Count > 0)
			{
				var w = new RakBits();
				w.WriteBit(true); w.WriteBit(false); w.WriteBit(true);
				WriteRanges(w, m_Naks);
				m_Out(w.ToArray());
			}
		}
		/// DS::RangeList::Serialize: as many ranges as fit one datagram; the written ones are removed
		void WriteRanges(RakBits w, SortedSet<uint> set)
		{
			var ranges = new List<(uint min, uint max)>();
			int bits = 0;
			foreach (var n in set)
			{
				if (ranges.Count > 0 && n == ranges[^1].max + 1) { ranges[^1] = (ranges[^1].min, n); continue; }
				if (bits + 56 > m_MaxBytes * 8 || ranges.Count == ushort.MaxValue) break;
				ranges.Add((n, n)); bits += 56;
			}
			w.AlignWrite(); w.WriteUInt16((ushort)ranges.Count);
			foreach (var (min, max) in ranges)
			{
				w.WriteByte(min == max ? (byte)1 : (byte)0); w.WriteUInt24(min);
				if (min != max) w.WriteUInt24(max);
			}
			uint last = ranges[^1].max;
			set.RemoveWhere(n => n <= last);
		}

		// ================================================================== receive
		/// one datagram from the peer; complete messages are appended to <paramref name="delivered"/> in delivery order
		public void Receive(byte[] datagram, long now, List<(byte[] data, int bits)> delivered)
		{
			if (datagram.Length < 3) return;
			m_LastReceive = now; m_Datagrams++;
			var r = new RakBits(datagram);
			if (!r.ReadBit()) return;
			if (r.ReadBit())            // ACK
			{
				bool hasAS = r.ReadBit();
				r.AlignRead(); long sent = (long)r.ReadUInt64();
				double rate = hasAS ? r.ReadSingle() : 0;
				long rtt = sent <= now && now - sent <= 10_000_000 ? now - sent : 0;
				foreach (var n in ReadRanges(r))
				{
					OnAck(rtt, hasAS, rate, n);
					if (!m_History.TryGetValue(n, out var h)) continue;
					foreach (var number in h.numbers) Acked(number);
					h.numbers.Clear();
				}
				return;
			}
			if (r.ReadBit())            // NAK
			{
				foreach (var n in ReadRanges(r))
				{
					OnLoss(); m_NaksIn++;
					if (!m_History.TryGetValue(n, out var h)) continue;
					foreach (var number in h.numbers)
					{
						var m = m_Window[number & (ResendWindow - 1)];
						if (m != null && m.Number == number && m.NextSend != 0) m.NextSend = now;
					}
				}
				return;
			}
			r.ReadBit();                // packet pair
			bool continuous = r.ReadBit(), needsAS = r.ReadBit();
			r.AlignRead(); long time = (long)r.ReadUInt64();
			uint datagramNumber = r.ReadUInt24();
			if (!OnPacket(datagramNumber, continuous, now, datagram.Length, out int skipped)) return;
			for (int i = skipped; i > 0; i--) m_Naks.Add((uint)(datagramNumber - i) & Mask);
			m_RemoteNeedsAS = needsAS;
			m_AckTime = time; m_Acks.Add(datagramNumber);
			while (r.Remaining >= 32) if (!ReadMessage(r, delivered)) break;
		}

		/// the datagram numbers of a range list
		static IEnumerable<uint> ReadRanges(RakBits r)
		{
			r.AlignRead(); int count = r.ReadUInt16();
			var list = new List<uint>();
			for (int i = 0; i < count; i++)
			{
				bool single = r.ReadByte() != 0;
				uint min = r.ReadUInt24(), max = single ? min : r.ReadUInt24();
				if (max < min) throw new RakException("range min > max");
				for (uint n = min; n <= max; n++)
				{
					if (list.Count >= 8192) return list;
					list.Add(n);
				}
			}
			return list;
		}

		void Acked(uint number)
		{
			int slot = (int)(number & (ResendWindow - 1));
			var m = m_Window[slot];
			if (m == null || m.Number != number) return;
			m_Window[slot] = null; m_Resend.Remove(m); m_Unacked -= m.Bytes;
			m_AckedBytes += (m.HeaderBits + m.Bits + 7) >> 3;
		}

		bool ReadMessage(RakBits r, List<(byte[], int)> delivered)
		{
			r.AlignRead();
			int reliability = r.ReadBits(3)[0];
			bool split = r.ReadBit();
			r.AlignRead(); int bits = r.ReadUInt16();
			var m = new Msg { Reliability = reliability, Bits = bits };
			if (m.IsReliable) m.Number = r.ReadUInt24();
			r.AlignRead();
			if (m.IsOrdered) { m.OrderIndex = r.ReadUInt24(); m.Channel = r.ReadByte(); }
			if (split) { m.SplitCount = r.ReadUInt32(); m.SplitId = r.ReadUInt16(); m.SplitIndex = r.ReadUInt32(); }
			if (bits == 0 || reliability > 4 || m.Channel >= 32 || (split && m.SplitIndex >= m.SplitCount)) return false;
			r.AlignRead(); m.Data = r.ReadBytes((bits + 7) >> 3);

			if (m.IsReliable)           // drop duplicates
			{
				uint hole = (m.Number - m_ReceivedBase) & Mask;
				if (hole >= Half || hole > MaxHole || !m_Received.Add(m.Number)) return true;
				while (m_Received.Remove(m_ReceivedBase)) m_ReceivedBase = (m_ReceivedBase + 1) & Mask;
			}
			bool sequenced = reliability == 1 || reliability == 4;
			if (sequenced && Older(m.OrderIndex, m_SequencedIn[m.Channel])) return true;
			byte[] data = m.Data;
			if (split && !Assemble(m, out data, out bits)) return true;
			if (sequenced)
			{
				m_SequencedIn[m.Channel] = (m.OrderIndex + 1) & Mask;
				delivered.Add((data, bits));
			}
			else if (reliability != 3) delivered.Add((data, bits));
			else
			{
				ref uint waiting = ref m_OrderedIn[m.Channel];
				var held = m_Held[m.Channel] ??= new();
				if (m.OrderIndex != waiting)
				{
					if (!Older(m.OrderIndex, waiting) && held.Count < MaxHeld) held[m.OrderIndex] = (data, bits);
					return true;
				}
				delivered.Add((data, bits)); waiting = (waiting + 1) & Mask;
				while (held.Remove(waiting, out var next)) { delivered.Add(next); waiting = (waiting + 1) & Mask; }
			}
			return true;
		}

		bool Assemble(Msg m, out byte[] data, out int bits)
		{
			data = null; bits = 0;
			if (!m_Splits.TryGetValue(m.SplitId, out var s))
			{
				if (m.SplitCount > MaxSplitParts || m_Splits.Count >= MaxSplits) throw new RakException("split limit");
				m_Splits[m.SplitId] = s = new Split { Parts = new byte[m.SplitCount][], Bits = new int[m.SplitCount] };
			}
			if (m.SplitIndex >= s.Parts.Length || s.Parts[m.SplitIndex] != null) return false;
			s.Parts[m.SplitIndex] = m.Data; s.Bits[m.SplitIndex] = m.Bits;
			if (++s.Count < s.Parts.Length) return false;
			m_Splits.Remove(m.SplitId);
			foreach (var b in s.Bits) bits += b;
			data = new byte[(bits + 7) >> 3];
			int stride = (s.Bits[0] + 7) >> 3;
			for (int i = 0; i < s.Parts.Length; i++)
			{
				long at = (long)i * stride;
				if (at + s.Parts[i].Length > data.Length) throw new RakException("split sizes");
				Array.Copy(s.Parts[i], 0, data, at, s.Parts[i].Length);
			}
			return true;
		}

		// ================================================================== congestion control
		/// OnGotPacket: numbering gap (to NAK) and the arrival-rate sample
		bool OnPacket(uint number, bool continuous, long now, int bytes, out int skipped)
		{
			skipped = 0;
			if (number == m_ExpectedDatagram) m_ExpectedDatagram = (number + 1) & Mask;
			else if (Newer(number, m_ExpectedDatagram))
			{
				uint gap = (number - m_ExpectedDatagram) & Mask;
				if (gap > 50000) return false;
				skipped = (int)Math.Min(gap, 1000);
				m_ExpectedDatagram = (number + 1) & Mask;
			}
			if (now > m_LastArrival)
			{
				if (continuous && m_LastArrival != 0)
				{
					m_Rates[m_RateIndex] = bytes / (double)(now - m_LastArrival);
					m_RateIndex = (m_RateIndex + 1) & 63; m_RateCount++;
				}
				m_LastArrival = now;
			}
			return true;
		}
		/// mean of the last 64 rates within [median/8, median*8); 0 until 64 samples exist
		double ArrivalRate()
		{
			if (m_RateCount < 64) return 0;
			var sorted = (double[])m_Rates.Clone(); Array.Sort(sorted);
			double median = sorted[32], sum = 0; int n = 0;
			foreach (var v in m_Rates) if (v >= median * 0.125 && v < median * 8) { sum += v; n++; }
			return n == 0 ? 0 : sum / n;
		}

		void OnAck(long rtt, bool hasAS, double rate, uint number)
		{
			if (hasAS) m_RemoteAS = rate;
			if (m_SlowStart)
			{
				m_NextBlock = m_NextDatagram;
				m_Window2 = m_AckedBytes / (double)m_Mss;
				if (m_Window2 >= 512) { m_Window2 = 512; if (m_RemoteAS != 0) EndSlowStart(); }
				if (m_Window2 < 2) m_Window2 = 2;
				return;
			}
			if (!m_Backlog) { m_NextBlock = m_NextDatagram; return; }
			m_RttHistory.Enqueue(rtt);
			if (m_RttHistory.Count > 33) m_RttHistory.Dequeue();
			if (!Newer(number, m_NextBlock) || ((number - m_NextBlock) & Mask) <= 32 || m_RttHistory.Count != 33) return;
			var h = m_RttHistory.ToArray();
			double slope = h[32] - h[0], mean = 0;
			foreach (var v in h) mean += v;
			mean /= 33;
			if (!m_HadLoss && slope >= -0.1 * mean)
			{
				if (slope <= mean * 0.1) m_SendPeriod *= 0.99 - (m_SendPeriod + 1) * (m_SendPeriod + 1) * 0.01 / 251001;
				else SlowDown();
			}
			m_HadLoss = false; m_NextBlock = m_NextDatagram;
		}
		/// a resend or a NAK
		void OnLoss()
		{
			if (m_SlowStart) { if (m_RemoteAS != 0) EndSlowStart(); }
			else if (!m_HadLoss) { SlowDown(); m_HadLoss = true; }
		}
		void SlowDown()
		{
			m_SendPeriod *= 1.04 - (m_SendPeriod + 1) * (m_SendPeriod + 1) * 0.02 / 251001;
			if (m_SendPeriod > 500) m_SendPeriod = 500;
		}
		void EndSlowStart()
		{
			m_SlowStart = false;
			m_SendPeriod = Math.Min(1.0 / m_RemoteAS, 500);
		}
	}
}
