using System.Collections.Generic;
using System.Reflection;
using CWSARequests;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/SettingsGUI")]
internal class SettingsGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private NetworkSettingsController controller;

	public Texture2D progress_small;

	public Texture2D clanTag_back;

	public Texture2D HopsLogo;

	private bool textureDropDown;

	private bool shadowDropDown;

	private bool languageDropDown;

	private bool physicsDropDown;

	private bool lightingDropDown;

	private Vector2 resScrollPos = Vector2.zero;

	private bool resDropDown;

	private float indexKey;

	private float whereKey = -1f;

	private float levelSlider = -1f;

	private Vector2 controlsScroll = Vector2.zero;

	private SettingsState settingsState;

	private string nickError = string.Empty;

	private string nick = string.Empty;

	private string prevNick = string.Empty;

	private bool nickAvailable = true;

	private eTimer nickTimer = new eTimer();

	private UiStyleState _tmpStyle = new UiStyleState();

	public override Rect Rect => new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);

	[Obfuscation(Exclude = true)]
	private void ShowSettings(object obj)
	{
		nick = Main.UserInfo.nick;
		prevNick = nick;
		nickTimer.Start();
		controller.reset();
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideSettings(object obj)
	{
		Hide();
	}

	[Obfuscation(Exclude = true)]
	private void NickAvailable(object obj)
	{
		nickAvailable = (bool)obj;
		if (nickAvailable)
		{
			nickError = Language.SettingsNickAllow;
		}
		else
		{
			nickError = Language.SettingsNickNotAllow;
		}
	}

	private void SimpleKey(Vector3 pos, string text, ref KeyCode key)
	{
		if (whereKey == indexKey)
		{
			ui.Button(pos, gui.server_window[13], gui.server_window[13], gui.server_window[13], string.Empty);
			KeyCode? key2 = UserBinds.getKey();
			if (key2.HasValue)
			{
				if (key2.Value == KeyCode.Escape)
				{
					whereKey = -1f;
					return;
				}
				key = key2.Value;
				whereKey = -1f;
				return;
			}
		}
		else if (ui.Button(pos, gui.server_window[11], gui.server_window[12], gui.server_window[13], string.Empty).Clicked && gui.isDoubleClick)
		{
			whereKey = indexKey;
		}
		ui.BeginGroup(new Rect(pos.x, pos.y, gui.server_window[11].width, gui.server_window[11].height));
		ui.TextField(new Rect(25f, 0f, 300f, gui.server_window[11].height), text, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.TextField(new Rect(285f, 0f, 300f, gui.server_window[11].height), key.ToString().Replace("Alpha", string.Empty), 16, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.EndGroup();
		indexKey++;
	}

	public void ResolutionDropDown(Vector2 pos)
	{
		if (ui.Button(pos, gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Main.UserInfo.settings.resolution.width + "x" + Main.UserInfo.settings.resolution.height, 17, "#FFFFFF").Clicked)
		{
			resDropDown = !resDropDown;
		}
		if (!resDropDown)
		{
			ui.Picture(new Vector2(pos.x + 165f, pos.y + 8f), gui.settings_window[2]);
		}
		if (!resDropDown)
		{
			return;
		}
		ui.Picture(new Vector2(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height), gui.settings_window[4]);
		List<Resolution> list = new List<Resolution>();
		for (int i = 0; i < CW.Port.Display.resolutions.Length; i++)
		{
			if (CW.Port.Display.resolutions[i].width >= 800 && CW.Port.Display.resolutions[i].width <= 1920)
			{
				list.Add(CW.Port.Display.resolutions[i]);
			}
		}
		if (resScrollPos.y > (float)(list.Count * (gui.mainMenuButtons[0].height + 5) - 112))
		{
			resScrollPos.y = list.Count * (gui.mainMenuButtons[0].height + 5) - 112;
		}
		ui.BeginGroup(new Rect(0f, 0f, 4096f, 4096f), !resDropDown);
		if (list.Count > 4)
		{
			ui.Picture(new Vector2(pos.x + 200f, pos.y + (float)gui.mainMenuButtons[0].height + 3f), gui.settings_window[7]);
			resScrollPos = ui.BeginScrollView(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), resScrollPos, new Rect(0f, 0f, gui.settings_window[4].width - 25, list.Count * (gui.mainMenuButtons[0].height + 5) + 40));
		}
		else
		{
			ui.BeginGroup(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8));
		}
		for (int j = 0; j < list.Count; j++)
		{
			if (ui.Button(new Vector2(4f, 0 + (gui.mainMenuButtons[0].height + 5) * j + 3), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], list[j].width + "x" + list[j].height, 17).Clicked)
			{
				resDropDown = false;
				Main.UserInfo.settings.resolution = list[j];
			}
		}
		if (list.Count > 4)
		{
			ui.EndScrollView();
		}
		else
		{
			ui.EndGroup();
		}
		ui.EndGroup();
		if (!gui.inRect(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), ui.upper, gui.cursorPosition) && resDropDown && CW.Port.GameInput.GetMouseButtonDown(0))
		{
			resDropDown = false;
		}
	}

	public ELanguage LanguageDropDown(Vector2 pos, ELanguage language, ref bool dropDown)
	{
		if (ui.Button(pos, gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.CurrentLanguageStr, 17, "#FFFFFF").Clicked)
		{
			dropDown = !dropDown;
		}
		if (!dropDown)
		{
			ui.Picture(new Vector2(pos.x + 165f, pos.y + 8f), gui.settings_window[2]);
		}
		if (dropDown)
		{
			// port: a third entry (Spanish): the list background and its area grow by one row
			float row = gui.mainMenuButtons[1].height + 5;
			ui.Picture(new Vector2(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height), gui.settings_window[10], new Vector2(1f, (gui.settings_window[10].height + row) / gui.settings_window[10].height));
			ui.BeginGroup(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8 + row));
			if (ui.Button(new Vector2(4f, 3f), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.RusLanguage, 17).Clicked)
			{
				dropDown = false;
				language = ELanguage.RU;
			}
			if (ui.Button(new Vector2(4f, 3 + gui.mainMenuButtons[1].height + 5), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.EngLanguage, 17).Clicked)
			{
				dropDown = false;
				language = ELanguage.EN;
			}
			if (ui.Button(new Vector2(4f, 3 + 2 * (gui.mainMenuButtons[1].height + 5)), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.EspLanguage, 17).Clicked)
			{
				dropDown = false;
				language = ELanguage.ES;
			}
			ui.EndGroup();
			if (!gui.inRect(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8 + row), ui.upper, gui.cursorPosition) && dropDown && CW.Port.GameInput.GetMouseButtonDown(0))
			{
				dropDown = false;
			}
		}
		return language;
	}

	public SimpleQuality SimpleQualityDropDown(Vector2 pos, SimpleQuality quality, ref bool dropDown)
	{
		if (ui.Button(pos, gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], UserGraphics.SimpleQualityString(quality), 17, "#FFFFFF").Clicked)
		{
			dropDown = !dropDown;
		}
		if (!dropDown)
		{
			ui.Picture(new Vector2(pos.x + 165f, pos.y + 8f), gui.settings_window[2]);
		}
		if (dropDown)
		{
			ui.Picture(new Vector2(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height), gui.settings_window[4]);
			ui.BeginGroup(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8));
			if (ui.Button(new Vector2(4f, 3f), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsHigh, 17).Clicked)
			{
				dropDown = false;
				quality = SimpleQuality.high;
			}
			if (ui.Button(new Vector2(4f, 3 + gui.mainMenuButtons[1].height + 5), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsMiddle, 17).Clicked)
			{
				dropDown = false;
				quality = SimpleQuality.average;
			}
			if (ui.Button(new Vector2(4f, 3 + (gui.mainMenuButtons[1].height + 5) * 2), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsLow, 17).Clicked)
			{
				dropDown = false;
				quality = SimpleQuality.low;
			}
			ui.EndGroup();
			if (!gui.inRect(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), ui.upper, gui.cursorPosition) && dropDown && CW.Port.GameInput.GetMouseButtonDown(0))
			{
				dropDown = false;
			}
		}
		return quality;
	}

	public Quality QualityDropDown(Vector2 pos, Quality quality, ref bool dropDown)
	{
		if (ui.Button(pos, gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], UserGraphics.QualityString(quality), 17, "#FFFFFF").Clicked)
		{
			dropDown = !dropDown;
		}
		if (!dropDown)
		{
			ui.Picture(new Vector2(pos.x + 165f, pos.y + 8f), gui.settings_window[2]);
		}
		if (dropDown)
		{
			ui.Picture(new Vector2(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height), gui.settings_window[4]);
			ui.BeginGroup(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8));
			if (ui.Button(new Vector2(4f, 3f), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsMax, 17).Clicked)
			{
				dropDown = false;
				quality = Quality.max;
			}
			if (ui.Button(new Vector2(4f, 3 + gui.mainMenuButtons[1].height + 5), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsHigh, 17).Clicked)
			{
				dropDown = false;
				quality = Quality.high;
			}
			if (ui.Button(new Vector2(4f, 3 + (gui.mainMenuButtons[1].height + 5) * 2), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsMiddle, 17).Clicked)
			{
				dropDown = false;
				quality = Quality.average;
			}
			if (ui.Button(new Vector2(4f, 3 + (gui.mainMenuButtons[1].height + 5) * 3), null, gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsLow, 17).Clicked)
			{
				dropDown = false;
				quality = Quality.low;
			}
			ui.EndGroup();
			if (!gui.inRect(new Rect(pos.x - 5f, pos.y + (float)gui.mainMenuButtons[0].height + 4f, gui.settings_window[4].width - 5, gui.settings_window[4].height - 8), ui.upper, gui.cursorPosition) && dropDown && CW.Port.GameInput.GetMouseButtonDown(0))
			{
				dropDown = false;
			}
		}
		return quality;
	}

	protected override void Awake()
	{
		base.Awake();
		controller = NetworkSettingsController.Instance;
	}

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
	}

	public override void Clear()
	{
		textureDropDown = false;
		shadowDropDown = false;
		resScrollPos = Vector2.zero;
		resDropDown = false;
		indexKey = 0f;
		whereKey = -1f;
		levelSlider = -1f;
		controlsScroll = Vector2.zero;
		settingsState = SettingsState.GAME;
	}

	public override void Register()
	{
		EventFactory.Register("ShowSettings", this);
		EventFactory.Register("HideSettings", this);
		EventFactory.Register("NickAvailable", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.BeginGroup(rect, windowID != gui.FocusedWindow);
		ui.Picture(new Vector2(50f, 40f), gui.games_bg);
		ui.BeginGroup(new Rect(50f, 40f, gui.games_bg.width, gui.games_bg.height), resDropDown);
		if (controller.ReceivingCanceled)
		{
			CW.Port.Routine.StopAll(this);
			controller.ReceivingCanceled = false;
			settingsState = ((settingsState != SettingsState.NETWORK) ? settingsState : SettingsState.GAME);
		}
		if (settingsState == SettingsState.GAME)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(23f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsGame, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(23f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsGame, 15, "#FFFFFF").Clicked)
		{
			cancelReceive();
			settingsState = SettingsState.GAME;
		}
		if (settingsState == SettingsState.VIDEO_AUDIO)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(112f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsVideoAudio, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(112f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsVideoAudio, 15, "#FFFFFF").Clicked)
		{
			cancelReceive();
			settingsState = SettingsState.VIDEO_AUDIO;
		}
		if (settingsState == SettingsState.CONTROLS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(201f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsControl, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(201f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsControl, 15, "#FFFFFF").Clicked)
		{
			cancelReceive();
			settingsState = SettingsState.CONTROLS;
		}
		if (settingsState == SettingsState.NETWORK)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(290f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsNetwork, 15, "#FFFFFF");
		}
		if (!CVars.IsVanilla && (!string.IsNullOrEmpty(Main.UserInfo.HopsSecretKey) || !string.IsNullOrEmpty(Main.UserInfo.HopsRoulettePrizeKey)))
		{
			if (settingsState == SettingsState.BONUSES)
			{
				ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(379f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsBonuses, 15, "#FFFFFF");
			}
			else if (ui.Button(new Vector2(379f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.SettingsBonuses, 15, "#FFFFFF").Clicked)
			{
				cancelReceive();
				settingsState = SettingsState.BONUSES;
			}
		}
		if (ui.Button(new Vector2(295f, 500f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.OK, 15, "#adb0af").Clicked)
		{
			cancelReceive();
			settingsState = SettingsState.GAME;
			SaveSettings();
			Hide();
			Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, CW.Port.Display.fullScreen);
		}
		if (ui.Button(new Vector2(492f, 500f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsApply, 15, "#adb0af").Clicked)
		{
			cancelReceive();
			SaveSettings();
			Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, CW.Port.Display.fullScreen);
		}
		if (settingsState == SettingsState.GAME)
		{
			if (Main.UserInfo.clanTag != string.Empty)
			{
				ui.Picture(new Vector2(70f, 96f), clanTag_back);
				ui.TextField(new Rect(-42f, 65f, 300f, 50f), Language.SettingsClan, 18, "#9d9d9d", TextAnchor.UpperCenter);
				ui.TextField(new Rect(-42f, 95f, gui.settings_window[0].width, gui.settings_window[0].height), Main.UserInfo.clanTag, 24, "#d40000", TextAnchor.MiddleCenter);
			}
			if (Main.UserInfo.nickChange == 0)
			{
				ui.TextField(new Rect(160f, 95f, gui.settings_window[0].width, gui.settings_window[0].height), nick, 24, Main.UserInfo.nickColor, TextAnchor.MiddleCenter);
				ui.Button(new Vector2(160f, 95f), gui.settings_window[0], gui.settings_window[0], null, string.Empty);
			}
			else
			{
				nick = ui.TextField(new Rect(160f, 95f, gui.settings_window[0].width, gui.settings_window[0].height), Helpers.FixedNickname(nick, Main.UserInfo.nick), 24, Main.UserInfo.nickColor, TextAnchor.MiddleCenter, editable: true, selectable: true);
				ui.Button(new Vector2(160f, 95f), gui.settings_window[0], gui.settings_window[1], null, string.Empty);
			}
			SettingNickColorZone();
			if (ui.Button(new Vector2(480f, 94f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Globals.I.buyNicknameChangePrice + "  .", 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.clickSoundPrefab).Clicked && !Main.IsGameLoaded)
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.SettingsBuyChange, string.Empty, PopupState.buyNickCnage, isError: false, Closable: true, string.Empty, string.Empty));
			}
			ui.Picture(new Vector2(480 + gui.server_window[14].width / 2 + 6, 97f), gui.gldIcon);
			if (nick == Main.UserInfo.nick)
			{
				nickTimer.Start();
				nickError = string.Empty;
			}
			else if (prevNick != nick)
			{
				nickTimer.Start();
				nickError = Language.SettingsNickCheck;
			}
			else if (nick.Length < 4)
			{
				nickError = Language.SettingsNickMaxLenght;
			}
			else if (nickTimer.Elapsed > 1f)
			{
				nickTimer.Stop();
				Main.AddDatabaseRequest<CheckNick>(new object[1] { nick });
			}
			prevNick = nick;
			ui.TextLabel(new Rect(210f, 65f, 300f, 50f), Language.SettingsYourNickUsedInGame, 18, "#9d9d9d");
			ui.TextLabel(new Rect(480f, 65f, 300f, 50f), Language.SettingsBuyNickChange, 18, "#9d9d9d");
			ui.TextLabel(new Rect(160f, 125f, 200f, 50f), Language.SettingsYouAllowToChangeNick, 15, "#9d9d9d", TextAnchor.UpperRight);
			ui.TextLabel(new Rect(370f, 125f, 100f, 50f), string.Concat(Main.UserInfo.nickChange, Language.SettingsTimes), 15, Colors.RadarRedWeb);
			string textColor = Colors.RadarRedWeb;
			if (nickError == Language.SettingsNickAllow)
			{
				textColor = Colors.RadarGreenWeb;
			}
			if (nickError == Language.SettingsNickCheck)
			{
				textColor = "#FFFFFF";
				float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
				Vector2 vector = new Vector2(581f, 96f);
				ui.RotateGUI(angle, new Vector2(vector.x + (float)(progress_small.width / 2), vector.y + (float)(progress_small.height / 2) + 30f));
				ui.Picture(new Vector2(vector.x, vector.y + 30f), progress_small);
				ui.RotateGUI(0f, Vector2.zero);
			}
			ui.TextField(new Rect(474f, 165f, 300f, 50f), nickError, 15, textColor);
			Vector2 vector2 = new Vector2(110f, 175f);
			UserGraphics graphics = Main.UserInfo.settings.graphics;
			Rect value = new Rect(40f, 0f, 600f, 50f);
			graphics.ShowingContractProgress = ui.CheckBox(vector2, graphics.ShowingContractProgress, value, Language.SettingsShowProgressContract, 16, "#dfdfdf");
			graphics.ShowingSimpleContractProgress = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), graphics.ShowingSimpleContractProgress, value, Language.SettingsSimpleShowContract, 16, "#dfdfdf");
			graphics.AllwaysShowHPDef = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), graphics.AllwaysShowHPDef, value, Language.SettingsAlwaysShowHpDef, 16, "#dfdfdf");
			graphics.HideInterface = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), graphics.HideInterface, value, Language.SettingsHideInterface, 16, "#dfdfdf");
			makeNextCheckBoxCoordinates(ref vector2);
			Main.UserInfo.wl_perm = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), Main.UserInfo.wl_perm, value, Language.AllowToAddMe, 16, "#dfdfdf");
			graphics.EnableFullScreenInBattle = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), graphics.EnableFullScreenInBattle, value, Language.SettingsEnableFullScreenInBattle, 16, "#dfdfdf");
			graphics.ShouldSwitchOffChat = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), graphics.ShouldSwitchOffChat, value, Language.SettingsSwitchOffChat, 16, "#dfdfdf");
			LegacyServers.Enabled = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector2), LegacyServers.Enabled, value, "Legacy servers (original game servers)", 16, "#dfdfdf");
			ui.TextField(new Rect(405f, 150f, 200f, 30f), Language.AutoScreenshotAt, 15, "#9d9d9d");
			Vector2 vector3 = new Vector2(400f, 175f);
			graphics.ProKillTakeScreen = ui.CheckBox(vector3, graphics.ProKillTakeScreen, value, Language.ProKillScreenShotSetting, 16, "#dfdfdf");
			graphics.QuadKillTakeScreen = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector3), graphics.QuadKillTakeScreen, value, Language.QuadKillScreenShotSetting, 16, "#dfdfdf");
			graphics.LevelUpTakeScreen = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector3), graphics.LevelUpTakeScreen, value, Language.LevelUpScreenShotSetting, 16, "#dfdfdf");
			graphics.AchievementTakeScreen = ui.CheckBox(makeNextCheckBoxCoordinates(ref vector3), graphics.AchievementTakeScreen, value, Language.AchievementScreenShotSetting, 16, "#dfdfdf");
			Main.UserInfo.settings.radarAlpha = ui.FloatSlider0dot00(new Vector2(420f, 332f), Main.UserInfo.settings.radarAlpha, 0f, 1f, showText: true);
			ui.TextField(new Rect(405f, 302f, 200f, 30f), Language.SettingsTransoprentyRadar, 15, "#9d9d9d");
			ui.TextField(new Rect(405f, 420f, 200f, 30f), "FOV", 15, "#9d9d9d");
			Main.UserInfo.settings.fov = ui.FloatSlider(new Vector2(420f, 450f), Main.UserInfo.settings.fov, 60f, 100f, showText: true);
			if (CVars.realm != "standalone" && ui.Button(new Vector2(405f, 370f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.TransferProfile, 15, "#adb0af").Clicked)
			{
				Main.AddDatabaseRequest<TransferHashGenRequest>(new object[0]);
			}
			if (CVars.IsStandaloneRealm)
			{
				ui.TextField(new Rect(405f, 360f, 200f, 30f), Language.Lang, 15, "#9d9d9d");
				Language.CurrentLanguage = LanguageDropDown(new Vector2(405f, 380f), Language.CurrentLanguage, ref languageDropDown);
			}
		}
		else if (settingsState == SettingsState.VIDEO_AUDIO)
		{
			ui.Picture(new Vector2(22f, 60f), gui.server_window[11]);
			ui.TextField(new Rect(30f, 60f, 600f, 50f), Language.SettingsScreenRez, 16, "#62aeea");
			Main.UserInfo.settings.graphics.IsTurnOnMaxQueuedFrames = ui.CheckBox(new Vector2(420f, 340f), Main.UserInfo.settings.graphics.IsTurnOnMaxQueuedFrames, new Rect(40f, 0f, 600f, 50f), "maxQueuedFrames", 16, "#dfdfdf");
			Main.UserInfo.settings.graphics.CharacterLQ = ui.CheckBox(new Vector2(420f, 305f), Main.UserInfo.settings.graphics.CharacterLQ, new Rect(40f, 0f, 600f, 50f), Language.SettingsCharacterQuality, 16, "#dfdfdf");
			Main.UserInfo.settings.graphics.PostEffects = ui.CheckBox(new Vector2(30f, 305f), Main.UserInfo.settings.graphics.PostEffects, new Rect(40f, 0f, 600f, 50f), Language.SettingsPostEffect, 16, "#dfdfdf");
			Main.UserInfo.settings.graphics.ShouldLimitFrameRate = ui.CheckBox(new Vector2(30f, 340f), Main.UserInfo.settings.graphics.ShouldLimitFrameRate, new Rect(40f, 0f, 600f, 50f), Language.LimitFrameRate, 16, "#dfdfdf");
			ui.Picture(new Vector2(22f, 115f), gui.server_window[11]);
			ui.TextField(new Rect(30f, 117f, 600f, 50f), Language.SettingsGraphicQuality, 16, "#62aeea");
			switch (Main.UserInfo.settings.graphics.Level)
			{
			case QualityLevelUser.High:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsHigh, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.Max:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsMax, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.Low:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsLow, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.VeryLow:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsVeryLow, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.Middle:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsMiddle, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.LowMiddle:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsLowMiddle, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			case QualityLevelUser.Custom:
				ui.TextField(new Rect(150f, 104f, 300f, 50f), Language.SettingsCustom, 16, "#dfdfdf", TextAnchor.MiddleRight);
				break;
			}
			if (levelSlider == -1f)
			{
				levelSlider = (float)Main.UserInfo.settings.graphics.Level;
			}
			if (Main.UserInfo.settings.graphics.Level == QualityLevelUser.Custom)
			{
				levelSlider = ui.FloatSlider(new Vector2(465f, 124f), 0f, 0f, 5f);
				if ((int)levelSlider != 0)
				{
					Main.UserInfo.settings.graphics.Level = (QualityLevelUser)levelSlider;
				}
			}
			else
			{
				levelSlider = ui.FloatSlider(new Vector2(465f, 124f), levelSlider, 0f, 5f);
				Main.UserInfo.settings.graphics.Level = (QualityLevelUser)levelSlider;
			}
			ui.Picture(new Vector2(22f, 152f), gui.server_window[11]);
			ui.TextField(new Rect(30f, 152f, 600f, 50f), Language.SettingsAdvancedSettingsGr, 16, "#62aeea");
			ui.TextField(new Rect(30f, 242f, 600f, 50f), Language.SettingsShadowRadius, 16, "#dfdfdf");
			ui.TextField(new Rect(30f, 272f, 600f, 50f), Language.SettingsPaltryObjects, 16, "#dfdfdf");
			ui.Picture(new Vector2(22f, 375f), gui.server_window[11]);
			ui.TextField(new Rect(30f, 375f, 600f, 50f), Language.SettingsAudioMusic, 16, "#62aeea");
			ui.TextField(new Rect(30f, 410f, 600f, 50f), Language.SettingsOverallVolume, 16, "#dfdfdf");
			ui.TextField(new Rect(30f, 440f, 600f, 50f), Language.SettingsSoundVolume, 16, "#dfdfdf");
			ui.TextField(new Rect(30f, 470f, 600f, 50f), Language.SettingsRadioVolume, 16, "#dfdfdf");
			Main.UserInfo.settings.globalLoudness = ui.FloatSlider(new Vector2(265f, 418f), Main.UserInfo.settings.globalLoudness * 10f, 0f, 10f, showText: true) / 10f;
			Main.UserInfo.settings.soundLoudness = ui.FloatSlider(new Vector2(265f, 448f), Main.UserInfo.settings.soundLoudness * 10f, 0f, 10f, showText: true) / 10f;
			Main.UserInfo.settings.graphics.radioLoudness = ui.FloatSlider(new Vector2(265f, 478f), Main.UserInfo.settings.graphics.radioLoudness * 10f, 0f, 10f, showText: true) / 10f;
			if (textureDropDown || shadowDropDown)
			{
				Main.UserInfo.settings.graphics.ShadowDistance = ui.FloatSlider(new Vector2(265f, 248f), Main.UserInfo.settings.graphics.ShadowDistance, 10f, 80f, showText: false, hide: true);
				Main.UserInfo.settings.graphics.SmallDistance = ui.FloatSlider(new Vector2(265f, 278f), Main.UserInfo.settings.graphics.SmallDistance, 35f, 100f, showText: false, hide: true);
			}
			else
			{
				Main.UserInfo.settings.graphics.ShadowDistance = ui.FloatSlider(new Vector2(265f, 248f), Main.UserInfo.settings.graphics.ShadowDistance, 10f, 80f, showText: true);
				Main.UserInfo.settings.graphics.SmallDistance = ui.FloatSlider(new Vector2(265f, 278f), Main.UserInfo.settings.graphics.SmallDistance, 35f, 100f, showText: true);
			}
			ui.TextField(new Rect(30f, 182f, 600f, 50f), Language.SettingsTextureQuality, 16, "#dfdfdf");
			ui.TextField(new Rect(30f, 212f, 600f, 50f), Language.SettingsShadowQuality, 16, "#dfdfdf");
			Main.UserInfo.settings.graphics.TextureQ = QualityDropDown(new Vector2(150f, 184f), Main.UserInfo.settings.graphics.TextureQ, ref textureDropDown);
			if (!textureDropDown)
			{
				Main.UserInfo.settings.graphics.ShadowQ = SimpleQualityDropDown(new Vector2(150f, 212f), Main.UserInfo.settings.graphics.ShadowQ, ref shadowDropDown);
			}
			ui.TextField(new Rect(352f, 182f, 600f, 50f), Language.SettingsLightningQuality, 16, "#dfdfdf");
			ui.TextField(new Rect(352f, 212f, 600f, 50f), Language.SettingsPhysicsQuality, 16, "#dfdfdf");
			Main.UserInfo.settings.graphics.LightingQ = QualityDropDown(new Vector2(476f, 184f), Main.UserInfo.settings.graphics.LightingQ, ref lightingDropDown);
			if (!lightingDropDown)
			{
				Main.UserInfo.settings.graphics.PhysicsQ = SimpleQualityDropDown(new Vector2(476f, 212f), Main.UserInfo.settings.graphics.PhysicsQ, ref physicsDropDown);
			}
			ResolutionDropDown(new Vector2(475f, 64f));
		}
		else if (settingsState == SettingsState.CONTROLS)
		{
			if (ui.Button(new Vector2(98f, 500f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.SettingsDefaultValue, 15, "#adb0af").Clicked)
			{
				Main.UserInfo.settings.binds = new UserBinds();
			}
			ui.TextField(new Rect(170f, 55f, 70f, 25f), Language.SettingsAction, 18, "#9d9d9d", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(400f, 55f, 200f, 25f), Language.SettingsContolButton, 18, "#9d9d9d", TextAnchor.MiddleLeft);
			ui.Picture(new Vector2(667f, 80f), gui.settings_window[5]);
			ui.TextField(new Rect(50f, 420f, 600f, 50f), Language.SettingsMouseSensitivity, 16, "#dfdfdf");
			Main.UserInfo.settings.binds.sens = ui.FloatSlider0dot00(new Vector2(225f, 428f), Main.UserInfo.settings.binds.sens, 0.01f, 1f, showText: true);
			Main.UserInfo.settings.binds.invertMouse = ui.CheckBox(new Vector2(50f, 455f), Main.UserInfo.settings.binds.invertMouse, new Rect(40f, 0f, 600f, 50f), Language.SettingsInvertMouse, 16, "#dfdfdf");
			ui.TextField(new Rect(230f, 455f, 600f, 50f), Language.SettingsHold, 16, "#dfdfdf");
			if (CVars.HoldAim)
			{
				Main.UserInfo.settings.binds.holdAim = ui.CheckBox(new Vector2(565f, 455f), Main.UserInfo.settings.binds.holdAim, new Rect(40f, 0f, 600f, 50f), Language.SettingsAim, 16, "#dfdfdf");
			}
			Main.UserInfo.settings.binds.holdSit = ui.CheckBox(new Vector2(435f, 455f), Main.UserInfo.settings.binds.holdSit, new Rect(40f, 0f, 600f, 50f), Language.SettingsSit, 16, "#dfdfdf");
			Main.UserInfo.settings.binds.holdWalk = ui.CheckBox(new Vector2(305f, 455f), Main.UserInfo.settings.binds.holdWalk, new Rect(40f, 0f, 600f, 50f), Language.SettingsWalk, 16, "#dfdfdf");
			controlsScroll = ui.BeginScrollView(new Rect(22f, 80f, gui.server_window[11].width + 19, 330f), controlsScroll, new Rect(0f, 0f, gui.server_window[11].width - 20, (indexKey + 2f) * (float)(gui.server_window[11].height + 1)));
			indexKey = 0f;
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMoveForward, ref Main.UserInfo.settings.binds.up);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMoveBack, ref Main.UserInfo.settings.binds.down);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMoveLeft, ref Main.UserInfo.settings.binds.left);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMoveRight, ref Main.UserInfo.settings.binds.right);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsJump, ref Main.UserInfo.settings.binds.jump);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsWalk, ref Main.UserInfo.settings.binds.walk);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsSit, ref Main.UserInfo.settings.binds.sit);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsFire, ref Main.UserInfo.settings.binds.fire);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsAim, ref Main.UserInfo.settings.binds.aim);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsRecharge, ref Main.UserInfo.settings.binds.reload);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsGrenade, ref Main.UserInfo.settings.binds.grenade);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsKnife, ref Main.UserInfo.settings.binds.knife);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsFireMode, ref Main.UserInfo.settings.binds.burst);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsSwitchWeapon, ref Main.UserInfo.settings.binds.toggle);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsSelectPistol, ref Main.UserInfo.settings.binds.pistol);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsSelectMainWeapon, ref Main.UserInfo.settings.binds.weapon);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsUse, ref Main.UserInfo.settings.binds.interaction);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsCallSonar, ref Main.UserInfo.settings.binds.support);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsCallMortarStrike, ref Main.UserInfo.settings.binds.mortar);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsUseSpecEquipment, ref Main.UserInfo.settings.binds.clanSpecialAbility);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsHideShowInterface, ref Main.UserInfo.settings.binds.hideInterface);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMatchStatistics, ref Main.UserInfo.settings.binds.statistics);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsExitToMainMenu, ref Main.UserInfo.settings.binds.menu);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsFullScreen, ref Main.UserInfo.settings.binds.fullscreen);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsTeamChange, ref Main.UserInfo.settings.binds.teamChoose);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsTeamMessage, ref Main.UserInfo.settings.binds.talkTeam);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsMessageToAll, ref Main.UserInfo.settings.binds.talkAll);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsRadioCommand, ref Main.UserInfo.settings.binds.radio);
			SimpleKey(new Vector2(0f, 0f + (float)(gui.server_window[11].height + 3) * indexKey), Language.SettingsScreenshot, ref Main.UserInfo.settings.binds.screenshot);
			ui.EndScrollView();
		}
		else if (settingsState == SettingsState.NETWORK)
		{
			if (controller.Prepared)
			{
				int num = 200;
				int num2 = 22;
				int num3 = 30;
				ui.Picture(new Vector2(num2, num), gui.server_window[11]);
				ui.TextField(new Rect(num3, num, 600f, 50f), Language.UnityCaching, 16, "#62aeea");
				CVars.UseUnityCache = ui.CheckBox(new Vector2(630f, num + 2), CVars.UseUnityCache, new Rect(40f, 0f, 600f, 50f), string.Empty, 16, "#dfdfdf");
				if (CVars.UseUnityCache)
				{
					int num4 = num + 50;
					int num5 = num4 + 50;
					int num6 = 250;
					int num7 = 510;
					ui.Picture(new Vector2(num2, num4), gui.server_window[11]);
					ui.Picture(new Vector2(num2, num5), gui.server_window[11]);
					ui.TextField(new Rect(num3, num4, 600f, 50f), Language.WeaponSizeLoaded, 16, "#62aeea");
					ui.TextField(new Rect(num3, num5, 600f, 50f), Language.MapsSizeLoaded, 16, "#62aeea");
					string totalWeaponsSizeStr = controller.TotalWeaponsSizeStr;
					string weaponsSizeDownloadedStr = controller.WeaponsSizeDownloadedStr;
					string totalMapsSizeStr = controller.TotalMapsSizeStr;
					string mapsSizeDownloadedStr = controller.MapsSizeDownloadedStr;
					ui.TextField(new Rect(num7, num4 + 4, 400f, 200f), weaponsSizeDownloadedStr + "kb / " + Language.SizeTotal + totalWeaponsSizeStr + "kb", 15, "#9d9d9d");
					ui.TextField(new Rect(num7, num5 + 4, 400f, 200f), mapsSizeDownloadedStr + "kb / " + Language.SizeTotal + totalMapsSizeStr + "kb", 15, "#9d9d9d");
					if (ui.Button(new Vector2(num6, num4 + 2), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.DownloadAllWeapons, 15, "#adb0af").Clicked)
					{
						if (controller.TotalWeaponsSize > controller.WeaponsSizeDownloaded)
						{
							SingletoneForm<Loader>.Instance.DownloadAllWeapons();
							EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadWeapons, PopupState.precentageWeaponsProgress, isError: false, Closable: true, "CancelDownload", string.Empty));
						}
						else
						{
							EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, string.Empty, Language.WeaponsLoaded, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
						}
					}
					if (ui.Button(new Vector2(num6, num5 + 2), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.DownloadAllMaps, 15, "#adb0af").Clicked)
					{
						if (controller.TotalMapsSize > controller.MapsSizeDownloaded)
						{
							SingletoneForm<Loader>.Instance.DownloadAllMaps();
							EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadMaps, PopupState.precentageMapsProgress, isError: false, Closable: true, "CancelDownload", string.Empty));
						}
						else
						{
							EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, string.Empty, Language.MapsLoaded, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
						}
					}
				}
			}
		}
		else if (settingsState == SettingsState.BONUSES)
		{
			ui.DrawTexture(new Rect((rect.width - (float)HopsLogo.width) / 2f - 50f, 80f, HopsLogo.width, HopsLogo.height), HopsLogo);
			ui.TextField(new Rect(-50f, 200f, rect.width, 20f), Language.SettingsHopsBonus, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			Texture2D texture2D = gui.settings_window[0];
			Texture2D over = gui.settings_window[1];
			Rect rect2 = new Rect((rect.width - (float)texture2D.width) / 2f - 50f, 225f, texture2D.width, texture2D.height);
			ui.TextField(rect2, Main.UserInfo.HopsSecretKey, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			if (ui.Button(new Vector2(rect2.x, rect2.y), texture2D, over, null, string.Empty).Clicked)
			{
				TextEditor textEditor = new TextEditor();
				textEditor.content = new UiContent(Main.UserInfo.HopsSecretKey);
				textEditor.SelectAll();
				textEditor.Copy();
			}
			ui.TextField(new Rect(-50f, 255f, rect.width, 20f), Language.SettingsHopsBonusHint, 12, "#00FF00", TextAnchor.MiddleCenter);
			if (!string.IsNullOrEmpty(Main.UserInfo.HopsRoulettePrizeKey))
			{
				rect2.y += 85f;
				ui.TextField(new Rect(-50f, 285f, rect.width, 20f), Language.SettingsHopsKey, 16, "#FFFFFF", TextAnchor.MiddleCenter);
				ui.TextField(rect2, Main.UserInfo.HopsRoulettePrizeKey, 16, "#FFFFFF", TextAnchor.MiddleCenter);
				if (ui.Button(new Vector2(rect2.x, rect2.y), texture2D, over, null, string.Empty).Clicked)
				{
					TextEditor textEditor2 = new TextEditor();
					textEditor2.content = new UiContent(Main.UserInfo.HopsRoulettePrizeKey);
					textEditor2.SelectAll();
					textEditor2.Copy();
				}
				ui.TextField(new Rect(-50f, 340f, rect.width, 20f), Language.SettingsHopsBonusHint, 12, "#00FF00", TextAnchor.MiddleCenter);
				if (ui.Button(new Vector2(252f, 360f), gui.mainMenuButtons[0], gui.mainMenuButtons[1], gui.mainMenuButtons[1], Language.HopsActivationInstruction, 14).Clicked)
				{
					Godot.OS.ShellOpen(CVars.HopsActivationInstructionUrl);
				}
			}
		}
		if (ui.Button(new Vector2(608f, 23f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			settingsState = SettingsState.GAME;
			Hide();
			if (!nickAvailable)
			{
				nick = Main.UserInfo.nick;
			}
		}
		ui.EndGroup();
		ui.EndGroup();
	}

	private void SettingNickColorZone()
	{
		ui.Label(new Rect(590f, 54f, 100f, 50f), Language.ChangeNickColor, ClanSystemWindow.I.Styles.styleGrayLabel);
		_tmpStyle.textColor = ClanSystemWindow.I.Styles.styleGrayLabel.normal.textColor;
		ClanSystemWindow.I.Styles.styleGrayLabel.normal.textColor = _tmpStyle.textColor;
		if (ui.Button(new Vector2(577f, 95f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Globals.I.buyNickColorChangePrice + "    .", 16, "#fac321", TextAnchor.MiddleCenter, null, null, gui.hoverSoundPrefab, gui.clickSoundPrefab).Clicked && !Main.IsGameLoaded)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.SettingsBuyColorChange, string.Empty, () =>
			{
			}, PopupState.buyNickColorCnage, false, true));
		}
		ui.Picture(new Vector2(577 + gui.server_window[14].width / 2 + 6, 98f), gui.gldIcon);
	}

	private bool MakeCheckBox(string description, Vector2 firstColumnInitialPosition, UserGraphics settingsGraphics, Rect groupRect, int textSize = 16, string textColor = "#dfdfdf")
	{
		return ui.CheckBox(firstColumnInitialPosition, settingsGraphics.ShowingContractProgress, groupRect, description, textSize, textColor);
	}

	private Vector2 makeNextCheckBoxCoordinates(ref Vector2 vector, int yStep = 30)
	{
		vector.y += yStep;
		return vector;
	}

	private void allocateCheckBoxes(ref bool[] boxValue, string[] boxName, int yPosition = 185, int yStep = 30, int numberOfBoxesInColumn = 6)
	{
		if (boxValue.Length == boxName.Length)
		{
			int num = 110;
			for (int i = 0; i < boxValue.Length; i++)
			{
				boxValue[i] = ui.CheckBox(new Vector2(num, yPosition), boxValue[i], new Rect(40f, 0f, 600f, 50f), boxName[i], 16, "#dfdfdf");
				if (i == numberOfBoxesInColumn - 1)
				{
					yPosition = 185;
					num = 450;
				}
				else
				{
					yPosition += yStep;
				}
			}
		}
		else
		{
			CW.Port.Log.Info("not equal number of checkboxes and their names");
		}
	}

	private void SaveSettings()
	{
		if (nickAvailable && nickError == Language.SettingsNickAllow && Main.UserInfo.nickChange > 0)
		{
			nick = nick.Replace("\n", string.Empty);
			Main.UserInfo.nick = nick;
			--Main.UserInfo.nickChange;
		}
		Main.UserInfo.settings.SaveLocal();
		Main.AddDatabaseRequest<SaveProfile>(new object[0]);
	}

	private void cancelReceive()
	{
		if (!controller.Prepared)
		{
			controller.cancelReceive();
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.ReceivingInformation, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		}
	}
}
