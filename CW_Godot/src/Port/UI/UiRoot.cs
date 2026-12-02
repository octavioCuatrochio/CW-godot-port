using CW.Port;
using CW.UI;
using G = Godot;

// NATIVE_PLAN 3.7 / HISTORY.md (REWRITE): the game's IMGUI forms rebuilt as Godot scenes (res://ui/<Form>.tscn), one form at a time.
// A ported form keeps its state and logic in the game class; its scene's script reads that state every frame and updates
// the nodes (the drawing the form's OnGUI pass did). Every form is ported; the IMGUI shim (GUIRoot) is deleted.
namespace CW.UI
{
	public static partial class UiRoot
	{
		/// full-screen, Unity GUI pixel space (Unity GUI coordinates: origin top-left, pixels)
		public static G.Control Root { get; private set; }

		/// scenes of the ported forms, in the game's draw order (Forms.forms)
		static readonly string[] s_Scenes =
		{
			"res://ui/MainGUI.tscn",
			"res://ui/MainGUI_Master.tscn",
			"res://ui/BattleScreenGUI.tscn",
			"res://ui/MatchGUI.tscn",
			"res://ui/KillsGUI.tscn",
			"res://ui/ChatGUI.tscn",
			"res://ui/SpectactorGUI.tscn",
			"res://ui/RadarGUI.tscn",
			"res://ui/TabGUI.tscn",
			"res://ui/BannerGUI.tscn",
			"res://ui/RadioGUI.tscn",
			"res://ui/MatchResultGUI.tscn",
			"res://ui/TutorialGUI.tscn",
			"res://ui/CrossHair.tscn",
			"res://ui/ShowCross.tscn",
			"res://ui/Thermal.tscn",
			"res://ui/Binocular.tscn",
			"res://ui/BankGUI.tscn",
			"res://ui/CamouflageGUI.tscn",
			"res://ui/CarrierGUI.tscn",
			"res://ui/HallOfFameGUI.tscn",
			"res://ui/HelpersGUI.tscn",
			"res://ui/MainHelpGUI.tscn",
			"res://ui/MasteringGUI.tscn",
			"res://ui/RouletteGUI.tscn",
			"res://ui/SearchGamesGUI.tscn",
			"res://ui/ServerGUI.tscn",
			"res://ui/SettingsGUI.tscn",
			"res://ui/WeaponViewerGUI.tscn",
			"res://ui/PopupGUI_Game.tscn",
			"res://ui/PopupGUI.tscn",
			"res://ui/PopupGUI_Standalone.tscn",
			"res://ui/CWGUI.tscn",
			"res://ui/DebugAnimations.tscn",
			"res://ui/DecalsAndTracersData.tscn",
			"res://ui/GuiManager.tscn",
			"res://ui/LoginGUI.tscn",
			"res://ui/SplashController.tscn",
		};

		/// drawn after every other form (LateGUI): above Root
		static readonly string[] s_TopScenes =
		{
			"res://ui/LoadingGUI.tscn",
			"res://ui/Console.tscn",
			"res://ui/Main.tscn",
			"res://ui/PageManager.tscn",
			"res://ui/SplashGUI.tscn",
		};

		public static G.Control Top { get; private set; }

		/// once per game frame after LateUpdate (where Unity ran OnGUI)
		public static event System.Action GuiFrame;

		/// Event.delta.y of this frame's wheel events (the shim's mapping: wheel up -3, down +3)
		public static float WheelDeltaThisFrame => s_WheelFrame == G.Engine.GetProcessFrames() ? s_Wheel : 0f;
		static float s_Wheel; static ulong s_WheelFrame;

		/// the cursor in GUI pixels, from the game's Input (what MainGUI.cursorPosition and IMGUI hover tests used)
		public static G.Vector2 MouseScreen => new(CW.Port.GameInput.mousePosition.x, CW.Port.Display.height - CW.Port.GameInput.mousePosition.y);
		/// the cursor over a control (its global rect, the CanvasLayer has no transform)
		public static bool MouseIn(G.Control c) => c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(MouseScreen);

		/// mouse button down/up/drag events of this frame
		public static int MouseEventsThisFrame => s_MouseFrame == G.Engine.GetProcessFrames() ? s_MouseEvents : 0;
		static int s_MouseEvents; static ulong s_MouseFrame;

		/// process frame of the last key/mouse-button release (Event.current KeyUp / MouseUp)
		public static ulong KeyOrMouseUpFrame { get; private set; } = ulong.MaxValue;

		sealed partial class InputTracker : G.Node
		{
			public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
			public override void _Input(G.InputEvent e)
			{
				if (e is G.InputEventMouseButton { ButtonIndex: G.MouseButton.Left } lb) RouteClick(lb.Pressed, lb.Position);
				if (e is G.InputEventKey k)
				{
					var kc = UiText.KeyCodeOf(k);
					if (kc != CW.Port.KeyCode.None) UiInput.Frame.Add(new UiInput.KeyEvent { type = k.Pressed ? CW.UI.EventType.KeyDown : CW.UI.EventType.KeyUp, key = kc });
				}
				if ((e is G.InputEventKey { Pressed: false }) || (e is G.InputEventMouseButton { Pressed: false } r && r.ButtonIndex != G.MouseButton.WheelUp && r.ButtonIndex != G.MouseButton.WheelDown)) KeyOrMouseUpFrame = G.Engine.GetProcessFrames();
				if ((e is G.InputEventMouseButton mbe && mbe.ButtonIndex != G.MouseButton.WheelUp && mbe.ButtonIndex != G.MouseButton.WheelDown) || (e is G.InputEventMouseMotion mme && mme.ButtonMask != 0))
				{
					ulong f0 = G.Engine.GetProcessFrames();
					if (s_MouseFrame != f0) { s_MouseFrame = f0; s_MouseEvents = 0; }
					s_MouseEvents++;
				}
				if (e is G.InputEventMouseButton { Pressed: true } w && (w.ButtonIndex == G.MouseButton.WheelUp || w.ButtonIndex == G.MouseButton.WheelDown))
				{
					ulong f = G.Engine.GetProcessFrames();
					if (s_WheelFrame != f) { s_WheelFrame = f; s_Wheel = 0f; }
					s_Wheel += w.ButtonIndex == G.MouseButton.WheelUp ? -3f : 3f;
				}
			}
		}

		/// IMGUI hands a mouse event to the controls in draw order and the first one under the mouse takes it (the
		/// game relies on it: e.g. the weapon tile's mastering icon is drawn before the tile button it sits on). Godot
		/// gives it to the top-most node, so button presses/releases are routed here: the press goes to the first
		/// enabled button in draw order (tree pre-order: Root, then Top) under the mouse and inside its clip
		/// rects; the release goes to that button, a click if the mouse is still inside.
		static IImguiClick s_PressTarget;
		static void RouteClick(bool pressed, G.Vector2 p)
		{
			if (pressed)
			{
				s_PressTarget = FirstClickable(Root, p) ?? FirstClickable(Top, p);
				s_PressTarget?.Press();
				return;
			}
			var t = s_PressTarget; s_PressTarget = null;
			if (t is G.Control c && G.GodotObject.IsInstanceValid(c)) t.Release(c.IsVisibleInTree() && Inside(c, p));
		}
		static bool Inside(G.Control c, G.Vector2 p)
		{
			if (!c.GetGlobalRect().Abs().HasPoint(p)) return false;
			for (var a = c.GetParentControl(); a != null; a = a.GetParentControl())
				if (a.ClipContents && !a.GetGlobalRect().Abs().HasPoint(p)) return false;
			return true;
		}
		static IImguiClick FirstClickable(G.Node n, G.Vector2 p)
		{
			if (n == null || (n is G.CanvasItem ci && !ci.Visible)) return null;
			if (n is IImguiClick b && b.CanClick && n is G.Control c && Inside(c, p)) return b;
			foreach (var ch in n.GetChildren()) if (FirstClickable(ch, p) is { } r) return r;
			return null;
		}

		public static void Install(G.CanvasLayer layer)
		{
			CW.Port.UnityRuntime.AfterLateUpdate += () => { Passes(); GuiFrame?.Invoke(); Sort(Root); UiInput.Frame.Clear(); };
			Root = new G.Control { Name = "NativeUI", MouseFilter = G.Control.MouseFilterEnum.Ignore };
			Root.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
			layer.AddChild(Root);
			layer.MoveChild(Root, 0);
			Top = new G.Control { Name = "NativeUITop", MouseFilter = G.Control.MouseFilterEnum.Ignore };
			Top.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
			layer.AddChild(Top);   // after Root
			Root.AddChild(new InputTracker { Name = "InputTracker" });
			UiAssets.ApplyTheme();
			Add(Root, s_Scenes);
			Add(Top, s_TopScenes);
		}

		/// Main.OnGUI → Forms.MasterGUI (the forms' PreGUI logic, MainGUI.MasterGUI's bookkeeping): once per key event of
		/// the frame with that event current, then once for the repaint
		static void Passes()
		{
			var main = SingletoneComponent<Main>.InstanceOrNull;
			if (main == null || !main.isActiveAndEnabled) return;
			try
			{
				foreach (var e in UiInput.Frame) { UiInput.Current = e; main.GuiPasses(); }
				UiInput.Current = null;
				main.GuiPasses();
			}
			catch (System.Exception ex) { CW.Port.Log.Exception(ex); }
			finally { UiInput.Current = null; }
		}

		/// keeps the views in the game's draw order (UiView.OrderKey), stable
		// perf: the views in child order, kept C#-side (only Install adds children to Root; only Sort moves them), so a frame
		// whose order is already right makes no Godot calls besides the child count
		static readonly System.Collections.Generic.List<UiView> s_Views = new(), s_Sorted = new();
		static int s_ViewChildCount = -1; static bool s_IndicesChecked;
		static readonly System.Comparison<UiView> s_ByOrderKey = (a, b) => a.OrderKey.CompareTo(b.OrderKey);
		static void Sort(G.Control parent)
		{
			int count = parent.GetChildCount();
			if (count != s_ViewChildCount)
			{
				s_Views.Clear();
				foreach (var c in parent.GetChildren()) if (c is UiView v) s_Views.Add(v);
				s_ViewChildCount = count; s_IndicesChecked = false;
			}
			var views = s_Views;
			s_Sorted.Clear(); s_Sorted.AddRange(views);
			// stable by the current child order: the same order as the former List.Sort with an index tiebreak, without its
			// per-frame index dictionary and closure (HOTSPOTS H23); ~40 views, mostly already in order
			CW.Port.StableSort.Sort(s_Sorted, s_ByOrderKey);
			bool same = true;
			for (int i = 0; i < views.Count; i++) if (!ReferenceEquals(views[i], s_Sorted[i])) { same = false; break; }
			if (same && s_IndicesChecked) return;
			s_IndicesChecked = true;
			for (int i = 0; i < s_Sorted.Count; i++) if (s_Sorted[i].GetIndex() != i + 1) parent.MoveChild(s_Sorted[i], i + 1);   // 0 = InputTracker
			s_Views.Clear(); s_Views.AddRange(s_Sorted);
		}

		static void Add(G.Control parent, string[] scenes)
		{
			foreach (var path in scenes)
			{
				var scene = G.GD.Load<G.PackedScene>(path);
				if (scene == null) { G.GD.PushError($"[ui] missing {path}"); continue; }
				var node = scene.Instantiate();
				UiAssets.Apply(node);   // the res://assets pictures/fonts the scene lists by path
				parent.AddChild(node);
			}
		}

		/// MainGUI.MasterGUI calls Forms.GameGUI (the in-match HUD) only on this branch
		public static bool HudVisible
		{
			get
			{
				var main = MainGUI.Instance;
				return main != null && main.isRendering && !main.Visible
					&& !(CVars.IsStandaloneRealm && !Main.StandaloneLogined) && Main.IsGameLoaded;
			}
		}

		/// the form instance a view shows (null until the game creates it)
		public static T Find<T>() where T : CW.Port.Object => CW.Port.Object.FindObjectOfType(typeof(T)) as T;
	}
}
