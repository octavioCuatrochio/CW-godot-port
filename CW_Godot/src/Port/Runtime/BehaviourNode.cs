using System;
using System.Collections.Generic;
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
	internal static class BehaviourNode
	{
		internal const int UpdatePriority = 0, LatePriority = 1000;
		internal static long Created;   // stats (--cw-debug)

		/// hosts for `mb` under its GameObject's node (none for a behaviour without Update/LateUpdate)
		internal static void Attach(MonoBehaviour mb)
		{
			var node = mb.gameObject.transform.m_Node;
			if (node == null || !G.GodotObject.IsInstanceValid(node)) return;
			Make(mb, node, "Update", HostScheduler.Update);
			Make(mb, node, "LateUpdate", HostScheduler.Late);
		}
		static void Make(MonoBehaviour mb, G.Node parent, string what, HostScheduler.Phase phase)
		{
			var m = UnityRuntime.Method(mb.GetType(), what);
			if (m == null || m.GetParameters().Length != 0) return;
			Action call;
			try { call = (Action)Delegate.CreateDelegate(typeof(Action), mb, m); }
			catch (ArgumentException) { call = () => m.Invoke(mb, null); }
			// the former BehaviourNode._Process
			void Run()
			{
				if (!UnityRuntime.Runs(mb)) return;
				if (CW.Dev.Oracle.CallsOn) CW.Dev.Oracle.Call(what, mb);   // oracle
				try { call(); }
				catch (TargetInvocationException ex) { CW.Port.Log.Exception(ex.InnerException ?? ex); }
				catch (Exception ex) { CW.Port.Log.Exception(ex); }
			}
			var n = HostScheduler.Make(phase, $"{what}_{mb.GetType().Name}", Run);
			Created++;
			(mb.m_Hosts ??= new()).Add(n);
			parent.AddChild(n);
		}
		/// the behaviour was destroyed: its hosts go too
		internal static void Detach(MonoBehaviour mb)
		{
			if (mb.m_Hosts == null) return;
			foreach (var h in mb.m_Hosts) HostScheduler.Release(h);
			mb.m_Hosts = null;
		}
	}

	/// REWRITE.md (4 cores): the Update / Animation / LateUpdate hosts as one C# loop per phase instead of one Godot script
	/// callback per host. A host is a plain Godot Node (no script: Godot makes no call into C# for it) under its GameObject's
	/// node, in a group per phase; the phase's FramePhase driver runs the hosts in Godot's own process order, with Godot
	/// 4.7.2's process-pass rules (scene_tree.cpp SceneTree::_process / _process_group):
	///   - order: process priority, then tree order. A group lists its in-tree nodes in tree order (same comparator,
	///     Node::is_greater_than); each phase's driver has the phase's priority and is the first node of that priority in
	///     tree order (the probe in REWRITE.md: every other processing node at these priorities is a Skeleton3D without
	///     modifiers, whose internal process does nothing, or UI after the world).
	///   - snapshot: the list is taken when the pass starts (CWBoot is the pass's first node), so hosts added during the
	///     pass wait for the next frame; it is re-read only after SceneTree.tree_changed (enter/exit/move_child/rename).
	///   - a node that left the tree during the pass is skipped for the rest of it, even if it came back (Godot's
	///     nodes_removed_on_group_call): each host stamps the pass on TreeExiting.
	///   - can_process: the tree is never paused and no ProcessMode is set, so every in-tree host can process.
	internal static class HostScheduler
	{
		internal sealed class Host { public G.Node Node; public Action Run; public int ExitPass = -1; public void OnExit() => ExitPass = s_Pass; }
		internal sealed class Phase
		{
			public readonly G.StringName Group; public readonly List<Host> List = new();
			public Phase(string g) { Group = new G.StringName(g); }
		}
		internal static readonly Phase Update = new("cw_update"), Anim = new("cw_anim"), Late = new("cw_late");
		static readonly Phase[] s_Phases = { Update, Anim, Late };
		static readonly Dictionary<G.Node, Host> s_ByNode = new(ReferenceEqualityComparer.Instance as IEqualityComparer<G.Node>);
		static int s_Pass;
		static bool s_Dirty = true, s_Hooked;
		internal static long Refetches;   // stats (--cw-debug)

		internal static G.Node Make(Phase phase, string name, Action run)
		{
			var n = new G.Node { Name = name };
			n.SetMeta(SN.Of("cw_host"), true);
			n.AddToGroup(phase.Group);
			var h = new Host { Node = n, Run = run };
			n.TreeExiting += h.OnExit;
			s_ByNode[n] = h;
			return n;
		}
		internal static void Release(G.Node n)
		{
			s_ByNode.Remove(n);
			if (G.GodotObject.IsInstanceValid(n)) n.QueueFree();
		}

		/// the pass's snapshot (CWBoot._Process, the first node Godot processes)
		internal static void BeginPass(G.SceneTree tree)
		{
			s_Pass++;
			if (!s_Hooked) { tree.TreeChanged += () => s_Dirty = true; s_Hooked = true; }
			if (!s_Dirty) return;
			s_Dirty = false; Refetches++;
			foreach (var ph in s_Phases)
			{
				ph.List.Clear();
				foreach (var n in tree.GetNodesInGroup(ph.Group))
					if (s_ByNode.TryGetValue(n, out var h)) ph.List.Add(h);
			}
			if (s_Check) Check(tree);
		}
		// CW_HOST_CHECK=1: each refetched order against a depth-first walk of the whole tree (tree order by definition)
		static readonly bool s_Check = System.Environment.GetEnvironmentVariable("CW_HOST_CHECK") == "1";
		internal static long Checked, CheckMismatch;
		static void Check(G.SceneTree tree)
		{
			var want = new Dictionary<Phase, List<Host>>(); foreach (var ph in s_Phases) want[ph] = new();
			void Walk(G.Node n)
			{
				if (s_ByNode.TryGetValue(n, out var h)) foreach (var ph in s_Phases) if (n.IsInGroup(ph.Group)) want[ph].Add(h);
				foreach (var c in n.GetChildren(true)) Walk(c);
			}
			Walk(tree.Root);
			foreach (var ph in s_Phases)
			{
				Checked += ph.List.Count;
				bool same = want[ph].Count == ph.List.Count;
				for (int i = 0; same && i < ph.List.Count; i++) same = ReferenceEquals(want[ph][i], ph.List[i]);
				if (!same && CheckMismatch++ < 10) CW.Port.Log.Warning($"[host-check] {ph.Group}: group order differs from tree order ({ph.List.Count} vs {want[ph].Count})");
			}
		}

		/// a phase's hosts, in order (the phase driver's Step)
		internal static void Run(Phase ph)
		{
			var list = ph.List; int pass = s_Pass;
			for (int i = 0; i < list.Count; i++)
			{
				var h = list[i];
				if (h.ExitPass == pass) continue;   // left the tree during this pass (or was freed)
				h.Run();
			}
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
