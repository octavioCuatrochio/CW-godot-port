using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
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
			if (tex != null && !string.IsNullOrEmpty(propertyName)) Godot.RenderingServer.GlobalShaderParameterSet(propertyName, tex);
		}
	}

	public sealed class Shader : Object
	{
		internal string m_Name;
		static readonly Dictionary<string, Shader> s_Found = new();
		/// Unity returns the same shader asset for the same name (reference comparisons and Shader.maximumLOD see one object).
		public static Shader Find(string name)
		{
			name ??= "";
			if (!s_Found.TryGetValue(name, out var s)) s_Found[name] = s = new Shader { m_Name = name, name = name };
			return s;
		}
		public bool isSupported => true;
		public int maximumLOD { get; set; }
		public static int globalMaximumLOD { get; set; }
		public int renderQueue => 2000;
		static readonly HashSet<string> s_Keywords = new();
		public static void EnableKeyword(string keyword) { if (keyword != null) s_Keywords.Add(keyword); }
		public static void DisableKeyword(string keyword) { if (keyword != null) s_Keywords.Remove(keyword); }
		public static bool IsKeywordEnabled(string keyword) => keyword != null && s_Keywords.Contains(keyword);
		public static void SetGlobalColor(string propertyName, Color color) { Material.s_Globals[propertyName] = color; GeneratedShaders.OnGlobalChanged(propertyName, color); }
		public static void SetGlobalFloat(string propertyName, float value) { Material.s_Globals[propertyName] = value; GeneratedShaders.OnGlobalChanged(propertyName, value); }
		public static void SetGlobalTexture(string propertyName, Texture tex) { Material.s_Globals[propertyName] = tex; GeneratedShaders.OnGlobalChanged(propertyName, tex); }
		public static void SetGlobalVector(string propertyName, Vector4 vec) { Material.s_Globals[propertyName] = vec; GeneratedShaders.OnGlobalChanged(propertyName, vec); }
		public static void SetGlobalMatrix(string propertyName, Matrix4x4 mat) => Material.s_Globals[propertyName] = mat;
		public static int PropertyToID(string name) => name.GetHashCode();
		public static void WarmupAllShaders() { }
	}

	/// Unity Material: named properties (as in the .mat asset) + optional Godot material it drives.
	public class Material : Object
	{
		internal static readonly Dictionary<string, object> s_Globals = new();
		/// Unity: Shader.SetGlobal* properties are seen by every material that does not set that property itself.
		internal static object Global(string name) => name != null && s_Globals.TryGetValue(name, out var v) ? v : null;
		internal readonly Dictionary<string, object> m_Props = new();
		internal readonly Dictionary<string, (Vector2 scale, Vector2 offset)> m_TexST = new Dictionary<string, (Vector2 scale, Vector2 offset)>();
		internal Godot.Material m_Godot;
		internal event Action Changed;
		Shader m_Shader;
		public Material(Shader shader) { m_Shader = shader; }
		public Material(Material source) { m_Shader = source.m_Shader; foreach (var kv in source.m_Props) m_Props[kv.Key] = kv.Value; foreach (var kv in source.m_TexST) m_TexST[kv.Key] = kv.Value; foreach (var k in source.m_Keywords) m_Keywords.Add(k); m_Godot = source.m_Godot?.Duplicate() as Godot.Material; name = source.name; renderQueue = source.renderQueue; m_CustomRenderQueue = source.m_CustomRenderQueue; }
		public Material(string contents) { m_Shader = Shader.Find("Custom"); }
		public Shader shader { get => m_Shader; set { m_Shader = value; Changed?.Invoke(); } }
		public Color color { get => GetColor("_Color"); set => SetColor("_Color", value); }
		public Texture mainTexture { get => GetTexture("_MainTex"); set => SetTexture("_MainTex", value); }
		public Vector2 mainTextureOffset { get => GetTextureOffset("_MainTex"); set => SetTextureOffset("_MainTex", value); }
		public Vector2 mainTextureScale { get => GetTextureScale("_MainTex"); set => SetTextureScale("_MainTex", value); }
		public int renderQueue { get; set; } = 2000;
		internal int m_CustomRenderQueue = -1;   // serialized m_CustomRenderQueue: -1 = the shader's Queue tag
		public int passCount => Math.Max(1, ImageEffects.PassCount(m_Shader?.m_Name));
		internal static Material s_CurrentPass; internal static int s_CurrentPassIndex;
		public bool SetPass(int pass) { s_CurrentPass = this; s_CurrentPassIndex = pass; return true; }
		readonly HashSet<string> m_Keywords = new();
		public string[] shaderKeywords { get => m_Keywords.ToArray(); set { m_Keywords.Clear(); if (value != null) foreach (var k in value) m_Keywords.Add(k); } }
		public void EnableKeyword(string k) { if (k != null && m_Keywords.Add(k)) Changed?.Invoke(); }
		public void DisableKeyword(string k) { if (k != null && m_Keywords.Remove(k)) Changed?.Invoke(); }
		public bool HasProperty(string n) => m_Props.ContainsKey(n);
		public void SetColor(string n, Color c) { m_Props[n] = c; Changed?.Invoke(); }
		public Color GetColor(string n) => m_Props.TryGetValue(n, out var v) && v is Color c ? c : (n == "_Color" ? Color.white : Color.clear);
		public void SetVector(string n, Vector4 v) { m_Props[n] = v; Changed?.Invoke(); }
		public Vector4 GetVector(string n) => m_Props.TryGetValue(n, out var v) ? v switch { Vector4 x => x, Color c => (Vector4)c, _ => Vector4.zero } : Vector4.zero;
		public void SetFloat(string n, float f) { m_Props[n] = f; Changed?.Invoke(); }
		public float GetFloat(string n) => m_Props.TryGetValue(n, out var v) && v is float f ? f : 0f;
		public void SetInt(string n, int i) => SetFloat(n, i);
		public int GetInt(string n) => (int)GetFloat(n);
		public void SetTexture(string n, Texture t) { m_Props[n] = t; Changed?.Invoke(); }
		public Texture GetTexture(string n) => m_Props.TryGetValue(n, out var v) ? v as Texture : null;
		public void SetMatrix(string n, Matrix4x4 m) { m_Props[n] = m; Changed?.Invoke(); }
		public Matrix4x4 GetMatrix(string n) => m_Props.TryGetValue(n, out var v) && v is Matrix4x4 m ? m : Matrix4x4.identity;
		public void SetTextureOffset(string n, Vector2 o) { (Vector2 scale, Vector2 offset) st = m_TexST.TryGetValue(n, out var x) ? x : (Vector2.one, Vector2.zero); m_TexST[n] = (st.scale, o); Changed?.Invoke(); }
		public Vector2 GetTextureOffset(string n) => m_TexST.TryGetValue(n, out var x) ? x.offset : Vector2.zero;
		public void SetTextureScale(string n, Vector2 s) { (Vector2 scale, Vector2 offset) st = m_TexST.TryGetValue(n, out var x) ? x : (Vector2.one, Vector2.zero); m_TexST[n] = (s, st.offset); Changed?.Invoke(); }
		public Vector2 GetTextureScale(string n) => m_TexST.TryGetValue(n, out var x) ? x.scale : Vector2.one;
		public void CopyPropertiesFromMaterial(Material m) { foreach (var kv in m.m_Props) m_Props[kv.Key] = kv.Value; foreach (var kv in m.m_TexST) m_TexST[kv.Key] = kv.Value; Changed?.Invoke(); }
		public string GetTag(string tag, bool searchFallbacks, string defaultValue = "") => defaultValue;
		public void Lerp(Material start, Material end, float t) { }
	}

	public enum PhysicMaterialCombine { Average = 0, Minimum = 1, Multiply = 2, Maximum = 3 }
	public sealed class PhysicMaterial : Object
	{
		public PhysicMaterial() { }
		public PhysicMaterial(string name) { this.name = name; }
		public float dynamicFriction { get; set; } = 0.6f;
		public float staticFriction { get; set; } = 0.6f;
		public float bounciness { get; set; }
		public PhysicMaterialCombine frictionCombine { get; set; }
		public PhysicMaterialCombine bounceCombine { get; set; }
		/// Godot's PhysicsMaterial: one friction value (Unity has static + dynamic) and its own combine rules, so Unity's
		/// frictionCombine/bounceCombine cannot be expressed per material (documented in PROGRESS).
		internal Godot.PhysicsMaterial m_Godot;
	}

	public struct BoneWeight
	{
		public float weight0, weight1, weight2, weight3;
		public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
	}

	public sealed class Mesh : Object
	{
		internal List<(Godot.Mesh.PrimitiveType, Godot.Collections.Array)> m_AllSubMeshes;   // every submesh of a multi-submesh glb (static batching)
		internal Godot.Mesh m_Godot;
		internal Vector3[] m_Vertices = Array.Empty<Vector3>();
		internal Vector3[] m_Normals = Array.Empty<Vector3>();
		internal Vector4[] m_Tangents = Array.Empty<Vector4>();
		internal Vector2[] m_UV = Array.Empty<Vector2>(), m_UV2 = Array.Empty<Vector2>();
		internal Color[] m_Colors = Array.Empty<Color>();
		internal List<int[]> m_SubMeshes = new() { Array.Empty<int>() };
		internal BoneWeight[] m_BoneWeights = Array.Empty<BoneWeight>();
		internal Matrix4x4[] m_BindPoses = Array.Empty<Matrix4x4>();
		internal bool m_Dirty;
		internal bool m_FromGlb;   // m_Godot came from the AssetRipper export (never rebuilt from the CPU arrays)
		bool m_GlbAttrLoaded;
		/// UV convention: Mesh.uv/uv2 are Unity's (v up); Godot surfaces hold (u, 1 - v) like the glb export, which the shaders
		/// flip back (`1.0 - UV.y`). UploadGodot and LoadGlbAttributes convert.
		/// A glb mesh only gets its Unity-space vertices/triangles at load (SceneVisuals). Normals, tangents, uv, uv2 and colours
		/// are read back from the Godot surfaces on first use (inverse of UploadGodot's conversion), so Mesh.normals/uv and
		/// CombineMeshes (StaticBatchingUtility.Combine) see the real data instead of empty arrays (batches had no uv -> white).
		internal void LoadGlbAttributes()
		{
			if (!m_FromGlb || m_GlbAttrLoaded || m_Godot is not Godot.ArrayMesh am) return;
			m_GlbAttrLoaded = true;
			int n = m_Vertices.Length, ns = am.GetSurfaceCount(), cnt = 0;
			var nv = new Vector3[n]; var tv = new Vector4[n]; var u1 = new Vector2[n]; var u2 = new Vector2[n]; var cv = new Color[n];
			bool hn = false, ht = false, h1 = false, h2 = false, hc = false;
			for (int s = 0; s < ns; s++)
			{
				var arr = am.SurfaceGetArrays(s);
				int sc = arr[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array().Length;
				if (cnt + sc > n) return;   // vertex layout differs from m_Vertices: keep the arrays empty
				var a = arr[(int)Godot.Mesh.ArrayType.Normal];
				if (a.VariantType != Godot.Variant.Type.Nil) { hn = true; var x = a.AsVector3Array(); for (int i = 0; i < x.Length && i < sc; i++) nv[cnt + i] = Transform.FromGodot(x[i]); }
				a = arr[(int)Godot.Mesh.ArrayType.Tangent];
				if (a.VariantType != Godot.Variant.Type.Nil) { ht = true; var x = a.AsFloat32Array(); for (int i = 0; 4 * i + 3 < x.Length && i < sc; i++) tv[cnt + i] = new Vector4(-x[4 * i], x[4 * i + 1], x[4 * i + 2], -x[4 * i + 3]); }
				a = arr[(int)Godot.Mesh.ArrayType.TexUV];
				if (a.VariantType != Godot.Variant.Type.Nil) { h1 = true; var x = a.AsVector2Array(); for (int i = 0; i < x.Length && i < sc; i++) u1[cnt + i] = new Vector2(x[i].X, 1f - x[i].Y); }
				a = arr[(int)Godot.Mesh.ArrayType.TexUV2];
				if (a.VariantType != Godot.Variant.Type.Nil) { h2 = true; var x = a.AsVector2Array(); for (int i = 0; i < x.Length && i < sc; i++) u2[cnt + i] = new Vector2(x[i].X, 1f - x[i].Y); }
				a = arr[(int)Godot.Mesh.ArrayType.Color];
				if (a.VariantType != Godot.Variant.Type.Nil) { hc = true; var x = a.AsColorArray(); for (int i = 0; i < x.Length && i < sc; i++) cv[cnt + i] = new Color(x[i].R, x[i].G, x[i].B, x[i].A); }
				cnt += sc;
			}
			if (cnt != n) return;
			if (hn) m_Normals = nv; if (ht) m_Tangents = tv; if (h1) m_UV = u1; if (h2) m_UV2 = u2; if (hc) m_Colors = cv;
		}
		internal event Action Changed;   // geometry edited: Unity applies vertex/triangle edits immediately
		Bounds m_Bounds;
		void Touch() { m_Dirty = true; Changed?.Invoke(); }
		public Vector3[] vertices { get => (Vector3[])m_Vertices.Clone(); set { m_Vertices = value ?? Array.Empty<Vector3>(); RecalculateBounds(); Touch(); } }
		public Vector3[] normals { get { LoadGlbAttributes(); return (Vector3[])m_Normals.Clone(); } set { m_Normals = value ?? Array.Empty<Vector3>(); Touch(); } }
		public Vector4[] tangents { get { LoadGlbAttributes(); return (Vector4[])m_Tangents.Clone(); } set { m_Tangents = value ?? Array.Empty<Vector4>(); Touch(); } }
		public Vector2[] uv { get { LoadGlbAttributes(); return (Vector2[])m_UV.Clone(); } set { m_UV = value ?? Array.Empty<Vector2>(); Touch(); } }
		public Vector2[] uv1 { get => uv2; set => uv2 = value; }
		public Vector2[] uv2 { get { LoadGlbAttributes(); return (Vector2[])m_UV2.Clone(); } set { m_UV2 = value ?? Array.Empty<Vector2>(); Touch(); } }
		public Color[] colors { get { LoadGlbAttributes(); return (Color[])m_Colors.Clone(); } set { m_Colors = value ?? Array.Empty<Color>(); Touch(); } }
		public Color32[] colors32 { get => colors.Select(c => (Color32)c).ToArray(); set { m_Colors = value?.Select(c => (Color)c).ToArray() ?? Array.Empty<Color>(); Touch(); } }
		public int[] triangles { get => m_SubMeshes.SelectMany(x => x).ToArray(); set { m_SubMeshes = new List<int[]> { value ?? Array.Empty<int>() }; Touch(); } }
		public BoneWeight[] boneWeights { get => (BoneWeight[])m_BoneWeights.Clone(); set { m_BoneWeights = value ?? Array.Empty<BoneWeight>(); Touch(); } }
		public Matrix4x4[] bindposes { get => (Matrix4x4[])m_BindPoses.Clone(); set { m_BindPoses = value ?? Array.Empty<Matrix4x4>(); Touch(); } }
		public int vertexCount => m_Vertices.Length;
		public int subMeshCount { get => m_SubMeshes.Count; set { while (m_SubMeshes.Count < value) m_SubMeshes.Add(Array.Empty<int>()); while (m_SubMeshes.Count > value) m_SubMeshes.RemoveAt(m_SubMeshes.Count - 1); } }
		public int[] GetTriangles(int submesh) => (int[])m_SubMeshes[submesh].Clone();
		public int[] GetIndices(int submesh) => GetTriangles(submesh);
		public void SetTriangles(int[] triangles, int submesh) { subMeshCount = Math.Max(subMeshCount, submesh + 1); m_SubMeshes[submesh] = triangles ?? Array.Empty<int>(); Touch(); }
		public Bounds bounds { get => m_Bounds; set => m_Bounds = value; }
		public void Clear() { m_Vertices = Array.Empty<Vector3>(); m_Normals = Array.Empty<Vector3>(); m_Tangents = Array.Empty<Vector4>(); m_UV = m_UV2 = Array.Empty<Vector2>(); m_Colors = Array.Empty<Color>(); m_SubMeshes = new List<int[]> { Array.Empty<int>() }; Touch(); }
		public void Clear(bool keepVertexLayout) => Clear();
		public void RecalculateBounds() { if (m_Vertices.Length == 0) { m_Bounds = default; return; } var b = new Bounds(m_Vertices[0], Vector3.zero); foreach (var v in m_Vertices) b.Encapsulate(v); m_Bounds = b; }
		public void RecalculateNormals()
		{
			var n = new Vector3[m_Vertices.Length];
			foreach (var tri in m_SubMeshes) for (int i = 0; i + 2 < tri.Length; i += 3) { var a = m_Vertices[tri[i]]; var fn = Vector3.Cross(m_Vertices[tri[i + 1]] - a, m_Vertices[tri[i + 2]] - a); n[tri[i]] += fn; n[tri[i + 1]] += fn; n[tri[i + 2]] += fn; }
			for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized; m_Normals = n; Touch();
		}
		public void Optimize() { }
		public void MarkDynamic() { }
		public void CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes = true, bool useMatrices = true)
		{
			// Unity keeps an attribute when any source has it; sources without it get zeros (white for colours), so every
			// array stays the length of the vertex array (otherwise UploadGodot drops it for the whole combined mesh)
			var src = combine.Where(ci => ci.mesh != null).ToList();
			foreach (var ci in src) ci.mesh.LoadGlbAttributes();
			bool hn = src.Any(ci => ci.mesh.m_Normals.Length > 0), ht = src.Any(ci => ci.mesh.m_Tangents.Length > 0), h1 = src.Any(ci => ci.mesh.m_UV.Length > 0),
				h2 = src.Any(ci => ci.mesh.m_UV2.Length > 0), hc = src.Any(ci => ci.mesh.m_Colors.Length > 0);
			var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tans = new List<Vector4>(); var uvs = new List<Vector2>(); var uv2s = new List<Vector2>(); var cols = new List<Color>(); var subs = new List<List<int>>();
			static IEnumerable<T> Fit<T>(T[] a, int n, T def) => a.Length == n ? a : Enumerable.Repeat(def, n);
			foreach (var ci in src)
			{
				var mesh = ci.mesh; int nv = mesh.m_Vertices.Length;
				int baseIdx = verts.Count; var m = ci.transform;
				verts.AddRange(useMatrices ? mesh.m_Vertices.Select(v => m.MultiplyPoint3x4(v)) : mesh.m_Vertices);
				if (hn) norms.AddRange(Fit(mesh.m_Normals, nv, Vector3.zero).Select(v => useMatrices ? m.MultiplyVector(v).normalized : v));
				if (ht) tans.AddRange(Fit(mesh.m_Tangents, nv, Vector4.zero).Select(t => { if (!useMatrices) return t; var d = m.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized; return new Vector4(d.x, d.y, d.z, t.w); }));
				if (h1) uvs.AddRange(Fit(mesh.m_UV, nv, Vector2.zero));
				if (h2) uv2s.AddRange(Fit(mesh.m_UV2, nv, Vector2.zero));
				if (hc) cols.AddRange(Fit(mesh.m_Colors, nv, Color.white));
				var tri = mesh.m_SubMeshes[Math.Min(ci.subMeshIndex, mesh.m_SubMeshes.Count - 1)].Select(i => i + baseIdx);
				if (mergeSubMeshes) { if (subs.Count == 0) subs.Add(new List<int>()); subs[0].AddRange(tri); } else subs.Add(tri.ToList());
			}
			m_Vertices = verts.ToArray(); m_Normals = norms.ToArray(); m_Tangents = tans.ToArray(); m_UV = uvs.ToArray(); m_UV2 = uv2s.ToArray(); m_Colors = cols.ToArray();
			m_SubMeshes = subs.Count == 0 ? new List<int[]> { Array.Empty<int>() } : subs.Select(s => s.ToArray()).ToList(); RecalculateBounds(); Touch();
		}

		/// conversion the AssetRipper export applies (x mirrored, triangle winding reversed, tangent w negated because a
		/// reflection flips the handedness). Returns null while there is nothing to draw.
		internal Godot.Mesh UploadGodot()
		{
			if (m_FromGlb && m_Godot != null) return m_Godot;
			if (m_Vertices.Length == 0 || m_SubMeshes.All(s => s.Length == 0)) return null;
			var am = m_Godot as Godot.ArrayMesh;
			if (am == null) { am = new Godot.ArrayMesh { ResourceName = name }; m_Godot = am; }
			am.ClearSurfaces();
			var pv = new Godot.Vector3[m_Vertices.Length];
			for (int i = 0; i < pv.Length; i++) pv[i] = Transform.ToGodot(m_Vertices[i]);
			Godot.Vector3[] nv = null;
			if (m_Normals.Length == pv.Length) { nv = new Godot.Vector3[pv.Length]; for (int i = 0; i < nv.Length; i++) nv[i] = Transform.ToGodot(m_Normals[i]); }
			float[] tv = null;   // Godot ARRAY_TANGENT is a flat PackedFloat32Array (x, y, z, w per vertex)
			if (m_Tangents.Length == pv.Length) { tv = new float[pv.Length * 4]; for (int i = 0; i < pv.Length; i++) { var t = m_Tangents[i]; tv[4 * i] = -t.x; tv[4 * i + 1] = t.y; tv[4 * i + 2] = t.z; tv[4 * i + 3] = -t.w; } }
			Godot.Vector2[] uv = null;
			if (m_UV.Length == pv.Length) { uv = new Godot.Vector2[pv.Length]; for (int i = 0; i < uv.Length; i++) uv[i] = new Godot.Vector2(m_UV[i].x, 1f - m_UV[i].y); }
			Godot.Vector2[] uv2 = null;
			if (m_UV2.Length == pv.Length) { uv2 = new Godot.Vector2[pv.Length]; for (int i = 0; i < uv2.Length; i++) uv2[i] = new Godot.Vector2(m_UV2[i].x, 1f - m_UV2[i].y); }
			Godot.Color[] cv = null;
			if (m_Colors.Length == pv.Length) { cv = new Godot.Color[pv.Length]; for (int i = 0; i < cv.Length; i++) cv[i] = new Godot.Color(m_Colors[i].r, m_Colors[i].g, m_Colors[i].b, m_Colors[i].a); }
			foreach (var sub in m_SubMeshes)
			{
				if (sub.Length < 3) continue;
				if (sub.Any(i => i < 0 || i >= pv.Length)) continue;   // Unity tolerates stale indices; skip such a submesh
				var idx = new int[sub.Length];
				for (int i = 0; i + 2 < sub.Length; i += 3) { idx[i] = sub[i]; idx[i + 1] = sub[i + 2]; idx[i + 2] = sub[i + 1]; }
				var arr = new Godot.Collections.Array();
				arr.Resize((int)Godot.Mesh.ArrayType.Max);
				arr[(int)Godot.Mesh.ArrayType.Vertex] = pv;
				if (nv != null) arr[(int)Godot.Mesh.ArrayType.Normal] = nv;
				if (tv != null) arr[(int)Godot.Mesh.ArrayType.Tangent] = tv;
				if (uv != null) arr[(int)Godot.Mesh.ArrayType.TexUV] = uv;
				if (uv2 != null) arr[(int)Godot.Mesh.ArrayType.TexUV2] = uv2;
				if (cv != null) arr[(int)Godot.Mesh.ArrayType.Color] = cv;
				arr[(int)Godot.Mesh.ArrayType.Index] = idx;
				am.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr);
				if (am.GetSurfaceCount() >= Godot.RenderingServer.MaxMeshSurfaces) break;
			}
			m_Dirty = false;
			return am.GetSurfaceCount() > 0 ? am : null;
		}
	}
	public struct CombineInstance { public Mesh mesh { get; set; } public int subMeshIndex { get; set; } public Matrix4x4 transform { get; set; } }

	public sealed class AudioClip : Object
	{
		internal Godot.AudioStream m_Stream;
		// Unity 4 lets scripts read and rewrite a clip's PCM (WinterScript builds the snow footstep variants from the normal
		// ones). Godot exposes no decode call, so the samples are mixed out of an AudioStreamPlayback once and kept; SetData
		// rebuilds the clip as an AudioStreamWav so the next Play() uses the edited samples.
		internal float[] m_Pcm;          // interleaved, m_Channels per frame
		internal int m_Channels = 2, m_Rate = 44100;
		internal Godot.AudioStreamWav m_Wav;
		internal AudioClip(Godot.AudioStream s, string name) { m_Stream = s; this.name = name; }
		public float length => m_Stream != null ? (float)m_Stream.GetLength() : 0f;
		public int samples => m_Pcm != null ? m_Pcm.Length / Math.Max(1, m_Channels) : (int)(length * frequency);
		public int channels => m_Pcm != null ? m_Channels : 2;
		public int frequency => m_Pcm != null ? m_Rate : 44100;
		public bool isReadyToPlay => true;
		public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool _3D, bool stream)
			=> new AudioClip(null, name) { m_Pcm = new float[Math.Max(0, lengthSamples) * Math.Max(1, channels)], m_Channels = Math.Max(1, channels), m_Rate = frequency > 0 ? frequency : 44100 };
		bool Decode()
		{
			if (m_Pcm != null) return true;
			try
			{
				var floats = new List<float>();
				if (m_Stream is Godot.AudioStreamWav wav && wav.Data is { Length: > 0 } bytes)
				{
					m_Rate = wav.MixRate > 0 ? wav.MixRate : 44100; m_Channels = wav.Stereo ? 2 : 1;
					if (wav.Format == Godot.AudioStreamWav.FormatEnum.Format8Bits)
						for (int i = 0; i < bytes.Length; i++) floats.Add((bytes[i] - 128) / 128f);
					else if (wav.Format == Godot.AudioStreamWav.FormatEnum.Format16Bits)
						for (int i = 0; i + 1 < bytes.Length; i += 2) floats.Add(BitConverter.ToInt16(bytes, i) / 32768f);
					else return false;   // IMA-ADPCM/QOA: not needed by the game's clips
				}
				else if (m_Stream != null)
				{
					m_Rate = 44100; m_Channels = 2;   // Godot mixes AudioStreamPlayback as stereo at the stream's rate (44.1k for the game's Ogg files)
					var pb = m_Stream.InstantiatePlayback();
					pb.Start(0);
					int guard = (int)Math.Max(1, m_Stream.GetLength() * m_Rate) + 4096;
					for (int got = 0; got < guard; )
					{
						var chunk = pb.MixAudio(1f, 4096);
						if (chunk == null || chunk.Length == 0) break;
						foreach (var v in chunk) { floats.Add(v.X); floats.Add(v.Y); }
						got += chunk.Length;
					}
					pb.Stop();
				}
				if (floats.Count == 0) return false;
				m_Pcm = floats.ToArray();
				return true;
			}
			catch (Exception ex) { Debug.LogWarning($"[audio] GetData failed for '{name}': {ex.Message}"); return false; }
		}
		/// Unity: data gets samples*channels interleaved floats starting at offsetSamples frames. Returns false when the clip
		/// has no samples (Unity's GetData returns false on failure).
		public bool GetData(float[] data, int offsetSamples)
		{
			if (data == null) return false;
			if (!Decode()) return false;
			int ch = Math.Max(1, m_Channels), start = Math.Max(0, offsetSamples) * ch;
			int n = 0;
			for (; n < data.Length && start + n < m_Pcm.Length; n++) data[n] = m_Pcm[start + n];
			for (; n < data.Length; n++) data[n] = 0f;
			return true;
		}
		/// Unity: replaces the samples at offsetSamples. Only clips whose PCM we have (GetData succeeded / AudioClip.Create) can
		/// be edited; the clip then plays the edited data on its next Play().
		public void SetData(float[] data, int offsetSamples)
		{
			if (data == null || m_Pcm == null) return;
			int ch = Math.Max(1, m_Channels), start = Math.Max(0, offsetSamples) * ch;
			for (int i = 0; i < data.Length && start + i < m_Pcm.Length; i++) m_Pcm[start + i] = data[i];
			int frames = m_Pcm.Length / ch;
			var bytes = new byte[frames * ch * 2];
			for (int i = 0; i < m_Pcm.Length; i++) { short s = (short)Math.Max(-32768f, Math.Min(32767f, m_Pcm[i] * 32767f)); bytes[i * 2] = (byte)(s & 0xff); bytes[i * 2 + 1] = (byte)((s >> 8) & 0xff); }
			m_Wav = new Godot.AudioStreamWav { Data = bytes, MixRate = m_Rate, Stereo = ch == 2, Format = Godot.AudioStreamWav.FormatEnum.Format16Bits };
			m_Stream = m_Wav;   // the next Play() uses the edited samples (Unity: sources already playing keep their buffer)
		}
	}

	public sealed class Font : Object
	{
		internal Godot.Font m_Godot;
		internal int m_NativeSize;   // Unity Font asset m_FontSize (used when a style's fontSize is 0)
		public Material material { get; set; }
		public bool HasCharacter(char c) => m_Godot?.HasChar(c) ?? true;
		public void RequestCharactersInTexture(string characters, int size = 0, FontStyle style = FontStyle.Normal) { }
	}
	public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }

	public sealed class TextAsset : Object
	{
		internal string m_Text = ""; internal byte[] m_Bytes = Array.Empty<byte>();
		public string text => m_Text;
		public byte[] bytes => m_Bytes;
	}

	// ---------------------------------------------------------------- AnimationCurve (Unity Hermite evaluation)
	public struct Keyframe
	{
		public float time, value, inTangent, outTangent;
		public int tangentMode;
		public Keyframe(float time, float value) { this.time = time; this.value = value; inTangent = 0; outTangent = 0; tangentMode = 0; }
		public Keyframe(float time, float value, float inTangent, float outTangent) { this.time = time; this.value = value; this.inTangent = inTangent; this.outTangent = outTangent; tangentMode = 0; }
	}

	[Serializable]
	public sealed class AnimationCurve
	{
		Keyframe[] m_Keys;
		public WrapMode preWrapMode { get; set; } = WrapMode.ClampForever;
		public WrapMode postWrapMode { get; set; } = WrapMode.ClampForever;
		public AnimationCurve(params Keyframe[] keys) { m_Keys = keys ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); }
		public AnimationCurve() { m_Keys = Array.Empty<Keyframe>(); }
		public Keyframe[] keys { get => (Keyframe[])m_Keys.Clone(); set { m_Keys = value ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); } }
		public int length => m_Keys.Length;
		public Keyframe this[int index] => m_Keys[index];
		public int AddKey(float time, float value) => AddKey(new Keyframe(time, value));
		public int AddKey(Keyframe key) { var l = m_Keys.ToList(); if (l.Any(k => k.time == key.time)) return -1; l.Add(key); l.Sort((a, b) => a.time.CompareTo(b.time)); m_Keys = l.ToArray(); return Array.IndexOf(m_Keys, key); }
		public int MoveKey(int index, Keyframe key) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); return AddKey(key); }
		public void RemoveKey(int index) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); }
		public void SmoothTangents(int index, float weight) { }
		public float Evaluate(float time)
		{
			int n = m_Keys.Length;
			if (n == 0) return 0f;
			if (n == 1) return m_Keys[0].value;
			float t0 = m_Keys[0].time, t1 = m_Keys[n - 1].time, len = t1 - t0;
			if (time < t0) time = Wrap(time, t0, len, preWrapMode, true);
			else if (time > t1) time = Wrap(time, t0, len, postWrapMode, false);
			if (time <= t0) return m_Keys[0].value;
			if (time >= t1) return m_Keys[n - 1].value;
			int i = 0; while (i < n - 2 && time >= m_Keys[i + 1].time) i++;
			var a = m_Keys[i]; var b = m_Keys[i + 1];
			float dt = b.time - a.time;
			if (float.IsInfinity(a.outTangent) || float.IsInfinity(b.inTangent)) return a.value; // stepped
			float s = (time - a.time) / dt;
			float s2 = s * s, s3 = s2 * s;
			float h00 = 2 * s3 - 3 * s2 + 1, h10 = s3 - 2 * s2 + s, h01 = -2 * s3 + 3 * s2, h11 = s3 - s2;
			return h00 * a.value + h10 * dt * a.outTangent + h01 * b.value + h11 * dt * b.inTangent;
		}
		static float Wrap(float time, float t0, float len, WrapMode mode, bool pre)
		{
			if (len <= 0f) return t0;
			switch (mode)
			{
				case WrapMode.Loop: return t0 + Mathf.Repeat(time - t0, len);
				case WrapMode.PingPong: return t0 + Mathf.PingPong(time - t0, len);
				default: return pre ? t0 : t0 + len;
			}
		}
		public static AnimationCurve Linear(float timeStart, float valueStart, float timeEnd, float valueEnd) { float tan = (valueEnd - valueStart) / (timeEnd - timeStart); return new AnimationCurve(new Keyframe(timeStart, valueStart, 0, tan), new Keyframe(timeEnd, valueEnd, tan, 0)); }
		public static AnimationCurve EaseInOut(float timeStart, float valueStart, float timeEnd, float valueEnd) => new AnimationCurve(new Keyframe(timeStart, valueStart, 0, 0), new Keyframe(timeEnd, valueEnd, 0, 0));
	}
}
