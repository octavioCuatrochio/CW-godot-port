using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace UnityEngine
{
	/// Rebuilds Unity scenes/prefabs/assets from data/unity/*.json (converted from the original YAML by
	/// _tools/unity_to_json.py). Unity semantics: objects + components are created and ALL serialized fields are
	/// assigned before any Awake runs.
	public static class UnityLoader
	{
		const string Root = "res://data/unity/";
		const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		static Dictionary<string, JsonElement> s_Index;
		static readonly Dictionary<string, Object> s_AssetCache = new();
		static readonly Dictionary<string, Dictionary<string, JsonElement>> s_FileCache = new();

		static JsonElement Parse(string resPath) => JsonDocument.Parse(G.FileAccess.GetFileAsString(resPath)).RootElement;
		internal static void Init()
		{
			if (s_Index != null) return;
			s_Index = new();
			foreach (var p in Parse(Root + "guid_index.json").EnumerateObject()) s_Index[p.Name] = p.Value;
			Resources.Loader = (path, type) => null;
		}
		static string Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
		internal static JsonElement? IndexEntry(string guid) => guid != null && s_Index.TryGetValue(guid, out var e) ? e : null;

		// ------------------------------------------------------------ file -> objects
		static Dictionary<string, JsonElement> Objects(string jsonRel)
		{
			if (!s_FileCache.TryGetValue(jsonRel, out var d))
			{
				d = new();
				foreach (var p in Parse(Root + jsonRel).GetProperty("objects").EnumerateObject()) d[p.Name] = p.Value;
				s_FileCache[jsonRel] = d;
			}
			return d;
		}

		sealed class Ctx
		{
			public string file;
			public Dictionary<string, JsonElement> objs;
			public int lightmapOffset;   // index of this file's first lightmap in SceneVisuals.Lightmaps (additive loads append)
			public readonly Dictionary<string, Object> created = new();   // fileID -> instance
			public bool prefab;
			public List<(Component c, JsonElement data)> pending = new();
		}

		/// Load a scene (live) or a prefab (template). Returns the root GameObjects.
		public static List<GameObject> LoadFile(string jsonRel, bool asPrefab)
		{
			Init();
			var ctx = new Ctx { file = jsonRel, objs = Objects(jsonRel), prefab = asPrefab };
			// 1) GameObjects
			foreach (var (fid, o) in ctx.objs)
			{
				if (AsInt(o.GetProperty("class")) != 1) continue;
				var d = o.GetProperty("data");
				var go = new GameObject(Str(d, "m_Name") ?? "", live: true) { m_IsPrefabAsset = asPrefab, m_Layer = d.TryGetProperty("m_Layer", out var l) ? AsInt(l) : 0, m_Tag = Str(d, "m_TagString") ?? "Untagged" };
				go.m_ActiveSelf = !d.TryGetProperty("m_IsActive", out var a) || AsInt(a) != 0;
				ctx.created[fid] = go;
			}
			// 2) components in the GameObject's component order (Transform is the GameObject's built-in one)
			foreach (var (fid, o) in ctx.objs)
			{
				if (AsInt(o.GetProperty("class")) != 1) continue;
				var go = (GameObject)ctx.created[fid];
				foreach (var entry in o.GetProperty("data").GetProperty("m_Component").EnumerateArray())
				{
					var kv = entry.EnumerateObject().First();
					int cls = int.Parse(kv.Name); string cfid = kv.Value.GetProperty("fileID").GetRawText();
					if (!ctx.objs.TryGetValue(cfid, out var co)) continue;
					var cdata = co.GetProperty("data");
					Component comp;
					if (cls == 4) comp = go.transform;
					else
					{
						Type t = ComponentType(cls, cdata);
						if (t == null) { continue; }
						comp = (Component)Activator.CreateInstance(t, true);
						comp.m_GameObject = go; go.m_Components.Add(comp);
						if (comp is MonoBehaviour mb) UnityRuntime.RegisterBehaviour(mb);
					}
					ctx.created[cfid] = comp;
					ctx.pending.Add((comp, cdata));
				}
			}
			// 3) hierarchy + fields
			foreach (var (comp, data) in ctx.pending)
			{
				if (comp is Transform t) ReadTransform(t, data, ctx);
			}
			foreach (var (comp, data) in ctx.pending)
			{
				if (comp is Transform) continue;
				try { ReadComponent(comp, data, ctx); }
				catch (Exception ex) { Debug.LogError($"Load {ctx.file} {comp.gameObject.name}/{comp.GetType().Name}: {ex.Message}"); }
			}
			if (!asPrefab)
			{
				foreach (var (fid, o) in ctx.objs)
				{
					int cls = AsInt(o.GetProperty("class")); var d = o.GetProperty("data");
					// Unity LoadLevelAdditive: the active level's RenderSettings stay (CW's LevelSettings pushes the map's own fog/
					// ambient/skybox itself); the additive level's lightmaps are appended and its renderers' indices offset
					if (LoadingAdditive && cls == 104) continue;
					if (cls == 157 && d.TryGetProperty("m_Lightmaps", out var lms))
					{
						if (!LoadingAdditive) SceneVisuals.Lightmaps.Clear();
						ctx.lightmapOffset = SceneVisuals.Lightmaps.Count;
						foreach (var lm in lms.EnumerateArray()) SceneVisuals.Lightmaps.Add(Ref(lm.GetProperty("m_Lightmap"), typeof(Texture2D), ctx) as Texture2D);
					}
					if (cls == 104) SceneEnvironment.Apply(d, (r, tt) => Ref(r, tt, ctx));
				}
			}
			var roots = ctx.created.Values.OfType<GameObject>().Where(g => g.transform.m_Parent == null).ToList();
			// 4) bring to life (scene): Godot side + Awake/OnEnable in Unity order
			if (!asPrefab)
			{
				SceneVisuals.Bind(jsonRel, roots);
				foreach (var (comp, _) in ctx.pending) UnityRuntime.ComponentReady(comp);
				foreach (var (comp, _) in ctx.pending) if (comp is MonoBehaviour mb && mb.gameObject.activeInHierarchy) UnityRuntime.AwakeAndEnable(mb);
			}
			else SceneVisuals.RegisterPrefab(jsonRel, roots);
			return roots;
		}

		static readonly Dictionary<int, Type> s_Builtin = new()
		{
			[20] = typeof(Camera), [23] = typeof(MeshRenderer), [33] = typeof(MeshFilter), [54] = typeof(Rigidbody), [64] = typeof(MeshCollider),
			[65] = typeof(BoxCollider), [81] = typeof(AudioListener), [82] = typeof(AudioSource), [92] = typeof(GUILayer), [108] = typeof(Light),
			[111] = typeof(Animation), [120] = typeof(LineRenderer), [124] = typeof(Behaviour), [135] = typeof(SphereCollider), [136] = typeof(CapsuleCollider),
			[137] = typeof(SkinnedMeshRenderer), [143] = typeof(CharacterController), [144] = typeof(CharacterJoint), [145] = typeof(SpringJoint), [146] = typeof(WheelCollider),
			[153] = typeof(ConstantForce), [154] = typeof(TerrainCollider), [119] = typeof(Projector), [114] = null, [124] = typeof(FlareLayer),
			[198] = typeof(ParticleSystem), [199] = typeof(ParticleSystemRenderer), [205] = typeof(LODGroup), [218] = typeof(Terrain), [96] = typeof(TrailRenderer),
			[15] = typeof(ParticleEmitter), [12] = typeof(ParticleAnimator), [26] = typeof(ParticleRenderer), [45] = typeof(Skybox), [87] = typeof(MeshRenderer),
			[132] = typeof(GUIText), [148] = typeof(NetworkView), [95] = typeof(Animator), [131] = typeof(GUITexture), [138] = typeof(FixedJoint), [59] = typeof(HingeJoint), [167] = typeof(AudioReverbZone), [164] = typeof(AudioReverbFilter), [169] = typeof(AudioLowPassFilter), [182] = typeof(WindZone),
		};
		static Type ComponentType(int cls, JsonElement data)
		{
			if (cls == 114)
			{
				var sg = data.TryGetProperty("m_Script", out var s) ? Str(s, "guid") : null;
				var ie = IndexEntry(sg);
				if (ie == null) { if (data.TryGetProperty("m_TerrainData", out _)) return typeof(Terrain); return null; } // builtin 114 (terrain in 3.x)
				var name = Str(ie.Value, "script"); var ns = Str(ie.Value, "namespace");
				var t = UnityRuntime.ResolveType(string.IsNullOrEmpty(ns) ? name : ns + "." + name) ?? UnityRuntime.ResolveType(name);
				if (t == null) Debug.LogWarning($"script type not found: {name}");
				return t;
			}
			return s_Builtin.TryGetValue(cls, out var bt) ? bt : null;
		}

		static void ReadTransform(Transform t, JsonElement d, Ctx ctx)
		{
			t.m_LocalPosition = V3(d.GetProperty("m_LocalPosition"));
			t.m_LocalRotation = Q(d.GetProperty("m_LocalRotation"));
			t.m_LocalScale = V3(d.GetProperty("m_LocalScale"));
			t.m_Children.Clear();
			foreach (var c in d.GetProperty("m_Children").EnumerateArray())
				if (ctx.created.TryGetValue(c.GetProperty("fileID").GetRawText(), out var ct) && ct is Transform child) { child.m_Parent = t; t.m_Children.Add(child); }
		}

		// ------------------------------------------------------------ built-in component data
		static void ReadComponent(Component c, JsonElement d, Ctx ctx)
		{
			bool En(string k = "m_Enabled") => !d.TryGetProperty(k, out var e) || e.ValueKind != JsonValueKind.Number || AsInt(e) != 0;
			switch (c)
			{
				case MonoBehaviour mb:
					mb.m_Enabled = En();
					ReadFields(mb, d, ctx);
					return;
				case LODGroup lg:
				{
					lg.m_Size = F(d, "m_Size");
					if (d.TryGetProperty("m_LocalReferencePoint", out var lrp)) lg.m_LocalReference = V3(lrp);
					if (d.TryGetProperty("m_LODs", out var lods) && lods.ValueKind == JsonValueKind.Array)
						foreach (var lv in lods.EnumerateArray())
						{
							var lodRs = lv.TryGetProperty("renderers", out var rr) && rr.ValueKind == JsonValueKind.Array
								? rr.EnumerateArray().Select(x => Ref(x.GetProperty("renderer"), typeof(Renderer), ctx) as Renderer).Where(x => x != null).ToArray() : Array.Empty<Renderer>();
							lg.m_Lods.Add((F(lv, "screenRelativeHeight"), lodRs));
						}
					lg.enabled = !d.TryGetProperty("m_Enabled", out var lge) || AsInt(lge) != 0;
					return;
				}
				case Renderer r:
					r.m_Enabled = En();
					if (r is ParticleSystemRenderer psr) { psr.LoadData(d); if (d.TryGetProperty("m_Mesh", out var pmesh)) psr.m_Mesh = Ref(pmesh, typeof(Mesh), ctx) as Mesh; }
					if (d.TryGetProperty("m_Materials", out var mats)) r.m_Materials = mats.EnumerateArray().Select(m => Ref(m, typeof(Material), ctx) as Material).ToArray();
					// static batching: m_SubsetIndices = packed little-endian uint32 submesh indices of the combined mesh
					if (d.TryGetProperty("m_SubsetIndices", out var sub) && sub.ValueKind == JsonValueKind.String && sub.GetString() is string hx && hx.Length >= 8)
					{
						var subl = new List<int>();
						for (int q = 0; q + 8 <= hx.Length; q += 8)
							subl.Add(System.Convert.ToInt32(hx.Substring(q + 6, 2) + hx.Substring(q + 4, 2) + hx.Substring(q + 2, 2) + hx.Substring(q, 2), 16));
						r.m_SubsetIndices = subl.ToArray();
					}
					if (d.TryGetProperty("m_LightmapIndex", out var li)) { int lix = AsInt(li); r.lightmapIndex = lix >= 0 && lix < 254 ? lix + ctx.lightmapOffset : lix; }
					if (d.TryGetProperty("m_LightmapTilingOffset", out var lt)) r.lightmapTilingOffset = V4(lt);
					if (d.TryGetProperty("m_CastShadows", out var cs)) r.castShadows = AsInt(cs) != 0;
					if (d.TryGetProperty("m_ReceiveShadows", out var rs)) r.receiveShadows = AsInt(rs) != 0;
					if (r is SkinnedMeshRenderer smr)
					{
						smr.sharedMesh = Ref(d.GetProperty("m_Mesh"), typeof(Mesh), ctx) as Mesh;
						smr.bones = d.GetProperty("m_Bones").EnumerateArray().Select(b => Ref(b, typeof(Transform), ctx) as Transform).ToArray();
						if (d.TryGetProperty("m_RootBone", out var rb)) smr.rootBone = Ref(rb, typeof(Transform), ctx) as Transform;
						if (d.TryGetProperty("m_UpdateWhenOffscreen", out var uo)) smr.updateWhenOffscreen = AsInt(uo) != 0;
						if (d.TryGetProperty("m_AABB", out var box) && box.TryGetProperty("m_Center", out _))
							smr.localBounds = new Bounds(V3(box.GetProperty("m_Center")), V3(box.GetProperty("m_Extent")) * 2f);
						if (d.TryGetProperty("m_Quality", out var sq)) smr.quality = (SkinQuality)AsInt(sq);
					}
					return;
				case MeshFilter mf: mf.sharedMesh = Ref(d.GetProperty("m_Mesh"), typeof(Mesh), ctx) as Mesh; return;
				case BoxCollider bc: ColliderCommon(bc, d, ctx); bc.center = V3(d.GetProperty("m_Center")); bc.size = V3(d.GetProperty("m_Size")); return;
				case SphereCollider sc: ColliderCommon(sc, d, ctx); sc.center = V3(d.GetProperty("m_Center")); sc.radius = F(d, "m_Radius"); return;
				case CapsuleCollider cc: ColliderCommon(cc, d, ctx); cc.center = V3(d.GetProperty("m_Center")); cc.radius = F(d, "m_Radius"); cc.height = F(d, "m_Height"); cc.direction = I(d, "m_Direction"); return;
				case MeshCollider mc: ColliderCommon(mc, d, ctx); mc.convex = I(d, "m_Convex") != 0; mc.sharedMesh = Ref(d.GetProperty("m_Mesh"), typeof(Mesh), ctx) as Mesh; return;
				case CharacterController ch:
					ColliderCommon(ch, d, ctx); ch.height = F(d, "m_Height"); ch.radius = F(d, "m_Radius"); ch.slopeLimit = F(d, "m_SlopeLimit"); ch.stepOffset = F(d, "m_StepOffset"); ch.skinWidth = F(d, "m_SkinWidth"); ch.minMoveDistance = F(d, "m_MinMoveDistance"); ch.center = V3(d.GetProperty("m_Center")); return;
				case TerrainCollider tc: ColliderCommon(tc, d, ctx); tc.terrainData = Ref(d.GetProperty("m_TerrainData"), typeof(TerrainData), ctx) as TerrainData; return;
				case Rigidbody rb2:
					rb2.mass = F(d, "m_Mass"); rb2.drag = F(d, "m_Drag"); rb2.angularDrag = F(d, "m_AngularDrag"); rb2.useGravity = I(d, "m_UseGravity") != 0; rb2.isKinematic = I(d, "m_IsKinematic") != 0;
					rb2.constraints = (RigidbodyConstraints)I(d, "m_Constraints"); rb2.interpolation = (RigidbodyInterpolation)I(d, "m_Interpolate");
					if (d.TryGetProperty("m_CollisionDetection", out var cd)) rb2.collisionDetectionMode = (CollisionDetectionMode)AsInt(cd);
					return;
				case Light lg:
					lg.m_Enabled = En(); lg.type = (LightType)I(d, "m_Type"); lg.color = C(d.GetProperty("m_Color")); lg.intensity = F(d, "m_Intensity"); lg.range = F(d, "m_Range"); lg.spotAngle = F(d, "m_SpotAngle");
					lg.cullingMask = d.TryGetProperty("m_CullingMask", out var cm) ? AsInt(cm.GetProperty("m_Bits")) : -1;
					if (d.TryGetProperty("m_Shadows", out var sh)) { lg.shadows = (LightShadows)I(sh, "m_Type"); lg.shadowStrength = F(sh, "m_Strength"); lg.shadowBias = F(sh, "m_Bias"); lg.m_ShadowResolution = I(sh, "m_Resolution"); }
					lg.m_Lightmapping = I(d, "m_Lightmapping");
					if (d.TryGetProperty("m_RenderMode", out var rm)) lg.renderMode = (LightRenderMode)AsInt(rm);
					if (d.TryGetProperty("m_Cookie", out var ck)) lg.cookie = Ref(ck, typeof(Texture), ctx) as Texture;
					if (d.TryGetProperty("m_Flare", out var fl)) lg.flare = Ref(fl, typeof(Flare), ctx) as Flare;
					lg.m_AreaSize = d.TryGetProperty("m_AreaSize", out var ar) ? new Vector2(F(ar, "x"), F(ar, "y")) : new Vector2(1f, 1f);
					lg.m_CookieSize = d.TryGetProperty("m_CookieSize", out var csz) ? F(d, "m_CookieSize") : 10f;
					return;
				case Camera cam:
					cam.m_Enabled = En(); cam.clearFlags = (CameraClearFlags)I(d, "m_ClearFlags"); cam.backgroundColor = C(d.GetProperty("m_BackGroundColor"));
					var nr = d.GetProperty("m_NormalizedViewPortRect"); cam.rect = new Rect(F(nr, "x"), F(nr, "y"), F(nr, "width"), F(nr, "height"));
					cam.nearClipPlane = F(d, "near clip plane"); cam.farClipPlane = F(d, "far clip plane"); cam.fieldOfView = F(d, "field of view"); cam.orthographic = I(d, "orthographic") != 0; cam.orthographicSize = F(d, "orthographic size"); cam.depth = F(d, "m_Depth");
					cam.cullingMask = AsInt(d.GetProperty("m_CullingMask").GetProperty("m_Bits")); cam.targetTexture = Ref(d.GetProperty("m_TargetTexture"), typeof(RenderTexture), ctx) as RenderTexture;
					cam.hdr = d.TryGetProperty("m_HDR", out var hd) && AsInt(hd) != 0;
					cam.renderingPath = d.TryGetProperty("m_RenderingPath", out var rp) ? (RenderingPath)AsInt(rp) : RenderingPath.UsePlayerSettings;
					return;
				case AudioSource au:
					au.m_Enabled = En(); au.clip = Ref(d.GetProperty("m_audioClip"), typeof(AudioClip), ctx) as AudioClip; au.playOnAwake = I(d, "m_PlayOnAwake") != 0; au.volume = F(d, "m_Volume"); au.pitch = F(d, "m_Pitch");
					au.loop = I(d, "Loop") != 0; au.mute = I(d, "Mute") != 0; au.priority = I(d, "Priority"); au.dopplerLevel = F(d, "DopplerLevel"); au.minDistance = F(d, "MinDistance"); au.maxDistance = F(d, "MaxDistance");
					au.panLevel = d.TryGetProperty("panLevelCustomCurve", out var pc) ? (float)pc.GetProperty("m_Curve")[0].GetProperty("value").GetDouble() : 1f;
					au.rolloffMode = (AudioRolloffMode)I(d, "rolloffMode"); au.pan = F(d, "Pan2D"); au.bypassEffects = I(d, "BypassEffects") != 0;
					if (d.TryGetProperty("rolloffCustomCurve", out var rcc)) au.m_RolloffCurve = Curve(rcc);
					return;
				case AudioReverbZone rz:
					rz.m_Enabled = En();
					rz.reverbPreset = (AudioReverbPreset)I(d, "m_ReverbPreset");
					rz.minDistance = F(d, "m_MinDistance"); rz.maxDistance = F(d, "m_MaxDistance");
					rz.room = F(d, "m_Room"); rz.roomHF = F(d, "m_RoomHF"); rz.roomLF = F(d, "m_RoomLF");
					rz.decayTime = F(d, "m_DecayTime"); rz.decayHFRatio = F(d, "m_DecayHFRatio");
					rz.reflections = F(d, "m_Reflections"); rz.reflectionsDelay = F(d, "m_ReflectionsDelay");
					rz.reverb = F(d, "m_Reverb"); rz.reverbDelay = F(d, "m_ReverbDelay");
					rz.hfReference = F(d, "m_HFReference"); rz.lfReference = F(d, "m_LFReference");
					rz.diffusion = F(d, "m_Diffusion"); rz.density = F(d, "m_Density"); rz.roomRolloffFactor = F(d, "m_RoomRolloffFactor");
					return;
				case Joint jt:
					if (d.TryGetProperty("m_ConnectedBody", out var cb)) jt.connectedBody = Ref(cb, typeof(Rigidbody), ctx) as Rigidbody;
					if (d.TryGetProperty("m_Anchor", out var jat)) jt.anchor = V3(jat);
					if (d.TryGetProperty("m_Axis", out var jax)) jt.axis = V3(jax);
					if (d.TryGetProperty("m_EnableCollision", out var ec)) jt.enableCollision = AsInt(ec) != 0;
					if (d.TryGetProperty("m_BreakForce", out var bf) && bf.ValueKind == JsonValueKind.Number) jt.breakForce = F(d, "m_BreakForce");
					if (d.TryGetProperty("m_BreakTorque", out var bt) && bt.ValueKind == JsonValueKind.Number) jt.breakTorque = F(d, "m_BreakTorque");
					if (jt is CharacterJoint cj)
					{
						if (d.TryGetProperty("m_SwingAxis", out var jsa)) cj.swingAxis = V3(jsa);
						cj.lowTwistLimit = d.TryGetProperty("m_LowTwistLimit", out var jlt) ? F(jlt, "limit") : cj.lowTwistLimit;
						cj.highTwistLimit = d.TryGetProperty("m_HighTwistLimit", out var jht) ? F(jht, "limit") : cj.highTwistLimit;
						cj.swing1Limit = d.TryGetProperty("m_Swing1Limit", out var js1) ? F(js1, "limit") : cj.swing1Limit;
						cj.swing2Limit = d.TryGetProperty("m_Swing2Limit", out var js2) ? F(js2, "limit") : cj.swing2Limit;
					}
					return;
				case Projector pj:
					pj.m_Enabled = En();
					pj.nearClipPlane = F(d, "m_NearClipPlane"); pj.farClipPlane = F(d, "m_FarClipPlane");
					pj.fieldOfView = F(d, "m_FieldOfView"); pj.aspectRatio = F(d, "m_AspectRatio");
					pj.orthographic = I(d, "m_Orthographic") != 0; pj.orthographicSize = F(d, "m_OrthographicSize");
					pj.ignoreLayers = d.TryGetProperty("m_IgnoreLayers", out var il) && il.TryGetProperty("m_Bits", out var ib) ? AsInt(ib) : 0;
					pj.material = Ref(d.GetProperty("m_Material"), typeof(Material), ctx) as Material;
					return;
				case Animation an:					an.m_Enabled = En(); an.playAutomatically = I(d, "m_PlayAutomatically") != 0; an.animatePhysics = I(d, "m_AnimatePhysics") != 0; an.wrapMode = (WrapMode)I(d, "m_WrapMode");
					an.cullingType = (AnimationCullingType)I(d, "m_CullingType");
					an.m_DefaultClip = Ref(d.GetProperty("m_Animation"), typeof(AnimationClip), ctx) as AnimationClip;
					foreach (var ce in d.GetProperty("m_Animations").EnumerateArray()) { var clip = Ref(ce, typeof(AnimationClip), ctx) as AnimationClip; if (clip != null) an.AddClip(clip, clip.name); }
					return;
				case Terrain te: te.terrainData = Ref(d.GetProperty("m_TerrainData"), typeof(TerrainData), ctx) as TerrainData; te.castShadows = I(d, "m_CastShadows") != 0; te.detailObjectDistance = d.TryGetProperty("m_DetailObjectDistance", out _) ? F(d, "m_DetailObjectDistance") : 80f; te.detailObjectDensity = d.TryGetProperty("m_DetailObjectDensity", out _) ? F(d, "m_DetailObjectDensity") : 1f; te.drawTreesAndFoliage = I(d, "m_DrawTreesAndFoliage", 1) != 0; if (d.TryGetProperty("m_LightmapIndex", out var tli)) { int tl = AsInt(tli); te.lightmapIndex = tl >= 0 && tl < 254 ? tl + ctx.lightmapOffset : tl; } return;
				case NetworkView nv:
					nv.m_Enabled = En();
					nv.stateSynchronization = (NetworkStateSynchronization)I(d, "m_StateSynchronization");
					nv.observed = Ref(d.GetProperty("m_Observed"), typeof(Component), ctx) as Component;
					if (d.TryGetProperty("m_ViewID", out var vid)) nv.viewID = new NetworkViewID { id = I(vid, "m_ID"), ownerIndex = 0, scene = I(vid, "m_Type") == 1 };   // m_Type 1 = scene view (server-owned)
					return;
				case Behaviour bh: bh.m_Enabled = En(); return;
				case ParticleSystem ps: ps.LoadData(d); return;
			}
		}
		static void ColliderCommon(Collider c, JsonElement d, Ctx ctx)
		{
			c.SetFlags(I(d, "m_Enabled") != 0, I(d, "m_IsTrigger") != 0);
			if (d.TryGetProperty("m_Material", out var m)) c.sharedMaterial = Ref(m, typeof(PhysicMaterial), ctx) as PhysicMaterial;
		}

		// ------------------------------------------------------------ MonoBehaviour fields (Unity serialization rules)
		static readonly Dictionary<Type, FieldInfo[]> s_Ser = new();
		static FieldInfo[] SerializedFields(Type t)
		{
			if (s_Ser.TryGetValue(t, out var r)) return r;
			var list = new List<FieldInfo>();
			for (var x = t; x != null && x != typeof(MonoBehaviour) && x != typeof(Object) && x != typeof(object); x = x.BaseType)
				foreach (var f in x.GetFields(BF | BindingFlags.DeclaredOnly))
				{
					if (f.IsStatic || f.IsInitOnly || f.IsLiteral || f.IsNotSerialized) continue;
					if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null) continue;
					list.Add(f);
				}
			return s_Ser[t] = list.ToArray();
		}
		static void ReadFields(object target, JsonElement d, Ctx ctx)
		{
			foreach (var f in SerializedFields(target.GetType()))
			{
				if (!d.TryGetProperty(f.Name, out var v)) continue;
				try { f.SetValue(target, Convert(v, f.FieldType, ctx, f.GetValue(target))); }
				catch (Exception ex) { Debug.LogWarning($"field {target.GetType().Name}.{f.Name}: {ex.Message}"); }
			}
		}
		static object Convert(JsonElement v, Type t, Ctx ctx, object existing = null)
		{
			if (t == typeof(string)) return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Null ? "" : v.GetRawText();
			if (t == typeof(bool)) return Num(v) != 0;
			if (t.IsEnum) return Enum.ToObject(t, (long)Num(v));
			if (t == typeof(int)) return unchecked((int)(long)Num(v));
			if (t == typeof(float)) return (float)Num(v);
			if (t == typeof(double)) return Num(v);
			if (t == typeof(long)) return (long)Num(v);
			if (t == typeof(uint)) return unchecked((uint)(long)Num(v));
			if (t == typeof(short)) return (short)Num(v);
			if (t == typeof(byte)) return (byte)Num(v);
			if (t == typeof(char)) return (char)(int)Num(v);
			if (t == typeof(Vector2)) return new Vector2(F(v, "x"), F(v, "y"));
			if (t == typeof(Vector3)) return V3(v);
			if (t == typeof(Vector4)) return V4(v);
			if (t == typeof(Quaternion)) return Q(v);
			if (t == typeof(Color)) return C(v);
			if (t == typeof(Color32)) { if (v.TryGetProperty("rgba", out var rgba)) { uint u = (uint)Num(rgba); return new Color32((byte)(u & 255), (byte)(u >> 8 & 255), (byte)(u >> 16 & 255), (byte)(u >> 24 & 255)); } return (Color32)C(v); }
			if (t == typeof(Rect)) return new Rect(F(v, "x"), F(v, "y"), F(v, "width"), F(v, "height"));
			if (t == typeof(LayerMask)) return (LayerMask)(int)Num(v.GetProperty("m_Bits"));
			if (t == typeof(AnimationCurve)) return Curve(v);
			if (t == typeof(GUIStyle)) return Style(v, ctx);
			if (t == typeof(RectOffset)) return new RectOffset(I(v, "m_Left"), I(v, "m_Right"), I(v, "m_Top"), I(v, "m_Bottom"));
			if (typeof(Object).IsAssignableFrom(t)) return Ref(v, t, ctx);
			if (t.IsArray)
			{
				var et = t.GetElementType();
				if (v.ValueKind == JsonValueKind.String && (et == typeof(byte) || et == typeof(int) || et == typeof(float))) return HexArray(v.GetString(), et);
				if (v.ValueKind != JsonValueKind.Array) return Array.CreateInstance(et, 0);
				var arr = Array.CreateInstance(et, v.GetArrayLength()); int i = 0;
				foreach (var e in v.EnumerateArray()) arr.SetValue(Convert(e, et, ctx), i++);
				return arr;
			}
			if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
			{
				var et = t.GetGenericArguments()[0]; var l = (IList)Activator.CreateInstance(t);
				if (v.ValueKind == JsonValueKind.Array) foreach (var e in v.EnumerateArray()) l.Add(Convert(e, et, ctx));
				return l;
			}
			// [Serializable] class/struct: nested fields
			if (v.ValueKind == JsonValueKind.Object)
			{
				object o = existing ?? (t.IsValueType ? Activator.CreateInstance(t) : (t.GetConstructor(BF, null, Type.EmptyTypes, null)?.Invoke(null) ?? System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t)));
				ReadFields(o, v, ctx);
				return o;
			}
			return existing;
		}
		static Array HexArray(string hex, Type et)
		{
			int size = et == typeof(byte) ? 1 : 4; int n = hex.Length / 2 / size; var a = Array.CreateInstance(et, n);
			for (int i = 0; i < n; i++)
			{
				byte[] b = new byte[size]; for (int k = 0; k < size; k++) b[k] = byte.Parse(hex.Substring((i * size + k) * 2, 2), NumberStyles.HexNumber);
				a.SetValue(et == typeof(byte) ? b[0] : et == typeof(int) ? BitConverter.ToInt32(b, 0) : (object)BitConverter.ToSingle(b, 0), i);
			}
			return a;
		}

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
		static readonly Dictionary<string, string> s_BuiltinMeshes = new() { ["10202"] = "Cube", ["10206"] = "Cylinder", ["10207"] = "Sphere", ["10208"] = "Capsule", ["10209"] = "Plane" };
		static Object Ref(JsonElement r, Type t, Ctx ctx)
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
		static Object LoadEmbedded(Ctx ctx, string fid, JsonElement e, Type t)
		{
			string key = ctx.file + "#" + fid;
			if (s_AssetCache.TryGetValue(key, out var cached)) return cached;
			var o = BuildAsset(e, t, ctx.file, ctx);
			s_AssetCache[key] = o; return o;
		}
		/// External asset by GUID (textures, audio, materials, meshes, clips, prefabs, skins, scriptable objects...)
		public static Object Asset(string guid, string fileID, Type t)
		{
			Init();
			string key = guid + ":" + fileID;
			if (s_AssetCache.TryGetValue(key, out var c)) return Coerce(c, t) ?? c;
			// Unity's built-in meshes ("unity default resources"): the original's own primitives, exported by AssetRipper
			// from the base game (AssetRipper_Export/PrimaryContent/Assets/Mesh -> assets/builtin)
			if (guid == "0000000000000000e000000000000000" && s_BuiltinMeshes.TryGetValue(fileID, out var bm))
				return s_AssetCache[key] = SceneVisuals.LoadMesh("builtin/" + bm + ".glb", bm);
			var ie = IndexEntry(guid);
			if (ie == null) return null;
			var e = ie.Value; Object o = null;
			switch (Str(e, "kind"))
			{
				case "texture":
				{
					var res = Str(e, "res"); var path = Str(e, "path");
					if (res == null) { Debug.LogWarning("texture not in project: " + path); break; }
					if (e.TryGetProperty("import", out var imp0) && Str(imp0, "textureType") == "5")   // TextureImporter type 5 = Cubemap
					{
						var strip = G.GD.Load<G.Texture2D>(res).GetImage();
						if (strip != null && strip.GetHeight() == strip.GetWidth() * 6) { o = Cubemap.FromStrip(strip, System.IO.Path.GetFileNameWithoutExtension(path)); break; }
					}
					var tex = new Texture2D(UnityMipChain(res) ?? G.GD.Load<G.Texture2D>(res), System.IO.Path.GetFileNameWithoutExtension(path));
					if (e.TryGetProperty("import", out var imp)) { if (Str(imp, "wrapMode") == "1") tex.wrapMode = TextureWrapMode.Clamp; if (int.TryParse(Str(imp, "filterMode"), out int fm)) tex.filterMode = (FilterMode)fm; }
					o = tex; break;
				}
				case "audio": { var res = Str(e, "res"); if (res != null) o = new AudioClip(G.GD.Load<G.AudioStream>(res), System.IO.Path.GetFileNameWithoutExtension(Str(e, "path"))); break; }
				case "font": { var res = Str(e, "res"); if (res != null) o = new Font { m_Godot = G.GD.Load<G.FontFile>(res), name = System.IO.Path.GetFileNameWithoutExtension(Str(e, "path")) }; break; }
				case "mesh": o = SceneVisuals.LoadMesh(Str(e, "glb"), System.IO.Path.GetFileNameWithoutExtension(Str(e, "path"))); break;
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
					o = BuildAsset(objs[fid], t, json, ctx);
					break;
				}
			}
			s_AssetCache[key] = o;
			return o == null ? null : (Coerce(o, t) ?? o);
		}
		static readonly HashSet<string> s_WarnOnce = new();
		static bool WarnOnce(string k) => s_WarnOnce.Add(k);
		static Object BuildAsset(JsonElement e, Type t, string file, Ctx ctx)
		{
			int cls = AsInt(e.GetProperty("class")); var d = e.GetProperty("data");
			switch (cls)
			{
				case 21: return BuildMaterial(d, ctx);
				case 185:   // ProceduralMaterial (Substance): the baked textures are generated at runtime by the Substance engine, which
				            // does not exist here. The material itself is a normal material with a shader and properties, so it loads
				            // as one; its ProceduralTexture inputs come back empty (see case 186).
					if (WarnOnce("substance:" + (Str(d, "m_Name") ?? "")))
						Debug.LogWarning($"[assets] ProceduralMaterial '{Str(d, "m_Name")}' has no baked Substance textures (the export's ProceduralTexture assets have no m_BakedData); it renders with its other properties");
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
				case 28: return BuildRawTexture(d);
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
					if (ty == null && d.TryGetProperty("m_box", out _)) ty = typeof(GUISkin);  // GUISkin is a builtin 114 asset
					if (ty == typeof(GUISkin)) return BuildSkin(d, ctx);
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
				using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString("res://data/unity/builtin_shaders.json"));
				foreach (var p in doc.RootElement.EnumerateObject()) s_BuiltinShaders[p.Name] = p.Value.GetProperty("name").GetString();
			}
			return s_BuiltinShaders.TryGetValue(fileID, out var n) ? n : "builtin:" + fileID;
		}
		internal static bool LoadingAdditive;   // set by LevelLoader around LoadLevelAdditive
		static Material BuildMaterial(JsonElement d, Ctx ctx)
		{
			var sref = d.GetProperty("m_Shader");
			Shader shader = Str(sref, "guid") is string sg && IndexEntry(sg) is JsonElement se ? Shader.Find(Str(se, "name")) : Shader.Find(BuiltinShaderName(sref.GetProperty("fileID").GetRawText()));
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
		static IEnumerable<(string, JsonElement)> Entries(JsonElement e)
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
		static TerrainData BuildTerrainData(JsonElement d)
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
				var V2 = (JsonElement v) => new Vector2(F(v, "x"), F(v, "y"));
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
		/// Rows stay bottom-up as Unity stores them (shaders sample these with Unity's V).
		static Texture2D BuildRawTexture(JsonElement d)
		{
			int w = I(d, "m_Width"), h = I(d, "m_Height"), fmt = I(d, "m_TextureFormat");
			string hex = Str(d, "_typelessdata") ?? "";
			int bpp = fmt switch { 5 => 4, 4 => 4, 3 => 3, 1 => 1, _ => 0 };   // ARGB32, RGBA32, RGB24, Alpha8
			if (bpp == 0 || hex.Length < w * h * bpp * 2) { Debug.LogWarning($"raw texture format {fmt} not decoded: {Str(d, "m_Name")}"); return null; }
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
			return new Texture2D(G.ImageTexture.CreateFromImage(img), Str(d, "m_Name") ?? "") { m_Image = img };
		}
		static GUISkin BuildSkin(JsonElement d, Ctx ctx)
		{
			var s = new GUISkin { name = Str(d, "m_Name") ?? "" };
			s.font = Ref(d.GetProperty("m_Font"), typeof(Font), ctx) as Font;
			GUIStyle St(string k) => d.TryGetProperty(k, out var v) ? Style(v, ctx) : new GUIStyle();
			s.box = St("m_box"); s.button = St("m_button"); s.toggle = St("m_toggle"); s.label = St("m_label"); s.textField = St("m_textField"); s.textArea = St("m_textArea");
			s.window = St("m_window"); s.horizontalSlider = St("m_horizontalSlider"); s.horizontalSliderThumb = St("m_horizontalSliderThumb"); s.verticalSlider = St("m_verticalSlider");
			s.verticalSliderThumb = St("m_verticalSliderThumb"); s.horizontalScrollbar = St("m_horizontalScrollbar"); s.horizontalScrollbarThumb = St("m_horizontalScrollbarThumb");
			s.horizontalScrollbarLeftButton = St("m_horizontalScrollbarLeftButton"); s.horizontalScrollbarRightButton = St("m_horizontalScrollbarRightButton");
			s.verticalScrollbar = St("m_verticalScrollbar"); s.verticalScrollbarThumb = St("m_verticalScrollbarThumb"); s.verticalScrollbarUpButton = St("m_verticalScrollbarUpButton");
			s.verticalScrollbarDownButton = St("m_verticalScrollbarDownButton"); s.scrollView = St("m_ScrollView");
			if (d.TryGetProperty("m_CustomStyles", out var cs) && cs.ValueKind == JsonValueKind.Array) s.customStyles = cs.EnumerateArray().Select(x => Style(x, ctx)).ToArray();
			return s;
		}
		static GUIStyle Style(JsonElement v, Ctx ctx)
		{
			var s = new GUIStyle();
			if (v.ValueKind != JsonValueKind.Object) return s;
			s.name = Str(v, "m_Name") ?? "";
			GUIStyleState St(string k) { var st = new GUIStyleState(); if (v.TryGetProperty(k, out var x)) { st.background = Ref(x.GetProperty("m_Background"), typeof(Texture2D), ctx) as Texture2D; st.textColor = C(x.GetProperty("m_TextColor")); } return st; }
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
		static AnimationCurve Curve(JsonElement v)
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
			var d = Parse(Root + json);
			var clip = new AnimationClip { name = Str(d, "name") ?? "", wrapMode = (WrapMode)I(d, "wrapMode"), frameRate = F(d, "sampleRate") };
			void Add(string key, int kind, int n)
			{
				foreach (var c in d.GetProperty(key).EnumerateArray())
				{
					var curves = new AnimationCurve[n]; var keys = c.GetProperty("keys");
					for (int comp = 0; comp < n; comp++)
					{
						var ks = keys.EnumerateArray().Select(k => new Keyframe((float)k[0].GetDouble(), (float)Num(k[1 + comp]), (float)Num(k[1 + n + comp]), (float)Num(k[1 + 2 * n + comp]))).ToArray();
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

		// ------------------------------------------------------------ scalars
		static double Num(JsonElement v) => v.ValueKind switch
		{
			JsonValueKind.Number => v.GetDouble(),
			JsonValueKind.String => double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : v.GetString() switch { "inf" or "Infinity" => double.PositiveInfinity, "-inf" or "-Infinity" => double.NegativeInfinity, _ => 0 },
			JsonValueKind.True => 1, _ => 0
		};
		static float F(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? (float)Num(v) : 0f;
		static int I(JsonElement e, string k, int def = 0) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? unchecked((int)(long)Num(v)) : def;
		static int AsInt(JsonElement v) => unchecked((int)(long)Num(v));
		static Vector3 V3(JsonElement e) => new Vector3(F(e, "x"), F(e, "y"), F(e, "z"));
		static Vector4 V4(JsonElement e) => new Vector4(F(e, "x"), F(e, "y"), F(e, "z"), F(e, "w"));
		static Quaternion Q(JsonElement e) => new Quaternion(F(e, "x"), F(e, "y"), F(e, "z"), F(e, "w"));
		static Color C(JsonElement e) => new Color(F(e, "r"), F(e, "g"), F(e, "b"), F(e, "a"));
	}
}
