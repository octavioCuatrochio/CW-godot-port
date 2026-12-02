using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

// RakNet 3.7x BitStream as in CWClient.exe: bits MSB first, multi-byte values big-endian, u24 little-endian.
// Layouts: HISTORY.md (RAKNET).
namespace CW.Net.RakNet
{
	/// reading past the end or a malformed value: the datagram/message is dropped
	public sealed class RakException : IOException { public RakException(string m) : base(m) { } }

	public sealed class RakBits
	{
		byte[] m_Data;
		int m_Bits;       // written / readable bits
		int m_Pos;        // read position in bits

		public RakBits() { m_Data = new byte[64]; }
		/// reader over received bytes
		public RakBits(byte[] data, int offset = 0, int bits = -1)
		{
			m_Data = data; m_Bits = bits < 0 ? data.Length * 8 : bits; m_Pos = offset * 8;
		}

		/// a second reader over the same bytes, at the same position
		public RakBits Fork() => (RakBits)MemberwiseClone();
		/// a reader at the start of the same bytes
		public RakBits Whole() => new(m_Data, 0, m_Bits);
		public int BitLength => m_Bits;
		public int ByteLength => (m_Bits + 7) >> 3;
		public int Remaining => m_Bits - m_Pos;
		public byte[] ToArray() { var a = new byte[ByteLength]; Array.Copy(m_Data, a, a.Length); return a; }

		// ------------------------------------------------------------------ bits
		void Reserve(int bits)
		{
			int need = (m_Bits + bits + 7) >> 3;
			if (need > m_Data.Length) Array.Resize(ref m_Data, Math.Max(need, m_Data.Length * 2));
		}
		public void WriteBit(bool v)
		{
			Reserve(1);
			int o = m_Bits >> 3, s = m_Bits & 7;
			if (s == 0) m_Data[o] = 0;
			if (v) m_Data[o] |= (byte)(0x80 >> s);
			m_Bits++;
		}
		public bool ReadBit()
		{
			if (m_Pos >= m_Bits) throw new RakException("bit stream underflow");
			bool v = (m_Data[m_Pos >> 3] & (0x80 >> (m_Pos & 7))) != 0;
			m_Pos++; return v;
		}
		/// BitStream::WriteBits: whole bytes in order; a last partial byte takes its low bits (rightAligned) or high bits
		public void WriteBits(byte[] src, int bits, bool rightAligned = true, int offset = 0)
		{
			Reserve(bits);
			for (int i = offset; bits > 0; i++, bits -= 8)
			{
				int n = Math.Min(bits, 8);
				int b = src[i];
				if (n < 8 && rightAligned) b = (b << (8 - n)) & 0xff;
				for (int k = 0; k < n; k++) WriteBit((b & (0x80 >> k)) != 0);
			}
		}
		public byte[] ReadBits(int bits, bool rightAligned = true)
		{
			if (bits < 0 || bits > Remaining) throw new RakException("bit stream underflow");
			var a = new byte[(bits + 7) >> 3];
			for (int i = 0; bits > 0; i++, bits -= 8)
			{
				int n = Math.Min(bits, 8), b = 0;
				for (int k = 0; k < n; k++) if (ReadBit()) b |= 0x80 >> k;
				if (n < 8 && rightAligned) b >>= 8 - n;
				a[i] = (byte)b;
			}
			return a;
		}
		public void AlignWrite() { while ((m_Bits & 7) != 0) WriteBit(false); }
		public void AlignRead() { m_Pos = (m_Pos + 7) & ~7; }

		// ------------------------------------------------------------------ values
		/// the first count bytes of v, as WriteBytes of a copy of them would write (HOTSPOTS H13: no copy when aligned)
		public void WriteBytes(byte[] v, int count)
		{
			if ((m_Bits & 7) == 0) { Reserve(count * 8); Array.Copy(v, 0, m_Data, m_Bits >> 3, count); m_Bits += count * 8; }
			else { var d = new byte[count]; Array.Copy(v, d, count); WriteBits(d, count * 8); }
		}
		public void WriteBytes(byte[] v) { if ((m_Bits & 7) == 0) { Reserve(v.Length * 8); Array.Copy(v, 0, m_Data, m_Bits >> 3, v.Length); m_Bits += v.Length * 8; } else WriteBits(v, v.Length * 8); }
		public byte[] ReadBytes(int n)
		{
			if (n < 0 || n > Remaining >> 3) throw new RakException("bit stream underflow");
			if ((m_Pos & 7) != 0) return ReadBits(n * 8);
			var a = new byte[n]; Array.Copy(m_Data, m_Pos >> 3, a, 0, n); m_Pos += n * 8; return a;
		}
		void WriteBE(ulong v, int bytes) { for (int i = bytes - 1; i >= 0; i--) WriteByte((byte)(v >> (i * 8))); }
		ulong ReadBE(int bytes) { var a = ReadBytes(bytes); ulong v = 0; foreach (var b in a) v = (v << 8) | b; return v; }
		public void WriteByte(byte v) { if ((m_Bits & 7) == 0) { Reserve(8); m_Data[m_Bits >> 3] = v; m_Bits += 8; } else { Reserve(8); for (int k = 0; k < 8; k++) WriteBit((v & (0x80 >> k)) != 0); } }
		public byte ReadByte() => ReadBytes(1)[0];
		public void WriteUInt16(ushort v) => WriteBE(v, 2);
		public ushort ReadUInt16() => (ushort)ReadBE(2);
		public void WriteInt32(int v) => WriteBE((uint)v, 4);
		public int ReadInt32() => (int)ReadBE(4);
		public void WriteUInt32(uint v) => WriteBE(v, 4);
		public uint ReadUInt32() => (uint)ReadBE(4);
		public void WriteUInt64(ulong v) => WriteBE(v, 8);
		public ulong ReadUInt64() => ReadBE(8);
		public void WriteSingle(float v) => WriteBE((uint)BitConverter.SingleToInt32Bits(v), 4);
		public float ReadSingle() => BitConverter.Int32BitsToSingle(ReadInt32());
		/// byte-aligned little-endian 24 bits (datagram, message and ordering numbers)
		public void WriteUInt24(uint v) { AlignWrite(); WriteByte((byte)v); WriteByte((byte)(v >> 8)); WriteByte((byte)(v >> 16)); }
		public uint ReadUInt24() { AlignRead(); var a = ReadBytes(3); return (uint)(a[0] | a[1] << 8 | a[2] << 16); }

		/// WriteCompressed of an unsigned 32-bit value. The value is byte-swapped to network order first and the
		/// compression then runs from the last byte, as the original does.
		public void WriteCompressedUInt32(uint v)
		{
			var a = new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
			for (int i = 3; i > 0; i--)
			{
				if (a[i] != 0) { WriteBit(false); WriteBits(a, (i + 1) * 8); return; }
				WriteBit(true);
			}
			bool small = (a[0] & 0xf0) == 0;
			WriteBit(small); WriteBits(a, small ? 4 : 8);
		}
		public uint ReadCompressedUInt32()
		{
			var a = new byte[4];
			int i = 3;
			for (; i > 0; i--)
			{
				if (!ReadBit()) { var r = ReadBits((i + 1) * 8); Array.Copy(r, a, i + 1); break; }
			}
			if (i == 0) a[0] = ReadBits(ReadBit() ? 4 : 8)[0];
			return (uint)(a[0] << 24 | a[1] << 16 | a[2] << 8 | a[3]);
		}
		public void WriteCompressedByte(byte v)
		{
			bool small = (v & 0xf0) == 0;
			WriteBit(small); WriteBits(new[] { v }, small ? 4 : 8);
		}
		public byte ReadCompressedByte() => ReadBits(ReadBit() ? 4 : 8)[0];

		/// StringCompressor::EncodeString: compressed bit count, then the Huffman bits
		public void WriteString(string s, int maxBytes = int.MaxValue)
		{
			var text = Encoding.UTF8.GetBytes(s ?? "");
			int zero = Array.IndexOf(text, (byte)0);
			int n = zero < 0 ? text.Length : zero;
			if (n >= maxBytes) n = maxBytes - 1;
			var enc = new RakBits();
			RakHuffman.Encode(text, n, enc);
			WriteCompressedUInt32((uint)enc.BitLength);
			WriteBits(enc.m_Data, enc.BitLength, false);
		}
		public string ReadString(int maxBytes = 4096)
		{
			uint bits = ReadCompressedUInt32();
			if (bits > (uint)Remaining) throw new RakException("string length");
			var o = new List<byte>();
			RakHuffman.Decode(this, (int)bits, o, maxBytes - 1);
			return Encoding.UTF8.GetString(o.ToArray());
		}

		/// SystemAddress: IPv4 bytes inverted, port big-endian. null = RakNet's unassigned address
		public void WriteAddress(IPEndPoint ep)
		{
			var ip = ep == null ? new byte[] { 255, 255, 255, 255 } : ep.Address.MapToIPv4().GetAddressBytes();
			foreach (var b in ip) WriteByte((byte)~b);
			WriteUInt16(ep == null ? (ushort)0xffff : (ushort)ep.Port);
		}
		public IPEndPoint ReadAddress()
		{
			var ip = ReadBytes(4);
			for (int i = 0; i < 4; i++) ip[i] = (byte)~ip[i];
			return new IPEndPoint(new IPAddress(ip), ReadUInt16());
		}
	}
}
