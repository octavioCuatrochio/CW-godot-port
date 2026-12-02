using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Unity realtime lights -> shader globals for the Deferred Lighting emulation (the original renders with
	/// ProjectSettings m_RenderingPath 2; every in-game camera uses "player settings").
	/// Per frame, every enabled Light becomes one row of `cw_lights` (RGBA32F, 4 texels per light):
	///   texel 0: Unity world-space position xyz, w = type (0 spot, 1 directional, 2 point; Unity LightType values)
	///   texel 1: Unity _LightColor.rgb = color * intensity (gamma values, as Unity passes them), w = 1 / range^2 (Unity _LightPos.w)
	///   texel 2: Unity world-space transform.forward (direction the light points to), w = spotAngle (degrees)
	/// Unity space: the transpiled Unity programs run in Unity space (the bridge's x-mirror is undone at the shader boundary).
	///   texel 3: x = culling mask (as float bits of the Unity layer mask), y = Unity m_Lightmapping (0 realtime, 1 auto, 2 baked),
	///            z = 1 for the directional light whose realtime shadows ShadowBridge renders
	/// `cw_light_count` = number of rows used. `cw_atten` / `cw_spot_cookie` = Unity 4.1.5's own generated
	/// _LightTextureB0 / _LightTexture0, captured from the original client (data/unity/builtin_textures/README.md).
	internal static class LightBridge
	{
		internal const int MaxLights = 64;
		static G.Image s_Image;
		static G.ImageTexture s_Tex;
		static bool s_Init;

		// custom cookies: the data has 9 distinct cookies on 34 spot lights. They are packed into one 4x4 atlas (128 px
		// cells) so a single sampler serves every light; the light table's extra texel 4 holds the atlas rect.
		const int CookieCell = 128, CookieGrid = 4;
		static G.Image s_CookieAtlas; static G.ImageTexture s_CookieAtlasTex;
		static readonly Dictionary<Texture, Vector4> s_CookieRect = new();
		static readonly HashSet<Texture> s_CookieSeen = new();
		static Vector4 CookieSlot(Texture t)
		{
			if (t == null) return new Vector4(0, 0, 64f / (CookieCell * CookieGrid), 64f / (CookieCell * CookieGrid));
			if (s_CookieRect.TryGetValue(t, out var r)) return r;
			int i = s_CookieRect.Count + 1;   // 0 = the built-in default cookie
			if (i >= CookieGrid * CookieGrid) return new Vector4(0, 0, 64f / (CookieCell * CookieGrid), 64f / (CookieCell * CookieGrid));
			var gt = t.GodotTexture;
			var img = RenderThread.Snap(gt?.GetImage());
			if (img == null) { s_CookieRect[t] = Vector4.zero; return Vector4.zero; }
			if (img.IsCompressed()) img.Decompress();
			img.Resize(CookieCell, CookieCell, G.Image.Interpolation.Bilinear);
			img.Convert(G.Image.Format.Rgba8);
			int cx = (i % CookieGrid) * CookieCell, cy = (i / CookieGrid) * CookieCell;
			s_CookieAtlas.BlitRect(img, new G.Rect2I(0, 0, CookieCell, CookieCell), new G.Vector2I(cx, cy));
			s_CookieAtlasTex.Update(RenderThread.Snap(s_CookieAtlas));
			s_CookieRect[t] = r = new Vector4((float)cx / (CookieCell * CookieGrid), (float)cy / (CookieCell * CookieGrid),
				(float)(cx + CookieCell) / (CookieCell * CookieGrid), (float)(cy + CookieCell) / (CookieCell * CookieGrid));
			return r;
		}

		static void Init()
		{
			s_Init = true;
			s_Image = G.Image.CreateEmpty(8, MaxLights, false, G.Image.Format.Rgbaf);
			s_Tex = G.ImageTexture.CreateFromImage(RenderThread.Snap(s_Image));
			CW.Port.RenderCache.Global("cw_lights", s_Tex);
			// 1024x1 GL_ALPHA16 (uint16 LE) -> R16 image; 64x64 GL_ALPHA (uint8) -> L8 image
			var at = G.FileAccess.GetFileAsBytes("res://data/unity/builtin_textures/LightTextureB0_atten_1024x1_alpha16.bin");
			if (at.Length != 2048) at = AttenuationTable();
			var ai = G.Image.CreateFromData(1024, 1, false, G.Image.Format.Rh, ToHalf(at));
			CW.Port.RenderCache.Global("cw_atten", G.ImageTexture.CreateFromImage(ai));
			var ck = G.FileAccess.GetFileAsBytes("res://data/unity/builtin_textures/LightTexture0_spotcookie_64x64_alpha8.bin");
			if (ck.Length != 4096) ck = SpotCookie();
			var ci = G.Image.CreateFromData(64, 64, false, G.Image.Format.L8, ck);
			s_CookieAtlas = G.Image.CreateEmpty(CookieCell * CookieGrid, CookieCell * CookieGrid, false, G.Image.Format.Rgba8);
			s_CookieAtlas.Fill(new G.Color(1, 1, 1, 1));
			ci.Convert(G.Image.Format.Rgba8);
			s_CookieAtlas.BlitRect(ci, new G.Rect2I(0, 0, 64, 64), new G.Vector2I(0, 0));
			s_CookieAtlasTex = G.ImageTexture.CreateFromImage(RenderThread.Snap(s_CookieAtlas));
			CW.Port.RenderCache.Global("cw_spot_cookie", s_CookieAtlasTex);
		}

		/// Without the captured textures (a build without data/unity/builtin_textures; they came from an apitrace of the
		/// original client, HISTORY.md 5c): APPROXIMATIONS. Attenuation: Unity 4's light falloff by squared distance d2
		/// (0..1 over the range): 1 / (1 + 25 d2), faded linearly to 0 from d2 = 0.64 (80% of the range), as uint16.
		static byte[] AttenuationTable()
		{
			var o = new byte[2048];
			for (int i = 0; i < 1024; i++)
			{
				float d2 = i / 1023f, a = 1f / (1f + 25f * d2);
				if (d2 >= 0.64f) a *= 1f - (d2 - 0.64f) / 0.36f;
				ushort v = (ushort)Math.Round(Math.Clamp(a, 0f, 1f) * 65535f);
				o[2 * i] = (byte)v; o[2 * i + 1] = (byte)(v >> 8);
			}
			return o;
		}
		/// APPROXIMATION of the default spot cookie: a round spot, 1 at the centre falling to 0 at the edge circle
		static byte[] SpotCookie()
		{
			var o = new byte[4096];
			for (int y = 0; y < 64; y++)
				for (int x = 0; x < 64; x++)
				{
					float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f, d = MathF.Sqrt(dx * dx + dy * dy);
					o[y * 64 + x] = (byte)Math.Round(Math.Clamp((1f - d) * 2f, 0f, 1f) * 255f);
				}
			return o;
		}

		/// uint16 normalized -> half floats (Godot has no 16-bit UNORM single-channel image format)
		static byte[] ToHalf(byte[] u16)
		{
			var o = new byte[u16.Length];
			for (int i = 0; i < u16.Length / 2; i++)
			{
				float v = (u16[2 * i] | (u16[2 * i + 1] << 8)) / 65535f;
				ushort h = BitConverter.HalfToUInt16Bits((Half)v);
				o[2 * i] = (byte)(h & 0xff); o[2 * i + 1] = (byte)(h >> 8);
			}
			return o;
		}

		internal static int LastCount;   // --cw-debug [cw-fps]
		static float[] s_Last;
		static readonly float[] s_Buf = new float[8 * MaxLights * 4];   // 8 x MaxLights RGBAF, row-major like the image
		static void Px(int x, int y, float r, float g, float b, float a) { int o = (y * 8 + x) * 4; s_Buf[o] = r; s_Buf[o + 1] = g; s_Buf[o + 2] = b; s_Buf[o + 3] = a; }
		static readonly List<Light> s_Lights = new();
		internal static void Sync()
		{
			if (!s_Init) Init();
			ShadowBridge.Light = ShadowBridge.PickLight();
			ShadowBridge.UpdateSpotList();
			var lights = s_Lights; lights.Clear();   // perf (HOTSPOTS H04): reused list (was Where/Take/ToList per frame)
			foreach (var l in CW.Port.RenderCache.Lights) { if (lights.Count >= MaxLights) break; if (l.isActiveAndEnabled && l.intensity > 0f) lights.Add(l); }
			// perf: the table is built in a C# buffer (was 6 native Image.SetPixel calls per light plus a GetData copy per frame);
			// rows past the light count keep their old values, as the image did
			for (int i = 0; i < lights.Count; i++)
			{
				var l = lights[i]; var t = l.transform;
				var p = CW.Port.UnitySpace.Point(t.position); var d = CW.Port.UnitySpace.Point(t.forward.normalized);   // texture read by Unity-space shaders
				float invR2 = 1f / Mathf.Max(l.range * l.range, 1e-6f);
				Px(0, i, p.x, p.y, p.z, (float)(int)l.type);
				Px(1, i, l.color.r * l.intensity, l.color.g * l.intensity, l.color.b * l.intensity, invR2);
				Px(2, i, d.x, d.y, d.z, l.spotAngle);
				var cr = l.type == LightType.Spot ? CookieSlot(l.cookie) : Vector4.zero;
				Px(4, i, cr.x, cr.y, cr.z, cr.w);
				Px(5, i, l.shadowBias, l.shadowStrength, l.range, 0f);
				int spot = ShadowBridge.SpotSlot(l);
				float shadowSlot = spot >= 0 ? spot + 1 : ShadowBridge.IsPointShadow(l) ? 5 : 0;
				Px(3, i, BitConverter.Int32BitsToSingle(l.cullingMask), l.m_Lightmapping, l == ShadowBridge.Light ? 1f : 0f, shadowSlot);
			}
			// the light table goes to the GPU only when a row changed (REWRITE 2.4)
			if (s_Last == null || !System.MemoryExtensions.SequenceEqual<float>(s_Buf, s_Last))
			{
				s_Last = (float[])s_Buf.Clone();
				s_Image.SetData(8, MaxLights, false, G.Image.Format.Rgbaf, System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(s_Buf).ToArray());
				s_Tex.Update(RenderThread.Snap(s_Image));
			}
			CW.Port.RenderCache.Global("cw_light_count", lights.Count); LastCount = lights.Count;
			// ForwardAdd pixel lights (Unity: QualitySettings.pixelLightCount per-pixel lights including the base one)
			CW.Port.RenderCache.Global("cw_pixel_light_count", Mathf.Max(0, QualitySettings.pixelLightCount));
		}
	}
}
