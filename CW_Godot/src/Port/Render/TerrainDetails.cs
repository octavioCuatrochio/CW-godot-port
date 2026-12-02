using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using G = Godot;

namespace CW.Port
{
	/// Unity 4 DetailDatabase as serialized (m_DetailDatabase of TerrainData): patch p = patchCount * py + px; per patch the
	/// layers (prototype indices) and, per layer, patchSamples² object counts (index layer*s² + sy*s + sx).
	internal sealed class TerrainDetailDatabase
	{
		internal sealed class Patch { public byte[] layerIndices; public byte[] numberOfObjects; }
		public int patchCount, patchSamples;
		public Patch[] patches = Array.Empty<Patch>();
	}

	/// Unity 4 terrain detail (grass) rendering, ported from the decompiled player (CWClient.exe, Ghidra):
	/// DetailRenderer::Render FUN_0065aca0 (icall CW.Port.DetailRenderer::Render @0x70ac10), patch mesh cache
	/// FUN_0065aa40, DetailDatabase::BuildMesh FUN_00656440 → FUN_00654f50 (instance placement), prototype quad
	/// FUN_006588a0, heightmap FUN_00576000 (height) / FUN_00576100 + FUN_00575930 (Sobel normal), Perlin FUN_0065c1f0.
	/// Texture prototypes in Grass (WavingDoublePass) and GrassBillboard (BillboardWavingDoublePass, construction layer 0)
	/// modes are rendered; no map uses VertexLit / prototype meshes. Unity keeps one mesh per (patch, render mode).
	internal static class TerrainDetails
	{
		static readonly ConditionalWeakTable<TerrainData, TerrainDetailDatabase> s_Db = new();
		internal static void SetDatabase(TerrainData td, TerrainDetailDatabase db) => s_Db.AddOrUpdate(td, db);
		internal static TerrainDetailDatabase GetDatabase(TerrainData td) => td != null && s_Db.TryGetValue(td, out var db) ? db : null;

		const int kMaxVertices = 50000;          // FUN_006549d0 / FUN_00654f50: 0xc350 vertices per patch mesh
		const float kCutoff = 0.375f;            // FUN_0065aaf0: _Cutoff on the three detail materials (_DAT_00b80618)
		// FUN_00654f50: ordered-dither table @0x00b98040, indexed [(sx & 7) * 8 + (sy & 7)]
		static readonly float[] s_Dither = {
			1, 49, 13, 61, 4, 52, 16, 64, 33, 17, 45, 29, 36, 20, 48, 32, 9, 57, 5, 53, 12, 60, 8, 56, 41, 25, 37, 21, 44, 28, 40, 24,
			3, 51, 15, 63, 2, 50, 14, 62, 35, 19, 47, 31, 34, 18, 46, 30, 11, 59, 7, 55, 10, 58, 6, 54, 43, 27, 39, 23, 42, 26, 38, 22 };
		// FUN_006588a0, texture prototype: one quad (-0.5,0,0) (-0.5,1,0) (0.5,1,0) (0.5,0,0), uv (0,0)(0,1)(1,1)(1,0),
		// colours bottom 0x00a0a0a0 / top 0xffffffff (RGBA32), triangles 0,1,2 2,3,0
		static readonly Vector3[] s_QuadPos = { new(-0.5f, 0, 0), new(-0.5f, 1, 0), new(0.5f, 1, 0), new(0.5f, 0, 0) };
		static readonly Vector2[] s_QuadUv = { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
		static readonly byte[][] s_QuadCol = { new byte[] { 160, 160, 160, 0 }, new byte[] { 255, 255, 255, 255 }, new byte[] { 255, 255, 255, 255 }, new byte[] { 160, 160, 160, 0 } };
		static readonly int[] s_QuadIdx = { 0, 1, 2, 2, 3, 0 };

		sealed class Inst
		{
			public Terrain te; public TerrainData td; public TerrainDetailDatabase db; public G.Node3D root;
			public G.ShaderMaterial[] mats; public Vector3 size; public float waveTime, builtDensity = -1f;
			public readonly Dictionary<int, (G.MeshInstance3D mi, Bounds b)> meshes = new();   // key patch * 3 + render mode
			public readonly HashSet<int> shown = new();
		}
		static readonly List<Inst> s_Active = new();
		static bool Supported(DetailPrototype dp) => !dp.usePrototypeMesh && (dp.renderMode == DetailRenderMode.Grass || dp.renderMode == DetailRenderMode.GrassBillboard);
		static readonly DetailRenderMode[] s_Modes = { DetailRenderMode.GrassBillboard, DetailRenderMode.Grass };   // Render's mode loop order (0..2)
		static bool s_Hooked;

		/// SceneVisuals.SetupTerrain: `terrainNode` is the TopLevel node at the terrain position (patch meshes are terrain-local,
		/// as Unity's: _CameraPosition is camera - terrain position).
		internal static void Setup(Terrain te, G.Node3D terrainNode)
		{
			var td = te.terrainData; var db = GetDatabase(td);
			if (db == null || db.patchCount <= 0 || db.patchSamples <= 0 || td.detailPrototypes.Length == 0) return;
			int nonEmpty = 0; foreach (var p in db.patches) if (p.layerIndices.Length > 0) nonEmpty++;
			if (nonEmpty == 0) return;
			var inst = new Inst { te = te, td = td, db = db, size = td.size, root = new G.Node3D { Name = "TerrainDetails" } };
			terrainNode.AddChild(inst.root);
			for (int i = 0; i < td.detailPrototypes.Length; i++)
			{
				var dp = td.detailPrototypes[i];
				if (!Supported(dp))
					CW.Port.Log.Warning($"[terrain] details {td.name}: prototype {i} renderMode {dp.renderMode} usePrototypeMesh {dp.usePrototypeMesh} not rendered (only Grass/GrassBillboard texture prototypes are ported)");
				else if (dp.prototypeTexture == null) CW.Port.Log.Warning($"[terrain] details {td.name}: prototype {i} has no texture (Unity: \"Missing prototype\", not drawn)");
			}
			BuildMaterials(inst);
			// invoked from the game's Terrain.lightmapIndex setter: a rendering problem here must never abort game code
			te.LightmapChanged += () => { try { if (G.GodotObject.IsInstanceValid(inst.root)) { BuildMaterials(inst); foreach (var (mi, _) in inst.meshes.Values) ApplyMaterials(inst, mi); } } catch (Exception e) { CW.Port.Log.Exception(e); } };
			s_Active.Add(inst);
			if (!s_Hooked && !CW.Port.Display.Headless) { s_Hooked = true; UnityRuntime.AfterLateUpdate += UpdateAll; }   // grass is drawn only
			CW.Port.Log.Info($"[terrain] details {td.name}: {nonEmpty}/{db.patches.Length} patches, {td.detailPrototypes.Length} prototypes, distance {te.detailObjectDistance}, density {te.detailObjectDensity}, draw {te.drawTreesAndFoliage}");
		}

		static void BuildMaterials(Inst inst)
		{
			var te = inst.te; var td = inst.td;
			bool lm = te.lightmapIndex >= 0 && te.lightmapIndex < 254 && te.lightmapIndex < SceneVisuals.Lightmaps.Count && SceneVisuals.Lightmaps[te.lightmapIndex] != null;
			inst.mats = new G.ShaderMaterial[td.detailPrototypes.Length];
			for (int i = 0; i < inst.mats.Length; i++)
			{
				var dp = td.detailPrototypes[i];
				if (!Supported(dp) || dp.prototypeTexture == null) continue;
				// Unity draws all layers of one mode of a patch with one material whose _MainTex is the prototype texture atlas
				// (FUN_00659070); here each layer is a surface with its own texture (same UVs, no atlas packing).
				// FUN_0065aaf0: material per mode: 0 BillboardWavingDoublePass, 1 Vertexlit, 2 WavingDoublePass
				string shader = dp.renderMode == DetailRenderMode.GrassBillboard ? "Hidden/TerrainEngine/Details/BillboardWavingDoublePass" : "Hidden/TerrainEngine/Details/WavingDoublePass";
				var um = new Material(Shader.Find(shader)) { name = "TerrainDetail" + i };
				um.SetTexture("_MainTex", dp.prototypeTexture);
				um.SetFloat("_Cutoff", kCutoff);
				var gm = GeneratedShaders.Build(um, null, lm, lm ? SceneVisuals.Lightmaps[te.lightmapIndex] : null);
				if (gm == null) { CW.Port.Log.Warning("[terrain] details: no generated " + shader); continue; }
				gm.SetShaderParameter(SN.Of("u_layer"), te.gameObject.layer);
				gm.SetShaderParameter(SN.Of("u_lm_from_uv1"), false);
				if (lm)
				{
					// ASSUMPTION: the detail mesh's uv1 is the normalized terrain position (FUN_00654f50) and the terrain's whole
					// lightmap applies, like the terrain itself; how DetailRenderer binds its lightmapIndex was not traced.
					gm.SetShaderParameter(SN.Of("u_lightmap"), SceneVisuals.Lightmaps[te.lightmapIndex].GodotTexture);
					gm.SetShaderParameter(SN.Of("u_lightmap_st"), new G.Vector4(1, 1, 0, 0));
				}
				inst.mats[i] = gm;
			}
		}

		static void ApplyMaterials(Inst inst, G.MeshInstance3D mi)
		{
			// patches are built lazily: a node may not have its mesh/layers yet (the game changes the terrain lightmap from
			// UserGraphics.OnLevelLoaded, and an exception there aborted PrefabFactory.LoadLevel -> no server_add -> no join)
			if (mi == null || !G.GodotObject.IsInstanceValid(mi) || mi.Mesh == null || !mi.HasMeta(SN.Of("cw_layers")) || inst.mats == null) return;
			var layers = mi.GetMeta(SN.Of("cw_layers")).AsInt32Array();
			for (int s = 0; s < layers.Length && s < mi.Mesh.GetSurfaceCount(); s++)
				if (layers[s] >= 0 && layers[s] < inst.mats.Length && inst.mats[layers[s]] != null) mi.SetSurfaceOverrideMaterial(s, inst.mats[layers[s]]);
		}

		static void UpdateAll()
		{
			for (int i = s_Active.Count - 1; i >= 0; i--)
			{
				var inst = s_Active[i];
				if (!G.GodotObject.IsInstanceValid(inst.root) || !inst.te) { s_Active.RemoveAt(i); continue; }
				Update(inst);
			}
		}

		static readonly HashSet<int> s_Now = new();
		static void HideAll(Inst inst)
		{
			foreach (int p in inst.shown) if (inst.meshes.TryGetValue(p, out var m) && m.mi != null) m.mi.Visible = false;
			inst.shown.Clear();
		}

		/// FUN_0065aca0 (DetailRenderer::Render), GrassBillboard and Grass modes. The camera is Camera.main (Unity: every camera rendering the terrain).
		static void Update(Inst inst)
		{
			var te = inst.te; var td = inst.td; var db = inst.db;
			var cam = Camera.main;
			// Terrain.cs (managed): details render if drawTreesAndFoliage and detailObjectDistance > 0.001
			if (cam == null || !te.isActiveAndEnabled || !te.drawTreesAndFoliage || te.detailObjectDistance <= 0.001f) { HideAll(inst); return; }
			float dist = te.detailObjectDistance, density = Mathf.Clamp01(te.detailObjectDensity);   // Render clamps density to [0,1]
			if (density != inst.builtDensity)
			{
				// Terrain.detailObjectDensity setter: ReloadAllDetails
				foreach (var (mi, _) in inst.meshes.Values) mi?.QueueFree();
				inst.meshes.Clear(); inst.shown.Clear(); inst.builtDensity = density;
			}
			// wave time += wavingGrassStrength * deltaTime * 0.05 (_DAT_00b77868), while playing
			inst.waveTime += td.wavingGrassStrength * CW.Port.GameTime.deltaTime * 0.05f;
			// the detail patches and the grass shader work in terrain-local Unity coordinates (Unity data / Unity-space shader)
			Vector3 tp = te.transform.position, rel = CW.Port.UnitySpace.Point(cam.transform.position - tp);
			Vector3 size = inst.size;
			int pc = db.patchCount;
			// patch range: centre floor(pc * rel / size + 0.5), radius ceil(dist * pc / size), clamped to [0, pc-1]
			int cx = Mathf.FloorToInt(pc * rel.x / size.x + 0.5f), cz = Mathf.FloorToInt(pc * rel.z / size.z + 0.5f);
			int rx = Mathf.CeilToInt(dist * pc / size.x), rz = Mathf.CeilToInt(dist * pc / size.z);
			int x0 = Math.Clamp(cx - rx, 0, pc - 1), x1 = Math.Clamp(cx + rx, 0, pc - 1), z0 = Math.Clamp(cz - rz, 0, pc - 1), z1 = Math.Clamp(cz + rz, 0, pc - 1);
			float d2 = dist * dist;
			var now = s_Now; now.Clear();   // perf (HOTSPOTS H17): one reused set (Update is not re-entered)
			for (int pz = z0; pz <= z1; pz++)
				for (int px = x0; px <= x1; px++)
				{
					int p = pc * pz + px;
					if (p >= db.patches.Length || db.patches[p].layerIndices.Length == 0) continue;   // FUN_00654410: empty patch
					foreach (var mode in s_Modes)
					{
						int key = p * 3 + (int)mode;
						if (!inst.meshes.TryGetValue(key, out var m)) inst.meshes[key] = m = BuildPatch(inst, px, pz, density, mode);
						if (m.mi == null) continue;
						// FUN_00563c40: squared distance camera → mesh bounds (terrain-local) must be <= distance²
						if (SqrDistance(rel, m.b) > d2) continue;
						now.Add(key);
					}
				}
			foreach (int p in inst.shown) if (!now.Contains(p) && inst.meshes.TryGetValue(p, out var m) && m.mi != null) m.mi.Visible = false;
			// perf (HOTSPOTS H17): only patches that were not shown last frame are switched on (nothing else changes their
			// visibility: this loop and HideAll are the only writers)
			foreach (int p in now) if (!inst.shown.Contains(p)) inst.meshes[p].mi.Visible = true;
			inst.shown.Clear(); inst.shown.UnionWith(now);
			// globals set per DetailRenderer::Render: _WaveAndDistance = (waveTime, wavingGrassSpeed*0.4, wavingGrassAmount*6
			// (0 for VertexLit), distance²), _CameraPosition = (camera - terrain position, 1/distance²), _WavingTint
			var wad = new G.Vector4(inst.waveTime, td.wavingGrassSpeed * 0.4f, td.wavingGrassAmount * 6f, d2);
			var cp = new G.Vector4(rel.x, rel.y, rel.z, 1f / d2);
			var tint = td.wavingGrassTint; var wt = new G.Vector4(tint.r, tint.g, tint.b, tint.a);
			// _CameraUp = camera's up with world up projected into the camera's xy plane: TransformDirection(InverseTransformDirection
			// (0,1,0) with z = 0), normalized; _CameraRight = normalize(cross(TransformDirection(0,0,-1), _CameraUp)). w = 0.
			var ct = cam.transform;
			var lu = ct.InverseTransformDirection(Vector3.up); lu.z = 0f;
			var up = ct.TransformDirection(lu).normalized;
			var right = Vector3.Cross(ct.TransformDirection(new Vector3(0f, 0f, -1f)), up).normalized;
			up = CW.Port.UnitySpace.Point(up); right = CW.Port.UnitySpace.Point(right);   // Unity-meaning vectors -> the shader's Unity space
			var gup = new G.Vector4(up.x, up.y, up.z, 0f); var gright = new G.Vector4(right.x, right.y, right.z, 0f);
			for (int i = 0; i < inst.mats.Length; i++)
			{
				var gm = inst.mats[i];
				if (gm == null) continue;
				gm.SetShaderParameter(SN.Of("v_WaveAndDistance"), wad);
				gm.SetShaderParameter(SN.Of("v_CameraPosition"), cp);
				gm.SetShaderParameter(SN.Of("v_WavingTint"), wt);
				if (td.detailPrototypes[i].renderMode == DetailRenderMode.GrassBillboard)
				{
					gm.SetShaderParameter(SN.Of("v_CameraRight"), gright);
					gm.SetShaderParameter(SN.Of("v_CameraUp"), gup);
				}
			}
		}

		static float SqrDistance(Vector3 p, Bounds b)
		{
			Vector3 d = p - b.center, e = b.extents; float s = 0f;
			for (int k = 0; k < 3; k++) { float v = d[k], x = e[k]; if (v < -x) s += (v + x) * (v + x); else if (v > x) s += (v - x) * (v - x); }
			return s;
		}

		/// Unity's Rand (xorshift128): SetSeed x = seed, y/z/w = previous * 1812433253 + 1; GetFloat = (Get() & 0x7fffff) / 8388607.
		struct Rand
		{
			uint x, y, z, w;
			public Rand(uint seed) { x = seed; y = x * 1812433253u + 1u; z = y * 1812433253u + 1u; w = z * 1812433253u + 1u; }
			public uint Get() { uint t = x ^ (x << 11); x = y; y = z; z = w; w = w ^ (w >> 19) ^ (t ^ (t >> 8)); return w; }
			public float GetFloat() => (Get() & 0x7fffff) * (1f / 8388607f);
		}

		/// FUN_00654f50: instances of every layer of patch (px, pz) in render mode `mode`, terrain-local Unity coordinates.
		/// Grass: the quad rotated about y and scaled (width, height, width) at the instance position. GrassBillboard: all four
		/// vertices at the instance position, tangent.xy = corner offsets (-w,0) (-w,h) (w,h) (w,0) with w = half width (the
		/// shader expands them along _CameraRight/_CameraUp); no rotation draw; mesh bounds grown by FUN_00654350.
		static (G.MeshInstance3D, Bounds) BuildPatch(Inst inst, int px, int pz, float density, DetailRenderMode mode)
		{
			var td = inst.td; var db = inst.db; var size = inst.size;
			int pc = db.patchCount, s = db.patchSamples;
			var patch = db.patches[pc * pz + px];
			float inv = 1f / (pc * s);
			var am = new G.ArrayMesh(); var layersUsed = new List<int>();
			int vcount = 0;   // vertices so far in this mode's mesh (the 50000 cap)
			bool bb = mode == DetailRenderMode.GrassBillboard;
			float maxHalfW = 0f, maxH = 0f;   // billboard: largest half width / height (FUN_00654f50 local_14 / local_5c)
			Vector3 bmin = new(float.MaxValue, float.MaxValue, float.MaxValue), bmax = -bmin;
			for (int l = 0; l < patch.layerIndices.Length; l++)
			{
				int proto = patch.layerIndices[l];
				if (proto >= td.detailPrototypes.Length) continue;
				var dp = td.detailPrototypes[proto];
				if (dp.renderMode != mode || !Supported(dp) || dp.prototypeTexture == null) continue;
				const int protoVerts = 4;
				var pos = new List<G.Vector3>(); var nrm = new List<G.Vector3>(); var col = new List<G.Color>(); var tan = new List<float>();
				var uv = new List<G.Vector2>(); var uv2 = new List<G.Vector2>(); var idx = new List<int>();
				for (int sy = 0; sy < s; sy++)
					for (int sx = 0; sx < s; sx++)
					{
						int si = l * s * s + sy * s + sx;
						if (si >= patch.numberOfObjects.Length) continue;
						int n = patch.numberOfObjects[si];
						if (n == 0) continue;
						var rnd = new Rand(unchecked((uint)((pc * px + pz) * 1013 + si)));
						float bx = (float)px / pc + sx / (float)(pc * s), bz = (float)pz / pc + sy / (float)(pc * s);
						n = Math.Min(n, (kMaxVertices - vcount) / protoVerts);
						int count = (int)((s_Dither[(sx & 7) * 8 + (sy & 7)] - 0.5f) * 0.015625f + n * density);
						for (int k = 0; k < count; k++)
						{
							float nx = rnd.GetFloat() * inv + bx, nz = rnd.GetFloat() * inv + bz;
							var p = new Vector3(size.x * nx, InterpolatedHeight(td, nx, nz), size.z * nz);
							float t = (PerlinNoise(dp.noiseSpread * p.x, dp.noiseSpread * p.z) + 0.69f) / 1.483f;
							float it = 1f - t;
							Color c = new(it * dp.dryColor.r + t * dp.healthyColor.r, it * dp.dryColor.g + t * dp.healthyColor.g,
							              it * dp.dryColor.b + t * dp.healthyColor.b, it * dp.dryColor.a + t * dp.healthyColor.a);
							int B(float v) => Math.Clamp((int)Math.Floor(Mathf.Clamp01(v) * 255f + 0.5f), 0, 255);
							int cr = B(c.r), cg = B(c.g), cb = B(c.b), ca = B(c.a);
							float w, h, m00 = 1f, m02 = 0f, m20 = 0f;
							if (bb)
							{
								// half width = minWidth*0.5 + t*(maxWidth-minWidth)*0.5, height = minHeight + t*(maxHeight-minHeight)
								w = t * ((dp.maxWidth - dp.minWidth) * 0.5f) + dp.minWidth * 0.5f; h = dp.minHeight + (dp.maxHeight - dp.minHeight) * t;
								maxHalfW = Math.Max(maxHalfW, w); maxH = Math.Max(maxH, h);
							}
							else
							{
								// rotation about y: q = (0, sin h, 0, cos h), h = 0.5 * rand * 2pi; scale (width, height, width)
								float half = 0.5f * (rnd.GetFloat() * 6.2831855f), qs = (float)Math.Sin(half), qc = (float)Math.Cos(half);
								w = t * dp.maxWidth + dp.minWidth * it; h = t * dp.maxHeight + dp.minHeight * it;
								m00 = 1f - 2f * qs * qs; m02 = 2f * qc * qs; m20 = -2f * qc * qs;
							}
							var nn = InterpolatedNormal(td, nx, nz);   // Grass and GrassBillboard: every vertex gets the terrain normal
							int first = pos.Count;
							for (int v = 0; v < 4; v++)
							{
								Vector3 wp;
								if (bb)
								{
									wp = p;
									// Unity tangent (x = ±w, y = 0 or h; z, w not written: left 0). Stored like TANGENT in the
									// mesh's mirrored axes (x negated); the include un-mirrors CUSTOM0 (CW_TANGENT_FROM_CUSTOM0).
									float tx = s_QuadPos[v].x < 0f ? -w : w, ty = s_QuadPos[v].y > 0f ? h : 0f;
									tan.Add(-tx); tan.Add(ty); tan.Add(0f); tan.Add(0f);
								}
								else
								{
									Vector3 lv = new(s_QuadPos[v].x * w, s_QuadPos[v].y * h, s_QuadPos[v].z * w);
									wp = new Vector3(p.x + m00 * lv.x + m02 * lv.z, p.y + lv.y, p.z + m20 * lv.x + m00 * lv.z);
								}
								bmin = Vector3.Min(bmin, wp); bmax = Vector3.Max(bmax, wp);
								pos.Add(new G.Vector3(-wp.x, wp.y, wp.z));
								nrm.Add(new G.Vector3(-nn.x, nn.y, nn.z));
								var qc8 = s_QuadCol[v];   // FUN_006542a0: channel = proto * (computed + 1) >> 8
								col.Add(new G.Color((qc8[0] * (cr + 1) >> 8) / 255f, (qc8[1] * (cg + 1) >> 8) / 255f, (qc8[2] * (cb + 1) >> 8) / 255f, (qc8[3] * (ca + 1) >> 8) / 255f));
								uv.Add(new G.Vector2(s_QuadUv[v].x, 1f - s_QuadUv[v].y));   // Godot UV = (u, 1 - v_unity)
								uv2.Add(new G.Vector2(nx, nz));   // lightmap uv = normalized terrain position, same convention as the terrain mesh's UV (SceneVisuals.BuildTerrainMesh)
							}
							// the shader is Cull Off (arb2gd now emits cull_disabled for it), so one winding
							foreach (int q in s_QuadIdx) idx.Add(first + q);
						}
						vcount += count * protoVerts;
					}
				if (pos.Count == 0) continue;
				var arr = new G.Collections.Array(); arr.Resize((int)G.Mesh.ArrayType.Max);
				arr[(int)G.Mesh.ArrayType.Vertex] = pos.ToArray(); arr[(int)G.Mesh.ArrayType.Normal] = nrm.ToArray();
				arr[(int)G.Mesh.ArrayType.Color] = col.ToArray(); arr[(int)G.Mesh.ArrayType.TexUV] = uv.ToArray();
				arr[(int)G.Mesh.ArrayType.TexUV2] = uv2.ToArray(); arr[(int)G.Mesh.ArrayType.Index] = idx.ToArray();
				var fmt = (G.Mesh.ArrayFormat)0;
				if (bb)
				{
					// raw tangent in CUSTOM0 (RGBA float): Godot 4.2+ stores TANGENT octahedral-compressed (unit length)
					arr[(int)G.Mesh.ArrayType.Custom0] = tan.ToArray();
					fmt = (G.Mesh.ArrayFormat)((long)G.Mesh.ArrayCustomFormat.RgbaFloat << (int)G.Mesh.ArrayFormat.FormatCustom0Shift);
				}
				am.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr, null, null, fmt);
				layersUsed.Add(proto);
			}
			if (layersUsed.Count == 0) return (null, default);
			var mi = new G.MeshInstance3D { Name = $"patch_{px}_{pz}_{mode}", Mesh = am, Visible = false, CastShadow = G.GeometryInstance3D.ShadowCastingSetting.Off,
				Layers = RenderLayers.MaskForLayer(inst.te.gameObject.layer) };
			mi.SetMeta(SN.Of("cw_layers"), layersUsed.ToArray());
			ApplyMaterials(inst, mi);
			inst.root.AddChild(mi);
			var b = new Bounds(); b.SetMinMax(bmin, bmax);
			if (bb)
			{
				// FUN_00654350: e = max(max half width, max height); centre.y += 0.5*maxH; extents += (e, 0.5*maxH, e)
				float e = Math.Max(maxHalfW, maxH);
				b = new Bounds(b.center + new Vector3(0f, 0.5f * maxH, 0f), 2f * (b.extents + new Vector3(e, 0.5f * maxH, e)));
				// Godot culls by the mesh AABB: grow it the same way (Godot axes)
				var gmin = new G.Vector3(-(b.center.x + b.extents.x), b.center.y - b.extents.y, b.center.z - b.extents.z);
				mi.CustomAabb = new G.Aabb(gmin, new G.Vector3(2f * b.extents.x, 2f * b.extents.y, 2f * b.extents.z));
			}
			return (mi, b);
		}

		/// FUN_00576000 (Heightmap::GetInterpolatedHeight): triangle interpolation on the cell, split along its diagonal.
		static float InterpolatedHeight(TerrainData td, float x, float z)
		{
			float fx = x * (td.heightmapWidth - 1), fz = z * (td.heightmapHeight - 1);
			int ix = (int)fx, iz = (int)fz;
			float dx = fx - ix, dz = fz - iz;
			float h00 = td.GetHeight(ix, iz);
			if (dz < dx)
			{
				float h10 = td.GetHeight(ix + 1, iz), h11 = td.GetHeight(ix + 1, iz + 1);
				return h00 + dx * (h10 - h00) + dz * (h11 - h10);
			}
			float h01 = td.GetHeight(ix, iz + 1), h11b = td.GetHeight(ix + 1, iz + 1);
			return h00 + dz * (h01 - h00) + dx * (h11b - h01);
		}

		/// FUN_00576100: bilinear blend of the four Sobel vertex normals (FUN_00575930), normalized.
		static Vector3 InterpolatedNormal(TerrainData td, float x, float z)
		{
			float fx = x * (td.heightmapWidth - 1), fz = z * (td.heightmapHeight - 1);
			int ix = (int)fx, iz = (int)fz;
			float dx = fx - ix, dz = fz - iz;
			Vector3 n00 = td.CalculateNormalSobel(ix, iz), n10 = td.CalculateNormalSobel(ix + 1, iz);
			Vector3 n01 = td.CalculateNormalSobel(ix, iz + 1), n11 = td.CalculateNormalSobel(ix + 1, iz + 1);
			Vector3 n = (1f - dz) * (dx * n10 + (1f - dx) * n00) + dz * (dx * n11 + (1f - dx) * n01);
			return n.normalized;
		}

		/// FUN_0065c1f0: Ken Perlin's improved noise at z = 0 on |x|, |y| (permutation @0x00cac770 = Perlin's reference table).
		static float PerlinNoise(float x, float y)
		{
			x = Math.Abs(x); y = Math.Abs(y);
			int X = (int)x, Y = (int)y;
			x -= X; y -= Y;
			float u = Fade(Math.Min(x, 1f)), v = Fade(Math.Min(y, 1f));
			X &= 255; Y &= 255;
			int A = P[X] + Y, Bq = P[X + 1] + Y;
			int AA = P[A], AB = P[A + 1], BA = P[Bq], BB = P[Bq + 1];
			float l0 = Lerp(u, Grad(P[AA], x, y), Grad(P[BA], x - 1, y));
			float l1 = Lerp(u, Grad(P[AB], x, y - 1), Grad(P[BB], x - 1, y - 1));
			return Lerp(v, l0, l1);
		}
		static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
		static float Lerp(float t, float a, float b) => a + t * (b - a);
		static float Grad(int hash, float x, float y)
		{
			int h = hash & 15;   // z = 0
			float u = h < 8 ? x : y, v = h < 4 ? y : (h == 12 || h == 14 ? x : 0f);
			return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
		}
		static readonly int[] P = BuildPerm();
		static int[] BuildPerm()
		{
			int[] p = { 151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180 };
			int[] r = new int[514]; for (int i = 0; i < 514; i++) r[i] = p[i & 255]; return r;
		}
	}
}
