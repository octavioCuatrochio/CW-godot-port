using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Binds loaded Unity objects to the AssetRipper (patched) glbs and drives Godot-side rendering objects.
	internal static partial class SceneVisuals
	{
		static readonly G.Shader s_ParticleVertexLitShader = G.GD.Load<G.Shader>("res://shaders/unity_particle_vertexlit.gdshader");
		static readonly G.Shader s_LightmapShader = G.GD.Load<G.Shader>("res://shaders/unity_legacy_lm.gdshader");
		static readonly G.Shader s_AlphaShader = G.GD.Load<G.Shader>("res://shaders/unity_legacy_alpha.gdshader");
		static readonly G.Shader s_ParticleAddShader = G.GD.Load<G.Shader>("res://shaders/unity_particle_add.gdshader");
		static readonly HashSet<string> s_Unknown = new();
		/// Unity shaders the legacy uber shader reproduces (diffuse / bumped / reflective / CW p0 fresnel, opaque, cutout, blended).
		/// Specular highlights of the LIGHTMAP_OFF variants are not ported yet; everything else falls back to StandardMaterial3D.
		static bool LegacyShaderKnown(string sh)
		{
			if (sh.StartsWith("p0/")) return !sh.Contains("AWH");
			string b = sh.StartsWith("Transparent/Cutout/") ? sh.Substring(19) : sh.StartsWith("Transparent/") ? sh.Substring(12)
				: sh.StartsWith("Legacy Shaders/") ? sh.Substring(15) : sh;
			if (b.StartsWith("Reflective/")) b = b.Substring(11);
			return b is "Diffuse" or "Bumped Diffuse" or "Specular" or "Bumped Specular" or "VertexLit" or "Lightmapped/Diffuse";
		}
		internal static readonly List<Texture2D> Lightmaps = new();

		/// A converted scene has no whole-scene glb to take the Skeleton3D and skins from, so a SkinnedMeshRenderer gets them here:
		/// one Skeleton3D per bone hierarchy, a Skin from the mesh's bind poses (Unity space -> Godot's x mirror) and the
		/// converted mesh (JOINTS_0/WEIGHTS_0 hold the indices into renderer.bones) under it, named like the renderer's
		/// GameObject, where FindSkinnedInstance looks.
		/// The skeleton hangs off the node of the hierarchy's top Transform at build time (the anchor), and its bones are the
		/// Transforms below the anchor in their local poses (Transform.BindBone keeps them posed). Like the glb's own Skeleton3D
		/// on the shipped path, it then follows the anchor when the game reparents it: Instantiate'd hands and weapons are built
		/// as root objects and only then parented to the player / the weapon bone. (A skeleton under the world root with the
		/// anchor as its root bone drew them at the anchor's parent-relative pose, i.e. somewhere near the map origin.)
		static readonly Dictionary<G.Skeleton3D, (Transform anchor, int anchorBone)> s_Skeletons = new();
		static void BuildSkinned(SkinnedMeshRenderer smr)
		{
			if (smr.m_Godot != null && G.GodotObject.IsInstanceValid(smr.m_Godot)) return;
			var mesh = smr.sharedMesh; var bones = smr.bones;
			if (mesh?.m_Godot is not G.ArrayMesh am || bones.Length == 0 || mesh.m_BindPoses.Length < bones.Length || UnityRuntime.WorldRoot == null) return;
			// the anchor is the parent of the bones' lowest common ancestor: inside the rig, so the game can move the rig anywhere
			// (bay7: the player's hands are not cloned, the game moves 'client_usecHands' out of the 'add' scene into
			// client_dm_game; anchored at the scene root, they kept a skeleton left behind under 'add'). Renderers with the
			// same anchor (LODs, arms + sleeves) share its skeleton.
			foreach (var k in s_Skeletons.Keys.Where(k => !G.GodotObject.IsInstanceValid(k)).ToList()) s_Skeletons.Remove(k);   // freed with their anchors
			Transform lca = null;
			foreach (var b in bones)
			{
				if (b == null) continue;
				if (lca == null) { lca = b; continue; }
				while (lca != null && !b.IsChildOf(lca)) lca = lca.m_Parent;
			}
			if (lca == null) return;
			G.Skeleton3D sk = null; Transform anchor = lca.m_Parent ?? lca; int anchorBone = -1;
			foreach (var (k, v) in s_Skeletons) if (v.anchor == anchor) { sk = k; anchorBone = v.anchorBone; break; }
			if (sk == null)
			{
				sk = new G.Skeleton3D { Name = "Skeleton_" + SceneBridge.SafeName(smr.gameObject.name) };
				SceneBridge.EnsureNode(anchor).AddChild(sk);
				s_Skeletons[sk] = (anchor, anchorBone);
			}
			// every bone and its ancestors below the anchor, parents first
			var chain = new List<Transform>();
			foreach (var b in bones)
			{
				if (b == null || b == anchor) continue;
				var up = new List<Transform>(); var t = b;
				for (; t != null && t != anchor; t = t.m_Parent) up.Add(t);
				if (t == null) { CW.Port.Log.Warning($"[skin] {smr.gameObject.name}: bone {b.name} is not under the skeleton's anchor {anchor.name}"); return; }
				up.Reverse(); foreach (var u in up) if (!chain.Contains(u)) chain.Add(u);
			}
			foreach (var t in chain)
			{
				if (t.m_Skeleton == sk && t.m_Bone >= 0) continue;
				if (t.m_Skeleton != null && G.GodotObject.IsInstanceValid(t.m_Skeleton))
					CW.Port.Log.Warning($"[skin] {smr.gameObject.name}: {t.name} was a bone of {t.m_Skeleton.Name}, now of {sk.Name} (one Transform drives one skeleton)");
				int idx = sk.GetBoneCount(); sk.AddBone($"{idx}_{SceneBridge.SafeName(t.gameObject.name)}");
				int pi = t.m_Parent != null && t.m_Parent != anchor && t.m_Parent.m_Skeleton == sk ? t.m_Parent.m_Bone : -1;
				if (pi >= 0) sk.SetBoneParent(idx, pi);
				var rest = new G.Transform3D(new G.Basis(t.g_LocalRotation.Normalized()).Scaled(t.g_LocalScale), t.g_LocalPosition);
				sk.SetBoneRest(idx, rest);
				t.BindBone(sk, idx);
			}
			// the anchor itself as a bone (the bay7 crane's renderer 'Bone01' is its own top bone): identity in the skeleton's space,
			// since the skeleton already sits at the anchor's node
			if (bones.Contains(anchor) && anchorBone < 0)
			{
				anchorBone = sk.GetBoneCount(); sk.AddBone($"{anchorBone}_{SceneBridge.SafeName(anchor.gameObject.name)}_anchor");
				sk.SetBoneRest(anchorBone, G.Transform3D.Identity); s_Skeletons[sk] = (anchor, anchorBone);
			}
			var skin = new G.Skin();
			for (int i = 0; i < bones.Length; i++)
			{
				var m = mesh.m_BindPoses[i]; float[] sx = { -1, 1, 1, 1 };
				float E(int r, int c) => m[r, c] * sx[r] * sx[c];   // M * bindpose * M, M = diag(-1,1,1)
				var bind = new G.Transform3D(new G.Basis(new G.Vector3(E(0, 0), E(1, 0), E(2, 0)), new G.Vector3(E(0, 1), E(1, 1), E(2, 1)), new G.Vector3(E(0, 2), E(1, 2), E(2, 2))), new G.Vector3(E(0, 3), E(1, 3), E(2, 3)));
				int bi = bones[i] == anchor ? anchorBone : bones[i] != null && bones[i].m_Skeleton == sk ? bones[i].m_Bone : 0;
				skin.AddBind(bi, bind);
			}
			// the skinned vertices end up at the bones' world positions, far from the rest-pose bounds the mesh's AABB is made of:
			// without a custom AABB the instance is frustum-culled (Unity bounds a skinned mesh by its bones)
			var inst = new G.MeshInstance3D { Mesh = am, Skin = skin, Name = SceneBridge.SafeName(smr.gameObject.name), CustomAabb = new G.Aabb(new G.Vector3(-1e5f, -1e5f, -1e5f), new G.Vector3(2e5f, 2e5f, 2e5f)) };
			sk.AddChild(inst);
			// a MeshInstance3D made in code has an EMPTY skeleton path (the glb importer sets it): without it the Skin is not
			// applied and the mesh draws unskinned in the skeleton's space (converted bay7: arms out of view)
			inst.Skeleton = new G.NodePath("..");
			// by reference, not by name: same-named renderers on one skeleton (several 'Arms' / 'LOD0') get Godot's @...@ names
			s_SkinnedInstances.AddOrUpdate(smr, inst);
		}
		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SkinnedMeshRenderer, G.MeshInstance3D> s_SkinnedInstances = new();
		static G.MeshInstance3D BuiltSkinnedInstance(SkinnedMeshRenderer smr)
		{
			if (!s_SkinnedInstances.TryGetValue(smr, out var mi)) return null;
			if (G.GodotObject.IsInstanceValid(mi)) return mi;
			s_SkinnedInstances.Remove(smr); return null;
		}

		// ------------------------------------------------------------ scenes
		internal static void Bind(string jsonRel, List<GameObject> roots)
		{
			// data path "Scenes/buildplayer-bay7.unity.json" -> res://assets/scenes/buildplayer-bay7.glb
			string stem = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(jsonRel));
			string glb = $"res://assets/scenes/{stem}.glb";
			if (jsonRel.StartsWith("maps/")) glb = $"res://assets/maps/{jsonRel.Split('/')[1]}/{stem}.glb";   // import_map.py
			bool converted = jsonRel.StartsWith(UnityLoader.ConvertedScheme);
			if (!converted && !G.ResourceLoader.Exists(glb)) { glb = $"res://assets/scenes/{stem.Replace("buildplayer-", "")}.glb"; if (!G.ResourceLoader.Exists(glb)) { CW.Port.Log.Warning("no glb for scene " + stem); return; } }
			// HISTORY.md (CONVERTER): a converted scene has no whole-scene glb; every renderer is built from its MeshFilter's mesh on
			// the Transforms' own nodes (SetupRenderers), as the dev path does for meshes missing from the scene glb
			G.Node3D inst = converted ? null : G.GD.Load<G.PackedScene>(glb).Instantiate<G.Node3D>();
			if (inst != null) UnityRuntime.WorldRoot.AddChild(inst);
			if (inst != null) foreach (var r in roots)
			{
				var gnode = inst.GetChildren().OfType<G.Node3D>().FirstOrDefault(n => n.Name == SceneBridge.SafeName(r.name) || n.Name == r.name);
				if (gnode == null) { CW.Port.Log.Warning($"scene root {r.name} not in {glb}"); continue; }
				// the glb root node sits at the scene root (patched AssetRipper keeps the root TRS)
				BindTree(r.transform, gnode);
				r.transform.SortChildNodes();
			}
			if (converted) foreach (var r in roots) foreach (var smr in r.GetComponentsInChildren<SkinnedMeshRenderer>(true)) BuildSkinned(smr);
			foreach (var r in roots) foreach (var t in r.transform.SelfAndDescendants(true)) SetupRenderers(t.gameObject);
			foreach (var r in roots) foreach (var pj in r.GetComponentsInChildren<Projector>(true)) SetupProjector(pj);
			foreach (var r in roots) foreach (var te in r.GetComponentsInChildren<Terrain>(true)) SetupTerrain(te, jsonRel);
		}

	}
}
