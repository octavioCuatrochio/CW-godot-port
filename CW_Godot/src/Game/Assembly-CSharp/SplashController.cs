using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using CW.Port;
using CW.UI;

public class SplashController : SingletoneComponent<SplashController>, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private AsyncOperation _asyncOperation;

	private CW.Port.WebRequest _downloader;

	private AssetBundleRequest _request;

	public string commandLine = string.Empty;

	internal CommandLineArgs commandLineArgs = new CommandLineArgs(string.Empty);

	private int _buildSize;

	public Texture2D KrutilkaSmall;

	public UiStyle PercentStyle;

	public UiStyle LoadingBuildStyle;

	public UiStyle BytesStyle;

	public string BuildVersion = "buildVersion";

	public bool buildLoaded;

	internal static bool ExternalContent => SingletoneComponent<SplashController>.Instance.commandLineArgs.HasValue("--externalContent") || SingletoneComponent<SplashController>.Instance.commandLineArgs.HasValue("--ec");

	public static bool IsFirstStart { get; private set; }

	private new void Awake()
	{
		Utility.FixResolution();
		IsFirstStart = CW.Port.Prefs.GetInt("FirstStart") == 0;
		if (IsFirstStart)
		{
			CW.Port.Prefs.DeleteAll();
			CW.Port.Prefs.SetInt("FirstStart", 1);
		}
		Main.StandaloneMail = CW.Port.Prefs.GetString("Login");
		Main.StandalonePass = CW.Port.Prefs.GetString("Password");
		Main.SavePass = CW.Port.Prefs.GetInt("SavePass") != 0;
		Main.PassHashed = CW.Port.Prefs.HasKey("Password") && !string.IsNullOrEmpty(Main.StandalonePass);
		if (Main.SavePass && Main.PassHashed)
		{
			Main.StandalonePass = CW.Port.Prefs.GetString("Password");
		}
		else
		{
			Main.StandalonePass = string.Empty;
		}
		Language.CurrentLanguage = (ELanguage)CW.Port.Prefs.GetInt("Language");
	}

	private void Start()
	{
		CW.Port.Object.DontDestroyOnLoad(this);
		Initialize();
		Globals globals = gameObject.AddComponent<Globals>();
		globals.Initialize();
		HtmlLayer htmlLayer = gameObject.AddComponent<HtmlLayer>();
		htmlLayer.Initialize();
		GetRealmSettings getRealmSettings = gameObject.AddComponent<GetRealmSettings>();
		getRealmSettings.Initialize();
	}

	internal async CW.Port.Routine OnGetRealmSettingsFinished()
	{
		if (CVars.realm == "ok")
		{
			await CW.Port.Wait.Seconds(2f);
		}
		Globals.I.InitDownloadGlobals();
		Globals.I.Download();
	}

	public void OnGlobalsDownloaded()
	{
		CW.Port.Routine.Start(this, DownloadBuild());
	}

	private async CW.Port.Routine DownloadBuild()
	{
		string sceneName = "build";
		if (Main.ExternalContent)
		{
			int version = 0;
			CW.Port.WebRequest meta = new CW.Port.WebRequest(WWWUtil.levelsWWW(sceneName).Replace(".unity3d", ".meta") + "?v=" + (int)DateTime.Now.TimeOfDay.TotalSeconds);
			await meta;
			if (meta.error != null)
			{
				CW.Port.Log.Error(meta.url + "\n" + meta.error);
				return;
			}
			if (meta.responseHeaders.TryGetValue("LAST-MODIFIED", out BuildVersion))
			{
				DateTime datetime = default;
				if (DateTime.TryParse(BuildVersion, out datetime))
				{
					version = Godot.Mathf.Abs((int)datetime.TimeOfDay.TotalSeconds);
				}
			}
			Dictionary<string, object> dict = ArrayUtility.FromJSON(meta.text, string.Empty);
			JSON.ReadWrite(dict, "size", ref _buildSize, isWrite: false);
			_buildSize /= 1024;
			string url = WWWUtil.levelsWWW(sceneName) + "?v=" + version;
			AssetBundleCreateRequest createRequest = null;
			if (CVars.IsStandaloneRealm)
			{
				createRequest = StandaloneCacher.GetCreateRequest(WWWUtil.levelsWWW(sceneName), version);
			}
			bool isCached;
			if (createRequest != null)
			{
				isCached = true;
				await createRequest;
				_request = createRequest.assetBundle.LoadAsync(string.Empty, typeof(CW.Port.Object));
			}
			else
			{
				_downloader = ((!CVars.IsStandaloneRealm) ? CW.Port.WebRequest.LoadFromCacheOrDownload(url, version) : new CW.Port.WebRequest(url));
				isCached = Caching.IsVersionCached(_downloader.url, version);
				await _downloader;
				if (_downloader.error != null)
				{
					CW.Port.Log.Error(_downloader.url + "\n" + _downloader.error);
					return;
				}
				if (CVars.IsStandaloneRealm)
				{
					StandaloneCacher.Cache(_downloader.bytes, WWWUtil.levelsWWW(sceneName), version);
				}
				_request = _downloader.assetBundle.LoadAsync(string.Empty, typeof(CW.Port.Object));
			}
			CW.Port.Log.Info("LoadFromCacheOrDownload " + version + " cached = " + isCached);
			if (_downloader != null)
			{
				CW.Port.Log.Info(_downloader.url);
			}
			SplashController splashController = this;
			string buildVersion = splashController.BuildVersion;
			splashController.BuildVersion = buildVersion + " v = " + version + "; cached = " + isCached;
			await _request;
		}
		SingletoneComponent<SplashController>.Instance.buildLoaded = true;
		_asyncOperation = CW.Port.App.LoadLevelAsync(sceneName);
		await _asyncOperation;
		Main main = CW.Port.Object.FindObjectOfType(typeof(Main)) as Main;
		main.Initialize();
		_downloader = null;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!buildLoaded)
		{
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			RotateGUI(angle, new Vector2(CW.Port.Display.width - 130 + KrutilkaSmall.width / 2, CW.Port.Display.height - 95 + KrutilkaSmall.height / 2));
			ui.DrawTexture(new Rect(CW.Port.Display.width - 130, CW.Port.Display.height - 95, KrutilkaSmall.width, KrutilkaSmall.height), KrutilkaSmall);
			RotateGUI(0f, Vector2.zero);
			int num = 0;
			if (_downloader != null)
			{
				num = (int)(_downloader.progress * 100f);
				ui.Label(new Rect(CW.Port.Display.width - 238, CW.Port.Display.height - 78, 100f, 50f), num + "%", PercentStyle);
				ui.Label(new Rect(CW.Port.Display.width - 238, CW.Port.Display.height - 80, 100f, 50f), _buildSize * num / 100 + " / " + _buildSize + " KB", BytesStyle);
			}
			else
			{
				ui.Label(new Rect(CW.Port.Display.width - 238, CW.Port.Display.height - 78, 100f, 50f), Language.LoadingBuild, LoadingBuildStyle);
			}
		}
	}

	public void RotateGUI(float angle, Vector2 center)
	{
		if (angle == 0f)
		{
			ui.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one);
		}
		else
		{
			ui.GuiRotateAroundPivot(angle, center);
		}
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
		if (commandLineArgs.HasValue("--uselayer"))
		{
			CVars.n_protocol = "https://";
		}
		if (commandLineArgs.HasValue("--contuselayer"))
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
		}
		else if (commandLineArgs.HasValue("--admin"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "srv-local.absc.local";
		}
		else if (commandLineArgs.HasValue("--omega"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "omega.contractwarsgame.com";
		}
		else if (commandLineArgs.HasValue("--alfa2"))
		{
			Globals.I.databaseRoot = "/";
			Globals.I.databaseIP = "alfa2.contractwarsgame.com";
		}
		else if (commandLineArgs.HasValue("--fb-omega"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "omega.contractwarsgame.com";
		}
		else if (commandLineArgs.HasValue("--yg"))
		{
			Globals.I.databaseRoot = "/cwyg/";
			Globals.I.databaseIP = "prod4.contractwarsgame.com";
		}
		else if (commandLineArgs.HasValue("--release"))
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "31.186.102.219";
		}
		else
		{
			Globals.I.databaseRoot = "/cw/";
			Globals.I.databaseIP = "31.186.102.219";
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
}
