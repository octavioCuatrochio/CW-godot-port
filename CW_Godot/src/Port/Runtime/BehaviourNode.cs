using System;
using System.Reflection;
using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.Port
{
	/// REWRITE 3.6c: MonoBehaviours run as Godot node scripts. Every behaviour that has an Update (or LateUpdate) gets a host
	/// node under its GameObject's node; Godot's process pass calls it. Unity's frame order comes from process priorities:
	///   -1000 CWBoot          Unity clock, pending Start, FixedUpdate steps, network poll (UnityRuntime.FrameBegin)
	///       0 BehaviourNode   Update
	///     500 FramePhase Mid  Invoke, coroutines (yield null)
	///     550 AnimationHost   legacy Animation update (REWRITE 3.5b)
	///     600 FramePhase Particles  Shuriken tick
	///    1000 BehaviourNode   LateUpdate
	///    2000 FramePhase End  network send, transform flush, end of frame, bridges (UnityRuntime.FrameEnd + CWBoot.AfterFrame)
	/// A host runs only while Unity would call the method: enabled, started, not destroyed, not a prefab template, active in
	/// the hierarchy (the same test UnityRuntime used for its own loop).
	internal sealed partial class BehaviourNode : G.Node
	{
		internal const int UpdatePriority = 0, LatePriority = 1000;
		MonoBehaviour m_Behaviour;
		Action m_Call;
		string m_What;

		/// hosts for `mb` under its GameObject's node (none for a behaviour without Update/LateUpdate)
		internal static void Attach(MonoBehaviour mb)
		{
			var node = mb.gameObject.transform.m_Node;
			if (node == null || !G.GodotObject.IsInstanceValid(node)) return;
			Make(mb, node, "Update", UpdatePriority);
			Make(mb, node, "LateUpdate", LatePriority);
		}
		static void Make(MonoBehaviour mb, G.Node parent, string what, int priority)
		{
			var m = UnityRuntime.Method(mb.GetType(), what);
			if (m == null || m.GetParameters().Length != 0) return;
			Action call;
			try { call = (Action)Delegate.CreateDelegate(typeof(Action), mb, m); }
			catch (ArgumentException) { call = () => m.Invoke(mb, null); }
			var n = new BehaviourNode { m_Behaviour = mb, m_Call = call, m_What = what, Name = $"{what}_{mb.GetType().Name}", ProcessPriority = priority };
			n.SetMeta(SN.Of("cw_host"), true);
			(mb.m_Hosts ??= new()).Add(n);
			parent.AddChild(n);
		}
		/// the behaviour was destroyed: its hosts go too
		internal static void Detach(MonoBehaviour mb)
		{
			if (mb.m_Hosts == null) return;
			foreach (var h in mb.m_Hosts) if (G.GodotObject.IsInstanceValid(h)) h.QueueFree();
			mb.m_Hosts = null;
		}

		/// perf: Godot calls every script's _notification for every notification (twice a frame for a processing node); with
		/// no override the call walks the whole generated method chain before missing. Empty: the engine's own handling is
		/// separate (C++ side), so this only ends the lookup at the first check.
		public override void _Notification(int what) { }
		public override void _Process(double delta)
		{
			var mb = m_Behaviour;
			if (!UnityRuntime.FrameRunning || mb == null || !UnityRuntime.Runs(mb)) return;
			try { m_Call(); }
			catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
			catch (Exception ex) { CW.Port.Log.Exception(ex); }
		}
	}

	/// the engine-side frame steps between the behaviour passes (see BehaviourNode)
	internal sealed partial class FramePhase : G.Node
	{
		internal Action Step;
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		public override void _Process(double delta) { if (UnityRuntime.FrameRunning) Step?.Invoke(); }
	}
}
