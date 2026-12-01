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
			ProjectSettingsData.Load();
			UnityRuntime.GodotRoot = this;
			var world = new G.Node3D { Name = "UnityWorld" };
			AddChild(world);
			UnityRuntime.WorldRoot = world;
			AddChild(new CW.Net.NetNode { Name = "Net" });   // the network endpoint (REWRITE 3.6e): same path on every peer
			AddChild(new CW.Port.FramePhase { Name = "FrameMid", ProcessPriority = 500, Step = UnityRuntime.FrameMid });
			AddChild(new CW.Port.FramePhase { Name = "FrameAnimCatchUp", ProcessPriority = 551, Step = CW.Port.Animation.CatchUp });
			AddChild(new CW.Port.FramePhase { Name = "FrameParticles", ProcessPriority = 600, Step = UnityRuntime.FrameParticles });   // after the AnimationHosts (550)
			AddChild(new CW.Port.FramePhase { Name = "FrameEnd", ProcessPriority = 2000, Step = AfterFrame });
			var layer = new G.CanvasLayer { Name = "UnityGUI", Layer = 100 };
			AddChild(layer);
			CW.UI.UiRoot.Install(layer);   // the native UI (HISTORY.md (REWRITE) 3.7)
			ProcessPriority = -1000;
			UnityLoader.Init();
			LevelLoader.Init();
			CW.Port.LocalContent.Install();
			CW.Port.WinePlayerPrefs.Import();
			CW.Port.WebArchive.Install(G.OS.GetCmdlineUserArgs());
		}
		public override void _Ready()
		{
			StartAudioRec();
			// dev switch: --cw-scene <name> loads one converted scene directly; default = the game's own boot (splash)
			var args = G.OS.GetCmdlineUserArgs();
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
				AddChild(new CW.Port.Launcher { Name = "Launcher", Boot = () => SceneManagerShim.LoadLevel(level, false) });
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
		static readonly System.Reflection.FieldInfo s_FormsField = typeof(Forms).GetField("forms", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
		static string s_GameArgs;
		static readonly string s_LoginEmail = System.Environment.GetEnvironmentVariable("CW_LOGIN_EMAIL") is { Length: > 0 } le ? le : null;
		static readonly string s_LoginPass = System.Environment.GetEnvironmentVariable("CW_LOGIN_PASS") is { Length: > 0 } lp ? lp : null;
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
			if (s_Dedicated && !s_DedicatedSet && ConsoleSeen.ContainsKey("Login Finished") && CW.Port.Object.FindObjectOfType<Peer>() != null) { Peer.Dedicated = true; s_DedicatedSet = true; G.GD.Print("[cw] dedicated server mode"); }
			// dedicated: no player GUI (MainGUI reads Peer.ClientGame.LocalPlayer, which a dedicated server never has)
			if (s_DedicatedSet && CW.Port.Object.FindObjectOfType<Forms>() is { } fs && s_FormsField.GetValue(fs) is MonoEvented[] all)
				foreach (var f in all)
					if (f != null && f.GetType().Name.Contains("GUI") && f.isUpdating) { f.isUpdating = false; if (f is Form ff) ff.isRendering = false; }
			if (s_GameArgs != null)
			{
				foreach (var host in new CW.Port.MonoBehaviour[] { CW.Port.Object.FindObjectOfType<Main>(), CW.Port.Object.FindObjectOfType<SplashController>() })
				{
					var cla = host switch { Main m => m.commandLineArgs, SplashController sc => sc.commandLineArgs, _ => null };
					if (cla == null || cla.CmdLine.Contains(s_GameArgs)) continue;
					var merged = new CommandLineArgs(cla.CmdLine + " " + s_GameArgs);
					if (host is Main mm) mm.commandLineArgs = merged; else if (host is SplashController ss) ss.commandLineArgs = merged;
				}
			}
			dh?.TickC();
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
			// Application.runInBackground == false: Unity stops updating/rendering while the window is not focused
			if (!CW.Port.App.runInBackground && !m_Focused) return;
			if (DebugMode) FpsTick(delta);
			CW.Port.GameInput.BeginFrame();
			UnityRuntime.FrameRunning = true;
			UnityRuntime.FrameBegin(delta);   // Update / Mid / LateUpdate / End follow in Godot's process order (REWRITE 3.6c)
		}
		// --cw-debug: frame-time summary every 5 s (perf work: "[cw-fps] n frames, avg/max ms")
		readonly System.Collections.Generic.HashSet<G.Rid> m_Measured = new();
		int m_FpsN; double m_FpsSum, m_FpsMax, m_FpsT; ulong m_FpsLast;
		void FpsTick(double _)
		{
			ulong now = G.Time.GetTicksUsec(); double dt = m_FpsLast == 0 ? 0 : (now - m_FpsLast) / 1e6; m_FpsLast = now;   // wall clock (Godot caps delta)
			m_FpsN++; m_FpsSum += dt; m_FpsMax = System.Math.Max(m_FpsMax, dt); m_FpsT += dt;
			if (m_FpsT < 5.0) return;
			G.GD.Print($"[cw-fps] {m_FpsN} frames, avg {m_FpsSum / m_FpsN * 1000:F1} ms, max {m_FpsMax * 1000:F0} ms, cpu process {G.Performance.GetMonitor(G.Performance.Monitor.TimeProcess) * 1000:F1} ms, draws {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalDrawCallsInFrame)}, objects {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalObjectsInFrame)}, prims {G.Performance.GetMonitor(G.Performance.Monitor.RenderTotalPrimitivesInFrame)}, nodes {G.Performance.GetMonitor(G.Performance.Monitor.ObjectNodeCount)}, lights {CW.Port.LightBridge.LastCount}, mats built {CW.Port.GeneratedShaders.SharedBuilt} reused {CW.Port.GeneratedShaders.SharedReused} unshared {CW.Port.GeneratedShaders.Unshared}");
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
			CameraBridge.Sync(this);
			AudioBridge.SyncListener();   // after the camera stack exists (REWRITE 2.2)
			SceneVisuals.FitPending();
			CW.Port.LocalDataServer.Tick();
			FrameDriver();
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
