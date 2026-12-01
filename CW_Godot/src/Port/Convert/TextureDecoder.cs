using System;

namespace CW.Port.Bundles
{
	/// Texture2D (class 28) -> RGBA8 pixels, top mip only, rows top to bottom (Unity stores them bottom-up).
	/// Formats seen in this game's bundles: Alpha8 (1), ARGB4444 (2), RGB24 (3), RGBA32 (4), ARGB32 (5), RGB565 (7),
	/// DXT1 (10), DXT5 (12), RGBA4444 (13).
	internal sealed class TextureData
	{
		public string Name; public int Width, Height, Format, WrapMode, FilterMode, Aniso; public bool MipMap;
		public byte[] Rgba;   // Width * Height * 4, top row first; null when the format is not supported
	}

	internal static class TextureDecoder
	{
		public static TextureData Read(Node t)
		{
			var d = new TextureData
			{
				Name = t.S("m_Name"), Width = (int)t.L("m_Width"), Height = (int)t.L("m_Height"), Format = (int)t.L("m_TextureFormat"),
				MipMap = t.L("m_MipMap") != 0,
			};
			if (t.N("m_TextureSettings") is { } ts) { d.WrapMode = (int)ts.L("m_WrapMode"); d.FilterMode = (int)ts.L("m_FilterMode"); d.Aniso = (int)ts.L("m_Aniso"); }
			var data = t["image data"] as byte[];
			if (data == null || d.Width <= 0 || d.Height <= 0) return d;
			var bottomUp = Decode(data, d.Width, d.Height, d.Format);
			if (bottomUp == null) return d;
			int row = d.Width * 4; d.Rgba = new byte[bottomUp.Length];
			for (int y = 0; y < d.Height; y++) Buffer.BlockCopy(bottomUp, y * row, d.Rgba, (d.Height - 1 - y) * row, row);
			return d;
		}

		/// Cubemap (class 89): 6 faces (+X -X +Y -Y +Z -Z) of m_CompleteImageSize bytes each (top mip first) -> one
		/// vertical strip, width x (6 * width), each face's rows as stored (AssetRipper's cubemap PNGs, which Cubemap.FromStrip reads: unlike a 2D texture, no row flip; checked pixel for pixel on 47 cubemaps)
		public static TextureData ReadCubemap(Node t)
		{
			var d = new TextureData { Name = t.S("m_Name"), Width = (int)t.L("m_Width"), Height = (int)t.L("m_Height"), Format = (int)t.L("m_TextureFormat"), MipMap = t.L("m_MipMap") != 0 };
			if (t.N("m_TextureSettings") is { } ts) { d.WrapMode = (int)ts.L("m_WrapMode"); d.FilterMode = (int)ts.L("m_FilterMode"); d.Aniso = (int)ts.L("m_Aniso"); }
			var data = t["image data"] as byte[]; int face = (int)t.L("m_CompleteImageSize");
			if (data == null || d.Width <= 0 || face <= 0 || data.Length < face * 6) return d;
			int row = d.Width * 4, fsz = row * d.Height;
			var strip = new byte[fsz * 6];
			for (int f = 0; f < 6; f++)
			{
				var px = Decode(data.AsSpan(f * face, face).ToArray(), d.Width, d.Height, d.Format);
				if (px == null) return d;
				for (int y = 0; y < d.Height; y++) Buffer.BlockCopy(px, y * row, strip, f * fsz + y * row, row);
			}
			d.Rgba = strip; d.Height *= 6;
			return d;
		}

		static byte[] Decode(byte[] s, int w, int h, int fmt)
		{
			var o = new byte[w * h * 4];
			switch (fmt)
			{
				case 1: for (int i = 0; i < w * h; i++) { o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = 255; o[i * 4 + 3] = s[i]; } return o;
				case 3: for (int i = 0; i < w * h; i++) { o[i * 4] = s[i * 3]; o[i * 4 + 1] = s[i * 3 + 1]; o[i * 4 + 2] = s[i * 3 + 2]; o[i * 4 + 3] = 255; } return o;
				case 4: Buffer.BlockCopy(s, 0, o, 0, o.Length); return o;
				case 5: for (int i = 0; i < w * h; i++) { o[i * 4] = s[i * 4 + 1]; o[i * 4 + 1] = s[i * 4 + 2]; o[i * 4 + 2] = s[i * 4 + 3]; o[i * 4 + 3] = s[i * 4]; } return o;
				case 7:
					for (int i = 0; i < w * h; i++)
					{
						int v = s[i * 2] | s[i * 2 + 1] << 8;
						o[i * 4] = Ex5(v >> 11); o[i * 4 + 1] = Ex6(v >> 5 & 63); o[i * 4 + 2] = Ex5(v & 31); o[i * 4 + 3] = 255;
					}
					return o;
				case 2: case 13:
					for (int i = 0; i < w * h; i++)
					{
						int v = s[i * 2] | s[i * 2 + 1] << 8;
						int a = v >> 12 & 15, b = v >> 8 & 15, c = v >> 4 & 15, e = v & 15;
						// ARGB4444: a r g b (high to low); RGBA4444: r g b a
						if (fmt == 2) { o[i * 4] = (byte)(b * 17); o[i * 4 + 1] = (byte)(c * 17); o[i * 4 + 2] = (byte)(e * 17); o[i * 4 + 3] = (byte)(a * 17); }
						else { o[i * 4] = (byte)(a * 17); o[i * 4 + 1] = (byte)(b * 17); o[i * 4 + 2] = (byte)(c * 17); o[i * 4 + 3] = (byte)(e * 17); }
					}
					return o;
				case 10: case 12: DecodeDxt(s, w, h, fmt == 12, o); return o;
			}
			return null;
		}

		static byte Ex5(int v) => (byte)(v << 3 | v >> 2);
		static byte Ex6(int v) => (byte)(v << 2 | v >> 4);

		/// BC1 (DXT1, with the 1-bit alpha / 3-colour mode) and BC3 (DXT5: BC4-style alpha block + BC1 colour block)
		static void DecodeDxt(byte[] s, int w, int h, bool dxt5, byte[] o)
		{
			int bw = (w + 3) / 4, bh = (h + 3) / 4, bs = dxt5 ? 16 : 8;
			// all scratch buffers allocated once: a stackalloc inside the block loop is only freed when the method returns
			// (a 2048x2048 DXT5 texture in the entity bundles overflowed the stack: 32 bytes per 4x4 block)
			Span<byte> alpha = stackalloc byte[16]; Span<byte> col = stackalloc byte[16]; Span<int> pal = stackalloc int[8];
			for (int by = 0; by < bh; by++)
				for (int bx = 0; bx < bw; bx++)
				{
					int p = (by * bw + bx) * bs;
					if (p + bs > s.Length) return;
					if (dxt5)
					{
						int a0 = s[p], a1 = s[p + 1];
						pal[0] = a0; pal[1] = a1;
						if (a0 > a1) for (int i = 1; i < 7; i++) pal[1 + i] = ((7 - i) * a0 + i * a1) / 7;
						else { for (int i = 1; i < 5; i++) pal[1 + i] = ((5 - i) * a0 + i * a1) / 5; pal[6] = 0; pal[7] = 255; }
						ulong bits = 0; for (int i = 0; i < 6; i++) bits |= (ulong)s[p + 2 + i] << (8 * i);
						for (int i = 0; i < 16; i++) alpha[i] = (byte)pal[(int)(bits >> (3 * i) & 7)];
						p += 8;
					}
					int c0 = s[p] | s[p + 1] << 8, c1 = s[p + 2] | s[p + 3] << 8;
					Span<byte> c = col;
					byte r0 = Ex5(c0 >> 11), g0 = Ex6(c0 >> 5 & 63), b0 = Ex5(c0 & 31), r1 = Ex5(c1 >> 11), g1 = Ex6(c1 >> 5 & 63), b1 = Ex5(c1 & 31);
					c[0] = r0; c[1] = g0; c[2] = b0; c[3] = 255; c[4] = r1; c[5] = g1; c[6] = b1; c[7] = 255;
					if (c0 > c1 || dxt5)
					{
						c[8] = (byte)((2 * r0 + r1) / 3); c[9] = (byte)((2 * g0 + g1) / 3); c[10] = (byte)((2 * b0 + b1) / 3); c[11] = 255;
						c[12] = (byte)((r0 + 2 * r1) / 3); c[13] = (byte)((g0 + 2 * g1) / 3); c[14] = (byte)((b0 + 2 * b1) / 3); c[15] = 255;
					}
					else
					{
						c[8] = (byte)((r0 + r1) / 2); c[9] = (byte)((g0 + g1) / 2); c[10] = (byte)((b0 + b1) / 2); c[11] = 255;
						c[12] = 0; c[13] = 0; c[14] = 0; c[15] = 0;
					}
					uint idx = (uint)(s[p + 4] | s[p + 5] << 8 | s[p + 6] << 16 | s[p + 7] << 24);
					for (int py = 0; py < 4; py++)
						for (int px = 0; px < 4; px++)
						{
							int x = bx * 4 + px, y = by * 4 + py; if (x >= w || y >= h) continue;
							int k = (int)(idx >> (2 * (py * 4 + px)) & 3), q = (y * w + x) * 4;
							o[q] = c[k * 4]; o[q + 1] = c[k * 4 + 1]; o[q + 2] = c[k * 4 + 2];
							o[q + 3] = dxt5 ? alpha[py * 4 + px] : c[k * 4 + 3];
						}
				}
		}
	}
}
