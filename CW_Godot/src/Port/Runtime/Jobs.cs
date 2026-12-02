using System;
using System.Threading;

namespace CW.Port
{
	/// REWRITE (4 cores, see REWRITE.md): the frame's data-parallel work runs on a fixed set of threads: the main thread plus
	/// `Workers - 1` dedicated workers. One job = `count` independent items; `Run` returns when every item is done, so callers
	/// keep the original frame order around it (gather on the main thread, run the pure part in parallel, write back in order).
	///
	/// `--cw-threads N` / `CW_THREADS=N` (default 4; 1 = everything on the main thread, the pre-rewrite path). Godot's own
	/// threads (render thread, WorkerThreadPool for Jolt/culling) are configured in project.godot, also for 4 cores.
	///
	/// Rules for an item body: no Godot API calls, no game code, no shared mutable state except what the item owns. Items are
	/// handed out in chunks by an atomic counter; the main thread takes part, so a job never waits for a sleeping worker
	/// before starting.
	internal static class Jobs
	{
		/// threads that run job items (main thread included); 1 = no workers
		internal static int Workers { get; private set; } = 1;
		static Thread[] s_Threads = Array.Empty<Thread>();
		static readonly object s_Lock = new();
		static Action<int> s_Body;
		static int s_Count, s_Next, s_Pending, s_Generation, s_Chunk;
		static Exception s_Error;
		static readonly ManualResetEventSlim s_Done = new(false);
		[ThreadStatic] static bool t_IsWorker;
		/// true on a job worker or while the main thread runs job items: code shared with the serial path uses it to skip
		/// caches that are not thread-safe
		[ThreadStatic] internal static bool InJob;

		[ThreadStatic] static bool t_IsMain;
		/// the Godot main thread (where Init ran): the only thread that may call Godot or game code
		internal static bool IsMainThread => t_IsMain;
		internal static void Init(string[] args)
		{
			t_IsMain = true;
			int n = 4;
			var env = System.Environment.GetEnvironmentVariable("CW_THREADS");
			if (int.TryParse(env, out var e)) n = e;
			int i = Array.IndexOf(args, "--cw-threads");
			if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var a)) n = a;
			Start(Math.Clamp(n, 1, Math.Max(1, System.Environment.ProcessorCount)));
		}

		static void Start(int n)
		{
			Workers = n;
			s_Threads = new Thread[n - 1];
			for (int k = 0; k < s_Threads.Length; k++)
			{
				s_Threads[k] = new Thread(WorkerLoop) { IsBackground = true, Name = $"CW Job {k + 1}", Priority = System.Threading.ThreadPriority.AboveNormal };
				s_Threads[k].Start();
			}
			if (!System.Runtime.GCSettings.IsServerGC)
				Godot.GD.Print("[threads] .NET workstation GC: start the game with CW_Godot/play.sh (or DOTNET_gcServer=1 DOTNET_GCHeapCount=4) for parallel garbage collection");
			Godot.GD.Print($"[threads] {n} job threads (main + {n - 1} workers), {System.Environment.ProcessorCount} CPUs, render thread {(RenderThread.Separate ? "separate" : "main")}, GC {(System.Runtime.GCSettings.IsServerGC ? "server" : "workstation")}");
		}

		/// runs body(0..count-1), in parallel when there are workers and enough items; returns after all items finished.
		/// Exceptions from items are rethrown here (the first one).
		/// chunk: items handed out per take (0 = count / (threads * 4))
		internal static void Run(int count, Action<int> body, int minParallel = 2, int chunk = 0)
		{
			if (count <= 0) return;
			if (Workers <= 1 || count < minParallel || t_IsWorker || InJob)
			{
				bool was = InJob; InJob = true;
				try { for (int i = 0; i < count; i++) body(i); }
				finally { InJob = was; }
				return;
			}
			lock (s_Lock)
			{
				s_Body = body; s_Count = count; s_Next = 0; s_Error = null;
				s_Chunk = chunk > 0 ? chunk : Math.Max(1, count / (Workers * 4));
				s_Pending = Workers;   // workers + main thread each decrement once
				s_Done.Reset();
				Interlocked.Increment(ref s_Generation);
				Monitor.PulseAll(s_Lock);
			}
			InJob = true;
			try { Drain(); }
			finally { InJob = false; }
			if (Interlocked.Decrement(ref s_Pending) != 0) s_Done.Wait();
			s_Body = null;
			if (s_Error is { } ex) { s_Error = null; System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw(); }
		}

		static void Drain()
		{
			var body = s_Body; int count = s_Count, chunk = s_Chunk;
			while (true)
			{
				int start = Interlocked.Add(ref s_Next, chunk) - chunk;
				if (start >= count) return;
				int end = Math.Min(count, start + chunk);
				for (int i = start; i < end; i++)
				{
					try { body(i); }
					catch (Exception ex) { Interlocked.CompareExchange(ref s_Error, ex, null); }
				}
			}
		}

		static void WorkerLoop()
		{
			t_IsWorker = true; InJob = true;
			int seen = 0;
			while (true)
			{
				// short spin first: jobs come in bursts within a frame, a sleeping thread takes ~50 us to wake
				var sw = new SpinWait();
				while (Volatile.Read(ref s_Generation) == seen && !sw.NextSpinWillYield) sw.SpinOnce(-1);
				lock (s_Lock) { while (s_Generation == seen) Monitor.Wait(s_Lock); seen = s_Generation; }
				Drain();
				if (Interlocked.Decrement(ref s_Pending) == 0) s_Done.Set();
			}
		}
	}
}
