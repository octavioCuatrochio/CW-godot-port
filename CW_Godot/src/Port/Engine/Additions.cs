using CW.Port;
using CW.UI;
using System.Collections.Generic;
using System;
using System.Linq;

namespace CW.Port
{
	// Unity 3.x/4.x API surface used by the game (kept in one place)
	public static partial class ShimExt
	{
		public static int GetChildCount(this Transform t) => t.childCount;
		public static int[] GetTriangleStrip(this Mesh m, int submesh) => m.GetTriangles(submesh);
		public static void SetTriangleStrip(this Mesh m, int[] triangles, int submesh) => m.SetTriangles(triangles, submesh);
	}
	public sealed class SplatPrototype { public Texture2D texture { get; set; } public Texture2D normalMap { get; set; } public Vector2 tileSize { get; set; } = new Vector2(15, 15); public Vector2 tileOffset { get; set; } }
	public sealed class TextEditor
	{
		public UiContent content = new UiContent();
		public int pos, selectPos;
		public void SelectAll() { pos = content.text.Length; selectPos = 0; }
		public void Copy() { UiUtility.systemCopyBuffer = content.text; }
		public void Paste() { content.text += UiUtility.systemCopyBuffer; }
	}
	public static class StaticBatchingUtility
	{
		/// Unity combines the meshes of these objects into static batches (per material) under the root; the GameObjects stay
		/// in the scene, but their own renderers are replaced by the batch. Here the combined mesh is built in root-local space
		/// with Mesh.CombineMeshes and a MeshRenderer per material is created on a child of the root; the originals are disabled.
		public static void Combine(GameObject staticBatchRoot)
		{
			if (staticBatchRoot == null) return;
			Combine(staticBatchRoot.GetComponentsInChildren<Renderer>().Where(r => r != null && r.enabled && !(r is SkinnedMeshRenderer)).Select(r => r.gameObject).Distinct().ToArray(), staticBatchRoot);
		}
		public static void Combine(GameObject[] gos, GameObject staticBatchRoot)
		{
			if (gos == null || gos.Length == 0) return;
			var root = (staticBatchRoot ? staticBatchRoot : gos.FirstOrDefault(g => g != null))?.transform;
			if (root == null) return;
			// Unity keeps each renderer's lightmapIndex/lightmapTilingOffset inside a static batch; here one renderer draws the
			// batch, so batches are split per (material, lightmap) and each source's tiling/offset is baked into its uv2
			var groups = new Dictionary<(Material, int), List<(CombineInstance ci, Renderer r)>>();
			foreach (var go in gos)
			{
				if (go == null || go.m_IsPrefabAsset) continue;
				var mf = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>();
				if (mf?.sharedMesh == null || r == null || !r.enabled) continue;
				int n = mf.sharedMesh.subMeshCount;
				for (int s = 0; s < n; s++)
				{
					var mat = s < r.m_Materials.Length ? r.m_Materials[s] : r.sharedMaterial;
					if (mat == null) continue;
					var key = (mat, r.lightmapIndex);
					if (!groups.TryGetValue(key, out var list)) groups[key] = list = new();
					list.Add((new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = root.worldToLocalMatrix * go.transform.localToWorldMatrix }, r));
				}
			}
			int index = 0;
			Log.Info($"[batch] {root.name}: {groups.Count} batches; lightmapIndex of sources: " + string.Join(" ", groups.SelectMany(g => g.Value).GroupBy(x => x.r.lightmapIndex).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
			foreach (var ((mat, lmIndex), list) in groups)
			{
				var mesh = new Mesh { name = "Combined " + mat.name };
				mesh.CombineMeshes(list.Select(x => x.ci).ToArray(), true, true);
				if (mesh.vertexCount == 0) continue;
				bool lightmapped = lmIndex >= 0 && lmIndex < 254;
				if (lightmapped)
				{
					// lightmap uv = (uv2, or uv when the mesh has none) * tiling + offset, per source renderer
					var uv2 = new Vector2[mesh.m_Vertices.Length]; int at = 0;
					foreach (var (ci, r) in list)
					{
						var sm = ci.mesh; var st = r.lightmapTilingOffset; int nv = sm.m_Vertices.Length;
						var srcUv = sm.m_UV2.Length == nv ? sm.m_UV2 : sm.m_UV.Length == nv ? sm.m_UV : null;
						for (int i = 0; i < nv && at + i < uv2.Length; i++)
						{
							var u = srcUv != null ? srcUv[i] : Vector2.zero;
							uv2[at + i] = new Vector2(u.x * st.x + st.z, u.y * st.y + st.w);
						}
						at += nv;
					}
					mesh.m_UV2 = uv2;
				}
				var src = list[0].r;
				var go = new GameObject("StaticBatch" + index++);
				go.layer = src.gameObject.layer;
				go.transform.SetParent(root, false);
				var bmr = go.AddComponent<MeshRenderer>();
				var bmf = go.AddComponent<MeshFilter>();
				bmr.sharedMaterial = mat;
				bmr.castShadows = src.castShadows; bmr.receiveShadows = src.receiveShadows;
				bmr.lightmapIndex = lmIndex; bmr.lightmapTilingOffset = lightmapped ? new Vector4(1, 1, 0, 0) : src.lightmapTilingOffset;
				bmr.enabled = true;
				bmf.sharedMesh = mesh;   // binding: a runtime mesh uploads itself (SceneVisuals.OnMeshAssigned)
				foreach (var x in list) x.r.enabled = false;
			}
		}
	}
	public enum DeviceType { Unknown = 0, Handheld = 1, Console = 2, Desktop = 3 }
}
