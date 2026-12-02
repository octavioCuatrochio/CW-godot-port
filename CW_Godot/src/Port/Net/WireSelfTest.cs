using System;
using GD = Godot;

namespace CW.Net
{
	/// `--cw-selftest` case "net wire" (HOTSPOTS S02): WireBuffer must write the bytes Godot's StreamPeerBuffer wrote (the
	/// ENet wire format before the change; peers on either build must understand each other) and read them back the same.
	/// Random sequences of every Put/Get kind the game uses, including empty / non-ASCII strings and edge values.
	internal static class WireSelfTest
	{
		internal static void Run(Action<bool, string, string> report)
		{
			var rng = new Random(12345);
			int seqs = 0, values = 0, diff = 0, readBad = 0; string first = null;
			string[] strs = { "", "a", "SpawnFromServer", "ñandú – 漢字 🙂", new string('x', 300) };
			for (int n = 0; n < 400; n++)
			{
				var w = new WireBuffer(8); var g = new GD.StreamPeerBuffer();
				int len = rng.Next(1, 40);
				var kinds = new int[len]; var vals = new object[len];
				for (int i = 0; i < len; i++)
				{
					int k = kinds[i] = rng.Next(9);
					switch (k)
					{
						case 0: { byte v = (byte)rng.Next(256); vals[i] = v; w.PutU8(v); g.PutU8(v); break; }
						case 1: { short v = (short)rng.Next(short.MinValue, short.MaxValue + 1); vals[i] = v; w.Put16(v); g.Put16(v); break; }
						case 2: { ushort v = (ushort)rng.Next(65536); vals[i] = v; w.PutU16(v); g.PutU16(v); break; }
						case 3: { int v = rng.Next(3) == 0 ? int.MinValue + rng.Next(5) : rng.Next(int.MinValue, int.MaxValue); vals[i] = v; w.Put32(v); g.Put32(v); break; }
						case 4: { long v = ((long)rng.Next() << 33) ^ rng.Next() ^ (rng.Next(2) == 0 ? long.MinValue : 0); vals[i] = v; w.Put64(v); g.Put64(v); break; }
						case 5: { float v = rng.Next(6) == 0 ? float.NegativeZero : (float)(rng.NextDouble() * 2e6 - 1e6); vals[i] = v; w.PutFloat(v); g.PutFloat(v); break; }
						case 6: { double v = rng.Next(6) == 0 ? double.Epsilon : rng.NextDouble() * 1e9 - 5e8; vals[i] = v; w.PutDouble(v); g.PutDouble(v); break; }
						case 7: { string v = strs[rng.Next(strs.Length)]; vals[i] = v; w.PutUtf8String(v); g.PutUtf8String(v); break; }
						default: { var v = new byte[rng.Next(0, 20)]; rng.NextBytes(v); vals[i] = v; w.PutData(v); g.PutData(v); break; }
					}
					values++;
				}
				seqs++;
				var gb = g.DataArray; var wb = w.ToArray();
				if (!wb.AsSpan().SequenceEqual(gb)) { diff++; first ??= $"seq {n}: {wb.Length} vs {gb.Length} bytes"; continue; }
				// read back
				var r = new WireBuffer(gb);
				for (int i = 0; i < len; i++)
				{
					object got = kinds[i] switch
					{
						0 => r.GetU8(), 1 => r.Get16(), 2 => r.GetU16(), 3 => r.Get32(), 4 => r.Get64(), 5 => r.GetFloat(), 6 => r.GetDouble(), 7 => r.GetUtf8String(),
						_ => r.GetData(((byte[])vals[i]).Length),
					};
					bool same = kinds[i] switch
					{
						5 => BitConverter.SingleToInt32Bits((float)got) == BitConverter.SingleToInt32Bits((float)vals[i]),
						6 => BitConverter.DoubleToInt64Bits((double)got) == BitConverter.DoubleToInt64Bits((double)vals[i]),
						8 => ((byte[])got).AsSpan().SequenceEqual((byte[])vals[i]),
						_ => Equals(got, vals[i]),
					};
					if (!same) { readBad++; first ??= $"seq {n} value {i} kind {kinds[i]}: {got} vs {vals[i]}"; break; }
				}
				g.Dispose();
			}
			report(diff == 0 && readBad == 0, "net wire", $"{seqs} sequences, {values} values: {diff} not byte-identical to StreamPeerBuffer, {readBad} read back wrong" + (first != null ? "; first: " + first : ""));
		}
	}
}
