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
		// ------------------------------------------------------------ built-in component data
		static void ReadComponent(Component c, JVal d, Ctx ctx)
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
					if (d.TryGetProperty("m_LocalReferencePoint", out var lrp)) lg.m_LocalReference = CW.Port.UnitySpace.Point(V3(lrp));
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
							smr.localBounds = new Bounds(CW.Port.UnitySpace.Point(V3(box.GetProperty("m_Center"))), V3(box.GetProperty("m_Extent")) * 2f);
						if (d.TryGetProperty("m_Quality", out var sq)) smr.quality = (SkinQuality)AsInt(sq);
					}
					return;
				case MeshFilter mf: mf.sharedMesh = Ref(d.GetProperty("m_Mesh"), typeof(Mesh), ctx) as Mesh; return;
				case BoxCollider bc: ColliderCommon(bc, d, ctx); bc.center = CW.Port.UnitySpace.Point(V3(d.GetProperty("m_Center"))); bc.size = V3(d.GetProperty("m_Size")); return;
				case SphereCollider sc: ColliderCommon(sc, d, ctx); sc.center = CW.Port.UnitySpace.Point(V3(d.GetProperty("m_Center"))); sc.radius = F(d, "m_Radius"); return;
				case CapsuleCollider cc: ColliderCommon(cc, d, ctx); cc.center = CW.Port.UnitySpace.Point(V3(d.GetProperty("m_Center"))); cc.radius = F(d, "m_Radius"); cc.height = F(d, "m_Height"); cc.direction = I(d, "m_Direction"); return;
				case MeshCollider mc: ColliderCommon(mc, d, ctx); mc.convex = I(d, "m_Convex") != 0; mc.sharedMesh = Ref(d.GetProperty("m_Mesh"), typeof(Mesh), ctx) as Mesh; return;
				case CharacterController ch:
					ColliderCommon(ch, d, ctx); ch.height = F(d, "m_Height"); ch.radius = F(d, "m_Radius"); ch.slopeLimit = F(d, "m_SlopeLimit"); ch.stepOffset = F(d, "m_StepOffset"); ch.skinWidth = F(d, "m_SkinWidth"); ch.minMoveDistance = F(d, "m_MinMoveDistance"); ch.center = CW.Port.UnitySpace.Point(V3(d.GetProperty("m_Center"))); return;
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
					if (d.TryGetProperty("m_Anchor", out var jat)) jt.anchor = CW.Port.UnitySpace.Point(V3(jat));
					if (d.TryGetProperty("m_Axis", out var jax)) jt.axis = CW.Port.UnitySpace.Point(V3(jax));   // rotation axis: S axis (the angle sense flips with it)
					if (d.TryGetProperty("m_EnableCollision", out var ec)) jt.enableCollision = AsInt(ec) != 0;
					if (d.TryGetProperty("m_BreakForce", out var bf) && bf.ValueKind == JsonValueKind.Number) jt.breakForce = F(d, "m_BreakForce");
					if (d.TryGetProperty("m_BreakTorque", out var bt) && bt.ValueKind == JsonValueKind.Number) jt.breakTorque = F(d, "m_BreakTorque");
					if (jt is CharacterJoint cj)
					{
						if (d.TryGetProperty("m_SwingAxis", out var jsa)) cj.swingAxis = CW.Port.UnitySpace.Point(V3(jsa));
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
				case CW.Net.NetView nv:
					nv.m_Enabled = En();
					nv.StateSync = (CW.Net.NetSync)I(d, "m_StateSynchronization");
					nv.Observed = Ref(d.GetProperty("m_Observed"), typeof(Component), ctx) as Component;
					if (d.TryGetProperty("m_ViewID", out var vid)) nv.ViewId = CW.Net.GameNet.SceneViewId(I(vid, "m_ID"), I(vid, "m_Type") == 1);   // m_Type 1 = scene view (server-owned)
					return;
				case Behaviour bh: bh.m_Enabled = En(); return;
				case ParticleSystem ps:
					ps.LoadData(d);
					// SubModule: the sub-emitter systems (Unity 4: birth / collision / death, two slots each)
					if (d.TryGetProperty("SubModule", out var sm) && sm.TryGetProperty("enabled", out var sme) && sme.GetDouble() != 0)
					{
						ParticleSystem Sub(string k)
						{
							if (!sm.TryGetProperty(k, out var rj)) return null;
							var sub = Ref(rj, typeof(ParticleSystem), ctx) as ParticleSystem;
							if (sub != null) sub.m_IsSubEmitter = true;
							return sub;
						}
						ps.m_SubBirth = Sub("subEmitterBirth"); ps.m_SubBirth1 = Sub("subEmitterBirth1");
						ps.m_SubCollision = Sub("subEmitterCollision"); ps.m_SubCollision1 = Sub("subEmitterCollision1");
						ps.m_SubDeath = Sub("subEmitterDeath"); ps.m_SubDeath1 = Sub("subEmitterDeath1");
					}
					return;
			}
		}
		static void ColliderCommon(Collider c, JVal d, Ctx ctx)
		{
			c.SetFlags(I(d, "m_Enabled") != 0, I(d, "m_IsTrigger") != 0);
			if (d.TryGetProperty("m_Material", out var m)) c.sharedMaterial = Ref(m, typeof(PhysicMaterial), ctx) as PhysicMaterial;
		}

	}
}
