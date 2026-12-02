using System.Collections.Generic;
using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.Port
{
	/// REWRITE 2.4: the rendering bridges write Godot state only when it changes (the renderer keeps what was set).
	/// Values and their order are exactly what the bridges computed before; only redundant writes are skipped.
	internal static class RenderCache
	{
		// ---- global shader parameters: every writer in the shim goes through Global, so the cache is the server's value
		// perf (HOTSPOTS H31): values are cached per value type (no boxing per call); the type each name was last written
		// with is kept, so a name written with another type is always written (as the object comparison did)
		static readonly Dictionary<string, System.Type> s_GlobalType = new();
		static class Typed<T> { internal static readonly Dictionary<string, T> Last = new(); }
		internal static void Global<[G.MustBeVariant] T>(string name, T value)
		{
			if (s_GlobalType.TryGetValue(name, out var t) && t == typeof(T) && Typed<T>.Last.TryGetValue(name, out var old)
				&& EqualityComparer<T>.Default.Equals(old, value)) return;
			s_GlobalType[name] = typeof(T); Typed<T>.Last[name] = value;
			G.RenderingServer.GlobalShaderParameterSet(SN.Of(name), G.Variant.From(value));
		}
		/// prefix + i, built once per pair (HOTSPOTS H31: per-cascade / per-face names were concatenated every frame)
		static readonly Dictionary<(string, int), string> s_Indexed = new();
		internal static string Indexed(string prefix, int i)
		{
			if (!s_Indexed.TryGetValue((prefix, i), out var n)) s_Indexed[(prefix, i)] = n = prefix + i;
			return n;
		}

		// ---- the scene's Light components shared by the light/shadow bridges: the live, active ones of a registry kept by the
		// component hooks (perf: was a whole-scene FindObjectsOfType<Light>() scan, several per frame; order = creation
		// order, Unity's FindObjectsOfType order is unspecified). Invalid after the camera callbacks (scripts may toggle
		// lights there) and on a new frame.
		static readonly List<Light> s_AllLights = new();
		static Light[] s_Lights; static int s_LightsFrame = -1;
		internal static Light[] Lights
		{
			get
			{
				if (s_Lights == null || s_LightsFrame != CW.Port.GameTime.frameCount)
				{
					var l = new List<Light>();
					foreach (var x in s_AllLights) if (Live(x)) l.Add(x);
					s_Lights = l.ToArray(); s_LightsFrame = CW.Port.GameTime.frameCount;
				}
				return s_Lights;
			}
		}
		internal static void InvalidateLights() => s_Lights = null;

		// ---- Renderer / Terrain registries for order-free uses (shadow caster extent = min/max over all casters)
		internal static readonly HashSet<Renderer> Renderers = new();
		internal static readonly HashSet<Terrain> Terrains = new();
		internal static void OnAdded(Component c) { if (c is Light li) { if (!s_AllLights.Contains(li)) s_AllLights.Add(li); s_Lights = null; } else if (c is Renderer r) Renderers.Add(r); else if (c is Terrain t) Terrains.Add(t); }
		internal static void OnDestroyed(Component c) { if (c is Light li) { s_AllLights.Remove(li); s_Lights = null; } else if (c is Renderer r) Renderers.Remove(r); else if (c is Terrain t) Terrains.Remove(t); }
		/// the filter FindObjectsOfType applied: live component on a live, active, non-template GameObject
		internal static bool Live(Component c) => c != null && !c.m_Destroyed && c.gameObject is { } g && !g.m_Destroyed && !g.m_IsPrefabAsset && g.activeInHierarchy;

		// ---- Camera3D state written on change
		sealed class CamState { public G.Transform3D xf; public G.Camera3D.ProjectionType proj; public float fov, size, near, far; public uint mask; public bool init; }
		static readonly Dictionary<G.Camera3D, CamState> s_Cams = new();
		internal static void Camera(G.Camera3D gc, in G.Transform3D xf, G.Camera3D.ProjectionType proj, float fov, float size, float near, float far, uint mask)
		{
			if (!s_Cams.TryGetValue(gc, out var s)) s_Cams[gc] = s = new CamState();
			if (!s.init || s.xf != xf) { gc.GlobalTransform = xf; s.xf = xf; }
			if (!s.init || s.proj != proj) { gc.Projection = proj; s.proj = proj; }
			if (!s.init || s.fov != fov) { gc.Fov = fov; s.fov = fov; }
			if (!s.init || s.size != size) { gc.Size = size; s.size = size; }
			if (!s.init || s.near != near) { gc.Near = near; s.near = near; }
			if (!s.init || s.far != far) { gc.Far = far; s.far = far; }
			if (!s.init || s.mask != mask) { gc.CullMask = mask; s.mask = mask; }
			s.init = true;
		}

		// ---- generic node/resource property writes on change (the value Godot holds is only what we wrote)
		static readonly Dictionary<(ulong, string), object> s_Props = new();
		internal static bool Changed<T>(G.GodotObject o, string prop, T value)
		{
			var key = (o.GetInstanceId(), prop);
			if (s_Props.TryGetValue(key, out var old) && Equals(old, value)) return false;
			s_Props[key] = value; return true;
		}
	}
}
