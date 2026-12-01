using System;

namespace CW.Port.Bundles
{
	/// LZMA decoder (the "LZMA alone" stream Unity 4 puts in UnityWeb bundles: 5 property bytes, then the raw stream), written
	/// from the format description in the LZMA SDK's lzma-specification (range decoder, literal coder, length decoders,
	/// distance slots with reverse bit trees and aligned bits, 12 states, 4 rep distances).
	internal static class Lzma
	{
		/// props = 5 bytes (lc/lp/pb byte, dictionary size LE); outSize = the unpacked size
		public static byte[] Decode(ReadOnlySpan<byte> props, ReadOnlySpan<byte> input, long outSize)
		{
			int d = props[0];
			if (d >= 9 * 5 * 5) throw new InvalidOperationException("LZMA: bad properties");
			int lc = d % 9; d /= 9; int lp = d % 5; int pb = d / 5;
			uint dictSize = BitConverter.ToUInt32(props.Slice(1, 4));
			var dec = new Decoder(input, lc, lp, pb, dictSize, outSize);
			dec.Run();
			return dec.Out;
		}

		/// a raw LZMA stream whose unpacked size is not stored (Inno Setup blocks and chunks): decodes until `maxOut` bytes
		/// are out, an end marker, or the input is used up (the encoder's range-coder flush means a valid stream never makes
		/// the decoder read past its end; a few bytes decoded past that point are cut off as an overrun)
		public static byte[] DecodeUnsized(ReadOnlySpan<byte> props, ReadOnlySpan<byte> input, long maxOut = long.MaxValue)
		{
			int d = props[0];
			if (d >= 9 * 5 * 5) throw new InvalidOperationException("LZMA: bad properties");
			int lc = d % 9; d /= 9; int lp = d % 5; int pb = d / 5;
			var dec = new Decoder(input, lc, lp, pb, BitConverter.ToUInt32(props.Slice(1, 4)), maxOut, growable: true);
			dec.Run();
			return dec.Out;
		}

		ref struct RangeDecoder
		{
			readonly ReadOnlySpan<byte> m_In; int m_Pos; uint m_Range, m_Code;
			/// read past the end of the input (only a stream without a known size gets here)
			public bool Overrun => m_Pos > m_In.Length;
			public RangeDecoder(ReadOnlySpan<byte> input)
			{
				m_In = input; m_Pos = 0; m_Range = 0xFFFFFFFF; m_Code = 0;
				if (Next() != 0) throw new InvalidOperationException("LZMA: bad stream start");
				for (int i = 0; i < 4; i++) m_Code = (m_Code << 8) | Next();
			}
			byte Next() { byte b = m_Pos < m_In.Length ? m_In[m_Pos] : (byte)0; m_Pos++; return b; }
			const uint kTop = 1u << 24;
			void Normalize() { if (m_Range < kTop) { m_Range <<= 8; m_Code = (m_Code << 8) | Next(); } }
			public uint DirectBits(int n)
			{
				uint res = 0;
				do
				{
					m_Range >>= 1; m_Code -= m_Range;
					uint t = 0u - (m_Code >> 31);
					m_Code += m_Range & t;
					Normalize();
					res = (res << 1) + (t + 1);
				} while (--n > 0);
				return res;
			}
			public int Bit(ref ushort p)
			{
				uint bound = (m_Range >> 11) * p;
				int sym;
				if (m_Code < bound) { p += (ushort)((2048 - p) >> 5); m_Range = bound; sym = 0; }
				else { p -= (ushort)(p >> 5); m_Code -= bound; m_Range -= bound; sym = 1; }
				Normalize();
				return sym;
			}
			public int BitTree(ushort[] probs, int off, int numBits)
			{
				int m = 1;
				for (int i = 0; i < numBits; i++) m = (m << 1) + Bit(ref probs[off + m]);
				return m - (1 << numBits);
			}
			public int ReverseBitTree(ushort[] probs, int off, int numBits)
			{
				int m = 1, sym = 0;
				for (int i = 0; i < numBits; i++) { int bit = Bit(ref probs[off + m]); m = (m << 1) + bit; sym |= bit << i; }
				return sym;
			}
		}

		sealed class LenDecoder
		{
			ushort choice = 1024, choice2 = 1024;
			readonly ushort[] low = Probs(16 << 3), mid = Probs(16 << 3), high = Probs(256);
			public int Decode(ref RangeDecoder rc, int posState)
			{
				if (rc.Bit(ref choice) == 0) return rc.BitTree(low, posState << 3, 3);
				if (rc.Bit(ref choice2) == 0) return 8 + rc.BitTree(mid, posState << 3, 3);
				return 16 + rc.BitTree(high, 0, 8);
			}
		}

		static ushort[] Probs(int n) { var a = new ushort[n]; Array.Fill(a, (ushort)1024); return a; }

		ref struct Decoder
		{
			readonly ReadOnlySpan<byte> m_Input;
			readonly int lc, lp, pb; readonly long m_OutSize; readonly bool m_Grow;
			public byte[] Out;
			public Decoder(ReadOnlySpan<byte> input, int lc, int lp, int pb, uint dictSize, long outSize, bool growable = false)
			{
				m_Input = input; this.lc = lc; this.lp = lp; this.pb = pb; m_OutSize = outSize; m_Grow = growable;
				// unsized: start at 4x the input and double as needed (the whole output is the dictionary)
				Out = new byte[growable ? Math.Min(outSize, Math.Max(4096L, (long)input.Length * 4)) : outSize];
			}
			public void Run()
			{
				var rc = new RangeDecoder(m_Input);
				var literal = Probs(0x300 << (lc + lp));
				var isMatch = Probs(12 << 4); var isRep = Probs(12); var isRepG0 = Probs(12); var isRepG1 = Probs(12); var isRepG2 = Probs(12);
				var isRep0Long = Probs(12 << 4);
				var posSlot = Probs(4 << 6); var posDecoders = Probs(1 + 114); var align = Probs(1 << 4);
				var lenDec = new LenDecoder(); var repLenDec = new LenDecoder();
				uint rep0 = 0, rep1 = 0, rep2 = 0, rep3 = 0; int state = 0;
				long pos = 0; var o = Out;
				int pbMask = (1 << pb) - 1, lpMask = (1 << lp) - 1;
				while (pos < m_OutSize)
				{
					if (m_Grow)
					{
						if (rc.Overrun) break;
						// room for the longest match (273) before each symbol
						if (pos + 273 > o.Length && o.Length < m_OutSize) { Array.Resize(ref Out, (int)Math.Min(m_OutSize, Math.Max(o.Length * 2L, pos + 273))); o = Out; }
					}
					int posState = (int)pos & pbMask;
					if (rc.Bit(ref isMatch[(state << 4) + posState]) == 0)
					{
						int prev = pos > 0 ? o[pos - 1] : 0;
						int litState = (((int)pos & lpMask) << lc) + (prev >> (8 - lc));
						int off = 0x300 * litState;
						int sym = 1;
						if (state >= 7)
						{
							int matchByte = o[pos - rep0 - 1];
							do
							{
								int matchBit = (matchByte >> 7) & 1; matchByte <<= 1;
								int bit = rc.Bit(ref literal[off + ((1 + matchBit) << 8) + sym]);
								sym = (sym << 1) | bit;
								if (matchBit != bit) break;
							} while (sym < 0x100);
						}
						while (sym < 0x100) sym = (sym << 1) | rc.Bit(ref literal[off + sym]);
						if (pos >= o.Length) break;
						o[pos++] = (byte)sym;
						state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
						continue;
					}
					int len;
					if (rc.Bit(ref isRep[state]) != 0)
					{
						if (pos == 0) throw new InvalidOperationException("LZMA: rep at start");
						if (rc.Bit(ref isRepG0[state]) == 0)
						{
							if (rc.Bit(ref isRep0Long[(state << 4) + posState]) == 0)
							{
								state = state < 7 ? 9 : 11;
								if (pos >= o.Length) break;
								o[pos] = o[pos - rep0 - 1]; pos++;
								continue;
							}
						}
						else
						{
							uint dist;
							if (rc.Bit(ref isRepG1[state]) == 0) dist = rep1;
							else
							{
								if (rc.Bit(ref isRepG2[state]) == 0) dist = rep2;
								else { dist = rep3; rep3 = rep2; }
								rep2 = rep1;
							}
							rep1 = rep0; rep0 = dist;
						}
						len = repLenDec.Decode(ref rc, posState);
						state = state < 7 ? 8 : 11;
					}
					else
					{
						rep3 = rep2; rep2 = rep1; rep1 = rep0;
						len = lenDec.Decode(ref rc, posState);
						state = state < 7 ? 7 : 10;
						int lenState = len < 3 ? len : 3;
						int slot = rc.BitTree(posSlot, lenState << 6, 6);
						if (slot < 4) rep0 = (uint)slot;
						else
						{
							int numDirect = (slot >> 1) - 1;
							uint dist = (uint)((2 | (slot & 1)) << numDirect);
							if (slot < 14) dist += (uint)rc.ReverseBitTree(posDecoders, (int)dist - slot, numDirect);
							else
							{
								dist += rc.DirectBits(numDirect - 4) << 4;
								dist += (uint)rc.ReverseBitTree(align, 0, 4);
							}
							rep0 = dist;
						}
						if (rep0 == 0xFFFFFFFF) break;   // end marker
					}
					len += 2;
					if (rep0 >= pos) throw new InvalidOperationException("LZMA: distance beyond output");
					long src = pos - rep0 - 1;
					for (int i = 0; i < len && pos < m_OutSize && pos < o.Length; i++) o[pos++] = o[src++];
				}
				// unsized: trim to what was decoded. After an overrun the last few bytes come from padding: callers read known
				// lengths (Inno headers by their counts, files by offset/size) and never use that tail
				if (m_Grow && pos < Out.Length) Array.Resize(ref Out, (int)pos);
			}
		}
	}
}
