using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Assets.Scripts.Camouflage;
using CWSARequests;
using ClanSystemGUI;
using LeagueGUI;
using PeerNamespace;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/GUI/PopupGUI")]
internal class PopupGUI : Form, OnPeerEvent
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	[Serializable]
	internal class HOFPositions
	{
		public Rect Month = default;

		public Rect Name = default;

		public Rect ClanTag = default;

		public Rect Nick = default;

		public Rect Level = default;

		public Rect Avatar = default;

		public Rect Class = default;

		public Rect Background = default;

		public Rect BackgroundIcon = default;

		public Rect HOFButton = default;

		public Rect OKButton = default;

		public Rect HOFGroup = default;

		public Rect Nomination = default;

		public Rect NominationIcon = default;

		public Rect Value = default;

		public Texture2D TextureBackground;

		public Texture2D TextureBackIcon;

		public Texture2D TextureHOFGroup;

		public Texture2D TextureAvatar;

		public Texture2D TextureLVL;

		public Texture2D TextureClass;

		public Texture2D TextureButtonIdle;

		public Texture2D TextureButtonOver;

		public Texture2D TextureNominationIcon;

		public void DrawTexture(ref Rect rect, Texture2D texture)
		{
			if (!(texture == null))
			{
				rect.Set(rect.x, rect.y, texture.width, texture.height);
				ui.DrawTexture(rect, texture);
			}
		}
	}

	[Serializable]
	internal class LeagueWinnerPopupPositions
	{
		public UiStyle StyleKorataki = new UiStyle();

		public UiStyle StyleDYNCWhite = new UiStyle();

		public UiStyle StyleDYNCBrown = new UiStyle();

		public UiStyle StyleDYNCGold = new UiStyle();

		public Rect BackgroundRect = default;

		public Rect MedalRect = default;

		public Rect RankRect = default;

		public Rect[] LabelRects = new Rect[0];

		public Texture2D background;

		public Texture2D medal;

		public Texture2D rank;

		public void DrawTexture(ref Rect r, Texture2D t)
		{
			if ((bool)t)
			{
				r.Set(r.x, r.y, t.width, t.height);
				ui.DrawTexture(r, t);
			}
		}
	}

	private class LWPInfo
	{
		public object season;

		public object place;

		public object lp;

		public object wins;

		public object loss;

		public object leav;

		public object sum;

		public object url;

		public LWPInfo(object args)
		{
			Dictionary<string, object> dictionary = (Dictionary<string, object>)args;
			dictionary.TryGetValue("season", out season);
			dictionary.TryGetValue("place", out place);
			dictionary.TryGetValue("lp", out lp);
			dictionary.TryGetValue("wins", out wins);
			dictionary.TryGetValue("loss", out loss);
			dictionary.TryGetValue("leav", out leav);
			dictionary.TryGetValue("sum", out sum);
			dictionary.TryGetValue("award", out url);
		}
	}

	private const int MailFieldY = 42;

	private const int PassFieldY = 92;

	private const int CaptionAndTextFieldHeightDelta = 20;

	private const float SEND_LOGIN_COOLDOWN = 2f;

	private const string SAVED_PASSWORD = "******";

	public Texture2D connectionError;

	public Texture2D warning;

	public Texture2D banned;

	public Texture2D buyGp;

	public Texture2D[] invite;

	public Texture2D progressBonus;

	public Texture2D news_stripe;

	public Texture2D discount_stripe;

	public UiStyle RoulettePopupStyle;

	public UiStyle RoulettePopupBtnStyle;

	private bool QuickGameFindInFull = true;

	private bool QuickGameFindInHardcore;

	private bool QuickGamePlayWithFriends;

	private float reloadTimer;

	private byte reloadCounter;

	private int attemptsToBuy = 1;

	private string _clanMessage;

	public static PopupGUI thisObject;

	[HideInInspector]
	public List<Popup> popups = new List<Popup>();

	private BankGUI bankGui;

	private ServerGUI serverGUI;

	private Alpha error = new Alpha();

	private Alpha _highPingAlpha = new Alpha();

	private CarrierGUI carrierGUI;

	private int selectIndex;

	private float tmpwidth;

	private float twidth;

	private ButtonState unlock;

	private ButtonState unlock2;

	private bool btnClick;

	private bool btnClickNo;

	private int lockButton = -1;

	private Vector2 mapScrollPos = Vector2.zero;

	private bool mapDropDown;

	private int MapIndex;

	private bool typeDropDown;

	private int DropDowntempIndex;

	private Vector2 typeScrollPos = Vector2.zero;

	private string mapAnyMapName = "ANY";

	private GameMode[] gameModes = new GameMode[5]
	{
		GameMode.any,
		GameMode.Deathmatch,
		GameMode.TargetDesignation,
		GameMode.TeamElimination,
		GameMode.TacticalConquest
	};

	private string[] gameModesNames = new string[5] { "ANY1", "Deathmatch", "TargetDesignation", "TeamElimination", "TacticalConquest" };

	private List<string> mapsDeathmatchList = new List<string>();

	private List<string> mapsTargetDesignationList = new List<string>();

	private List<string> mapsTeamEliminationList = new List<string>();

	private List<string> mapsTacticalConquestList = new List<string>();

	private List<string> mapsAllList = new List<string>();

	private string[] mapsDeathmatch;

	private string[] mapsTargetDesignation;

	private string[] mapsTeamElimination;

	private string[] mapsTacticalConquest;

	private string[] mapsALL;

	public static bool showingDaliyBonus;

	public static bool showingNews;

	private int promoPage;

	private Alpha promoAlpha = new Alpha();

	private bool[] rentToggle = new bool[3] { true, false, false };

	private UiStyle tmpStyle = new UiStyle();

	private UiStyle tgl_1_Style = new UiStyle();

	private UiStyle tgl_2_Style = new UiStyle();

	private UiStyle tgl_3_Style = new UiStyle();

	[SerializeField]
	public UiStyle connectionProblemStyle = new UiStyle();

	private List<HostInfo> listTryedToConnectGames = new List<HostInfo>();

	private bool StartSearchGames;

	private bool SearchInFullGames;

	public HOFPositions hofPositions = new HOFPositions();

	public LeagueWinnerPopupPositions LWPPos = new LeagueWinnerPopupPositions();

	private Texture2D _award;

	private bool _awardLoaded;

	private LWPInfo _lwpInfo;

	private ButtonState StandaloneLoginState;

	private bool _canSendLogin = true;

	private bool _loginFailed;

	private string _pass = string.Empty;

	private bool _useHashedPass = true;

	private Timer _sendLoginCoolDownTimer = new Timer();

	private Timer _attemptCooldown = new Timer();

	private bool _showPass;

	private Dictionary<string, object>[] _awardsDict;

	private string _nickColor = string.Empty;

	private string _previousValidNickColor = string.Empty;

	private string _url = string.Empty;

	private string _color = string.Empty;

	private int _mpToBuy = 1;

	private List<HostInfo> gameList = new List<HostInfo>();

	private bool gameListAssembled;

	private bool sortingComplete;

	private float ctime;

	private bool showOnce;

	private bool tmpHC;

	private bool tmpFull;

	private GameMode tmpMode = GameMode.any;

	private string tmpMap = Language.anyFemale;

	private bool gameFound;

	private HostInfo info;

	private HostInfo game;

	public static bool IsAnyPopupShow
	{
		get
		{
			if (thisObject != null)
			{
				return thisObject.popups.Count > 0;
			}
			return false;
		}
	}

	public bool IsShowingQuickGame
	{
		get
		{
			for (int i = 0; i < popups.Count; i++)
			{
				if (popups[i].windowID == 5)
				{
					return true;
				}
			}
			return false;
		}
	}

	public bool IsFirstTimeInGame
	{
		get
		{
			for (int i = 0; i < popups.Count; i++)
			{
				if (popups[i].windowID == 28 && LoadProfile.newLevel == 0)
				{
					return true;
				}
			}
			return false;
		}
	}

	public override Rect Rect => new Rect((float)(CW.Port.Display.width / 2 - Width / 2) + rect.x, (float)(CW.Port.Display.height / 2 - Height / 2) + rect.y, Width, Height * 2);

	public override int Width => gui.settings_window[8].width;

	public override int Height => gui.settings_window[8].height;

	private Popup getByUniquie(WindowsID ID)
	{
		for (int i = 0; i < popups.Count; i++)
		{
			if (popups[i].windowID == (int)ID)
			{
				return popups[i];
			}
		}
		return null;
	}

	private Popup getByUniquieToShow(WindowsID ID)
	{
		for (int i = 0; i < popups.Count; i++)
		{
			if (popups[i].windowID == (int)ID && i == 0)
			{
				return popups[i];
			}
		}
		return null;
	}

	[Obfuscation(Exclude = true)]
	private void ShowConnectionProblem(object obj)
	{
		error.Pulse(1f);
	}

	[Obfuscation(Exclude = true)]
	private void ShowPingProblem(object obj)
	{
		_highPingAlpha.Pulse(1f);
	}

	[Obfuscation(Exclude = true)]
	public void StopConnection()
	{
		Peer.Disconnect(unloadAll: false);
	}

	private void CleanUp()
	{
		for (int i = 0; i < popups.Count; i++)
		{
			if (!popups[i].popupA.Visible && !popups[i].popupA.Showing)
			{
				popups.RemoveAt(i);
				i = 0;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void MarkNewsRead()
	{
	}

	[Obfuscation(Exclude = true)]
	private void MarkNewsReadFinished(string text, string url)
	{
	}

	[Obfuscation(Exclude = true)]
	private void ShowPopup(object obj)
	{
		Popup popup = (Popup)obj;
		if (popup.popupState == PopupState.SeasonAward && carrierGUI.AwardsManager.SeasonAwards == null)
		{
			CW.Port.Routine.Start(this, ShowSeasonAwardPopupAtReady(obj));
			return;
		}
		Popup byUniquie = getByUniquie((WindowsID)popup.windowID);
		if (byUniquie == null)
		{
			if (popup.popupState == PopupState.quickGame)
			{
				StartSearchGames = false;
				SearchInFullGames = false;
				gameListAssembled = false;
				sortingComplete = false;
			}
			popups.Add(popup);
			byUniquie = popup;
		}
		else
		{
			popups[popups.IndexOf(byUniquie)] = popup;
			byUniquie = popup;
		}
		if (mapsDeathmatch == null && mapsTargetDesignation == null && mapsTeamElimination == null && mapsTacticalConquest == null)
		{
			gameModesNames[0] = Language.anyMale;
			mapsAllList.Add(Language.anyFemale);
			mapsDeathmatchList.Add(Language.anyFemale);
			mapsTargetDesignationList.Add(Language.anyFemale);
			mapsTeamEliminationList.Add(Language.anyFemale);
			mapsTacticalConquestList.Add(Language.anyFemale);
			for (int i = 0; i < Globals.I.maps.Length; i++)
			{
				if (!(Globals.I.maps[i].Name != Maps.training.ToString()) || !(Globals.I.maps[i].Name != Maps.develop.ToString()))
				{
					continue;
				}
				mapsAllList.Add(Globals.I.maps[i].Name);
				for (int j = 0; j < Globals.I.maps[i].Modes.Count; j++)
				{
					if (Globals.I.maps[i].Modes[j] == GameMode.Deathmatch)
					{
						mapsDeathmatchList.Add(Globals.I.maps[i].Name);
					}
					if (Globals.I.maps[i].Modes[j] == GameMode.TargetDesignation)
					{
						mapsTargetDesignationList.Add(Globals.I.maps[i].Name);
					}
					if (Globals.I.maps[i].Modes[j] == GameMode.TeamElimination)
					{
						mapsTeamEliminationList.Add(Globals.I.maps[i].Name);
					}
					if (Globals.I.maps[i].Modes[j] == GameMode.TacticalConquest)
					{
						mapsTacticalConquestList.Add(Globals.I.maps[i].Name);
					}
				}
			}
			mapsDeathmatch = mapsDeathmatchList.ToArray();
			mapsTargetDesignation = mapsTargetDesignationList.ToArray();
			mapsTeamElimination = mapsTeamEliminationList.ToArray();
			mapsTacticalConquest = mapsTacticalConquestList.ToArray();
			mapsALL = mapsAllList.ToArray();
			mapsDeathmatchList.Clear();
			mapsTargetDesignationList.Clear();
			mapsTeamEliminationList.Clear();
			mapsTacticalConquestList.Clear();
		}
		byUniquie.Show(0.25f);
		Show(0.5f, 0f);
		gui.FocusWindow(popup.windowID);
	}

	private async CW.Port.Routine ShowSeasonAwardPopupAtReady(object obj)
	{
		while (carrierGUI.AwardsManager.SeasonAwards == null)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		ShowPopup(obj);
	}

	public override void Show(float time = 0.3f, float delay = 0f)
	{
		base.Show(time, delay);
		promoAlpha.Once(1.3f);
	}

	[Obfuscation(Exclude = true)]
	private void HidePopup(object obj)
	{
		Popup popup = (Popup)obj;
		Popup byUniquie = getByUniquie((WindowsID)popup.windowID);
		if (byUniquie != null)
		{
			byUniquie.Hide(popup, 0.3f, 0f);
			CleanUp();
			gui.UnFocusWindow(popup.windowID);
		}
	}

	private void SimplePopup(Popup popup)
	{
		PopupWindowFunc(popup.windowID);
	}

	private void PopupWindowFunc(int id)
	{
		Popup byUniquieToShow = getByUniquieToShow((WindowsID)id);
		if (byUniquieToShow == null)
		{
			return;
		}
		if (byUniquieToShow.popupState == PopupState.banned)
		{
			ui.DrawTexture(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height), MainGUI.Instance.black);
		}
		ui.color = new Color(1f, 1f, 1f, byUniquieToShow.popupA.visibility);
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		ui.Picture(new Vector2(0f, 0f), gui.settings_window[8]);
		if (byUniquieToShow.popupState == PopupState.ActivatePromo)
		{
			ActivatePromoTab(byUniquieToShow);
		}
		if (byUniquieToShow.popupState == PopupState.progressBonus)
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 1;
			string text = string.Empty;
			if (LoadProfile.newLevel == 0)
			{
				text = Language.BonusString0;
				num3 = 50;
				num4 = 5;
				num = 15;
				num5 = 6;
				num2 = 12000;
			}
			else if (LoadProfile.newLevel >= 1 && LoadProfile.newLevel <= 9)
			{
				text = Language.BonusString3;
				num2 = 1000;
				num3 = 10;
				num4 = 1;
			}
			if (LoadProfile.newLevel == 10)
			{
				text = Language.BonusString10;
				num2 = 1000;
				num3 = 10;
				num4 = 1;
				num = 9;
				num5 = 3;
			}
			else if (LoadProfile.newLevel == 20)
			{
				text = Language.BonusString20;
				num = 24;
				num5 = 3;
				num2 = 4000;
			}
			else if (LoadProfile.newLevel == 60)
			{
				text = Language.BonusString60;
				num3 = 100;
			}
			else if (LoadProfile.newLevel == 61)
			{
				text = Language.BonusString61;
				num3 = 100;
			}
			else if (LoadProfile.newLevel == 62)
			{
				text = Language.BonusString62;
				num3 = 100;
			}
			else if (LoadProfile.newLevel == 63)
			{
				text = Language.BonusString63;
				num3 = 100;
			}
			else if (LoadProfile.newLevel == 64)
			{
				text = Language.BonusString64;
				num3 = 200;
			}
			else if (LoadProfile.newLevel == 65)
			{
				text = Language.BonusString65;
				num3 = 200;
			}
			else if (LoadProfile.newLevel == 66)
			{
				text = Language.BonusString66;
				num3 = 500;
			}
			else if (LoadProfile.newLevel == 67)
			{
				text = Language.BonusString67;
				num3 = 500;
			}
			else if (LoadProfile.newLevel == 68)
			{
				text = Language.BonusString68;
				num3 = 750;
			}
			else if (LoadProfile.newLevel == 69)
			{
				text = Language.BonusString69;
				num3 = 1000;
			}
			else if (LoadProfile.newLevel == 70)
			{
				text = Language.BonusString70;
				num3 = 2000;
			}
			if (text.Length < 1 && num == 0 && num2 == 0 && num3 == 0 && num4 == 0)
			{
				ui.EndGroup();
				byUniquieToShow.Hide(null);
				return;
			}
			ui.Picture(new Vector2(20f, 95f), progressBonus);
			if (LoadProfile.newLevel == 0)
			{
				HostInfo hostInfo = null;
				hostInfo = SmartFindGame(gameModes[DropDowntempIndex], GetMapsByMode(gameModes[DropDowntempIndex])[MapIndex]);
				if (hostInfo == null && reloadTimer < (CW.Port.GameTime.realtimeSinceStartup) && reloadCounter < 5)
				{
					reloadTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
					reloadCounter++;
					Peer.ForceUpdateServers();
				}
				if (ui.Button(new Vector2(220f, 160f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.Later, 15).Clicked)
				{
					byUniquieToShow.Hide(null);
					Main.AddDatabaseRequest<ClearBonusInfo>(new object[0]);
				}
				Color color = ui.color;
				UiState.enabled = hostInfo != null;
				unlock = ui.Button(text: Language.JoinFight, pos: new Vector2(25f, 160f), idle: gui.mainMenuButtons[11], over: gui.mainMenuButtons[12], selected: null, textSize: 16);
				UiState.enabled = true;
				if (hostInfo != null)
				{
					ui.color = Colors.alpha(ui.color, byUniquieToShow.popupA.visibility * Godot.Mathf.Abs(Godot.Mathf.Cos((CW.Port.GameTime.realtimeSinceStartup) * 4f)));
					ui.DrawTexture(new Rect(25f, 160f, gui.YellowGlow.width, gui.YellowGlow.height), gui.YellowGlow);
				}
				ui.color = color;
				if (unlock.Clicked && hostInfo != null && !byUniquieToShow.alreadyClicked)
				{
					byUniquieToShow.alreadyClicked = true;
					StartSearchGames = true;
					reloadCounter = 0;
					reloadTimer = 0f;
					listTryedToConnectGames.Clear();
					if (!JoinGame(hostInfo))
					{
						CW.Port.Log.Info(Helpers.ColoredLog(hostInfo.Name));
						OnConnectionFailed();
					}
					byUniquieToShow.Hide(null);
					Main.AddDatabaseRequest<ClearBonusInfo>(new object[0]);
				}
			}
			else if (ui.Button(new Vector2(325f, 155f), gui.server_window[14], gui.server_window[15], gui.server_window[16], "OK", 15, "#FFFFFF", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab).Clicked)
			{
				byUniquieToShow.Hide(null);
				Main.AddDatabaseRequest<ClearBonusInfo>(new object[0]);
			}
			ui.TextField(new Rect(28f, 44f, 390f, 50f), text, 12, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			if (num > 0)
			{
				ui.TextField(new Rect(340f, 98f, 50f, 19f), "PREMIUM", 14, "#ffa200", TextAnchor.MiddleLeft);
				ui.TextField(new Rect(340f, 115f, 70f, 19f), Main.UserInfo.weaponsStates[num].CurrentWeapon.InterfaceName, 14, "#ffffff", TextAnchor.MiddleLeft);
				ui.TextField(new Rect(340f, 130f, 50f, 19f), Language.TheTerm, 14, "#999999", TextAnchor.MiddleLeft);
				Rect rect = new Rect(369f, 130f, 50f, 19f);
				ui.CompositeTextClean(ref rect, num5.ToString(), 14, "#ffffff", TextAnchor.MiddleLeft);
				switch (num5)
				{
				case 1:
					ui.CompositeTextClean(ref rect, Language.Day, 14, "#ffffff", TextAnchor.MiddleLeft);
					break;
				case 2:
				case 3:
				case 4:
					ui.CompositeTextClean(ref rect, Language.Days_dnya, 14, "#ffffff", TextAnchor.MiddleLeft);
					break;
				default:
					if (num5 > 4)
					{
						ui.CompositeTextClean(ref rect, Language.Days_dney, 14, "#ffffff", TextAnchor.MiddleLeft);
					}
					break;
				}
				ui.Picture(new Vector2(225 - gui.weapon_unlocked[num].width / 2, 93f), gui.weapon_unlocked[num]);
				if (num2 > 0)
				{
					ui.Picture(new Vector2(71f, 99f), gui.crIcon);
					ui.TextField(new Rect(16f, 86f, 50f, 50f), num2.ToString(), 22, "#ffffff", TextAnchor.MiddleRight);
				}
				if (num3 > 0)
				{
					ui.Picture(new Vector2(72f, 127f), gui.gldIcon);
					ui.TextField(new Rect(16f, 113f, 50f, 50f), num3.ToString(), 22, "#ffffff", TextAnchor.MiddleRight);
				}
				if ((double)num4 > 0.9)
				{
					ui.Picture(new Vector2(132f, 112f), gui.spIcon_med);
					ui.TextField(new Rect(76f, 101f, 50f, 50f), num4, 22, "#ffffff", TextAnchor.MiddleRight);
				}
				if ((num2 > 0 && num3 > 0) || (num2 > 0 && num4 > 0) || (num4 > 0 && num3 > 0))
				{
					ui.TextField(new Rect(98f, 98f, 50f, 50f), "+", 24, "#ffffff", TextAnchor.MiddleLeft);
				}
			}
			else
			{
				if (num3 > 0)
				{
					ui.TextField(new Rect(50f, 101f, 50f, 50f), num3.ToString(), 22, "#ffffff", TextAnchor.MiddleRight);
					ui.Picture(new Vector2(110f, 112f), gui.gldIcon);
				}
				if (num2 > 0 && num3 > 0)
				{
					ui.TextField(new Rect(150f, 98f, 50f, 50f), "+", 24, "#ffffff", TextAnchor.MiddleLeft);
				}
				if (num2 > 0)
				{
					ui.TextField(new Rect(170f, 101f, 50f, 50f), num2.ToString(), 22, "#ffffff", TextAnchor.MiddleRight);
					ui.Picture(new Vector2(230f, 112f), gui.crIcon);
				}
				if (num2 > 0 && num4 > 0)
				{
					ui.TextField(new Rect(280f, 98f, 50f, 50f), "+", 24, "#ffffff", TextAnchor.MiddleLeft);
				}
				if (num4 > 0)
				{
					ui.TextField(new Rect(290f, 101f, 50f, 50f), num4, 22, "#ffffff", TextAnchor.MiddleRight);
					ui.Picture(new Vector2(350f, 112f), gui.spIcon_med);
				}
			}
		}
		if (byUniquieToShow.popupState == PopupState.banned)
		{
			ui.Picture(new Vector2(35f, 12f), banned);
			if (Main.UserInfo.bannedUntil > 0)
			{
				ui.Picture(new Vector2(10f, 165f), carrierGUI.stats[1]);
				int seconds = (int)Main.UserInfo.bannedUntil - HtmlLayer.serverUtc;
				ui.TextLabel(new Rect(40f, 168f, 300f, 50f), MainGUI.Instance.SecondsTostringDDHHMMSS(seconds));
			}
			if (!string.IsNullOrEmpty(Main.UserInfo.bannedReason))
			{
				ui.TextLabel(new Rect(30f, 22f, banned.width, 50f), Language.Reason + " " + Main.UserInfo.bannedReason, 18);
			}
			ui.TextLabel(new Rect(30f, 168f, banned.width, 50f), "game user id: " + Main.UserInfo.userID, 16, "#FFFFFF", TextAnchor.UpperRight);
		}
		if (byUniquieToShow.error)
		{
			ui.Picture(new Vector2(375f, 147f), warning);
		}
		if (byUniquieToShow.closable && ui.Button(new Vector2(336f, 20f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			showingNews = false;
			showingDaliyBonus = false;
			byUniquieToShow.Hide(null, 0.15f, 0f);
			if (byUniquieToShow.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
			}
		}
		ui.TextField(new Rect(35f, 11f, gui.weapon_info.width, 50f), byUniquieToShow.title, 19, "#000000", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(35f, 10f, gui.weapon_info.width, 50f), byUniquieToShow.title, 19, "#FFFFFF", TextAnchor.MiddleLeft);
		if (byUniquieToShow.popupState == PopupState.information)
		{
			ui.TextField(new Rect(35f, 60f, 380f, gui.weapon_info.height), byUniquieToShow.desc, 16, "#c1c1c1");
		}
		else if (byUniquieToShow.popupState == PopupState.progress)
		{
			ui.TextField(new Rect(12f, 60f, 395f, gui.weapon_info.height), byUniquieToShow.desc, 16, "#FFFFFF", TextAnchor.UpperCenter);
			ui.EndGroup();
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			Vector2 vector = new Vector2(CW.Port.Display.width / 2 - gui.settings_window[9].width / 2, CW.Port.Display.height / 2 - gui.settings_window[9].height / 2 + 15);
			ui.RotateGUI(angle, new Vector2(vector.x + (float)(gui.settings_window[9].width / 2), vector.y + (float)(gui.settings_window[9].height / 2)));
			ui.Picture(new Vector2(vector.x, vector.y), gui.settings_window[9]);
			ui.RotateGUI(0f, Vector2.zero);
			if (byUniquieToShow.progressName != string.Empty)
			{
				ui.TextField(new Rect((CW.Port.Display.width - gui.settings_window[9].width) / 2 - 3, (CW.Port.Display.height - gui.settings_window[9].height) / 2 + 15, gui.settings_window[9].width, gui.settings_window[9].height), (int)((double)Loader.Progress(byUniquieToShow.progressName) * 100.0), 20, "#FFFFFF", TextAnchor.MiddleCenter);
			}
			ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		}
		else if (byUniquieToShow.popupState == PopupState.invite)
		{
			// port: the 180x142 art at (20,50) overhung the frame's left and bottom borders (info_window's dark inner area is
			// x >= 24, y <= 185); scaled to fit inside it, aspect kept
			float inviteScale = Godot.Mathf.Min(1f, (185f - 50f) / invite[0].height);
			ui.PictureSized(new Vector2(24f, 50f), invite[0], new Vector2(invite[0].width * inviteScale, invite[0].height * inviteScale));
			if (CVars.realm != "mc" && ui.Button(new Vector2(193f, 136f), invite[1], invite[2], invite[2], Language.GatherTheTeam, 20, "#FFFFFF").Clicked)
			{
				if (CVars.realm != "standalone")
				{
				}
				byUniquieToShow.Hide(null);
				if (byUniquieToShow.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
				}
			}
			ui.TextField(new Rect(193f, 135f, invite[1].width, invite[1].height), Language.GatherTheTeam, 20, "#000000", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(193f, 65f, invite[1].width, invite[1].height + 10), Language.FriendText, 14, "#ffffff");
		}
		else if (byUniquieToShow.popupState == PopupState.buyGp)
		{
			int num6 = 0;
			int num7 = 0;
			string empty = string.Empty;
			if (CVars.realm == "fb")
			{
				num6 = (int)(Main.UserInfo.CurrencyInfo.AmounGp[0] * (float)Main.UserInfo.CurrencyInfo.MultiplierGp);
				num7 = (int)Main.UserInfo.CurrencyInfo.PricesGp[0];
				string text2 = Main.UserInfo.CurrencyInfo.CurrencySymbol;
				if (text2 == string.Empty)
				{
					text2 = Main.UserInfo.CurrencyInfo.CurrencyName;
				}
				empty = text2;
			}
			else
			{
				if (Globals.I.CurrentBank.TryGetValue("2", out var value))
				{
					using Dictionary<string, object>.Enumerator enumerator = ((Dictionary<string, object>)value).GetEnumerator();
					if (enumerator.MoveNext())
					{
						KeyValuePair<string, object> current = enumerator.Current;
						num6 = int.Parse(current.Key);
						num7 = int.Parse(current.Value.ToString());
					}
				}
				empty = ((!CVars.realm.Equals("kg")) ? "$" : "KR");
			}
			ui.Picture(new Vector2(20f, 50f), buyGp);
			if (ui.Button(new Vector2(193f, 136f), invite[1], invite[2], invite[2], Language.GetGpNow, 20, "#FFFFFF").Clicked)
			{
				if (CVars.IsStandaloneRealm)
				{
					Main.AddDatabaseRequest<CWSABuyRequest>(new object[2] { true, 1 });
				}
				else if (CVars.realm == "vk" || CVars.realm == "omega" || CVars.realm == "local" || CVars.realm == "release" || CVars.realm == "kg" || CVars.realm == "fr")
				{
				}
				else if (CVars.realm == "fb")
				{
				}
				else if (CVars.realm == "ag" || CVars.realm == "mc")
				{
				}
				byUniquieToShow.Hide(null);
				if (byUniquieToShow.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
				}
			}
			ui.TextField(new Rect(193f, 135f, invite[1].width, invite[1].height), Language.GetGpNow, 20, "#000000", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(48f, 70f, invite[1].width, invite[1].height), num6 + " GP", 40, "#f49b01", TextAnchor.MiddleRight);
			ui.TextField(new Rect(190f, 52f, invite[1].width, invite[1].height), "only", 20, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(190f, 75f, invite[1].width, invite[1].height), "FOR", 30, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(333f, 70f, invite[1].width, invite[1].height), num7 + " " + empty, 40, "#f49b01", TextAnchor.MiddleLeft);
		}
		else if (byUniquieToShow.popupState == PopupState.news)
		{
			showingNews = true;
			string desc = byUniquieToShow.desc;
			string empty2 = string.Empty;
			Regex regex = new Regex("http://([\\w+?\\.\\w+])+([ky-zA-Z0-9\\~\\!\\@\\#\\$\\%\\^\\&amp;\\*\\(\\)_\\-\\=\\+\\\\\\/\\?\\.\\:\\;\\'\\,]*)?", RegexOptions.IgnoreCase);
			Match match = regex.Match(byUniquieToShow.desc);
			if (match.Success)
			{
				empty2 = match.Groups[0].Value;
				if (ui.Button(new Vector2(25f, 162f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FollowByLink, 15, "#FFFFFF").Clicked)
				{
					if (CVars.IsStandaloneRealm)
					{
						Godot.OS.ShellOpen(empty2);
					}
					else
					{
					}
				}
			}
			ui.TextField(new Rect(35f, 60f, 380f, gui.weapon_info.height), desc, 16, "#c1c1c1");
			ui.Picture(new Vector2(23f, 160f), news_stripe);
			if (CVars.realm != "kg" && ui.Button(new Vector2(220f, 162f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.InOtherNews, 15, "#FFFFFF").Clicked)
			{
				switch (CVars.realm)
				{
				case "standalone":
				{
					string url = ((Language.CurrentLanguage != ELanguage.EN) ? "'http://vkontakte.ru/cwclub'" : "'https://www.facebook.com/ContractWars'");
					Godot.OS.ShellOpen(url);
					break;
				}
				case "ok":
					break;
				case "vk":
					break;
				case "fb":
					break;
				case "mailru":
					break;
				}
			}
		}
		else if (byUniquieToShow.popupState == PopupState.kitUnlock)
		{
			string textUnlockKit = Language.TextUnlockKit;
			ui.TextField(new Rect(35f, 60f, 380f, gui.weapon_info.height), textUnlockKit, 16, "#c1c1c1");
			if (Main.UserInfo.GP >= Globals.I.weaponSetPrices[BuyKit.KitIndexCached])
			{
				ui.TextField(new Rect(122f, 119f, 200f, 20f), Language.UnlockFor, 15, "#666666", TextAnchor.MiddleCenter);
				ButtonState buttonState = ui.Button(new Vector2(179f, 144f), gui.server_window[14], gui.server_window[15], null, Globals.I.weaponSetPrices[BuyKit.KitIndexCached] + "   -", 18, "#fbc421");
				ui.Picture(new Vector2(228f, 147f), gui.gldIcon);
				if (buttonState.Clicked && !byUniquieToShow.alreadyClicked)
				{
					byUniquieToShow.alreadyClicked = true;
					byUniquieToShow.Hide(null, 0f, 0f);
					Main.AddDatabaseRequest<BuyKit>(new object[1] { BuyKit.KitIndexCached });
				}
			}
			else
			{
				ui.TextField(new Rect(122f, 119f, 200f, 20f), Language.InsufficientFunds + ":", 15, "#cccccc", TextAnchor.MiddleCenter);
				if (ui.Button(new Vector2(123f, 145f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
				{
					byUniquieToShow.Hide(null, 0f, 0f);
					EventFactory.Call("ShowBankGUI");
				}
			}
		}
		else if (byUniquieToShow.popupState == PopupState.setUnlock)
		{
			string textUnlockSet = Language.TextUnlockSet;
			ui.TextField(new Rect(35f, 60f, 380f, gui.weapon_info.height), textUnlockSet, 16, "#c1c1c1");
			if (Main.UserInfo.GP >= Globals.I.unlockSetPrices[BuySet.setIndexCached])
			{
				ui.TextField(new Rect(122f, 119f, 200f, 20f), Language.UnlockFor, 15, "#666666", TextAnchor.MiddleCenter);
				ButtonState buttonState2 = ui.Button(new Vector2(179f, 144f), gui.server_window[14], gui.server_window[15], null, Globals.I.unlockSetPrices[BuySet.setIndexCached] + "   -", 18, "#fbc421");
				ui.Picture(new Vector2(230f, 147f), gui.gldIcon);
				if (buttonState2.Clicked && !byUniquieToShow.alreadyClicked)
				{
					byUniquieToShow.alreadyClicked = true;
					byUniquieToShow.Hide(null, 0f, 0f);
					Main.AddDatabaseRequest<BuySet>(new object[1] { BuySet.setIndexCached });
				}
			}
			else
			{
				ui.TextField(new Rect(90f, 131f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleCenter);
				ui.TextField(new Rect(207f, 131f, 200f, 20f), Globals.I.unlockSetPrices[BuySet.setIndexCached].ToString(), 15, "#ffffff", TextAnchor.MiddleCenter);
				ui.Picture(new Vector2(322f, 130f), gui.gldIcon);
				if (ui.Button(new Vector2(123f, 160f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
				{
					byUniquieToShow.Hide(null, 0f, 0f);
					EventFactory.Call("ShowBankGUI");
				}
			}
		}
		else if (byUniquieToShow.popupState == PopupState.wtaskUnlock)
		{
			string textUnlockWTask = Language.TextUnlockWTask;
			ui.TextField(new Rect(35f, 60f, 380f, gui.weapon_info.height), textUnlockWTask, 16, "#c1c1c1");
			if (Main.UserInfo.GP >= Main.UserInfo.weaponsStates[BuyWtask.unlockWtaskCached].CurrentWeapon.wtaskPrice)
			{
				ui.TextField(new Rect(122f, 119f, 200f, 20f), Language.BuyModFor, 15, "#666666", TextAnchor.MiddleCenter);
				ButtonState buttonState3 = ui.Button(new Vector2(179f, 144f), gui.server_window[14], gui.server_window[15], null, Main.UserInfo.weaponsStates[BuyWtask.unlockWtaskCached].CurrentWeapon.wtaskPrice + "   -", 18, "#fbc421");
				ui.Picture(new Vector2(230f, 147f), gui.gldIcon);
				if (buttonState3.Clicked && !byUniquieToShow.alreadyClicked)
				{
					byUniquieToShow.alreadyClicked = false;
					byUniquieToShow.Hide(null, 0f, 0f);
					Main.AddDatabaseRequest<BuyWtask>(new object[1] { BuyWtask.unlockWtaskCached });
				}
			}
			else
			{
				ui.TextField(new Rect(90f, 131f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleCenter);
				ui.TextField(new Rect(207f, 131f, 200f, 20f), Main.UserInfo.weaponsStates[BuyWtask.unlockWtaskCached].CurrentWeapon.wtaskPrice.ToString(), 15, "#ffffff", TextAnchor.MiddleCenter);
				ui.Picture(new Vector2(322f, 130f), gui.gldIcon);
				if (ui.Button(new Vector2(123f, 160f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
				{
					byUniquieToShow.Hide(null, 0f, 0f);
					EventFactory.Call("ShowBankGUI");
				}
			}
		}
		else if (byUniquieToShow.popupState == PopupState.unlockSkill)
		{
			int num8 = 22;
			int num9 = 47;
			int num10 = 0;
			bool flag = false;
			bool flag2 = false;
			if (selectIndex < 0)
			{
				selectIndex = 0;
			}
			ui.Picture(new Vector2(24f, 130f), gui.GetComponent<HelpersGUI>().lowBar);
			if (Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentTime != null)
			{
				ui.TextLabel(new Rect(270f, 112f, 100f, 40f), Language.RentSkill, 15, "#999999", TextAnchor.LowerRight);
				for (int i = 0; i < Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice.Length; i++)
				{
					Texture2D texture2D = ((i != selectIndex) ? gui.GetComponent<HelpersGUI>().checkbox[0] : gui.GetComponent<HelpersGUI>().checkbox[1]);
					if (ui.Button(new Vector2(263f, 57 + i * 21), texture2D, texture2D, texture2D, string.Empty).Clicked)
					{
						selectIndex = i;
					}
					ui.TextLabel(new Rect(293f, 57 + i * 21, 100f, 22f), Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentTime[i] + " " + Language.Days_dney);
					ui.TextLabel(new Rect(288f, 57 + i * 21, 100f, 22f), Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice[i], 16, "#fbc421", TextAnchor.UpperRight);
					ui.Picture(new Vector2(389f, 57 + i * 21), gui.gldIcon);
					if (Main.UserInfo.skillsInfos.Length > carrierGUI.GetSelectedSkill() && Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice != null && Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice.Length > selectIndex)
					{
						num10 = Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice[selectIndex];
					}
				}
				if (Main.UserInfo.skillsInfos.Length > carrierGUI.GetSelectedSkill() && Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice != null && Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice.Length > selectIndex)
				{
					if (Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].isPremium)
					{
						flag2 = true;
						if (Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice[selectIndex] <= (int)Main.UserInfo.GP)
						{
							flag = true;
						}
					}
					else
					{
						flag2 = false;
						if (Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].rentPrice[selectIndex] <= (int)Main.UserInfo.CR)
						{
							flag = true;
						}
					}
				}
				ui.TextLabel(new Rect(-25f, 145f, 100f, 40f), Language.Price, 25, (!flag) ? "#FF0000" : "#FFFFFF", TextAnchor.LowerRight);
				MainGUI mainGUI = gui;
				Rect rect2 = new Rect(30f, 145f, 100f, 40f);
				object content = num10;
				string textColor;
				if (flag)
				{
					textColor = ((!flag2) ? "#FFFFFF" : "#fbc421");
				}
				else
				{
					textColor = "#FF0000";
				}
				ui.TextLabel(rect2, content, 25, textColor, TextAnchor.LowerRight);
				ui.Picture(new Vector2(133f, 155f), (!Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].isPremium) ? gui.crIcon : gui.gldIcon);
			}
			else
			{
				string str = Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].CR.ToString();
				string str2 = Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].GP.ToString();
				selectIndex = -1;
				ui.TextLabel(new Rect(num8 + 10, num9 + 82, 100f, 50f), Language.Cost, 14, "#92C5FF");
				ui.TextLabel(new Rect(num8 - 59, num9 + 97, 100f, 50f), Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].SP, 30, "#FFFFFF", TextAnchor.MiddleRight);
				ui.TextLabel(new Rect(num8 + 29, num9 + 100, 100f, 20f), Helpers.SeparateNumericString(str), 16, "#FFFFFF", TextAnchor.MiddleRight);
				ui.TextLabel(new Rect(num8 + 29, num9 + 120, 100f, 20f), Helpers.SeparateNumericString(str2), 16, "#FFFFFF", TextAnchor.MiddleRight);
				flag = (((int)Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].SP <= (int)Main.UserInfo.SP && (int)Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].GP <= (int)Main.UserInfo.GP && (int)Main.UserInfo.skillsInfos[carrierGUI.GetSelectedSkill()].CR <= (int)Main.UserInfo.CR) ? true : false);
				ui.Picture(new Vector2(num8 + 50, num9 + 108), carrierGUI.Class_backgr_description[1]);
				ui.Picture(new Vector2(num8 + 133, num9 + 98), carrierGUI.Class_backgr_description[2]);
				ui.Picture(new Vector2(num8 + 134, num9 + 119), carrierGUI.Class_backgr_description[3]);
				ui.TextLabel(new Rect(270f, 112f, 100f, 40f), Language.UnlockQuestion, 15, "#999999", TextAnchor.LowerRight);
			}
			ui.Picture(new Vector2(38f, 74f), carrierGUI.Class_ICON[carrierGUI.GetSelectedProf()]);
			ui.Picture(new Vector2(178f, 64f), carrierGUI.Class_skills[carrierGUI.GetSelectedSkill()]);
			ui.Picture(new Vector2(144f, 28f), carrierGUI.Class_skill_button[3]);
			if (flag && lockButton != carrierGUI.GetSelectedSkill() && ui.Button(new Vector2(227f, 151f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.Yes, 15, "#FFFFFF", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound).Clicked)
			{
				lockButton = carrierGUI.GetSelectedSkill();
				Main.AddDatabaseRequest<UnlockSkill>(new object[2]
				{
					carrierGUI.GetSelectedSkill(),
					selectIndex
				});
				byUniquieToShow.Hide(null, 0.15f, 0f);
				if (byUniquieToShow.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
				}
			}
			if (ui.Button(new Vector2(321f, 151f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.No, 15, "#FFFFFF").Clicked)
			{
				byUniquieToShow.Hide(null, 0.15f, 0f);
				if (byUniquieToShow.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
				}
			}
		}
		else if (byUniquieToShow.popupState == PopupState.resetSkills)
		{
			tmpwidth = ui.CalcWidth((Main.UserInfo.totalSPspent * Globals.I.skillResetPrice).ToString(), gui.fontDNC57, 16);
			bool flag3 = Main.UserInfo.totalSPspent * Globals.I.skillResetPrice <= (int)Main.UserInfo.GP;
			bool flag4 = Main.UserInfo.totalSPspent * Globals.I.skillResetPriceCR <= (int)Main.UserInfo.CR;
			ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
			ui.TextField(new Rect(0f, 0f, 370f, 100f), Language.TextResetSkills, 16, "#c0c0c0", TextAnchor.UpperCenter);
			Rect rect3 = new Rect(110f, 40f, 80f, 30f);
			ui.CompositeTextClean(ref rect3, Language.ResetSkillYouGet, 16, "#c0c0c0");
			ui.CompositeTextClean(ref rect3, Main.UserInfo.totalSPspent + " SP", 16, "#00aeff");
			ui.CompositeTextClean(ref rect3, Main.UserInfo.skillResetGPRefund + " GP", 16, "#ffa200");
			ui.TextField(new Rect(125f, 60f, 120f, 30f), Language.ResetSkillsFor, 16, "#717171");
			unlock = ui.Button(new Vector2(80f, 80f), gui.server_window[14], gui.server_window[15], gui.server_window[16], string.Empty, 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
			ui.TextField(new Rect(63f, 80f, 120f, 30f), Main.UserInfo.totalSPspent * Globals.I.skillResetPrice, 16, (!flag3) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleCenter);
			ui.Picture(new Vector2(80f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.gldIcon.height) / 2 + 1), gui.gldIcon);
			ui.TextField(new Rect(155f, 80f, 50f, 30f), Language.Or, 16, "#717171", TextAnchor.MiddleCenter);
			unlock2 = ui.Button(new Vector2(200f, 80f), gui.server_window[14], gui.server_window[15], gui.server_window[16], string.Empty, 16, "#ffffff", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
			ui.TextField(new Rect(175f, 80f, 120f, 30f), Main.UserInfo.totalSPspent * Globals.I.skillResetPriceCR, 16, (!flag4) ? "#ff0000" : "#ffffff", TextAnchor.MiddleCenter);
			ui.Picture(new Vector2(210f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.crIcon.height) / 2), gui.crIcon);
			if (unlock2.Clicked && !byUniquieToShow.alreadyClicked)
			{
				if (flag4)
				{
					byUniquieToShow.alreadyClicked = true;
					Main.AddDatabaseRequest<ResetSkills>(new object[1] { 2 });
					carrierGUI.ResetAllSkills();
					byUniquieToShow.Hide(null, 0.15f, 0f);
					if (byUniquieToShow.closeMethod != string.Empty)
					{
						CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
					}
					lockButton = -1;
				}
				else
				{
					byUniquieToShow.Hide(null, 0.15f, 0f);
					EventFactory.Call("ShowBankGUI");
				}
			}
			if (unlock.Clicked && !byUniquieToShow.alreadyClicked)
			{
				if (flag3)
				{
					byUniquieToShow.alreadyClicked = true;
					Main.AddDatabaseRequest<ResetSkills>(new object[0]);
					carrierGUI.ResetAllSkills();
					byUniquieToShow.Hide(null, 0.15f, 0f);
					if (byUniquieToShow.closeMethod != string.Empty)
					{
						CW.Port.Invokes.Invoke(this, byUniquieToShow.closeMethod, 0f);
					}
					lockButton = -1;
				}
				else
				{
					byUniquieToShow.Hide(null, 0.15f, 0f);
					EventFactory.Call("ShowBankGUI");
				}
			}
			ui.TextField(new Rect(0f, 115f, 370f, 30f), Language.ResetSkillAttention, 16, "#717171", TextAnchor.MiddleCenter);
			ui.EndGroup();
		}
		else if (byUniquieToShow.popupState == PopupState.buySP)
		{
			BuySP(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.dailyBonus)
		{
			DailyBonus(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.XPBonus)
		{
			XPBonus(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.PersonalDiscount)
		{
			PersonalDiscount(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyNickCnage)
		{
			BuyNicknameChange(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyNickColorCnage)
		{
			BuyNickColorChange(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyBox)
		{
			BuyBoxfunc(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.createClan)
		{
			CreateClan(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.extendClan)
		{
			ExtendClan(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.discardAllRequest)
		{
			DiscardAllRequest(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.leaveClan)
		{
			LeaveClan(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.dismissWarrior)
		{
			DismissWarrior(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.fillUpClanBalance)
		{
			FillUpClanBalance(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.clanError)
		{
			ClanError(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.unlockClanSkill)
		{
			UnlockClanSkill(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.quickGame)
		{
			QuickGame(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.StandaloneLogin)
		{
			StandaloneLogin(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.StandaloneQuit)
		{
			StandaloneQuit(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.auth)
		{
			Auth(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.halloffamepopup)
		{
			HOFPopup(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.leagueWinner)
		{
			LeagueWinnerPopup(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyAttempt)
		{
			BuyAttempt(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.updateContracts)
		{
			PerformContracts(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.skipContract)
		{
			SkipContract(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.editClanInfo)
		{
			EditClanInfo(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.setClanRole)
		{
			SetClanRole(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.editClanMessage)
		{
			EditClanMessage(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.favorite)
		{
			Favorite(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.leagueLoading)
		{
			LeagueLoading(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.leagueNotification)
		{
			LeagueNotification(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.repairAllWeapon)
		{
			RepairAllWeapon(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyMasteringMetaLevel)
		{
			BuyMasteringMetaLevel(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyMasteringMod)
		{
			BuyMasteringMod(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.purchaseCamouflage)
		{
			PurchaseCamouflage(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.precentageWeaponsProgress || byUniquieToShow.popupState == PopupState.precentageMapsProgress)
		{
			DownloadedPrecentage(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.buyMp)
		{
			BuyMp(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.SeasonAward)
		{
			SeasonAwardPopup(byUniquieToShow);
		}
		else if (byUniquieToShow.popupState == PopupState.WonHopsKey)
		{
			WonHopsKeyPopup(byUniquieToShow);
		}
		ui.EndGroup();
	}

	private void WonHopsKeyPopup(Popup popup)
	{
		ui.TextField(new Rect(35f, 48f, 380f, gui.weapon_info.height), popup.desc, 16, "#c1c1c1");
		Texture2D texture2D = gui.settings_window[0];
		Texture2D over = gui.settings_window[1];
		Rect rect = new Rect(68f, 93f, texture2D.width, texture2D.height);
		ui.TextField(rect, Main.UserInfo.HopsRoulettePrizeKey, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		if (ui.Button(new Vector2(rect.x, rect.y), texture2D, over, null, string.Empty).Clicked)
		{
			TextEditor textEditor = new TextEditor();
			textEditor.content = new UiContent(Main.UserInfo.HopsRoulettePrizeKey);
			TextEditor textEditor2 = textEditor;
			textEditor2.SelectAll();
			textEditor2.Copy();
		}
		ui.TextField(new Rect(217f, 128f, base.rect.width, 20f), Language.SettingsHopsBonusHint, 12, "#00FF00", TextAnchor.MiddleCenter);
		if (ui.Button(new Vector2(120f, 148f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.HopsActivationInstruction, 14).Clicked)
		{
			Godot.OS.ShellOpen(CVars.HopsActivationInstructionUrl);
		}
	}

	private void ExitGame()
	{
		Main.ExitGame();
	}

	private async CW.Port.Routine DownloadAward(string url)
	{
		CW.Port.WebRequest www = new CW.Port.WebRequest(url);
		await www;
		_award = www.texture;
		_awardLoaded = true;
	}

	private void LeagueWinnerPopup(Popup popup)
	{
		if (_lwpInfo == null)
		{
			_lwpInfo = new LWPInfo(popup.args[0]);
		}
		if (!_awardLoaded && !string.IsNullOrEmpty((string)_lwpInfo.url))
		{
			CW.Port.Routine.Start(this, DownloadAward((string)_lwpInfo.url));
		}
		if (_award != null)
		{
			LWPPos.medal = _award;
		}
		ui.GuiBeginGroup(new Rect(0f, 47f, 421f, 145f));
		LWPPos.DrawTexture(ref LWPPos.BackgroundRect, LWPPos.background);
		LWPPos.DrawTexture(ref LWPPos.MedalRect, LWPPos.medal);
		LeagueHelpers.DrawRank(LWPPos.RankRect.x, LWPPos.RankRect.y, (int)_lwpInfo.lp, 1f, skipLeagueAlpha: true);
		ui.Label(LWPPos.LabelRects[0], _lwpInfo.season.ToString().ToUpper(), LWPPos.StyleKorataki);
		ui.Label(LWPPos.LabelRects[1], string.Concat(_lwpInfo.place, " ", Language.LeaguePlace.ToUpper()), LWPPos.StyleKorataki);
		ui.Label(LWPPos.LabelRects[2], Language.LeaguePopupYourResults, LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[3], Language.LeaguePopupYourRewards, LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[4], _lwpInfo.place.ToString(), LWPPos.StyleDYNCWhite);
		ui.Label(LWPPos.LabelRects[5], _lwpInfo.lp.ToString(), LWPPos.StyleDYNCWhite);
		ui.Label(LWPPos.LabelRects[6], _lwpInfo.wins.ToString(), LWPPos.StyleDYNCWhite);
		ui.Label(LWPPos.LabelRects[7], _lwpInfo.loss.ToString(), LWPPos.StyleDYNCWhite);
		ui.Label(LWPPos.LabelRects[8], _lwpInfo.leav.ToString(), LWPPos.StyleDYNCWhite);
		LWPPos.StyleDYNCBrown.alignment = TextAnchor.MiddleCenter;
		ui.Label(LWPPos.LabelRects[9], Language.LeagueRank.ToLower(), LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[10], Language.LeaguePlace, LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[11], "LP", LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[12], Language.LeagueRatingHeaderWins.ToLower(), LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[13], Language.LeagueRatingHeaderDefeats.ToLower(), LWPPos.StyleDYNCBrown);
		ui.Label(LWPPos.LabelRects[14], Language.LeagueRatingHeaderLeaves.ToLower(), LWPPos.StyleDYNCBrown);
		if ((int)_lwpInfo.place < 4)
		{
			ui.Label(LWPPos.LabelRects[15], "+", LWPPos.StyleDYNCWhite);
		}
		ui.Label(((int)_lwpInfo.place <= 3) ? LWPPos.LabelRects[16] : LWPPos.LabelRects[18], _lwpInfo.sum.ToString(), LWPPos.StyleDYNCGold);
		ui.DrawTexture(((int)_lwpInfo.place <= 3) ? LWPPos.LabelRects[17] : LWPPos.LabelRects[19], MainGUI.Instance.gldIcon);
		LWPPos.StyleDYNCBrown.alignment = TextAnchor.MiddleLeft;
		CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn.fontSize = 16;
		btnClick = ui.Button(new Rect(327f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.GuiEndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void HOFPopup(Popup popup)
	{
		hofPositions.DrawTexture(ref hofPositions.Background, hofPositions.TextureBackground);
		hofPositions.DrawTexture(ref hofPositions.BackgroundIcon, hofPositions.TextureBackIcon);
		hofPositions.DrawTexture(ref hofPositions.HOFGroup, hofPositions.TextureHOFGroup);
		hofPositions.DrawTexture(ref hofPositions.NominationIcon, hofPositions.TextureNominationIcon);
		hofPositions.DrawTexture(ref hofPositions.Level, hofPositions.TextureLVL);
		hofPositions.DrawTexture(ref hofPositions.Class, hofPositions.TextureClass);
		hofPositions.DrawTexture(ref hofPositions.Avatar, hofPositions.TextureAvatar);
		ui.TextField(hofPositions.Month, "Декабрь 2012".ToUpper(), 14, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
		ui.TextField(hofPositions.ClanTag, "WWS", 16, "#FFFFFF", TextAnchor.MiddleRight);
		ui.TextField(hofPositions.Nick, "Zlojopa2", 16, "#FFFFFF", TextAnchor.MiddleLeft);
		ui.TextField(hofPositions.Name, "Леонид Петренко", 14, "#808080", TextAnchor.MiddleCenter);
		ui.TextField(hofPositions.Nomination, "Лучший по K/D".ToUpper(), 16, "#3eb4ff", TextAnchor.MiddleCenter);
		ui.TextField(hofPositions.Value, "5.14", 16, "#FFFFFF", TextAnchor.MiddleCenter);
		if (ui.Button(new Vector2(hofPositions.HOFButton.x, hofPositions.HOFButton.y), hofPositions.TextureButtonIdle, hofPositions.TextureButtonOver, hofPositions.TextureButtonOver, "ЗАЛ СЛАВЫ", 16, "#FFFFFF").Clicked)
		{
			popup.Hide(null, 0.15f, 0f);
			EventFactory.Call("ShowHallOfFameGUI");
		}
		if (ui.Button(new Vector2(hofPositions.OKButton.x, hofPositions.OKButton.y), hofPositions.TextureButtonIdle, hofPositions.TextureButtonOver, hofPositions.TextureButtonOver, "OK", 16, "#FFFFFF").Clicked)
		{
			popup.Hide(null, 0.15f, 0f);
		}
	}

	private void StandaloneLogin(Popup popup)
	{
		// port: the launcher (CW.Port.Launcher) has its own login screen and drives this popup's login instead of drawing it
		if (CW.Port.Launcher.Instance is { } launcher)
		{
			launcher.OnLoginPopup(this);
			return;
		}
		MainGUI.Instance.textMaxSize = 100;
		Rect dialogRect = new Rect(50f, 40f, 355f, 155f);
		ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 42f, 200f, 25f), Language.StandaloneMailTextFieldCaption.ToLower(), 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.Picture(new Vector2(dialogRect.xMin + dialogRect.width / 2f - 100f, 62f), serverGUI.servername_field);
		Main.StandaloneMail = ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 62f, 200f, 25f), Main.StandaloneMail, 16, "#FFFFFF", TextAnchor.UpperCenter, editable: true, selectable: true);
		ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 92f, 200f, 25f), Language.StandalonePassTextFieldCaption, 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.Picture(new Vector2(dialogRect.xMin + dialogRect.width / 2f - 100f, 112f), serverGUI.servername_field);
		ShowHidePassButton();
		Main.SavePass = ui.GuiToggle(new Rect(335f, 113f, 26f, 22f), Main.SavePass, string.Empty, CWGUI.p.smallCheckBox);
		ui.TextField(new Rect(355f, 109f, 50f, 22f), Language.SavePassword, 10, "#FFFFFF", TextAnchor.UpperCenter);
		PassField(dialogRect);
		LanguageSwitcher(dialogRect);
		if (CW.Dev.DevFlags.ShowRealm) RealmSwitcher(dialogRect);   // dev check only: the game never shows it
		StandaloneLoginState = ui.Button(new Vector2(dialogRect.width / 2f + 48f, dialogRect.height - 10f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.StandaloneSignIn, 16);
		if (StandaloneLoginState.Clicked)
		{
			SendStandaloneLogin();
		}
		StandaloneLoginState = ui.Button(new Vector2(dialogRect.width / 2f - 48f, dialogRect.height - 10f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.StandaloneSignUp, 16);
		if (StandaloneLoginState.Clicked)
		{
			Godot.OS.ShellOpen(CVars.StandaloneRegistartionUrl);
		}
		if (_loginFailed)
		{
			OnLoginFailed(dialogRect);
		}
	}

	/// the Sign In button's action (moved out of StandaloneLogin unchanged); the launcher calls it too, with callbacks for
	/// the result (onFail gets StandaloneLoginRequest.Failresult and TimeLeft). Returns false while a login can't be sent.
	internal bool SendStandaloneLogin(Action onOk = null, Action<int, int> onFail = null)
	{
		if (!_canSendLogin || (_sendLoginCoolDownTimer.IsStarted && !(_sendLoginCoolDownTimer.Time > 2f)))
		{
			return false;
		}
		_sendLoginCoolDownTimer.Start();
		_canSendLogin = false;
		Login login = SingletoneComponent<Main>.Instance.GetComponentInChildren<Login>();
		if (!_useHashedPass || !Main.PassHashed)
		{
			Main.StandalonePass = _pass;
			Main.PassHashed = false;
		}
		Main.AddDatabaseRequestCallBack<StandaloneLoginRequest>(() =>
		{
			Main.StandalonePass = string.Empty;
			login.SuccessAction();
			Main.StandaloneLogined = true;
			_loginFailed = false;
			EventFactory.Call("HidePopup", new Popup(WindowsID.Invite, Language.StandaloneLoginCaption, string.Empty, PopupState.StandaloneLogin, isError: false, Closable: true, "ExitGame", string.Empty));
			EventFactory.Call("StartSplash");
			onOk?.Invoke();
		}, () =>
		{
			login.FailedAction();
			_canSendLogin = true;
			_loginFailed = true;
			_attemptCooldown.Start();
			StandaloneLoginRequest req = SingletoneComponent<Main>.Instance.GetComponentInChildren<StandaloneLoginRequest>();
			onFail?.Invoke(req?.Failresult ?? 0, req?.TimeLeft ?? 0);
		}, new object[2]
		{
			Main.StandaloneMail,
			Main.StandalonePass
		});
		return true;
	}

	/// launcher: the credentials typed on its login screen. An empty password uses the saved (server-hashed) one when the
	/// account has one, like the popup's pre-filled password field.
	internal void SetLauncherCredentials(string mail, string pass)
	{
		Main.StandaloneMail = mail;
		if (!string.IsNullOrEmpty(pass) || !Main.PassHashed)
		{
			_pass = pass ?? string.Empty;
			_useHashedPass = false;
		}
		else
		{
			_useHashedPass = true;
		}
	}

	private void OnLoginFailed(Rect dialogRect)
	{
		StandaloneLoginRequest componentInChildren = SingletoneComponent<Main>.Instance.GetComponentInChildren<StandaloneLoginRequest>();
		int failresult = componentInChildren.Failresult;
		int timeLeft = componentInChildren.TimeLeft;
		string text;
		switch (failresult)
		{
		case 1006:
		{
			int num = (int)Godot.Mathf.Clamp((float)timeLeft - _attemptCooldown.Time, 0f, timeLeft);
			_canSendLogin = num == 0;
			text = ((!_canSendLogin) ? (Language.LoginAttemptsExceeded + num + " " + Language.Seconds) : string.Empty);
			break;
		}
		case 1007:
			text = Language.RetypePassword;
			break;
		case 1001:
			text = Language.WrongLoginData;
			break;
		default:
			text = Language.UnknownReasonLoginFail;
			break;
		}
		ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 103f, dialogRect.height + 40f, 200f, 25f), text, 12, "#FF0000", TextAnchor.UpperCenter);
	}

	private void LanguageSwitcher(Rect dialogRect)
	{
		float num = dialogRect.width / 2f - 144f;
		float num2 = dialogRect.height - 9f;
		ui.Picture(new Vector2(num, num2), gui.SwitchLanguageSub);
		// port: three languages, the button cycles RUS -> ENG -> ESP (the sub-panel's left slot shows RUS, the right one the others)
		ELanguage currentLanguage = Language.CurrentLanguage;
		string label = currentLanguage switch { ELanguage.RU => "RUS", ELanguage.ES => "ESP", _ => "ENG" };
		if ((currentLanguage != ELanguage.RU ? ui.Button(new Vector2(num + 26f, num2 - 3f), gui.SwitchLanguageIdle, gui.SwitchLanguageOver, gui.SwitchLanguagePressed, label, 16) : ui.Button(new Vector2(num - 4f, num2 - 3f), gui.SwitchLanguageIdle, gui.SwitchLanguageOver, gui.SwitchLanguagePressed, label, 16)).Clicked)
		{
			Language.CurrentLanguage = currentLanguage switch { ELanguage.RU => ELanguage.EN, ELanguage.EN => ELanguage.ES, _ => ELanguage.RU };
		}
	}

	private void RealmSwitcher(Rect dialogRect)
	{
		float num = dialogRect.width / 2f + 148f;
		float num2 = dialogRect.height - 9f;
		ui.Picture(new Vector2(num, num2), gui.SwitchLanguageSub);
		if (((!CVars.IsVanilla) ? ui.Button(new Vector2(num + 26f, num2 - 3f), gui.SwitchLanguageIdle, gui.SwitchLanguageOver, gui.SwitchLanguagePressed, "Actual", 16) : ui.Button(new Vector2(num - 4f, num2 - 3f), gui.SwitchLanguageIdle, gui.SwitchLanguageOver, gui.SwitchLanguagePressed, "Vanilla", 16)).Clicked)
		{
			CVars.IsVanilla = !CVars.IsVanilla;
			if (CVars.IsVanilla)
			{
				Globals.I.SetVanillaBackEnd();
			}
			else
			{
				Globals.I.SetActualBackEnd();
			}
		}
	}

	private void ShowHidePassButton()
	{
		Texture2D texture2D = ((!_showPass) ? gui.PassViewOff : gui.PassViewOn);
		if (ui.Button(new Vector2(300f, 118f), texture2D, texture2D, texture2D, string.Empty).Clicked)
		{
			_showPass = !_showPass;
		}
	}

	private void PassField(Rect dialogRect)
	{
		if (Main.PassHashed && _useHashedPass)
		{
			_pass = ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 112f, 200f, 25f), "******", 16, "#FFFFFF", TextAnchor.UpperCenter, editable: true, selectable: true);
			if (!(_pass != "******"))
			{
				return;
			}
			_useHashedPass = false;
			for (int i = 0; i < _pass.Length; i++)
			{
				if (i >= "******".Length || _pass[i] != "******"[i])
				{
					_pass = _pass[i].ToString();
					break;
				}
				if (i == _pass.Length - 1)
				{
					_pass = string.Empty;
					break;
				}
			}
		}
		else if (_showPass)
		{
			_pass = ui.TextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 112f, 200f, 25f), _pass, 16, "#FFFFFF", TextAnchor.UpperCenter, editable: true, selectable: true);
		}
		else
		{
			_pass = ui.PasswordTextField(new Rect(dialogRect.xMin + dialogRect.width / 2f - 100f, 112f, 200f, 25f), _pass, 16, TextAnchor.UpperCenter);
		}
	}

	private void StandaloneQuit(Popup popup)
	{
		Rect rect = new Rect(50f, 40f, 355f, 155f);
		ui.TextField(new Rect(rect.xMin + rect.width / 2f - 100f, 90f, 200f, 25f), Language.AreYouSure, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		if (ui.Button(new Vector2(rect.xMin + rect.width / 2f - (float)(gui.server_window[14].width / 2) - 55f, rect.height - 10f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.Yes, 16).Clicked)
		{
			Main.ExitGame();
		}
		if (ui.Button(new Vector2(rect.xMin + rect.width / 2f - (float)(gui.server_window[14].width / 2) + 48f, rect.height - 10f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.No, 16).Clicked)
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.id0, Language.Exit, string.Empty, PopupState.StandaloneQuit, isError: false, Closable: true, string.Empty, string.Empty));
		}
	}

	private void SeasonAwardPopup(Popup popup)
	{
		if (_awardsDict == null)
		{
			_awardsDict = popup.args[0] as Dictionary<string, object>[];
		}
		if (_awardsDict == null)
		{
			CW.Port.Log.Error("can't get awards dict");
			popup.Hide(null);
			return;
		}
		int num = (int)popup.args[1];
		int num2 = ((!_awardsDict[num].ContainsKey("gp")) ? (-1) : ((int)_awardsDict[num]["gp"]));
		int num3 = ((!_awardsDict[num].ContainsKey("award")) ? (-1) : ((int)_awardsDict[num]["award"]));
		if (num2 < 0 || num3 < 0)
		{
			CW.Port.Log.Error("wrong award data");
			popup.Hide(null);
			return;
		}
		ui.Picture(new Vector2(20f, 95f), progressBonus);
		if (ui.Button(new Vector2(325f, 155f), gui.server_window[14], gui.server_window[15], gui.server_window[16], "OK", 15, "#FFFFFF", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab).Clicked)
		{
			if (_awardsDict.Length > 1 && num < 1)
			{
				popup.args[1] = ++num;
				EventFactory.Call("ShowPopup", popup);
			}
			else
			{
				popup.Hide(null);
			}
		}
		ui.TextField(new Rect(28f, 44f, 390f, 50f), Language.SeasonAwardDescription, 12, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		float num4 = 100f;
		ui.TextField(new Rect(num4, 101f, 50f, 50f), num2.ToString(), 22, "#ffffff", TextAnchor.MiddleRight);
		ui.Picture(new Vector2(num4 + 60f, 112f), gui.gldIcon);
		num4 += 110f;
		ui.TextField(new Rect(num4 + -5f, 98f, 50f, 50f), "+", 24, "#ffffff", TextAnchor.MiddleLeft);
		Texture2D texture2D = carrierGUI.AwardsManager.SeasonAwards[num3];
		if (texture2D != null)
		{
			ui.Picture(new Vector2(num4 + 25f, 97f), texture2D);
		}
	}

	private void Auth(Popup popup)
	{
		Rect rect = new Rect(50f, 40f, 355f, 155f);
		ui.TextField(new Rect(rect.xMin + rect.width / 2f - 100f, 60f, 200f, 25f), Language.EnterPassword, 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.Picture(new Vector2(rect.xMin + rect.width / 2f - 100f, 85f), serverGUI.servername_field);
		eNetwork.password = ui.TextField(new Rect(rect.xMin + rect.width / 2f - 100f, 85f, 200f, 25f), eNetwork.password, 16, "#FFFFFF", TextAnchor.UpperCenter, editable: true, selectable: true);
		unlock = ui.Button(new Vector2(rect.xMin + rect.width / 2f - (float)(gui.server_window[14].width / 2), rect.height - 40f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.OK, 16);
		if (unlock.Clicked && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
			Peer.JoinGame(Peer.Info);
		}
	}

	private void ActivatePromoTab(Popup popup)
	{
		if (ui.Button(new Vector2(325f, 155f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.OK, 15, "#FFFFFF", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab).Clicked)
		{
			popup.Hide(null);
		}
		if (!promoAlpha.Visible)
		{
			promoPage++;
			if (promoPage == Globals.I.bonuses.Count)
			{
				promoPage = 0;
			}
			promoAlpha.Once(1.3f);
		}
		ui.Picture(new Vector2(23f, 100f), progressBonus);
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		Rect rect = new Rect(31f, 40f, 385f, 155f);
		ui.BeginGroup(rect);
		Rect rect2 = new Rect(0f, 12f, 370f, 100f);
		ui.CompositeTextClean(ref rect2, Language.PromoHello, 15, "#ffffff");
		rect2.Set(rect2.xMin - 4f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Main.UserInfo.nick, 15, Colors.RadarBlueWeb);
		rect2.Set(rect2.xMin - 3f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, "!", 15, "#ffffff", TextAnchor.UpperLeft);
		rect2.Set(rect2.xMin - 6f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Language.PromoHelloForResourse0, 15, "#c0c0c0");
		ui.TextField(new Rect(3f, 27f, 370f, 100f), Language.PromoHelloForResourse1, 15, "#c0c0c0");
		Rect rect3 = new Rect(80f, 75f, 120f, 50f);
		ui.color = Colors.alpha(ui.color, promoAlpha.visibility * visibility);
		Vector2 pos = new Vector2(205f, 75f);
		int num = 0;
		if (Globals.I.bonuses[promoPage].type == PromoBonusType.cr)
		{
			ui.TextField(rect3, Globals.I.bonuses[promoPage].amount, 16, "#ffffff_Micra", TextAnchor.UpperRight);
			ui.Picture(pos, gui.crIcon);
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.gp)
		{
			ui.TextField(rect3, Globals.I.bonuses[promoPage].amount, 16, "#ffffff_Micra", TextAnchor.UpperRight);
			ui.Picture(pos, gui.gldIcon);
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.sp)
		{
			ui.TextField(rect3, Globals.I.bonuses[promoPage].amount, 16, "#ffffff_Micra", TextAnchor.UpperRight);
			ui.Picture(pos, gui.spIcon_med);
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.bg)
		{
			ui.TextField(rect3, Language.HundredsOfOil, 16, "#ffffff_Micra", TextAnchor.UpperRight);
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.weapon_buy)
		{
			if (gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width > 190)
			{
				num = gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width - 190;
			}
			ui.TextField(new Rect(200 + num, 70f, 120f, 30f), "PREMIUM", 13, "#fac321");
			ui.Picture(new Vector2(190 + num - gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width, 65f), gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex]);
			ui.TextField(new Rect(200 + num, 83f, 150f, 30f), Main.UserInfo.weaponsStates[Globals.I.bonuses[promoPage].weapindex].CurrentWeapon.Name, 13, "#dfdfdf");
			Rect rect4 = new Rect(200 + num, 95f, 100f, 50f);
			ui.CompositeTextClean(ref rect4, Language.TheTerm + Language.Forever, 13, "#727272", TextAnchor.UpperLeft);
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.weapon_rent)
		{
			if (gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width > 190)
			{
				num = gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width - 190;
			}
			ui.TextField(new Rect(200 + num, 70f, 120f, 30f), "PREMIUM", 13, "#fac321");
			ui.Picture(new Vector2(190 + num - gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex].width, 65f), gui.weapon_unlocked[Globals.I.bonuses[promoPage].weapindex]);
			ui.TextField(new Rect(200 + num, 83f, 150f, 30f), Main.UserInfo.weaponsStates[Globals.I.bonuses[promoPage].weapindex].CurrentWeapon.Name, 13, "#dfdfdf");
			Rect rect5 = new Rect(200 + num, 95f, 100f, 50f);
			ui.CompositeTextClean(ref rect5, Language.TheTerm, 13, "#727272", TextAnchor.UpperLeft);
			ui.CompositeTextClean(ref rect5, Globals.I.bonuses[promoPage].rent_days.ToString(), 13, "#dfdfdf", TextAnchor.UpperLeft);
			if (Globals.I.bonuses[promoPage].rent_days == 1)
			{
				ui.CompositeTextClean(ref rect5, Language.Day, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
			else if (Globals.I.bonuses[promoPage].rent_days == 2)
			{
				ui.CompositeTextClean(ref rect5, Language.Days_dnya, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
			else
			{
				ui.CompositeTextClean(ref rect5, Language.Days_dney, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
		}
		else if (Globals.I.bonuses[promoPage].type == PromoBonusType.skill_rent)
		{
			ui.TextField(new Rect(170f, 67f, 120f, 30f), "PREMIUM", 13, "#fac321");
			ui.Picture(new Vector2(110f, 65f), CarrierGUI.I.Class_skills[Globals.I.bonuses[promoPage].SkillIndex]);
			ui.TextField(new Rect(170f, 80f, 150f, 30f), Main.UserInfo.skillsInfos[Globals.I.bonuses[promoPage].SkillIndex].name, 13, "#dfdfdf");
			Rect rect6 = new Rect(170f, 92f, 100f, 50f);
			ui.CompositeTextClean(ref rect6, Language.TheTerm, 13, "#727272", TextAnchor.UpperLeft);
			ui.CompositeTextClean(ref rect6, Globals.I.bonuses[promoPage].rent_days.ToString(), 13, "#dfdfdf", TextAnchor.UpperLeft);
			if (Globals.I.bonuses[promoPage].rent_days == 1)
			{
				ui.CompositeTextClean(ref rect6, Language.Day, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
			else if (Globals.I.bonuses[promoPage].rent_days == 2)
			{
				ui.CompositeTextClean(ref rect6, Language.Days_dnya, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
			else
			{
				ui.CompositeTextClean(ref rect6, Language.Days_dney, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
		}
		ui.EndGroup();
	}

	private void DailyBonus(Popup popup)
	{
		if (!Main.UserInfo.dailyBonus.IsWin() || gui.weapon_unlocked.Length <= Main.UserInfo.dailyBonus.WeaponID)
		{
			popup.Hide(null, 0f);
			return;
		}
		showingDaliyBonus = true;
		int num = 0;
		ui.Picture(new Vector2(23f, 100f), progressBonus);
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		Rect rect = new Rect(31f, 40f, 385f, 155f);
		ui.BeginGroup(rect);
		Rect rect2 = new Rect(0f, 12f, 370f, 100f);
		ui.CompositeTextClean(ref rect2, Language.PromoHello, 15, "#ffffff");
		rect2.Set(rect2.xMin - 4f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Main.UserInfo.nick, 15, Colors.RadarBlueWeb);
		rect2.Set(rect2.xMin - 3f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, "!", 15, "#ffffff", TextAnchor.UpperLeft);
		rect2.Set(rect2.xMin - 6f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Language.PromoHelloForResourse0, 15, "#c0c0c0");
		ui.TextField(new Rect(3f, 27f, 370f, 100f), Language.PromoHelloForResourse1, 15, "#c0c0c0");
		if (Main.UserInfo.dailyBonus.BonusIsWeapon())
		{
			if (gui.weapon_unlocked[Main.UserInfo.dailyBonus.WeaponID].width > 190)
			{
				num = gui.weapon_unlocked[Main.UserInfo.dailyBonus.WeaponID].width - 190;
			}
			ui.TextField(new Rect(200 + num, 60f, 120f, 30f), "PREMIUM", 13, "#fac321");
			ui.Picture(new Vector2(190 + num - gui.weapon_unlocked[Main.UserInfo.dailyBonus.WeaponID].width, 55f), gui.weapon_unlocked[Main.UserInfo.dailyBonus.WeaponID]);
			ui.TextField(new Rect(200 + num, 73f, 150f, 30f), Main.UserInfo.weaponsStates[Main.UserInfo.dailyBonus.WeaponID].CurrentWeapon.Name, 13, "#dfdfdf");
			Rect rect3 = new Rect(200 + num, 85f, 100f, 50f);
			ui.CompositeTextClean(ref rect3, Language.TheTerm, 13, "#727272", TextAnchor.UpperLeft);
			if (Main.UserInfo.dailyBonus.IsPermanentWeapon)
			{
				ui.CompositeTextClean(ref rect3, Language.Forever, 13, "#dfdfdf", TextAnchor.UpperLeft);
			}
			else
			{
				ui.CompositeTextClean(ref rect3, Main.UserInfo.dailyBonus.iRentDays.ToString(), 13, "#dfdfdf", TextAnchor.UpperLeft);
				if (Main.UserInfo.dailyBonus.iRentDays == 1)
				{
					ui.CompositeTextClean(ref rect3, Language.Day, 13, "#dfdfdf", TextAnchor.UpperLeft);
				}
				else if (Main.UserInfo.dailyBonus.iRentDays == 2)
				{
					ui.CompositeTextClean(ref rect3, Language.Days_dnya, 13, "#dfdfdf", TextAnchor.UpperLeft);
				}
				else
				{
					ui.CompositeTextClean(ref rect3, Language.Days_dney, 13, "#dfdfdf", TextAnchor.UpperLeft);
				}
			}
		}
		else
		{
			Rect rect4 = new Rect(80f, 75f, 120f, 50f);
			Vector2 pos = new Vector2(205f, 75f);
			if (Main.UserInfo.dailyBonus.CR > 0)
			{
				ui.TextField(rect4, Main.UserInfo.dailyBonus.CR, 16, "#ffffff_Micra", TextAnchor.UpperRight);
				ui.Picture(pos, gui.crIcon);
			}
			else if (Main.UserInfo.dailyBonus.GP > 0)
			{
				ui.TextField(rect4, Main.UserInfo.dailyBonus.GP, 16, "#ffffff_Micra", TextAnchor.UpperRight);
				ui.Picture(pos, gui.gldIcon);
			}
			else if (Main.UserInfo.dailyBonus.SP > 0)
			{
				ui.TextField(rect4, Main.UserInfo.dailyBonus.SP, 16, "#ffffff_Micra", TextAnchor.UpperRight);
				ui.Picture(pos, gui.spIcon_med);
			}
		}
		ui.TextField(new Rect(3f, rect.height - 41f, rect.width - 90f, 50f), Language.WellcomeToCWandGetBonus, 13, "#c0c0c0");
		ui.TextField(new Rect(3f, rect.height - 41f + 13f, rect.width - 90f, 50f), Language.CRGPSPEveryDay, 13, "#c0c0c0");
		unlock = ui.Button(new Vector2(rect.width - 90f, rect.height - 40f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.OK, 16, "#ffffff", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
		if (unlock.Clicked)
		{
			showingDaliyBonus = false;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
			Main.UserInfo.dailyBonus.Clear();
		}
		ui.EndGroup();
	}

	private void XPBonus(Popup popup)
	{
		ui.Picture(new Vector2(23f, 100f), progressBonus);
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		Rect rect = new Rect(31f, 40f, 385f, 155f);
		ui.BeginGroup(rect);
		Rect rect2 = new Rect(0f, 12f, 370f, 100f);
		ui.CompositeTextClean(ref rect2, Language.PromoHello, 15, "#ffffff");
		rect2.Set(rect2.xMin - 4f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Main.UserInfo.nick, 15, Colors.RadarBlueWeb);
		rect2.Set(rect2.xMin - 3f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, "!", 15, "#ffffff", TextAnchor.UpperLeft);
		rect2.Set(rect2.xMin - 6f, rect2.yMin, rect2.width, rect2.height);
		ui.CompositeTextClean(ref rect2, Language.PromoHelloForResourse0, 15, "#c0c0c0");
		ui.TextField(new Rect(3f, 27f, 370f, 100f), Language.PromoHelloForResourse1, 15, "#c0c0c0");
		ui.TextField(new Rect(200f, 65f, 120f, 30f), "PREMIUM", 13, "#fac321");
		ui.Picture(new Vector2(200 - carrierGUI.Class_skills[140].width, 63f), carrierGUI.Class_skills[140]);
		ui.TextField(new Rect(200f, 78f, 150f, 30f), Main.UserInfo.skillsInfos[140].name, 13, "#dfdfdf");
		Rect rect3 = new Rect(200f, 90f, 100f, 50f);
		ui.CompositeTextClean(ref rect3, Language.TheTerm, 13, "#727272", TextAnchor.UpperLeft);
		ui.CompositeTextClean(ref rect3, Language.tventyMinutes, 13, "#dfdfdf", TextAnchor.UpperLeft);
		unlock = ui.Button(new Vector2(rect.width - 90f, rect.height - 40f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.OK, 16, "#ffffff", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
		if (unlock.Clicked)
		{
			showingDaliyBonus = false;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private void PersonalDiscount(Popup popup)
	{
		ui.Picture(new Vector2(23f, 95f), discount_stripe);
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		Rect rect = new Rect(31f, 40f, 385f, 155f);
		ui.BeginGroup(rect);
		ui.TextField(new Rect(3f, 20f, 370f, 100f), Language.PromoHelloForResourse2, 15, "#c0c0c0");
		int num = ((Main.UserInfo.discount_id < Main.UserInfo.weaponsStates.Length && Main.UserInfo.discount_id >= 0) ? Main.UserInfo.discount_id : 0);
		ui.TextField(new Rect(4f, 67f, 150f, 60f), Language.discount, 26, "#fda100", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(95f, 66f, 150f, 50f), Main.UserInfo.discount + "%", 45, "#fda100", TextAnchor.MiddleLeft);
		ui.TextField(new Rect(4f, 53f, 220f, 30f), Main.UserInfo.weaponsStates[num].CurrentWeapon.Name, 13, "#dfdfdf");
		ui.Picture(new Vector2(150 + (115 - gui.weapon_unlocked[num].width / 2), 55f), gui.weapon_unlocked[num]);
		ui.TextField(new Rect(3f, 120f, 370f, 100f), Language.discountGreeting2, 15, "#c0c0c0");
		unlock = ui.Button(new Vector2(rect.width - 90f, rect.height - 40f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.OK, 16, "#ffffff", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
		if (unlock.Clicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private void BuyNicknameChange(Popup popup)
	{
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextField(new Rect(0f, 15f, 370f, 100f), Language.SettingsBuyChangePopUp, 16, "#c0c0c0", TextAnchor.UpperCenter);
		if (Main.UserInfo.GP >= Globals.I.buyNicknameChangePrice)
		{
			unlock = ui.Button(new Vector2(140f, 80f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Globals.I.buyNicknameChangePrice + "  .", 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
			ui.Picture(new Vector2(140f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth - 8f, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.gldIcon.height) / 2), gui.gldIcon);
		}
		else
		{
			ui.TextField(new Rect(80f, 50f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(260f, 50f, 100f, 20f), Globals.I.buyNicknameChangePrice.ToString(), 15, "#fac321", TextAnchor.MiddleLeft);
			ui.Picture(new Vector2(252f + tmpwidth, 49f), gui.gldIcon);
			if (ui.Button(new Vector2(90f, 90f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
			{
				popup.Hide(null, 0f, 0f);
				EventFactory.Call("ShowBankGUI");
			}
		}
		if (unlock.Clicked && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<BuyNick>(new object[0]);
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private void BuyNickColorChange(Popup popup)
	{
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextField(new Rect(0f, 15f, 370f, 100f), Language.SettingsBuyChangeColorPopUp, 16, "#c0c0c0", TextAnchor.UpperCenter);
		if (Main.UserInfo.GP >= Globals.I.buyNickColorChangePrice)
		{
			ui.DrawTexture(new Rect(145f, 50f, 80f, 28f), ClanSystemWindow.I.Textures.clanTagBack);
			string text = ui.TextField(new Rect(145f, 50f, 80f, 28f), FixNickColorString(_nickColor), 20, "#" + _previousValidNickColor, TextAnchor.MiddleCenter, editable: true, selectable: true);
			if (text.Length <= 6)
			{
				_nickColor = text;
			}
			bool flag = _nickColor.Equals(Main.UserInfo.nickColor.Substring(1), StringComparison.OrdinalIgnoreCase);
			bool flag2 = _nickColor != string.Empty && !flag && Utility.ValidColor(_nickColor);
			if (flag2)
			{
				_previousValidNickColor = _nickColor;
			}
			if (flag2)
			{
				unlock = ui.Button(new Vector2(140f, 90f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Globals.I.buyNickColorChangePrice + "    .", 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
				ui.Picture(new Vector2(140f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth - 8f, 90 + Godot.Mathf.Abs(gui.server_window[14].height - gui.gldIcon.height) / 2), gui.gldIcon);
			}
			else
			{
				string text2 = ((!flag) ? Language.ClansUnavailable : Language.CurrentColor);
				int num = ((!flag) ? 152 : 142);
				ui.Label(new Rect(num, 90f, 100f, 20f), text2, ClanSystemWindow.I.Styles.styleGrayLabel);
			}
		}
		else
		{
			ui.TextField(new Rect(80f, 50f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(260f, 50f, 100f, 20f), Globals.I.buyNickColorChangePrice.ToString(), 15, "#fac321", TextAnchor.MiddleLeft);
			ui.Picture(new Vector2(260f + tmpwidth, 49f), gui.gldIcon);
			if (ui.Button(new Vector2(90f, 90f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
			{
				popup.Hide(null, 0f, 0f);
				EventFactory.Call("ShowBankGUI");
			}
		}
		if (unlock.Clicked && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<BuyNickColor>(new object[1] { _nickColor });
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private string FixNickColorString(string str)
	{
		Regex regex = new Regex("[^a-fA-F0-9]");
		return regex.Replace(str, string.Empty);
	}

	private void BuyBoxfunc(Popup popup)
	{
		if (BuyBox.isGP)
		{
			tmpwidth = ui.CalcWidth("0", gui.fontDNC57, 16);
		}
		else
		{
			tmpwidth = ui.CalcWidth("00", gui.fontDNC57, 16);
		}
		twidth = ui.CalcWidth(BuyBox.BoxName, gui.fontDNC57, 14);
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextField(new Rect(0f, 15f, 370f, 100f), Language.BuyBoxRequest, 16, "#c0c0c0", TextAnchor.UpperCenter);
		if ((BuyBox.isGP && Main.UserInfo.GP > BuyBox.price) || (!BuyBox.isGP && Main.UserInfo.CR > BuyBox.price))
		{
			unlock = ui.Button(new Vector2(140f, 80f), gui.server_window[14], gui.server_window[15], gui.server_window[16], BuyBox.price + "  .", 16, (!BuyBox.isGP) ? "#ffffff" : "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
			if (BuyBox.isGP)
			{
				ui.Picture(new Vector2(140f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.gldIcon.height) / 2), gui.gldIcon);
			}
			else
			{
				ui.Picture(new Vector2(143f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.crIcon.height) / 2), gui.crIcon);
			}
		}
		else
		{
			ui.TextField(new Rect(80f, 65f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(260f, 65f, 100f, 20f), BuyBox.price.ToString(), 15, (!BuyBox.isGP) ? "#ffffff" : "#fac321", TextAnchor.MiddleLeft);
			ui.Picture(new Vector2(270f + tmpwidth, 64f), (!BuyBox.isGP) ? gui.crIcon : gui.gldIcon);
			if (ui.Button(new Vector2(90f, 90f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
			{
				popup.Hide(null, 0f, 0f);
				EventFactory.Call("ShowBankGUI");
			}
		}
		ui.Picture(new Vector2(169f - twidth / 2f, 49f), gui.packages_icon[0]);
		ui.TextField(new Rect(0f, 45f, 370f, 100f), BuyBox.BoxName, 14, "#ffffff", TextAnchor.UpperCenter);
		ui.TextField(new Rect(6f, 115f, 370f, 30f), Language.BuyBoxAttention, 16, "#717171");
		if (unlock.Clicked && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<BuyBox>(new object[0]);
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private void CreateClan(Popup popup)
	{
		bool flag = false;
		int num = 0;
		int num2 = 0;
		string content = string.Empty;
		string[] array = new string[5];
		if (popup.desc == "base")
		{
			if (Globals.I.clanCRPrice > 0)
			{
				flag = true;
				num = Globals.I.clanCRPrice;
			}
			else
			{
				num2 = 1;
				num = Globals.I.clanBasePrice;
			}
			content = Language.ClansPopupCreateHint2;
		}
		if (popup.desc == "extended")
		{
			num2 = 2;
			num = Globals.I.clanExtendedPrice;
			content = Language.ClansPopupCreateHint3;
		}
		if (popup.desc == "premium")
		{
			num2 = 3;
			num = Globals.I.clanPremiumPrice;
			content = Language.ClansPopupCreateHint4;
		}
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextLabel(new Rect(0f, 10f, 370f, 25f), Language.ClansPopupCreateHint1, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 115f, 370f, 25f), Language.ClansPopupCreateHint5, 16, "#717171", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 35f, 370f, 25f), content, 16, "#717171", TextAnchor.MiddleCenter);
		if (flag && Main.UserInfo.CR >= num)
		{
			btnClick = ui.Button(new Rect(140f, 60f, 87f, 29f), Helpers.SeparateNumericString(num.ToString()), CarrierGUI.I.clanSystemWindow.Styles.styleCreateBtnWhite);
			ui.DrawTexture(new Rect(200f, 64f, 21f, 22f), gui.crIcon);
		}
		else if (Main.UserInfo.GP >= num)
		{
			btnClick = ui.Button(new Rect(140f, 60f, 87f, 29f), num.ToString(), CarrierGUI.I.clanSystemWindow.Styles.styleCreateBtn);
			ui.DrawTexture(new Rect(190f, 64f, 21f, 22f), gui.gldIcon);
		}
		else
		{
			NeedMoreGP(popup, num, flag);
		}
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			array[0] = (string)popup.args[0];
			array[1] = (string)popup.args[1];
			array[2] = (string)popup.args[2];
			array[3] = (string)popup.args[3];
			array[4] = num2.ToString();
			popup.alreadyClicked = true;
			Main.AddDatabaseRequestCallBack<CreateClan>(() =>
			{
				Main.AddDatabaseRequest<LoadProfile>(new object[0]);
				CarrierGUI.I.Hide();
				CarrierGUI.I.Clear();
			}, () =>
			{
			}, array);
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void ExtendClan(Popup popup)
	{
		int num = (int)popup.args[0];
		string desc = popup.desc;
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextLabel(new Rect(10f, 15f, 350f, 50f), Language.ClansPopupExtendHint, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		if (num >= Globals.I.clanExtendPrice)
		{
			btnClick = ui.Button(new Rect(140f, 80f, 87f, 29f), Globals.I.clanExtendPrice.ToString(), CarrierGUI.I.clanSystemWindow.Styles.styleCreateBtn);
			ui.DrawTexture(new Rect(190f, 84f, 21f, 22f), gui.gldIcon);
		}
		else
		{
			NeedMoreGP(popup, Globals.I.clanExtendPrice);
		}
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<UpgradeClan>(new object[1] { desc });
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
			popup.action();
		}
	}

	private void ClanError(Popup popup)
	{
		string text = string.Empty;
		string content = string.Empty;
		string content2 = string.Empty;
		if (popup.desc == "createFailed")
		{
			text = Language.ClansPopupCreateError1;
			content = Language.ClansPopupCreateError2;
		}
		else if (popup.desc == "byOrderFailed")
		{
			text = Language.ClansPopupRequestFailedByOrder1;
			content = Language.ClansPopupRequestFailedByOrder2;
		}
		else if (popup.desc == "byVacancyFailed")
		{
			text = Language.ClansPopupRequestFailedByVacancy1;
			content = Language.ClansPopupRequestFailedByVacancy2;
			content2 = Language.ClansPopupRequestFailedByVacancy3;
		}
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 20f, 370f, 20f), Language.ClansPopupError + " " + text, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 40f, 370f, 20f), content, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 60f, 370f, 20f), content2, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		btnClick = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void DiscardAllRequest(Popup popup)
	{
		string desc = popup.desc;
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 30f, 370f, 50f), Language.ClansPopupDiscardHint, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<DeleteAllRequest>(new object[1] { desc });
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void DismissWarrior(Popup popup)
	{
		int num = (int)popup.args[0];
		int num2 = (int)popup.args[1];
		string text = (string)popup.args[2];
		string text2 = (string)popup.args[3];
		string text3 = (string)popup.args[4];
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 10f, 370f, 20f), Language.ClansPopupDismissHint1, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 30f, 370f, 20f), Language.ClansPopupDismissHint2, 16, "#c00000", TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect(85f, 60f, CarrierGUI.I.avatar.width, CarrierGUI.I.avatar.height), CarrierGUI.I.avatar);
		ui.DrawTexture(new Rect(140f, 65f, MainGUI.Instance.rank_icon[num].width, MainGUI.Instance.rank_icon[num].height), MainGUI.Instance.rank_icon[num]);
		if (num2 != 0)
		{
			ui.DrawTexture(new Rect(165f, 60f, ClanSystemWindow.I.Textures.statsClass[num2 - 1].width, ClanSystemWindow.I.Textures.statsClass[num2 - 1].height), ClanSystemWindow.I.Textures.statsClass[num2 - 1]);
			ui.Label(new Rect(190f, 65f, 100f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		else
		{
			ui.Label(new Rect(175f, 65f, 100f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		ui.Label(new Rect(175f, 83f, 100f, 20f), text2 + " " + text3, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void LeaveClan(Popup popup)
	{
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 30f, 370f, 50f), Language.ClansPopupLeaveHint, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequestCallBack<ExitFromClan>(() =>
			{
				popup.action();
			}, () =>
			{
			}, new object[1] { popup.desc });
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void UnlockClanSkill(Popup popup)
	{
		int num = (int)popup.args[0];
		DetailClanInfo clanInfo = (DetailClanInfo)popup.args[1];
		bool flag = Main.UserInfo.ClanSkillsInfos[num].RentPrice != null;
		int num2 = 0;
		int num3 = -1;
		float num4 = 15f;
		if (flag)
		{
			num2 = Main.UserInfo.ClanSkillsInfos[num].RentPrice[0];
		}
		else
		{
			num2 = ((!Main.UserInfo.ClanSkillsInfos[num].IsPremium) ? Main.UserInfo.ClanSkillsInfos[num].PriceCR.Value : Main.UserInfo.ClanSkillsInfos[num].PriceGP.Value);
		}
		bool flag2 = CanBuy(flag, num, clanInfo);
		ui.Picture(new Vector2(24f, 130f), gui.GetComponent<HelpersGUI>().lowBar);
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.DrawTexture(new Rect((!flag) ? 160 : 130, 20f, ClanSystemWindow.I.Textures.clanSkills[0].width, ClanSystemWindow.I.Textures.clanSkills[0].height), ClanSystemWindow.I.Textures.clanSkills[num]);
		ui.DrawTexture(new Rect((!flag) ? 126 : 96, -14f, CarrierGUI.I.Class_skill_button[3].width, CarrierGUI.I.Class_skill_button[3].height), CarrierGUI.I.Class_skill_button[3]);
		if (flag)
		{
			if (rentToggle[0])
			{
				tgl_1_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[1];
			}
			else
			{
				tgl_1_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[0];
			}
			if (rentToggle[1])
			{
				tgl_2_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[1];
			}
			else
			{
				tgl_2_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[0];
			}
			if (rentToggle[2])
			{
				tgl_3_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[1];
			}
			else
			{
				tgl_3_Style.normal.background = gui.GetComponent<HelpersGUI>().checkbox[0];
			}
			if (ui.GuiToggle(new Rect(210f, 15f, 22f, 21f), rentToggle[0], string.Empty, tgl_1_Style))
			{
				rentToggle[0] = true;
				rentToggle[1] = false;
				rentToggle[2] = false;
				num2 = Main.UserInfo.ClanSkillsInfos[num].RentPrice[0];
				num3 = 0;
			}
			if (ui.GuiToggle(new Rect(210f, 35f, 22f, 21f), rentToggle[1], string.Empty, tgl_2_Style))
			{
				rentToggle[0] = false;
				rentToggle[1] = true;
				rentToggle[2] = false;
				num2 = Main.UserInfo.ClanSkillsInfos[num].RentPrice[1];
				num3 = 1;
			}
			if (ui.GuiToggle(new Rect(210f, 55f, 22f, 21f), rentToggle[2], string.Empty, tgl_3_Style))
			{
				rentToggle[0] = false;
				rentToggle[1] = false;
				rentToggle[2] = true;
				num2 = Main.UserInfo.ClanSkillsInfos[num].RentPrice[2];
				num3 = 2;
			}
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
			ClanSystemWindow.I.Styles.styleGoldLabel.fontSize = 16;
			for (int i = 0; i < 3; i++)
			{
				ui.Label(new Rect(228f, num4, 50f, 20f), Main.UserInfo.ClanSkillsInfos[num].RentTime[i].ToString("F0") + " " + Language.Days_dney, ClanSystemWindow.I.Styles.styleWhiteLabel16);
				if (Main.UserInfo.ClanSkillsInfos[num].IsPremium)
				{
					ui.Label(new Rect(280f, num4, 80f, 20f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[num].RentPrice[i].ToString("F0")), ClanSystemWindow.I.Styles.styleGoldLabel);
					ui.DrawTexture(new Rect(360f, num4 - 2f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
				}
				else
				{
					ui.Label(new Rect(275f, num4, 80f, 20f), Helpers.SeparateNumericString(Main.UserInfo.ClanSkillsInfos[num].RentPrice[i].ToString("F0")), ClanSystemWindow.I.Styles.styleWhiteLabel16);
					ui.DrawTexture(new Rect(360f, num4 - 2f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
				}
				num4 += 22f;
			}
			ClanSystemWindow.I.Styles.styleGoldLabel.fontSize = 20;
			ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		}
		ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 20;
		ui.Label(new Rect(0f, 110f, 50f, 20f), Language.Price, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 16;
		if (Main.UserInfo.ClanSkillsInfos[num].IsPremium)
		{
			Color textColor = ClanSystemWindow.I.Styles.styleGoldLabel.normal.textColor;
			ClanSystemWindow.I.Styles.styleGoldLabel.alignment = TextAnchor.MiddleLeft;
			if (!flag2)
			{
				ClanSystemWindow.I.Styles.styleGoldLabel.normal.textColor = Colors.RadarRed;
			}
			tmpStyle = ClanSystemWindow.I.Styles.styleGoldLabel;
			ui.Label(new Rect(45f, 110f, 200f, 20f), Helpers.SeparateNumericString(num2.ToString("F0")), tmpStyle);
			ClanSystemWindow.I.Styles.styleGoldLabel.alignment = TextAnchor.MiddleRight;
			if (!flag2)
			{
				ClanSystemWindow.I.Styles.styleGoldLabel.normal.textColor = textColor;
			}
			ui.DrawTexture(new Rect(45f + ui.CalcWidth(num2.ToString("F0"), MainGUI.Instance.fontDNC57, 20), 108f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		}
		else
		{
			ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 20;
			if (!flag2)
			{
				ClanSystemWindow.I.Styles.styleWhiteLabel16.normal.textColor = Colors.RadarRed;
			}
			tmpStyle = ClanSystemWindow.I.Styles.styleWhiteLabel16;
			ui.Label(new Rect(45f, 110f, 200f, 20f), Helpers.SeparateNumericString(num2.ToString("F0")), tmpStyle);
			ClanSystemWindow.I.Styles.styleWhiteLabel16.fontSize = 16;
			if (!flag2)
			{
				ClanSystemWindow.I.Styles.styleWhiteLabel16.normal.textColor = Colors.RadarWhite;
			}
			ui.DrawTexture(new Rect(55f + ui.CalcWidth(num2.ToString("F0"), MainGUI.Instance.fontDNC57, 20), 108f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
		}
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.alignment = TextAnchor.MiddleRight;
		ui.Label(new Rect(240f, 85f, 100f, 20f), (!flag) ? Language.UnlockQuestion : Language.RentSkill, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		ClanSystemWindow.I.Styles.styleGrayLabel14Left.alignment = TextAnchor.MiddleLeft;
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			object[] args = new object[2] { num, num3 };
			ClanSkills.Rent_price = num2;
			if (flag2)
			{
				Main.AddDatabaseRequestCallBack<UnlockClanSkill>(() =>
				{
					popup.action();
				}, () =>
				{
				}, args);
			}
			else
			{
				EventFactory.Call("ShowBankGUI");
			}
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
			rentToggle[0] = true;
			rentToggle[1] = false;
			rentToggle[2] = false;
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
			rentToggle[0] = true;
			rentToggle[1] = false;
			rentToggle[2] = false;
		}
	}

	private bool CanBuy(bool isRentable, int skillIndex, DetailClanInfo clanInfo)
	{
		bool result = false;
		if (!isRentable)
		{
			if (!Main.UserInfo.ClanSkillsInfos[skillIndex].IsPremium && Main.UserInfo.ClanSkillsInfos[skillIndex].PriceCR.Value <= clanInfo.clanCR)
			{
				result = true;
			}
			else if (Main.UserInfo.ClanSkillsInfos[skillIndex].IsPremium && Main.UserInfo.ClanSkillsInfos[skillIndex].PriceGP.Value <= clanInfo.clanGP)
			{
				result = true;
			}
		}
		else
		{
			for (int i = 0; i < 3; i++)
			{
				if (Main.UserInfo.ClanSkillsInfos[skillIndex].IsPremium && Main.UserInfo.ClanSkillsInfos[skillIndex].RentPrice[i] <= clanInfo.clanGP && rentToggle[i])
				{
					result = true;
				}
				else if (!Main.UserInfo.ClanSkillsInfos[skillIndex].IsPremium && Main.UserInfo.ClanSkillsInfos[skillIndex].RentPrice[i] <= clanInfo.clanCR && rentToggle[i])
				{
					result = true;
				}
			}
		}
		return result;
	}

	private void FillUpClanBalance(Popup popup)
	{
		ui.BeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 0f, 370f, 50f), Language.ClansPopupBalanceHint, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 117f, 300f, 20f), Language.ClansMinimalTransaction + " 100 000 CR, 200 GP", 13, "#c0c0c0", TextAnchor.MiddleLeft);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleRight;
		ui.Label(new Rect(0f, 60f, 70f, 20f), Helpers.SeparateNumericString((Main.UserInfo.CR.Value - ClanSystemWindow.I.crToClan).ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.Label(new Rect(0f, 86f, 70f, 20f), Helpers.SeparateNumericString((Main.UserInfo.GP.Value - ClanSystemWindow.I.gpToClan).ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ClanSystemWindow.I.Styles.styleWhiteLabel16.alignment = TextAnchor.MiddleLeft;
		ui.DrawTexture(new Rect(70f, 59f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
		ui.Label(new Rect(292f, 60f, 70f, 20f), Helpers.SeparateNumericString(ClanSystemWindow.I.crToClan.ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(291f + ui.CalcWidth(ClanSystemWindow.I.crToClan.ToString(), MainGUI.Instance.fontDNC57, 16), 59f, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
		ClanSystemWindow.I.crToClan = (int)ui.FloatSlider(new Vector2(100f, 65f), ClanSystemWindow.I.crToClan, 0f, Main.UserInfo.CR.Value);
		if (ClanSystemWindow.I.crToClan > Main.UserInfo.CR.Value)
		{
			ClanSystemWindow.I.crToClan = Main.UserInfo.CR.Value;
		}
		ui.DrawTexture(new Rect(71f, 85f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.Label(new Rect(292f, 86f, 70f, 20f), Helpers.SeparateNumericString(ClanSystemWindow.I.gpToClan.ToString()), ClanSystemWindow.I.Styles.styleWhiteLabel16);
		ui.DrawTexture(new Rect(292f + ui.CalcWidth(ClanSystemWindow.I.gpToClan.ToString(), MainGUI.Instance.fontDNC57, 16), 85f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ClanSystemWindow.I.gpToClan = (int)ui.FloatSlider(new Vector2(100f, 90f), ClanSystemWindow.I.gpToClan, 0f, Main.UserInfo.GP.Value);
		if (ClanSystemWindow.I.gpToClan > Main.UserInfo.GP.Value)
		{
			ClanSystemWindow.I.gpToClan = Main.UserInfo.GP.Value;
		}
		if ((ClanSystemWindow.I.gpToClan < 200 || (ClanSystemWindow.I.crToClan != 0 && ClanSystemWindow.I.crToClan < 100000)) && (ClanSystemWindow.I.crToClan < 100000 || (ClanSystemWindow.I.gpToClan != 0 && ClanSystemWindow.I.gpToClan < 200)))
		{
			UiState.enabled = false;
		}
		btnClick = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		UiState.enabled = true;
		ui.EndGroup();
		if (!btnClick || popup.alreadyClicked)
		{
			return;
		}
		popup.alreadyClicked = true;
		Main.AddDatabaseRequestCallBack<FillUpClanBalance>(args: new string[2]
		{
			ClanSystemWindow.I.crToClan.ToString(),
			ClanSystemWindow.I.gpToClan.ToString()
		}, success: () =>
		{
			popup.action();
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}, fail: () =>
		{
		});
		popup.Hide(null, 0.15f, 0f);
	}

	private void NeedMoreGP(Popup popup, int price, bool isCR = false)
	{
		tmpwidth = ui.CalcWidth(price.ToString(), gui.fontDNC57, 18);
		ui.TextLabel(new Rect(80f, 65f, 200f, 20f), Language.InsufficientFundsNeed, 15, "#cccccc", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(260f, 63f, 100f, 25f), Helpers.SeparateNumericString(price.ToString()), 18, (!isCR) ? "#fac321" : "#ffffff", TextAnchor.MiddleLeft);
		ui.Picture(new Vector2(260f + tmpwidth, 64f), (!isCR) ? gui.gldIcon : gui.crIcon);
		if (ui.Button(new Vector2(90f, 90f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], null, Language.FillUpBalance, 15, "#FFFFFF").Clicked)
		{
			popup.Hide(null, 0f, 0f);
			EventFactory.Call("ShowBankGUI");
		}
	}

	private void BuyAttempt(Popup popup)
	{
		string text = "<color=#fac321>" + Globals.I.RouletteInfo.AttemptCost * attemptsToBuy + "</color>";
		ui.GuiBeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.Label(new Rect(0f, 30f, 370f, 20f), Language.RoulettePopupBody, RoulettePopupStyle);
		attemptsToBuy = (int)ui.FloatSlider(new Vector2(100f, 60f), attemptsToBuy, 1f, 20f, showText: true);
		if (attemptsToBuy < 1)
		{
			attemptsToBuy = 1;
		}
		if (ui.Button(new Rect(140f, 80f, 87f, 29f), text, RoulettePopupBtnStyle) && !popup.alreadyClicked)
		{
			if (Main.UserInfo.GP >= Globals.I.RouletteInfo.AttemptCost * attemptsToBuy)
			{
				Audio.Play(MainGUI.Instance.buy_sound);
				Main.AddDatabaseRequest<BuyAttempt>(new object[1] { attemptsToBuy.ToString() });
			}
			else
			{
				RouletteGUI.I.Hide();
				EventFactory.Call("ShowBankGUI");
			}
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.DrawTexture(new Rect(188f, 84f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.GuiEndGroup();
	}

	private void PerformContracts(Popup popup)
	{
		string text = "<color=#fac321>" + Globals.I.ContractsUpdateCost + "</color>";
		string text2 = "<color=#ff0000>" + Language.CarrUpdateContractsPopupBody1 + "</color>";
		ui.GuiBeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.Label(new Rect(0f, 30f, 370f, 20f), Language.CarrUpdateContractsPopupBody0, RoulettePopupStyle);
		ui.Label(new Rect(0f, 115f, 370f, 20f), text2, RoulettePopupStyle);
		if (ui.Button(new Rect(140f, 70f, 87f, 29f), text, RoulettePopupBtnStyle) && !popup.alreadyClicked)
		{
			if (Main.UserInfo.GP >= Globals.I.ContractsUpdateCost)
			{
				Audio.Play(MainGUI.Instance.buy_sound);
				Main.AddDatabaseRequestCallBack<PerformContracts>(() =>
				{
					Main.UserInfo.GP -= Globals.I.ContractsUpdateCost;
					ContractsRoutine(Main.UserInfo.contractsInfo);
				}, () =>
				{
				}, new object[0]);
			}
			else
			{
				EventFactory.Call("ShowBankGUI");
			}
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.DrawTexture(new Rect(188f, 74f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.GuiEndGroup();
	}

	private void ContractsRoutine(ContractsState state)
	{
		if (state.CurrentEasyCount >= state.CurrentEasy.task_counter)
		{
			Main.UserInfo.contractsInfo.CurrentEasyIndex++;
			Main.UserInfo.contractsInfo.CurrentEasyCount = 0;
		}
		else
		{
			state.CurrentEasyCount = 0;
		}
		if (state.CurrentNormalCount >= state.CurrentNormal.task_counter)
		{
			Main.UserInfo.contractsInfo.CurrentNormalIndex++;
			Main.UserInfo.contractsInfo.CurrentNormalCount = 0;
		}
		else
		{
			state.CurrentNormalCount = 0;
		}
		if (state.CurrentHardCount >= state.CurrentHard.task_counter)
		{
			Main.UserInfo.contractsInfo.CurrentHardIndex++;
			Main.UserInfo.contractsInfo.CurrentHardCount = 0;
		}
		else
		{
			state.CurrentHardCount = 0;
		}
	}

	private void SkipContract(Popup popup)
	{
		int contractType = Convert.ToInt32(popup.args[0]);
		int num = Convert.ToInt32(popup.args[1]);
		int num2;
		if (contractType != 0)
		{
			num2 = ((contractType != 1) ? 25 : 5);
		}
		else
		{
			num2 = 2;
		}
		int cost = num2 * ((num <= 0) ? 1 : num);
		string text = "<color=#fac321>" + cost + "</color>";
		string text2 = "<color=#ff0000>" + Language.CarrSkipContractPopupBody1 + "</color>";
		string text3 = "<color=#ff0000>" + Language.CarrSkipContractPopupBody2 + "</color>";
		ui.GuiBeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.Label(new Rect(0f, 20f, 370f, 20f), Language.CarrSkipContractPopupBody0, RoulettePopupStyle);
		ui.Label(new Rect(0f, 95f, 370f, 20f), text2, RoulettePopupStyle);
		ui.Label(new Rect(0f, 115f, 370f, 20f), text3, RoulettePopupStyle);
		if (ui.Button(new Rect(140f, 50f, 87f, 29f), text, RoulettePopupBtnStyle) && !popup.alreadyClicked)
		{
			if (Main.UserInfo.GP >= cost)
			{
				object[] args = new object[2] { contractType, num };
				Audio.Play(MainGUI.Instance.buy_sound);
				Main.AddDatabaseRequestCallBack<SkipContract>(() =>
				{
					Main.UserInfo.GP -= cost;
					switch (contractType)
					{
					case 0:
						Main.UserInfo.contractsInfo.CurrentEasyIndex++;
						Main.UserInfo.contractsInfo.CurrentEasyCount = 0;
						break;
					case 1:
						Main.UserInfo.contractsInfo.CurrentNormalIndex++;
						Main.UserInfo.contractsInfo.CurrentNormalCount = 0;
						break;
					default:
						Main.UserInfo.contractsInfo.CurrentHardIndex++;
						Main.UserInfo.contractsInfo.CurrentHardCount = 0;
						break;
					}
				}, () =>
				{
				}, args);
			}
			else
			{
				EventFactory.Call("ShowBankGUI");
			}
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.DrawTexture(new Rect(188f, 54f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.GuiEndGroup();
	}

	private void EditClanInfo(Popup popup)
	{
		int textMaxSize = MainGUI.Instance.textMaxSize;
		if (popup.args[0].ToString() != string.Empty && _url == string.Empty)
		{
			_url = popup.args[0].ToString();
		}
		if (popup.args[1].ToString() != string.Empty && _color == string.Empty)
		{
			_color = popup.args[1].ToString();
		}
		int num = Convert.ToInt32(popup.args[2]);
		ui.BeginGroup(new Rect(22f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 2f, 303f, 20f), Language.ClansHomePage, 18, "#9d9e9f", TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect(0f, 25f, 303f, 28f), MainGUI.Instance.settings_window[0]);
		MainGUI.Instance.textMaxSize = 100;
		_url = ui.TextField(new Rect(0f, 25f, 303f, 28f), _url, 18, "#FFFFFF_D", TextAnchor.MiddleCenter, editable: true, selectable: true);
		ui.TextLabel(new Rect(215f, 80f, 90f, 20f), Language.ClansClantagColor, 18, "#9d9e9f", TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect(220f, 102f, 80f, 28f), ClanSystemWindow.I.Textures.clanTagBack);
		MainGUI.Instance.textMaxSize = 6;
		_color = ui.TextField(new Rect(220f, 102f, 80f, 28f), Helpers.HexOnly(_color), 18, "#" + _color, TextAnchor.MiddleCenter, editable: true, selectable: true);
		btnClick = ui.Button(new Rect(306f, 24f, 87f, 29f), Helpers.ColoredText(Globals.I.ClanChangeUrlCost, "#ffc929"), CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(306f, 100f, 87f, 29f), Helpers.ColoredText(Globals.I.ClanChangeTagColorCost, "#ffc929"), CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.DrawTexture(new Rect(361f, 28f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.DrawTexture(new Rect(361f, 104f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		ui.EndGroup();
		MainGUI.Instance.textMaxSize = textMaxSize;
		if (btnClick && !popup.alreadyClicked)
		{
			if (Globals.I.ClanChangeUrlCost <= num)
			{
				Main.AddDatabaseRequestCallBack<EditClanLink>(() =>
				{
				}, () =>
				{
				}, new object[3]
				{
					Main.UserInfo.userID,
					Main.UserInfo.clanID,
					_url
				});
			}
			else
			{
				EventFactory.Call("ShowBankGUI");
			}
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		if (btnClickNo && !popup.alreadyClicked)
		{
			if (Globals.I.ClanChangeTagColorCost <= num)
			{
				Main.AddDatabaseRequestCallBack<EditClanTagColor>(() =>
				{
				}, () =>
				{
				}, new object[3]
				{
					Main.UserInfo.userID,
					Main.UserInfo.clanID,
					_color
				});
			}
			else
			{
				EventFactory.Call("ShowBankGUI");
			}
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void SetClanRole(Popup popup)
	{
		bool flag = false;
		int clanAssignmentCost = Globals.I.ClanAssignmentCost;
		int num = (int)popup.args[0];
		int num2 = (int)popup.args[1];
		string text = (string)popup.args[2];
		string text2 = (string)popup.args[3];
		string text3 = (string)popup.args[4];
		int num3 = (int)popup.args[5];
		string empty = string.Empty;
		string empty2 = string.Empty;
		if (popup.desc == "leader")
		{
			empty = Language.ClansSetLeaderPopupBody;
			empty2 = Language.ClansSetLeaderPopupHint;
		}
		else if (popup.desc == "lt")
		{
			if (num3 == 4)
			{
				empty = Language.ClansDismissLtPopupBody;
				flag = true;
			}
			else
			{
				empty = Language.ClansSetLtPopupBody;
			}
			empty2 = Language.ClansSetLtPopupHint;
		}
		else
		{
			if (num3 == 2)
			{
				empty = Language.ClansDismissOfficerPopupBody;
				flag = true;
			}
			else
			{
				empty = Language.ClansSetOfficerPopupBody;
			}
			empty2 = Language.ClansSetOfficerPopupHint;
		}
		ui.BeginGroup(new Rect(0f, 47f, 410f, 145f));
		ui.TextLabel(new Rect(10f, 5f, 410f, 20f), empty, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(35f, 95f, 380f, 40f), empty2, 16, "#717171", TextAnchor.MiddleLeft);
		ui.DrawTexture(new Rect(65f, 30f, CarrierGUI.I.avatar.width, CarrierGUI.I.avatar.height), CarrierGUI.I.avatar);
		ui.DrawTexture(new Rect(120f, 35f, MainGUI.Instance.rank_icon[num].width, MainGUI.Instance.rank_icon[num].height), MainGUI.Instance.rank_icon[num]);
		if (num2 != 0)
		{
			ui.DrawTexture(new Rect(145f, 30f, ClanSystemWindow.I.Textures.statsClass[num2 - 1].width, ClanSystemWindow.I.Textures.statsClass[num2 - 1].height), ClanSystemWindow.I.Textures.statsClass[num2 - 1]);
			ui.Label(new Rect(170f, 35f, 100f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		else
		{
			ui.Label(new Rect(155f, 35f, 100f, 20f), text, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		ui.Label(new Rect(155f, 53f, 100f, 20f), text2 + " " + text3, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		btnClick = ui.Button(new Rect(280f, 35f, 87f, 29f), (!flag && !(popup.desc == "officer")) ? Helpers.ColoredText(clanAssignmentCost, "#ffc929") : Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		if (!flag && popup.desc != "officer")
		{
			ui.DrawTexture(new Rect(335f, 39f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
		}
		ui.EndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void EditClanMessage(Popup popup)
	{
		int textMaxSize = MainGUI.Instance.textMaxSize;
		MainGUI.Instance.textMaxSize = CVars.ClanMessageLength;
		Color color = ui.color;
		string text = Convert.ToString(Crypt.ResolveVariable(popup.args, string.Empty, 0));
		if (_clanMessage == null)
		{
			_clanMessage = text;
		}
		ui.GuiBeginGroup(new Rect(25f, 45f, 390f, 145f));
		ui.color = new Color(1f, 1f, 1f, 0.3f);
		ui.DrawTexture(new Rect(0f, 7f, 385f, 100f), MainGUI.Instance.black);
		ui.color = color;
		_clanMessage = ui.TextField(new Rect(3f, 7f, 385f, 100f), _clanMessage, 18, "#FFFFFF", TextAnchor.UpperLeft, editable: true, selectable: true);
		btnClick = ui.Button(new Rect(303f, 112f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		string content = Language.ClansEditMessageCharactersleft + ": " + (CVars.ClanMessageLength - _clanMessage.Length);
		ui.TextLabel(new Rect(3f, 115f, 200f, 20f), content, 16, "#FFFFFF", TextAnchor.MiddleLeft);
		MainGUI.Instance.textMaxSize = textMaxSize;
		if (btnClick && !popup.alreadyClicked)
		{
			CreepingLine.TempMessage = _clanMessage;
			if (text != _clanMessage)
			{
				popup.action();
			}
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.GuiEndGroup();
	}

	private void Favorite(Popup popup)
	{
		bool remove = popup.desc == "remove";
		bool flag = popup.desc == "1001";
		bool flag2 = popup.desc == "1002";
		if (flag || flag2)
		{
			ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
			ui.TextLabel(new Rect(0f, 5f, 370f, 100f), (!flag) ? Language.AddToFavoritesDeniedByUser : Language.AddToFavoritesLimitReached, 16, "#c0c0c0");
			btnClick = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
			if (btnClick && !popup.alreadyClicked)
			{
				popup.alreadyClicked = true;
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
			}
			ui.GuiEndGroup();
			return;
		}
		int userId = (int)popup.args[0];
		int num = (int)popup.args[1];
		int num2 = (int)popup.args[2];
		string text = (string)popup.args[3];
		string text2 = (string)popup.args[4];
		string text3 = (string)popup.args[5];
		string text4 = (string)popup.args[6];
		if (!string.IsNullOrEmpty(text))
		{
			text = Helpers.ColoredTag(text);
		}
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 0f, 370f, 20f), (!remove) ? Language.AddToFavoritesQuestion : Language.RemoveFromFavoritesQuestion, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		if (!remove)
		{
			ui.TextLabel(new Rect(0f, 80f, 370f, 20f), Language.AddToFavoritesHint, 16, "#717171", TextAnchor.MiddleCenter);
		}
		ui.DrawTexture(new Rect(85f, 25f, CarrierGUI.I.avatar.width, CarrierGUI.I.avatar.height), CarrierGUI.I.avatar);
		ui.DrawTexture(new Rect(140f, 30f, MainGUI.Instance.rank_icon[num].width, MainGUI.Instance.rank_icon[num].height), MainGUI.Instance.rank_icon[num]);
		if (num2 != 0)
		{
			Texture2D texture2D = ClanSystemWindow.I.Textures.statsClass[num2 - 1];
			ui.DrawTexture(new Rect(165f, 25f, texture2D.width, texture2D.height), texture2D);
			ui.Label(new Rect(190f, 30f, 200f, 20f), text + " " + text2, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		else
		{
			ui.Label(new Rect(175f, 30f, 200f, 20f), text + " " + text2, ClanSystemWindow.I.Styles.styleWhiteLabel16);
		}
		ui.Label(new Rect(175f, 48f, 100f, 20f), text3 + " " + text4, ClanSystemWindow.I.Styles.styleGrayLabel14Left);
		btnClick = ui.Button(new Rect(100f, 105f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(187f, 105f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		if (btnClick && !popup.alreadyClicked)
		{
			Main.AddDatabaseRequestCallBack<EditWatchlist>(() =>
			{
				if (remove)
				{
					Main.UserInfo.WatchlistUsersId.Remove(userId);
				}
				else
				{
					Main.UserInfo.WatchlistUsersId.Add(userId);
				}
			}, () =>
			{
			}, new object[2] { userId, remove });
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		if (btnClickNo && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.GuiEndGroup();
	}

	private void LeagueLoading(Popup popup)
	{
		ui.TextField(new Rect(12f, 60f, 395f, gui.weapon_info.height), popup.desc, 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.EndGroup();
		float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
		Vector2 vector = new Vector2(CW.Port.Display.width / 2 - gui.settings_window[9].width / 2, CW.Port.Display.height / 2 - gui.settings_window[9].height / 2 + 15);
		ui.RotateGUI(angle, new Vector2(vector.x + (float)(gui.settings_window[9].width / 2), vector.y + (float)(gui.settings_window[9].height / 2)));
		ui.Picture(new Vector2(vector.x, vector.y), gui.settings_window[9]);
		ui.RotateGUI(0f, Vector2.zero);
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		if (LeagueContentDownloader.I.LeagueContentLoaded && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void LeagueNotification(Popup popup)
	{
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 10f, 370f, 20f), Language.ClansRaceAttention, 16, "#ff0000", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 40f, 370f, 20f), Language.LeagueNotification1, 16, "#ffffff", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 60f, 370f, 40f), Language.LeagueNotification2, 16, "#ffffff", TextAnchor.MiddleCenter);
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.GuiEndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void DownloadedPrecentage(Popup popup)
	{
		ui.TextField(new Rect(12f, 60f, 395f, gui.weapon_info.height), popup.desc, 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.EndGroup();
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
		int num = 0;
		if (popup.popupState == PopupState.precentageWeaponsProgress)
		{
			num = ((NetworkSettingsController.Instance.WeaponsSizeDownloaded != 0) ? (100 * NetworkSettingsController.Instance.WeaponsSizeDownloaded / NetworkSettingsController.Instance.TotalWeaponsSize) : 0);
		}
		else if (popup.popupState == PopupState.precentageMapsProgress)
		{
			num = ((NetworkSettingsController.Instance.MapsSizeDownloaded != 0) ? (100 * NetworkSettingsController.Instance.MapsSizeDownloaded / NetworkSettingsController.Instance.TotalMapsSize) : 0);
		}
		ui.TextLabel(new Rect(200f, 100f, 50f, 50f), num.ToString("D") + "%");
		ui.EndGroup();
		if (popup.progressName != string.Empty)
		{
			ui.TextField(new Rect((CW.Port.Display.width - gui.settings_window[9].width) / 2 - 3, (CW.Port.Display.height - gui.settings_window[9].height) / 2 + 15, gui.settings_window[9].width, gui.settings_window[9].height), (int)((double)Loader.Progress(popup.progressName) * 100.0), 20, "#FFFFFF", TextAnchor.MiddleCenter);
		}
		ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
	}

	private void RepairAllWeapon(Popup popup)
	{
		string text = popup.args[0].ToString();
		string repairAllWeaponPopupBody = Language.RepairAllWeaponPopupBody1;
		string text2 = Language.RepairAllWeaponPopupBody2 + ": ";
		float left = ui.CalcWidth(repairAllWeaponPopupBody + text, gui.fontDNC57, 14);
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 10f, 370f, 20f), repairAllWeaponPopupBody, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 40f, 370f, 20f), text2 + Helpers.SeparateNumericString(text), 16, "#ffffff", TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect(left, 38f, gui.crIcon.width, gui.crIcon.height), gui.crIcon);
		btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		ui.GuiEndGroup();
		if (btnClick && !popup.alreadyClicked)
		{
			popup.action();
			popup.alreadyClicked = true;
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void BuyMasteringMetaLevel(Popup popup)
	{
		int num = (int)popup.args[0];
		MasteringMetaLevel masteringMetaLevel = (MasteringMetaLevel)popup.args[1];
		int num2 = ((masteringMetaLevel.Id <= 0) ? Main.UserInfo.weaponsStates[num].CurrentWeapon.wtaskPrice : masteringMetaLevel.GpToUnlock);
		bool flag = Main.UserInfo.GP >= num2;
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 40f, 370f, 20f), popup.desc, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		string text = "<color=#c0c0c0>" + Language.BankFor.ToLower() + "</color> <color=#FF9314>" + num2 + "</color>";
		Texture2D gldIcon = MainGUI.Instance.gldIcon;
		float num3 = (float)gldIcon.width + ui.CalcWidth(text, MainGUI.Instance.fontDNC57, 16);
		ui.TextLabel(new Rect(15f - num3 * 0.5f, 60f, 370f, 20f), text, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect((370f + num3) * 0.5f - (float)gldIcon.width, 58f, gldIcon.width, gldIcon.height), gldIcon);
		if (flag)
		{
			btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
			btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		}
		else
		{
			ui.TextLabel(new Rect(0f, 85f, 370f, 22f), "<color=#c0c0c0>" + Language.NotEnoughGp + "</color>", 16, "#FFFFFF", TextAnchor.MiddleCenter);
			int width = CWGUI.p.MastFillUpBalanceBtnStyle.normal.background.width;
			int height = CWGUI.p.MastFillUpBalanceBtnStyle.normal.background.height;
			if (ui.Button(new Rect((float)(370 - width) * 0.5f, 110f, width, height), Language.FillUpBalance, CWGUI.p.MastFillUpBalanceBtnStyle))
			{
				popup.Hide(null, 0f, 0f);
				EventFactory.Call("ShowBankGUI");
			}
		}
		ui.GuiEndGroup();
		if (!flag)
		{
			return;
		}
		if (btnClick && !popup.alreadyClicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.MasteringPopupMetaBuyHeader, Language.MasteringPopupMetaBuyProcess, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
			popup.alreadyClicked = true;
			Main.AddDatabaseRequestCallBack<BuyMasteringMetaLevel>(() =>
			{
				popup.action();
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
			}, () =>
			{
			}, popup.args);
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void BuyMasteringMod(Popup popup)
	{
		int key = (int)popup.args[0];
		MasteringMod masteringMod = (MasteringMod)popup.args[1];
		bool flag = Main.UserInfo.Mastering.MasteringPoints >= masteringMod.WeaponSpecificInfo[key].Mp;
		string textColor = "#FFD800";
		if (masteringMod.Type == ModType.optic)
		{
			textColor = "#00BAFF";
		}
		if (masteringMod.Type == ModType.tactical)
		{
			textColor = "#90FF00";
		}
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 5f, 370f, 20f), popup.desc, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 25f, 370f, 20f), masteringMod.FullName, 16, textColor, TextAnchor.MiddleCenter);
		ui.DrawTexture(new Rect((float)(370 - masteringMod.BigIcon.width) * 0.5f, 45f, masteringMod.BigIcon.width, masteringMod.BigIcon.height), masteringMod.BigIcon);
		string text = "<color=#c0c0c0>" + Language.BankFor.ToLower() + "</color> <color=#FF9314>" + masteringMod.WeaponSpecificInfo[key].Mp + "</color>";
		Texture2D texture2D = MainGUI.Instance.masteringTextures[6];
		float num = (float)texture2D.width + ui.CalcWidth(text, MainGUI.Instance.fontDNC57, 16);
		if (flag)
		{
			ui.TextLabel(new Rect(15f - num * 0.5f, 87f, 370f, 20f), text, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.DrawTexture(new Rect((370f + num) * 0.5f - (float)texture2D.width, 89f, texture2D.width, texture2D.height), texture2D);
			btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
			btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		}
		else
		{
			ui.TextLabel(new Rect(0f, 87f, 370f, 20f), "<color=#c0c0c0>" + Language.MasteringNotEnoughMp + "</color> ", 16, "#FFFFFF", TextAnchor.MiddleCenter);
			btnClick = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		}
		ui.GuiEndGroup();
		if (flag)
		{
			if (btnClick && !popup.alreadyClicked)
			{
				popup.alreadyClicked = true;
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.MasteringPopupModBuyHeader, Language.MasteringPopupModBuyProcess, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
				Main.AddDatabaseRequestCallBack<BuyMasteringMod>(() =>
				{
					popup.action();
					popup.Hide(null, 0.15f, 0f);
					if (popup.closeMethod != string.Empty)
					{
						CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
					}
				}, () =>
				{
				}, popup.args);
			}
			else if (btnClickNo && !popup.alreadyClicked)
			{
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
			}
		}
		else if (btnClick && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void PurchaseCamouflage(Popup popup)
	{
		CamouflageInfo cInfo = (CamouflageInfo)popup.args[0];
		Texture2D[] array = new Texture2D[3]
		{
			gui.crIcon,
			gui.gldIcon,
			gui.masteringTextures[6]
		};
		bool flag;
		string text;
		switch (cInfo.CurrencyType)
		{
		case Currency.Cr:
			flag = Main.UserInfo.CR >= cInfo.Price;
			text = Language.NotEnoughCr;
			break;
		case Currency.Gp:
			flag = Main.UserInfo.GP >= cInfo.Price;
			text = Language.NotEnoughGp;
			break;
		default:
			flag = Main.UserInfo.Mastering.MasteringPoints >= cInfo.Price;
			text = Language.MasteringNotEnoughMp;
			break;
		}
		string textColor = RarityColors.Colors[cInfo.Rarity.ToString().ToLower()].ToString();
		ui.GuiBeginGroup(new Rect(31f, 47f, 390f, 145f));
		ui.TextLabel(new Rect(0f, 5f, 370f, 20f), popup.desc, 16, "#c0c0c0", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(0f, 25f, 370f, 20f), cInfo.FullName, 16, textColor, TextAnchor.MiddleCenter);
		Texture2D texture2D = ModsStorage.Instance().GetModById(cInfo.Id)?.BigIcon;
		if ((bool)texture2D)
		{
			ui.DrawTexture(new Rect((float)(370 - texture2D.width) * 0.5f, 48f, texture2D.width, texture2D.height), texture2D);
		}
		string text2 = ((cInfo.CurrencyType != Currency.Gp) ? "<color=#FFFFFF>" : "<color=#FF9314>");
		string text3 = "<color=#c0c0c0>" + Language.BankFor.ToLower() + "</color> " + text2 + Helpers.SeparateNumericString(cInfo.Price.ToString()) + "</color>";
		if (cInfo.Available)
		{
			text3 = Language.FreeCamouflage;
		}
		Texture2D texture2D2 = array[(int)cInfo.CurrencyType];
		float num = ui.CalcWidth(text3, MainGUI.Instance.fontDNC57, 16);
		if (flag || cInfo.Available)
		{
			ui.TextLabel(new Rect((!cInfo.Available) ? (-texture2D2.width / 2) : 0, 87f, 370f, 20f), text3, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			if (!cInfo.Available)
			{
				ui.DrawTexture(new Rect((370f + num - (float)texture2D2.width) * 0.5f, (cInfo.CurrencyType != Currency.Mp) ? 85 : 89, texture2D2.width, texture2D2.height), texture2D2);
			}
			btnClick = ui.Button(new Rect(210f, 110f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
			btnClickNo = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		}
		else
		{
			ui.TextLabel(new Rect(0f, 87f, 370f, 20f), "<color=#c0c0c0>" + text + "</color> ", 16, "#FFFFFF", TextAnchor.MiddleCenter);
			btnClick = ui.Button(new Rect(297f, 110f, 87f, 29f), Language.OK, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		}
		ui.GuiEndGroup();
		if (flag || cInfo.Available)
		{
			if (btnClick && !popup.alreadyClicked)
			{
				popup.alreadyClicked = true;
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.PopupCamouflageBuyHeader, Language.PopupCamouflageBuyProcess, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
				Main.AddDatabaseRequestCallBack<PurchaseCamouflage>(() =>
				{
					popup.action();
					popup.Hide(null, 0.15f, 0f);
					if (popup.closeMethod != string.Empty)
					{
						CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
					}
					Main.UserInfo.Mastering.WearStates.Add(cInfo.Id, null);
					if (!cInfo.Available)
					{
						switch (cInfo.CurrencyType)
						{
						case Currency.Cr:
							Main.UserInfo.CR -= cInfo.Price;
							break;
						case Currency.Gp:
							Main.UserInfo.GP -= cInfo.Price;
							break;
						default:
							Main.UserInfo.Mastering.MasteringPoints -= cInfo.Price;
							break;
						}
					}
					Audio.Play(gui.buy_sound);
				}, () =>
				{
				}, new object[1] { cInfo.Id });
			}
			else if (btnClickNo && !popup.alreadyClicked)
			{
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
			}
		}
		else if (btnClick && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
	}

	private void BuySP(Popup popup)
	{
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		ui.BeginGroup(new Rect(31f, 47f, 370f, 135f));
		ui.TextField(new Rect(0f, 15f, 370f, 100f), Language.BuySPAttention, 16, "#c0c0c0", TextAnchor.UpperCenter);
		ui.TextField(new Rect(145f, 60f, 120f, 30f), Language.BuySPFor, 16, "#717171");
		unlock = ui.Button(new Vector2(140f, 80f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Globals.I.buySPPrice.ToString(), 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
		ui.Picture(new Vector2(140f + ((float)gui.server_window[14].width - tmpwidth) / 2f + tmpwidth, 80 + Godot.Mathf.Abs(gui.server_window[14].height - gui.gldIcon.height) / 2), gui.gldIcon);
		if (unlock.Clicked && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequest<BuySP>(new object[0]);
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
	}

	private void BuyMp(Popup popup)
	{
		UiState.enabled = !popup.alreadyClicked;
		ui.Picture(new Vector2(24f, 130f), gui.GetComponent<HelpersGUI>().lowBar);
		ui.BeginGroup(new Rect(31f, 47f, 390f, 135f));
		_mpToBuy = (int)ui.FloatSlider(new Vector2(100f, 40f), _mpToBuy, 1f, 100f, showText: true, hide: false, showMax: true);
		int totalCost = _mpToBuy * Globals.I.MpCost;
		bool flag = Main.UserInfo.GP >= totalCost;
		string text = Language.Price + " " + totalCost;
		ui.TextLabel(new Rect(0f, 103f, 200f, 40f), text, 25, (!flag) ? "#FF0000" : "#FFFFFF", TextAnchor.MiddleLeft);
		float num = ui.CalcWidth(text, MainGUI.Instance.fontDNC57, 25);
		ui.Picture(new Vector2(num - 4f, 111f), MainGUI.Instance.gldIcon);
		ui.TextLabel(new Rect(245f, 80f, 100f, 30f), Language.HGBuyQuestion, 15, "#999999", TextAnchor.MiddleCenter);
		btnClick = ui.Button(new Rect(200f, 103f, 87f, 29f), Language.Yes, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		btnClickNo = ui.Button(new Rect(290f, 103f, 87f, 29f), Language.No, CarrierGUI.I.clanSystemWindow.Styles.stylePopupYesNoBtn);
		if (popup.alreadyClicked)
		{
			Texture2D krutilkaSmall = MainGUI.Instance.KrutilkaSmall;
			Rect position = new Rect(179f, 50f, krutilkaSmall.width, krutilkaSmall.height);
			ui.GuiRotateAroundPivot(180f * CW.Port.GameTime.time, position.center);
			ui.DrawTexture(position, krutilkaSmall);
			ui.GuiRotateAroundPivot(-180f * CW.Port.GameTime.time, position.center);
		}
		if (btnClick && flag && !popup.alreadyClicked)
		{
			popup.alreadyClicked = true;
			Main.AddDatabaseRequestCallBack<BuyMp>(() =>
			{
				Main.UserInfo.GP -= totalCost;
				Main.UserInfo.Mastering.MasteringPoints += _mpToBuy;
				Audio.Play(MainGUI.Instance.buy_sound);
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
			}, () =>
			{
				popup.Hide(null, 0.15f, 0f);
				if (popup.closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
				}
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.MpBuyError, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
			}, new object[1] { _mpToBuy });
		}
		else if (btnClickNo && !popup.alreadyClicked)
		{
			popup.Hide(null, 0.15f, 0f);
			if (popup.closeMethod != string.Empty)
			{
				CW.Port.Invokes.Invoke(this, popup.closeMethod, 0f);
			}
		}
		ui.EndGroup();
		UiState.enabled = true;
	}

	private void QuickGame(Popup popup)
	{
		HostInfo hostInfo = null;
		ui.Picture(new Vector2(20f, 90f), progressBonus);
		QuickGameFindInHardcore = ui.GuiToggle(new Rect(130f, 24f, 26f, 22f), QuickGameFindInHardcore, string.Empty, CWGUI.p.hardcoreCheckBox);
		QuickGameFindInFull = ui.GuiToggle(new Rect(160f, 24f, CWGUI.p.smallCheckBox.normal.background.width, CWGUI.p.smallCheckBox.normal.background.height), QuickGameFindInFull, string.Empty, CWGUI.p.smallCheckBox);
		ui.TextLabel(new Rect(185f, 24f, 170f, CWGUI.p.smallCheckBox.normal.background.height), Language.FindInFull, 14, "#FFFFFF", TextAnchor.MiddleLeft);
		tmpwidth = ui.CalcWidth("100", gui.fontDNC57, 16);
		Rect rect = new Rect(25f, 40f, 385f, 355f);
		ui.BeginGroup(rect);
		ui.TextLabel(new Rect(0f, 8f, 380f, 25f), Language.QuickGameDescrCutted[0], 15, "#ffffff");
		ui.TextLabel(new Rect(0f, 23f, 370f, 25f), Language.QuickGameDescrCutted[1], 15, "#ffffff");
		ui.TextLabel(new Rect(0f, 108f, 400f, 50f), Language.GameModeDescrCutted[(DropDowntempIndex >= 1) ? (DropDowntempIndex - 1) : DropDowntempIndex, 0], 14, "#c0c0c0");
		ui.TextLabel(new Rect(0f, 123f, 400f, 50f), Language.GameModeDescrCutted[(DropDowntempIndex >= 1) ? (DropDowntempIndex - 1) : DropDowntempIndex, 1], 14, "#c0c0c0");
		if (!StartSearchGames)
		{
			ui.TextLabel(new Rect(0f, 53f, 60f, 25f), Language.Mode, 15, "#c0c0c0");
			ui.TextLabel(new Rect(0f, 80f, 50f, 25f), Language.Map, 15, "#c0c0c0");
			ui.BeginGroup(new Rect(60f, 80f, 220f, 300f), windowID != gui.FocusedWindow || typeDropDown);
			serverGUI.DropDown(new Vector2(0f, 0f), ref mapScrollPos, ref mapDropDown, GetMapsByMode(gameModes[DropDowntempIndex]), ref MapIndex);
			ui.EndGroup();
			ui.BeginGroup(new Rect(60f, 53f, 220f, 300f), windowID != gui.FocusedWindow || mapDropDown);
			serverGUI.DropDown(new Vector2(0f, 0f), ref typeScrollPos, ref typeDropDown, gameModesNames, ref DropDowntempIndex);
			if (MapIndex >= GetMapsByMode(gameModes[DropDowntempIndex]).Length)
			{
				MapIndex = 0;
			}
			ui.EndGroup();
			hostInfo = SmartFindGame(gameModes[DropDowntempIndex], GetMapsByMode(gameModes[DropDowntempIndex])[MapIndex]);
			bool flag = hostInfo == null;
			if (flag && reloadTimer < (CW.Port.GameTime.realtimeSinceStartup) && reloadCounter < 5)
			{
				reloadTimer = (CW.Port.GameTime.realtimeSinceStartup) + 5f;
				reloadCounter++;
				Peer.ForceUpdateServers();
			}
			if (flag)
			{
				ui.color = Colors.alpha(ui.color, visibility * 0.2f);
			}
			if (flag)
			{
				unlock = ui.Button(new Vector2(rect.width - 130f, 60f), bankGui.Bank[6], bankGui.Bank[6], bankGui.Bank[6], string.Empty, 22, "#000000");
			}
			else
			{
				unlock = ui.Button(new Vector2(rect.width - 130f, 60f), bankGui.Bank[6], bankGui.Bank[7], bankGui.Bank[7], Language.GoToTheBattle, 22, "#000000", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.buy_sound);
			}
			ui.color = Colors.alpha(ui.color, visibility);
			if (flag)
			{
				ui.color = Colors.alpha(ui.color, visibility * ui.color.a * Godot.Mathf.Abs(Godot.Mathf.Cos((CW.Port.GameTime.realtimeSinceStartup) * 4f)));
				ui.TextLabel(new Rect(rect.width - 127f, 55f, 100f, 50f), (!(reloadTimer < (CW.Port.GameTime.realtimeSinceStartup))) ? Language.GettingServerList : Language.GamesNotFound, 14, "#ffffff", TextAnchor.MiddleCenter);
				ui.color = Colors.alpha(ui.color, visibility);
			}
			int num = 10;
			if (unlock.Clicked && !flag && !popup.alreadyClicked)
			{
				if (Main.IsNewVersionAvailablePopupShowing)
				{
					EventFactory.Call("HidePopup", new Popup(WindowsID.QuickGameGUI, Language.QuickPlay, string.Empty, PopupState.quickGame, isError: false, Closable: true, string.Empty, string.Empty));
				}
				else
				{
					while (true)
					{
						popup.alreadyClicked = true;
						StartSearchGames = true;
						reloadCounter = 0;
						reloadTimer = 0f;
						listTryedToConnectGames.Clear();
						if (!JoinGame(hostInfo))
						{
							num--;
							CW.Port.Log.Info("attempt" + num + " failed!");
							CW.Port.Log.Info(Helpers.ColoredLog(hostInfo.Name));
							if (num <= 0)
							{
								OnConnectionFailed();
							}
							continue;
						}
						break;
					}
				}
			}
		}
		else
		{
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			Vector2 vector = new Vector2(rect.width - 230f - (float)(gui.settings_window[9].width / 2), 80 - gui.settings_window[9].height / 2);
			ui.RotateGUI(angle, new Vector2(vector.x + (float)(gui.settings_window[9].width / 2), vector.y + (float)(gui.settings_window[9].height / 2)));
			ui.Picture(new Vector2(vector.x, vector.y), gui.settings_window[9]);
			ui.RotateGUI(0f, Vector2.zero);
			unlock = ui.Button(new Vector2(rect.width - 130f, 60f), bankGui.Bank[6], bankGui.Bank[7], bankGui.Bank[7], Language.Cancel, 22, "#000000");
			if (unlock.Clicked)
			{
				StartSearchGames = false;
				gameListAssembled = false;
				popup.alreadyClicked = false;
				Peer.Disconnect(unloadAll: true);
				EventFactory.Call("HidePopup", new Popup(WindowsID.Connection, Language.Connection, Language.ConnectionCompleted, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			}
		}
		ui.EndGroup();
	}

	private HostInfo FindGame(GameMode gameMode, string MapName)
	{
		HostInfo hostInfo = null;
		if (Peer.games == null)
		{
			return null;
		}
		for (int i = 0; i < Peer.games.Count; i++)
		{
			HostInfo hostInfo2 = Peer.games[i];
			if (hostInfo2.PasswordProtected || (!hostInfo2.Hardcore && QuickGameFindInHardcore) || (hostInfo2.Hardcore && !QuickGameFindInHardcore) || (hostInfo2.GameMode != gameMode && gameMode != GameMode.any) || (!(MapName == Language.anyFemale) && !(hostInfo2.MapName == MapName)) || hostInfo2.MinLevel > Main.UserInfo.currentLevel || hostInfo2.MaxLevel < Main.UserInfo.currentLevel || listTryedToConnectGames.Contains(hostInfo2))
			{
				continue;
			}
			if (hostInfo == null)
			{
				hostInfo = hostInfo2;
			}
			if ((!hostInfo2.IsFull && !hostInfo2.IsFullByConnections) || SearchInFullGames)
			{
				if (hostInfo.ConnectionsCoint < hostInfo2.ConnectionsCoint)
				{
					hostInfo = hostInfo2;
				}
				if (PingManager.Ping(hostInfo2) <= PingManager.Ping(hostInfo) && hostInfo2.PlayerCount == hostInfo.PlayerCount)
				{
					hostInfo = hostInfo2;
				}
			}
		}
		return hostInfo;
	}

	private void SortGameList()
	{
		gameList.Sort((HostInfo info1, HostInfo info2) => info1.Ping.CompareTo(info2.Ping));
		int ping = 0;
		if (gameList.Count > 0)
		{
			ping = gameList[0].Ping;
		}
		gameList.Sort((HostInfo info1, HostInfo info2) =>
		{
			if (info1.Ping != ping)
			{
				ping = info1.Ping;
			}
			return (info1.Ping == ping && info2.Ping == ping) ? info2.PlayerCount.CompareTo(info1.PlayerCount) : (-1);
		});
	}

	private HostInfo SmartFindGame(GameMode mode, string map)
	{
		if (Peer.games.Count == 0)
		{
			return null;
		}
		if (tmpMode != mode)
		{
			tmpMode = mode;
			gameListAssembled = false;
		}
		if (tmpMap != map)
		{
			tmpMap = map;
			gameListAssembled = false;
		}
		if (tmpHC != QuickGameFindInHardcore)
		{
			tmpHC = QuickGameFindInHardcore;
			gameListAssembled = false;
		}
		if (tmpFull != SearchInFullGames)
		{
			tmpFull = SearchInFullGames;
			gameListAssembled = false;
		}
		if (!gameListAssembled)
		{
			gameList.Clear();
			showOnce = false;
			ctime = 0f;
			sortingComplete = false;
			gameFound = false;
			game = null;
			for (int i = 0; i < Peer.games.Count; i++)
			{
				if (Peer.games[i].IsHidden || Peer.games[i].PasswordProtected || (Peer.games[i].GameMode != mode && mode != GameMode.any) || (Peer.games[i].MapName != map && map != Language.anyFemale) || Peer.games[i].IsFull || Peer.games[i].SkipInQuickGame)
				{
					continue;
				}
				if (QuickGameFindInHardcore)
				{
					if (!Peer.games[i].Hardcore || (!Main.UserInfo.skillUnlocked(Skills.car_hcunlock) && (Main.UserInfo.currentLevel < Peer.games[i].MinLevel || Main.UserInfo.currentLevel > Peer.games[i].MaxLevel)) || Main.UserInfo.currentLevel > Peer.games[i].MaxLevel)
					{
						continue;
					}
				}
				else if (Peer.games[i].Hardcore || Main.UserInfo.currentLevel < Peer.games[i].MinLevel || Main.UserInfo.currentLevel > Peer.games[i].MaxLevel)
				{
					continue;
				}
				if (!gameList.Contains(Peer.games[i]))
				{
					info = Peer.games[i];
					info.ping = SmartPingManager.GetPing1(info.ip);
					gameList.Add(Peer.games[i]);
				}
			}
			gameListAssembled = true;
		}
		if (gameListAssembled && !sortingComplete && ctime == 0f)
		{
			if (ctime == 0f)
			{
				ctime = (CW.Port.GameTime.realtimeSinceStartup);
			}
			SortGameList();
		}
		if (gameListAssembled && ctime != 0f && ctime + 2f < (CW.Port.GameTime.realtimeSinceStartup))
		{
			ctime = 0f;
			SortGameList();
			sortingComplete = true;
		}
		if (gameList.Count > 0 && sortingComplete)
		{
			for (int j = 0; j < gameList.Count; j++)
			{
				if (gameList[j].ConnectionsCoint <= gameList[j].MaxPlayers && (gameList[j].PlayerCount != 0 || gameList[j].ConnectionsCoint != 0) && gameList[j].Ping < Globals.I.BadPing)
				{
					if (game == null)
					{
						game = gameList[j];
					}
					if (game.ConnectionsCoint < gameList[j].ConnectionsCoint && game.Ping > gameList[j].Ping && !listTryedToConnectGames.Contains(gameList[j]))
					{
						game = gameList[j];
					}
				}
			}
			if (game != null)
			{
				gameFound = true;
			}
		}
		return (!gameFound) ? null : game;
	}

	private string[] GetMapsByMode(GameMode mode)
	{
		return mode switch
		{
			GameMode.Deathmatch => mapsDeathmatch, 
			GameMode.TargetDesignation => mapsTargetDesignation, 
			GameMode.TeamElimination => mapsTeamElimination, 
			GameMode.TacticalConquest => mapsTacticalConquest, 
			GameMode.any => mapsALL, 
			_ => mapsDeathmatch, 
		};
	}

	private bool JoinGame(HostInfo game)
	{
		if (game == null)
		{
			return false;
		}
		listTryedToConnectGames.Add(game);
		return Peer.JoinGame(game);
	}

	private void CancelDownload()
	{
		Loader.Unload(unload: false);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.SettingsGUI, string.Empty, Language.ErrorDownloadingContent, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
	}

	private void cancelReceive()
	{
		NetworkSettingsController.Instance.cancelReceive();
	}

	public override void MainInitialize()
	{
		thisObject = this;
		isUpdating = true;
		isRendering = true;
		base.MainInitialize();
		carrierGUI = gui.GetComponent<CarrierGUI>();
		bankGui = gui.GetComponent<BankGUI>();
		serverGUI = gui.GetComponent<ServerGUI>();
		SingletoneForm<Peer>.Instance.events.Add(this);
	}

	public override void OnInitialized()
	{
		base.OnInitialized();
		_nickColor = (_previousValidNickColor = Main.UserInfo.nickColor.Substring(1));
	}

	public override void Clear()
	{
		popups = new List<Popup>();
		error = new Alpha();
		_highPingAlpha = new Alpha();
	}

	public override void Register()
	{
		EventFactory.Register("ShowPopup", this);
		EventFactory.Register("HidePopup", this);
		EventFactory.Register("ShowConnectionProblem", this);
		EventFactory.Register("ShowPingProblem", this);
	}

	public void DrawGame(CW.UI.UiDraw ui)
	{
		if (error.Visible)
		{
			ui.color = new Color(1f, 1f, 1f, error.visibility);
			ui.Picture(new Vector2(242f, 0f), connectionError);
			ui.Label(new Rect(217f, connectionError.height, connectionError.width + 40, 20f), Language.HightPacketLoss, connectionProblemStyle);
		}
		else if (_highPingAlpha.Visible)
		{
			ui.color = new Color(1f, 1f, 1f, _highPingAlpha.visibility);
			ui.Picture(new Vector2(242f, 0f), connectionError);
			ui.Label(new Rect(217f, connectionError.height, connectionError.width + 40, 20f), Language.HighPing, connectionProblemStyle);
		}
	}

	public void DrawInterface(CW.UI.UiDraw ui)
	{
		for (int i = 0; i < popups.Count; i++)
		{
			if (popups[i].popupA.Visible)
			{
				SimplePopup(popups[i]);
			}
		}
	}

	public override void OnUpdate()
	{
		CleanUp();
		if (popups.Count == 0)
		{
			Hide();
		}
	}

	public void OnConnectionFailed()
	{
		while (true)
		{
			if (!StartSearchGames)
			{
				return;
			}
			HostInfo hostInfo = SmartFindGame(gameModes[DropDowntempIndex], GetMapsByMode(gameModes[DropDowntempIndex])[MapIndex]);
			if (hostInfo != null)
			{
				JoinGame(hostInfo);
				return;
			}
			if (SearchInFullGames || !QuickGameFindInFull)
			{
				break;
			}
			SearchInFullGames = true;
		}
		EventFactory.Call("HidePopup", new Popup(WindowsID.Connection, Language.Connection, Language.ConnectionCompleted, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		StartSearchGames = false;
	}

	public void OnConnectionSuccessful()
	{
		listTryedToConnectGames.Clear();
		for (int i = 0; i < popups.Count; i++)
		{
			if (popups[i].popupState == PopupState.quickGame)
			{
				popups[i].Hide(null, 0.15f, 0f);
				if (popups[i].closeMethod != string.Empty)
				{
					CW.Port.Invokes.Invoke(this, popups[i].closeMethod, 0f);
				}
				break;
			}
		}
		StartSearchGames = false;
		SearchInFullGames = false;
	}

	public void OnUpdateServersList()
	{
		listTryedToConnectGames.Clear();
	}
}
