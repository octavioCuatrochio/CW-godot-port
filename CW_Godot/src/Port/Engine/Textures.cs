using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public enum TextureFormat { Alpha8 = 1, ARGB4444 = 2, RGB24 = 3, RGBA32 = 4, ARGB32 = 5, RGB565 = 7, DXT1 = 10, DXT5 = 12, RGBA4444 = 13, BGRA32 = 14 }
	public enum TextureWrapMode { Repeat = 0, Clamp = 1 }
	public enum FilterMode { Point = 0, Bilinear = 1, Trilinear = 2 }

	public class Texture : Object
	{
		internal Godot.Texture2D m_Godot;
		public virtual int width { get => m_Godot?.GetWidth() ?? 0; set { } }
		public virtual int height { get => m_Godot?.GetHeight() ?? 0; set { } }
		public FilterMode filterMode { get; set; } = FilterMode.Bilinear;
		public int anisoLevel { get; set; } = 1;
		public TextureWrapMode wrapMode { get; set; } = TextureWrapMode.Repeat;
		public Vector2 texelSize => new Vector2(1f / Math.Max(1, width), 1f / Math.Max(1, height));
		public static AnisotropicFiltering anisotropicFiltering { get; set; }
		public static int masterTextureLimit { get; set; }
		internal Godot.Texture2D GodotTexture => m_Godot;
	}

	public sealed class Texture2D : Texture
	{
		internal Godot.Image m_Image;      // CPU copy (for GetPixel/SetPixel/Apply or generated textures)
		internal bool m_PreFlipped;        // baked terrain alphamap: rows already top-down (_tools/bake_terrain_textures.py)
		bool m_ImageDirty;
		public TextureFormat format { get; private set; } = TextureFormat.ARGB32;
		public Texture2D(int width, int height) : this(width, height, TextureFormat.ARGB32, true) { }
		public Texture2D(int width, int height, TextureFormat format, bool mipmap) : this(width, height, format, mipmap, false) { }
		public Texture2D(int width, int height, TextureFormat format, bool mipmap, bool linear)
		{
			this.format = format;
			m_Image = Godot.Image.CreateEmpty(Math.Max(1, width), Math.Max(1, height), false, Godot.Image.Format.Rgba8);
			m_Godot = Godot.ImageTexture.CreateFromImage(RenderThread.Snap(m_Image));
		}
		internal Texture2D(Godot.Texture2D tex, string name) { m_Godot = tex; this.name = name; }
		public override int width { get { Size(); return m_W; } set { } }
		public override int height { get { Size(); return m_H; } set { } }
		// perf: the size is read from Godot once per backing object (the menus read widths thousands of times a frame); an
		// Image or Texture2D keeps its size (Apply/Resize/LoadImage assign new objects, ImageTexture.Update keeps the size)
		Godot.GodotObject m_SizeOf; int m_W, m_H;
		void Size()
		{
			Godot.GodotObject src = (Godot.GodotObject)m_Image ?? m_Godot;
			if (ReferenceEquals(src, m_SizeOf) && src != null) return;
			m_SizeOf = src;
			if (m_Image != null) { m_W = m_Image.GetWidth(); m_H = m_Image.GetHeight(); }
			else { m_W = m_Godot?.GetWidth() ?? 0; m_H = m_Godot?.GetHeight() ?? 0; }
		}
		Godot.Image Img { get { if (m_Image == null) { m_Image = RenderThread.Snap(m_Godot?.GetImage()); if (m_Image != null && m_Image.IsCompressed()) m_Image.Decompress(); m_Image?.Convert(Godot.Image.Format.Rgba8); } return m_Image; } }
		// Unity texture space: (0,0) is bottom-left; Godot images are top-down.
		public Color GetPixel(int x, int y) { var i = Img; if (i == null) return Color.clear; x = Mathf.Clamp(x, 0, i.GetWidth() - 1); y = Mathf.Clamp(y, 0, i.GetHeight() - 1); var c = i.GetPixel(x, i.GetHeight() - 1 - y); return new Color(c.R, c.G, c.B, c.A); }
		public Color GetPixelBilinear(float u, float v) { var i = Img; if (i == null) return Color.clear; return GetPixel((int)(u * i.GetWidth()), (int)(v * i.GetHeight())); }
		public void SetPixel(int x, int y, Color color) { var i = Img; if (i == null || x < 0 || y < 0 || x >= i.GetWidth() || y >= i.GetHeight()) return; i.SetPixel(x, i.GetHeight() - 1 - y, color.ToGodot()); m_ImageDirty = true; }
		// perf (HOTSPOTS H32/H35): whole-image reads and writes go through one Image.GetData / SetData instead of a native
		// GetPixel / SetPixel per pixel, with Godot 4.7.2's own RGBA8 conversions (Image::_get_color_at_ofs: byte / 255.0 in
		// double, then float; _set_color_at_ofs: uint8(CLAMP(c * 255.0, 0, 255)), truncating; NaN -> 0 as the x86 conversion
		// gives). Other formats (none are created by the port) keep the per-pixel path.
		static float FromByte(byte b) => (float)(b / 255.0);
		static byte ToByte(float c) { double d = c * 255.0; return d < 0.0 ? (byte)0 : d > 255.0 ? (byte)255 : double.IsNaN(d) ? (byte)0 : (byte)d; }
		/// CW_PIXELS_CHECK=1: every bulk read/write is compared with the per-pixel engine path (log lines "[pixels-check]")
		static readonly bool s_PixelsCheck = System.Environment.GetEnvironmentVariable("CW_PIXELS_CHECK") == "1";
		Color[] GetPixelsSlow() { var i = Img; int w = i.GetWidth(), h = i.GetHeight(); var r = new Color[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) r[y * w + x] = GetPixel(x, y); return r; }
		public Color[] GetPixels()
		{
			var i = Img;
			if (i == null || i.GetFormat() != Godot.Image.Format.Rgba8) return GetPixelsSlow();
			int w = i.GetWidth(), h = i.GetHeight();
			var r = ReadRgba8(i.GetData(), 0, w, h);
			if (s_PixelsCheck)
			{
				var slow = GetPixelsSlow(); int bad = 0;
				for (int k = 0; k < r.Length; k++) if (!r[k].Equals(slow[k])) bad++;
				Godot.GD.Print($"[pixels-check] GetPixels {name} {w}x{h}: {bad} differ");
			}
			return r;
		}
		/// Unity-order (bottom row first) colours of a w x h RGBA8 block starting at byte offset ofs (Godot rows are top-down)
		static Color[] ReadRgba8(byte[] d, int ofs, int w, int h)
		{
			var r = new Color[w * h];
			for (int y = 0; y < h; y++)
			{
				int row = ofs + (h - 1 - y) * w * 4;
				for (int x = 0; x < w; x++) { int o = row + x * 4; r[y * w + x] = new Color(FromByte(d[o]), FromByte(d[o + 1]), FromByte(d[o + 2]), FromByte(d[o + 3])); }
			}
			return r;
		}
		public Color[] GetPixels(int x, int y, int bw, int bh) { var r = new Color[bw * bh]; for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++) r[j * bw + i] = GetPixel(x + i, y + j); return r; }
		/// CW_PIXELS_CHECK=1 at boot: bulk SetPixels / GetPixels / GetPixels32(mip) against the per-pixel engine path on
		/// random colours (out-of-range values and NaN included), several sizes
		internal static void PixelsSelfTest()
		{
			if (!s_PixelsCheck) return;
			var rng = new System.Random(1234);
			foreach (var (w, h) in new[] { (1, 1), (37, 23), (64, 64), (5, 130) })
			{
				var cols = new Color[w * h];
				for (int k = 0; k < cols.Length; k++)
				{
					float F() => rng.Next(10) switch { 0 => -0.3f, 1 => 1.7f, 2 => float.NaN, _ => (float)rng.NextDouble() };
					cols[k] = new Color(F(), F(), F(), F());
				}
				var t = new Texture2D(w, h) { name = $"selftest{w}x{h}" };
				t.SetPixels(cols);   // prints its own byte comparison
				var back = t.GetPixels();   // prints its own comparison
				var t2 = new Texture2D(w, h); t2.SetPixelsSlow(cols); var slow = t2.GetPixelsSlow(); int bad = 0;
				for (int k = 0; k < back.Length; k++) if (!back[k].Equals(slow[k])) bad++;
				var m1 = t.GetPixels32(1);
				Godot.GD.Print($"[pixels-check] selftest {w}x{h}: bulk vs per-pixel round trip {bad} differ; mip1 {m1.Length} px (expected {Math.Max(1, w >> 1) * Math.Max(1, h >> 1)})");
			}
		}
		void SetPixelsSlow(Color[] colors) { int w = width, h = height; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) SetPixel(x, y, colors[y * w + x]); }
		public void SetPixels(Color[] colors)
		{
			var i = Img; int w = width, h = height;
			// the per-pixel path: no image, another format, or a short array (it writes up to the missing index, then throws)
			if (i == null || i.GetFormat() != Godot.Image.Format.Rgba8 || colors == null || colors.Length < w * h || w != i.GetWidth() || h != i.GetHeight()) { SetPixelsSlow(colors); return; }
			var d = i.GetData();
			for (int y = 0; y < h; y++)
			{
				int row = (h - 1 - y) * w * 4;
				for (int x = 0; x < w; x++) { var c = colors[y * w + x]; int o = row + x * 4; d[o] = ToByte(c.r); d[o + 1] = ToByte(c.g); d[o + 2] = ToByte(c.b); d[o + 3] = ToByte(c.a); }
			}
			if (s_PixelsCheck)
			{
				var probe = (Godot.Image)i.Duplicate(); var keep = m_Image; m_Image = probe; SetPixelsSlow(colors); m_Image = keep;
				var sd = probe.GetData(); int bad = 0; for (int k = 0; k < sd.Length && k < d.Length; k++) if (sd[k] != d[k]) bad++;
				Godot.GD.Print($"[pixels-check] SetPixels {name} {w}x{h}: {bad} bytes differ");
			}
			i.SetData(w, h, i.HasMipmaps(), Godot.Image.Format.Rgba8, d);
			m_ImageDirty = true;
		}
		public void SetPixels(int x, int y, int bw, int bh, Color[] colors) { for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++) SetPixel(x + i, y + j, colors[j * bw + i]); }
		public Color32[] GetPixels32() { var c = GetPixels(); var r = new Color32[c.Length]; for (int k = 0; k < c.Length; k++) r[k] = c[k]; return r; }
		/// Unity: the pixels of mip level `miplevel` ((width >> m) x (height >> m), at least 1). HOTSPOTS H35: this returned
		/// level 0 for every level, so Utility's screenshot downscale wrote a full-size image into a smaller texture (a
		/// cropped slice). The level comes from Godot's box-filtered mip chain (generated on a copy when the image has none).
		public Color32[] GetPixels32(int miplevel)
		{
			if (miplevel <= 0) return GetPixels32();
			var i = Img; if (i == null) return GetPixels32();
			var m = (Godot.Image)i.Duplicate();
			if (m.IsCompressed()) m.Decompress();
			if (m.GetFormat() != Godot.Image.Format.Rgba8) m.Convert(Godot.Image.Format.Rgba8);
			if (!m.HasMipmaps()) m.GenerateMipmaps();
			int lv = Math.Min(miplevel, m.GetMipmapCount());
			int w = Math.Max(1, m.GetWidth() >> lv), h = Math.Max(1, m.GetHeight() >> lv);
			var c = ReadRgba8(m.GetData(), (int)m.GetMipmapOffset(lv), w, h);
			var r = new Color32[c.Length]; for (int k = 0; k < c.Length; k++) r[k] = c[k]; return r;
		}
		public void SetPixels32(Color32[] colors, int miplevel) => SetPixels32(colors);
		public void SetPixels32(Color32[] colors) { var c = new Color[colors.Length]; for (int k = 0; k < c.Length; k++) c[k] = colors[k]; SetPixels(c); }
		public void Apply() => Apply(true, false);
		public void Apply(bool updateMipmaps) => Apply(updateMipmaps, false);
		public void Apply(bool updateMipmaps, bool makeNoLongerReadable)
		{
			if (m_Image == null) return;
			if (m_Godot is Godot.ImageTexture it && it.GetWidth() == m_Image.GetWidth() && it.GetHeight() == m_Image.GetHeight()) it.Update(RenderThread.Snap(m_Image));
			else m_Godot = Godot.ImageTexture.CreateFromImage(RenderThread.Snap(m_Image));
			m_ImageDirty = false;
		}
		public bool Resize(int width, int height) { m_Image = Godot.Image.CreateEmpty(Math.Max(1, width), Math.Max(1, height), false, Godot.Image.Format.Rgba8); m_Godot = Godot.ImageTexture.CreateFromImage(RenderThread.Snap(m_Image)); return true; }
		public bool Resize(int width, int height, TextureFormat format, bool hasMipMap) => Resize(width, height);
		public bool LoadImage(byte[] data)
		{
			if (data == null || data.Length == 0) return false;   // Unity: invalid data -> false, texture unchanged (Godot would log an error)
			var img = new Godot.Image();
			Godot.Error e = data.Length > 3 && data[0] == 0x89 && data[1] == (byte)'P' ? img.LoadPngFromBuffer(data) : img.LoadJpgFromBuffer(data);
			if (e != Godot.Error.Ok) return false;
			img.Convert(Godot.Image.Format.Rgba8); m_Image = img; m_Godot = Godot.ImageTexture.CreateFromImage(RenderThread.Snap(img)); return true;
		}
		public byte[] EncodeToPNG() => Img?.SavePngToBuffer();
		public void ReadPixels(Rect source, int destX, int destY, bool recalculateMipMaps = true) { ReadPixelsFrom(source, destX, destY); m_ImageDirty = true; }
		void ReadPixelsFrom(Rect source, int destX, int destY)
		{
			var src = SourceImage();
			if (src == null) return;
			if (m_Image == null) m_Image = Godot.Image.CreateEmpty(Math.Max(1, width), Math.Max(1, height), false, Godot.Image.Format.Rgba8);
			int sw = src.GetWidth(), sh = src.GetHeight();
			int sx0 = (int)Mathf.Clamp(source.x, 0, sw), sy0 = (int)Mathf.Clamp(source.y, 0, sh);
			int sx1 = (int)Mathf.Clamp(source.x + source.width, 0, sw), sy1 = (int)Mathf.Clamp(source.y + source.height, 0, sh);
			// Unity source origin is bottom-left; Godot images are top-down. destY stays bottom-left (SetPixel flips).
			for (int y = sy0; y < sy1; y++)
			{
				int godotSrcY = sh - 1 - y;
				int destYi = destY + (y - sy0);
				for (int x = sx0; x < sx1; x++)
				{
					var c = src.GetPixel(x, godotSrcY);
					SetPixel(destX + (x - sx0), destYi, new Color(c.R, c.G, c.B, c.A));
				}
			}
		}
		Godot.Image SourceImage()
		{
			var rt = RenderTexture.active;
			if (rt != null) { var img = RenderThread.Snap(rt.m_Godot?.GetImage()); if (img == null) return null; if (img.IsCompressed()) img.Decompress(); img.Convert(Godot.Image.Format.Rgba8); return img; }
			return ImageEffects.ScreenImage();
		}
		public void Compress(bool highQuality) { }
		public static Texture2D whiteTexture { get { if (s_White == null) { s_White = new Texture2D(4, 4); var c = new Color[16]; for (int i = 0; i < 16; i++) c[i] = Color.white; s_White.SetPixels(c); s_White.Apply(); } return s_White; } }
		public static Texture2D blackTexture { get { if (s_Black == null) { s_Black = new Texture2D(4, 4); var c = new Color[16]; for (int i = 0; i < 16; i++) c[i] = Color.black; s_Black.SetPixels(c); s_Black.Apply(); } return s_Black; } }
		static Texture2D s_White, s_Black;
	}

	public sealed class Texture3D : Texture
	{
		int m_Width, m_Height, m_Depth;
		Color[] m_Pixels;
		public Texture3D(int width, int height, int depth, TextureFormat format, bool mipmap)
		{
			m_Width = Math.Max(1, width); m_Height = Math.Max(1, height); m_Depth = Math.Max(1, depth);
			m_Pixels = new Color[m_Width * m_Height * m_Depth];
		}
		public override int width { get => m_Width; set { } }
		public override int height { get => m_Height; set { } }
		public int depth => m_Depth;
		int Index(int x, int y, int z) => (z * m_Height + y) * m_Width + x;
		public void SetPixels(Color[] colors)
		{
			int n = Math.Min(colors.Length, m_Pixels.Length);
			Array.Copy(colors, 0, m_Pixels, 0, n);
		}
		public Color[] GetPixels()
		{
			var r = new Color[m_Pixels.Length];
			Array.Copy(m_Pixels, r, m_Pixels.Length);
			return r;
		}
		public void Apply() { }
	}

	public sealed class Cubemap : Texture
	{
		internal Godot.Cubemap m_GodotCube;
		int m_Size;
		public override int width { get => m_Size; set { } }
		public override int height { get => m_Size; set { } }
		/// AssetRipper writes a Unity cubemap as one PNG of 6 square faces stacked vertically, Unity face order
		/// +X -X +Y -Y +Z -Z, which is also Godot's cubemap layer order.
		internal static Cubemap FromStrip(Godot.Image strip, string name)
		{
			int s = strip.GetWidth();
			if (strip.IsCompressed()) strip.Decompress();
			var faces = new Godot.Collections.Array<Godot.Image>();
			for (int i = 0; i < 6; i++) faces.Add(strip.GetRegion(new Godot.Rect2I(0, i * s, s, s)));
			var cube = new Godot.Cubemap(); cube.CreateFromImages(faces);
			return new Cubemap { m_GodotCube = cube, m_Size = s, name = name };
		}
	}

	public sealed class RenderTexture : Texture
	{
		internal Godot.SubViewport m_Viewport;
		int m_Width, m_Height;
		// Unity creates render textures GL_CLAMP_TO_EDGE / GL_LINEAR (apitrace of the original client)
		public RenderTexture(int width, int height, int depth) { m_Width = width; m_Height = height; this.depth = depth; wrapMode = TextureWrapMode.Clamp; }
		public RenderTexture(int width, int height, int depth, RenderTextureFormat format) : this(width, height, depth) { this.format = format; }
		public override int width { get => m_Width; set => m_Width = value; }
		public override int height { get => m_Height; set => m_Height = value; }
		public int depth { get; set; }
		public RenderTextureFormat format { get; set; }
		public bool useMipMap { get; set; }
		public bool isCubemap { get; set; }
		public static RenderTexture active { get; set; }
		bool m_Created = true;
		public bool Create() { m_Created = true; return true; }
		/// frees the SubViewport that backs this texture (Unity: the GPU resources are released; IsCreated() becomes false)
		public void Release()
		{
			m_Created = false;
			if (m_Viewport != null && Godot.GodotObject.IsInstanceValid(m_Viewport)) m_Viewport.QueueFree();
			m_Viewport = null; m_Godot = null;
		}
		public bool IsCreated() => m_Created;
		public static RenderTexture GetTemporary(int width, int height, int depthBuffer = 0, RenderTextureFormat format = RenderTextureFormat.Default) => ImageEffects.GetTemporary(width, height, depthBuffer, format);
		public static void ReleaseTemporary(RenderTexture temp) => ImageEffects.ReleaseTemporary(temp);
	}

}
