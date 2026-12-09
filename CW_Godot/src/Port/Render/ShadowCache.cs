using System;
using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// Spot/point shadow maps re-rendered only when they can change (lossless: a skipped face keeps the texture it
	/// rendered last, which is what it would render again). Before, every face rendered every frame (4 spot faces at
	/// 1024^2 + 6 point faces at 512^2: ~21 ms of a ~47 ms GPU frame on a Vega 8).
	///
	/// A face renders when, since its last render:
	/// - its own inputs changed: camera pose/fov/far, the light it serves, the shadow globals it is drawn with (signature);
	/// - a caster in reach changed: every Renderer with the spot/point caster bits (RenderLayers.Apply registers them; no
	///   other node carries those bits) is snapshotted at the end of the frame (world matrix, visible, mesh + its upload
	///   version, materials + their property versions). A changed caster's old and new bounding spheres are tested
	///   against the face's reach (a sphere of radius far around the light: the face camera sees nothing beyond it);
	/// - a caster in reach is animated with no C# trace: skinned meshes, particle/line/trail renderers, shaders that read
	///   TIME (wind): such a face renders every frame, as before;
	/// - Unity shader globals changed (Shader.SetGlobal*), a caster was added or removed in reach, or the face was idle.
	/// The decision is taken at the very end of the frame (Commit, the last step of CWBoot.AfterFrame), so nothing the
	/// frame does after it can be missed.
	///
	/// `CW_SHADOW_CACHE=0`: off (every face every frame). `CW_SHADOW_VERIFY=1`: every face still renders every frame, the
	/// decision is checked: a face that would have been skipped is read back and compared with its previous render
	/// ("[shadow-cache]" in --cw-debug: skipped, verified, mismatched).
	internal static class ShadowCache
	{
		internal static readonly bool Enabled = Environment.GetEnvironmentVariable("CW_SHADOW_CACHE") != "0";
		internal static readonly bool Verify = Environment.GetEnvironmentVariable("CW_SHADOW_VERIFY") == "1";

		// ------------------------------------------------------------------ casters
		sealed class Caster
		{
			internal Renderer r; internal MeshFilter mf; internal bool animated;   // animated: changes with no C# trace
			internal bool casts = true;   // a material draws into the spot/point faces (CW_SHADOW_CASTER); else it discards there
			internal int godotVer;
			internal Matrix4x4 m; internal bool vis; internal Mesh mesh; internal int meshVer; internal int matSig;
			internal G.Vector3 c; internal float rad; internal bool seen;
		}
		static readonly Dictionary<Renderer, Caster> s_Casters = new();
		static readonly List<Renderer> s_Dead = new();
		// spheres (Godot space) that changed this frame, and spheres of casters animated every frame
		static readonly List<(G.Vector3 c, float r)> s_Changed = new(), s_Animated = new();
		internal static int s_GlobalEpoch;   // Shader.SetGlobal*
		internal static readonly HashSet<string> s_GlobalNames = new(), s_ChangedNames = new();   // --cw-debug report
		internal static void GlobalSet(string name) { s_GlobalEpoch++; if (CW.CWBoot.DebugMode && s_GlobalNames.Count < 12) s_GlobalNames.Add(name); }
		static int s_SeenGlobal = -1;
		static readonly Dictionary<ulong, bool> s_ShaderTime = new(), s_ShaderCasts = new();

		internal static void Register(Renderer r)
		{
			if (r == null || !r.castShadows || s_Casters.ContainsKey(r)) return;
			var c = new Caster { r = r, mf = r.GetComponent<MeshFilter>() };
			s_Casters[r] = c;
		}

		static int MatSig(Renderer r)
		{
			int h = r.m_Materials.Length;
			foreach (var m in r.m_Materials) h = h * 31 + (m == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(m) * 7 + m.m_Version);
			return h;
		}
		static bool UsesTime(G.Material m)
		{
			for (int guard = 0; m != null && guard < 16; guard++, m = m.NextPass)
			{
				if (m is not G.ShaderMaterial sm || sm.Shader == null) continue;
				ulong id = sm.Shader.GetInstanceId();
				if (!s_ShaderTime.TryGetValue(id, out bool t)) s_ShaderTime[id] = t = sm.Shader.Code.Contains("TIME");
				if (t) return true;
			}
			return false;
		}
		/// does any pass of this material draw in a shadow camera? The generated shaders draw there only through
		/// CW_SHADOW_CASTER (a Unity ShadowCaster pass); the others end in CW_SHADOW_SKIP / CW_EARLY_SKIP (discard).
		/// Anything else (a built-in Godot material, no material) is taken to cast.
		static bool Casts(G.Material m)
		{
			if (m == null) return true;
			for (int guard = 0; m != null && guard < 16; guard++, m = m.NextPass)
			{
				if (m is not G.ShaderMaterial sm || sm.Shader == null) return true;
				ulong id = sm.Shader.GetInstanceId();
				if (!s_ShaderCasts.TryGetValue(id, out bool c)) { var code = sm.Shader.Code; s_ShaderCasts[id] = c = code.Contains("CW_SHADOW_CASTER") || !(code.Contains("CW_SHADOW_SKIP") || code.Contains("CW_HAS_SHADOW_SKIP")); }
				if (c) return true;
			}
			return false;
		}
		static bool CastsAny(Renderer r)
		{
			if (r.m_Godot is not G.GeometryInstance3D gi || !G.GodotObject.IsInstanceValid(gi)) return true;
			if (gi.MaterialOverride != null) return Casts(gi.MaterialOverride);
			if (gi is not G.MeshInstance3D mi || mi.Mesh == null) return true;
			int n = mi.Mesh.GetSurfaceCount();
			for (int i = 0; i < n; i++)
			{
				var m = i < mi.GetSurfaceOverrideMaterialCount() ? mi.GetSurfaceOverrideMaterial(i) : null;
				if (Casts(m ?? mi.Mesh.SurfaceGetMaterial(i))) return true;
			}
			return false;
		}
		static bool Animated(Renderer r)
		{
			if (r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r is ParticleRenderer || r is LineRenderer || r is TrailRenderer) return true;
			if (r.m_Godot is not G.GeometryInstance3D gi || !G.GodotObject.IsInstanceValid(gi)) return false;
			if (UsesTime(gi.MaterialOverride)) return true;
			if (gi is G.MeshInstance3D mi)
			{
				int n = mi.GetSurfaceOverrideMaterialCount();
				for (int i = 0; i < n; i++) if (UsesTime(mi.GetSurfaceOverrideMaterial(i))) return true;
				var mesh = mi.Mesh;
				if (mesh != null) for (int i = 0; i < mesh.GetSurfaceCount(); i++) if (UsesTime(mesh.SurfaceGetMaterial(i))) return true;
			}
			return false;
		}

		/// the end-of-frame snapshot: which caster spheres changed since the last one
		static void Snapshot()
		{
			s_Changed.Clear(); s_Animated.Clear(); s_Dead.Clear();
			foreach (var kv in s_Casters)
			{
				var r = kv.Key; var c = kv.Value;
				bool alive = r.m_Godot != null && G.GodotObject.IsInstanceValid(r.m_Godot) && r.gameObject != null;
				if (!alive) { if (c.seen && c.vis) s_Changed.Add((c.c, c.rad)); s_Dead.Add(r); continue; }
				bool refresh = !c.seen || r.m_GodotVersion != c.godotVer;
				if (refresh) { c.casts = CastsAny(r); c.animated = Animated(r); }   // its Godot materials/mesh were (re)built
				bool vis = c.casts && r.castShadows && r.m_Enabled && !r.m_LodCulled && r.gameObject.activeInHierarchy;
				var m = r.m_SubsetIndices.Length > 0 ? Matrix4x4.identity : r.transform.localToWorldMatrix;
				var mesh = c.mf != null ? c.mf.sharedMesh : null; int meshVer = mesh != null ? mesh.m_Version : 0;
				int matSig = MatSig(r);
				bool changed = !c.seen || vis != c.vis || (vis && (m != c.m || !ReferenceEquals(mesh, c.mesh) || meshVer != c.meshVer || matSig != c.matSig || refresh));
				if (changed && c.seen && c.vis) s_Changed.Add((c.c, c.rad));   // where it was
				if (changed || !c.seen)
				{
					var b = r.bounds;   // Godot space
					c.c = new G.Vector3(b.center.x, b.center.y, b.center.z); c.rad = b.extents.magnitude;
				}
				if (changed && vis) { s_Changed.Add((c.c, c.rad)); if (c.seen && CW.CWBoot.DebugMode && s_ChangedNames.Count < 8) s_ChangedNames.Add(Path(r.transform) + (m != c.m ? "(pose)" : vis != c.vis ? "(vis)" : "(look)")); }   // where it is
				if (vis && c.animated) s_Animated.Add((c.c, c.rad));
				c.godotVer = r.m_GodotVersion;
				c.seen = true; c.vis = vis; c.m = m; c.mesh = mesh; c.meshVer = meshVer; c.matSig = matSig;
			}
			foreach (var r in s_Dead) s_Casters.Remove(r);
		}

		static string Path(Transform t) => t.parent == null ? t.gameObject.name : (t.parent.parent != null ? t.parent.parent.gameObject.name + "/" : "") + t.parent.gameObject.name + "/" + t.gameObject.name;

		// ------------------------------------------------------------------ faces
		sealed class Face
		{
			internal G.SubViewport vp; internal int sig; internal bool wanted; internal G.Vector3 centre; internal float reach;
			internal int renderedSig; internal bool rendered;   // inputs of its last render
			internal bool lastSkipped; internal byte[] lastImage;   // verify
		}
		static readonly Dictionary<G.SubViewport, Face> s_Faces = new();
		internal static long Rendered, Skipped, Verified, Mismatched;
		static readonly long[] Why = new long[6]; static readonly string[] WhyName = { "off", "first", "inputs", "globals", "caster moved", "caster animated" };
		static readonly HashSet<G.SubViewport> s_Wanted = new();

		/// ShadowBridge: this face draws this frame with these inputs (sig) and sees casters within reach of centre
		internal static void Want(G.SubViewport vp, int sig, G.Vector3 centre, float reach)
		{
			if (!s_Faces.TryGetValue(vp, out var f)) s_Faces[vp] = f = new Face { vp = vp };
			f.sig = sig; f.centre = centre; f.reach = reach; f.wanted = true;
		}
		static bool Touches(List<(G.Vector3 c, float r)> list, G.Vector3 c, float reach)
		{
			foreach (var (sc, sr) in list) if ((sc - c).LengthSquared() <= (reach + sr) * (reach + sr)) return true;
			return false;
		}

		/// last step of the frame: snapshot the casters, then render or keep each wanted face
		internal static void Commit()
		{
			if (s_Faces.Count == 0) return;
			bool any = false; foreach (var f in s_Faces.Values) if (f.wanted) { any = true; break; }
			if (!any) { foreach (var f in s_Faces.Values) f.rendered = false; return; }
			Snapshot();
			bool globals = s_GlobalEpoch != s_SeenGlobal; s_SeenGlobal = s_GlobalEpoch;
			foreach (var f in s_Faces.Values)
			{
				if (!G.GodotObject.IsInstanceValid(f.vp)) continue;
				if (!f.wanted) { f.rendered = false; f.lastImage = null; continue; }   // ShadowBridge disabled it
				f.wanted = false;
				int why = !Enabled ? 0 : !f.rendered ? 1 : f.sig != f.renderedSig ? 2 : globals ? 3 : Touches(s_Changed, f.centre, f.reach) ? 4 : Touches(s_Animated, f.centre, f.reach) ? 5 : -1;
				bool need = why >= 0;
				if (need) Why[why]++;
				if (Verify)
				{
					// render anyway; the decision is checked on the next frame against what this render produced
					Mode(f.vp, G.SubViewport.UpdateMode.Always);
					VerifyFace(f, !need);
				}
				else Mode(f.vp, need ? G.SubViewport.UpdateMode.Always : G.SubViewport.UpdateMode.Disabled);
				if (need) { Rendered++; f.rendered = true; f.renderedSig = f.sig; } else Skipped++;
			}
		}
		static void Mode(G.SubViewport vp, G.SubViewport.UpdateMode m) { if (vp.RenderTargetUpdateMode != m) vp.RenderTargetUpdateMode = m; }

		/// the texture now holds the previous frame's render; if this face was judged skippable then, it must equal the
		/// render before it
		static void VerifyFace(Face f, bool skipNow)
		{
			var img = f.vp.GetTexture()?.GetImage();
			var data = img?.GetData();
			if (data != null && f.lastSkipped && f.lastImage != null)
			{
				Verified++;
				if (!data.AsSpan().SequenceEqual(f.lastImage))
				{
					Mismatched++;
					if (Mismatched <= 10) Log.Warning($"[shadow-cache] MISMATCH {f.vp.Name}: judged unchanged but its render differs (frame {GameTime.frameCount})");
				}
			}
			f.lastImage = data; f.lastSkipped = skipNow;
		}

		internal static string Report()
		{
			long tot = Rendered + Skipped;
			string s = $"[shadow-cache] {(Enabled ? (Verify ? "verify" : "on") : "off")}: faces rendered {Rendered}, kept {Skipped} ({(tot > 0 ? Skipped * 100.0 / tot : 0):F0} %), casters {s_Casters.Count}"
				+ (Verify ? $"; verified {Verified}, mismatched {Mismatched}" : "");
			for (int i = 0; i < Why.Length; i++) if (Why[i] > 0) s += $"; {WhyName[i]} {Why[i]}";
			if (s_GlobalNames.Count > 0) s += "; globals set: " + string.Join(",", s_GlobalNames);
			if (s_ChangedNames.Count > 0) s += "; moved casters e.g. " + string.Join(",", s_ChangedNames);
			Array.Clear(Why); s_GlobalNames.Clear(); s_ChangedNames.Clear();
			Rendered = Skipped = 0;
			return s;
		}
	}
}
