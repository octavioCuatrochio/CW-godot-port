using System;
using System.Linq;
using G = Godot;
using CW.Port;
using CW.UI;

namespace CW
{
	/// Godot autoload: hosts the Unity player loop and the native UI layer.
	public partial class CWBoot : G.Node
	{
		internal static bool DebugMode;   // --cw-debug
		public static CWBoot Instance { get; private set; }
		public override void _EnterTree()
		{
			Instance = this;
			// numbers as the game was written for (1.5, not 1,5): the game and the port parse and print with the current
			// culture in places. Desktop .NET runs here with the invariant culture; on Android, .NET takes the device's locale
			System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
			System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
			LoadResourcePacks(CW.Port.CmdLine.UserArgs);   // before anything loads a resource
			ApplyEnvArgs(CW.Port.CmdLine.UserArgs);   // before anything reads the environment
			ProjectSettingsData.Load();
			CW.Port.Texture2D.PixelsSelfTest();   // CW_PIXELS_CHECK=1 only (HOTSPOTS H32)
			CW.Port.Jobs.Init(CW.Port.CmdLine.UserArgs);   // REWRITE.md: job threads for the frame's parallel stages
			UnityRuntime.GodotRoot = this;
			var world = new G.Node3D { Name = "UnityWorld" };
			AddChild(world);
			UnityRuntime.WorldRoot = world;
			// REWRITE.md: the behaviour/animation host phases (HostScheduler). The Update driver is the first priority-0 node in
			// tree order (before the world, as the world's hosts were); the other two are alone at their priorities.
			var upd = new CW.Port.FramePhase { Name = "FrameUpdate", ProcessPriority = CW.Port.BehaviourNode.UpdatePriority, Step = () => CW.Port.HostScheduler.Run(CW.Port.HostScheduler.Update) };
			AddChild(upd); MoveChild(upd, 0);
			AddChild(new CW.Port.FramePhase { Name = "FrameAnimation", ProcessPriority = CW.Port.AnimationHost.Priority, Step = () => CW.Port.HostScheduler.Run(CW.Port.HostScheduler.Anim) });
			AddChild(new CW.Port.FramePhase { Name = "FrameLateUpdate", ProcessPriority = CW.Port.BehaviourNode.LatePriority, Step = () => CW.Port.HostScheduler.Run(CW.Port.HostScheduler.Late) });
			AddChild(new CW.Net.NetNode { Name = "Net" });   // the network endpoint (REWRITE 3.6e): same path on every peer
			AddChild(new CW.Port.FramePhase { Name = "FrameMid", ProcessPriority = 500, Step = () => { PhaseClock.Mark(2); UnityRuntime.FrameMid(); PhaseClock.Mark(3); } });
			AddChild(new CW.Port.FramePhase { Name = "FrameAnimCatchUp", ProcessPriority = 551, Step = () => { CW.Port.Animation.CatchUp(); PhaseClock.Mark(4); } });
			AddChild(new CW.Port.FramePhase { Name = "FrameParticles", ProcessPriority = 600, Step = () => { UnityRuntime.FrameParticles(); PhaseClock.Mark(5); } });   // after the AnimationHosts (550)
			AddChild(new CW.Port.FramePhase { Name = "FrameEnd", ProcessPriority = 2000, Step = () => { PhaseClock.Mark(6); AfterFrame(); PhaseClock.Mark(7); CW.Net.GameNet.PaceFrame(); } });   // dedicated: the rest of the frame, serving the network (outside the phase clock)
			var layer = new G.CanvasLayer { Name = "UnityGUI", Layer = 100 };
			AddChild(layer);
			CW.UI.UiRoot.Install(layer);   // the native UI (HISTORY.md (REWRITE) 3.7)
			ProcessPriority = -1000;
			UnityLoader.Init();
			LevelLoader.Init();
			CW.Port.LocalContent.Install();
			CW.Port.WinePlayerPrefs.Import();
			CW.Port.WebArchive.Install(CW.Port.CmdLine.UserArgs);
		}
		/// `--cw-env KEY=VALUE` and `--cw-env-file PATH` (KEY=VALUE lines, # comments): environment variables for platforms
		/// that start the game without an environment: the Android match server (MatchServer/android_run.sh starts it with
		/// `am start ... --esa command_line_params`), which needs CW_LOGIN_EMAIL/PASS, CW_CONVERTED_ROOT, CW_CDN_DIR...
		/// Secrets go in the file: Android prints the command line to its log.
		static void ApplyEnvArgs(string[] args)
		{
			static void Set(string kv)
			{
				int eq = kv.IndexOf('=');
				if (eq > 0) System.Environment.SetEnvironmentVariable(kv.Substring(0, eq).Trim(), kv.Substring(eq + 1).Trim());
			}
			for (int k = 0; k + 1 < args.Length; k++)
			{
				if (args[k] == "--cw-env") Set(args[++k]);
				else if (args[k] == "--cw-env-file")
				{
					string path = args[++k];
					try { foreach (var line in System.IO.File.ReadAllLines(path)) if (!line.TrimStart().StartsWith('#')) Set(line); }
					catch (Exception e) { G.GD.PrintErr("[boot] --cw-env-file " + path + ": " + e.Message); }
				}
			}
		}

		/// `--cw-resource-pack PATH`: the game's resources from a .pck outside the executable. The Android match server's
		/// APK holds only main.tscn and this script (export preset "Match Server (Android app)"): the 5 GB of maps can't go
		/// in an APK, and Godot's official templates refuse `--main-pack` from outside the app (built without path overrides)
		static void LoadResourcePacks(string[] args)
		{
			for (int k = 0; k + 1 < args.Length; k++)
			{
				if (args[k] != "--cw-resource-pack") continue;
				string path = args[++k];
				bool ok = G.ProjectSettings.LoadResourcePack(path, true);
				G.GD.Print("[boot] resource pack " + path + (ok ? " loaded" : " could NOT be loaded"));
			}
		}

		public override void _Ready()
		{
			StartAudioRec();
			// dev switch: --cw-scene <name> loads one converted scene directly; default = the game's own boot (splash)
			var args = CW.Port.CmdLine.UserArgs;
			if (G.DisplayServer.GetName() == "headless")
			{
				var eargs = G.OS.GetCmdlineArgs(); int ri = System.Array.IndexOf(eargs, "--resolution");
				var wh = (ri >= 0 && ri + 1 < eargs.Length ? eargs[ri + 1] : "1366x768").Split('x');
				CW.Port.Display.HeadlessSize = new G.Vector2I(int.Parse(wh[0]), int.Parse(wh[1]));
			}
			else
			{
				// windowed play: the window is freely resizable (the menu re-lays out from the window size every frame);
				// below 800x600 the original fixed-size forms no longer fit
				G.DisplayServer.WindowSetFlag(G.DisplayServer.WindowFlags.ResizeDisabled, false);
				G.DisplayServer.WindowSetMinSize(new G.Vector2I(800, 600));
			}
			// game run modes: --cw-dedicated (the original's dedicated-server path) and --cw-game-args "<args>" (the game's own
			// command-line switches); test tooling goes to the dev harness (Port/Dev), added only when a test switch is given
			for (int k = 0; k < args.Length; k++)
			{
				if (args[k] == "--cw-dedicated") { s_Dedicated = true; AnyConsole = true; }
				if (args[k] == "--cw-game-args" && k + 1 < args.Length) s_GameArgs = args[k + 1];
				// HISTORY.md (CONVERTER): the bundle converter's test over a folder of CDN bundles, then quit
				if (args[k] == "--cw-convert-test") { CW.Port.Bundles.ConvertTest.Run(k + 1 < args.Length ? args[k + 1] : null); GetTree().Quit(); return; }
			}
			if (CW.Dev.DevHarness.Wanted(args))
			{
				var dh = new CW.Dev.DevHarness { Name = "DevHarness" }; CW.Dev.DevHarness.Instance = dh; AddChild(dh);
				dh.ParseEarly(args);
			}
			if (System.Array.IndexOf(args, "--cw-debug") >= 0)
			{
				DebugMode = true;
				CVars.d_showerror = true;
				// game code catches and routes most exceptions to its in-game console; surface them in the Godot log
				System.AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
				{
					if (e.Exception is System.Reflection.TargetInvocationException || e.Exception is UiExitException) return;
					G.GD.PrintErr("[first-chance] " + e.Exception.GetType().Name + ": " + e.Exception.Message + "\n" + new System.Diagnostics.StackTrace(1, true).ToString().Split('\n').Take(6).Aggregate((a, b) => a + "\n" + b));
				};
			} // the game's own switch: log caught exceptions
			int i = System.Array.IndexOf(args, "--cw-scene");
			string level = i >= 0 && i + 1 < args.Length ? args[i + 1] : "splash";
			// a player's start: the launcher (file check / download, server choice, login) boots the game when they log in
			if (CW.Port.Launcher.Wanted(args, s_Dedicated, s_LoginPass != null))
				AddChild(new CW.Port.Launcher { Name = "Launcher", Boot = () => { ProjectSettingsData.Load(); CW.UI.UiAssets.Retry(); SceneManagerShim.LoadLevel(level, false); } });   // settings, UI pictures: converted by now
			else
				SceneManagerShim.LoadLevel(level, false);
			CW.Dev.DevHarness.Instance?.Parse(args);
		}
		/// game console lines seen so far (text -> real time first seen): the game root mirrors the in-game console; the dev
		/// harness's "@<text>+<s>" triggers and the dedicated path read it. Other shim code reports moments with Event().
		internal static readonly System.Collections.Generic.Dictionary<string, float> ConsoleSeen = new();
		internal static bool AnyConsole;
		public static void Event(string text) => ConsoleSeen.TryAdd(text, CW.Port.GameTime.realtimeSinceStartup);
		static bool s_Dedicated, s_DedicatedSet;
		/// HOTSPOTS S01-S08: `--cw-dedicated` (known from the command line at boot; Peer.Dedicated is only set after the
		/// login). A dedicated server renders and plays nothing: visual-only work is skipped where this is checked.
		internal static bool Dedicated => s_Dedicated;
		static readonly System.Reflection.FieldInfo s_FormsField = typeof(Forms).GetField("forms", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
		static string s_GameArgs;
		// read when first used, not when the class loads: --cw-env / --cw-args-file set them in _EnterTree (Android server)
		static string s_LoginEmail => System.Environment.GetEnvironmentVariable("CW_LOGIN_EMAIL") is { Length: > 0 } le ? le : null;
		static string s_LoginPass => System.Environment.GetEnvironmentVariable("CW_LOGIN_PASS") is { Length: > 0 } lp ? lp : null;
		static readonly System.Reflection.FieldInfo s_PassField = typeof(PopupGUI).GetField("_pass", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
		static readonly System.Reflection.FieldInfo s_UseHashed = typeof(PopupGUI).GetField("_useHashedPass", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
		readonly System.Collections.Generic.HashSet<object> m_SeenLog = new();
		/// per frame, where the dev driver ran: harness steps and the game's own steps in their original order
		void FrameDriver()
		{
			var dh = CW.Dev.DevHarness.Instance;
			dh?.TickA();
			// --cw-debug: mirror the game's own in-game console (Console.Entries) into the Godot log
			if ((DebugMode || AnyConsole) && CW.Port.Object.FindObjectOfType(typeof(Console)) != null && SingletoneForm<Console>.Instance != null)
				try
				{
					foreach (var le in Console.Entries)
						if (m_SeenLog.Add(le))
						{
							string line = le.text.Split('\n')[0];
							ConsoleSeen.TryAdd(line.Trim(), CW.Port.GameTime.realtimeSinceStartup);
							if (DebugMode) G.GD.Print($"[game {CW.Port.GameTime.realtimeSinceStartup:F1}s] " + line);
						}
				}
				catch (System.NullReferenceException) { }   // console form not created yet
			// HOTSPOTS S13: the console keeps its last 128 entries; the seen set kept every entry of the whole uptime
			if (m_SeenLog.Count > 1024) try { m_SeenLog.IntersectWith(Console.Entries); } catch (System.NullReferenceException) { }
			dh?.TickB();
			// CW_LOGIN_PASS (env only, never stored): a fresh password login when the saved session token expired. Fills the
			// login dialog's password field like typing (PopupGUI._pass, PassHashed=false) until the login has been sent;
			// the server's new sessionHash is then saved to PlayerPrefs by InitUser as usual.
			// CW_LOGIN_EMAIL (env): log in as another account (test instances / LAN players on one machine)
			if (s_LoginEmail != null && !Main.StandaloneLogined && Main.StandaloneMail != s_LoginEmail) Main.StandaloneMail = s_LoginEmail;
			if (s_LoginPass != null && !Main.StandaloneLogined)
			{
				var pg = CW.Port.Object.FindObjectOfType<PopupGUI>();
				if (pg != null) { Main.PassHashed = false; s_PassField.SetValue(pg, s_LoginPass); s_UseHashed.SetValue(pg, false); }
			}
			// dedicated (MatchServer/): nobody clicks Sign In, so send the login popup's own login as soon as it can be sent
			// (SendStandaloneLogin returns false until then, and again during its 2 s retry cooldown after a failure)
			// (after the game's "Login" step plus the same 1.5 s the test scripts waited before clicking: Main has built Login)
			if (s_Dedicated && !Main.StandaloneLogined && ConsoleSeen.TryGetValue("Login", out float loginAt) && CW.Port.GameTime.realtimeSinceStartup - loginAt > 1.5f
				&& CW.Port.Object.FindObjectOfType<PopupGUI>() is { } dpg && dpg.SendStandaloneLogin())
				G.GD.Print($"[cw] dedicated: login sent as {Main.StandaloneMail}");
			// set after the login (Main.Init must still build the GUI for the login popup) and before Login.OnInitUserSuccess,
			// which then runs LoadProfile.ServerInit instead of the player's menu
			if (s_Dedicated && !s_DedicatedSet && ConsoleSeen.ContainsKey("Login Finished") && CW.Port.Object.FindObjectOfType<Peer>() != null) { Peer.Dedicated = true; s_DedicatedSet = true; Main.AddDatabaseRequest<LoadModInfo>(); Main.AddDatabaseRequest<LoadWeaponModsInfo>(); CW.Port.App.NetPaced = !CW.Net.GameNet.Raknet; CW.Port.App.targetFrameRate = CVars.s_tfr; try { System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; } catch (PlatformNotSupportedException) { }   /* Mono (Android) */ G.GD.Print($"[cw] dedicated server mode, {CVars.s_tfr} fps, GC {System.Runtime.GCSettings.LatencyMode}"); }   // mod tables: the client fills them from main_load, which the game skips on a dedicated server; without them the server treated no weapon as modable (no mod effects on spread/recoil, unlike the client) and aiming a modded gun threw in Utility.StringToMods (NRE aborts the rest of the tick's player loop)   // REWRITE.md: GC SustainedLowLatency: no blocking full collections while memory allows (one took 680 ms on a 1.8 GB heap, a server stall every player feels); the original dedicated build had Peer._dedicated set from the start, so Globals' init capped it at s_tfr (20 fps; game ticks stay at g_tickrate); the port sets the flag after login, when that init has already taken the client branch (uncapped)
			// dedicated: no player GUI (MainGUI reads Peer.ClientGame.LocalPlayer, which a dedicated server never has)
			if (s_DedicatedSet && CW.Port.Object.FindObjectOfType<Forms>() is { } fs && s_FormsField.GetValue(fs) is MonoEvented[] all)
				foreach (var f in all)
					if (f != null && f.GetType().Name.Contains("GUI") && f.isUpdating) { f.isUpdating = false; if (f is Form ff) ff.isRendering = false; }
			if (s_GameArgs != null)
			{
				MergeGameArgs(CW.Port.Object.FindObjectOfType<Main>());   // HOTSPOTS S13: no array per frame
				MergeGameArgs(CW.Port.Object.FindObjectOfType<SplashController>());
			}
			dh?.TickC();
		}
		static void MergeGameArgs(CW.Port.MonoBehaviour host)
		{
			var cla = host switch { Main m => m.commandLineArgs, SplashController sc => sc.commandLineArgs, _ => null };
			if (cla == null || cla.CmdLine.Contains(s_GameArgs)) return;
			var merged = new CommandLineArgs(cla.CmdLine + " " + s_GameArgs);
			if (host is Main mm) mm.commandLineArgs = merged; else if (host is SplashController ss) ss.commandLineArgs = merged;
		}
		public override void _Input(G.InputEvent e)
		{
			// the launcher sits on top of the booting game: its clicks and typing must not reach the game's GUI underneath
			if (CW.Port.Launcher.Instance != null) return;
			CW.Port.GameInput.HandleGodotEvent(e);
		}
		bool m_Focused = true;
		public override void _Process(double delta)
		{
			CW.Port.HostScheduler.BeginPass(GetTree());   // Godot's process-pass snapshot point (CWBoot runs first)
			// Application.runInBackground == false: Unity stops updating/rendering while the window is not focused
			if (!CW.Port.App.runInBackground && !m_Focused) return;
			if (DebugMode) FpsTick(delta);
			PhaseClock.Mark(0);
			CW.Port.GameInput.BeginFrame();
			UnityRuntime.FrameRunning = true;
			UnityRuntime.FrameBegin(CW.Dev.Oracle.Clock ? CW.Dev.Oracle.FrameSeconds : delta);   // --cw-oracle-clock: exactly 50 ms per frame
			PhaseClock.Mark(1);   // Update / Mid / LateUpdate / End follow in Godot's process order (REWRITE 3.6c)
		}
		// --cw-debug: frame-time summary every 5 s (perf work: "[cw-fps] n frames, avg/max ms")
		readonly System.Collections.Generic.HashSet<G.Rid> m_Measured = new();
		int m_FpsN; double m_FpsSum, m_FpsMax, m_FpsT, m_FpsT5 = 5; ulong m_FpsLast; long m_LastAlloc;
		void FpsTick(double _)
		{
			ulong now = G.Time.GetTicksUsec(); double dt = m_FpsLast == 0 ? 0 : (now - m_FpsLast) / 1e6; m_FpsLast = now;   // wall clock (Godot caps delta)
			m_FpsN++; m_FpsSum += dt; m_FpsMax = System.Math.Max(m_FpsMax, dt); m_FpsT += dt;
			if (m_FpsT < 5.0) return;
			m_FpsT5 = m_FpsT;
			G.GD.Print($"[cw-fps] {m_FpsN} frames, avg {m_FpsSum / m_FpsN * 1000:F1} ms, max {m_FpsMax * 1000:F0} ms, cpu process {(G.Performance.GetMonitor(G.Performance.Monitor.TimeProcess) - CW.Net.GameNet.LastPaceWait) * 1000:F1} ms, draws {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalDrawCallsInFrame)}, objects {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalObjectsInFrame)}, prims {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalPrimitivesInFrame)}, nodes {G.Performance.GetMonitor(G.Performance.Monitor.ObjectNodeCount)}, lights {CW.Port.LightBridge.LastCount}, mats built {CW.Port.GeneratedShaders.SharedBuilt} reused {CW.Port.GeneratedShaders.SharedReused} unshared {CW.Port.GeneratedShaders.Unshared}");
			G.GD.Print("[cw-phase] animation ms/frame: " + CW.Port.AnimationBatch.TimeReport(m_FpsN));
			if (CW.Port.ClipBake.Report() is { } bake) G.GD.Print(bake);
			if (!CW.Port.Display.Headless) G.GD.Print(CW.Port.ShadowCache.Report());
			G.GD.Print("[cw-phase] main-thread ms/frame: " + PhaseClock.Report());
			if (System.Environment.GetEnvironmentVariable("CW_PROC_PROBE") == "1")
			{
				// REWRITE.md probe: every processing node in the tree, by class / priority / process+internal, in tree order runs
				var counts = new System.Collections.Generic.Dictionary<string, int>(); var runs = new System.Text.StringBuilder(); string last = null; int run = 0;
				void P(G.Node n)
				{
					bool proc = n.IsProcessing(), intern = n.IsProcessingInternal();
					if (proc || intern)
					{
						string k = $"{n.GetClass()}/{(n.GetScript().Obj is G.Script s ? System.IO.Path.GetFileNameWithoutExtension(s.ResourcePath) : "-")} prio {n.ProcessPriority}{(proc ? " process" : "")}{(intern ? " internal" : "")}{(n.IsInsideTree() && UnityRuntime.WorldRoot.IsAncestorOf(n) ? " world" : "")}";
						counts[k] = (counts.TryGetValue(k, out var cv) ? cv : 0) + 1;
						if (k != last) { if (last != null) runs.Append($"{last} x{run}\n"); last = k; run = 0; }
						run++;
					}
					foreach (var c in n.GetChildren(true)) P(c);
				}
				P(GetTree().Root);
				runs.Append($"{last} x{run}");
				foreach (var kv in counts) G.GD.Print($"[proc-probe] {kv.Value,5} {kv.Key}");
				System.IO.File.WriteAllText(System.Environment.GetEnvironmentVariable("CW_PROC_PROBE_OUT") ?? "/dev/null", runs.ToString());
			}
			{
				long alloc = System.GC.GetTotalAllocatedBytes(); var gi = System.GC.GetGCMemoryInfo();
				G.GD.Print($"[cw-gc] allocated {(alloc - m_LastAlloc) / 1048576.0 / m_FpsT5:F1} MB/s, gen0 {System.GC.CollectionCount(0)} gen1 {System.GC.CollectionCount(1)} gen2 {System.GC.CollectionCount(2)}, heap {gi.HeapSizeBytes / 1048576} MB, pause total {System.GC.GetTotalPauseDuration().TotalMilliseconds:F0} ms, server {System.Runtime.GCSettings.IsServerGC} latency {System.Runtime.GCSettings.LatencyMode}");
				m_LastAlloc = alloc;
			}
			G.GD.Print($"[cw-churn] behaviour hosts created {CW.Port.BehaviourNode.Created}, host order refetches {CW.Port.HostScheduler.Refetches} (checked {CW.Port.HostScheduler.Checked}, mismatched {CW.Port.HostScheduler.CheckMismatch}), game objects {CW.Port.UnityRuntime.s_CompStamp}, find-check {CW.Port.UnityRuntime.s_FindChecked} mismatched {CW.Port.UnityRuntime.s_FindMismatch}");
			G.GD.Print($"[cw-jobs] threads {CW.Port.Jobs.Workers}, animation batches {CW.Port.AnimationBatch.Batches} poses {CW.Port.AnimationBatch.Poses} parallel {CW.Port.AnimationBatch.Parallel}, verified {CW.Port.AnimationBatch.VerifiedChannels} mismatched {CW.Port.AnimationBatch.VerifyMismatch} (vs exact curves: max {CW.Port.AnimationBatch.VerifyMaxDeg:F4} deg, {CW.Port.AnimationBatch.VerifyMaxPos * 1000:F3} mm); particle vertices verified {CW.Port.ParticleSystem.VerifiedVerts} mismatched {CW.Port.ParticleSystem.VerifyMismatch}; unchanged pose writes skipped {CW.Port.Transform.SkippedWrites}");
			m_FpsN = 0; m_FpsSum = m_FpsMax = m_FpsT = 0;
			var vps = new System.Text.StringBuilder();
			void Walk(G.Node n) { foreach (var c in n.GetChildren()) { if (c is G.SubViewport sv && sv.RenderTargetUpdateMode != G.SubViewport.UpdateMode.Disabled) vps.Append($" {sv.Name}:{sv.Size.X}x{sv.Size.Y}{(sv.Disable3D ? "/2d" : "")}{(sv.RenderTargetUpdateMode == G.SubViewport.UpdateMode.Always ? "" : "/" + sv.RenderTargetUpdateMode)}{VpTime(sv)}"); Walk(c); } }
			// perf work: render time per viewport (CPU submit ms / GPU ms, last frame), measured from the next report on
			string VpTime(G.Viewport v)
			{
				var rid = v.GetViewportRid();
				if (!m_Measured.Add(rid)) return $" [{G.RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid):F1}/{G.RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid):F1}ms]";
				G.RenderingServer.ViewportSetMeasureRenderTime(rid, true); return "";
			}
			vps.Append(" root" + VpTime(GetTree().Root));
			Walk(GetTree().Root);
			G.GD.Print("[cw-fps] viewports:" + vps);
		}
		/// the end of the Unity frame (FramePhase "End", after every LateUpdate host)
		void AfterFrame()
		{
			UnityRuntime.FrameRunning = false;
			UnityRuntime.FrameEnd();
			PhysicsBridge.SyncAll();
			AudioBridge.SyncZones();
			AudioBridge.SyncRolloff();
			AudioBridge.SyncFilters();
			UnityRuntime.EndOfFrame();
			SceneVisuals.FlushChangedMeshes();   // HOTSPOTS H05: script mesh edits of this frame, one upload each
			if (!CW.Port.Display.Headless) CameraBridge.Sync(this);   // REWRITE.md: nothing renders headless
			AudioBridge.SyncListener();   // after the camera stack exists (REWRITE 2.2)
			SceneVisuals.FitPending();
			CW.Port.LocalDataServer.Tick();
			FrameDriver();
			CW.Port.ShadowCache.Commit();   // last: which spot/point shadow faces render this frame (all changes are in)
			if (UnityRuntime.QuitRequested) { CW.Port.LoadTiming.Print("quit"); SaveAudioRec(); UnityRuntime.ApplicationQuit(); GetTree().Quit(); }
		}
		static G.AudioEffectRecord s_Rec;
		/// CW_AUDIO_REC: start recording the Master bus
		internal static void StartAudioRec()
		{
			if (CW.Dev.DevFlags.AudioRec == null || s_Rec != null) return;
			s_Rec = new G.AudioEffectRecord { Format = G.AudioStreamWav.FormatEnum.Format16Bits };
			G.AudioServer.AddBusEffect(0, s_Rec);
			s_Rec.SetRecordingActive(true);
		}
		static void SaveAudioRec()
		{
			if (s_Rec == null) return;
			var wav = s_Rec.GetRecording(); s_Rec.SetRecordingActive(false);
			var err = wav?.SaveToWav(CW.Dev.DevFlags.AudioRec);
			G.GD.Print($"[audio-rec] {CW.Dev.DevFlags.AudioRec}: {(wav == null ? "no audio" : err.ToString())}");
		}
		public override void _Notification(int what)
		{
			// window close button: Godot quits right after this notification (auto_accept_quit), so run Unity's quit sequence now
			if (what == NotificationWMCloseRequest) UnityRuntime.ApplicationQuit();
			else if (what == G.Node.NotificationApplicationFocusIn) m_Focused = true;
			else if (what == G.Node.NotificationApplicationFocusOut) m_Focused = false;
		}
	}
}

namespace CW
{
	/// REWRITE.md: main-thread wall time of the Unity frame's phases (--cw-debug, "[cw-phase]"), averaged per frame
	internal static class PhaseClock
	{
		static readonly string[] Names = { "begin+fixed", "update", "mid", "animation", "particles", "late", "end" };
		static readonly long[] s_Stamp = new long[8];
		static readonly double[] s_Sum = new double[7];
		static int s_Frames;
		internal static void Mark(int i)
		{
			if (!CWBoot.DebugMode) return;
			s_Stamp[i] = System.Diagnostics.Stopwatch.GetTimestamp();
			if (i == 0 || s_Stamp[i - 1] == 0) return;
			s_Sum[i - 1] += (s_Stamp[i] - s_Stamp[i - 1]) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			if (i == 7) { s_Frames++; System.Array.Clear(s_Stamp); }
		}
		internal static string Report()
		{
			if (s_Frames == 0) return "-";
			var sb = new System.Text.StringBuilder(); double tot = 0;
			for (int i = 0; i < 7; i++) { double v = s_Sum[i] / s_Frames; tot += v; sb.Append($"{Names[i]} {v:F2}, "); s_Sum[i] = 0; }
			sb.Append($"total {tot:F2}"); s_Frames = 0; return sb.ToString();
		}
	}
}
