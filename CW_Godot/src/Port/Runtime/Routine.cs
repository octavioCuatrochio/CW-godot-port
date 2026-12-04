using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// The game's coroutines as async methods (phase 5.9): `async Routine Foo()` replaces `IEnumerator Foo()`, `await X`
	/// replaces `yield return X`. Unity coroutine semantics are kept: the body runs synchronously up to its first await (as
	/// StartCoroutine ran the first step), every later step resumes in UnityRuntime's coroutine slot (after Update; end of
	/// frame for Wait.EndOfFrame) with the same readiness rules the IEnumerator scheduler had, routines of an owner stop
	/// on StopAll/OnDisable/destroy and never resume, an exception is logged and ends the routine.
	[AsyncMethodBuilder(typeof(RoutineBuilder))]
	public sealed class Routine
	{
		internal MonoBehaviour owner;   // set by Start; a nested routine (awaited, not started) runs on its parent's owner
		internal Routine parent;
		internal string name;
		internal bool done;
		internal IAsyncStateMachine machine;
		internal Wait wait;          // set while suspended
		internal bool queued;        // in s_All (added when it first suspends, like the IEnumerator scheduler)

		internal MonoBehaviour Owner => (object)owner != null ? owner : parent?.Owner;
		/// the routine whose body is running now (owner of nested routines and of the awaits)
		internal static Routine Current;
		static readonly List<Routine> s_All = new();

		/// MonoBehaviour.StartCoroutine: binds the (already started) routine to `owner`; `name` is for Stop(owner, name).
		public static Routine Start(MonoBehaviour owner, Routine r, string name = null)
		{
			if (r == null) return null;
			r.owner = owner; r.name = name;
			if ((object)owner == null || owner.m_Destroyed) r.done = true;
			return r;
		}
		/// StopCoroutine(string)
		public static void Stop(MonoBehaviour owner, string name) { foreach (var r in s_All) if (r.Owner == (object)owner && r.name == name) r.done = true; }
		/// StopCoroutine(Coroutine)
		public static void Stop(Routine r) { if (r != null) r.done = true; }
		/// StopAllCoroutines (and OnDisable / destroy of the owner)
		public static void StopAll(MonoBehaviour owner) { foreach (var r in s_All) if (r.Owner == (object)owner) r.done = true; }

		internal void Suspend(Wait w)
		{
			wait = w;
			if (!queued) { queued = true; s_All.Add(this); }
		}
		internal void Step()
		{
			if (done) return;
			var o = Owner;
			if ((object)o == null || o.m_Destroyed) { done = true; return; }
			var prev = Current; Current = this;
			wait = null;
			if (CW.Dev.Oracle.CallsOn) CW.Dev.Oracle.Call("coroutine", o, name);   // oracle
			try { machine.MoveNext(); }   // exceptions reach RoutineBuilder.SetException
			finally { Current = prev; }
		}
		bool Ready(bool endOfFrame)
		{
			var w = wait;
			if (w == null) return !endOfFrame;
			if (w.endOfFrame) return endOfFrame;
			if (endOfFrame) return false;
			if (w.routine != null) return w.routine.done;
			if (w.request != null) return w.request.isDone;
			if (w.operation != null) return w.operation.isDone;
			if (w.timer != null && !w.timer.fired && GameTime.timeScale > 0f) return false;   // the Godot timer has not run out yet
			return GameTime.time >= w.until;
		}
		/// UnityRuntime's coroutine slots (after Update, and at the end of the frame)
		internal static void RunAll(bool endOfFrame)
		{
			foreach (var r in s_All.ToArray())
			{
				if (r.done) continue;
				var o = r.Owner;
				if (!o || !o.gameObject.activeInHierarchy) continue;
				if (r.Ready(endOfFrame)) r.Step();
			}
			s_All.RemoveAll(r => r.done);
		}

		/// `await routine`: resumes once the routine has finished (or was stopped)
		public Wait.Awaiter GetAwaiter() => new Wait { routine = this }.GetAwaiter();
	}

	/// What a suspended routine waits for (the old yield values). `await Wait.Frame` = `yield return null`.
	public sealed class Wait
	{
		internal float until;
		internal UnityRuntime.GodotWait timer;
		internal bool endOfFrame;
		internal Routine routine;
		internal WebRequest request;
		internal AsyncOperation operation;

		/// next frame (`yield return null` / `yield return 0`)
		public static Wait Frame => new Wait();
		/// WaitForSeconds: Unity's scaled clock, on a Godot timer (UnityRuntime.GodotWait)
		public static Wait Seconds(float seconds) => new Wait { until = GameTime.time + seconds, timer = new UnityRuntime.GodotWait(seconds) };
		/// WaitForEndOfFrame
		public static Wait EndOfFrame => new Wait { endOfFrame = true };
		/// WaitForFixedUpdate: the IEnumerator scheduler resumed it in the next frame's coroutine slot; kept
		public static Wait FixedUpdate => new Wait();
		public static Wait For(WebRequest request) => new Wait { request = request };
		public static Wait For(AsyncOperation operation) => new Wait { operation = operation };

		public Awaiter GetAwaiter() => new Awaiter(this);
		public readonly struct Awaiter : INotifyCompletion
		{
			readonly Wait m_Wait;
			internal Awaiter(Wait w) { m_Wait = w; }
			public bool IsCompleted => false;   // a yield always suspends until the scheduler's next slot
			public void GetResult() { }
			public void OnCompleted(Action continuation) => throw new InvalidOperationException("await Wait outside an async Routine");
			internal Wait Value => m_Wait;
		}
	}


	public struct RoutineBuilder
	{
		Routine m_Routine;
		public static RoutineBuilder Create() => new RoutineBuilder { m_Routine = new Routine { parent = Routine.Current } };
		public Routine Task => m_Routine;
		public void Start<TSM>(ref TSM machine) where TSM : IAsyncStateMachine
		{
			var prev = Routine.Current; Routine.Current = m_Routine;
			try { machine.MoveNext(); }
			finally { Routine.Current = prev; }
		}
		public void SetStateMachine(IAsyncStateMachine machine) => m_Routine.machine = machine;
		public void SetResult() => m_Routine.done = true;
		public void SetException(Exception ex) { Log.Exception(ex); m_Routine.done = true; }
		public void AwaitOnCompleted<TA, TSM>(ref TA awaiter, ref TSM machine) where TA : INotifyCompletion where TSM : IAsyncStateMachine
		{
			if (awaiter is not Wait.Awaiter a) throw new InvalidOperationException("a Routine can only await Wait/Routine/WebRequest/AsyncOperation");
			m_Routine.machine ??= machine;   // boxed once; later steps run on the box
			m_Routine.Suspend(a.Value);
		}
		public void AwaitUnsafeOnCompleted<TA, TSM>(ref TA awaiter, ref TSM machine) where TA : ICriticalNotifyCompletion where TSM : IAsyncStateMachine
			=> AwaitOnCompleted(ref awaiter, ref machine);
	}
}

/// `await request` / `await operation` in game routines (global namespace: the game files do not import CW.Port)
public static class RoutineWaitExtensions
{
	public static CW.Port.Wait.Awaiter GetAwaiter(this CW.Port.WebRequest request) => CW.Port.Wait.For(request).GetAwaiter();
	public static CW.Port.Wait.Awaiter GetAwaiter(this CW.Port.AsyncOperation operation) => CW.Port.Wait.For(operation).GetAwaiter();
}
