using System;
using System.IO;
using System.IO.Compression;

namespace CW.Port.Bundles
{
	/// RGBA8 -> PNG for the converter. Godot's Image.SavePng compresses at a fixed high level and was ~30% of the
	/// conversion time; this writes the same pixels (PNG is lossless: Image.LoadFromFile reads them back identically) with
	/// the Up filter (rows minus the row above) and zlib level 2. Measured on the 71 weapon bundles, 8 threads: level 1
	/// 8.4 s / 435 MB, level 2 14.4 s / 312 MB, level 3 19.1 s / 301 MB, level 6 20.9 s / 290 MB (Godot's PNGs: 295 MB):
	/// level 2 keeps the disk cost at +6%. Thread-safe (no shared state), so bundles convert in parallel.
	internal static class PngWriter
	{
		public static void Save(string path, int width, int height, byte[] rgba)
		{
			if (rgba.Length < (long)width * height * 4) throw new ArgumentException("PNG: pixel data too short");
			using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
			fs.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A });
			var ihdr = new byte[13];
			WriteBE(ihdr, 0, (uint)width); WriteBE(ihdr, 4, (uint)height);
			ihdr[8] = 8; ihdr[9] = 6; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;   // 8-bit, RGBA, deflate, adaptive filters, no interlace
			Chunk(fs, "IHDR", ihdr, ihdr.Length);
			int stride = width * 4;
			var idat = new MemoryStream(rgba.Length / 2 + 1024);
			using (var z = new ZLibStream(idat, new ZLibCompressionOptions { CompressionLevel = 2 }, leaveOpen: true))
			{
				var row = new byte[stride + 1];
				for (int y = 0; y < height; y++)
				{
					int o = y * stride;
					if (y == 0) { row[0] = 0; Buffer.BlockCopy(rgba, o, row, 1, stride); }   // None
					else
					{
						row[0] = 2;   // Up
						int p = o - stride;
						for (int i = 0; i < stride; i++) row[i + 1] = (byte)(rgba[o + i] - rgba[p + i]);
					}
					z.Write(row, 0, row.Length);
				}
			}
			Chunk(fs, "IDAT", idat.GetBuffer(), (int)idat.Length);
			Chunk(fs, "IEND", Array.Empty<byte>(), 0);
		}

		static void WriteBE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

		static void Chunk(Stream s, string type, byte[] data, int len)
		{
			var hdr = new byte[8]; WriteBE(hdr, 0, (uint)len);
			for (int i = 0; i < 4; i++) hdr[4 + i] = (byte)type[i];
			s.Write(hdr, 0, 8); s.Write(data, 0, len);
			uint c = Crc(0xFFFFFFFFu, hdr.AsSpan(4, 4)); c = Crc(c, data.AsSpan(0, len));
			var crc = new byte[4]; WriteBE(crc, 0, ~c); s.Write(crc, 0, 4);
		}

		static readonly uint[] s_Crc = Build();
		static uint[] Build() { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; } return t; }
		static uint Crc(uint c, ReadOnlySpan<byte> b) { foreach (var x in b) c = s_Crc[(c ^ x) & 0xFF] ^ (c >> 8); return c; }
	}
}
