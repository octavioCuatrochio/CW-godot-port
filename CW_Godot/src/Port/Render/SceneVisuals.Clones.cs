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
		// ------------------------------------------------------------ prefabs & clones
		internal static void RegisterPrefab(string jsonRel, List<GameObject> roots) { }
		/// Called after ObjectCloner built a clone: give it Godot visuals.
		internal static void OnCloned(GameObject src, GameObject clone, Dictionary<Object, Object> map)
		{
			var srcNode = src.transform.m_Node;
			if (!src.transform.m_NodePlaceholder && srcNode != null && G.GodotObject.IsInstanceValid(srcNode))
			{
				// duplicate the source's Godot subtree, rebind by structure
				var dup = (G.Node3D)srcNode.Duplicate((int)(G.Node.DuplicateFlags.Groups | G.Node.DuplicateFlags.Signals));   // no scripts: the template's behaviour hosts are not copied (the clone gets its own)
				var parent = clone.transform.m_Parent != null ? SceneBridge.EnsureNode(clone.transform.m_Parent) : UnityRuntime.WorldRoot;
				foreach (var h in dup.FindChildren("*", "", true, false)) if (h.HasMeta("cw_host")) { h.GetParent().RemoveChild(h); h.Free(); }   // copies of the template's behaviour hosts
				parent.AddChild(dup);
				foreach (var m in dup.FindChildren("*", "MeshInstance3D", true, false)) m.SetMeta("cw_bound", false);
				BindTree(clone.transform, dup);
				clone.transform.SortChildNodes();
				foreach (var t in clone.transform.SelfAndDescendants(true)) { t.MarkBoneDirty(); SetupRenderers(t.gameObject); }
				return;
			}
			// prefab template (no Godot node): build renderers from MeshFilter meshes
			foreach (var t in clone.transform.SelfAndDescendants(true))
			{
				var mf = t.gameObject.GetComponent<MeshFilter>(); var mr = t.gameObject.GetComponent<MeshRenderer>();
				if (mf?.sharedMesh?.m_Godot != null && mr != null)
				{
					SceneBridge.EnsureNode(t);
					var mi = new G.MeshInstance3D { Mesh = mf.sharedMesh.m_Godot, Name = "mesh" };
					t.m_Node.AddChild(mi);
					mr.m_Godot = mi; mi.Visible = mr.m_Enabled; ApplyMaterials(mr); mr.MaterialsChanged += () => ApplyMaterials(mr);
				}
			}
		}
	}
}
