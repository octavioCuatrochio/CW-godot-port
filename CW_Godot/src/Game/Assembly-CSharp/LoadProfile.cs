using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using CW.Port;
using CW.UI;
using VBuffer;

[AddComponentMenu("Scripts/Game/Events/LoadProfile")]
internal class LoadProfile : DatabaseEvent
{
	public static bool firstRun;

	public static int newLevel = -1;

	public static string XsollaToken;

	public static bool profileLoaded;

	public static bool splashScreenOn = true;

	private bool _masteringMainLoad;

	private string _hopsSecretKey = string.Empty;

	private string _hopsRoulettePrizeKey = string.Empty;

	public override void Initialize(params object[] args)
	{
		Console.print("Load", Color.grey);
		if (!splashScreenOn)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.CWMainLoad, Language.CWMainLoadDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		}
		byte[] bytes = Encoding.UTF8.GetBytes(CVars.Version);
		string data = Convert.ToBase64String(bytes);
		HtmlLayer.SendCompressed("?action=load", data, OnResponse, OnFail);
	}

	protected override void OnResponse(string text, string url)
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.MainBlocker, Language.CWMainLoading, Language.CWMainGlobalInfoLoadingFinished, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception("Data Server Error\n" + text));
			return;
		}
		try
		{
			if ((int)dictionary["result"] == 1)
			{
				OnFail(new Exception("Data Server Error " + dictionary["error"]));
				return;
			}
			if ((int)dictionary["result"] == 2)
			{
				EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.CWMainLoad, Language.CWMainLoadFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
				Console.print("LoadProfile Finished", Color.green);
				EventFactory.Call("ShowPopup", new Popup(WindowsID.BANNED, string.Empty, string.Empty, PopupState.banned, isError: false, Closable: false, string.Empty, string.Empty));
				if (splashScreenOn)
				{
					EventFactory.Call("ShowMainGUI");
				}
				profileLoaded = true;
				Forms.OnInitialized();
				return;
			}
		}
		catch (Exception innerException)
		{
			OnFail(new Exception("Bad Json: NONE result", innerException));
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.CWMainLoad, Language.CWMainLoadFinishedDesc, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
		Console.print("LoadProfile Finished", Color.green);
		if (dictionary.ContainsKey("showXPBonus") && (bool)dictionary["showXPBonus"])
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.XPBonus, Language.DailyBonus, string.Empty, PopupState.XPBonus, isError: false, Closable: true, string.Empty, string.Empty));
		}
		if (dictionary.ContainsKey("showPersonalDiscount") && (bool)dictionary["showPersonalDiscount"])
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.PersonalDiscount, Language.DailyBonus, string.Empty, PopupState.PersonalDiscount, isError: false, Closable: false, string.Empty, string.Empty));
		}
		if (dictionary.ContainsKey("show_invite") && (bool)dictionary["show_invite"] && newLevel != 0)
		{
			if (CVars.realm == "fb" || CVars.realm == "kg" || CVars.realm == "ag" || CVars.realm == "mc")
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.BuyGp, Language.GetGoldPoints, string.Empty, PopupState.buyGp, isError: false, Closable: true, string.Empty, string.Empty));
			}
			else
			{
				Console.print("Invite friends, please!");
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.GatherTheTeam, string.Empty, PopupState.invite, isError: false, Closable: true, string.Empty, string.Empty));
			}
		}
		if (dictionary.ContainsKey("newUser"))
		{
			firstRun = (bool)dictionary["newUser"];
		}
		if (dictionary.ContainsKey("xsolla_token"))
		{
			XsollaToken = (string)dictionary["xsolla_token"];
		}
		if (dictionary.ContainsKey("hops_secret_key"))
		{
			_hopsSecretKey = (string)dictionary["hops_secret_key"];
		}
		if (dictionary.ContainsKey("hops_roulette_prize_key"))
		{
			_hopsRoulettePrizeKey = (string)dictionary["hops_roulette_prize_key"];
		}
		if (dictionary.TryGetValue("seasonAward", out var value))
		{
			Popup popup = new Popup(WindowsID.ProgressBonus, Language.SeasonAward, string.Empty, PopupState.SeasonAward, isError: false, Closable: false, string.Empty, string.Empty);
			popup.args = new object[2] { value, 0 };
			Popup values = popup;
			EventFactory.Call("ShowPopup", values);
		}
		if (dictionary.ContainsKey("newLevel"))
		{
			newLevel = (int)dictionary["newLevel"];
		}
		if ((newLevel >= 0 && newLevel <= 10) || newLevel == 20 || (newLevel >= 60 && newLevel <= 70))
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.ProgressBonus, Language.CrrierBonus, string.Empty, PopupState.progressBonus, isError: false, Closable: false, string.Empty, string.Empty));
		}
		if (newLevel != -1 && newLevel != 0 && !CVars.IsStandaloneRealm)
		{
		}
		if (dictionary.TryGetValue("data", out var value2))
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)value2;
			if (dictionary2.TryGetValue("ladder_prize", out var value3) && value3 != null)
			{
				Dictionary<string, object> dictionary3 = (Dictionary<string, object>)value3;
				if (dictionary3.TryGetValue("place", out var value4) && value4 != null && (int)value4 != 0)
				{
					EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.LeaguePopupCongrats, string.Empty, () =>
					{
					}, PopupState.leagueWinner, false, false, dictionary3));
				}
			}
		}
		Main.UserInfo.Read(dictionary, WPAK: true);
		Main.UserInfo.HopsSecretKey = _hopsSecretKey;
		Main.UserInfo.HopsRoulettePrizeKey = _hopsRoulettePrizeKey;
		if (Main.UserInfo.settings.resolution.width == 0)
		{
			Main.UserInfo.settings.resolution.width = 800;
			Main.UserInfo.settings.resolution.height = 600;
		}
		Main.UserInfo.settings.LoadLocal();
		if (Main.UserInfo.banned != 0)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.BANNED, string.Empty, string.Empty, PopupState.banned, isError: false, Closable: false, string.Empty, string.Empty));
		}
		if (!Peer.Dedicated)
		{
			if (!profileLoaded)
			{
				Audio.Init();
				CameraListener.ChangeTo(Main.GUIObject);
			}
			CW.Port.Invokes.Invoke(this, "UpdateUserSettings", 1f);
		}
		if (Peer.Dedicated)
		{
			ServerInit();
		}
		else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--connect"))
		{
			string ip = SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--ip");
			int port = 27015;
			if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--port"))
			{
				port = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--port"));
			}
			Peer.JoinGame(ip, port);
		}
		if (splashScreenOn)
		{
			EventFactory.Call("ShowMainGUI");
		}
		if (newLevel == 0 && !Globals.I.TutorialDisabled)
		{
			MainGUI.Instance.tutor.InitHintList();
			EventFactory.Call("MainGUIShowTutor");
		}
		if (!profileLoaded)
		{
			global::VBuffer.VBuffer vBuffer = new global::VBuffer.VBuffer();
			vBuffer.Init(Main.UserInfo.userID.ToString());
			if (CW.Port.Display.fullScreen)
			{
				Utility.SetResolution(Main.UserInfo.settings.resolution);
			}
		}
		profileLoaded = true;
		Forms.OnInitialized();
		if (CVars.realm == "kg" && !Peer.Dedicated)
		{
			SendKGStats();
		}
		if (!Peer.Dedicated)
		{
			if (!_masteringMainLoad)
			{
				Main.AddDatabaseRequestCallBack<MasteringMainLoad>(() =>
				{
					_masteringMainLoad = true;
					ModIconsDownloader.Instance.LoadInstalledModsIcons();
					Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods;
					foreach (KeyValuePair<int, WeaponMods> item in currentWeaponsMods)
					{
						Main.UserInfo.weaponsStates[item.Key].CurrentWeapon.LoadTable(Globals.I.weapons[item.Key]);
						Main.UserInfo.weaponsStates[item.Key].CurrentWeapon.ApplyModsEffect(item.Value.Mods);
					}
				}, () =>
				{
				}, new object[0]);
			}
			else
			{
				Main.AddDatabaseRequest<LoadMasteringInfo>(new object[0]);
			}
			Main.AddDatabaseRequest<GetAttempts>(new object[0]);
		}
		if (Globals.I.AdEnabled)
		{
			AdDownloader.I.Load();
		}
		if (SplashController.IsFirstStart)
		{
			Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, fullScreen: true);
		}
	}

	public static void ServerInit()
	{
		Main.AuthData = new AuthData();
		if (SingletoneComponent<Main>.Instance.GetComponent<AudioListener>() == null)
		{
			SingletoneComponent<Main>.Instance.gameObject.AddComponent<AudioListener>();
		}
		AudioListener.pause = true;
		Peer.Disconnect(unloadAll: false);
		Peer.Dedicated = true;
		Peer.Info = new HostInfo();
		string text = SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--map");
		for (int i = 0; i < Globals.I.maps.Length; i++)
		{
			if (text.Equals(Globals.I.maps[i].Name, StringComparison.OrdinalIgnoreCase))
			{
				Main.HostInfo.MapName = Globals.I.maps[i].Name;
				Main.HostInfo.MapIndex = i;
				Main.HostInfo.GameMode = Globals.I.maps[i].Modes[0];
			}
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--pass"))
		{
			Main.HostInfo.PasswordProtected = true;
			eNetwork.password = SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--pass");
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--maxPlayers"))
		{
			Main.HostInfo.MaxPlayers = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--maxPlayers"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--gameName"))
		{
			Main.HostInfo.Name = SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--gameName");
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--port"))
		{
			Main.HostInfo.Port = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--port"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--NAT"))
		{
			Main.HostInfo.ForceNAT = Convert.ToBoolean(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--NAT"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mode"))
		{
			Main.HostInfo.GameMode = (GameMode)(int)Enum.Parse(typeof(GameMode), SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--mode"));
		}
		// port: refuse a map/mode the game data does not have (an unknown --map silently hosted map 0; a mode the map lacks
		// threw in every LateUpdate until the match ended, while clients could still join)
		if (!CW.Port.ServerArgsCheck.MapAndModeValid(text, Main.HostInfo))
		{
			return;
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--hidden"))
		{
			Main.HostInfo.IsHidden = Convert.ToBoolean(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--hidden"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--minLevel"))
		{
			Main.HostInfo.MinLevel = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--minLevel"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--maxLevel"))
		{
			Main.HostInfo.MaxLevel = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--maxLevel"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--hc"))
		{
			Main.HostInfo.Hardcore = Convert.ToBoolean(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--hc"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--skip"))
		{
			Main.HostInfo.SkipInQuickGame = Convert.ToBoolean(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--skip"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--testVip"))
		{
			Main.HostInfo.TestVip = Convert.ToBoolean(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--testVip"));
		}
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ip"))
		{
			Main.HostInfo.ExternalIp = SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--ip");
		}
		Peer.IsHost = true;
		Peer.CreateServer();
	}

	protected override void OnFail(Exception e)
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.CWMainLoadError, Language.CWMainLoadErrorDesc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		base.OnFail(e);
	}

	[Obfuscation(Exclude = true)]
	private void UpdateUserSettings()
	{
		Main.UserInfo.settings.graphics.OnProfileChanged();
	}

	private void SendKGStats()
	{
		string empty = string.Empty;
		empty = "{";
		if (Main.UserInfo.currentXP > 0f)
		{
			empty += StatsString("initialized", 1);
		}
		empty += StatsString("onlineTime", Main.UserInfo.userStats.timeOnline);
		empty += StatsString("wins", Main.UserInfo.winCount);
		empty += StatsString("losses", Main.UserInfo.lossCount);
		empty += StatsString("damageApplied", Main.UserInfo.userStats.totalDamage);
		empty += StatsString("ammoUsed", Main.UserInfo.userStats.totalAmmo);
		empty += StatsString("headshots", Main.UserInfo.userStats.headShots);
		empty += StatsString("doubleHS", Main.UserInfo.userStats.doubleHeadShots);
		empty += StatsString("longShots", Main.UserInfo.userStats.longShots);
		empty += StatsString("doubleKills", Main.UserInfo.userStats.doubleKills);
		empty += StatsString("tripleKills", Main.UserInfo.userStats.tripleKills);
		empty += StatsString("quadKills", Main.UserInfo.userStats.quadKills);
		empty += StatsString("proKills", Main.UserInfo.userStats.proKills);
		if (Globals.I.LegendaryKill)
		{
			empty += StatsString("legendaryKills", Main.UserInfo.userStats.legendaryKills);
		}
		empty += StatsString("creditsSpent", Main.UserInfo.userStats.creditsSpent);
		empty += StatsString("wtaskUnlocked", Main.UserInfo.wtaskOpenedCount);
		empty += StatsString("achUnlocked", AchievementsEngine.OpenedCount(Main.UserInfo));
		empty += StatsString("supportUsed", Main.UserInfo.userStats.armstreaksUsed);
		empty += StatsString("knifeKills", Main.UserInfo.userStats.knifeKills);
		empty += StatsString("grenadeKills", Main.UserInfo.userStats.grenadeKills);
		empty += StatsString("expCount", Godot.Mathf.RoundToInt((float)Main.UserInfo.currentXP));
		empty += StatsString("totalKills", Main.UserInfo.killCount);
		empty += StatsString("totalDeaths", Main.UserInfo.deathCount);
		empty += StatsString("premweapUnlocked", Main.UserInfo.premiumWeapUnlocked);
		empty += StatsString("easyContrCompleted", Main.UserInfo.contractsInfo.CurrentEasyIndex);
		empty += StatsString("mediumContrCompleted", Main.UserInfo.contractsInfo.CurrentNormalIndex);
		empty += StatsString("hardContrCompleted", Main.UserInfo.contractsInfo.CurrentHardIndex);
		empty += StatsString("AllContrCompleted", Main.UserInfo.contractsInfo.CurrentEasyIndex + Main.UserInfo.contractsInfo.CurrentNormalIndex + Main.UserInfo.contractsInfo.CurrentHardIndex);
		empty += StatsString("level10Reached", (Main.UserInfo.currentLevel >= 10) ? 1 : 0);
		empty += StatsString("level20Reached", (Main.UserInfo.currentLevel >= 20) ? 1 : 0);
		empty += StatsString("level30Reached", (Main.UserInfo.currentLevel >= 30) ? 1 : 0);
		empty += StatsString("level40Reached", (Main.UserInfo.currentLevel >= 40) ? 1 : 0);
		empty += StatsString("level50Reached", (Main.UserInfo.currentLevel >= 50) ? 1 : 0);
		empty += StatsString("level60Reached", (Main.UserInfo.currentLevel >= 60) ? 1 : 0, last: true);
		empty += "}";
	}

	private string StatsString(string name, int value, bool last = false)
	{
		return "\"" + name + "\":" + value + ((!last) ? "," : string.Empty);
	}
}
