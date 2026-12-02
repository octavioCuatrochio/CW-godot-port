using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CW.Net;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
public class CVars
{
	internal const string StandaloneRealm = "standalone";

	internal static string line = string.Empty;

	internal static string val = string.Empty;

	[CVar("LeagueButton", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int LeagueLevel = -1;

	[CVar("LeagueLoadMapTimeout", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int LeagueLoadMapTimeout = 180;

	[CVar("LeagueAllReadyStartTimeout", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int LeagueAllReadyStartTimeout = 10;

	[CVar("earlyExitSave", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool earlyExitSave = true;

	[CVar("MinReportReputation", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int MinReportReputation = 100;

	[CVar("StartSuspectCooldownTime", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int StartSuspectCooldownTime = 30;

	[CVar("SuspectCooldownTime", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int SuspectCooldownTime = 15;

	[CVar("AimbotButtonRatio", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float AimbotButtonRatio = 0.5f;

	[CVar("ClientPlayersCount", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static ObscuredInt ClientPlayersCount = 0;

	[CVar("ClientPlayerId", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static ObscuredInt ClientPlayerId = 0;

	[CVar("ClientPlayerUserIds", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static ObscuredInt[] ClientPlayerUserIds = new ObscuredInt[6] { -500, -501, -502, -503, -504, -505 };

	[CVar("a", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float a = 1f;

	[CVar("g", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g = 1f;

	[CVar("s", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float s = 1f;

	[CVar("n", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float n = 1f;

	[CVar("Version", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string Version = "1.6797";

	[CVar("IsAimTest", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool IsAimTest = false;

	[CVar("HoldAim", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool HoldAim = false;

	[CVar("UseUnityCache", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool UseUnityCache = false;

	[CVar("EncryptContent", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool EncryptContent = false;

	[CVar("TEAutoBalance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool TEAutoBalance = false;

	[CVar("TCAutoBalance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool TCAutoBalance = false;

	[CVar("BanTime artm;cheng", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int BanTime = 0;

	[CVar("BanTime WAllHack", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int WhBanTime = 0;

	[CVar("BanTime WPE", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int WpeBanTime = 0;

	[CVar("BanTime Injection", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int InjectionBanTime = 0;

	[CVar("Mip Map shot", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool CaptureMipMapScreen = false;

	internal static bool debugMode = false;

	[CVar("InGameChangeTeam", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool InGameChangeTeam = false;

	[CVar("KickAtDBFail", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool KickAtDBFail = false;

	[CVar("Snow", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool Snow = false;

	[CVar("Fly Control", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool FlyControl = true;

	[CVar("test spawn VIP", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool VIP_test = false;

	[CVar("targetFrameRate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int targetFrameRate = -1;

	[CVar("Enable radio chat", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_radio = false;

	[CVar("flud kick timer", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_floodTimer = 10f;

	[CVar("flud kick counter, message in 10 second", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_floodCounter = 3;

	[CVar("VIP health amount", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int VIP_health = 1000;

	[CVar("Allow DM spectate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_allowDMSpectate = true;

	[CVar("maxQueuedFrames", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int maxQueuedFrames = 0;

	[CVar("g_nextmap", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static Maps fastmap = Maps.develop;

	[CVar("g_assistexp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_assistexp = 5f;

	[CVar("g_vipassistexp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_vipassistexp = 200f;

	[CVar("g_capturexp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_capturexp = 50f;

	[CVar("g_neutralizexp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_neutralizexp = 25f;

	[CVar("g_hardcorexpCoef", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hardcorexpCoef = 2f;

	[CVar("g_hardcoreDamageCoef", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hardcoreDamageCoef = 1.5f;

	[CVar("g_hardcoreAccuracyIncrease", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hardcoreAccuracyIncrease = 0f;

	[CVar("g_hardcoreMobilityIncrease", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hardcoreMobilityIncrease = 0f;

	[CVar("g_hardcoreRecoilIncrease", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hardcoreRecoilIncrease = 0f;

	[CVar("Wind", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float px_windpower = 8f;

	[CVar("Match maximum idle time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_matchMaxTime = 3600f;

	[CVar("Friendly fire", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_friendlyfire = false;

	[CVar("Weapon repair coefficient", CVarType.t_database)]
	internal static float g_repairCoef = 0.1f;

	[CVar("Global exp multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_globalExpMult = 1f;

	[CVar("IsDefender exp multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_isDefenderExpMult = 1.5f;

	[CVar("Clan leader exp buff multiplier ", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_ClanLeaderExpBuffMult = 1.2f;

	[CVar("Player first place bonus exp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_firstPlaceBonus = 100f;

	[CVar("Player never dead bonus exp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_neverDeadBonus = 200f;

	[CVar("Player team win bonus exp", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_teamWinBonus = 50f;

	[CVar("Player run speed", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_runSpeed = 3.9f;

	[CVar("Player backward speed multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_backwardMult = 0.9f;

	[CVar("Player side speed multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_sideMult = 1f;

	[CVar("Player sprint speed multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_sprintMult = 1.5f;

	[CVar("Player walk speed multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_walkMult = 0.6f;

	[CVar("Player seat speed multiplier", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_seatMult = 0.4f;

	[CVar("Reload", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_reload = false;

	[CVar("Player jump height", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_jumpHeight = 0.8f;

	[CVar("Tracer speed", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_tracerSpeed = 230f;

	[CVar("LOD1 min distance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_lod1Distance = 10f;

	[CVar("LOD2 min distance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_lod2Distance = 15f;

	[CVar("Grenade Throw Timeout", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_grenadeTimeout = 1.5f;

	[CVar("CollectMultiplePerTick", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_MultipleTick = 4;

	[CVar("Tickrate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_tickrate = 55;

	[CVar("Is bot moving", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_botmove = true;

	[CVar("Debug hits show time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_hitsShowTime = 0f;

	[CVar("Decal effect maximum generate-skip delay", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_decalDelay = 0.05f;

	[CVar("Initial amount of HP", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_baseHealthAmount = 100f;

	[CVar("Damage debug info", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_damageDebug = false;

	[CVar("Players required to spawn VIP", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_VIPRequiredPlayers = 2;

	[CVar("Hardcore", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool hardcore = false;

	[CVar("Max Clan Message Length", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int ClanMessageLength = 100;

	[CVar("RandomSpawn", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool RandomSpawn = false;

	[CVar("Profile reset cost", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int ProfileResetCost = 300;

	[CVar("Real Currency Multiple", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float RealCurrencyMultiple = 0f;

	[CVar("race_points", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int race_points = 0;

	[CVar("Standalone registartion url", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string StandaloneRegistartionUrl = "http://www.contractwarsgame.com/registration";

	[CVar("Bot type", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_botType = 0;

	internal static eTimer botfireTimer = new eTimer();

	[CVar("Player ClientCmd tune variable", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int s_cmdTune = -2;

	[CVar("Number of shots to damage 1 point of weapon durability", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_shotsToDamageWeapon = 20;

	internal static float g_DamageWeaponReducer = 1f;

	[CVar("Default master-server game name", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string ms_gameName = string.Empty;

	[CVar("Say hello to big rigs world", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool f_bigrigs = false;

	[CVar("Realm string", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string realm = "release";

	[CVar("test param", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float test = 1f;

	internal static string loadTest = string.Empty;

	[CVar("Player minimum hear distance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_minStepDistance = 3f;

	[CVar("Player maximum hear distance", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_maxStepDistance = 15f;

	[CVar("Entity move coeff", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float e_move = 1f;

	[CVar("Entity lerp coeff ", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float e_movelerk = 0.25f;

	[CVar("Show WeaponViewer", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool i_showWV = false;

	[CVar("Use Additive Shader", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool i_useAdditiveShader = true;

	[CVar("Tournament version", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool i_tour = false;

	[CVar("Pool max size", "", "", CVarType.t_unknown, EPermission.Moder)]
	public static int pl_pool_maxsize = 32;

	[CVar("Player Ammo marker idle_to_out time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_marker_idle_to_out = 0.8f;

	[CVar("Player Ammo marker out_to_idle time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_marker_out_to_idle = 0.8f;

	[CVar("Player Ammo marker idle_to_charge time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_marker_idle_to_charge = 1.5f;

	[CVar("Player Ammo marker charge_to_out time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_marker_charge_to_out = 0.8f;

	[CVar("Player Stand Height", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_stand_height = 0.65f;

	[CVar("Player Seat Height", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float pl_seat_height = 0.2f;

	[CVar("Prediction threshold minimum", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float p_thresholdMin = 0.02f;

	[CVar("Prediction threshold maximum", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float p_thresholdMax = 1.5f;

	[CVar("Prediction correct speed", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float p_correctSpeed = 5f;

	[CVar("Interpolation time ammount", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float p_interpolateTime = 0.2f;

	[CVar("Capsule skin width (decreased)", "0.0f", "10.0f", CVarType.t_unknown, EPermission.Moder)]
	public static float px_capsuleskinwidth = 1f;

	[CVar("Capsule height", "", "", CVarType.t_unknown, EPermission.Moder)]
	public static float px_capsuleheight = 1.74f;

	[CVar("Capsule radius", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float px_capsuleradius = 0.3f;

	[CVar("Vanilla client", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool IsVanilla = false;

	[CVar("Client version", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string HopsActivationInstructionUrl = "https://www.hiredops.com/news/id/61";

	[CVar("Client version", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int c_clientVersion = 0;

	[CVar("Request protocol", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string n_protocol = "http://";

	[CVar("Content protocol", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static string n_contentProtocol = "http://";

	[CVar("Admin Grenade", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool a_grenade = false;

	[CVar("Debug framerate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool d_rate = false;

	[CVar("Server maximum connections", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int n_serverMaxConnections = 30;

	[CVar("Contracts enabled", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool c_contractsEnabled = true;

	[CVar("Contracts reset time", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int contractsTimer = 24;

	[CVar("Maximum matches", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int n_maxMatches = 10;

	[CVar("MasterServer port", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int n_masterServerPort = 23466;

	internal static Vector3 h_v3infinity = new Vector3(9999999f, 9999999f, 9999999f);

	internal static Vector2 h_v2infinity = new Vector2(9999999f, 9999999f);

	internal static int h_networkBufferMaxSize = 128;

	[CVar("Stats double kill delay", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_killDelay = 2f;

	[CVar("Server target framerate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int s_tfr = 20;

	[CVar("Show Debug Errors", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool d_showerror = true;

	[CVar("Enable in-game chat", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool g_chatEnabled = false;

	[CVar("Repa required to chat", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int g_chatRepaRequired = 100;

	[CVar("Use unity http request", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool n_unityhttp = false;

	[CVar("Use http debug mode", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool n_httpDebug = false;

	[CVar("Use http debug mode for loading assets", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool n_httpAssetsDebug = false;

	[CVar("Accept GZIP", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool n_acceptGzip = false;

	[CVar("Server send frequency", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int n_updaterate = 10;

	[CVar("Client send frequency", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int n_cmdrate = 20;

	[CVar("Unload and destroy asset bundle", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static bool n_unloadAssetBundle = true;

	[CVar("Virtual ping", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float n_ping = 0f;

	[CVar("Virtual packet lossage", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float n_lossage = 0f;

	[CVar("PageManager editing", "", "", CVarType.t_unknown, EPermission.Moder)]
	public static int i_pagemanager = 0;

	[CVar("AWHType", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int AWHType = 0;

	[CVar("InjCheck", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static int InjCheck = 1;

	internal static int InjCheckCount = 3;

	internal static bool WHLOG = false;

	private static readonly string[] RealmsMovedToStandaloneBackend = new string[8] { "standalone", "mailru", "ok", "vk", "fb", "kg", "mc", "ag" };

	[CVar("1/Tickrate", "", "", CVarType.t_unknown, EPermission.Moder)]
	internal static float g_one_div_tickrate => 1f / (float)g_tickrate;

	internal static bool IsStandaloneRealm => realm == "standalone";

	[CVarFunction("Start map with map", CVarType.t_unknown, EPermission.Moder)]
	internal static void map(object[] v = null)
	{
		CW.Port.Log.Error("map is obsolete!!!");
	}

	[CVarFunction("Stop bot", CVarType.t_unknown, EPermission.Moder)]
	internal static void botstop(object[] values = null)
	{
		g_botmove = false;
	}

	[CVarFunction("Start bot", CVarType.t_unknown, EPermission.Moder)]
	internal static void botstart(object[] values = null)
	{
		g_botmove = true;
	}

	[CVarFunction("Bot Fire", CVarType.t_unknown, EPermission.Moder)]
	internal static void botfire(object[] values = null)
	{
		botfireTimer.Start();
	}

	[CVarFunction("Quality test", CVarType.t_unknown, EPermission.Moder)]
	internal static void qtest(object[] values = null)
	{
		Console.print("TX Q: " + Main.UserInfo.settings.graphics.textureQuality.ToString() + "(" + (int)Main.UserInfo.settings.graphics.TextureQ + ")");
	}

	[CVarFunction("Debug Weapon", CVarType.t_unknown, EPermission.Player)]
	internal static void weapinfo(object[] values = null)
	{
		if (Main.IsGameLoaded && Main.IsAlive && Main.LocalPlayer.Ammo.weaponEquiped)
		{
			BaseWeapon currentWeapon = Main.LocalPlayer.Ammo.CurrentWeapon;
			Console.print("Primary weapon " + currentWeapon.type.ToString() + " info:");
			Console.print("                         Base%     +Mod%   +Skill%   Result%        Result ");
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Accuracy      ", currentWeapon.BaseAccuracyProc, currentWeapon.ModAccuracyProcBonus, currentWeapon.SkillAccuracyProcBonus, currentWeapon.AccuracyProcWithoutDurab + " - " + (int)(currentWeapon.AccuracyProcWithoutDurab - currentWeapon.AccuracyProc), currentWeapon.accuracy));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Recoil           ", currentWeapon.BaseRecoilProc, currentWeapon.ModRecoilProcBonus, currentWeapon.SkillRecoilProcBonus, currentWeapon.RecoilProc, currentWeapon.recoil));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Damage       ", currentWeapon.BaseDamageProc, currentWeapon.ModDamageProcBonus, currentWeapon.SkillDamageProcBonus, currentWeapon.DamageProc, currentWeapon.damage));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Firerate        ", currentWeapon.BaseFirerateProc, currentWeapon.ModFirerateProcBonus, currentWeapon.SkillFirerateProcBonus, currentWeapon.FirerateProc, currentWeapon.firerate));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Mobility        ", currentWeapon.BaseMobilityProc, currentWeapon.ModMobilityProcBonus, currentWeapon.SkillMobilityProcBonus, currentWeapon.MobilityProc, currentWeapon.mobility));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "ReloadSpeed ", currentWeapon.BaseReloadSpeedProc, currentWeapon.ModReloadSpeedProcBonus, currentWeapon.SkillReloadSpeedProcBonus, currentWeapon.ReloadSpeedProc, currentWeapon.reloadSpeed));
			Console.print(string.Format("{0}{1,12}{2,12}{3,16}{4,16}{5,16:#####.##}", "Pierce           ", currentWeapon.BasePierceProc, currentWeapon.ModPierceProcBonus, currentWeapon.SkillPierceProcBonus, currentWeapon.PierceProc, currentWeapon.PierceReducer));
			Console.print(string.Format("{0}{1,12}{2,12}", "DistanceMin   ", currentWeapon.damageReduceDistanceMin, currentWeapon.damageReduceDistanceMinSkillBonus));
			Console.print(string.Format("{0}{1,12}{2,12}", "DistanceMax  ", currentWeapon.damageReduceDistanceMax, currentWeapon.damageReduceDistanceMaxSkillBonus));
		}
	}

	[CVarFunction("wallpost test", CVarType.t_unknown, EPermission.Moder)]
	internal static void wptest(object[] values = null)
	{
	}

	private static void ddd(string test, string url)
	{
	}

	[CVarFunction("memusage", CVarType.t_unknown, EPermission.Player)]
	internal static void memusage(object[] values = null)
	{
	}

	private static long CalcMemUsage<T>() where T : CW.Port.Object
	{
		return 0L;
	}

	[CVarFunction("Start tutorial", CVarType.t_unknown, EPermission.Moder)]
	internal static void tutorial(object[] values = null)
	{
		MainGUI mainGUI = Forms.Get(typeof(MainGUI)) as MainGUI;
		mainGUI.currentSuit.secondaryIndex = 0;
		mainGUI.currentSuit.primaryIndex = 4;
		Peer.Info = new HostInfo();
		Main.HostInfo.MapIndex = 9;
		Main.HostInfo.MapName = Globals.I.maps[Main.HostInfo.MapIndex].Name;
		Main.HostInfo.Name = "ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½";
		Peer.Info.GameMode = Globals.I.maps[Main.HostInfo.MapIndex].Modes[0];
		Peer.IsHost = true;
		Peer.IsHidden = true;
		Peer.CreateServer();
	}

	[CVarFunction("leakstart", CVarType.t_unknown, EPermission.Player)]
	internal static void leakstart(object[] v = null)
	{
		Memory.Snapshot();
	}

	[CVarFunction("leak", CVarType.t_unknown, EPermission.Player)]
	internal static void leak(object[] v = null)
	{
		Memory.Delta();
		Console.print(Memory.delta.Object);
		Console.print(Memory.delta.Texture);
		Console.print(Memory.delta.Mesh);
		Console.print(Memory.delta.Material);
		Console.print(Memory.delta.AnimationClip);
		Console.print(Memory.delta.AudioClip);
		Console.print(Memory.delta.GameObject);
		Console.print(Memory.delta.MonoBehaviour);
		Console.print(Memory.delta.Shader);
		Console.print(Memory.delta.Transform);
	}

	[CVarFunction("clearleak", CVarType.t_unknown, EPermission.Moder)]
	internal static void clearleak(object[] v = null)
	{
		Memory.delta.ClearLeak();
	}

	[CVarFunction("loadbug", CVarType.t_unknown, EPermission.Player)]
	internal static void loadbug(object[] v = null)
	{
		for (int i = 0; i < Peer.games.Count; i++)
		{
			if (Peer.games[i].LoadPlayerCount > 0)
			{
				Console.print(Peer.games[i].Name + " loadbug (" + Peer.games[i].LoadPlayerCount + ")");
			}
		}
	}

	[CVarFunction("online", CVarType.t_unknown, EPermission.Player)]
	internal static void online(object[] v = null)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		for (int i = 0; i < Peer.games.Count; i++)
		{
			num += Peer.games[i].PlayerCount;
			num3 += Peer.games[i].SpectactorCount;
			num4 += Peer.games[i].LoadPlayerCount;
			num2 += Peer.games[i].MaxPlayers;
		}
		int num5 = num + num3 + num4;
		Console.print("online at " + DateTime.Now.ToString("f") + " is " + num5 + " (Playing:" + num + "/" + num2 + " Spectactors:" + num3 + " Loading Profile:" + num4 + ")", Color.yellow);
	}

	[CVarFunction("s_debug", CVarType.t_unknown, EPermission.Moder)]
	internal static void s_debug(object[] v = null)
	{
		Console.print("Server debug info:");
		for (int i = 0; i < Peer.games.Count; i++)
		{
			if (val != string.Empty && Peer.games[i].Name.StartsWith(val))
			{
				Console.print(Peer.games[i].Name + " " + Peer.games[i].Debug);
			}
			if (val == string.Empty)
			{
				Console.print(Peer.games[i].Name + " " + Peer.games[i].Debug);
			}
		}
	}

	[CVarFunction("hierarchy", CVarType.t_unknown, EPermission.Player)]
	internal static void hierarchy(object[] v = null)
	{
		Console.print(Utility.PrintHierarchy(SingletoneComponent<Main>.Instance.transform, 1));
	}

	[CVarFunction("userID", CVarType.t_unknown, EPermission.Player)]
	internal static void userID(object[] v = null)
	{
		Console.print(Main.UserInfo.userID);
	}

	[CVarFunction("socialID", CVarType.t_unknown, EPermission.Player)]
	internal static void socialID(object[] v = null)
	{
		Console.print(Main.UserInfo.socialID);
	}

	[CVarFunction("Create hidden server", CVarType.t_unknown, EPermission.Moder)]
	internal static void hidden(object[] v = null)
	{
		Peer.Info = new HostInfo();
		Peer.Info.MinLevel = 0;
		Peer.Info.MaxLevel = 70;
		Main.HostInfo.MapIndex = (int)fastmap;
		Main.HostInfo.MapName = Globals.I.maps[Main.HostInfo.MapIndex].Name;
		Peer.Info.GameMode = Globals.I.maps[Main.HostInfo.MapIndex].Modes[0];
		if (CW.Port.GameInput.GetKey(KeyCode.LeftControl) && Globals.I.maps[Main.HostInfo.MapIndex].Modes.Contains(GameMode.TeamElimination))
		{
			Peer.Info.GameMode = GameMode.TeamElimination;
		}
		if (CW.Port.GameInput.GetKey(KeyCode.LeftShift) && Globals.I.maps[Main.HostInfo.MapIndex].Modes.Contains(GameMode.TargetDesignation))
		{
			Peer.Info.GameMode = GameMode.TargetDesignation;
		}
		if (CW.Port.GameInput.GetKey(KeyCode.RightControl) && Globals.I.maps[Main.HostInfo.MapIndex].Modes.Contains(GameMode.TacticalConquest))
		{
			Peer.Info.GameMode = GameMode.TacticalConquest;
		}
		Main.HostInfo.Name = "Developer Test Server " + (int)(CW.Port.Random.value * 13f);
		Peer.IsHidden = true;
		Peer.Info.ForceNAT = true;
		Peer.IsHost = true;
		Peer.CreateServer();
	}

	[CVarFunction("Connect function, OBSOLETED!!!", CVarType.t_unknown, EPermission.Player)]
	internal static void connect(object[] v = null)
	{
		string[] array = line.Split(' ', '=');
		string[] array2 = new string[array.Length - 1];
		for (int i = 1; i < array.Length; i++)
		{
			array2[i - 1] = array[i];
		}
		if (array.Length > 1)
		{
			val = array[1];
		}
		if (array2.Length > 2)
		{
			eNetwork.password = array2[2];
		}
		Peer.JoinGame(array2[0], (array2.Length <= 1) ? 27015 : System.Convert.ToInt32(array2[1]));
	}

	[CVarFunction("cleancache", CVarType.t_unknown, EPermission.Moder)]
	internal static void cleancache(object[] values = null)
	{
		Caching.CleanCache();
	}

	[CVarFunction("dblogload", CVarType.t_unknown, EPermission.Moder)]
	internal static void dblogload(object[] values = null)
	{
		Main.AddDatabaseRequest<DBLog>(new object[3]
		{
			"load",
			string.Empty,
			Main.UserInfo.userID
		});
	}

	[CVarFunction("dblogsave", CVarType.t_unknown, EPermission.Moder)]
	internal static void dblogsave(object[] values = null)
	{
		Main.AddDatabaseRequest<DBLog>(new object[3]
		{
			"save",
			"savetest",
			Main.UserInfo.userID
		});
	}

	[CVarFunction("dblogclear", CVarType.t_unknown, EPermission.Moder)]
	internal static void dblogclear(object[] values = null)
	{
		Main.AddDatabaseRequest<DBLog>(new object[3]
		{
			"clear",
			string.Empty,
			Main.UserInfo.userID
		});
	}

	[CVarFunction("Emulate Error", CVarType.t_unknown, EPermission.Moder)]
	internal static void error(object[] values = null)
	{
		CW.Port.Log.Error(GameObject.Find("error").rigidbody);
	}

	[CVarFunction("Kill player", CVarType.t_unknown, EPermission.Moder)]
	internal static void kill(object[] values = null)
	{
		if ((bool)Peer.ClientGame && Main.UserInfo.Permission >= EPermission.Admin)
		{
			if (Peer.PeerType == NetPeerType.Server)
			{
				Peer.ClientGame.LocalPlayer.AdminCommand(line);
			}
			if (Peer.PeerType == NetPeerType.Client)
			{
				Peer.ClientGame.LocalPlayer.AdminCommand(line);
			}
		}
	}

	[CVarFunction("Add Bot", CVarType.t_unknown, EPermission.Moder)]
	internal static void addbot(object[] values = null)
	{
		if (Main.UserInfo.Permission >= EPermission.Admin)
		{
			int result = 1;
			if (values.Length > 0 && !int.TryParse((string)values[0], out result))
			{
				result = 1;
			}
			for (int i = 0; i < result; i++)
			{
				eNetwork.RPC("AddBot", new eNetworkPlayer(), Globals.I.version, eNetwork.password, IDUtil.BotID, GameNet.AllocateViewId(), default(NetMessageInfo));
			}
		}
	}

	/// server-side bots (CW.Bots): the line goes to the server as an admin command; the reply comes back as InfoFromServer
	private static void BotCommand()
	{
		if ((bool)Peer.ClientGame && Peer.ClientGame.LocalPlayer != null && Main.UserInfo.Permission >= EPermission.Admin)
		{
			Peer.ClientGame.LocalPlayer.AdminCommand(line);
		}
	}

	[CVarFunction("Server bot: add one [easy|normal|hard|expert]", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_add(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bot: remove one [all]", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_remove(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bots: how many to keep", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_quota(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bots: difficulty of new bots", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_difficulty(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bots: fill or normal quota", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_mode(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bots: only with a human in (0|1)", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_join_after_player(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Server bots: list", CVarType.t_unknown, EPermission.Moder)]
	internal static void bot_status(object[] values = null)
	{
		BotCommand();
	}

	[CVarFunction("Add Fake", CVarType.t_unknown, EPermission.Moder)]
	internal static void addfake(object[] values = null)
	{
		if (Main.UserInfo.Permission >= EPermission.Admin)
		{
			int result = 1;
			if (values.Length > 0 && !int.TryParse((string)values[0], out result))
			{
				result = 1;
			}
			for (int i = 0; i < result; i++)
			{
				Peer.ClientGame.BotMainInitialize(NetViewId.Unassigned, NetViewId.Unassigned, -1, -1, 0f);
			}
		}
	}

	[CVarFunction("Available screen resolutions", CVarType.t_unknown, EPermission.Moder)]
	internal static void resolutions(object[] values = null)
	{
		Console.print("Available screen resolutions:");
		for (int i = 0; i < CW.Port.Display.resolutions.Length; i++)
		{
			Console.print(CW.Port.Display.resolutions[i].width + "x" + CW.Port.Display.resolutions[i].height);
		}
	}

	[CVarFunction("crosshair", CVarType.t_unknown, EPermission.Moder)]
	internal static void crosshair(object[] values = null)
	{
		if (Main.IsGameLoaded && Main.UserInfo.Permission >= EPermission.Admin)
		{
			Peer.ClientGame.gameObject.AddComponent<CrossHair>();
		}
	}

	[CVarFunction("showcross", CVarType.t_unknown, EPermission.Moder)]
	internal static void showcross(object[] values = null)
	{
		if (Main.IsGameLoaded && Main.UserInfo.Permission >= EPermission.Admin)
		{
			Peer.ClientGame.gameObject.AddComponent<ShowCross>();
		}
	}

	[CVarFunction("http_debug", CVarType.t_unknown, EPermission.Moder)]
	internal static void http_debug(object[] values = null)
	{
		n_httpDebug = !n_httpDebug;
		Console.print("HTTP_DEBUG: " + n_httpDebug, Color.green);
	}

	[CVarFunction("awhlog", CVarType.t_unknown, EPermission.Moder)]
	internal static void awhlog(object[] values = null)
	{
		WHLOG = !WHLOG;
		Console.print("WHLOG: " + WHLOG, Color.green);
	}

	[CVarFunction("bigrigs", CVarType.t_unknown, EPermission.Player)]
	internal static void bigrigs(object[] values = null)
	{
		f_bigrigs = true;
	}

	[CVarFunction("nat", CVarType.t_unknown, EPermission.Moder)]
	internal static void nat(object[] values = null)
	{
	}

	[CVarFunction("voteinfo", CVarType.t_unknown, EPermission.Moder)]
	internal static void voteinfo(object[] values = null)
	{
		string text = string.Empty;
		for (int i = 0; i < Main.UserInfo.voteInfo.Length; i++)
		{
			text = text + Main.UserInfo.voteInfo[i] + " ";
		}
		Console.print("Voteinfo:(" + Main.UserInfo.voteInfo.Length + ") " + text);
	}

	[CVarFunction("list", CVarType.t_unknown, EPermission.Player)]
	internal static void list(object[] values = null)
	{
		if (!Peer.ClientGame)
		{
			return;
		}
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			EntityNetPlayer entityNetPlayer = Peer.ClientGame.AllPlayers[i];
			if ((!entityNetPlayer.playerInfo.isModerator || Main.UserInfo.Permission >= EPermission.Admin) && !EntityNetPlayer.IsClientPlayer(entityNetPlayer.ID))
			{
				Console.print(string.Concat("nick: ", entityNetPlayer.playerInfo.Nick, " playerID: ", entityNetPlayer.ID, " userID: ", entityNetPlayer.playerInfo.userID), Colors.consoleServerCmds);
			}
		}
	}

	[CVarFunction("targetframerate", CVarType.t_unknown, EPermission.Player)]
	internal static void targetframerate(object[] values = null)
	{
		if (val.Length == 0)
		{
			Console.print(CW.Port.App.targetFrameRate);
		}
		else
		{
			CW.Port.App.targetFrameRate = System.Convert.ToInt32(val);
		}
	}

	[CVarFunction("fixedDeltaTime", CVarType.t_unknown, EPermission.Player)]
	internal static void fixedDeltaTime(object[] values = null)
	{
		if (val.Length == 0)
		{
			Console.print(CW.Port.GameTime.fixedDeltaTime);
		}
		else
		{
			CW.Port.GameTime.fixedDeltaTime = System.Convert.ToSingle(val);
		}
	}

	[CVarFunction("own", CVarType.t_unknown, EPermission.Moder)]
	internal static void own(object[] values = null)
	{
	}

	[CVarFunction("clearprofile", CVarType.t_unknown, EPermission.Moder)]
	internal static void clearprofile(object[] values = null)
	{
		Main.AddDatabaseRequest<ClearProfile>(new object[1] { Main.UserInfo.userID });
	}

	[CVarFunction("lang", CVarType.t_unknown, EPermission.Moder)]
	internal static void lang(object[] values = null)
	{
		Language.CurrentLanguage = ELanguage.EN;
	}

	[CVarFunction("DEBUGA", CVarType.t_unknown, EPermission.Moder)]
	internal static void debuga(object[] values = null)
	{
		Peer.ClientGame.LocalPlayer.Controller.gameObject.AddComponent<DebugAnimations>();
	}

	[CVarFunction("promo", CVarType.t_hidden, EPermission.Player)]
	internal static void promo(object[] values = null)
	{
		Main.AddDatabaseRequest<ActivatePromo>(new object[1] { val });
	}

	[CVarFunction("mailru_balance", CVarType.t_unknown, EPermission.Moder)]
	internal static void mailru_balance(object[] values = null)
	{
		Console.print("SN balance change request");
		Main.AddDatabaseRequest<BalanceChangedMailruRequest>(new object[0]);
	}

	[CVarFunction("friendlist", CVarType.t_unknown, EPermission.Moder)]
	internal static void friendlist(object[] values = null)
	{
		string text = "1, 2, 3, 4, 5, 6, 7, 8, 9, 10";
		CW.Port.Log.Info(values.Length);
		if (values.Length > 0)
		{
			int num = 0;
			num = int.Parse((string)values[0]);
			CW.Port.Log.Info(num);
			text = string.Empty;
			for (int i = 0; i < num; i++)
			{
				text += "i";
				if (i < num - 1)
				{
					text += ",";
				}
			}
		}
		Main.AddDatabaseRequest<PassFriendList>(new object[1] { text });
	}

	[CVarFunction("Set GP", CVarType.t_unknown, EPermission.Moder)]
	internal static void GP(object[] values = null)
	{
		Main.UserInfo.GP = System.Convert.ToInt32(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Respect is everything!", CVarType.t_unknown, EPermission.Moder)]
	internal static void repa(object[] values = null)
	{
		Main.UserInfo.repa = System.Convert.ToSingle(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set CR", CVarType.t_unknown, EPermission.Moder)]
	internal static void CR(object[] values = null)
	{
		Main.UserInfo.CR = System.Convert.ToInt32(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set SP", CVarType.t_unknown, EPermission.Moder)]
	internal static void SP(object[] values = null)
	{
		Main.UserInfo.SP = System.Convert.ToInt32(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set BG", CVarType.t_unknown, EPermission.Moder)]
	internal static void BG(object[] values = null)
	{
		Main.UserInfo.BG = System.Convert.ToInt32(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set Level", CVarType.t_unknown, EPermission.Moder)]
	internal static void level(object[] values = null)
	{
		Main.UserInfo.currentXP = Globals.I.expTable[System.Convert.ToInt32(val)];
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set Exp", CVarType.t_unknown, EPermission.Moder)]
	internal static void exp(object[] values = null)
	{
		Main.UserInfo.currentXP = System.Convert.ToInt32(val);
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
		Main.UserInfo.RefreshPlayerLevel();
	}

	[CVarFunction("Wipe all wtasks", CVarType.t_unknown, EPermission.Moder)]
	internal static void wipewtasks(object[] values = null)
	{
		for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
		{
			Main.UserInfo.weaponsStates[i].wtaskCurrent = 0f;
		}
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("Set to max all wtasks", CVarType.t_unknown, EPermission.Moder)]
	internal static void masterofarms(object[] values = null)
	{
		for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
		{
			Main.UserInfo.weaponsStates[i].wtaskCurrent = Main.UserInfo.weaponsStates[i].CurrentWeapon.wtask.count;
		}
		Main.AddDatabaseRequest<ServerSaveProfile>(new object[0]);
	}

	[CVarFunction("silence", CVarType.t_unknown, EPermission.Moder)]
	internal static void silence(object[] values = null)
	{
	}

	[CVarFunction("ban", CVarType.t_unknown, EPermission.Moder)]
	internal static void ban(object[] values = null)
	{
	}

	[CVarFunction("News", CVarType.t_unknown, EPermission.Moder)]
	internal static void News(object[] values = null)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.News, Language.ProjectNews, "trekltjerkltjerkltj http://ya.ru", PopupState.news, isError: false, Closable: true, "MarkNewsRead", string.Empty));
	}

	[CVarFunction("AddBeef", CVarType.t_unknown, EPermission.Moder)]
	internal static void AddBeef(object[] values = null)
	{
		EventFactory.Call("AddBeef", new object[8] { "killer", "#ffffff", 5, true, "beef", "#ffffff", true, true });
	}

	[CVarFunction("KillBanner", CVarType.t_unknown, EPermission.Moder)]
	internal static void KillBanner(object[] values = null)
	{
		EventFactory.Call("KillBanner", new object[3] { "nick", "#ffffff", 10 });
	}

	[CVarFunction("DeadBanner", CVarType.t_unknown, EPermission.Moder)]
	internal static void DeadBanner(object[] values = null)
	{
		EventFactory.Call("DeadBanner", new object[5] { 5, "nick", "#ffffff", 10, true });
	}

	[CVarFunction("Achievement", CVarType.t_unknown, EPermission.Moder)]
	internal static void Achievement(object[] values = null)
	{
		EventFactory.Call("Achievement", 13);
	}

	[CVarFunction("Wtask", CVarType.t_unknown, EPermission.Moder)]
	internal static void Wtask(object[] values = null)
	{
		EventFactory.Call("Wtask", new object[3] { "Wtask BlaBlaBla", 1, 10 });
	}

	internal static void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		if (isWrite)
		{
			return;
		}
		FieldInfo[] fields = typeof(CVars).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		for (int i = 0; i < fields.Length; i++)
		{
			if (!dict.ContainsKey(fields[i].Name))
			{
				continue;
			}
			object[] customAttributes = fields[i].GetCustomAttributes(typeof(CVar), inherit: true);
			if (customAttributes.Length != 0 && customAttributes[0] is CVar)
			{
				if (fields[i].GetValue(null) is int)
				{
					fields[i].SetValue(null, System.Convert.ToInt32(dict[fields[i].Name]));
				}
				if (fields[i].GetValue(null) is ObscuredInt)
				{
					ObscuredInt obscuredInt = default;
					obscuredInt = System.Convert.ToInt32(dict[fields[i].Name]);
					fields[i].SetValue(null, obscuredInt);
				}
				if (fields[i].GetValue(null) is ObscuredInt[])
				{
					JSON.ReadWrite(dict, "ClientPlayerUserIds", ref ClientPlayerUserIds, isWrite);
				}
				if (fields[i].GetValue(null) is float)
				{
					fields[i].SetValue(null, System.Convert.ToSingle(dict[fields[i].Name]));
				}
				if (fields[i].GetValue(null) is bool)
				{
					fields[i].SetValue(null, System.Convert.ToBoolean(dict[fields[i].Name]));
				}
				if (fields[i].GetValue(null) is string)
				{
					fields[i].SetValue(null, dict[fields[i].Name]);
				}
				if (fields[i].GetValue(null).GetType() == typeof(Enum))
				{
					fields[i].SetValue(null, System.Convert.ToInt32(dict[fields[i].Name]));
				}
			}
		}
	}

	internal static bool IsStandaloneBackend()
	{
		return RealmsMovedToStandaloneBackend.Contains(realm);
	}
}
