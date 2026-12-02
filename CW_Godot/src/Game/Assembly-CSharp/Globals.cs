using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using DownloadGlobals;
using Ionic.Zip;
using SocketHttp;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Forms")]
internal class Globals : SingletoneComponent<Globals>, Convertible
{
	private const string VersionFileName = "LauncherVersion";

	private const string LauncherZipFileName = "Launcher.zip";

	private string _dpip;

	private bool _lockDBIP;

	public bool TESTERROR;

	public string[] contentIP;

	public string faciliatorIP = string.Empty;

	public string masterserverIP = string.Empty;

	public string exceptionWWW = "95.161.1.14/cw-omega/";

	public string databaseRoot = string.Empty;

	public string contentRoot = string.Empty;

	public bool mailruAuth;

	public string GameName = string.Empty;

	public int skillResetPrice = 15;

	public int skillResetPriceCR = 8000;

	public float undestructibleModCoef = 0.01f;

	public int buySPPrice = 100;

	public int MpCost = 10;

	public int buyNicknameChangePrice = 100;

	public int buyNickColorChangePrice = 1000;

	public int clanBasePrice = 750;

	public int clanExtendedPrice = 1250;

	public int clanPremiumPrice = 2500;

	public int clanCRPrice;

	public int clanExtendPrice = 500;

	public int ongoingRace;

	public string raceEnds = string.Empty;

	public int ClanAssignmentCost;

	public int ClanChangeUrlCost;

	public int ClanChangeTagColorCost;

	public ReloadScheme ReloadScheme;

	public string version;

	public int content_version;

	public int tracks;

	public int[] weaponSetPrices;

	public int[] unlockSetPrices;

	public int[] expTable;

	public int[] streakExp;

	public int[] masteringTable = new int[0];

	public int[] clanExpTable = new int[0];

	public RouletteInfo RouletteInfo;

	public List<PromoBonus> bonuses = new List<PromoBonus>();

	public string[] mapNames;

	public Map[] maps;

	public string roulette = string.Empty;

	public int ContractsUpdateCost = 50;

	public bool showPremiumBox;

	public int BadPing = 300;

	public int TeamPlayersOdds = 4;

	public int TeamWeightOdds = 20;

	public int NewTeamBalancing;

	public bool BalanceTeamAtStart;

	public float BeaconExp = 30f;

	public bool TutorialDisabled;

	public bool AdEnabled;

	public bool LegendaryKill;

	public int MasteringExpToNextPoint = 10000;

	public bool DisableHardcoreFriendlyFire;

	public int GpDiscount;

	public int GpDiscountTime;

	public int OngoingSeason;

	private GlobalData<Dictionary<string, object>[]> dataWeapons;

	private GlobalData<Dictionary<string, object>[]> dataAchievements;

	private GlobalData<Dictionary<string, object>[]> dataSkills;

	private GlobalData<Dictionary<string, object>[]> dataClanskills;

	private GlobalData<string[]> dataHints;

	private GlobalData<Dictionary<string, object>> dataTasks;

	private GlobalData<Dictionary<string, object>> dataBank;

	private GlobalData<Dictionary<string, object>[]> dataBoxes;

	private GlobalData<Dictionary<string, object>[]> dataWeapons2ndLang;

	private GlobalData<Dictionary<string, object>[]> dataAchievements2ndLang;

	private GlobalData<Dictionary<string, object>[]> dataSkills2ndLang;

	private GlobalData<Dictionary<string, object>[]> dataClanskills2ndLang;

	private GlobalData<string[]> dataHints2ndLang;

	private GlobalData<Dictionary<string, object>> dataTasks2ndLang;

	private GlobalData<Dictionary<string, object>> dataBank2ndLang;

	private GlobalData<Dictionary<string, object>[]> dataBoxes2ndLang;

	private GlobalData<Dictionary<string, object>[]> dataMaps;

	private GlobalData<Dictionary<string, object>> dataglobals;

	private GlobalData<Dictionary<string, object>> dataRoulette;

	private List<IDataDownloader> QueueDownloads = new List<IDataDownloader>();

	public static bool GlobalDebug;

	public static Globals I => SingletoneComponent<Globals>.Instance;

	public string databaseIP
	{
		get
		{
			return _dpip;
		}
		set
		{
			if (!_lockDBIP)
			{
				_dpip = value;
			}
		}
	}

	public bool IsSeasonGoing => OngoingSeason != 0;

	public Dictionary<string, object>[] weapons
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataWeapons.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataWeapons.Data, 
				ELanguage.EN => dataWeapons2ndLang.Data, 
				ELanguage.ES => SpanishTables.Weapons ?? dataWeapons2ndLang.Data, 
				_ => dataWeapons2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object>[] achievements
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataAchievements.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataAchievements.Data, 
				ELanguage.EN => dataAchievements2ndLang.Data, 
				ELanguage.ES => SpanishTables.Achievements ?? dataAchievements2ndLang.Data, 
				_ => dataAchievements2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object>[] skills
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataSkills.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataSkills.Data, 
				ELanguage.EN => dataSkills2ndLang.Data, 
				ELanguage.ES => SpanishTables.Skills ?? dataSkills2ndLang.Data, 
				_ => dataSkills2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object>[] ClanSkills
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataClanskills.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataClanskills.Data, 
				ELanguage.EN => dataClanskills2ndLang.Data, 
				ELanguage.ES => SpanishTables.Clanskills ?? dataClanskills2ndLang.Data, 
				_ => dataClanskills2ndLang.Data, 
			};
		}
	}

	public string[] hints
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataHints.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataHints.Data, 
				ELanguage.EN => dataHints2ndLang.Data, 
				ELanguage.ES => SpanishTables.Hints ?? dataHints2ndLang.Data, 
				_ => dataHints2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object> contracts
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataTasks.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataTasks.Data, 
				ELanguage.EN => dataTasks2ndLang.Data, 
				ELanguage.ES => SpanishTables.Tasks ?? dataTasks2ndLang.Data, 
				_ => dataTasks2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object>[] packages
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return dataBoxes.Data;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => dataBoxes.Data, 
				ELanguage.EN => dataBoxes2ndLang.Data, 
				ELanguage.ES => SpanishTables.Boxes ?? dataBoxes2ndLang.Data, 
				_ => dataBoxes2ndLang.Data, 
			};
		}
	}

	public Dictionary<string, object> CurrentBank
	{
		get
		{
			if (!CVars.IsStandaloneRealm)
			{
				return Bank;
			}
			return Language.CurrentLanguage switch
			{
				ELanguage.RU => Bank, 
				ELanguage.EN => Bank2ndLang, 
				_ => Bank2ndLang, 
			};
		}
	}

	public Dictionary<string, object> Bank => dataBank.Data;

	public Dictionary<string, object> Bank2ndLang => dataBank2ndLang.Data;

	private string LangPrefix
	{
		get
		{
			ELanguage currentLanguage = Language.CurrentLanguage;
			if (currentLanguage == ELanguage.RU)
			{
				return "Ru";
			}
			return "En";
		}
	}

	public void lockDBIP()
	{
		_lockDBIP = true;
	}

	public void unlockDBIP()
	{
		_lockDBIP = false;
	}

	[Obfuscation(Exclude = true)]
	public void WrongURL()
	{
		Console.print("WrongURL");
		CW.Port.Routine.StopAll(this);
		gameObject.SetActive(value: false);
	}

	public void SetActualBackEnd()
	{
		unlockDBIP();
		databaseIP = "gw-01.contractwarsgame.com";
		lockDBIP();
	}

	public void SetVanillaBackEnd()
	{
		unlockDBIP();
		databaseIP = "cw-revival.contractwarsgame.com";
		lockDBIP();
	}

	public void InitDownloadGlobals()
	{
		if (CVars.IsStandaloneBackend())
		{
			NewInitGlobalDatas();
		}
		else
		{
			OldInitGlobalDatas();
		}
		QueueDownloads.Add(dataglobals);
		QueueDownloads.Add(dataWeapons);
		QueueDownloads.Add(dataMaps);
		QueueDownloads.Add(dataAchievements);
		QueueDownloads.Add(dataSkills);
		QueueDownloads.Add(dataTasks);
		QueueDownloads.Add(dataBoxes);
		QueueDownloads.Add(dataClanskills);
		QueueDownloads.Add(dataHints);
		QueueDownloads.Add(dataBank);
		QueueDownloads.Add(dataRoulette);
		if (CVars.IsStandaloneRealm)
		{
			QueueDownloads.Add(dataWeapons2ndLang);
			QueueDownloads.Add(dataAchievements2ndLang);
			QueueDownloads.Add(dataSkills2ndLang);
			QueueDownloads.Add(dataClanskills2ndLang);
			QueueDownloads.Add(dataHints2ndLang);
			QueueDownloads.Add(dataTasks2ndLang);
			QueueDownloads.Add(dataBank2ndLang);
			QueueDownloads.Add(dataBoxes2ndLang);
		}
	}

	private void OldInitGlobalDatas()
	{
		bool flag = true;
		string text = ".php";
		string text2 = ".json";
		string text3 = ((!flag) ? text : text2);
		string text4 = LangPrefix.ToLower();
		dataglobals = new GlobalData<Dictionary<string, object>>(WWWUtil.infoWWW("globals" + text3), string.Empty);
		dataWeapons = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("weapons_" + text4 + text3), "weapons");
		dataMaps = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("maps" + text3), "maps");
		dataAchievements = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("achievements_" + text4 + text3), "achievements");
		dataSkills = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("skills_" + text4 + text3), "skills");
		dataTasks = new GlobalData<Dictionary<string, object>>(WWWUtil.infoWWW("tasks_" + text4 + text3), "tasks");
		dataBoxes = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("boxes" + text4 + text3), "packages");
		dataClanskills = new GlobalData<Dictionary<string, object>[]>(WWWUtil.infoWWW("clanskills_" + text4 + text3), "clan_skills");
		dataHints = new GlobalData<string[]>(WWWUtil.infoWWW("hints_" + text4 + text3), "hints");
		dataBank = new GlobalData<Dictionary<string, object>>(WWWUtil.infoWWW("bankPackages" + text3), string.Empty);
		dataRoulette = new GlobalData<Dictionary<string, object>>(WWWUtil.infoWWW("roulette" + text3), string.Empty);
	}

	private void NewInitGlobalDatas()
	{
		dataglobals = new GlobalData<Dictionary<string, object>>(GlobalDataUri("Globals"), string.Empty);
		dataMaps = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Maps"), "maps");
		string text = ((!CVars.IsStandaloneRealm) ? LangPrefix : "Ru");
		dataWeapons = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Weapons" + text), "weapons");
		dataAchievements = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Achievements" + text), "achievements");
		dataSkills = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Skills" + text), "skills");
		dataTasks = new GlobalData<Dictionary<string, object>>(GlobalDataUri("Task" + text), "tasks");
		dataClanskills = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("ClanSkills" + text), "clan_skills");
		dataHints = new GlobalData<string[]>(GlobalDataUri("Hints" + text), "hints");
		dataBank = new GlobalData<Dictionary<string, object>>(GlobalDataUri("BankPackages&lang=" + text), string.Empty);
		dataBoxes = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Boxes" + text), "packages");
		dataRoulette = new GlobalData<Dictionary<string, object>>(GlobalDataUri("Roulette"), string.Empty);
		if (CVars.IsStandaloneRealm)
		{
			text = "En";
			dataWeapons2ndLang = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Weapons" + text), "weapons");
			dataAchievements2ndLang = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Achievements" + text), "achievements");
			dataSkills2ndLang = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Skills" + text), "skills");
			dataTasks2ndLang = new GlobalData<Dictionary<string, object>>(GlobalDataUri("Task" + text), "tasks");
			dataClanskills2ndLang = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("ClanSkills" + text), "clan_skills");
			dataHints2ndLang = new GlobalData<string[]>(GlobalDataUri("Hints" + text), "hints");
			dataBank2ndLang = new GlobalData<Dictionary<string, object>>(GlobalDataUri("BankPackages&lang=" + text), string.Empty);
			dataBoxes2ndLang = new GlobalData<Dictionary<string, object>[]>(GlobalDataUri("Boxes" + text), "packages");
		}
	}

	private string GlobalDataUri(string data)
	{
		return CVars.n_protocol + WWWUtil.databaseWWW + "adm.php?q=setting/get" + data + "&platform=" + CVars.realm;
	}

	internal void Login()
	{
		if (Peer.Dedicated)
		{
			CVars.n_unityhttp = true;
		}
		Main.UserInfo = new UserInfo(forceInit: true);
		CW.Port.GameTime.fixedDeltaTime = 1f / (float)CVars.g_tickrate;
		if (Peer.Dedicated)
		{
			CW.Port.App.targetFrameRate = CVars.s_tfr;
		}
		else
		{
			CW.Port.Routine.Start(this, SplashGUI.downloadSplash());
			CW.Port.App.targetFrameRate = -1;
			if (CVars.targetFrameRate > 40)
			{
				CW.Port.App.targetFrameRate = CVars.targetFrameRate;
			}
		}
		Main.AddDatabaseRequestCallBack<Login>(() =>
		{
			NetEmulation.Enabled = true;
			StandaloneKeepalive.Instance.Init(r => CW.Port.Routine.Start(SingletoneComponent<Main>.Instance, r));
		}, () =>
		{
		}, new object[0]);
	}

	public void Download()
	{
		CW.Port.Routine.Start(this, LoaderCoroutine());
	}

	private void OnDownloadComplete()
	{
		ParseMaps(dataMaps.Data);
		ParseRoulette(dataRoulette.Data);
		Convert(dataglobals.Data, isWrite: false);
		if (SingletoneComponent<SplashController>.Instance != null)
		{
			SingletoneComponent<SplashController>.Instance.OnGlobalsDownloaded();
		}
		if (SingletoneComponent<SplashController>.Instance == null)
		{
			SingletoneComponent<Globals>.Instance.Login();
		}
		if (CVars.c_clientVersion != Main.clientVersion)
		{
			Main.clientMismatch = true;
		}
		if (!CheckLauncherVersion())
		{
			CW.Port.Routine.Start(this, DownloadLauncher());
		}
	}

	private bool CheckLauncherVersion()
	{
		if (!dataglobals.Data.TryGetValue("LauncherVersion", out var value))
		{
			return true;
		}
		string text = null;
		string path = Directory.GetCurrentDirectory() + "\\LauncherVersion";
		if (File.Exists(path))
		{
			text = File.ReadAllText(path);
		}
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		int num = int.Parse(text, CultureInfo.InvariantCulture);
		return num >= (int)value;
	}

	private async CW.Port.Routine DownloadLauncher()
	{
		CW.Port.WebRequest launcherWWW = new CW.Port.WebRequest(WWWUtil.contentWWW + "Launcher.zip");
		await launcherWWW;
		string launcherZipFileFullPath = Directory.GetCurrentDirectory() + "\\Launcher.zip";
		try
		{
			using (FileStream fs = new FileStream(launcherZipFileFullPath, FileMode.Create, FileAccess.Write))
			{
				fs.Write(launcherWWW.bytes, 0, launcherWWW.bytes.Length);
			}
			using ZipFile zipRead = ZipFile.Read(launcherZipFileFullPath);
			foreach (ZipEntry entry in zipRead)
			{
				entry.Extract(Directory.GetCurrentDirectory(), ExtractExistingFileAction.OverwriteSilently);
			}
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			CW.Port.Log.Exception(ex2);
		}
		File.Delete(launcherZipFileFullPath);
	}

	private static async CW.Port.Routine RestartServer(float time)
	{
		if (Peer.Dedicated)
		{
			CW.Port.Log.Info("Restart Server at " + time + " seconds\n " + SingletoneComponent<Main>.Instance.commandLineArgs.CmdLine);
			await CW.Port.Wait.Seconds(time);
			Console.print("Error Download Profile, please refresh web page...");
		}
		await CW.Port.Wait.Frame;
	}

	private string GetIpByHostName(string IP)
	{
		string result = string.Empty;
		try
		{
			IPAddress[] hostAddresses = Dns.GetHostAddresses(IP);
			result = hostAddresses[0].ToString();
		}
		catch (Exception)
		{
			if (Peer.Dedicated)
			{
				CW.Port.Log.Info("Restart server");
			}
			CW.Port.Routine.StopAll(this);
			CW.Port.Routine.Start(this, RestartServer(600f));
		}
		return result;
	}

	private async CW.Port.Routine LoaderCoroutine()
	{
		await CW.Port.Wait.Seconds(1f);
		if (CW.Port.GameInput.GetKey(KeyCode.F9))
		{
			SocketHttp.Request.DebugLog = true;
		}
		bool done = false;
		bool error = false;
		foreach (IDataDownloader dataDownloader in QueueDownloads)
		{
			dataDownloader.Download();
		}
		await CW.Port.Wait.Frame;
		int count = 0;
		while (!done)
		{
			done = true;
			int tmp = 0;
			foreach (IDataDownloader dataDownloader2 in QueueDownloads)
			{
				await CW.Port.Wait.Seconds(0.1f);
				done &= dataDownloader2.IsDone;
				if (dataDownloader2.IsDone)
				{
					tmp++;
				}
				if (dataDownloader2.IsError)
				{
					error = true;
				}
			}
			if (tmp != count)
			{
				count = tmp;
			}
			await CW.Port.Wait.Seconds(0.5f);
		}
		await CW.Port.Wait.Frame;
		if (error)
		{
			Main.reloads = 5;
			CW.Port.Routine.Start(this, RestartServer(600f));
		}
		else
		{
			OnDownloadComplete();
		}
	}

	private void ParseMaps(Dictionary<string, object>[] dict)
	{
		maps = new Map[dict.Length];
		mapNames = new string[dict.Length];
		for (int i = 0; i < dict.Length; i++)
		{
			maps[i] = new Map();
			maps[i].Read(dict[i]);
			mapNames[i] = maps[i].Name;
		}
	}

	public void ParseRoulette(Dictionary<string, object> dict)
	{
		RouletteInfo = new RouletteInfo();
		RouletteInfo.Convert(dict, isWrite: false);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		isWrite = false;
		JSON.ReadWrite(dict, "contentIP", ref contentIP, isWrite);
		JSON.ReadWrite(dict, "masterserverIP", ref masterserverIP, isWrite);
		JSON.ReadWrite(dict, "faciliatorIP", ref faciliatorIP, isWrite);
		JSON.ReadWrite(dict, "exceptionWWW", ref exceptionWWW, isWrite);
		JSON.ReadWrite(dict, "contentRoot", ref contentRoot, isWrite);
		JSON.ReadWrite(dict, "mailruAuth", ref mailruAuth, isWrite);
		JSON.ReadWrite(dict, "version", ref version, isWrite);
		JSON.ReadWrite(dict, "content_version", ref content_version, isWrite);
		JSON.ReadWrite(dict, "tracks", ref tracks, isWrite);
		JSON.ReadWrite(dict, "GameName", ref GameName, isWrite);
		JSON.ReadWrite(dict, "skillResetPrice", ref skillResetPrice, isWrite);
		JSON.ReadWrite(dict, "skillResetPriceCR", ref skillResetPriceCR, isWrite);
		JSON.ReadWrite(dict, "undestructibleModCoef", ref undestructibleModCoef, isWrite);
		JSON.ReadWrite(dict, "buySPPrice", ref buySPPrice, isWrite);
		JSON.ReadWrite(dict, "buyNicknameChangePrice", ref buyNicknameChangePrice, isWrite);
		JSON.ReadWrite(dict, "buyNickColorChangePrice", ref buyNickColorChangePrice, isWrite);
		JSON.ReadWrite(dict, "clanBasePrice", ref clanBasePrice, isWrite);
		JSON.ReadWrite(dict, "clanExtendedPrice", ref clanExtendedPrice, isWrite);
		JSON.ReadWrite(dict, "clanPremiumPrice", ref clanPremiumPrice, isWrite);
		JSON.ReadWrite(dict, "clanCRPrice", ref clanCRPrice, isWrite);
		JSON.ReadWrite(dict, "clanExtendPrice", ref clanExtendPrice, isWrite);
		JSON.ReadWrite(dict, "clanAssignmentCosts", ref ClanAssignmentCost, isWrite);
		JSON.ReadWrite(dict, "clanChangeUrlCost", ref ClanChangeUrlCost, isWrite);
		JSON.ReadWrite(dict, "clanChangeTagColorCost", ref ClanChangeTagColorCost, isWrite);
		JSON.ReadWrite(dict, "expTable", ref expTable, isWrite);
		JSON.ReadWrite(dict, "streakExp", ref streakExp, isWrite);
		JSON.ReadWrite(dict, "masteringTable", ref masteringTable, isWrite);
		JSON.ReadWrite(dict, "clanExpTable", ref clanExpTable, isWrite);
		JSON.ReadWrite(dict, "weaponSetPrices", ref weaponSetPrices, isWrite);
		JSON.ReadWrite(dict, "unlockSetPrices", ref unlockSetPrices, isWrite);
		JSON.ReadWrite(dict, "ongoing_race", ref ongoingRace, isWrite);
		JSON.ReadWrite(dict, "race_ends", ref raceEnds, isWrite);
		JSON.ReadWrite(dict, "showPremiumBox", ref showPremiumBox, isWrite);
		JSON.ReadWrite(dict, "badPing", ref BadPing, isWrite);
		JSON.ReadWrite(dict, "teamPlayersOdds", ref TeamPlayersOdds, isWrite);
		JSON.ReadWrite(dict, "teamWeightOdds", ref TeamWeightOdds, isWrite);
		JSON.ReadWrite(dict, "newTeamBalancing", ref NewTeamBalancing, isWrite);
		JSON.ReadWrite(dict, "balanceTeamAtStart", ref BalanceTeamAtStart, isWrite);
		JSON.ReadWrite(dict, "beaconExp", ref BeaconExp, isWrite);
		JSON.ReadWrite(dict, "tutorialDisabled", ref TutorialDisabled, isWrite);
		JSON.ReadWrite(dict, "adEnabled", ref AdEnabled, isWrite);
		JSON.ReadWrite(dict, "legendaryKill", ref LegendaryKill, isWrite);
		JSON.ReadWrite(dict, "expForMp", ref MasteringExpToNextPoint, isWrite);
		JSON.ReadWrite(dict, "gpForMp", ref MpCost, isWrite);
		JSON.ReadWrite(dict, "DisableHardcoreFriendlyFire", ref DisableHardcoreFriendlyFire, isWrite);
		JSON.ReadWrite(dict, "gp_discount", ref GpDiscount, isWrite);
		JSON.ReadWrite(dict, "gp_discount_time", ref GpDiscountTime, isWrite);
		if (GpDiscountTime <= 0)
		{
			GpDiscountTime = 48;
		}
		JSON.ReadWrite(dict, "ongoing_season", ref OngoingSeason, isWrite);
		int obj = (int)ReloadScheme;
		JSON.ReadWrite(dict, "ReloadScheme", ref obj, isWrite);
		ReloadScheme = (ReloadScheme)obj;
		CVars.Convert(dict, isWrite);
		if (CVars.debugMode)
		{
			CVars.n_httpDebug = true;
		}
	}
}
