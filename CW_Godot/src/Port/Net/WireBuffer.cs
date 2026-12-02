using System;
using System.Buffers.Binary;
using System.Text;

namespace CW.Net
{
	/// HOTSPOTS S02: the ENet wire buffer in C#. It replaces Godot's StreamPeerBuffer (an engine call per value, a Godot
	/// object per message, a copy per DataArray read) with the SAME bytes: little-endian integers and IEEE floats,
	/// PutUtf8String = u32 byte length + UTF-8, PutData = the raw bytes. `--cw-selftest` "net wire" compares both.
	/// Writing appends at the end; reading moves a cursor. Reading past the end gives zeros and stops at the end
	/// (StreamPeerBuffer reports an error and returns zeros).
	internal sealed class WireBuffer
	{
		byte[] m_Data; int m_Len, m_Pos;
		static readonly UTF8Encoding s_Utf8 = new(false, false);
		internal WireBuffer(int capacity = 64) { m_Data = new byte[Math.Max(16, capacity)]; }
		/// a reader over data[offset..] (not copied: the caller keeps the array unchanged)
		internal WireBuffer(byte[] data, int offset = 0) { m_Data = data ?? Array.Empty<byte>(); m_Len = m_Data.Length; m_Pos = Math.Clamp(offset, 0, m_Len); }
		internal int Size => m_Len;
		internal int Position => m_Pos;
		internal void Clear() { m_Len = 0; m_Pos = 0; }
		/// the written bytes, as a new array of exactly Size
		internal byte[] ToArray() { var a = new byte[m_Len]; Buffer.BlockCopy(m_Data, 0, a, 0, m_Len); return a; }
		internal ReadOnlySpan<byte> Written => new(m_Data, 0, m_Len);

		Span<byte> Grow(int n)
		{
			if (m_Len + n > m_Data.Length) Array.Resize(ref m_Data, Math.Max(m_Data.Length * 2, m_Len + n));
			var s = new Span<byte>(m_Data, m_Len, n); m_Len += n; m_Pos = m_Len; return s;
		}
		internal void PutU8(byte v) => Grow(1)[0] = v;
		internal void Put16(short v) => BinaryPrimitives.WriteInt16LittleEndian(Grow(2), v);
		internal void PutU16(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Grow(2), v);
		internal void Put32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Grow(4), v);
		internal void Put64(long v) => BinaryPrimitives.WriteInt64LittleEndian(Grow(8), v);
		internal void PutFloat(float v) => BinaryPrimitives.WriteSingleLittleEndian(Grow(4), v);
		internal void PutDouble(double v) => BinaryPrimitives.WriteDoubleLittleEndian(Grow(8), v);
		internal void PutData(ReadOnlySpan<byte> d) => d.CopyTo(Grow(d.Length));
		internal void PutUtf8String(string s)
		{
			s ??= "";
			int n = s_Utf8.GetByteCount(s);
			Put32(n);
			s_Utf8.GetBytes(s, Grow(n));
		}

		ReadOnlySpan<byte> Take(int n)
		{
			if (n < 0 || m_Pos + n > m_Len) { m_Pos = m_Len; return default; }
			var s = new ReadOnlySpan<byte>(m_Data, m_Pos, n); m_Pos += n; return s;
		}
		internal byte GetU8() { var s = Take(1); return s.Length == 1 ? s[0] : (byte)0; }
		internal short Get16() { var s = Take(2); return s.Length == 2 ? BinaryPrimitives.ReadInt16LittleEndian(s) : (short)0; }
		internal ushort GetU16() { var s = Take(2); return s.Length == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(s) : (ushort)0; }
		internal int Get32() { var s = Take(4); return s.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(s) : 0; }
		internal long Get64() { var s = Take(8); return s.Length == 8 ? BinaryPrimitives.ReadInt64LittleEndian(s) : 0L; }
		internal float GetFloat() { var s = Take(4); return s.Length == 4 ? BinaryPrimitives.ReadSingleLittleEndian(s) : 0f; }
		internal double GetDouble() { var s = Take(8); return s.Length == 8 ? BinaryPrimitives.ReadDoubleLittleEndian(s) : 0.0; }
		internal string GetUtf8String() { int n = Get32(); var s = Take(n); return s.Length == 0 ? "" : s_Utf8.GetString(s); }
		internal byte[] GetData(int n) { var s = Take(n); return s.ToArray(); }
	}
}
