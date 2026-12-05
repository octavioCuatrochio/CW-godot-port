using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using G = Godot;

namespace CW.Port
{
	/// The player's launcher, shown over the (not yet booted) game when it starts without dev switches:
	///  1. Files: pick the server (Official / Remastered), check the original CDN's game files (CdnFiles) and download the
	///     missing ones.
	///  2. Login: email + password for that server. Pressing "Log in" boots the game underneath (CWBoot's Boot action) with
	///     WebArchive set to the chosen server, sends the game's own login (PopupGUI.SendStandaloneLogin; the game's login
	///     popup is not drawn while the launcher is up), presses the splash's START once the profile is loaded, and fades
	///     out into the main menu. Game input is blocked while it is up (CWBoot._Input).
	/// Servers live in user://launcher.json (edit "address" to point Remastered at another host). "Offline" signs in from the
	/// copy of the game's web data kept at the last Remastered sign-in (OfflineCache) and the main menu offers "Play locally"
	/// (a match hosted in the game, against bots).
	public partial class Launcher : G.CanvasLayer
	{
		internal static Launcher Instance { get; private set; }

		/// everything the launcher shows, shipped with it (the game's own assets/ and data/ may not be installed yet);
		/// filled by _tools/make_launcher_assets.py
		internal const string AssetsDir = "res://launcherAssets/";

		/// SplashGUI: press START for the player (logged in through the launcher, profile loading)
		internal static bool AutoStart => Instance != null && Instance.m_Stage == Stage.Loading;

		/// boots the game (the splash level); set by CWBoot
		internal Action Boot;

		/// a player's start: not for dev / test / dedicated / headless runs or an env-var login (CW_LOGIN_PASS)
		internal static bool Wanted(string[] args, bool dedicated, bool envLogin)
		{
			if (dedicated || envLogin || G.DisplayServer.GetName() == "headless") return false;
			if (args.Contains("--cw-launcher")) return true;   // forced on, e.g. to drive it with the dev harness's --cw-click / --cw-shot
			if (args.Contains("--cw-no-launcher") || args.Contains("--cw-scene") || args.Contains("--cw-net")) return false;
			return !CW.Dev.DevHarness.Wanted(args);
		}

		enum Stage { Welcome, Files, Login, Starting, SigningIn, Loading, Leaving }

		sealed class Server { public string Name, Mode, Address; }

		const string ConfigPath = "user://launcher.json";
		static readonly G.Color Gold = new(0.95f, 0.66f, 0.22f), Grey = new(0.62f, 0.66f, 0.70f), Red = new(0.95f, 0.38f, 0.33f), Green = new(0.45f, 0.82f, 0.45f);

		Stage m_Stage = Stage.Welcome;
		Server[] m_Servers;
		int m_Server;
		readonly CdnFiles m_Files = new();
		readonly CW.Port.Bundles.ConvertRun m_Conv = new();
		bool m_ConvRunning;
		bool m_ManifestOk, m_CheckRunning, m_DownloadRunning, m_Booted, m_HasSavedPass;
		double m_StageTime, m_SpeedClock, m_Speed;
		long m_SpeedBytes;
		(string mail, string pass, bool remember)? m_Pending;
		bool m_Sent;

		// widgets
		G.Control m_Root, m_Welcome, m_Panel;
		G.ColorRect m_Dim;
		G.TextureRect m_Logo;
		G.HBoxContainer m_Prompt;
		double m_Clock;
		G.ColorRect m_BarTop, m_BarBottom;
		float m_BarH;
		G.VBoxContainer m_Caption;
		G.Label m_CapTitle, m_CapKind;
		G.Tween m_CapTween;
		(string title, string kind)? m_PendingCaption;
		bool m_CaptionShown;

		/// the reel's film look (canvas pass over what's drawn below: the reel and its shot fades)
		const string FilmShader = @"shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 d = uv - 0.5;
	float r2 = dot(d, d);
	vec2 off = d * 0.0035 * (0.3 + r2 * 3.0);   // colour fringing, growing toward the edges
	vec3 c = vec3(texture(screen_tex, uv + off).r, texture(screen_tex, uv).g, texture(screen_tex, uv - off).b);
	float l = dot(c, vec3(0.299, 0.587, 0.114));
	c *= mix(vec3(0.9, 1.0, 1.1), vec3(1.08, 1.0, 0.9), smoothstep(0.05, 0.55, l));   // teal shadows, warm highlights
	float n = fract(sin(dot(floor(FRAGCOORD.xy) + floor(TIME * 24.0) * 37.0, vec2(12.9898, 78.233))) * 43758.5453);
	c += (n - 0.5) * 0.05;   // grain, changing 24 times a second
	COLOR = vec4(c, 1.0);
}";

		/// the first shot: the weapon's name fades in at the bottom left (welcome screen only), and out before the shot ends;
		/// later shots show no caption
		void ShowCaption(string title, string kind)
		{
			if (m_CaptionShown) return;
			if (m_Caption == null) { m_PendingCaption = (title, kind); return; }
			m_CaptionShown = true;
			m_CapTitle.Text = title;
			m_CapKind.Text = string.Join(" ", SpanishText.L(kind).ToCharArray()) is { Length: > 0 } spaced ? spaced : "";   // letter-spaced
			m_CapTween?.Kill();
			m_Caption.Modulate = new G.Color(1, 1, 1, 0);
			m_CapTween = CreateTween();
			m_CapTween.TweenInterval(1.0);
			m_CapTween.TweenProperty(m_Caption, "modulate:a", 1f, 0.7f);
			m_CapTween.TweenInterval(3.6);
			m_CapTween.TweenProperty(m_Caption, "modulate:a", 0f, 0.7f);
		}

		/// letterbox bars ease toward their size (welcome: 10.5% of the height each; the panel: none); the caption sits
		/// just above the bottom bar, at the left
		void TickBars(double dt)
		{
			var vs = GetViewport().GetVisibleRect().Size;
			float target = m_Stage == Stage.Welcome ? Godot.Mathf.Round(vs.Y * 0.105f) : 0f;
			m_BarH = Godot.Mathf.Lerp(m_BarH, target, 1f - (float)Math.Exp(-dt * 3.0));
			m_BarTop.Position = Godot.Vector2.Zero;
			m_BarTop.Size = new G.Vector2(vs.X, m_BarH);
			m_BarBottom.Position = new G.Vector2(0, vs.Y - m_BarH);
			m_BarBottom.Size = new G.Vector2(vs.X, m_BarH);
			m_Caption.Visible = m_Stage == Stage.Welcome;
			m_Caption.Position = new G.Vector2(Math.Max(32f, vs.X * 0.055f), vs.Y - m_BarH - m_Caption.Size.Y - 22f);
		}
		G.HBoxContainer m_FilesPage, m_LoginPage;
		G.OptionButton m_ServerPick;
		G.Label m_FilesStatus, m_FilesDetail, m_LoginServer, m_LoginStatus, m_LoginHint;
		G.ProgressBar m_Progress;
		G.Button m_Download, m_Cancel, m_Continue, m_Recheck, m_PlayAnyway, m_LoginButton, m_Back, m_ShowGame;
		G.LineEdit m_Email, m_Password, m_Folder;
		G.Button m_Browse, m_Install;
		G.FileDialog m_FolderDialog;
		/// first run: no install folder chosen yet (and no CW_CDN_DIR override): nothing is checked or downloaded until the
		/// player picks one ("Install here")
		bool NeedFolder => InstallDir.Dir == null && string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CW_CDN_DIR"));
		G.CheckBox m_Remember;
		G.Control m_EmailBox, m_PassBox;
		G.LinkButton m_SignUp;

		/// the language picker (top right, every stage) and its "restart to apply" dialog. The launcher and the game read the
		/// Language preference once at start, so a new choice is saved and applied by restarting (now, or at the next start).
		G.OptionButton m_LangPick;
		G.Control m_RestartDialog;
		ELanguage m_StartLanguage;
		static readonly (ELanguage lang, string name)[] Languages = { (ELanguage.EN, "English"), (ELanguage.ES, "Español"), (ELanguage.RU, "Русский") };

		public override void _Ready()
		{
			Instance = this;
			Layer = 200;   // above the game's GUI layer (UnityGUI, 100)
			m_StartLanguage = (ELanguage)CW.Port.Prefs.GetInt("Language");
			SpanishText.ApplyLocale(m_StartLanguage);   // Spanish: Godot auto-translates the texts below
			LoadConfig();
			BuildUi();
			ShowWelcome();
			StartUpdateCheck();
			m_ManifestOk = m_Files.LoadManifest();
			if (m_ManifestOk) { if (NeedFolder) ShowFolderPrompt(); else StartCheck(); }
			else
			{
				SetStatus(m_FilesStatus, m_Files.Error ?? "The game's file list is missing.", Red);
				m_PlayAnyway.Visible = true;
			}
		}

		public override void _ExitTree()
		{
			m_Files.Cancel();
			m_Updater.Cancel();
			if (Instance == this) Instance = null;
		}

		// ------------------------------------------------------------------ config

		void LoadConfig()
		{
			m_Servers = new[]
			{
				new Server { Name = "Official", Mode = "official" },
				new Server { Name = "Remastered", Mode = "server", Address = RemasteredAddress },
				new Server { Name = "Offline", Mode = "offline" },
			};
			m_Server = 0;
			try
			{
				if (G.FileAccess.FileExists(ConfigPath) && JsonNode.Parse(G.FileAccess.GetFileAsString(ConfigPath)) is JsonObject o)
				{
					if (o["servers"] is JsonArray a && a.Count > 0)
						m_Servers = a.OfType<JsonObject>().Select(s => new Server { Name = (string)s["name"], Mode = (string)s["mode"], Address = (string)s["address"] }).Where(s => s.Name != null && s.Mode != null).ToArray();
					// the Remastered entry's old default (a server on this machine) -> the public server
					foreach (var s in m_Servers) if (s.Name == "Remastered" && s.Address == OldLocalAddress) s.Address = RemasteredAddress;
					// settings from before offline play: the Offline entry is added to the player's own list
					if (!m_Servers.Any(s => s.Mode == "offline")) m_Servers = m_Servers.Append(new Server { Name = "Offline", Mode = "offline" }).ToArray();
					if (o["server"] is JsonNode n) m_Server = Math.Clamp((int)n, 0, m_Servers.Length - 1);
					if (o["skipUpdate"] is JsonNode su) m_SkipUpdate = (string)su;
					if (o["importPending"] is JsonArray ip) foreach (var e in ip) if ((string)e is { Length: > 0 } em) m_ImportPending.Add(em);
				}
			}
			catch (Exception e) { CW.Port.Log.Warning("[launcher] " + ConfigPath + ": " + e.Message); }
			SaveConfig();
		}

		void SaveConfig()
		{
			var servers = new JsonArray();
			foreach (var s in m_Servers)
			{
				var o = new JsonObject { ["name"] = s.Name, ["mode"] = s.Mode };
				if (s.Address != null) o["address"] = s.Address;
				servers.Add(o);
			}
			var root = new JsonObject { ["server"] = m_Server, ["servers"] = servers };
			if (InstallDir.Dir != null) root["installDir"] = InstallDir.Dir;
			if (m_SkipUpdate != null) root["skipUpdate"] = m_SkipUpdate;
			if (m_ImportPending.Count > 0) root["importPending"] = new JsonArray(m_ImportPending.Select(e => (JsonNode)e).ToArray());
			using var f = G.FileAccess.Open(ConfigPath, G.FileAccess.ModeFlags.Write);
			f?.StoreString(root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
		}

		/// the project's public master server (MasterServerRs behind HTTPS, LOCAL_SERVER.md); "127.0.0.1:80" was the default before
		const string RemasteredAddress = "https://cwremastered.duckdns.org", OldLocalAddress = "127.0.0.1:80";

		Server Current => m_Servers[m_Server];
		bool IsOfficial => Current.Mode == "official";
		bool IsOffline => Current.Mode == "offline";

		// ------------------------------------------------------------------ UI

		void BuildUi()
		{
			m_Root = new G.Control { MouseFilter = G.Control.MouseFilterEnum.Stop };
			m_Root.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
			// the game's GUI font (GUIskin's DNC57) for every control
			const string font = AssetsDir + "fonts/DNC57_0.otf";
			if (G.ResourceLoader.Exists(font)) m_Root.Theme = new G.Theme { DefaultFont = G.GD.Load<G.Font>(font) };
			AddChild(m_Root);

			m_Root.AddChild(FullRect(new G.ColorRect { Color = new G.Color(0.018f, 0.02f, 0.024f) }));
			// background: the weapon reel (3D), its shot fades, a vignette, and a dimmer that deepens behind the panel
			var reel = new WeaponReel();
			reel.ShotStarted += ShowCaption;   // before it enters the tree: its first shot starts in _Ready
			m_Root.AddChild(reel);
			var reelFade = FullRect(new G.ColorRect { Color = new G.Color(0, 0, 0, 1), MouseFilter = G.Control.MouseFilterEnum.Ignore });
			m_Root.AddChild(reelFade);
			reel.FadeRect = reelFade;
			// film look over the reel: grain, a touch of colour fringing toward the edges, teal shadows and warm highlights
			m_Root.AddChild(FullRect(new G.ColorRect { MouseFilter = G.Control.MouseFilterEnum.Ignore, Material = new G.ShaderMaterial { Shader = new G.Shader { Code = FilmShader } } }));
			var vignette = new G.Gradient();
			vignette.SetColor(0, new G.Color(0, 0, 0, 0));
			vignette.SetColor(1, new G.Color(0, 0, 0, 0.9f));
			vignette.SetOffset(0, 0.45f);
			m_Root.AddChild(FullRect(new G.TextureRect
			{
				Texture = new G.GradientTexture2D { Gradient = vignette, Fill = G.GradientTexture2D.FillEnum.Radial, FillFrom = new G.Vector2(0.5f, 0.5f), FillTo = new G.Vector2(1.05f, 0.5f), Width = 256, Height = 256 },
				ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = G.TextureRect.StretchModeEnum.Scale, MouseFilter = G.Control.MouseFilterEnum.Ignore,
			}));
			m_Dim = FullRect(new G.ColorRect { Color = new G.Color(0, 0, 0, 0f), MouseFilter = G.Control.MouseFilterEnum.Ignore });
			m_Root.AddChild(m_Dim);

			// letterbox bars (slide in on the welcome screen, out for the launcher's panel) and the lower-third caption
			m_BarTop = new G.ColorRect { Color = G.Colors.Black, MouseFilter = G.Control.MouseFilterEnum.Ignore };
			m_BarBottom = new G.ColorRect { Color = G.Colors.Black, MouseFilter = G.Control.MouseFilterEnum.Ignore };
			m_Root.AddChild(m_BarTop);
			m_Root.AddChild(m_BarBottom);
			m_Caption = new G.VBoxContainer { MouseFilter = G.Control.MouseFilterEnum.Ignore, Modulate = new G.Color(1, 1, 1, 0) };
			m_Caption.AddThemeConstantOverride("separation", 0);
			var capRule = new G.ColorRect { Color = Gold, CustomMinimumSize = new G.Vector2(46, 3), SizeFlagsHorizontal = G.Control.SizeFlags.ShrinkBegin };
			m_CapTitle = new G.Label();
			m_CapTitle.AddThemeFontSizeOverride("font_size", 34);
			m_CapTitle.AddThemeColorOverride("font_color", new G.Color(0.96f, 0.93f, 0.86f));
			m_CapKind = new G.Label();
			m_CapKind.AddThemeFontSizeOverride("font_size", 14);
			m_CapKind.AddThemeColorOverride("font_color", Gold);
			m_Caption.AddChild(capRule);
			m_Caption.AddChild(m_CapTitle);
			m_Caption.AddChild(m_CapKind);
			m_Root.AddChild(m_Caption);
			if (m_PendingCaption is { } pc) ShowCaption(pc.title, pc.kind);

			// welcome: the logo in the middle, "⏎ ENTER" below it
			m_Welcome = FullRect(new G.CenterContainer { MouseFilter = G.Control.MouseFilterEnum.Ignore });
			m_Root.AddChild(m_Welcome);
			var welcomeCol = new G.VBoxContainer { Alignment = G.BoxContainer.AlignmentMode.Center };
			welcomeCol.AddThemeConstantOverride("separation", 56);
			m_Welcome.AddChild(welcomeCol);
			m_Logo = new G.TextureRect { ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = G.TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = G.Control.MouseFilterEnum.Ignore };
			if (G.ResourceLoader.Exists(AssetsDir + "welcome_logo.png")) m_Logo.Texture = G.GD.Load<G.Texture2D>(AssetsDir + "welcome_logo.png");
			welcomeCol.AddChild(m_Logo);
			m_Prompt = new G.HBoxContainer { Alignment = G.BoxContainer.AlignmentMode.Center, MouseFilter = G.Control.MouseFilterEnum.Ignore };
			m_Prompt.AddThemeConstantOverride("separation", 16);
			m_Prompt.AddChild(new EnterKeyIcon { CustomMinimumSize = new G.Vector2(58, 42), MouseFilter = G.Control.MouseFilterEnum.Ignore });
			var enter = new G.Label { Text = "ENTER", VerticalAlignment = G.VerticalAlignment.Center };
			enter.AddThemeFontSizeOverride("font_size", 30);
			enter.AddThemeColorOverride("font_color", G.Colors.White);
			enter.AddThemeColorOverride("font_shadow_color", new G.Color(0, 0, 0, 0.8f));
			enter.AddThemeConstantOverride("shadow_offset_y", 2);
			m_Prompt.AddChild(enter);
			welcomeCol.AddChild(m_Prompt);

			// the launcher: a banner along the bottom in the main menu's own style — the dark band behind the menu's bottom
			// strip (adv_fill) under a thin gold rule, its inset panels (box_back), buttons, field strips and checkbox
			var banner = new G.VBoxContainer { MouseFilter = G.Control.MouseFilterEnum.Stop };
			banner.AddThemeConstantOverride("separation", 0);
			m_Panel = banner;
			m_Root.AddChild(banner);
			banner.SetAnchorsAndOffsetsPreset(G.Control.LayoutPreset.BottomWide);
			banner.GrowVertical = G.Control.GrowDirection.Begin;
			banner.AddChild(new G.ColorRect { Color = new G.Color(Gold.R, Gold.G, Gold.B, 0.75f), CustomMinimumSize = new G.Vector2(0, 2) });
			var band = new G.PanelContainer();
			band.AddThemeStyleboxOverride("panel", Tex("adv_fill.png", 0, 0, 28, 16, fallback: new G.Color(0.04f, 0.05f, 0.06f, 0.9f)));
			banner.AddChild(band);
			var pages = new G.MarginContainer();
			band.AddChild(pages);

			// page 1: server | game files | actions
			m_FilesPage = Page(pages);
			var serverBox = Section(m_FilesPage, "Server", 0f, fixedWidth: 230);
			m_ServerPick = new G.OptionButton { CustomMinimumSize = new G.Vector2(0, 30) };
			foreach (var s in m_Servers) m_ServerPick.AddItem(s.Name);
			m_ServerPick.Selected = m_Server;
			m_ServerPick.ItemSelected += i => { m_Server = (int)i; SaveConfig(); };
			StyleField(m_ServerPick);
			m_ServerPick.GetPopup().AddThemeStyleboxOverride("panel", Tex("dropdown_back.png", 10, 10, 8, 6, fallback: new G.Color(0.12f, 0.14f, 0.16f)));
			m_ServerPick.GetPopup().AddThemeFontSizeOverride("font_size", 16);
			serverBox.AddChild(m_ServerPick);
			// the game files box, a column: status / progress / folder, then the buttons
			var (filesBox, fileButtons) = Split(Section(m_FilesPage, "Game files", 3f));
			// install folder: where the game goes (InstallDir); chosen before anything is downloaded, changeable while idle
			var folderRow = new G.HBoxContainer();
			folderRow.AddThemeConstantOverride("separation", 8);
			m_Folder = new G.LineEdit { Text = InstallDir.Dir ?? InstallDir.Suggested, CustomMinimumSize = new G.Vector2(0, 30), SizeFlagsHorizontal = G.Control.SizeFlags.ExpandFill, TooltipText = "Install folder" };
			StyleField(m_Folder);
			m_Folder.TextChanged += _ => { if (NeedFolder) ShowFolderPrompt(); };
			m_Folder.TextSubmitted += t => { if (!NeedFolder) ApplyFolder(t); };
			folderRow.AddChild(m_Folder);
			m_Browse = Btn(folderRow, "Browse…", BrowseFolder, fill: false);
			m_Browse.CustomMinimumSize = new G.Vector2(110, 30);
			filesBox.AddChild(folderRow);
			m_FilesStatus = Text("", 16);
			filesBox.AddChild(m_FilesStatus);
			m_Progress = new G.ProgressBar { MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new G.Vector2(0, 10), Visible = false };
			m_Progress.AddThemeStyleboxOverride("background", Tex("servername_field.png", 6, 4, 0, 0, fallback: new G.Color(0.05f, 0.05f, 0.05f)));
			m_Progress.AddThemeStyleboxOverride("fill", new G.StyleBoxFlat { BgColor = Gold, CornerRadiusTopLeft = 2, CornerRadiusBottomLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomRight = 2 });
			filesBox.AddChild(m_Progress);
			m_FilesDetail = Text("", 12);
			m_FilesDetail.AddThemeColorOverride("font_color", Grey);
			filesBox.AddChild(m_FilesDetail);
			fileButtons.Alignment = G.BoxContainer.AlignmentMode.End;   // at the box's right end
			m_Recheck = Btn(fileButtons, "Check again", StartCheck, fill: false);
			m_Cancel = Btn(fileButtons, "Cancel", () => m_Files.Cancel(), fill: false);
			m_PlayAnyway = Btn(fileButtons, "Continue anyway", ShowLogin, fill: false);
			m_Install = Btn(fileButtons, "Install here", () => ApplyFolder(m_Folder.Text), primary: true, fill: false);
			m_Download = Btn(fileButtons, "Download", StartDownload, primary: true, fill: false);
			m_Continue = Btn(fileButtons, "Continue", ShowLogin, primary: true, fill: false);

			// page 2: server (and back) | email | password (+ remember) | status | log in
			m_LoginPage = Page(pages);
			var loginServerBox = Section(m_LoginPage, "Server", 0.8f);
			m_LoginServer = Text("", 16);
			loginServerBox.AddChild(m_LoginServer);
			m_Back = Btn(loginServerBox, "Back", ShowFiles);
			var emailBox = Section(m_LoginPage, "Email", 1.4f);
			m_EmailBox = (G.Control)emailBox.GetParent();
			m_Email = new G.LineEdit { PlaceholderText = "you@example.com", CustomMinimumSize = new G.Vector2(0, 30) };
			m_Email.TextSubmitted += _ => m_Password.GrabFocus();
			StyleField(m_Email);
			emailBox.AddChild(m_Email);
			var passBox = Section(m_LoginPage, "Password", 1.2f);
			m_PassBox = (G.Control)passBox.GetParent();
			m_Password = new G.LineEdit { Secret = true, CustomMinimumSize = new G.Vector2(0, 30) };
			m_Password.TextSubmitted += _ => OnLogin();
			StyleField(m_Password);
			passBox.AddChild(m_Password);
			m_Remember = new G.CheckBox { Text = "Remember password" };
			m_Remember.AddThemeFontSizeOverride("font_size", 14);
			if (G.ResourceLoader.Exists(AssetsDir + "textures/button_check_idle.png"))
			{
				var off = G.GD.Load<G.Texture2D>(AssetsDir + "textures/button_check_idle.png");
				var on = G.GD.Load<G.Texture2D>(AssetsDir + "textures/button_check_on_idle.png");
				foreach (var (k, t) in new[] { ("unchecked", off), ("unchecked_disabled", off), ("checked", on), ("checked_disabled", on) }) m_Remember.AddThemeIconOverride(k, t);
			}
			passBox.AddChild(m_Remember);
			// the status box, a column: messages and the account link, then LOG IN
			var (statusBox, loginButtons) = Split(Section(m_LoginPage, "Status", 1.2f));
			m_LoginStatus = Text("", 15);
			statusBox.AddChild(m_LoginStatus);
			m_LoginHint = Text("New here? Log in with your original Contract Wars email to bring your profile over, or start fresh.", 12);
			m_LoginHint.AddThemeColorOverride("font_color", Grey);
			statusBox.AddChild(m_LoginHint);
			m_SignUp = new G.LinkButton { Text = "Create an account", Underline = G.LinkButton.UnderlineMode.OnHover };
			m_SignUp.AddThemeColorOverride("font_color", Gold);
			m_SignUp.AddThemeFontSizeOverride("font_size", 14);
			m_SignUp.Pressed += () => G.OS.ShellOpen(CVars.StandaloneRegistartionUrl);
			statusBox.AddChild(m_SignUp);
			m_ShowGame = Btn(loginButtons, "Show game", Leave);
			m_LoginButton = Btn(loginButtons, "Log in", OnLogin, primary: true);

			// language picker, top right (over the letterbox bar on the welcome screen)
			m_LangPick = new G.OptionButton { CustomMinimumSize = new G.Vector2(150, 30), AutoTranslateMode = G.Node.AutoTranslateModeEnum.Disabled };
			foreach (var (_, name) in Languages) m_LangPick.AddItem(name);
			m_LangPick.Selected = Math.Max(0, Array.FindIndex(Languages, l => l.lang == m_StartLanguage));
			m_LangPick.ItemSelected += i => OnLanguagePicked(Languages[i].lang);
			StyleField(m_LangPick);
			m_LangPick.GetPopup().AddThemeStyleboxOverride("panel", Tex("dropdown_back.png", 10, 10, 8, 6, fallback: new G.Color(0.12f, 0.14f, 0.16f)));
			m_LangPick.GetPopup().AddThemeFontSizeOverride("font_size", 16);
			m_Root.AddChild(m_LangPick);
			m_LangPick.SetAnchorsAndOffsetsPreset(G.Control.LayoutPreset.TopRight, G.Control.LayoutPresetMode.KeepSize, 24);
			m_LangPick.GrowHorizontal = G.Control.GrowDirection.Begin;
		}

		// ------------------------------------------------------------------ language

		/// the dialog's texts, in the language just picked (the launcher's own texts change only after the restart)
		static (string title, string body, string busy, string now, string later) RestartTexts(ELanguage l) => l switch
		{
			ELanguage.ES => ("¿Reiniciar para cambiar el idioma?", "El juego se reiniciará en español. Si eliges «Más tarde», el cambio se aplicará la próxima vez que lo abras.",
				"Se interrumpirá la operación con los archivos del juego en curso.", "Reiniciar ahora", "Más tarde"),
			ELanguage.RU => ("Перезапустить, чтобы сменить язык?", "Игра перезапустится на русском. Если выбрать «Позже», язык сменится при следующем запуске.",
				"Текущая операция с файлами игры будет прервана.", "Перезапустить", "Позже"),
			_ => ("Restart to change the language?", "The game restarts in English. If you choose Later, the change applies the next time you start it.",
				"The game files operation in progress will be interrupted.", "Restart now", "Later"),
		};

		/// a language picked: save it, then ask to restart (nothing to ask if it is the language this run started with)
		void OnLanguagePicked(ELanguage lang)
		{
			CW.Port.Prefs.SetInt("Language", (int)lang);
			CW.Port.Prefs.Save();
			if (m_RestartDialog != null) { m_RestartDialog.QueueFree(); m_RestartDialog = null; }
			if (lang == m_StartLanguage) return;

			var t = RestartTexts(lang);
			var shade = FullRect(new G.ColorRect { Color = new G.Color(0, 0, 0, 0.6f), MouseFilter = G.Control.MouseFilterEnum.Stop, AutoTranslateMode = G.Node.AutoTranslateModeEnum.Disabled });
			var center = FullRect(new G.CenterContainer());
			shade.AddChild(center);
			var panel = new G.PanelContainer { CustomMinimumSize = new G.Vector2(520, 0) };
			panel.AddThemeStyleboxOverride("panel", Box(new G.Color(0.05f, 0.055f, 0.065f, 0.97f), new G.Color(Gold.R, Gold.G, Gold.B, 0.5f), 22));
			center.AddChild(panel);
			var col = new G.VBoxContainer();
			col.AddThemeConstantOverride("separation", 12);
			panel.AddChild(col);
			var title = Text(t.title, 19);
			title.AddThemeColorOverride("font_color", Gold);
			col.AddChild(title);
			col.AddChild(Text(t.body, 15));
			if (m_CheckRunning || m_DownloadRunning || m_ConvRunning)
			{
				var busy = Text(t.busy, 13);
				busy.AddThemeColorOverride("font_color", Gold);
				col.AddChild(busy);
			}
			var buttons = new G.HBoxContainer();
			buttons.AddThemeConstantOverride("separation", 10);
			col.AddChild(buttons);
			var now = Btn(buttons, t.now, Restart, primary: true);
			Btn(buttons, t.later, () => { m_RestartDialog?.QueueFree(); m_RestartDialog = null; });
			now.Text = t.now.ToUpperInvariant();   // as given (Btn passes English through the Spanish table)
			m_RestartDialog = shade;
			m_Root.AddChild(shade);
			now.GrabFocus();
		}

		/// quit and start again with the same arguments (the new language is already saved)
		void Restart()
		{
			m_Files.Cancel();
			// Godot's own arguments, then the game's (after "--": GetCmdlineArgs leaves them out)
			var user = G.OS.GetCmdlineUserArgs();
			string[] args = user.Length > 0 ? G.OS.GetCmdlineArgs().Concat(new[] { "--" }).Concat(user).ToArray() : G.OS.GetCmdlineArgs();
			G.OS.SetRestartOnExit(true, args);
			GetTree().Quit();
		}

		static T FullRect<T>(T c) where T : G.Control { c.SetAnchorsPreset(G.Control.LayoutPreset.FullRect); return c; }

		static G.StyleBoxFlat Box(G.Color fill, G.Color border, float margin)
		{
			var b = new G.StyleBoxFlat { BgColor = fill, BorderColor = border, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4 };
			b.SetBorderWidthAll(1);
			b.SetContentMarginAll(margin);
			return b;
		}

		/// a stylebox from one of the game's GUI textures (launcherAssets/textures, copied from assets/textures): 9-sliced (mh/mv px kept at the sides / top and
		/// bottom), content inset ch/cv; a flat colour box if the texture is missing
		static G.StyleBox Tex(string file, float mh, float mv, float ch, float cv, G.Color? modulate = null, G.Color? fallback = null)
		{
			string path = AssetsDir + "textures/" + file;
			if (!G.ResourceLoader.Exists(path))
			{
				var f = new G.StyleBoxFlat { BgColor = fallback ?? new G.Color(0.1f, 0.11f, 0.12f) };
				f.SetContentMargin(G.Side.Left, ch); f.SetContentMargin(G.Side.Right, ch); f.SetContentMargin(G.Side.Top, cv); f.SetContentMargin(G.Side.Bottom, cv);
				return f;
			}
			var b = new G.StyleBoxTexture { Texture = G.GD.Load<G.Texture2D>(path), ModulateColor = modulate ?? G.Colors.White };
			b.SetTextureMargin(G.Side.Left, mh); b.SetTextureMargin(G.Side.Right, mh); b.SetTextureMargin(G.Side.Top, mv); b.SetTextureMargin(G.Side.Bottom, mv);
			b.SetContentMargin(G.Side.Left, ch); b.SetContentMargin(G.Side.Right, ch); b.SetContentMargin(G.Side.Top, cv); b.SetContentMargin(G.Side.Bottom, cv);
			return b;
		}

		/// a text field / dropdown on the menu's dark field strip (servername_field), brighter when focused or hovered
		static void StyleField(G.Control c)
		{
			var normal = Tex("servername_field.png", 6, 4, 10, 4, fallback: new G.Color(0.04f, 0.04f, 0.05f));
			var lit = Tex("servername_field.png", 6, 4, 10, 4, modulate: new G.Color(1.35f, 1.3f, 1.2f), fallback: new G.Color(0.08f, 0.08f, 0.09f));
			foreach (var k in new[] { "normal", "read_only", "disabled" }) c.AddThemeStyleboxOverride(k, normal);
			foreach (var k in new[] { "focus", "hover", "pressed" }) c.AddThemeStyleboxOverride(k, lit);
			c.AddThemeFontSizeOverride("font_size", 16);
			c.AddThemeColorOverride("font_color", G.Colors.White);
			c.AddThemeColorOverride("font_placeholder_color", new G.Color(1, 1, 1, 0.35f));
			c.AddThemeColorOverride("caret_color", Gold);
		}

		/// a page of the banner: its sections side by side
		static G.HBoxContainer Page(G.Container parent)
		{
			var p = new G.HBoxContainer();
			p.AddThemeConstantOverride("separation", 14);
			parent.AddChild(p);
			return p;
		}

		/// an inset section of the banner (the menu's box_back panel) with a small caption; returns its column
		/// like a CSS flex item: every section grows to share the banner's width in proportion to `grow` (its stretch ratio)
		/// and can shrink to 120 px, so the banner is always filled and nothing spills past its edge
		/// (fixedWidth: a set width instead, not growing — the files page's server box)
		static G.VBoxContainer Section(G.Container parent, string caption, float grow, float fixedWidth = 0)
		{
			var panel = fixedWidth > 0
				? new G.PanelContainer { CustomMinimumSize = new G.Vector2(fixedWidth, 0) }
				: new G.PanelContainer { CustomMinimumSize = new G.Vector2(120, 0), SizeFlagsHorizontal = G.Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = grow };
			panel.AddThemeStyleboxOverride("panel", Tex("box_back.png", 8, 8, 14, 10, fallback: new G.Color(0.08f, 0.09f, 0.1f, 0.6f)));
			parent.AddChild(panel);
			var col = new G.VBoxContainer();
			col.AddThemeConstantOverride("separation", 5);
			panel.AddChild(col);
			col.AddChild(Caption(caption));
			return col;
		}

		/// a section as a column under its caption: its text, then its buttons below (inside the section's box)
		static (G.VBoxContainer text, G.HBoxContainer buttons) Split(G.VBoxContainer section)
		{
			var text = new G.VBoxContainer();
			text.AddThemeConstantOverride("separation", 5);
			section.AddChild(text);
			var buttons = new G.HBoxContainer { Alignment = G.BoxContainer.AlignmentMode.Begin };
			buttons.AddThemeConstantOverride("separation", 10);
			section.AddChild(buttons);
			return (text, buttons);
		}

		static G.Label Caption(string text)
		{
			var l = new G.Label { Text = SpanishText.L(text).ToUpperInvariant() };
			l.AddThemeFontSizeOverride("font_size", 13);
			l.AddThemeColorOverride("font_color", Grey);
			return l;
		}

		static G.Label Text(string text, int size)
		{
			var l = new G.Label { Text = text, AutowrapMode = G.TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new G.Vector2(0, 0) };   // wraps to its section's width
			l.AddThemeFontSizeOverride("font_size", size);
			return l;
		}

		/// a menu button: the main menu's slate button art, or its gold Quick Match art for the main action
		/// (fill: stretch to the box's width — the login page; else the art's natural width — the files page)
		static G.Button Btn(G.Container parent, string text, Action onPress, bool primary = false, bool fill = true)
		{
			var b = fill
				? new G.Button { Text = SpanishText.L(text).ToUpperInvariant(), CustomMinimumSize = new G.Vector2(90, 32), SizeFlagsHorizontal = G.Control.SizeFlags.ExpandFill, ClipText = true }
				: new G.Button { Text = SpanishText.L(text).ToUpperInvariant(), CustomMinimumSize = new G.Vector2(primary ? 170 : 140, 32) };
			b.AddThemeFontSizeOverride("font_size", 15);
			string idle = primary ? "button_fastgame_idle.png" : "!new_mainmenubutt_idle.png", over = primary ? "button_fastgame_over.png" : "!new_mainmenubutt_over.png";
			b.AddThemeStyleboxOverride("normal", Tex(idle, 10, 5, 14, 4, fallback: primary ? new G.Color(0.55f, 0.36f, 0.12f) : new G.Color(0.25f, 0.29f, 0.33f)));
			b.AddThemeStyleboxOverride("hover", Tex(over, 10, 5, 14, 4, fallback: primary ? new G.Color(0.68f, 0.45f, 0.15f) : new G.Color(0.32f, 0.37f, 0.42f)));
			b.AddThemeStyleboxOverride("pressed", Tex(over, 10, 5, 14, 4, modulate: new G.Color(0.85f, 0.85f, 0.85f), fallback: new G.Color(0.2f, 0.2f, 0.2f)));
			b.AddThemeStyleboxOverride("disabled", Tex("!new_mainmenubutt_locked.png", 10, 5, 14, 4, fallback: new G.Color(0.2f, 0.2f, 0.2f)));
			b.AddThemeStyleboxOverride("focus", new G.StyleBoxEmpty());
			foreach (var k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) b.AddThemeColorOverride(k, G.Colors.White);
			b.AddThemeColorOverride("font_disabled_color", new G.Color(1, 1, 1, 0.4f));
			b.AddThemeColorOverride("font_outline_color", new G.Color(0, 0, 0, 0.6f));
			b.AddThemeConstantOverride("outline_size", 2);
			b.Pressed += onPress;
			parent.AddChild(b);
			return b;
		}

		static void SetStatus(G.Label l, string text, G.Color color)
		{
			l.Text = text;
			l.AddThemeColorOverride("font_color", color);
		}

		static string Mb(long bytes) => (bytes / 1048576.0).ToString(bytes < 10 * 1048576 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " MB";

		// ------------------------------------------------------------------ page 1: files

		// ------------------------------------------------------------------ welcome

		/// the reel full screen, the logo fading in, "⏎ ENTER" below; the file check already runs underneath
		void ShowWelcome()
		{
			m_Stage = Stage.Welcome;
			m_Panel.Visible = false;
			m_Welcome.Visible = true;
			m_Welcome.Modulate = new G.Color(1, 1, 1, 0);
			CreateTween().TweenProperty(m_Welcome, "modulate:a", 1f, 1.4f).SetDelay(0.6f);
		}

		/// Enter (or a click) on the welcome screen: the prompt fades out (the logo stays), the background dims a little,
		/// the banner fades in at the bottom
		void LeaveWelcome()
		{
			if (m_Stage != Stage.Welcome) return;
			ShowFiles();
			var tw = CreateTween().SetParallel();
			tw.TweenProperty(m_Prompt, "modulate:a", 0f, 0.3f);
			tw.TweenProperty(m_Dim, "color:a", 0.15f, 0.5f);
			m_Panel.Modulate = new G.Color(1, 1, 1, 0);
			tw.TweenProperty(m_Panel, "modulate:a", 1f, 0.45f).SetDelay(0.15f);
		}

		public override void _Input(G.InputEvent e)
		{
			if (m_Stage != Stage.Welcome) return;
			bool go = e is G.InputEventKey { Pressed: true, Echo: false } k && (k.Keycode is G.Key.Enter or G.Key.KpEnter || k.PhysicalKeycode is G.Key.Enter or G.Key.KpEnter)
				|| e is G.InputEventMouseButton { Pressed: true, ButtonIndex: G.MouseButton.Left };
			if (!go) return;
			// the language picker (and its list / restart dialog) is clicked, not the welcome screen
			if (m_RestartDialog != null || UpdateDialogOpen || m_LangPick.GetPopup().Visible) return;
			if (e is G.InputEventMouseButton mb && m_LangPick.GetGlobalRect().HasPoint(mb.Position)) return;
			GetViewport().SetInputAsHandled();
			LeaveWelcome();
		}

		/// logo ~46% of the window's width (capped by its height); the prompt breathes
		void TickWelcome()
		{
			if (!m_Welcome.Visible) return;
			var vs = GetViewport().GetVisibleRect().Size;
			float w = Math.Min(vs.X * 0.46f, vs.Y * 0.9f * 542f / 122f);
			var size = new G.Vector2(w, w * 122f / 542f);
			if (m_Logo.CustomMinimumSize != size) m_Logo.CustomMinimumSize = size;
			if (m_Stage == Stage.Welcome) m_Prompt.Modulate = new G.Color(1, 1, 1, 0.55f + 0.45f * (float)(0.5 + 0.5 * Math.Sin(m_Clock * 2.6)));
		}

		// ------------------------------------------------------------------ page 1: files

		void ShowFiles()
		{
			if (m_Stage is Stage.Starting or Stage.SigningIn or Stage.Loading) return;
			m_Stage = Stage.Files;
			m_Panel.Visible = true;
			m_FilesPage.Visible = true;
			m_LoginPage.Visible = false;
			UpdateFileButtons();
		}

		// ------------------------------------------------------------------ install folder

		void ShowFolderPrompt()
		{
			SetStatus(m_FilesStatus, "Choose where to install Contract Wars.", G.Colors.White);
			m_FilesDetail.Text = SpaceText(m_Folder.Text);
			UpdateFileButtons();
		}

		static string SpaceText(string dir)
		{
			long free = InstallDir.FreeBytes(dir);
			string need = SpanishText.F("needs about {0} while installing, {1} after", Mb(InstallDir.PeakBytes), Mb(InstallDir.InstalledBytes));
			return free < 0 ? SpanishText.L("Game files: ") + need + "." : SpanishText.F("Free on this drive: {0}  ·  the game {1}.", Mb(free), need);
		}

		void BrowseFolder()
		{
			if (m_FolderDialog == null)
			{
				m_FolderDialog = new G.FileDialog { FileMode = G.FileDialog.FileModeEnum.OpenDir, Access = G.FileDialog.AccessEnum.Filesystem, Title = "Install folder", UseNativeDialog = true };
				m_FolderDialog.DirSelected += d =>
				{
					// a chosen parent folder gets its own "Contract Wars" subfolder, as installers do
					string dir = System.IO.Path.GetFileName(d.TrimEnd('/', '\\')).Equals("Contract Wars", StringComparison.OrdinalIgnoreCase) ? d : System.IO.Path.Combine(d, "Contract Wars");
					m_Folder.Text = dir;
					if (NeedFolder) ShowFolderPrompt(); else ApplyFolder(dir);
				};
				AddChild(m_FolderDialog);
			}
			string start = m_Folder.Text;
			while (!System.IO.Directory.Exists(start) && System.IO.Path.GetDirectoryName(start) is string up && up != start) start = up;
			m_FolderDialog.CurrentDir = start;
			m_FolderDialog.PopupCentered(new G.Vector2I(900, 560));
		}

		/// use this folder: create it, remember it, and check the game files there
		void ApplyFolder(string dir)
		{
			if (m_CheckRunning || m_DownloadRunning || m_ConvRunning) return;
			dir = (dir ?? "").Trim();
			try
			{
				if (dir.Length == 0 || !System.IO.Path.IsPathRooted(dir)) throw new ArgumentException("Enter a full folder path.");
				// create it and make sure it is writable before switching to it
				string full = System.IO.Path.GetFullPath(dir);
				System.IO.Directory.CreateDirectory(full);
				string probe = System.IO.Path.Combine(full, ".write_test");
				System.IO.File.WriteAllText(probe, ""); System.IO.File.Delete(probe);
				InstallDir.Set(full);
			}
			catch (Exception e)
			{
				SetStatus(m_FilesStatus, SpanishText.L("Can't install there: ") + e.Message, Red);
				return;
			}
			m_Folder.Text = InstallDir.Dir;
			SaveConfig();
			StartCheck();
		}

		void StartCheck()
		{
			if (!m_ManifestOk || m_CheckRunning || m_DownloadRunning) return;
			m_CheckRunning = true;
			SetStatus(m_FilesStatus, "Checking game files…", G.Colors.White);
			m_FilesDetail.Text = m_Files.Root;
			m_Progress.Visible = true;
			m_Files.StartCheck();
			UpdateFileButtons();
		}

		void StartDownload()
		{
			if (m_CheckRunning || m_DownloadRunning || m_Files.Missing.Count == 0) return;
			m_DownloadRunning = true;
			m_SpeedBytes = 0; m_SpeedClock = 0; m_Speed = 0;
			m_Progress.Visible = true;
			m_Files.StartDownload();
			UpdateFileButtons();
		}

		void OnCheckDone()
		{
			m_CheckRunning = false;
			m_Progress.Visible = false;
			int missing = m_Files.Missing.Count;
			if (m_Files.Error != null) SetStatus(m_FilesStatus, m_Files.Error, Red);
			else if (missing == 0)
			{
				SetStatus(m_FilesStatus, SpanishText.F("All {0} game files are installed ({1}).", m_Files.Total, Mb(m_Files.TotalBytes)), Green);
				if (!CW.Port.Bundles.ConvertedMarker.Complete || !CW.Port.Bundles.ConvertRun.ClientDataReady()) { StartConvert(); return; }
			}
			else SetStatus(m_FilesStatus, SpanishText.F("{0} of {1} game files are missing ({2} to download).", missing, m_Files.Total, Mb(m_Files.MissingBytes)), Gold);
			m_FilesDetail.Text = m_Files.Root;
			UpdateFileButtons();
		}

		void OnDownloadDone()
		{
			m_DownloadRunning = false;
			int failed = m_Files.Failed;
			string[] names;
			lock (m_Files.FailedFiles) names = m_Files.FailedFiles.Take(3).ToArray();
			StartCheck();   // recount what's still missing
			if (failed > 0)
				m_FilesDetail.Text = SpanishText.F("{0} file(s) could not be downloaded: ", failed) + string.Join(", ", names) + (failed > names.Length ? ", …" : "");
		}

		/// Converting stage: the downloaded bundles -> the files the game loads (user://converted); once every bundle is
		/// converted the downloaded ones are deleted (CdnFiles.RemoveConverted)
		void StartConvert()
		{
			m_ConvRunning = true;
			m_Progress.Visible = true; m_Progress.Value = 0;
			SetStatus(m_FilesStatus, "Converting game files…", G.Colors.White);
			m_FilesDetail.Text = SpanishText.L("into ") + CW.Port.Bundles.ConvertedMarker.Root;
			m_Conv.Start(m_Files.Listed, m_Files.Root);
			UpdateFileButtons();
		}

		void OnConvertDone()
		{
			m_ConvRunning = false; m_Progress.Visible = false;
			UnityLoader.ResetConvertedRoot();   // the game started from this launcher picks up what was just converted
			if (m_Conv.Error != null) SetStatus(m_FilesStatus, m_Conv.Error, Red);
			else if (m_Conv.Failed > 0) SetStatus(m_FilesStatus, SpanishText.F("{0} file(s) could not be converted; the downloaded files are kept.", m_Conv.Failed), Gold);
			else if (m_Conv.Complete)
			{
				int n = m_Files.RemoveConverted(out long freed);
				SetStatus(m_FilesStatus, SpanishText.F("All game files are converted. Removed {0} downloaded files ({1}).", n, Mb(freed)), Green);
			}
			else SetStatus(m_FilesStatus, SpanishText.F("Converted {0} files. {1} downloaded files have no converter yet and are kept.", m_Conv.Done, m_Conv.NotConverted.Count), Green);
			UpdateFileButtons();
		}

		void UpdateFileButtons()
		{
			bool busy = m_CheckRunning || m_DownloadRunning || m_ConvRunning;
			bool complete = m_ManifestOk && !busy && m_Files.Error == null && m_Files.Missing.Count == 0;
			m_Continue.Visible = complete;
			m_Install.Visible = m_ManifestOk && !busy && NeedFolder;
			m_Folder.Editable = !busy;
			m_Browse.Disabled = busy;
			if (NeedFolder) { m_Continue.Visible = false; m_Recheck.Visible = false; m_Download.Visible = false; m_PlayAnyway.Visible = false; m_Cancel.Visible = false; return; }
			m_Download.Visible = m_ManifestOk && !busy && m_Files.Missing.Count > 0;
			m_Cancel.Visible = m_DownloadRunning;
			m_Recheck.Visible = m_ManifestOk && !busy && !complete;
			m_PlayAnyway.Visible = !busy && !complete && (!m_ManifestOk || m_Files.Failed > 0 || m_Files.Error != null);
			m_ServerPick.Disabled = m_Booted;   // the game is already running against one server
		}

		void TickFiles(double dt)
		{
			if (m_ConvRunning)
			{
				m_Progress.Value = m_Conv.Progress;
				SetStatus(m_FilesStatus, SpanishText.F("Converting game files… {0} of {1}  ({2})", m_Conv.Done, m_Conv.Total, m_Conv.Current), G.Colors.White);
				if (!m_Conv.Busy) OnConvertDone();
			}
			else if (m_CheckRunning)
			{
				m_Progress.Value = m_Files.Total == 0 ? 0 : (double)m_Files.Checked / m_Files.Total;
				if (!m_Files.Busy) OnCheckDone();
			}
			else if (m_DownloadRunning)
			{
				long done = System.Threading.Interlocked.Read(ref m_Files.BytesDone), total = Math.Max(1, m_Files.BytesToGet);
				m_SpeedClock += dt;
				if (m_SpeedClock >= 1.0) { m_Speed = (done - m_SpeedBytes) / m_SpeedClock; m_SpeedBytes = done; m_SpeedClock = 0; }
				m_Progress.Value = (double)done / total;
				int files = m_Files.Done + m_Files.Failed, of = m_Files.Missing.Count;
				SetStatus(m_FilesStatus, SpanishText.F("Downloading… {0} of {1}  ({2} of {3} files)", Mb(done), Mb(total), files, of), G.Colors.White);
				m_FilesDetail.Text = m_Speed > 0 ? SpanishText.F("{0}/s  ·  from the original CDN into {1}", Mb((long)m_Speed), m_Files.Root) : SpanishText.L("from the original CDN into ") + m_Files.Root;
				if (!m_Files.Busy) OnDownloadDone();
			}
		}

		// ------------------------------------------------------------------ page 2: login

		void ShowLogin()
		{
			if (m_CheckRunning || m_DownloadRunning || m_ConvRunning) return;
			if (IsOffline && OfflineCache.Source == null)
			{
				SetStatus(m_FilesStatus, "Offline play needs the game data from one sign-in: sign in on Remastered once, then choose Offline.", Gold);
				return;
			}
			m_Stage = Stage.Login;
			m_FilesPage.Visible = false;
			m_LoginPage.Visible = true;
			m_LoginServer.Text = SpanishText.L(Current.Name) + (IsOfficial || IsOffline ? "" : "  (" + (Current.Address ?? RemasteredAddress) + ")");
			m_SignUp.Visible = IsOfficial;
			m_LoginHint.Visible = !IsOfficial;
			m_EmailBox.Visible = m_PassBox.Visible = !IsOffline;
			m_LoginHint.Text = SpanishText.L(IsOffline
				? "Offline: play locally against bots, no server needed. What you earn offline stays on this computer."
				: "New here? Log in with your original Contract Wars email to bring your profile over, or start fresh.");
			if (IsOffline) { StartOffline(); return; }
			m_ShowGame.Visible = false;
			if (string.IsNullOrEmpty(m_Email.Text)) m_Email.Text = CW.Port.Prefs.GetString("Login") ?? "";
			// dev runs only (--cw-launcher, driven by --cw-click / --cw-shot): CW_FILL_EMAIL / CW_FILL_PASS fill the fields
			if (CW.Port.CmdLine.UserArgs.Contains("--cw-launcher") && System.Environment.GetEnvironmentVariable("CW_FILL_EMAIL") is { Length: > 0 } fe)
			{ m_Email.Text = fe; m_Password.Text = System.Environment.GetEnvironmentVariable("CW_FILL_PASS") ?? ""; }
			m_HasSavedPass = CW.Port.Prefs.GetInt("SavePass") != 0 && !string.IsNullOrEmpty(CW.Port.Prefs.GetString("Password"));
			m_Remember.ButtonPressed = CW.Port.Prefs.GetInt("SavePass") != 0;
			m_Password.PlaceholderText = m_HasSavedPass ? "Saved password" : "";
			SetStatus(m_LoginStatus, "", G.Colors.White);
			SetLoginEnabled(true);
			if (string.IsNullOrEmpty(m_Email.Text)) m_Email.GrabFocus(); else m_Password.GrabFocus();
		}

		/// Offline: no account to type; the game signs in from the offline copy as the account it was kept for
		void StartOffline()
		{
			SaveConfig();
			WebArchive.SelectOffline(OfflineCache.Source);
			string mail = CW.Port.Prefs.GetString("Login") is { Length: > 0 } l ? l : "offline";
			m_LastLogin = (mail, "", CW.Port.Prefs.GetInt("SavePass") != 0);
			ProceedLogin();
		}

		void SetLoginEnabled(bool on)
		{
			m_Email.Editable = on;
			m_Password.Editable = on;
			m_Remember.Disabled = !on;
			m_LoginButton.Disabled = !on;
			m_Back.Disabled = !on;
		}

		void OnLogin()
		{
			if (m_Stage != Stage.Login) return;
			string mail = m_Email.Text.Trim(), pass = m_Password.Text;
			if (mail.Length == 0) { SetStatus(m_LoginStatus, "Enter your email.", Red); m_Email.GrabFocus(); return; }
			if (pass.Length == 0 && !m_HasSavedPass) { SetStatus(m_LoginStatus, "Enter your password.", Red); m_Password.GrabFocus(); return; }
			SaveConfig();
			WebArchive.Select(IsOfficial ? WebArchive.Mode.Record : WebArchive.Mode.Server, Current.Address);
			m_LastLogin = (mail, pass, m_Remember.ButtonPressed);
			// a fresh account that never imported: offer to import now, before the game boots and loads the profile
			if (MaybeOfferImportLater()) return;
			ProceedLogin();
		}

		/// resume the login after the import dialog (import done, or kept fresh): boot the game and sign in
		void ContinueLoginAfterImport() => ProceedLogin();

		void ProceedLogin()
		{
			m_Pending = m_LastLogin;
			m_Sent = false;
			SetLoginEnabled(false);
			SetStage(Stage.Starting);
			SetStatus(m_LoginStatus, m_Booted ? "Signing in…" : "Starting the game…", G.Colors.White);
			if (!m_Booted)
			{
				m_Booted = true;
				Boot?.Invoke();
			}
		}

		/// PopupGUI, every frame its login popup is up (instead of drawing it): send the launcher's pending login
		internal void OnLoginPopup(PopupGUI popup)
		{
			if (m_Pending is not { } p || m_Sent) return;
			Main.SavePass = p.remember;
			popup.SetLauncherCredentials(p.mail, p.pass);
			if (popup.SendStandaloneLogin(OnLoginOk, OnLoginFailed))
			{
				m_Sent = true;
				SetStage(Stage.SigningIn);
				SetStatus(m_LoginStatus, "Signing in…", G.Colors.White);
			}
		}

		void OnLoginOk()
		{
			m_Pending = null;
			SetStage(Stage.Loading);
			SetStatus(m_LoginStatus, "Signed in. Loading your profile…", Green);
		}

		void OnLoginFailed(int code, int timeLeft)
		{
			m_Pending = null;
			SetStage(Stage.Login);
			if (IsOffline)
			{
				SetStatus(m_LoginStatus, "The offline copy of the game data could not sign you in. Sign in on Remastered once more, then try Offline again.", Red);
				m_Back.Disabled = false;
				return;
			}
			if (code == 2001 && !IsOfficial) { SetLoginEnabled(true); ShowImportDialog(); return; }   // not registered here: import or start fresh
			string msg = code switch
			{
				1001 => "Wrong email or password.",
				1006 => SpanishText.F("Too many attempts. Try again in {0} s.", timeLeft),
				1007 => "Your saved password has expired. Type your password.",
				_ => IsOfficial ? "Login failed: the official server didn't accept it or couldn't be reached." : SpanishText.F("Login failed: no answer from the Remastered server at {0}. Is it running?", Current.Address),
			};
			if (code == 1007) { m_HasSavedPass = false; m_Password.PlaceholderText = ""; }
			SetStatus(m_LoginStatus, msg, Red);
			SetLoginEnabled(true);
			m_Password.GrabFocus();
		}

		void SetStage(Stage s) { m_Stage = s; m_StageTime = 0; }

		void TickLogin()
		{
			TickImport();
			if (m_Stage == Stage.SigningIn && m_StageTime > 30)
				SetStatus(m_LoginStatus, "Still waiting for the server…", Gold);
			if (m_Stage == Stage.Loading)
			{
				if (!LoadProfile.splashScreenOn) { Leave(); return; }   // START pressed: the main menu is coming up
				if (m_StageTime > 45 && !m_ShowGame.Visible)
				{
					SetStatus(m_LoginStatus, "The profile is taking long to load. \"Show game\" shows the game's own screen.", Gold);
					m_ShowGame.Visible = true;
				}
			}
		}

		/// fade out over the main menu and go away (input returns to the game)
		void Leave()
		{
			if (m_Stage == Stage.Leaving) return;
			SetStage(Stage.Leaving);
			// logged in, the main menu is up: the Remastered server's welcome message, if it has one
			if (WebArchive.Current == WebArchive.Mode.Server) WelcomeBanner.Fetch(GetTree().Root, WebArchive.ServerBase);
			var tw = CreateTween();
			tw.TweenProperty(m_Root, "modulate:a", 0f, 0.4f);
			tw.TweenCallback(G.Callable.From(QueueFree));
		}

		public override void _Process(double delta)
		{
			m_StageTime += delta;
			m_Clock += delta;
			TickBars(delta);
			TickWelcome();
			TickFiles(delta);
			TickLogin();
			TickUpdate();
		}
	}
}
