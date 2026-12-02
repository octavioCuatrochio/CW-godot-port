using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	public static partial class UnityLoader
	{
		// ------------------------------------------------------------ references
		/// Unity's own stored mip levels (`<name>.mip<N>.png`, written by the patched AssetRipper next to the texture): the
		/// texture is rebuilt as RGBA8 with level 0 + those levels instead of Godot's regenerated chain. Null when absent or
		/// incomplete. The mip files are read raw (no Godot import).
		static G.Texture2D UnityMipChain(string res)
		{
			string ext = System.IO.Path.GetExtension(res), stem = res.Substring(0, res.Length - ext.Length);
			if (!G.FileAccess.FileExists(stem + ".mip1" + ext)) return null;
			var baseImg = G.Image.LoadFromFile(G.ProjectSettings.GlobalizePath(res));
			if (baseImg == null || baseImg.IsEmpty()) return null;
			if (baseImg.IsCompressed()) baseImg.Decompress();
			baseImg.Convert(G.Image.Format.Rgba8);
			int w = baseImg.GetWidth(), h = baseImg.GetHeight();
			int levels = (int)Math.Floor(Math.Log2(Math.Max(w, h))) + 1;
			var data = new List<byte>(baseImg.GetData());
			for (int m = 1; m < levels; m++)
			{
				string f = stem + ".mip" + m + ext;
				if (!G.FileAccess.FileExists(f)) return null;
				var im = G.Image.LoadFromFile(G.ProjectSettings.GlobalizePath(f));
				if (im == null || im.GetWidth() != Math.Max(1, w >> m) || im.GetHeight() != Math.Max(1, h >> m)) return null;
				im.Convert(G.Image.Format.Rgba8);
				data.AddRange(im.GetData());
			}
			var img = G.Image.CreateFromData(w, h, true, G.Image.Format.Rgba8, data.ToArray());
			return G.ImageTexture.CreateFromImage(img);
		}
		/// a converted texture: the PNG read raw (no editor import), mipmaps generated when the original had them
		static G.FontFile LoadConvertedFont(string abs) { var f = new G.FontFile(); f.LoadDynamicFont(abs); return f; }
		/// a converted clip as the converter wrote it: Ogg Vorbis (most), WAV (20 clips), MP3
		static G.AudioStream LoadConvertedAudio(string path) => System.IO.Path.GetExtension(path).ToLowerInvariant() switch
		{
			".wav" => G.AudioStreamWav.LoadFromFile(path),
			".mp3" => G.AudioStreamMP3.LoadFromFile(path),
			_ => G.AudioStreamOggVorbis.LoadFromFile(path),
		};
		static G.Texture2D ConvertedTexture(string res, JVal e)
		{
			var img = G.Image.LoadFromFile(ConvertedAbs(res));
			if (img == null || img.IsEmpty()) return null;
			img.GenerateMipmaps();   // always: the ported shaders (sky, generated) sample with mipmapped filters, which an image without mips leaves black
			return G.ImageTexture.CreateFromImage(img);
		}
		static readonly Dictionary<string, string> s_BuiltinMeshes = new() { ["10202"] = "Cube", ["10206"] = "Cylinder", ["10207"] = "Sphere", ["10208"] = "Capsule", ["10209"] = "Plane" };
		static Object Ref(JVal r, Type t, Ctx ctx)
		{
			if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("fileID", out var fidE)) return null;
			string fid = fidE.GetRawText();
			if (fid == "0") return null;
			string guid = Str(r, "guid");
			if (guid == null)
			{
				if (ctx.created.TryGetValue(fid, out var o)) return Coerce(o, t);
				// in-file non-GameObject object (e.g. Material/Mesh/AnimationClip embedded)
				return ctx.objs.TryGetValue(fid, out var e) ? LoadEmbedded(ctx, fid, e, t) : null;
			}
			return Asset(guid, fid, t);
		}
		static Object Coerce(Object o, Type t)
		{
			if (t.IsInstanceOfType(o)) return o;
			if (o is GameObject g && typeof(Component).IsAssignableFrom(t)) return g.GetComponent(t);
			if (o is Component c && t == typeof(GameObject)) return c.gameObject;
			return null;
		}
		static Object LoadEmbedded(Ctx ctx, string fid, JVal e, Type t)
		{
			string key = ctx.file + "#" + fid;
			if (s_AssetCache.TryGetValue(key, out var cached)) return cached;
			var o = BuildAsset(e, t, ctx.file, ctx);
			s_AssetCache[key] = o; return o;
		}
		/// External asset by GUID (textures, audio, materials, meshes, clips, prefabs, skins, scriptable objects...)
		public static Object Asset(string guid, string fileID, Type t)
		{
			long t0 = LoadTiming.Start();
			try { return AssetInner(guid, fileID, t); }
			finally { LoadTiming.Stop("UnityLoader.Asset (incl. nested loads)", t0); }
		}
		static Object AssetInner(string guid, string fileID, Type t)
		{
			Init();
			string key = guid + ":" + fileID;
			if (s_AssetCache.TryGetValue(key, out var c)) { LoadTiming.Note("UnityLoader.Asset (cache hit)"); return Coerce(c, t) ?? c; }
			// Unity's built-in meshes ("unity default resources"): the original's own primitives, exported by AssetRipper
			// from the base game (AssetRipper_Export/PrimaryContent/Assets/Mesh -> assets/builtin)
			if (guid == "0000000000000000e000000000000000" && s_BuiltinMeshes.TryGetValue(fileID, out var bm))
				return s_AssetCache[key] = SceneVisuals.LoadMesh("builtin/" + bm + ".glb", bm);
			var ie = IndexEntry(guid);
			if (ie == null) return null;
			var e = ie.Value; Object o = null; long t0;
			switch (Str(e, "kind"))
			{
				case "texture":
				{
					var res = Str(e, "res"); var path = Str(e, "path");
					if (res == null) { CW.Port.Log.Warning("texture not in project: " + path); break; }
					t0 = LoadTiming.Start();
					if (e.TryGetProperty("import", out var imp0) && Str(imp0, "textureType") == "5")   // TextureImporter type 5 = Cubemap
					{
						var strip = res.StartsWith(ConvertedScheme) ? G.Image.LoadFromFile(ConvertedAbs(res)) : RenderThread.Snap(G.GD.Load<G.Texture2D>(res)?.GetImage());
						if (strip != null && strip.GetHeight() == strip.GetWidth() * 6) { o = Cubemap.FromStrip(strip, System.IO.Path.GetFileNameWithoutExtension(path)); LoadTiming.Stop("texture load (res:// + mips)", t0); break; }
					}
					var tex = new Texture2D(res.StartsWith(ConvertedScheme) ? ConvertedTexture(res, e) : UnityMipChain(res) ?? G.GD.Load<G.Texture2D>(res), System.IO.Path.GetFileNameWithoutExtension(path));
					if (e.TryGetProperty("import", out var imp)) { if (Str(imp, "wrapMode") == "1") tex.wrapMode = TextureWrapMode.Clamp; if (int.TryParse(Str(imp, "filterMode"), out int fm)) tex.filterMode = (FilterMode)fm; }
					o = tex; LoadTiming.Stop("texture load (res:// + mips)", t0); break;
				}
				case "audio": { var res = Str(e, "res"); if (res != null) { t0 = LoadTiming.Start(); o = new AudioClip(res.StartsWith(ConvertedScheme) ? LoadConvertedAudio(ConvertedAbs(res)) : G.GD.Load<G.AudioStream>(res), System.IO.Path.GetFileNameWithoutExtension(Str(e, "path"))); LoadTiming.Stop("audio load (res://)", t0); } break; }
				case "font": { var res = Str(e, "res"); if (res != null) o = new Font { m_Godot = res.StartsWith(ConvertedScheme) ? LoadConvertedFont(ConvertedAbs(res)) : G.GD.Load<G.FontFile>(res), name = System.IO.Path.GetFileNameWithoutExtension(Str(e, "path")) }; break; }
				case "mesh":
					o = SceneVisuals.LoadMesh(Str(e, "glb"), System.IO.Path.GetFileNameWithoutExtension(Str(e, "path")));
					if (o is Mesh sm && sm.m_BindPoses.Length == 0 && e.TryGetProperty("bindposes", out var bpj) && bpj.ValueKind == System.Text.Json.JsonValueKind.Array)
					{
						var f = bpj.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray(); var bp = new Matrix4x4[f.Length / 16];
						for (int i = 0; i < bp.Length; i++) for (int br = 0; br < 4; br++) for (int bc = 0; bc < 4; bc++) bp[i][br, bc] = f[i * 16 + br * 4 + bc];   // row-major e{r}{c}
						sm.m_BindPoses = bp;
					}
					break;
				case "clip": o = LoadClip(Str(e, "json")); break;
				case "shader": o = Shader.Find(Str(e, "name")); break;
				case "prefab":
				{
					var roots = LoadFile(Str(e, "json"), asPrefab: true);
					o = roots.FirstOrDefault(); break;
				}
				default:
				{
					var json = Str(e, "json");
					if (json == null) break;
					var objs = Objects(json);
					string fid = fileID != null && objs.ContainsKey(fileID) ? fileID : Str(e, "mainFileID");
					var ctx = new Ctx { file = json, objs = objs, prefab = true };
					t0 = LoadTiming.Start();
					o = BuildAsset(objs[fid], t, json, ctx);
					LoadTiming.Stop("material/SO build (fields + refs)", t0);
					break;
				}
			}
			s_AssetCache[key] = o;
			return o == null ? null : (Coerce(o, t) ?? o);
		}
		static readonly HashSet<string> s_WarnOnce = new();
		static bool WarnOnce(string k) => s_WarnOnce.Add(k);
		static Object BuildAsset(JVal e, Type t, string file, Ctx ctx)
		{
			int cls = AsInt(e.GetProperty("class")); var d = e.GetProperty("data");
			switch (cls)
			{
				case 21: return BuildMaterial(d, ctx);
				case 185:   // ProceduralMaterial (Substance): the baked textures are generated at runtime by the Substance engine, which
				            // does not exist here. The material itself is a normal material with a shader and properties, so it loads
				            // as one; its ProceduralTexture inputs come back empty (see case 186).
					if (WarnOnce("substance:" + (Str(d, "m_Name") ?? "")))
						CW.Port.Log.Warning($"[assets] ProceduralMaterial '{Str(d, "m_Name")}' has no baked Substance textures (the export's ProceduralTexture assets have no m_BakedData); it renders with its other properties");
					return BuildMaterial(d, ctx);
				case 186:   // ProceduralTexture: Unity bakes the Substance output; the export's m_BakedData is empty for both assets
				{
					var pt = new Texture2D(1, 1);
					pt.name = Str(d, "m_Name") ?? "";
					if (d.TryGetProperty("m_TextureSettings", out var pts)) { pt.filterMode = (FilterMode)I(pts, "m_FilterMode"); pt.wrapMode = (TextureWrapMode)I(pts, "m_WrapMode"); pt.anisoLevel = I(pts, "m_Aniso"); }
					return pt;
				}
				case 134: return new PhysicMaterial(Str(d, "m_Name") ?? "") { dynamicFriction = F(d, "dynamicFriction"), staticFriction = F(d, "staticFriction"), bounciness = F(d, "bounciness"),
					frictionCombine = (PhysicMaterialCombine)I(d, "frictionCombine"), bounceCombine = (PhysicMaterialCombine)I(d, "bounceCombine") };
				case 156: { s_TerrainCtx = ctx; return BuildTerrainData(d); }
				case 28: return BuildRawTexture(d, file);
				case 84:   // RenderTexture asset: Unity m_DepthFormat 0/1/2 = none/16/24 bits; m_ColorFormat = RenderTextureFormat
				{
					var rt = new RenderTexture(I(d, "m_Width"), I(d, "m_Height"), new[] { 0, 16, 24 }[Math.Clamp(I(d, "m_DepthFormat"), 0, 2)], (RenderTextureFormat)I(d, "m_ColorFormat"));
					rt.name = Str(d, "m_Name") ?? ""; rt.useMipMap = I(d, "m_MipMap") != 0; rt.isCubemap = I(d, "m_IsCubemap") != 0;
					if (d.TryGetProperty("m_TextureSettings", out var ts)) { rt.filterMode = (FilterMode)I(ts, "m_FilterMode"); rt.wrapMode = (TextureWrapMode)I(ts, "m_WrapMode"); rt.anisoLevel = I(ts, "m_Aniso"); }
					return rt;
				}
				case 114:
				{
					var ty = ComponentType(114, d);
					if (ty == null && d.TryGetProperty("m_box", out _)) ty = typeof(UiSkin);  // UiSkin is a builtin 114 asset
					if (ty == typeof(UiSkin)) return BuildSkin(d, ctx);
					if (ty == null) return null;
					var so = (Object)Activator.CreateInstance(ty, true); so.name = Str(d, "m_Name") ?? "";
					ReadFields(so, d, ctx);
					return so;
				}
				case 128: return new Font { name = Str(d, "m_Name") ?? "", m_NativeSize = I(d, "m_FontSize") };
				default: return null;
			}
		}
		/// Unity built-in shaders (guid 0000000000000000e000000000000000 = "unity default resources"): fileID = path ID in
		/// CWClient_Data/Resources/unity default resources; names read from that file's Shader scripts (builtin_shaders.json).
		static Dictionary<string, string> s_BuiltinShaders;
		static string BuiltinShaderName(string fileID)
		{
			if (s_BuiltinShaders == null)
			{
				s_BuiltinShaders = new();
				// shipped, or made by the launcher's converter from the client's unity default resources (ClientExport)
				string path = CW.Port.Bundles.ClientExport.Resolve(CW.Port.Bundles.ClientExport.BuiltinShadersPath);
				if (path == null) { CW.Port.Log.Warning("[shaders] no builtin_shaders.json: built-in shaders by path ID"); return "builtin:" + fileID; }
				using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString(path));
				foreach (var p in doc.RootElement.EnumerateObject()) s_BuiltinShaders[p.Name] = p.Value.GetProperty("name").GetString();
			}
			return s_BuiltinShaders.TryGetValue(fileID, out var n) ? n : "builtin:" + fileID;
		}
		internal static bool LoadingAdditive;   // set by LevelLoader around LoadLevelAdditive
		static Material BuildMaterial(JVal d, Ctx ctx)
		{
			var sref = d.GetProperty("m_Shader");
			Shader shader = Str(sref, "guid") is string sg && IndexEntry(sg) is JVal se ? Shader.Find(Str(se, "name")) : Shader.Find(BuiltinShaderName(sref.GetProperty("fileID").GetRawText()));
			var m = new Material(shader) { name = Str(d, "m_Name") ?? "" };
			if (d.TryGetProperty("m_CustomRenderQueue", out var crq)) m.m_CustomRenderQueue = AsInt(crq);
			var sp = d.GetProperty("m_SavedProperties");
			if (sp.TryGetProperty("m_TexEnvs", out var tex))
				foreach (var (name, val) in Entries(tex))
				{
					m.m_Props[name] = Ref(val.GetProperty("m_Texture"), typeof(Texture), ctx) as Texture;
					m.m_TexST[name] = (new Vector2(F(val.GetProperty("m_Scale"), "x"), F(val.GetProperty("m_Scale"), "y")), new Vector2(F(val.GetProperty("m_Offset"), "x"), F(val.GetProperty("m_Offset"), "y")));
				}
			if (sp.TryGetProperty("m_Floats", out var fl)) foreach (var (name, val) in Entries(fl)) m.m_Props[name] = (float)Num(val);
			if (sp.TryGetProperty("m_Colors", out var co)) foreach (var (name, val) in Entries(co)) m.m_Props[name] = C(val);
			return m;
		}
		/// Unity 3.x/4.x map serialization: "data: [{first: {name: X}, second: Y}]" (or a plain list of single-key maps)
		static IEnumerable<(string, JVal)> Entries(JVal e)
		{
			if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("data", out var data)) e = data;
			if (e.ValueKind == JsonValueKind.Object) { if (e.TryGetProperty("first", out var f1)) yield return (Str(f1, "name"), e.GetProperty("second")); else foreach (var p in e.EnumerateObject()) yield return (p.Name, p.Value); yield break; }
			if (e.ValueKind != JsonValueKind.Array) yield break;
			foreach (var item in e.EnumerateArray())
			{
				if (item.TryGetProperty("first", out var first)) yield return (Str(first, "name") ?? first.GetRawText(), item.GetProperty("second"));
				else if (item.TryGetProperty("data", out var dd)) { foreach (var x in Entries(dd)) yield return x; }
				else foreach (var p in item.EnumerateObject()) yield return (p.Name, p.Value);
			}
		}
		static TerrainData BuildTerrainData(JVal d)
		{
			var hm = d.GetProperty("m_Heightmap");
			int w = I(hm, "m_Width"), h = I(hm, "m_Height");
			var td = new TerrainData { name = Str(d, "m_Name") ?? "", heightmapWidth = w, heightmapHeight = h, heightmapScale = V3(hm.GetProperty("m_Scale")) };
			var hex = Str(hm, "m_Heights") ?? "";
			td.m_Heights = new float[h, w];
			for (int i = 0; i < w * h && (i + 1) * 4 <= hex.Length; i++)
			{
				short s = (short)(byte.Parse(hex.Substring(i * 4, 2), NumberStyles.HexNumber) | byte.Parse(hex.Substring(i * 4 + 2, 2), NumberStyles.HexNumber) << 8);
				// serialized Heightmap is x-major (index = x * height + z); m_Heights is [z, x] like TerrainData.GetHeights.
				// Verified on old_sawmill: with this order all 68 SpawnPoints sit ~1 m above the heightmap (z-major put them
				// 2.5-5 m under it and the players fell through the TerrainCollider).
				td.m_Heights[i % h, i / h] = s / 32766f;
			}
			if (d.TryGetProperty("m_SplatDatabase", out var sdb))
			{
				var V2 = (JVal v) => new Vector2(F(v, "x"), F(v, "y"));
				var splats = new List<SplatPrototype>();
				if (sdb.TryGetProperty("m_Splats", out var sp) && sp.ValueKind == JsonValueKind.Array)
					foreach (var x in sp.EnumerateArray())
						splats.Add(new SplatPrototype { texture = Ref(x.GetProperty("texture"), typeof(Texture2D), s_TerrainCtx) as Texture2D, tileSize = V2(x.GetProperty("tileSize")), tileOffset = V2(x.GetProperty("tileOffset")) });
				td.splatPrototypes = splats.ToArray();
				var alphas = new List<Texture2D>();
				if (sdb.TryGetProperty("m_AlphaTextures", out var at) && at.ValueKind == JsonValueKind.Array)
					foreach (var a in at.EnumerateArray()) alphas.Add(Ref(a, typeof(Texture2D), s_TerrainCtx) as Texture2D);
				td.m_Alphamaps = alphas.ToArray();
			}
			// terrain detail database (1-3 prototypes on several maps): patches (layerIndices / numberOfObjects bytes per patch),
			// prototypes and the waving grass settings; rendered by TerrainDetails. Patch bounds are not read (Unity recomputes them).
			if (d.TryGetProperty("m_DetailDatabase", out var ddb0))
			{
				static byte[] Hex(string s) { var b = new byte[(s?.Length ?? 0) / 2]; for (int i = 0; i < b.Length; i++) b[i] = byte.Parse(s.AsSpan(i * 2, 2), NumberStyles.HexNumber); return b; }
				var db = new TerrainDetailDatabase { patchCount = I(ddb0, "m_PatchCount"), patchSamples = I(ddb0, "m_PatchSamples") };
				if (ddb0.TryGetProperty("m_Patches", out var pts) && pts.ValueKind == JsonValueKind.Array)
				{
					db.patches = new TerrainDetailDatabase.Patch[pts.GetArrayLength()];
					int k = 0;
					foreach (var pt in pts.EnumerateArray())
						db.patches[k++] = new TerrainDetailDatabase.Patch { layerIndices = Hex(Str(pt, "layerIndices")), numberOfObjects = Hex(Str(pt, "numberOfObjects")) };
				}
				TerrainDetails.SetDatabase(td, db);
				if (ddb0.TryGetProperty("WavingGrassTint", out var wgt)) td.wavingGrassTint = C(wgt);
				td.wavingGrassStrength = F(ddb0, "m_WavingGrassStrength"); td.wavingGrassAmount = F(ddb0, "m_WavingGrassAmount"); td.wavingGrassSpeed = F(ddb0, "m_WavingGrassSpeed");
			}
			if (d.TryGetProperty("m_DetailDatabase", out var ddb) && ddb.TryGetProperty("m_DetailPrototypes", out var dps) && dps.ValueKind == JsonValueKind.Array)
			{
				var list = new List<DetailPrototype>();
				foreach (var p in dps.EnumerateArray())
				{
					var dp = new DetailPrototype
					{
						prototype = Ref(p.GetProperty("prototype"), typeof(GameObject), s_TerrainCtx) as GameObject,
						prototypeTexture = Ref(p.GetProperty("prototypeTexture"), typeof(Texture2D), s_TerrainCtx) as Texture2D,
						minWidth = F(p, "minWidth"), maxWidth = F(p, "maxWidth"), minHeight = F(p, "minHeight"), maxHeight = F(p, "maxHeight"),
						noiseSpread = F(p, "noiseSpread"), bendFactor = F(p, "bendFactor"),
						healthyColor = C(p.GetProperty("healthyColor")), dryColor = C(p.GetProperty("dryColor")),
						usePrototypeMesh = I(p, "usePrototypeMesh") != 0,
					};
					if (p.TryGetProperty("renderMode", out var dpm)) dp.renderMode = (DetailRenderMode)AsInt(dpm);
					list.Add(dp);
				}
				td.detailPrototypes = list.ToArray();
			}
			return td;
		}
		[ThreadStatic] static Ctx s_TerrainCtx;
		/// embedded Texture2D (class 28) with raw pixels in `_typelessdata` (terrain splat alphamaps): base mip level only.
		/// NATIVE_PLAN 1.5: `_tools/bake_terrain_textures.py` writes the same pixels as an imported PNG (top-down, i.e. the
		/// load-time FlipY applied), which is used when present; the hex path stays for maps that were not baked.
		static Texture2D BuildRawTexture(JVal d, string file)
		{
			string rawName = Str(d, "m_Name") ?? "";
			string baked = "res://assets/terrain/" + SafePath(file.Substring(0, file.Length - ".json".Length)) + "/" + SafePath(rawName) + ".png";
			if (G.ResourceLoader.Exists(baked))
			{
				long tb = LoadTiming.Start();
				try { return new Texture2D(G.GD.Load<G.Texture2D>(baked), rawName) { m_PreFlipped = true }; }
				finally { LoadTiming.Stop("terrain alphamap load (imported res://)", tb); }
			}
			long t0 = LoadTiming.Start();
			try { return BuildRawTextureHex(d, rawName, out var tex) ? tex : (Texture2D)null; }
			finally { LoadTiming.Stop("terrain alphamap decode (hex + upload)", t0); }
		}
		static bool BuildRawTextureHex(JVal d, string rawName, out Texture2D tex)
		{
			tex = null;
			int w = I(d, "m_Width"), h = I(d, "m_Height"), fmt = I(d, "m_TextureFormat");
			string hex = Str(d, "_typelessdata") ?? "";
			int bpp = fmt switch { 5 => 4, 4 => 4, 3 => 3, 1 => 1, _ => 0 };   // ARGB32, RGBA32, RGB24, Alpha8
			if (bpp == 0 || hex.Length < w * h * bpp * 2) { CW.Port.Log.Warning($"raw texture format {fmt} not decoded: {Str(d, "m_Name")}"); return false; }
			var px = new byte[w * h * 4];
			for (int i = 0; i < w * h; i++)
			{
				byte B(int k) => System.Convert.ToByte(hex.Substring((i * bpp + k) * 2, 2), 16);
				switch (fmt)
				{
					case 5: px[i * 4] = B(1); px[i * 4 + 1] = B(2); px[i * 4 + 2] = B(3); px[i * 4 + 3] = B(0); break;   // A R G B
					case 4: px[i * 4] = B(0); px[i * 4 + 1] = B(1); px[i * 4 + 2] = B(2); px[i * 4 + 3] = B(3); break;
					case 3: px[i * 4] = B(0); px[i * 4 + 1] = B(1); px[i * 4 + 2] = B(2); px[i * 4 + 3] = 255; break;
					case 1: px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 255; px[i * 4 + 3] = B(0); break;
				}
			}
			var img = G.Image.CreateFromData(w, h, false, G.Image.Format.Rgba8, px);
			tex = new Texture2D(G.ImageTexture.CreateFromImage(RenderThread.Snap(img)), rawName) { m_Image = img };
			return true;
		}
		/// the same name compaction bake_terrain_textures.py's safe(): every run of other characters -> '_'
		static string SafePath(string s) => System.Text.RegularExpressions.Regex.Replace(s, "[^A-Za-z0-9._-]+", "_");
		static UiSkin BuildSkin(JVal d, Ctx ctx)
		{
			var s = new UiSkin { name = Str(d, "m_Name") ?? "" };
			s.font = Ref(d.GetProperty("m_Font"), typeof(Font), ctx) as Font;
			UiStyle St(string k) => d.TryGetProperty(k, out var v) ? Style(v, ctx) : new UiStyle();
			s.box = St("m_box"); s.button = St("m_button"); s.toggle = St("m_toggle"); s.label = St("m_label"); s.textField = St("m_textField"); s.textArea = St("m_textArea");
			s.window = St("m_window"); s.horizontalSlider = St("m_horizontalSlider"); s.horizontalSliderThumb = St("m_horizontalSliderThumb"); s.verticalSlider = St("m_verticalSlider");
			s.verticalSliderThumb = St("m_verticalSliderThumb"); s.horizontalScrollbar = St("m_horizontalScrollbar"); s.horizontalScrollbarThumb = St("m_horizontalScrollbarThumb");
			s.horizontalScrollbarLeftButton = St("m_horizontalScrollbarLeftButton"); s.horizontalScrollbarRightButton = St("m_horizontalScrollbarRightButton");
			s.verticalScrollbar = St("m_verticalScrollbar"); s.verticalScrollbarThumb = St("m_verticalScrollbarThumb"); s.verticalScrollbarUpButton = St("m_verticalScrollbarUpButton");
			s.verticalScrollbarDownButton = St("m_verticalScrollbarDownButton"); s.scrollView = St("m_ScrollView");
			if (d.TryGetProperty("m_CustomStyles", out var cs) && cs.ValueKind == JsonValueKind.Array) s.customStyles = cs.EnumerateArray().Select(x => Style(x, ctx)).ToArray();
			return s;
		}
		static UiStyle Style(JVal v, Ctx ctx)
		{
			var s = new UiStyle();
			if (v.ValueKind != JsonValueKind.Object) return s;
			s.name = Str(v, "m_Name") ?? "";
			UiStyleState St(string k) { var st = new UiStyleState(); if (v.TryGetProperty(k, out var x)) { st.background = Ref(x.GetProperty("m_Background"), typeof(Texture2D), ctx) as Texture2D; st.textColor = C(x.GetProperty("m_TextColor")); } return st; }
			s.normal = St("m_Normal"); s.hover = St("m_Hover"); s.active = St("m_Active"); s.focused = St("m_Focused");
			s.onNormal = St("m_OnNormal"); s.onHover = St("m_OnHover"); s.onActive = St("m_OnActive"); s.onFocused = St("m_OnFocused");
			RectOffset R(string k) => v.TryGetProperty(k, out var x) ? new RectOffset(I(x, "m_Left"), I(x, "m_Right"), I(x, "m_Top"), I(x, "m_Bottom")) : new RectOffset();
			s.border = R("m_Border"); s.margin = R("m_Margin"); s.padding = R("m_Padding"); s.overflow = R("m_Overflow");
			if (v.TryGetProperty("m_Font", out var f)) s.font = Ref(f, typeof(Font), ctx) as Font;
			s.fontSize = I(v, "m_FontSize"); s.fontStyle = (FontStyle)I(v, "m_FontStyle"); s.alignment = (TextAnchor)I(v, "m_Alignment");
			s.wordWrap = I(v, "m_WordWrap") != 0; s.richText = !v.TryGetProperty("m_RichText", out var rt) || Num(rt) != 0;
			s.clipping = (TextClipping)I(v, "m_TextClipping"); s.imagePosition = (ImagePosition)I(v, "m_ImagePosition");
			if (v.TryGetProperty("m_ContentOffset", out var co)) s.contentOffset = new Vector2(F(co, "x"), F(co, "y"));
			s.fixedWidth = F(v, "m_FixedWidth"); s.fixedHeight = F(v, "m_FixedHeight");
			s.stretchWidth = I(v, "m_StretchWidth") != 0; s.stretchHeight = I(v, "m_StretchHeight") != 0;
			return s;
		}
		static AnimationCurve Curve(JVal v)
		{
			var c = new AnimationCurve();
			if (v.TryGetProperty("m_Curve", out var keys) && keys.ValueKind == JsonValueKind.Array)
				c.keys = keys.EnumerateArray().Select(k => new Keyframe(F(k, "time"), F(k, "value"), F(k, "inSlope"), F(k, "outSlope"))).ToArray();
			c.preWrapMode = InfinityToWrap(I(v, "m_PreInfinity", 2)); c.postWrapMode = InfinityToWrap(I(v, "m_PostInfinity", 2));
			return c;
		}
		/// Unity internal curve wrap enum: 0 PingPong, 1 Repeat, 2 Clamp
		static WrapMode InfinityToWrap(int i) => i == 0 ? WrapMode.PingPong : i == 1 ? WrapMode.Loop : WrapMode.ClampForever;

		static AnimationClip LoadClip(string json)
		{
			var d = Parse(DataPath(json));
			var clip = new AnimationClip { name = Str(d, "name") ?? "", wrapMode = (WrapMode)I(d, "wrapMode"), frameRate = F(d, "sampleRate") };
			void Add(string key, int kind, int n)
			{
				foreach (var c in d.GetProperty(key).EnumerateArray())
				{
					var curves = new AnimationCurve[n]; var keys = c.GetProperty("keys");
					for (int comp = 0; comp < n; comp++)
					{
						// Unity -> Godot space (REWRITE 4.1b-2): position x and rotation y, z change sign (values and slopes)
						float sg = (kind == 0 && comp == 0) || (kind == 1 && (comp == 1 || comp == 2)) ? -1f : 1f;
						var ks = keys.EnumerateArray().Select(k => new Keyframe((float)k[0].GetDouble(), sg * (float)Num(k[1 + comp]), sg * (float)Num(k[1 + n + comp]), sg * (float)Num(k[1 + 2 * n + comp]))).ToArray();
						curves[comp] = new AnimationCurve(ks) { preWrapMode = InfinityToWrap(I(c, "pre", 2)), postWrapMode = InfinityToWrap(I(c, "post", 2)) };
					}
					clip.AddTransformCurve(Str(c, "path") ?? "", kind, curves);
				}
			}
			Add("rotation", 1, 4); Add("position", 0, 3); Add("scale", 2, 3);
			foreach (var ev in d.GetProperty("events").EnumerateArray())
				clip.AddEvent(new AnimationEvent { time = F(ev, "time"), functionName = Str(ev, "functionName") ?? "", stringParameter = Str(ev, "data") ?? "", floatParameter = F(ev, "floatParameter"), intParameter = I(ev, "intParameter") });
			return clip;
		}

	}
}
