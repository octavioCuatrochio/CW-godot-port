using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	internal static partial class SceneVisuals
	{
		// ------------------------------------------------------------ projectors (blob shadows: map "square_shadow" decals)
		// Unity renders the scene geometry inside the projector frustum with the projector's material, sampling the cookie
		// projectively. Here the cookie is projected onto a ground quad fitted with raycasts (the 19 projectors in the data are
		// all orthographic and point down at the ground): the 4 corner rays of the frustum are cast at the physics world until
		// they hit (physics is ready a frame or two after the scene loads) and the quad is placed at the hits, falling back to
		// the far plane. The generated Projector/Multiply program outputs black with the cookie's alpha, so blend_mix darkens.
		static void SetupProjector(Projector pj)
		{
			var um = pj.material;
			if (um == null) return;
			var node = new G.MeshInstance3D { Name = "Projector_" + SceneBridge.SafeName(pj.gameObject.name) };
			UnityRuntime.WorldRoot.AddChild(node);
			node.Layers = 0;   // hidden until the fit succeeds
			var gm = GodotMaterial(um, null, null);
			if (gm == null) return;
			node.MaterialOverride = gm;
			float halfH = pj.orthographic ? pj.orthographicSize : Mathf.Tan(pj.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(pj.farClipPlane, 0.01f);
			float halfW = halfH * (pj.aspectRatio > 0f ? pj.aspectRatio : 1f);
			float len = Mathf.Max(pj.farClipPlane - pj.nearClipPlane, 0.01f);
			int tries = 0;
			System.Func<bool> TryFit = null;
			TryFit = () =>
			{
				if (pj == null || pj.m_Destroyed || !G.GodotObject.IsInstanceValid(node)) return true;
				var t = pj.transform;
				Vector3 o = t.position + t.forward * pj.nearClipPlane, f = t.forward, r = t.right, u = t.up;
				var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
				var pts = new Vector3[4]; bool ok = true;
				for (int i = 0; i < 4; i++)
				{
					var origin = o + r * (corners[i].x * halfW) + u * (corners[i].y * halfH);
					pts[i] = PhysicsBridge.Raycast(origin, f, out var hit, len, pj.ignoreLayers == 0 ? Physics.DefaultRaycastLayers : ~pj.ignoreLayers) ? hit.m_Point : origin + f * len;
					ok &= hit.m_Collider != null;
				}
				if (!ok && ++tries < 60) return false;   // physics not ready yet: retry next frames, then take the far-plane fallback
				var am = new G.ArrayMesh();
				var arr = new Godot.Collections.Array();
				arr.Resize((int)G.Mesh.ArrayType.Max);
				arr[(int)G.Mesh.ArrayType.Vertex] = new[] { Transform.ToGodot(pts[0]), Transform.ToGodot(pts[3]), Transform.ToGodot(pts[2]), Transform.ToGodot(pts[1]) };
				arr[(int)G.Mesh.ArrayType.TexUV] = new[] { new G.Vector2(0, 0), new G.Vector2(1, 0), new G.Vector2(1, 1), new G.Vector2(0, 1) };
				arr[(int)G.Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
				am.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
				node.Mesh = am;
				node.Layers = RenderLayers.MaskForLayer(pj.gameObject.layer);
				node.Visible = true;
				return true;
			};
			s_PendingFits.Add(TryFit);   // retried each frame until physics answers
		}
		static readonly List<System.Func<bool>> s_PendingFits = new();
		internal static void FitPending()
		{
			for (int i = s_PendingFits.Count - 1; i >= 0; i--) if (s_PendingFits[i]()) s_PendingFits.RemoveAt(i);
		}

	}
}
