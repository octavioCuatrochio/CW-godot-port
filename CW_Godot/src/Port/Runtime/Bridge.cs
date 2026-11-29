using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// Built-in components that own Godot-side objects.
	internal static partial class SceneBridge
	{
		static partial void OnClonedImpl(GameObject src, GameObject clone, Dictionary<Object, Object> map) => SceneVisuals.OnCloned(src, clone, map);
	}

	internal static partial class ComponentHooks
	{
		static partial void OnAddedImpl(Component c)
		{
			CW.Port.RenderCache.OnAdded(c);
			if (c.gameObject.m_IsPrefabAsset) return;
			switch (c)
			{
				case Collider col: PhysicsBridge.Attach(col); break;
				case Rigidbody rb: PhysicsBridge.EnsureBody(rb); break;
				case Joint jt: PhysicsBridge.AttachJoint(jt); break;
				case AudioListener al: AudioListener.s_Current ??= al; break;
				case AudioReverbZone rz: AudioBridge.AddZone(rz); break;
				case AudioLowPassFilter lp: AudioBridge.NoteFilter(lp); break;
			}
		}
		static partial void OnDestroyedImpl(Component c)
		{
			CW.Port.RenderCache.OnDestroyed(c);
			switch (c)
			{
				case Collider col: PhysicsBridge.Detach(col); break;
				case Rigidbody rb: PhysicsBridge.DropRigidbody(rb); break;
				case Joint jt: PhysicsBridge.DetachJoint(jt); break;
				case AudioListener al: if (AudioListener.s_Current == al) AudioListener.s_Current = null; break;
				case AudioReverbZone rz: AudioBridge.RemoveZone(rz); break;
				case AudioLowPassFilter lp: AudioBridge.ForgetFilter(lp); break;
				case Renderer r when r.m_Godot != null && G.GodotObject.IsInstanceValid(r.m_Godot): r.m_Godot.QueueFree(); break;
				case Light l when l.m_Godot != null && G.GodotObject.IsInstanceValid(l.m_Godot): l.m_Godot.QueueFree(); break;
				case AudioSource a when a.m_Player != null && G.GodotObject.IsInstanceValid(a.m_Player): a.m_Player.QueueFree(); break;
			}
		}
		static partial void OnReparentedImpl(Transform t)
		{
			if (t.m_Node == null || !G.GodotObject.IsInstanceValid(t.m_Node)) return;
			// the node tree is the Unity hierarchy (REWRITE 3.6a): a root goes under the world (prefab templates stay detached)
			G.Node newParent = t.m_Parent != null ? t.m_Parent.m_Node : (t.gameObject.m_IsPrefabAsset ? null : UnityRuntime.WorldRoot);
			var cur = t.m_Node.GetParent();
			if (cur == newParent) return;
			if (newParent == null) cur.RemoveChild(t.m_Node);
			else if (cur == null) newParent.AddChild(t.m_Node);
			else t.m_Node.Reparent(newParent, false);
			// sibling order = Unity's child order: before the next Transform sibling whose node is already there
			if (newParent != null && t.m_Parent != null)
			{
				var sib = t.m_Parent.m_Children; int i = sib.IndexOf(t);
				for (int k = i + 1; k < sib.Count; k++)
					if (sib[k].m_Node != null && sib[k].m_Node.GetParent() == newParent) { newParent.MoveChild(t.m_Node, sib[k].m_Node.GetIndex()); break; }
			}
		}
	}
}
