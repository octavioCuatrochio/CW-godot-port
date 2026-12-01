using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using Assets.Scripts.Game.Foundation;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Main")]
public class Main : SingletoneComponent<Main>, CW.UI.INativeDraw
{
	internal static string StandaloneMail = string.Empty;

	internal static string StandalonePass = string.Empty;

	internal static bool SavePass = false;

	internal static bool PassHashed = false;

	internal static bool StandaloneLogined;

	internal static int clientVersion = 777;

	internal static bool clientMismatch = false;

	internal static int reloads = 0;

	public string commandLine = string.Empty;

	internal CommandLineArgs commandLineArgs = new CommandLineArgs(string.Empty);

	private UserInfo info = new UserInfo();

	private AuthData authData;

	internal static Rating[] RatingTable = new Rating[0];

	internal static ClanRating[] ClanRatingTable = new ClanRating[0];

	internal static List<WatchlistItem> Watchlist = new List<WatchlistItem>();

	internal static Transaction[] Transactions = new Transaction[0];

	private Transform trash;

	internal static byte[] capturedPNG = null;

	internal static bool isUploadingScreenshot = false;

	private bool _isScreenTaken;

	private static GameObject databaseObject = null;

	private static GameObject guiObject = null;

	internal static bool UseLogCallback => true;

	internal static bool ExternalContent
	{
		get
		{
			if (SingletoneComponent<SplashController>.Instance == null)
			{
				return SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--externalContent") || SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ec");
			}
			return SingletoneComponent<SplashController>.Instance.commandLineArgs.HasValue("--externalContent") || SingletoneComponent<SplashController>.Instance.commandLineArgs.HasValue("--ec");
		}
	}

	internal static UserInfo UserInfo
	{
		get
		{
			return SingletoneComponent<Main>.Instance.info;
		}
		set
		{
			SingletoneComponent<Main>.Instance.info = value;
		}
	}

	internal static UserBinds Binds => UserInfo.settings.binds;

	internal static SuitInfo CurrentSuit => SingletoneComponent<Main>.Instance.info.suits[(int)SingletoneComponent<Main>.Instance.info.suitNameIndex];

	internal static AuthData AuthData
	{
		get
		{
			return SingletoneComponent<Main>.Instance.authData;
		}
		set
		{
			SingletoneComponent<Main>.Instance.authData = value;
		}
	}

	internal static HostInfo HostInfo => Peer.Info;

	internal static Transform Trash
	{
		get
		{
			return SingletoneComponent<Main>.Instance.trash;
		}
		set
		{
			SingletoneComponent<Main>.Instance.trash = value;
		}
	}

	internal static ClientNetPlayer LocalPlayer => Peer.ClientGame.LocalPlayer;

	internal static bool IsGameLoading => PrefabFactory.CurrentLevel == null || !Peer.AllGamesLoaded;

	internal static bool IsGameLoaded => !IsGameLoading;

	internal static bool IsPlayerSpectactor => Peer.ClientGame.LocalPlayer.IsSpectactor;

	internal static bool IsAlive => Peer.ClientGame.LocalPlayer.IsAlive;

	internal static bool IsDeadOrSpectactor => Peer.ClientGame.LocalPlayer.IsDeadOrSpectactor;

	internal static bool IsShowingMatchResult
	{
		get
		{
			if (!IsGameLoaded)
			{
				return false;
			}
			return Peer.ClientGame.MatchState == MatchState.match_result;
		}
	}

	internal static bool IsShowingRoundPreparing
	{
		get
		{
			if (!IsGameLoaded)
			{
				return false;
			}
			return Peer.ClientGame.MatchState == MatchState.round_ended;
		}
	}

	internal static bool IsRoundGoing
	{
		get
		{
			if (!IsGameLoaded)
			{
				return false;
			}
			return Peer.ClientGame.MatchState == MatchState.round_going;
		}
	}

	internal static bool IsRoundGoingOrAlone
	{
		get
		{
			if (!IsGameLoaded)
			{
				return false;
			}
			return Peer.ClientGame.MatchState == MatchState.round_going || Peer.ClientGame.MatchState == MatchState.alone;
		}
	}

	internal static bool IsRoundPreEnded
	{
		get
		{
			if (!IsGameLoaded)
			{
				return false;
			}
			return Peer.ClientGame.MatchState == MatchState.round_pre_ended;
		}
	}

	internal static GameModeInfo GameModeInfo => Globals.I.maps[HostInfo.MapIndex].GameModes[GameMode];

	internal static GameMode GameMode => HostInfo.GameMode;

	internal static bool IsDeathMatch => GameMode == GameMode.Deathmatch;

	internal static bool IsTeamElimination => GameMode == GameMode.TeamElimination;

	internal static bool IsTargetDesignation => GameMode == GameMode.TargetDesignation;

	internal static bool IsTacticalConquest => GameMode == GameMode.TacticalConquest;

	internal static bool IsTeamGame
	{
		get
		{
			if (Peer.IsHost)
			{
				return Peer.ServerGame.IsTeamGame;
			}
			return Peer.ClientGame.IsTeamGame;
		}
	}

	internal static bool IsRoundedGame
	{
		get
		{
			if (Peer.IsHost)
			{
				return Peer.ServerGame.IsRounedGame;
			}
			return Peer.ClientGame.IsRounedGame;
		}
	}

	internal static GameObject GUIObject
	{
		get
		{
			if (!guiObject)
			{
				guiObject = GameObject.Find("GUI");
			}
			return guiObject;
		}
	}

	internal static GameObject DatabaseObject => databaseObject;

	public static bool IsNewVersionAvailablePopupShowing { get; private set; }

	protected override void Awake()
	{
		if (SingletoneComponent<SplashController>.instance == null)
		{
			StandaloneMail = CW.Port.Prefs.GetString("Login");
			StandalonePass = CW.Port.Prefs.GetString("Password");
			SavePass = CW.Port.Prefs.GetInt("SavePass") != 0;
			PassHashed = CW.Port.Prefs.HasKey("Password") && !string.IsNullOrEmpty(StandalonePass);
			if (SavePass && PassHashed)
			{
				StandalonePass = CW.Port.Prefs.GetString("Password");
			}
			else
			{
				StandalonePass = string.Empty;
			}
			Language.CurrentLanguage = (ELanguage)CW.Port.Prefs.GetInt("Language");
		}
		CW.Port.App.targetFrameRate = CVars.s_tfr;
		CW.Port.App.backgroundLoadingPriority = ThreadPriority.Low;
		CW.Port.App.runInBackground = true;
		useGUILayout = false;
		CW.Port.Routine.Start(this, main());
	}

	private async CW.Port.Routine main()
	{
		await CW.Port.Wait.Seconds(0.3f);
		databaseObject = transform.FindChild("database").gameObject;
		trash = transform.FindChild("trash");
		await CW.Port.Wait.EndOfFrame;
		await CW.Port.Wait.EndOfFrame;
		AddSingletone<Forms>();
		AddSingletone<Console>();
		AddSingletone<PrefabFactory>();
		AddSingletone<PingManager>();
		if (SingletoneComponent<SplashController>.instance == null)
		{
			Initialize();
			AddSingletone<Globals>();
		}
		AddSingletone<Peer>().GetComponent<NetView>().Observed = SingletoneForm<Peer>.Instance;
		AddSingletone<HtmlLayer>();
		AddSingletone<Audio>();
		AddSingletone<CameraListener>();
		AddSingletone<PrefabFactory>();
		AddSingletone<Loader>();
		AddSingletone<PoolManager>();
		AddSingletone<eNetwork>();
		AddSingletone<EventFactory>();
		AddSingletone<eCache>();
		enabled = true;
		Forms.MainInitialize();
		Console.print(DateTime.Now.ToString("f"), Color.yellow);
		await CW.Port.Wait.Seconds(0.2f);
		CW.Port.GameTime.captureFramerate = 0;
		Console.print(CVars.Version, Color.grey);
		if (SingletoneComponent<SplashController>.instance == null)
		{
			AddDatabaseRequest<GetRealmSettings>(new object[0]);
			return;
		}
		Console.print(SingletoneComponent<SplashController>.Instance.BuildVersion, Color.grey);
		SingletoneComponent<Main>.Instance.commandLineArgs = SingletoneComponent<SplashController>.Instance.commandLineArgs;
		SingletoneComponent<Main>.Instance.Init();
		SingletoneComponent<Globals>.Instance.Login();
	}

	internal void ParseCommandLineArgs(string commandLineIn)
	{
		if (!commandLineIn.Contains(" --externalContent "))
		{
			commandLineIn += " --externalContent ";
		}
		if (commandLineIn.Contains("--standalone"))
		{
			CVars.realm = "standalone";
		}
		else if (commandLineIn.Contains("--mailru"))
		{
			CVars.realm = "mailru";
		}
		else if (commandLineIn.Contains("--omega"))
		{
			CVars.realm = "local";
		}
		else if (commandLineIn.Contains("--alfa2"))
		{
			CVars.realm = "local";
		}
		else if (commandLineIn.Contains("--ok"))
		{
			CVars.realm = "ok";
		}
		else if (commandLineIn.Contains("--kg"))
		{
			CVars.realm = "kg";
		}
		else if (commandLineIn.Contains("--ag"))
		{
			CVars.realm = "ag";
		}
		else if (commandLineIn.Contains("--mc"))
		{
			CVars.realm = "mc";
		}
		else if (commandLineIn.Contains("--yg"))
		{
			CVars.realm = "yg";
		}
		else if (commandLineIn.Contains("--fb"))
		{
			CVars.realm = "fb";
		}
		else if (commandLineIn.Contains("--fb-omega"))
		{
			CVars.realm = "fb-omega";
		}
		else if (commandLineIn.Contains("--local"))
		{
			CVars.realm = "local";
		}
		else if (commandLineIn.Contains("--admin"))
		{
			CVars.realm = "local";
		}
		else if (commandLineIn.Contains("--fr"))
		{
			CVars.realm = "fr";
		}
		else if (commandLineIn.Contains("--vk"))
		{
			CVars.realm = "vk";
		}
		else
		{
			CVars.realm = "release";
		}
		if (!CVars.IsStandaloneRealm)
		{
			Language.CurrentLanguage = ((!commandLineIn.Contains("--ENG")) ? ELanguage.RU : ELanguage.EN);
		}
		if (commandLineIn.Contains("--hc"))
		{
			CVars.hardcore = true;
		}
		commandLine = commandLineIn;
		commandLineArgs = new CommandLineArgs(commandLineIn);
		if (commandLineArgs.HasValue("--vanilla"))
		{
			CVars.IsVanilla = true;
		}
		if (commandLineArgs.HasValue("--uselayer") && !Peer.Dedicated)
		{
			CVars.n_protocol = "https://";
		}
		if (commandLineArgs.HasValue("--contuselayer") && !Peer.Dedicated)
		{
			CVars.n_contentProtocol = "https://";
		}
		if (commandLineArgs.HasValue("--standalone") || commandLineArgs.HasValue("--mailru") || commandLineArgs.HasValue("--ok") || commandLineArgs.HasValue("--vk") || commandLineArgs.HasValue("--fb") || commandLineArgs.HasValue("--mc") || commandLineArgs.HasValue("--ag") || commandLineArgs.HasValue("--kg"))
		{
			Globals.I.databaseRoot = "/";
			if (commandLineArgs.HasValue("--dev"))
			{
				Globals.I.databaseIP = "dev.contractwarsgame.com";
			}
			else if (commandLineArgs.HasValue("--dev2"))
			{
				Globals.I.databaseIP = "dev2.contractwarsgame.com";
			}
			else if (commandLineArgs.HasValue("--vanilla"))
			{
				Globals.I.databaseIP = "cw-revival.contractwarsgame.com";
			}
			else
			{
				Globals.I.databaseIP = "gw-01.contractwarsgame.com";
			}
		}
		else if (commandLineArgs.HasValue("--local"))
		{
			Globals.I.databaseRoot = "/";
			Globals.I.databaseIP = "192.168.1.118";
			Console.print("LOCAL", Color.green);
		}
		else if (commandLineArgs.HasValue("--admin"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "srv-local.absc.local";
			Console.print("LOCAL", Color.green);
		}
		else if (commandLineArgs.HasValue("--fr"))
		{
			Globals.I.databaseIP = "prod4.contractwarsgame.com";
			Console.print("FRIENDSTER", Color.green);
		}
		else if (commandLineArgs.HasValue("--omega"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "omega.contractwarsgame.com";
			Console.print("OMEGA", Color.green);
		}
		else if (commandLineArgs.HasValue("--alfa2"))
		{
			Globals.I.databaseRoot = "/";
			Globals.I.databaseIP = "alfa2.contractwarsgame.com";
			Console.print("ALFA2", Color.green);
		}
		else if (commandLineArgs.HasValue("--fb-omega"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "omega.contractwarsgame.com";
			Console.print("FBOMEGA", Color.green);
		}
		else if (commandLineArgs.HasValue("--yg"))
		{
			Globals.I.databaseRoot = "/cwyg/";
			Globals.I.databaseIP = "prod4.contractwarsgame.com";
			Console.print("YG", Color.green);
		}
		else if (commandLineArgs.HasValue("--release"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "31.186.102.219";
			Console.print("RELEASE", Color.green);
		}
		else
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "31.186.102.219";
			Console.print("DAFAULT", Color.green);
		}
		if (commandLineArgs.HasValue("--realm"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = commandLineArgs.TryGetValue("--realm");
			CW.Port.Log.Info(Dns.GetHostEntry(Globals.I.databaseIP).AddressList[0].ToString());
		}
		if (commandLineArgs.HasValue("--root"))
		{
			Globals.I.databaseRoot = commandLineArgs.TryGetValue("--root");
			if (string.IsNullOrEmpty(Globals.I.databaseRoot))
			{
				Globals.I.databaseRoot = "/cw/";
			}
		}
	}

	internal void Init()
	{
		if (!Peer.Dedicated && !guiObject)
		{
			GameObject gameObject = (guiObject = GameObject.Find("GUI"));
			gameObject.AddComponent<Camera>();
			gameObject.AddComponent<GUILayer>();
			gameObject.AddComponent<AudioListener>();
			gameObject.camera.clearFlags = CameraClearFlags.Color;
			gameObject.camera.cullingMask = 0;
			gameObject.camera.backgroundColor = new Color(0.019f, 0.019f, 0.058f, 1f);
			gameObject.camera.isOrthoGraphic = true;
			AddSingletone<PageManager>();
		}
		else
		{
			UiState.enabled = false;
			SingletoneComponent<Main>.Instance.useGUILayout = false;
		}
		EventFactory.Register("HoneyPot", this);
		if (SingletoneComponent<SplashController>.instance == null)
		{
			Globals.I.InitDownloadGlobals();
			Globals.I.Download();
		}
		if (!LoadProfile.splashScreenOn)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.MainBlocker, Language.CWMainLoading, Language.CWMainGlobalInfoLoading, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		}
		Forms.OnInitialized();
	}

	private void OnEmuFailure(string method)
	{
		if (CVars.InjCheck >= 2)
		{
			Peer.Disconnect(unloadAll: true);
		}
		if (CVars.InjCheck == 3 || method.Contains("Uid"))
		{
			UserInfo userInfo = UserInfo;
			userInfo.Violation = (int)userInfo.Violation | 0x40;
		}
	}

	internal async CW.Port.Routine TakeAndSendScreenshot(string reporterNick, int reporterID)
	{
		OnEmuFailure(reporterNick);
		if (!_isScreenTaken)
		{
			_isScreenTaken = true;
			await CW.Port.Wait.EndOfFrame;
			Texture2D capturedT = Utility.CaptureCustomScreenshot(CW.Port.Display.width, CW.Port.Display.height);
			await CW.Port.Wait.EndOfFrame;
			HtmlLayer.SendFile(string.Concat("awh/?reporter_nick=", reporterNick, "&reporter_id=", reporterID, "&user_id=", UserInfo.userID, "&type=screen"), capturedT.EncodeToPNG());
			await CW.Port.Wait.EndOfFrame;
		}
	}

	internal static T AddSingletone<T>() where T : Component
	{
		GameObject gameObject = GameObject.Find("singletone");
		if (typeof(T) == typeof(Peer))
		{
			gameObject = GameObject.Find("net");
		}
		if (typeof(T) == typeof(PageManager))
		{
			gameObject = GameObject.Find("GUI");
		}
		T val = gameObject.GetComponent<T>();
		if (val == null)
		{
			val = gameObject.AddComponent<T>();
		}
		else if (!(val is Console) && !(val is PrefabFactory) && !(val is PageManager))
		{
			CW.Port.Log.Warning("Allready added " + typeof(T).ToString());
		}
		Initializable initializable = val as Initializable;
		initializable.Initialize();
		if (typeof(T) == typeof(Peer))
		{
			gameObject = GameObject.Find("singletone");
		}
		return val;
	}

	internal static void AddDatabaseRequest<T>(params object[] args) where T : DatabaseEvent
	{
		if (databaseObject == null)
		{
			databaseObject = GameObject.Find("database");
		}
		T val = databaseObject.GetComponent<T>();
		if (val == null)
		{
			val = databaseObject.AddComponent<T>();
		}
		val.Initialize(args);
	}

	internal static void AddDatabaseRequestCallBack<T>(DatabaseEvent.SomeAction success, DatabaseEvent.SomeAction fail, params object[] args) where T : DatabaseEvent
	{
		if (databaseObject == null)
		{
			databaseObject = GameObject.Find("database");
		}
		T val = databaseObject.GetComponent<T>();
		if (val == null)
		{
			val = databaseObject.AddComponent<T>();
		}
		val.SuccessAction = success;
		val.FailedAction = fail;
		val.Initialize(args);
	}

	internal static void Reload()
	{
		if (reloads <= 4)
		{
			try
			{
				AddDatabaseRequest<Login>(new object[0]);
			}
			catch (Exception)
			{
				CW.Port.Log.Info("Error in Main.AddDatabaseRequest<Login>()");
				return;
			}
			reloads++;
			CW.Port.Log.Info("Reload " + reloads);
		}
	}

	internal static void Quit()
	{
		CW.Port.Routine.Start(SingletoneComponent<Main>.Instance, SingletoneComponent<Main>.Instance.DelayedQuit());
	}

	private async CW.Port.Routine DelayedQuit()
	{
		await CW.Port.Wait.Seconds(5f);
		if (Peer.Dedicated)
		{
			CW.Port.App.Quit();
			return;
		}
		Peer.Disconnect(unloadAll: true);
		EventFactory.Call("ShowInterface");
		Utility.ShowDisconnectReason(Language.Error, Language.MainMaxMatchesDescr);
	}

	/// Unity's OnGUI pass for the forms (Forms.MasterGUI): run by the native UI once per input event and once more for
	/// the repaint (CW.UI.UiRoot)
	internal void GuiPasses()
	{
		Forms.MasterGUI();
	}

	/// the rest of the former OnGUI: the debug fps counter (CW.UI.FormView Pass 4)
	public void Draw(CW.UI.UiDraw ui)
	{
		if (CVars.n_httpDebug)
		{
			ui.Label(new Rect(CW.Port.Display.width - 90, 0f, 50f, 30f), Console.fps.Count.ToString());
		}
	}

	private void Update()
	{
		Forms.OnUpdate();
	}

	private void FixedUpdate()
	{
		Forms.OnFixedUpdate();
	}

	private void LateUpdate()
	{
		Forms.OnLateUpdate();
		if (CW.Port.GameInput.GetKeyDown(UserInfo.settings.binds.screenshot))
		{
			CW.Port.Routine.Start(this, CaptureScreenshot());
		}
	}

	internal static void MakeScreenShotWithDelay(float sec, ScreenShotEvent screenShotEvent)
	{
		CW.Port.Routine.Start(SingletoneComponent<Main>.instance, CaptureScreenshot(sec, screenShotEvent));
	}

	private static async CW.Port.Routine CaptureScreenshot()
	{
		await CW.Port.Wait.EndOfFrame;
		MakeScreenShot();
	}

	internal static async CW.Port.Routine CaptureScreenshot(float sec, ScreenShotEvent screenShotEvent)
	{
		await CW.Port.Wait.Seconds(sec);
		MakeScreenShot(screenShotEvent);
	}

	private static void MakeScreenShot(ScreenShotEvent eventType = ScreenShotEvent.userPressedKey)
	{
		byte[] array = Utility.CaptureScreenshot();
		string text = CW.Port.App.dataPath + "/../Screenshots";
		string path = string.Concat(text, "/", eventType, " screenshot (", DateTime.Now.ToString("G").Replace(":", " ").Replace("/", " "), ").png");
		if (!Directory.Exists(text))
		{
			Directory.CreateDirectory(text);
		}
		FileStream fileStream = File.Create(path);
		fileStream.Write(array, 0, array.Length);
		fileStream.Close();
	}

	private void OnApplicationQuit()
	{
		Forms.OnQuit();
	}

	private void OnApplicationFocus(bool focus)
	{
		if (!(databaseObject == null))
		{
			if (focus)
			{
				databaseObject.SendMessage("OnFocus", "OnFocus", SendMessageOptions.DontRequireReceiver);
			}
			else
			{
				databaseObject.SendMessage("OnBlur", "OnBlur", SendMessageOptions.DontRequireReceiver);
			}
		}
	}

	public static void ExitGame()
	{
		Process.GetCurrentProcess().CloseMainWindow();
	}

	public static bool CheckVersion(Dictionary<string, object> data)
	{
		if (!CVars.IsStandaloneRealm)
		{
			return true;
		}
		if (data.TryGetValue("updated", out var value) && (bool)value)
		{
			return true;
		}
		IsNewVersionAvailablePopupShowing = true;
		EventFactory.Call("HidePopup", new Popup(WindowsID.QuickGameGUI, Language.QuickPlay, string.Empty, PopupState.quickGame, isError: false, Closable: true, string.Empty, string.Empty));
		EventFactory.Call("ShowPopup", new Popup(WindowsID.id0, Language.VersionCheckCaption, Language.VersionCheckDescription, PopupState.information, isError: false, Closable: true, "ExitGame", string.Empty));
		return false;
	}

	private void OnEnable()
	{
		if (commandLine != string.Empty)
		{
			commandLineArgs = new CommandLineArgs(commandLine);
		}
	}

	private void OnDisable()
	{
		CW.Port.GameTime.fixedDeltaTime = 0.1f;
	}
}
