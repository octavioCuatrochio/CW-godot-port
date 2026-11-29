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
		public float mipMapBias { get; set; }
		public Vector2 texelSize => new Vector2(1f / Math.Max(1, width), 1f / Math.Max(1, height));
		public static AnisotropicFiltering anisotropicFiltering { get; set; }
		public static int masterTextureLimit { get; set; }
		public IntPtr GetNativeTexturePtr() => IntPtr.Zero;
		internal Godot.Texture2D GodotTexture => m_Godot;
	}

	public sealed class Texture2D : Texture
	{
		internal Godot.Image m_Image;      // CPU copy (for GetPixel/SetPixel/Apply or generated textures)
		internal bool m_PreFlipped;        // baked terrain alphamap: rows already top-down (_tools/bake_terrain_textures.py)
		bool m_ImageDirty;
		public TextureFormat format { get; private set; } = TextureFormat.ARGB32;
		public int mipmapCount => m_Godot is Godot.ImageTexture it ? it.GetImage()?.GetMipmapCount() + 1 ?? 1 : 1;
		public Texture2D(int width, int height) : this(width, height, TextureFormat.ARGB32, true) { }
		public Texture2D(int width, int height, TextureFormat format, bool mipmap) : this(width, height, format, mipmap, false) { }
		public Texture2D(int width, int height, TextureFormat format, bool mipmap, bool linear)
		{
			this.format = format;
			m_Image = Godot.Image.CreateEmpty(Math.Max(1, width), Math.Max(1, height), false, Godot.Image.Format.Rgba8);
			m_Godot = Godot.ImageTexture.CreateFromImage(m_Image);
		}
		internal Texture2D(Godot.Texture2D tex, string name) { m_Godot = tex; this.name = name; }
		public override int width { get => m_Image?.GetWidth() ?? base.width; set { } }
		public override int height { get => m_Image?.GetHeight() ?? base.height; set { } }
		Godot.Image Img { get { if (m_Image == null) { m_Image = m_Godot?.GetImage(); if (m_Image != null && m_Image.IsCompressed()) m_Image.Decompress(); m_Image?.Convert(Godot.Image.Format.Rgba8); } return m_Image; } }
		// Unity texture space: (0,0) is bottom-left; Godot images are top-down.
		public Color GetPixel(int x, int y) { var i = Img; if (i == null) return Color.clear; x = Mathf.Clamp(x, 0, i.GetWidth() - 1); y = Mathf.Clamp(y, 0, i.GetHeight() - 1); var c = i.GetPixel(x, i.GetHeight() - 1 - y); return new Color(c.R, c.G, c.B, c.A); }
		public Color GetPixelBilinear(float u, float v) { var i = Img; if (i == null) return Color.clear; return GetPixel((int)(u * i.GetWidth()), (int)(v * i.GetHeight())); }
		public void SetPixel(int x, int y, Color color) { var i = Img; if (i == null || x < 0 || y < 0 || x >= i.GetWidth() || y >= i.GetHeight()) return; i.SetPixel(x, i.GetHeight() - 1 - y, color.ToGodot()); m_ImageDirty = true; }
		public Color[] GetPixels() { var i = Img; int w = i.GetWidth(), h = i.GetHeight(); var r = new Color[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) r[y * w + x] = GetPixel(x, y); return r; }
		public Color[] GetPixels(int x, int y, int bw, int bh) { var r = new Color[bw * bh]; for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++) r[j * bw + i] = GetPixel(x + i, y + j); return r; }
		public void SetPixels(Color[] colors) { int w = width, h = height; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) SetPixel(x, y, colors[y * w + x]); }
		public void SetPixels(int x, int y, int bw, int bh, Color[] colors) { for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++) SetPixel(x + i, y + j, colors[j * bw + i]); }
		public Color32[] GetPixels32() => GetPixels().Select(c => (Color32)c).ToArray();
		public Color32[] GetPixels32(int miplevel) => GetPixels32();
		public void SetPixels32(Color32[] colors, int miplevel) => SetPixels32(colors);
		public void SetPixels32(Color32[] colors) => SetPixels(colors.Select(c => (Color)c).ToArray());
		public void Apply() => Apply(true, false);
		public void Apply(bool updateMipmaps) => Apply(updateMipmaps, false);
		public void Apply(bool updateMipmaps, bool makeNoLongerReadable)
		{
			if (m_Image == null) return;
			if (m_Godot is Godot.ImageTexture it && it.GetWidth() == m_Image.GetWidth() && it.GetHeight() == m_Image.GetHeight()) it.Update(m_Image);
			else m_Godot = Godot.ImageTexture.CreateFromImage(m_Image);
			m_ImageDirty = false;
		}
		public bool Resize(int width, int height) { m_Image = Godot.Image.CreateEmpty(Math.Max(1, width), Math.Max(1, height), false, Godot.Image.Format.Rgba8); m_Godot = Godot.ImageTexture.CreateFromImage(m_Image); return true; }
		public bool Resize(int width, int height, TextureFormat format, bool hasMipMap) => Resize(width, height);
		public bool LoadImage(byte[] data)
		{
			if (data == null || data.Length == 0) return false;   // Unity: invalid data -> false, texture unchanged (Godot would log an error)
			var img = new Godot.Image();
			Godot.Error e = data.Length > 3 && data[0] == 0x89 && data[1] == (byte)'P' ? img.LoadPngFromBuffer(data) : img.LoadJpgFromBuffer(data);
			if (e != Godot.Error.Ok) return false;
			img.Convert(Godot.Image.Format.Rgba8); m_Image = img; m_Godot = Godot.ImageTexture.CreateFromImage(img); return true;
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
			if (rt != null) { var img = rt.m_Godot?.GetImage(); if (img == null) return null; if (img.IsCompressed()) img.Decompress(); img.Convert(Godot.Image.Format.Rgba8); return img; }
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
		public bool isPowerOfTwo { get; set; }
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
		/// Unity: the contents become undefined. Here an RT is re-rendered by its camera (or rewritten by a Blit) every frame,
		/// so there is nothing to clear.
		public void DiscardContents() { }
		public static RenderTexture GetTemporary(int width, int height, int depthBuffer = 0, RenderTextureFormat format = RenderTextureFormat.Default) => ImageEffects.GetTemporary(width, height, depthBuffer, format);
		public static void ReleaseTemporary(RenderTexture temp) => ImageEffects.ReleaseTemporary(temp);
		/// Unity: makes this render texture available to every shader as that global property
		public void SetGlobalShaderProperty(string propertyName)
		{
			var tex = m_Godot ?? (m_Viewport != null && Godot.GodotObject.IsInstanceValid(m_Viewport) ? m_Viewport.GetTexture() : null);
			if (tex != null && !string.IsNullOrEmpty(propertyName)) CW.Port.RenderCache.Global(propertyName, tex);
		}
	}

}
