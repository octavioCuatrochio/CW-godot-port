using System;
using System.Linq;
using G = Godot;
using UnityEngine;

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
			AddChild(new CW.Port.FramePhase { Name = "FrameAnimCatchUp", ProcessPriority = 551, Step = UnityEngine.Animation.CatchUp });
			AddChild(new CW.Port.FramePhase { Name = "FrameParticles", ProcessPriority = 600, Step = UnityRuntime.FrameParticles });   // after the AnimationHosts (550)
			AddChild(new CW.Port.FramePhase { Name = "FrameEnd", ProcessPriority = 2000, Step = AfterFrame });
			var layer = new G.CanvasLayer { Name = "UnityGUI", Layer = 100 };
			AddChild(layer);
			CW.UI.UiRoot.Install(layer);   // the native UI (REWRITE.md 3.7)
			ProcessPriority = -1000;
			UnityLoader.Init();
			LevelLoader.Init();
			CW.Port.LocalContent.Install();
			CW.Port.WinePlayerPrefs.Import();
			CW.Port.WebArchive.Install(G.OS.GetCmdlineUserArgs());
		}
		public override void _Ready()
		{
			// dev switch: --cw-scene <name> loads one converted scene directly; default = the game's own boot (splash)
			var args = G.OS.GetCmdlineUserArgs();
			if (G.DisplayServer.GetName() == "headless")
			{
				var eargs = G.OS.GetCmdlineArgs(); int ri = System.Array.IndexOf(eargs, "--resolution");
				var wh = (ri >= 0 && ri + 1 < eargs.Length ? eargs[ri + 1] : "1366x768").Split('x');
				UnityEngine.Screen.HeadlessSize = new G.Vector2I(int.Parse(wh[0]), int.Parse(wh[1]));
			}
			// game run modes: --cw-dedicated (the original's dedicated-server path) and --cw-game-args "<args>" (the game's own
			// command-line switches); test tooling goes to the dev harness (Port/Dev), added only when a test switch is given
			for (int k = 0; k < args.Length; k++)
			{
				if (args[k] == "--cw-dedicated") { s_Dedicated = true; AnyConsole = true; }
				if (args[k] == "--cw-game-args" && k + 1 < args.Length) s_GameArgs = args[k + 1];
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
					if (e.Exception is System.Reflection.TargetInvocationException || e.Exception is ExitGUIException) return;
					G.GD.PrintErr("[first-chance] " + e.Exception.GetType().Name + ": " + e.Exception.Message + "\n" + new System.Diagnostics.StackTrace(1, true).ToString().Split('\n').Take(6).Aggregate((a, b) => a + "\n" + b));
				};
			} // the game's own switch: log caught exceptions
			int i = System.Array.IndexOf(args, "--cw-scene");
			string level = i >= 0 && i + 1 < args.Length ? args[i + 1] : "splash";
			UnityEngine.Application.LoadLevel(level);
			CW.Dev.DevHarness.Instance?.Parse(args);
		}
		/// game console lines seen so far (text -> real time first seen): the game root mirrors the in-game console; the dev
		/// harness's "@<text>+<s>" triggers and the dedicated path read it. Other shim code reports moments with Event().
		internal static readonly System.Collections.Generic.Dictionary<string, float> ConsoleSeen = new();
		internal static bool AnyConsole;
		public static void Event(string text) => ConsoleSeen.TryAdd(text, UnityEngine.Time.realtimeSinceStartup);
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
			if ((DebugMode || AnyConsole) && UnityEngine.Object.FindObjectOfType(typeof(Console)) != null && SingletoneForm<Console>.Instance != null)
				try
				{
					foreach (var le in Console.Entries)
						if (m_SeenLog.Add(le))
						{
							string line = le.text.Split('\n')[0];
							ConsoleSeen.TryAdd(line.Trim(), UnityEngine.Time.realtimeSinceStartup);
							if (DebugMode) G.GD.Print($"[game {UnityEngine.Time.realtimeSinceStartup:F1}s] " + line);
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
				var pg = UnityEngine.Object.FindObjectOfType<PopupGUI>();
				if (pg != null) { Main.PassHashed = false; s_PassField.SetValue(pg, s_LoginPass); s_UseHashed.SetValue(pg, false); }
			}
			// set after the login (Main.Init must still build the GUI for the login popup) and before Login.OnInitUserSuccess,
			// which then runs LoadProfile.ServerInit instead of the player's menu
			if (s_Dedicated && !s_DedicatedSet && ConsoleSeen.ContainsKey("Login Finished") && UnityEngine.Object.FindObjectOfType<Peer>() != null) { Peer.Dedicated = true; s_DedicatedSet = true; G.GD.Print("[cw] dedicated server mode"); }
			// dedicated: no player GUI (MainGUI reads Peer.ClientGame.LocalPlayer, which a dedicated server never has)
			if (s_DedicatedSet && UnityEngine.Object.FindObjectOfType<Forms>() is { } fs && s_FormsField.GetValue(fs) is MonoEvented[] all)
				foreach (var f in all)
					if (f != null && f.GetType().Name.Contains("GUI") && f.isUpdating) { f.isUpdating = false; if (f is Form ff) ff.isRendering = false; }
			if (s_GameArgs != null)
			{
				foreach (var host in new UnityEngine.MonoBehaviour[] { UnityEngine.Object.FindObjectOfType<Main>(), UnityEngine.Object.FindObjectOfType<SplashController>() })
				{
					var cla = host switch { Main m => m.commandLineArgs, SplashController sc => sc.commandLineArgs, _ => null };
					if (cla == null || cla.CmdLine.Contains(s_GameArgs)) continue;
					var merged = new CommandLineArgs(cla.CmdLine + " " + s_GameArgs);
					if (host is Main mm) mm.commandLineArgs = merged; else if (host is SplashController ss) ss.commandLineArgs = merged;
				}
			}
			dh?.TickC();
		}
		public override void _Input(G.InputEvent e) => UnityEngine.Input.HandleGodotEvent(e);
		bool m_Focused = true;
		public override void _Process(double delta)
		{
			// Application.runInBackground == false: Unity stops updating/rendering while the window is not focused
			if (!UnityEngine.Application.runInBackground && UnityEngine.Application.isPlaying && !m_Focused) return;
			UnityEngine.Input.BeginFrame();
			UnityRuntime.FrameRunning = true;
			UnityRuntime.FrameBegin(delta);   // Update / Mid / LateUpdate / End follow in Godot's process order (REWRITE 3.6c)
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
			if (UnityRuntime.QuitRequested) { UnityEngine.LoadTiming.Print("quit"); UnityRuntime.ApplicationQuit(); GetTree().Quit(); }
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
