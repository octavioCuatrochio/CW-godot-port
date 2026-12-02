using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// Unity has 32 layers, Godot 20 render layers: each Unity layer gets a Godot bit the first time a renderer uses it
	/// (bay7 + add use 11). Camera culling masks are translated bit by bit; Unity layers without renderers map to nothing.
	/// Bit 15 is DepthBridge's quad; bits 16..19 are reserved for the directional shadow cascades (ShadowBridge): a renderer with castShadows carries all
	/// four, and the shadow camera of cascade i sees only bit 19-i, so shaders know which cascade they render for.
	internal static class RenderLayers
	{
		static readonly Dictionary<int, int> s_Bit = new();
		static int Bit(int unityLayer)
		{
			if (s_Bit.TryGetValue(unityLayer, out var b)) return b;
			if (s_Bit.Count >= 12) { CW.Port.Log.Warning("[RenderLayers] more than 12 Unity layers with renderers; layer " + unityLayer + " shares bit 11"); return 11; }
			b = s_Bit.Count; s_Bit[unityLayer] = b; return b;
		}
		internal static void Apply(Renderer r)
		{
			if (r.m_Godot != null && G.GodotObject.IsInstanceValid(r.m_Godot))
			{
				uint mask = (1u << Bit(r.gameObject.layer)) | (r.castShadows ? CasterBits | SpotCasterBit | PointCasterBit : 0u);
				if (r.m_Godot.Layers != mask) { r.m_Godot.Layers = mask; ShadowCache.GlobalSet("render layers"); }   // which cameras see it changed
			}
			int layer = r.gameObject.layer;
			if (!s_ByLayer.TryGetValue(layer, out var list)) s_ByLayer[layer] = list = new HashSet<Renderer>();
			list.Add(r);
			ShadowCache.Register(r);   // spot/point caster bits: shadow maps re-render when it changes
			if (s_Cull[layer] > 0f) SetRange(r, s_Cull[layer]);   // camera layerCullDistances already in force
		}

		// Unity layerCullDistances: a non-zero distance hides every renderer of that layer further than it (0 = the camera's
		// far plane). CameraListener sets layers 21/24 ("indoor_culling"/"outdoor_culling") to graphics.SmallDistance.
		// Godot's per-instance visibility range does the culling; it measures the instance's distance, Unity the bounds'.
		static readonly Dictionary<int, HashSet<Renderer>> s_ByLayer = new();
		static readonly float[] s_Cull = new float[32];
		static Camera s_CullCam;
		static void SetRange(Renderer r, float d)
		{
			if (r.m_Godot is G.GeometryInstance3D gi && G.GodotObject.IsInstanceValid(gi) && !Mathf.Approximately(gi.VisibilityRangeEnd, d)) { ShadowCache.GlobalSet("cull range"); gi.VisibilityRangeEnd = d; }
		}
		internal static void SyncCullDistances(Camera cam)
		{
			if (cam == null || s_ByLayer.Count == 0) return;
			var d = cam.layerCullDistances;
			bool changed = cam != s_CullCam;
			s_CullCam = cam;
			for (int i = 0; i < s_Cull.Length; i++)
			{
				float v = d != null && i < d.Length && d[i] > 0f ? d[i] : 0f;
				if (s_Cull[i] != v) { s_Cull[i] = v; changed = true; }
			}
			if (!changed) return;
			foreach (var kv in s_ByLayer)
			{
				float v = kv.Key >= 0 && kv.Key < s_Cull.Length ? s_Cull[kv.Key] : 0f;
				kv.Value.RemoveWhere(r => r == null || r.m_Destroyed);
				foreach (var r in kv.Value) SetRange(r, v);
			}
		}
		internal const uint CasterBits = 0xF0000u;   // bits 16..19
		internal const uint SpotCasterBit = 1u << 12;  // realtime spot-light shadow casters
		internal const uint PointCasterBit = 1u << 13; // realtime point-light shadow casters (Unity layer bits 0..11 are dynamic)
		internal const uint DepthQuadBit = 1u << 15; // DepthBridge's full-screen quad (no Unity camera mask contains it)
		internal static uint CascadeBit(int cascade) => 1u << (19 - cascade);
		internal static uint MaskForLayer(int unityLayer) => 1u << Bit(unityLayer);
		internal static uint Mask(int unityMask)
		{
			uint m = 0;
			foreach (var kv in s_Bit) if ((unityMask & (1 << kv.Key)) != 0) m |= 1u << kv.Value;
			return m;
		}
	}
}
