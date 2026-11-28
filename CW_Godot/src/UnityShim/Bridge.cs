using System.Collections.Generic;
using G = Godot;

namespace UnityEngine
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
			var newParent = t.m_Parent != null ? SceneBridge.EnsureNode(t.m_Parent) : UnityRuntime.WorldRoot;
			if (t.m_Node.GetParent() != newParent) t.m_Node.Reparent(newParent, false);
		}
	}
}
