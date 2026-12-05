using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Assets.Scripts.Camouflage;
using CWGUInamespace.Tutor;
using LeagueGUI;
using CW.Port;
using CW.UI;
using namespaceMainGUI;

[AddComponentMenu("Scripts/GUI/MainGUI")]
internal class MainGUI : Form
{
	/// the native draw target for the converted menu drawing (CW.UI.UiDraw.Current)
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	internal class Settings
	{
		public Color Color;

		public Font Font;
	}

	private const float MasteringOpenedCooldown = 1f;

	public static MainGUI Instance = null;

	public LeagueWindow League = new LeagueWindow();

	public TutorContainer tutor = new TutorContainer();

	public Package package = new Package();

	public PremiumPackage premiumPackage = new PremiumPackage();

	public ButtonTextures boxbutton = new ButtonTextures();

	private bool showedTutor = true;

	public bool tutorialComplete = true;

	private Texture2D tutorialWtaskIcon;

	private Alpha backgroundAlpha = new Alpha();

	/// widescreen: the left column sits `menuSpread` px left of the original 800x600 layout and the weapon zone `menuSpread`
	/// px right of it. The master group is widened by menuSpread on both sides (groups clip), so the left column keeps its
	/// coordinates and every weapon-zone group adds weaponShift = 2 * menuSpread. Both are 0 on a 4:3-ish window.
	private float menuSpread;

	private float weaponShift => menuSpread * 2f;

	/// vertical offset of the whole menu (art, master group, premium banner). The banner hangs 604..718 px below the master
	/// group's top, so with it shown the stack (tabs at 9 .. banner bottom at 718) is centred instead of just the 600 px group.
	private float menuDy;

	internal float MenuSpread => menuSpread;

	internal float MenuDy => menuDy;

	public Texture2D binoculars;

	public Texture2D binocularsMarker;

	public Texture2D PassViewOn;

	public Texture2D PassViewOff;

	public Texture2D SwitchLanguageSub;

	public Texture2D SwitchLanguageIdle;

	public Texture2D SwitchLanguageOver;

	public Texture2D SwitchLanguagePressed;

	public Material additive;

	public Material radar;

	public Font fontDNC57;

	public Font fontMicra;

	public Font fontTahoma;

	public UiSkin skin;

	public RenderTexture weaponViewer;

	public RenderTexture masteringWeaponViewer;

	public RenderTexture CharacterViewer;

	public Texture2D Crown;

	public Texture2D cr_BIG;

	public Texture2D sp_small;

	public Texture2D wtask_popup;

	public Texture2D red;

	public Texture2D green;

	public Texture2D black;

	public Texture2D white;

	public Texture2D blue;

	public Texture2D yellow;

	public Texture2D orange;

	public Texture2D locked;

	public Texture2D crIcon;

	public Texture2D gldIcon;

	public Texture2D bgIcon;

	public Texture2D spIcon_med;

	public Texture2D invisible;

	public Texture2D weapon_info;

	public Texture2D games_bg;

	public Texture2D xp_progressbar;

	public Texture2D char_progressbar;

	public Texture2D blue_progressbar;

	public Texture2D background;

	public Texture2D StandaloneBackground;

	public Texture2D weapon_set_background;

	public Texture2D weapon_set_background_locked;

	public Texture2D fastgame;

	public Texture2D[] TabSetButton;

	public Texture2D[] mainmenu_skillbut;

	public string[] rank_text;

	public Texture2D[] premuim_buttons;

	public Texture2D[] mainMenuButtons;

	public Texture2D[] kitMenuButtons;

	public Texture2D[] edit_button;

	public Texture2D[] weapon_sets_locked;

	public Texture2D[] rank_icon;

	public Texture2D[] packages_icon;

	public Texture2D[] wtask_icon;

	public Texture2D[] wtask_pp;

	public Texture2D[] wtask_button;

	public Texture2D[] pistol_button;

	public Texture2D[] pp_button;

	public Texture2D[] rifle_button;

	public Texture2D[] wtask_rifle;

	public Texture2D[] wtask_gear;

	public Texture2D[] server_window;

	public Texture2D[] settings_window;

	public Texture2D[] repair;

	public Texture2D[] WeaponView;

	public AudioClip hoverSoundPrefab;

	public AudioClip clickSoundPrefab;

	public AudioClip error_sound;

	public AudioClip repair_sound;

	public AudioClip buy_sound;

	public AudioClip modEquipClickSoundPrefab;

	public AudioClip pistolEquipClickSoundPrefab;

	public AudioClip gunEquipClickSoundPrefab;

	public Texture2D[] weapon_locked;

	public Texture2D[] weapon_unlocked;

	public Texture2D[] weapon_wtask;

	public Texture2D[] weapon_wtask_inc;

	public Texture2D[] weapon_back;

	public Texture2D server_hint;

	public Texture2D blockedSets;

	public Texture2D[] weaponFrames;

	public Texture2D[] wtaskBuy;

	public Texture2D[] FullScreenButton;

	public Texture2D discountbar;

	public Texture2D sprint;

	public Texture2D KrutilkaSmall;

	public Texture2D CamoBack;

	public Texture2D slide1;

	public Texture2D slide2;

	public Material mat;

	public Texture2D[] radioChat;

	public Texture2D[] closeSmallButton;

	public Texture2D RouletteIcon;

	public UiStyle RouletteStyle;

	public UiStyle LabelWhite14MC;

	public UiStyle RepairButton;

	public Texture2D YellowGlow;

	[HideInInspector]
	public bool disableSelection;

	public Texture2D[] masteringTextures;

	internal CarrierGUI _carrierGui;

	private MasteringGUI _masteringGui;

	internal CamouflageGUI CamouflageGui;

	public Texture2D[] SocialNetIcons;

	private float lastTimeServerListUpdate;

	private bool drawPackages;

	private bool isClicked;

	private int ContractsHint = -1;

	private string contractReward = string.Empty;

	private string contractDescription = string.Empty;

	private Texture2D contractRewardType;

	[HideInInspector]
	public bool globalHover;

	private ButtonState secondary;

	private ButtonState primary;

	[HideInInspector]
	public bool onHoverWeaponInSet;

	[HideInInspector]
	public int textMaxSize = 16;

	[HideInInspector]
	public bool isDoubleClick;

	[HideInInspector]
	public Vector2 upper = Vector2.zero;

	private bool wtask_mode_on;

	[HideInInspector]
	public bool wtask_mode_weapstate;

	private WeaponInfo weapState;

	[HideInInspector]
	public WeaponInfo newWeapState;

	public int SelectedSet;

	private Rect tmpRect = new Rect(115f, 49f, 50f, 7f);

	[HideInInspector]
	public Alpha weapHelpAlpha = new Alpha();

	[HideInInspector]
	public Vector2 weapHelpMousePos = Vector2.zero;

	private bool disabled;

	private List<Vector2> lastUpper = new List<Vector2>();

	private Color accumColor = Color.white;

	private List<Color> lastColors = new List<Color>();

	private GraphicValue dblGNAME = new GraphicValue();

	private bool editText;

	private Vector3 prevMousePos = Vector3.zero;

	private static Dictionary<string, Settings> setts = new Dictionary<string, Settings>();

	internal string _passwordTextColor = "#FFFFFF";

	public UiStyle testStyle = new UiStyle();

	private int focusedWindow = -1;

	private UiContent cacheGUIContent = new UiContent();

	private bool _alreadyQuit;

	public bool IsWeaponViewerClicked;

	private float _timeSinceMasteringOpened;

	private ButtonState _masteringButtonState;

	public bool MasteringBtnClicked;

	private Rect _adRect;

	private UiStyle _adStyle;

	private Texture2D _adTex;

	private int _currentSuitIndex = -1;

	private UserInfo Info => Main.UserInfo;

	public SuitInfo currentSuit => Info.suits[CurrentSuitIndex];

	public int FocusedWindow => focusedWindow;

	public Color color
	{
		get
		{
			return accumColor;
		}
		set
		{
			UiState.color = accumColor * value;
		}
	}

	public Vector2 cursorPosition => new Vector2(CW.Port.GameInput.mousePosition.x, (float)CW.Port.Display.height - CW.Port.GameInput.mousePosition.y);

	public Vector2 cursorPositionPrev => new Vector2(prevMousePos.x, (float)CW.Port.Display.height - prevMousePos.y);

	private bool LeagueAvailableByLevel
	{
		get
		{
			if (Main.UserInfo.Permission >= EPermission.Admin)
			{
				return true;
			}
			return CVars.LeagueLevel >= 0 && Main.UserInfo.PlayerLevel >= CVars.LeagueLevel;
		}
	}

	public override int Width => 800;

	public override int Height => 600;

	public int CurrentSuitIndex
	{
		get
		{
			if (_currentSuitIndex < 0)
			{
				_currentSuitIndex = Info.suitNameIndex;
			}
			return _currentSuitIndex;
		}
		private set
		{
			_currentSuitIndex = value;
		}
	}

	private void OnApplicationQuit()
	{
		if (LeagueWindow.I.topFrame.Searching && !SearchFrame.Accepted)
		{
			ClientLeagueSystem.SendCancelRequest();
		}
	}

	internal Settings GetSettings(string textColor)
	{
		if (!setts.TryGetValue(textColor, out var value))
		{
			value = new Settings();
			value.Font = fontDNC57;
			if (textColor.Length > 7)
			{
				switch (textColor[8])
				{
				case 'D':
					value.Font = fontDNC57;
					break;
				case 'T':
					value.Font = fontTahoma;
					break;
				case 'M':
					value.Font = fontMicra;
					break;
				case 'A':
					value.Font = null;
					break;
				}
			}
			float num = Convert.ToInt32(textColor.Substring(1, 2), 16);
			float num2 = Convert.ToInt32(textColor.Substring(3, 2), 16);
			float num3 = Convert.ToInt32(textColor.Substring(5, 2), 16);
			value.Color = new Color(num / 256f, num2 / 256f, num3 / 256f);
			setts.Add(textColor, value);
		}
		return value;
	}

	private ButtonState IncrementedHeightButton(ref Vector2 pos, Texture2D idle = null, Texture2D over = null, Texture2D selected = null, string text = "", int textSize = 24, string textColor = "#ffffff", TextAnchor anchor = TextAnchor.MiddleCenter, ButtonState? state = null, Vector2? scale = null, AudioClip hoverSound = null, AudioClip clickSound = null, int step = 24)
	{
		ButtonState result = ui.Button(pos, idle, over, selected, text, textSize, textColor, anchor, state, scale, hoverSound, clickSound);
		pos.y += step;
		return result;
	}

	private void TextFieldWeaponPopup(Rect rect, float modVal, float skillVal, float baseVal, bool invert = false, bool cap = false, bool shiftBase = false)
	{
		if (baseVal < 1f)
		{
			baseVal = 1f;
		}
		if (cap && baseVal > 100f)
		{
			baseVal = 100f;
		}
		modVal = Godot.Mathf.Round(modVal);
		skillVal = Godot.Mathf.Round(skillVal);
		baseVal = Godot.Mathf.Round(baseVal);
		float num = baseVal + modVal + skillVal;
		if (num <= 0f)
		{
			num = 1f;
		}
		ui.TextLabel(new Rect(rect.x - (float)((!shiftBase) ? 20 : 13), rect.y, rect.width, rect.height), baseVal, 9, "#808080_Tahoma", TextAnchor.UpperCenter);
		if (modVal == 0f && skillVal == 0f)
		{
			ui.TextLabel(rect, baseVal, 9, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
		}
		else if (!invert)
		{
			if (modVal > 0f && skillVal > 0f)
			{
				if (modVal > skillVal)
				{
					ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
				}
				else
				{
					ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
				}
			}
			else if (modVal > 0f && skillVal < 0f)
			{
				if (modVal + skillVal > 0f)
				{
					ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
				}
				else
				{
					ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
				}
			}
			else if (modVal < 0f && skillVal > 0f)
			{
				if (modVal + skillVal > 0f)
				{
					ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
				}
				else
				{
					ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
				}
			}
			else if ((modVal < 0f && skillVal == 0f) || (skillVal < 0f && modVal == 0f))
			{
				ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
			}
			else if (modVal > 0f && skillVal == 0f)
			{
				ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
			}
			else if (skillVal > 0f && modVal == 0f)
			{
				ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
			}
		}
		else if (modVal < 0f && skillVal < 0f)
		{
			if (modVal < skillVal)
			{
				ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
			}
			else
			{
				ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
			}
		}
		else if (modVal < 0f && skillVal > 0f)
		{
			if (modVal + skillVal > 0f)
			{
				ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
			}
			else
			{
				ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
			}
		}
		else if (modVal > 0f && skillVal < 0f)
		{
			if (modVal + skillVal < 0f)
			{
				ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
			}
			else
			{
				ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
			}
		}
		else if ((modVal > 0f && skillVal == 0f) || (skillVal > 0f && modVal == 0f))
		{
			ui.TextLabel(rect, num, 9, "#ad0505_Tahoma", TextAnchor.UpperCenter);
		}
		else if (modVal < 0f && skillVal == 0f)
		{
			ui.TextLabel(rect, num, 9, "#6daf07_Tahoma", TextAnchor.UpperCenter);
		}
		else if (skillVal < 0f && modVal == 0f)
		{
			ui.TextLabel(rect, num, 9, "#62aeea_Tahoma", TextAnchor.UpperCenter);
		}
	}

	public void WorkWithFocus(MonoEvented[] forms)
	{
		for (int num = forms.Length - 1; num >= 0; num--)
		{
			if (!(forms[num] is SpectactorGUI) && forms[num] is Form && forms[num].isRendering && (forms[num] as Form).FocusVisible && !forms[num].isGameHandler)
			{
				FocusWindow(forms[num].WindowID);
				break;
			}
		}
	}

	public void FocusWindow(int id)
	{
		focusedWindow = id;
	}

	public void UnFocusWindow(int id)
	{
		if (focusedWindow == id)
		{
			focusedWindow = -1;
		}
	}

	// the key event being dispatched (CW.UI.UiInput: Godot key events, one GUI pass each, as IMGUI's Event.current)
	public bool GetKeyDown(KeyCode code)
	{
		return CW.UI.UiInput.KeyDown(code);
	}

	public bool GetKey(KeyCode code)
	{
		return CW.UI.UiInput.Key(code);
	}

	public bool GetKeyUp(KeyCode code)
	{
		return CW.UI.UiInput.KeyUp(code);
	}

	public Vector2 WorldToScreen(Vector3 pos)
	{
		Vector3 vector = CameraListener.Camera.WorldToScreenPoint(pos);
		vector.y = (float)CW.Port.Display.height - vector.y;
		if (vector.z < 0f)
		{
			vector.x = (float)CW.Port.Display.width - vector.x;
			vector.y = (float)CW.Port.Display.width - vector.y;
		}
		if (vector.x > (float)CW.Port.Display.width)
		{
			vector.x = CW.Port.Display.width;
		}
		if (vector.x < 0f)
		{
			vector.x = 0f;
		}
		if (vector.y > (float)CW.Port.Display.height)
		{
			vector.y = CW.Port.Display.height;
		}
		if (vector.y < 0f)
		{
			vector.y = 0f;
		}
		return new Vector2(vector.x, vector.y);
	}

	public bool inRect(Rect rect, Vector2 upper, Vector2 mouseCursorRelative)
	{
		float num = rect.x + upper.x;
		float num2 = rect.y + upper.y;
		float num3 = num + rect.width;
		float num4 = num2 + rect.height;
		return mouseCursorRelative.x >= num && mouseCursorRelative.x <= num3 && mouseCursorRelative.y >= num2 && mouseCursorRelative.y <= num4;
	}

	public float CalcHeight(string text, float width, Font font, int fontSize)
	{
		UiState.skin.textArea.font = font;
		UiState.skin.textArea.fontSize = fontSize;
		cacheGUIContent.text = text;
		return UiState.skin.textArea.CalcHeight(cacheGUIContent, width);
	}

	public float CalcWidth(string text, Font font, int fontSize)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0f;
		}
		if (text.Length > 9 && text[0] == '[' && text[1] == '#')
		{
			text = text.Remove(0, 9);
		}
		UiState.skin.textArea.font = font;
		UiState.skin.textArea.fontSize = fontSize;
		cacheGUIContent.text = text;
		UiState.skin.textArea.CalcMinMaxWidth(cacheGUIContent, out var _, out var maxWidth);
		return maxWidth;
	}

	public string FormatedUserName(string FirstName, string LastName)
	{
		string empty = string.Empty;
		if (FirstName.Length != 0 && LastName.Length != 0)
		{
			return FirstName.Substring(0, 1) + ". " + LastName;
		}
		return FirstName + " " + LastName;
	}

	public void SecondsToStringHMS(int seconds, ref string str)
	{
		if (str.Length < 9)
		{
			str = "000:00:00";
		}
		int num = (int)((float)seconds / 3600f);
		int num2 = (int)((float)(seconds - num * 3600) / 60f);
		int num3 = seconds - num * 3600 - num2 * 60;
		str = $"{num}:{num2}:{num3}";
	}

	public string SecondsTostringDDHHMMSS(int seconds)
	{
		int num = seconds / 86400;
		seconds %= 86400;
		int num2 = seconds / 3600;
		seconds %= 3600;
		int num3 = seconds / 60;
		seconds %= 60;
		return ((num <= 0) ? string.Empty : (num + Language.D + " ")) + num2.ToString("D2") + Language.H + " " + num3.ToString("D2") + Language.M + " " + seconds.ToString("D2") + Language.S;
	}

	public string SecondsToStringHHHMMSS(int seconds)
	{
		int num = seconds / 3600;
		seconds %= 3600;
		int num2 = seconds / 60;
		seconds %= 60;
		return num.ToString("D2") + ":" + num2.ToString("D2") + ":" + seconds.ToString("D2");
	}

	public string SecondsToStringMS(int seconds)
	{
		int num = seconds / 60;
		seconds %= 60;
		return num.ToString("D2") + ":" + seconds.ToString("D2");
	}

	public string SecondsToStringMSS(int seconds)
	{
		int num = seconds / 60;
		seconds %= 60;
		return num.ToString("D1") + ":" + seconds.ToString("D2");
	}

	private void ShowHint(string description, string reward, Texture2D texture, int x = 0, int y = 0)
	{
		Color color = ui.color;
		float num = 0f;
		float num2 = 0f;
		if (description.Length > 0)
		{
			num = ui.CalcWidth(description, gui.fontTahoma, 9);
			num2 = ui.CalcHeight(description, num, gui.fontTahoma, 9);
			ui.color = new Color(1f, 1f, 1f, 0.95f);
			ui.PictureSized(new Vector2(x, y + 2), gui.black, new Vector2(num, (num2 - 3f) * 3f));
			ui.color = color;
			ui.TextLabel(new Rect(x, y, num, num2), description, 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
		}
		if (reward.Length > 0)
		{
			reward = Helpers.SeparateNumericString(reward);
			float num3 = ui.CalcWidth(Language.Reward + ": " + reward, fontTahoma, 9) + (float)texture.width;
			ui.TextLabel(new Rect((float)x + (num - num3) / 2f, (float)y + num2 + 5f, num, num2), Language.Reward + ": " + reward, 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
			ui.DrawTexture(new Rect((float)x + (num - num3) / 2f + ui.CalcWidth(Language.Reward + ": " + reward, fontTahoma, 9) - 4f, (float)y + num2 + 2f, texture.width, texture.height), texture);
		}
	}

	[Obfuscation(Exclude = true)]
	private void ShowMainGUI(object obj)
	{
		Show(0.5f, 0.15f);
		backgroundAlpha.Show(0.15f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideMainGUI(object obj)
	{
		backgroundAlpha.Hide(1f, 0f);
		Hide();
	}

	private void ShowWeaponInfo()
	{
		if (newWeapState == null && !weapHelpAlpha.Hiding)
		{
			weapHelpAlpha.Hide(0.15f, 0f);
		}
		else
		{
			weapState = newWeapState;
		}
		if (ui.disabled || weapState == null || (disableSelection && (!onHoverWeaponInSet || (currentSuit.primaryIndex == 127 && currentSuit.secondaryIndex == 127) || (currentSuit.primaryIndex != 127 && currentSuit.secondaryIndex != 127 && weapState != Info.weaponsStates[currentSuit.primaryIndex] && weapState != Info.weaponsStates[currentSuit.secondaryIndex]) || (currentSuit.primaryIndex != 127 && currentSuit.secondaryIndex == 127 && weapState != Info.weaponsStates[currentSuit.primaryIndex]) || (currentSuit.primaryIndex == 127 && currentSuit.secondaryIndex != 127 && weapState != Info.weaponsStates[currentSuit.secondaryIndex]))))
		{
			return;
		}
		float num = ((float)weapState.CurrentWeapon.durability - weapState.repair_info) / (float)weapState.CurrentWeapon.durability;
		if (weapState.isUndestructable)
		{
			num = 1f;
		}
		if (wtask_mode_weapstate)
		{
			ui.color = new Color(1f, 1f, 1f, weapHelpAlpha.visibility);
			if (weapHelpMousePos.x >= (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y >= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(weapHelpMousePos.x - (float)wtask_popup.width, (float)CW.Port.Display.height - weapHelpMousePos.y, wtask_popup.width, wtask_popup.height));
			}
			else if (weapHelpMousePos.x <= (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y >= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(weapHelpMousePos.x, (float)CW.Port.Display.height - weapHelpMousePos.y, wtask_popup.width, wtask_popup.height));
			}
			else if (weapHelpMousePos.x >= (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y <= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(weapHelpMousePos.x - (float)wtask_popup.width, (float)CW.Port.Display.height - weapHelpMousePos.y - (float)wtask_popup.height, wtask_popup.width, wtask_popup.height));
			}
			else
			{
				ui.BeginGroup(new Rect(weapHelpMousePos.x, (float)CW.Port.Display.height - weapHelpMousePos.y - (float)wtask_popup.height, wtask_popup.width, wtask_popup.height));
			}
			ui.Picture(new Vector2(0f, 0f), wtask_popup);
			ui.TextLabel(new Rect(132f, 43f, 80f, 18f), Language.Accuracy, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(132f, 59f, 80f, 18f), Language.Impact, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(132f, 75f, 80f, 18f), Language.Mobility, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(132f, 91f, 80f, 18f), Language.Damage, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(132f, 106f, 80f, 18f), Language.Penetration, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(10f, 13f, weapon_info.width, 50f), weapState.CurrentWeapon.WtaskGearName, 16, "#000000", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(10f, 12f, weapon_info.width, 50f), weapState.CurrentWeapon.WtaskGearName, 16, "#FFFFFF", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(110f, 130f, 210f, 190f), weapState.CurrentWeapon.WtaskGearDesc, 9, "#c1c1c1_Tahoma");
			ui.TextLabel(new Rect(0f, 216f, wtask_popup.width, 20f), Language.Objective + ":", 17, "#ffffff", TextAnchor.MiddleCenter);
			ui.TextLabel(new Rect(0f, 240f, wtask_popup.width, 20f), weapState.CurrentWeapon.WtaskDescription, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			ui.Picture(new Vector2(18f, 126f), wtask_gear[weapState.CurrentWeapon.WtaskGearID]);
			float num2 = ((!Utility.IsModableWeapon(weapState.CurrentWeapon.type)) ? weapState.CurrentWeapon.UiModAccuracy : weapState.CurrentWeapon.ModAccuracyProcBonus);
			if (Math.Abs(num2) > 0f)
			{
				ui.TextLabel(new Rect(183f, 40f, 50f, 20f), num2.ToString("+#;-#;0"), 9, (!(num2 < 0f)) ? "#96ff00_Tahoma" : "#d60000_Tahoma", TextAnchor.MiddleRight);
			}
			else
			{
				ui.TextLabel(new Rect(183f, 40f, 50f, 20f), "---", 9, "#989898_Tahoma", TextAnchor.MiddleRight);
			}
			num2 = ((!Utility.IsModableWeapon(weapState.CurrentWeapon.type)) ? weapState.CurrentWeapon.UiModRecoil : weapState.CurrentWeapon.ModRecoilProcBonus);
			if (Math.Abs(num2) > 0f)
			{
				ui.TextLabel(new Rect(183f, 57f, 50f, 20f), num2.ToString("+#;-#;0"), 9, (!(num2 < 0f)) ? "#96ff00_Tahoma" : "#d60000_Tahoma", TextAnchor.MiddleRight);
			}
			else
			{
				ui.TextLabel(new Rect(183f, 57f, 50f, 20f), "---", 9, "#989898_Tahoma", TextAnchor.MiddleRight);
			}
			num2 = ((!Utility.IsModableWeapon(weapState.CurrentWeapon.type)) ? weapState.CurrentWeapon.UiModMobility : weapState.CurrentWeapon.ModMobilityProcBonus);
			if (Math.Abs(num2) > 0f)
			{
				ui.TextLabel(new Rect(183f, 73f, 50f, 20f), num2.ToString("+#;-#;0"), 9, (!(num2 < 0f)) ? "#96ff00_Tahoma" : "#d60000_Tahoma", TextAnchor.MiddleRight);
			}
			else
			{
				ui.TextLabel(new Rect(183f, 73f, 50f, 20f), "---", 9, "#989898_Tahoma", TextAnchor.MiddleRight);
			}
			num2 = ((!Utility.IsModableWeapon(weapState.CurrentWeapon.type)) ? weapState.CurrentWeapon.UiModDamage : weapState.CurrentWeapon.ModDamageProcBonus);
			if (Math.Abs(num2) > 0f)
			{
				ui.TextLabel(new Rect(183f, 89f, 50f, 20f), num2.ToString("+#;-#;0"), 9, (!(num2 < 0f)) ? "#96ff00_Tahoma" : "#d60000_Tahoma", TextAnchor.MiddleRight);
			}
			else
			{
				ui.TextLabel(new Rect(183f, 89f, 50f, 20f), "---", 9, "#989898_Tahoma", TextAnchor.MiddleRight);
			}
			num2 = ((!Utility.IsModableWeapon(weapState.CurrentWeapon.type)) ? weapState.CurrentWeapon.UiModPenetration : weapState.CurrentWeapon.ModPierceProcBonus);
			if (Math.Abs(num2) > 0f)
			{
				ui.TextLabel(new Rect(183f, 104f, 50f, 20f), num2.ToString("+#;-#;0"), 9, (!(num2 < 0f)) ? "#96ff00_Tahoma" : "#d60000_Tahoma", TextAnchor.MiddleRight);
			}
			else
			{
				ui.TextLabel(new Rect(183f, 104f, 50f, 20f), "---", 9, "#989898_Tahoma", TextAnchor.MiddleRight);
			}
			if (weapState.wtaskUnlocked && weapState.Unlocked)
			{
				ui.ProgressDoubleTextured(new Vector2(20f, 275f), 300f, 1f, wtask_icon[1], wtask_icon[2], wtask_icon[4], wtask_icon[5]);
				ui.TextLabel(new Rect(1f, 270f, wtask_popup.width, 20f), Language.Completed + "!", 14, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(0f, 270f, wtask_popup.width, 20f), Language.Completed + "!", 14, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			else
			{
				ui.ProgressDoubleTextured(new Vector2(20f, 275f), 300f, weapState.wtaskProgress, wtask_icon[1], wtask_icon[2], wtask_icon[4], wtask_icon[5]);
				ui.TextLabel(new Rect(0f, 271f, wtask_popup.width, 20f), weapState.wtaskCurrent.ToString("F0") + "/" + weapState.CurrentWeapon.wtask.count, 14, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(0f, 270f, wtask_popup.width, 20f), weapState.wtaskCurrent.ToString("F0") + "/" + weapState.CurrentWeapon.wtask.count, 14, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			ui.EndGroup();
			ui.color = new Color(1f, 1f, 1f, 1f);
			return;
		}
		ui.color = new Color(1f, 1f, 1f, weapHelpAlpha.visibility);
		if (weapHelpMousePos.x >= (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y >= (float)(CW.Port.Display.height / 2))
		{
			ui.BeginGroup(new Rect(weapHelpMousePos.x - (float)weapon_info.width, (float)CW.Port.Display.height - weapHelpMousePos.y, weapon_info.width, weapon_info.height));
		}
		else if (weapHelpMousePos.x < (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y > (float)(CW.Port.Display.height / 2))
		{
			ui.BeginGroup(new Rect(weapHelpMousePos.x, (float)CW.Port.Display.height - weapHelpMousePos.y, weapon_info.width, weapon_info.height));
		}
		else if (weapHelpMousePos.x > (float)(CW.Port.Display.width / 2) && weapHelpMousePos.y < (float)(CW.Port.Display.height / 2))
		{
			ui.BeginGroup(new Rect(weapHelpMousePos.x - (float)weapon_info.width, (float)CW.Port.Display.height - weapHelpMousePos.y - (float)weapon_info.height, weapon_info.width, weapon_info.height));
		}
		else
		{
			ui.BeginGroup(new Rect(weapHelpMousePos.x, (float)CW.Port.Display.height - weapHelpMousePos.y - (float)weapon_info.height, weapon_info.width, weapon_info.height));
		}
		if (weapState.Unlocked && (Info.suits[(int)Info.suitNameIndex].GetWtask((int)weapState.CurrentWeapon.type) || Utility.IsModableWeapon((int)weapState.CurrentWeapon.type)))
		{
			bool flag = Utility.IsModableWeapon((int)weapState.CurrentWeapon.type);
			ui.Picture(new Vector2(0f, 0f), weapon_info);
			ui.TextLabel(new Rect(25f, 12f, weapon_info.width, 50f), (!flag) ? weapState.CurrentWeapon.WtaskName : weapState.CurrentWeapon.Name, 16, "#000000");
			ui.TextLabel(new Rect(25f, 11f, weapon_info.width, 50f), (!flag) ? weapState.CurrentWeapon.WtaskName : weapState.CurrentWeapon.Name);
			tmpRect.Set(115f, 49f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseAccuracyProc, weapState.CurrentWeapon.ModAccuracyProcBonus, weapState.CurrentWeapon.SkillAccuracyProcBonus, invert: false, num);
			tmpRect.Set(115f, 65f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseRecoilProc, weapState.CurrentWeapon.ModRecoilProcBonus, weapState.CurrentWeapon.SkillRecoilProcBonus, invert: true, 1f);
			tmpRect.Set(115f, 81f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseDamageProc, weapState.CurrentWeapon.ModDamageProcBonus, weapState.CurrentWeapon.SkillDamageProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 97f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseFirerateProc, weapState.CurrentWeapon.ModFirerateProcBonus, weapState.CurrentWeapon.SkillFirerateProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 113f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseMobilityProc, weapState.CurrentWeapon.ModMobilityProcBonus, weapState.CurrentWeapon.SkillMobilityProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 129f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseReloadSpeedProc, weapState.CurrentWeapon.ModReloadSpeedProcBonus, weapState.CurrentWeapon.SkillReloadSpeedProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 177f, 70f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BasePierceProc, weapState.CurrentWeapon.ModPierceProcBonus, weapState.CurrentWeapon.SkillPierceProcBonus, invert: false, 1f);
			ui.TextLabel(new Rect(20f, 205f, 220f, 190f), (!flag) ? weapState.CurrentWeapon.WtaskInfo : weapState.CurrentWeapon.Info, 9, "#c1c1c1_Tahoma");
			ui.TextLabel(new Rect(245f, 260f, 80f, 30f), (!weapState.CurrentWeapon.isPremium || weapState.CurrentWeapon.forceEnableWtask) ? (weapState.wtaskProgress100 + "%") : Language.No, 20, "#62aeea", TextAnchor.UpperCenter);
			TextFieldWeaponPopup(new Rect(240f, 44f, 138f, 30f), weapState.CurrentWeapon.ModAccuracyProcBonus, weapState.CurrentWeapon.SkillAccuracyProcBonus * num, weapState.CurrentWeapon.BaseAccuracyProc * num, invert: false, cap: true);
			TextFieldWeaponPopup(new Rect(240f, 60f, 138f, 30f), weapState.CurrentWeapon.ModRecoilProcBonus, weapState.CurrentWeapon.SkillRecoilProcBonus, weapState.CurrentWeapon.BaseRecoilProc, invert: true);
			TextFieldWeaponPopup(new Rect(240f, 76f, 138f, 30f), weapState.CurrentWeapon.ModDamageProcBonus, weapState.CurrentWeapon.SkillDamageProcBonus, weapState.CurrentWeapon.BaseDamageProc);
			TextFieldWeaponPopup(new Rect(240f, 92f, 138f, 30f), weapState.CurrentWeapon.ModFirerateProcBonus, weapState.CurrentWeapon.SkillFirerateProcBonus, weapState.CurrentWeapon.BaseFirerateProc);
			TextFieldWeaponPopup(new Rect(240f, 108f, 138f, 30f), weapState.CurrentWeapon.ModMobilityProcBonus, weapState.CurrentWeapon.SkillMobilityProcBonus, weapState.CurrentWeapon.BaseMobilityProc);
			TextFieldWeaponPopup(new Rect(240f, 124f, 138f, 30f), weapState.CurrentWeapon.ModReloadSpeedProcBonus, weapState.CurrentWeapon.SkillReloadSpeedProcBonus, weapState.CurrentWeapon.BaseReloadSpeedProc);
			TextFieldWeaponPopup(new Rect(137f, 172f, 138f, 30f), weapState.CurrentWeapon.ModPierceProcBonus, weapState.CurrentWeapon.SkillPierceProcBonus, weapState.CurrentWeapon.BasePierceProc, invert: false, cap: false, shiftBase: true);
			ui.TextFieldfloat(new Rect(201f, 148f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.BaseDamageProc + weapState.CurrentWeapon.SkillDamageProcBonus + weapState.CurrentWeapon.ModDamageProcBonus), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(201f, 166f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.distanceReducerE2 * (weapState.CurrentWeapon.BaseDamageProc + weapState.CurrentWeapon.SkillDamageProcBonus + weapState.CurrentWeapon.ModDamageProcBonus)), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(227f, 180f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.DamageReduceDistanceMin), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(263f, 180f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.DamageReduceDistanceMax), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
		}
		else
		{
			ui.Picture(new Vector2(0f, 0f), weapon_info);
			ui.TextLabel(new Rect(25f, 12f, weapon_info.width, 50f), weapState.CurrentWeapon.Name, 16, "#000000");
			ui.TextLabel(new Rect(25f, 11f, weapon_info.width, 50f), weapState.CurrentWeapon.Name);
			tmpRect.Set(115f, 49f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseAccuracyProc, 0f, weapState.CurrentWeapon.SkillAccuracyProcBonus, invert: false, num);
			tmpRect.Set(115f, 65f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseRecoilProc, 0f, weapState.CurrentWeapon.SkillRecoilProcBonus, invert: true, 1f);
			tmpRect.Set(115f, 81f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseDamageProc, 0f, weapState.CurrentWeapon.SkillDamageProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 97f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseFirerateProc, 0f, weapState.CurrentWeapon.SkillFirerateProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 113f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseMobilityProc, 0f, weapState.CurrentWeapon.SkillMobilityProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 129f, 165f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BaseReloadSpeedProc, 0f, weapState.CurrentWeapon.SkillReloadSpeedProcBonus, invert: false, 1f);
			tmpRect.Set(115f, 177f, 70f, 7f);
			ui.ProgressBarWeaponParam(ref tmpRect, weapState.CurrentWeapon.BasePierceProc, 0f, weapState.CurrentWeapon.SkillPierceProcBonus, invert: false, 1f);
			ui.TextLabel(new Rect(20f, 205f, 220f, 190f), weapState.CurrentWeapon.Info, 9, "#c1c1c1_Tahoma");
			ui.TextLabel(new Rect(245f, 260f, 80f, 30f), (!weapState.CurrentWeapon.isPremium || weapState.CurrentWeapon.forceEnableWtask) ? (weapState.wtaskProgress100 + "%") : Language.No, 20, "#62aeea", TextAnchor.UpperCenter);
			TextFieldWeaponPopup(new Rect(240f, 44f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillAccuracyProcBonus, weapState.CurrentWeapon.BaseAccuracyProc * num, invert: false, cap: true);
			TextFieldWeaponPopup(new Rect(240f, 60f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillRecoilProcBonus, weapState.CurrentWeapon.BaseRecoilProc, invert: true);
			TextFieldWeaponPopup(new Rect(240f, 76f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillDamageProcBonus, weapState.CurrentWeapon.BaseDamageProc);
			TextFieldWeaponPopup(new Rect(240f, 92f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillFirerateProcBonus, weapState.CurrentWeapon.BaseFirerateProc);
			TextFieldWeaponPopup(new Rect(240f, 108f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillMobilityProcBonus, weapState.CurrentWeapon.BaseMobilityProc);
			TextFieldWeaponPopup(new Rect(240f, 124f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillReloadSpeedProcBonus, weapState.CurrentWeapon.BaseReloadSpeedProc);
			TextFieldWeaponPopup(new Rect(137f, 172f, 138f, 30f), 0f, weapState.CurrentWeapon.SkillPierceProcBonus, weapState.CurrentWeapon.BasePierceProc, invert: false, cap: false, shiftBase: true);
			ui.TextFieldfloat(new Rect(201f, 148f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.BaseDamageProc + weapState.CurrentWeapon.SkillDamageProcBonus), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(201f, 166f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.distanceReducerE2 * (weapState.CurrentWeapon.BaseDamageProc + weapState.CurrentWeapon.SkillDamageProcBonus)), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(227f, 180f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.DamageReduceDistanceMin), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
			ui.TextFieldfloat(new Rect(263f, 180f, 30f, 20f), Godot.Mathf.Round(weapState.CurrentWeapon.DamageReduceDistanceMax), 8, "#c1c1c1_Tahoma", TextAnchor.UpperCenter);
		}
		int num3 = weapState.CurrentWeapon.bagSize / weapState.CurrentWeapon.magSize + 1;
		ui.TextLabel(new Rect(113f, 140f, 200f, 20f), num3 + Language.magazPo + weapState.CurrentWeapon.magSize + Language.patr, 9, "#ffffff_Tahoma");
		ui.TextLabel(new Rect(39f, 44f, 85f, 18f), Language.Accuracy, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 60f, 85f, 18f), Language.Impact, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 76f, 85f, 18f), Language.Damage, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 92f, 85f, 18f), Language.FireRate, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 108f, 85f, 18f), Language.Mobility, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 124f, 85f, 18f), Language.ReloadRate, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 140f, 85f, 18f), Language.Ammunition, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 155f, 85f, 18f), Language.Cartridge, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(39f, 171f, 85f, 18f), Language.Penetration, 10, "#ffffff_Tahoma", TextAnchor.MiddleLeft);
		if (!weapState.CurrentWeapon.isPremium)
		{
			if (weapState.repair_info > 0f)
			{
				ui.Picture(new Vector2(97f, 46f), repair[7]);
			}
			ui.Picture(new Vector2(306f, 18f), repair[7]);
			if (weapState.isUndestructable)
			{
				ui.TextLabel(new Rect(252f, 14f, 50f, 20f), "∞/∞ \u00a0", 14, "#999999", TextAnchor.MiddleRight);
			}
			else
			{
				string content = weapState.CurrentWeapon.durability - (int)weapState.repair_info + "/" + weapState.CurrentWeapon.durability;
				ui.TextLabel(new Rect(252f, 14f, 50f, 20f), content, 14, "#999999", TextAnchor.MiddleRight);
			}
			ui.TextLabel(new Rect(113f, 156f, 138f, 30f), weapState.CurrentWeapon.StringAmmo, 9, "#ffffff_Tahoma");
		}
		ui.TextLabel(new Rect(113f, 156f, 138f, 30f), weapState.CurrentWeapon.StringAmmo, 9, "#ffffff_Tahoma");
		ui.EndGroup();
		ui.color = new Color(1f, 1f, 1f, 1f);
	}

	private bool MainGUIMainButtons()
	{
		ui.BeginGroup(new Rect(-9f, -10f, 800f, 600f));
		Vector2 pos = new Vector2(28f, 62f);
		if (Main.IsGameLoaded)
		{
			if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.ReturnToTheGame, 15, "#FFFFFF").Clicked)
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.DownloadAdditionalGameData, Language.CWMainLoading, Language.DownloadAdditionalGameDataDesc, PopupState.progress, isError: false, Closable: true, string.Empty, "AdditionalWeapon"));
				Loader.DownloadAdditionalGameData(currentSuit);
			}
		}
		else if (CW.Port.OfflineCache.Active)
		{
			// port: offline play (the launcher's Offline choice): no servers to join; "Play locally" hosts a match in the game
			// against bots (ServerGUI's local mode: map, mode, bots)
			ui.Picture(new Vector2(35f, 69f), fastgame);
			if (IncrementedHeightButton(ref pos, mainMenuButtons[11], mainMenuButtons[12], null, SpanishText.L("Play locally"), 15, "#FFFFFF").Clicked)
			{
				_alreadyQuit = false;
				EventFactory.Call("ShowCreateServer");
			}
		}
		else
		{
			ui.Picture(new Vector2(35f, 69f), fastgame);
			if (IncrementedHeightButton(ref pos, mainMenuButtons[11], mainMenuButtons[12], null, Language.QuickPlay, 15, "#FFFFFF").Clicked)
			{
				_alreadyQuit = false;
				if (CW.Port.WebArchive.Offline)   // port: no online servers offline -> the game's own "Create a game" window
				{
					EventFactory.Call("ShowCreateServer");
				}
				else
				{
					if (Peer.games.Count == 0 || lastTimeServerListUpdate < (CW.Port.GameTime.realtimeSinceStartup))
					{
						lastTimeServerListUpdate = (CW.Port.GameTime.realtimeSinceStartup) + 10f;
						Peer.ForceUpdateServers();
					}
					EventFactory.Call("ShowPopup", new Popup(WindowsID.QuickGameGUI, Language.QuickPlay, string.Empty, PopupState.quickGame, isError: false, Closable: true, string.Empty, string.Empty));
				}
			}
			if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.SearchGames, 15, "#FFFFFF").Clicked)
			{
				_alreadyQuit = false;
				EventFactory.Call("ShowSearchGames");
			}
		}
		if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.Settings, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("ShowSettings");
		}
		if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.Career, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("InitCarrier", Main.UserInfo);
			EventFactory.Call("ShowCarrier");
		}
		if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.Help, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("ShowMainHelpGUI");
			tutor.tutorialAborted = false;
		}
		if (CVars.IsStandaloneRealm && CVars.LeagueLevel >= 0 && !Main.IsGameLoaded)
		{
			Texture2D texture2D = mainMenuButtons[0];
			Texture2D over = mainMenuButtons[1];
			if (!LeagueAvailableByLevel)
			{
				texture2D = mainMenuButtons[3];
				over = mainMenuButtons[3];
			}
			if (IncrementedHeightButton(ref pos, texture2D, over, null, Language.LeagueUpper, 15, (!LeagueAvailableByLevel) ? "#FF0000" : "#FFFFFF").Clicked && LeagueAvailableByLevel)
			{
				_alreadyQuit = false;
				EventFactory.Call("ShowPopup", new Popup(WindowsID.LeagueNotification, Language.League, string.Empty, () =>
				{
					if (!LeagueContentDownloader.I.LeagueContentLoaded)
					{
						Main.AddDatabaseRequestCallBack<LoadLeagueInfo>(() =>
						{
							LeagueContentDownloader.I.DownloadContent();
							EventFactory.Call("ShowPopup", new Popup(WindowsID.LeagueLoading, Language.League, Language.LeagueLoading, () =>
							{
								League.Start();
							}, PopupState.leagueLoading, false, true));
						}, () =>
						{
						}, new object[0]);
					}
					else
					{
						League.Start();
					}
				}, PopupState.leagueNotification, false, true));
			}
			if (!LeagueAvailableByLevel)
			{
				ui.DrawTexture(new Rect(150f, 180f, locked.width, locked.height), locked);
				string hint = Language.LeagueAvailableHintStart + " " + CVars.LeagueLevel + " " + Language.LeagueAvailableHintEnd;
				Helpers.Hint(new Rect(28f, 182f, texture2D.width, texture2D.height), hint, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 25f, 40f);
			}
			else
			{
				ui.DrawTexture(new Rect(75f, 188f, Crown.width, Crown.height), Crown);
			}
		}
		if (Main.IsGameLoaded && !_alreadyQuit && IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.ExitFromTheServer, 15, "#FFFFFF").Clicked)
		{
			_alreadyQuit = true;
			SingletoneForm<Peer>.Instance.Quit();
			Peer.ClientGame.LocalPlayer.Quit();
			return true;
		}
		if (IncrementedHeightButton(ref pos, mainMenuButtons[0], mainMenuButtons[1], null, Language.Exit, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.id0, Language.Exit, string.Empty, PopupState.StandaloneQuit, isError: false, Closable: true, string.Empty, string.Empty));
		}
		ui.EndGroup();
		return false;
	}

	private void ShowTutorial()
	{
		for (int i = 0; i < PopupGUI.thisObject.popups.Count; i++)
		{
			if (PopupGUI.thisObject.popups[i].popupState != PopupState.quickGame)
			{
				return;
			}
		}
		ui.DrawTexture(new Rect(0f, 0f, CW.Port.Display.width, 22f), black);
		CWGUI.p.standartDNC5714.fontSize = 16;
		ui.Label(new Rect(0f, 1f, ui.CalcWidth(Language.TutorHeader1, fontDNC57, 16), 20f), Language.TutorHeader1, CWGUI.p.standartDNC5714);
		ui.Label(new Rect(CW.Port.Display.width - 80, 1f, ui.CalcWidth(Language.TutorHeader3, fontDNC57, 16), 20f), Language.TutorHeader3, CWGUI.p.standartDNC5714);
		CWGUI.p.standartDNC5714.normal.textColor = Color.gray;
		ui.Label(new Rect(((float)CW.Port.Display.width - ui.CalcWidth(Language.TutorHeader2, fontDNC57, 16)) * 0.5f, 1f, ui.CalcWidth(Language.TutorHeader2, fontDNC57, 16), 20f), Language.TutorHeader2, CWGUI.p.standartDNC5714);
		CWGUI.p.standartDNC5714.normal.textColor = Color.white;
		CWGUI.p.standartDNC5714.fontSize = 14;
		if (ui.Button(new Rect(CW.Port.Display.width - 30, 0f, 30f, 22f), string.Empty, CWGUI.p.closeButtonSmall) || (tutor.HintCounter == 13 && PopupGUI.thisObject.Hiding))
		{
			showedTutor = true;
			tutorialComplete = false;
			tutor.tutorialAborted = true;
			HelpersGUI.I.Hide();
		}
		ui.BeginGroup(Rect);
		for (int j = 0; j < tutor.Hints.Count - 1; j++)
		{
			if (tutor.HintCounter > tutor.Hints.Count)
			{
				break;
			}
			tutor.Show(tutor.Hints[tutor.HintCounter]);
		}
		if (tutor.HintCounter < tutor.Hints.Count && CW.Port.GameInput.GetMouseButtonDown(0))
		{
			if (tutor.BorderPosition[tutor.HintCounter].Contains(ui.MousePosition))
			{
				Audio.Play(Vector3.zero, clickSoundPrefab, -1f, -1f);
				if (tutor.HintCounter == 5)
				{
					EventFactory.Call("ShowBuyPopup", new object[4]
					{
						BuyTypes.GUN,
						Info.weaponsStates[3],
						false,
						true
					});
				}
				if (tutor.HintCounter == 10)
				{
					Main.AddDatabaseRequest<SaveProfile>(new object[0]);
					tutor.SelfClosing = true;
				}
				if (tutor.HintCounter == 12)
				{
					Peer.ForceUpdateServers();
					EventFactory.Call("ShowPopup", new Popup(WindowsID.QuickGameGUI, Language.QuickPlay, string.Empty, PopupState.quickGame, isError: false, Closable: true, string.Empty, string.Empty));
				}
				if (tutor.HintCounter == 13)
				{
					showedTutor = true;
					tutorialComplete = true;
				}
			}
			if (tutor.HintCounter == 7)
			{
				if (tutor.BorderPosition[7].Contains(ui.MousePosition))
				{
					Info.suits[(int)Info.suitNameIndex].primaryIndex = 15;
					Audio.Play(Vector3.zero, gunEquipClickSoundPrefab, -1f, -1f);
				}
				if (tutor.BorderPosition[5].Contains(ui.MousePosition))
				{
					Info.suits[(int)Info.suitNameIndex].primaryIndex = 3;
					Audio.Play(Vector3.zero, gunEquipClickSoundPrefab, -1f, -1f);
				}
			}
		}
		if (tutor.HintCounter == 4)
		{
			tutor.SelfClosing = false;
			if ((tutor.BorderPosition[4].Contains(ui.MousePosition) && CW.Port.GameInput.GetMouseButton(0)) || CW.Port.GameInput.GetKeyDown(Info.settings.binds.fullscreen))
			{
				Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, fullScreen: true);
				tutor.Hide();
			}
		}
		if (tutor.HintCounter == 8)
		{
			tutorialWtaskIcon = Instance.wtask_pp[0];
			if (tutor.BorderPosition[8].Contains(ui.MousePosition))
			{
				tutorialWtaskIcon = Instance.wtask_pp[1];
				if (CW.Port.GameInput.GetMouseButton(0))
				{
					Info.suits[(int)Info.suitNameIndex].SetWtask(0, !Info.suits[(int)Info.suitNameIndex].GetWtask(0));
					tutorialWtaskIcon = Instance.wtask_pp[2];
					Audio.Play(Vector3.zero, modEquipClickSoundPrefab, -1f, -1f);
				}
			}
		}
		if (tutor.HintCounter == 12)
		{
			tutor.SelfClosing = false;
		}
		if (tutorialWtaskIcon != null)
		{
			ui.DrawTexture(new Rect(216f, 94f, tutorialWtaskIcon.width, tutorialWtaskIcon.height), tutorialWtaskIcon);
		}
		if (tutor.HintCounter == 7)
		{
			tutor.DrawAt(tutor.BorderPosition[tutor.HintCounter - 2], TutorContainer.HintPosition.emptyHint);
		}
		if (tutor.HintCounter < tutor.Hints.Count - 1)
		{
			tutor.DrawAt(tutor.BorderPosition[tutor.HintCounter], tutor.Position[tutor.HintCounter]);
		}
		ui.EndGroup();
	}

	private void ShowHelpTutorial()
	{
		ui.BeginGroup(Rect);
		tutor.Show(tutor.Hints[tutor.Hints.Count - 1]);
		tutor.DrawAt(tutor.BorderPosition[tutor.Hints.Count - 1], tutor.Position[tutor.Hints.Count - 1]);
		ui.EndGroup();
	}

	public override void OnRoundStart()
	{
		Loader.DownloadAdditionalGameData(currentSuit, whileGameLoading: true);
	}

	private void WeaponGUI(Vector2 pos, WeaponInfo state, int textureIndex, Texture2D[] weapon_button, Texture2D[] weapon_wtask_in, bool setEnabled = true, bool isChoosenWeapon = false)
	{
		if (!Main.UserInfo.weaponsStates[textureIndex].CurrentWeapon.isVisible && !Main.UserInfo.weaponsStates[textureIndex].Unlocked)
		{
			return;
		}
		ui.BeginGroup(new Rect(pos.x, pos.y, weapon_back[0].width, weapon_back[0].height));
		Rect buttonRect = ((state.CurrentWeapon.weaponUseType != WeaponUseType.Primary) ? new Rect(pos.x, pos.y, weapon_back[5].width, weapon_back[5].height) : new Rect(pos.x, pos.y, weapon_back[0].width, weapon_back[0].height));
		DrawWeaponBackground(state);
		ui.EndGroup();
		if ((!setEnabled && !state.Unlocked && textureIndex < weapon_locked.Length) || (wtask_mode_on && (state.CurrentWeapon.isPremium || state.CurrentWeapon.isDonate)))
		{
			Color color = ui.color;
			ui.color = Colors.alpha(Color.red, 1f * visibility);
			ui.Picture(new Vector2(pos.x + (float)GetB_Xpos(state, weapon_locked[textureIndex]), pos.y + (float)GetB_Ypos(state, weapon_locked[textureIndex])), weapon_locked[textureIndex]);
			ui.color = Colors.alpha(Color.red, visibility);
			ui.color = color;
			return;
		}
		bool flag = state.repair_info == (float)state.CurrentWeapon.durability;
		if (!wtask_mode_on && weapon_wtask_inc.Length > textureIndex)
		{
			bool flag2 = gui.inRect(new Rect(pos.x, pos.y, GetWeaponBackrWidth(state), GetWeaponBackrHeight(state)), ui.upper, cursorPosition);
			if (flag2)
			{
				globalHover = true;
				weapHelpAlpha.Show(0.3f, 0f);
				weapHelpMousePos = CW.Port.GameInput.mousePosition;
				wtask_mode_weapstate = false;
				newWeapState = state;
			}
			if (!wtask_mode_on && Globals.I.masteringTable.Length > 0 && state.Unlocked && state.GetWeapon.IsModable && (!Main.IsGameLoaded || !isChoosenWeapon))
			{
				DrawMasteringButton(state, buttonRect);
			}
			ui.BeginGroup(new Rect(pos.x, pos.y, GetWeaponBackrWidth(state), weapon_back[0].height));
			ButtonState buttonState = default;
			if ((CVars.i_showWV && flag2 && !disableSelection && !ui.disabled && weapon_unlocked.Length > textureIndex) || (!Main.IsGameLoaded && isChoosenWeapon))
			{
				bool flag3 = CW.Port.GameTime.time - _timeSinceMasteringOpened >= 1f;
				buttonState = ((!state.CurrentWeapon.isPremium && !state.CurrentWeapon.isSocial && !state.CurrentWeapon.isDonate && state.CurrentWeapon.type != Weapons.pm) ? ui.Button(new Vector2(GetWeaponBackrWidth(state) - 17, 4 + repair[0].height), WeaponView[0], WeaponView[1], WeaponView[0], string.Empty) : ui.Button(new Vector2(GetWeaponBackrWidth(state) - 17, 0f), WeaponView[0], WeaponView[1], WeaponView[0], string.Empty));
				if (buttonState.Clicked && flag3)
				{
					IsWeaponViewerClicked = true;
					EventFactory.Call("ShowWeaponViewerGUI", new object[2]
					{
						state.CurrentWeapon.type,
						currentSuit.GetWtask((int)state.CurrentWeapon.type)
					});
				}
			}
			ButtonState buttonState2 = default;
			if (state.Unlocked && !state.isUndestructable && !ui.disabled && weapon_unlocked.Length > textureIndex && state.CurrentWeapon.skillReq < 0)
			{
				float num = ((float)state.CurrentWeapon.durability - state.repair_info) / (float)state.CurrentWeapon.durability;
				int num2 = ((state.repair_info == 0f) ? 6 : 0);
				int num3 = ((state.repair_info != 0f) ? 1 : 6);
				if ((flag2 && !disableSelection) || (isChoosenWeapon && !Main.IsGameLoaded))
				{
					buttonState2 = ui.Button(new Vector2(GetWeaponBackrWidth(state) - 17, 2f), repair[num2], repair[num3], repair[num3], string.Empty);
					if (buttonState2.Clicked)
					{
						EventFactory.Call("ShowBuyPopup", new object[3]
						{
							BuyTypes.PISTOL,
							state,
							true
						});
					}
					ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 65, 1f), (!(num > 0.2f)) ? repair[3] : repair[2]);
					ui.ProgressBar(new Vector2(GetWeaponBackrWidth(state) - 63, 3f), repair[2].width - 4, num, (!(num > 0.2f)) ? repair[5] : repair[4], 0f);
				}
				if (num < 0.2f && weapon_unlocked.Length > textureIndex)
				{
					ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 65, 1f), (!(num > 0.2f)) ? repair[3] : repair[2]);
					ui.ProgressBar(new Vector2(GetWeaponBackrWidth(state) - 63, 3f), repair[2].width - 4, num, (!(num > 0.2f)) ? repair[5] : repair[4], 0f);
				}
			}
			if (!disableSelection && !state.CurrentWeapon.IsModable && state.wtaskUnlocked && state.Unlocked && !(state.CurrentWeapon.isPremium ^ state.CurrentWeapon.forceEnableWtask) && Globals.I.weapons.Length > textureIndex)
			{
				AudioClip clickSound = modEquipClickSoundPrefab;
				if (Info.suits[(int)Info.suitNameIndex].GetWtask(textureIndex))
				{
					if (ui.Button(new Vector2(1f, GetWeaponBackrHeight(state) - weapon_wtask_in[0].height - 1), weapon_wtask_in[2], weapon_wtask_in[2], weapon_wtask_in[2], string.Empty, 24, "#ffffff", TextAnchor.MiddleCenter, null, null, null, clickSound).Clicked && state.Unlocked && !disableSelection)
					{
						Info.suits[(int)Info.suitNameIndex].SetWtask(textureIndex, !Info.suits[(int)Info.suitNameIndex].GetWtask(textureIndex));
					}
				}
				else if (ui.Button(new Vector2(1f, GetWeaponBackrHeight(state) - weapon_wtask_in[0].height - 1), weapon_wtask_in[0], (!state.Unlocked) ? weapon_wtask_in[0] : weapon_wtask_in[1], (!state.Unlocked) ? weapon_wtask_in[0] : weapon_wtask_in[2], string.Empty, 24, "#ffffff", TextAnchor.MiddleCenter, null, null, null, clickSound).Clicked && state.Unlocked && !disableSelection)
				{
					Info.suits[(int)Info.suitNameIndex].SetWtask(textureIndex, !Info.suits[(int)Info.suitNameIndex].GetWtask(textureIndex));
				}
			}
			int num4 = ((state.CurrentWeapon.weaponUseType != WeaponUseType.Primary) ? Info.suits[(int)Info.suitNameIndex].secondaryIndex : Info.suits[(int)Info.suitNameIndex].primaryIndex);
			if (!disableSelection)
			{
				if (textureIndex == num4)
				{
					state.buttonState = ui.Button(new Vector2(0f, 0f), GetWeaponBTexture(state), GetWeaponBHoverTexture(state, textureIndex), (!state.Unlocked) ? null : GetWeaponBTexture(state, 1), string.Empty);
					if (state.buttonState.Clicked && !disableSelection && state.CurrentWeapon.weaponUseType == WeaponUseType.Primary && Info.suits[(int)Info.suitNameIndex].primaryIndex == textureIndex)
					{
						Info.suits[(int)Info.suitNameIndex].primaryIndex = 127;
					}
				}
				else
				{
					AudioClip audioClip = pistolEquipClickSoundPrefab;
					if (weapon_button != pistol_button)
					{
						audioClip = gunEquipClickSoundPrefab;
					}
					ref ButtonState buttonState3 = ref state.buttonState;
					MainGUI mainGUI = this;
					Vector2 pos2 = new Vector2(0f, 0f);
					Texture2D weaponBHoverTexture = GetWeaponBHoverTexture(state, textureIndex);
					Texture2D selected = ((!state.Unlocked) ? null : GetWeaponBTexture(state));
					string empty = string.Empty;
					AudioClip clickSound2;
					if (state.Unlocked)
					{
						clickSound2 = ((!flag) ? audioClip : error_sound);
					}
					else
					{
						clickSound2 = null;
					}
					buttonState3 = ui.Button(pos2, null, weaponBHoverTexture, selected, empty, 24, "#ffffff", TextAnchor.MiddleCenter, null, null, null, clickSound2);
					if (state.buttonState.Clicked && state.Unlocked && !flag && !disableSelection)
					{
						if (state.CurrentWeapon.weaponUseType == WeaponUseType.Primary)
						{
							Info.suits[(int)Info.suitNameIndex].primaryIndex = textureIndex;
						}
						else
						{
							Info.suits[(int)Info.suitNameIndex].secondaryIndex = textureIndex;
						}
					}
				}
			}
			if (state.buttonState.Clicked && !state.Unlocked && !disableSelection && state.CurrentWeapon.skillReq < 0)
			{
				if (state.CurrentWeapon.isSocial)
				{
					EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.GatherTheTeam, string.Empty, PopupState.invite, isError: false, Closable: true, string.Empty, string.Empty));
				}
				else if (!state.CurrentWeapon.isDonate)
				{
					BuyTypes buyTypes = ((state.CurrentWeapon.weaponUseType == WeaponUseType.Primary) ? BuyTypes.GUN : BuyTypes.PISTOL);
					EventFactory.Call("ShowBuyPopup", new object[3] { buyTypes, state, false });
				}
			}
			if (state.Unlocked)
			{
				if (flag)
				{
					ui.BeginGroup(new Rect(0f, 0f, weapon_button[0].width, weapon_button[0].height));
					ui.color = Color.red * visibility;
				}
				if (Info.suits[(int)Info.suitNameIndex].GetWtask(textureIndex))
				{
					ui.Picture(new Vector2(GetB_Xpos(state, weapon_wtask[textureIndex]), GetB_Ypos(state, weapon_unlocked[textureIndex])), weapon_wtask[textureIndex]);
				}
				else
				{
					ui.Picture(new Vector2(GetB_Xpos(state, weapon_unlocked[textureIndex]), GetB_Ypos(state, weapon_unlocked[textureIndex])), weapon_unlocked[textureIndex]);
				}
				if (flag)
				{
					ui.EndGroup();
				}
				if (!state.CurrentWeapon.isPremium && !state.CurrentWeapon.isSocial && !ui.disabled && !state.isUndestructable)
				{
					if ((buttonState2.Hover && !disableSelection) || (isChoosenWeapon && !Main.IsGameLoaded))
					{
						ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 2f), (!buttonState2.Hover) ? repair[0] : repair[1]);
					}
					if ((flag2 && !disableSelection) || isChoosenWeapon)
					{
						if (state.repair_info == 0f && !Main.IsGameLoaded)
						{
							ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 2f), repair[6]);
						}
						float num5 = ((float)state.CurrentWeapon.durability - state.repair_info) / (float)state.CurrentWeapon.durability;
						ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 65, 1f), (!(num5 > 0.2f)) ? repair[3] : repair[2]);
						ui.ProgressBar(new Vector2(GetWeaponBackrWidth(state) - 63, 3f), repair[2].width - 4, num5, (!(num5 > 0.2f)) ? repair[5] : repair[4], 0f);
					}
				}
				if (state.repair_info == -77f && !ui.disabled && (flag2 || isChoosenWeapon))
				{
					ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 2f), repair[8]);
				}
				if (!disableSelection)
				{
					int num6 = state.rentEnd - HtmlLayer.serverUtc;
					if (num6 < 0 && state.rentEnd != -1)
					{
						state.Unlocked = false;
						if (Info.suits[(int)Info.suitNameIndex].secondaryIndex == textureIndex)
						{
							if (state.CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
							{
								Info.suits[(int)Info.suitNameIndex].secondaryIndex = 127;
							}
							else
							{
								Info.suits[(int)Info.suitNameIndex].primaryIndex = 127;
							}
						}
					}
					if (state.rentEnd != -1)
					{
						int num7 = 0;
						int num8 = 0;
						if (state.CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
						{
							num8 = (GetWeaponBackrHeight(state) - (int)ui.CalcHeight("00:00:00", 70f, gui.fontDNC57, 14)) / 2;
							num7 = (GetWeaponBackrWidth(state) - (_carrierGui.stats[1].width + (int)ui.CalcWidth("00:00:00", gui.fontDNC57, 14))) / 2;
						}
						else
						{
							num8 = (GetWeaponBackrHeight(state) - (int)ui.CalcHeight("00:00:00", 50f, gui.fontDNC57, 14)) / 2 + 20;
							num7 = 0;
							if (state.wtaskUnlocked)
							{
								num7 = 30;
							}
							if (Utility.IsModableWeapon((int)state.CurrentWeapon.type))
							{
								num7 = 0;
								num8 -= 25;
							}
						}
						if (state.CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
						{
							ui.Picture(new Vector2(num7 + (int)ui.CalcWidth("00:00:00", gui.fontDNC57, 14), num8 - 4), _carrierGui.stats[1]);
							ui.TextLabel(new Rect(num7, num8, 50f, 20f), SecondsToStringHHHMMSS(num6), 14, "#ffffff", TextAnchor.UpperRight);
						}
						else
						{
							ui.Picture(new Vector2(num7 - 4, num8 - 4), _carrierGui.stats[1]);
							ui.TextLabel(new Rect(num7 + _carrierGui.stats[1].width - 10, num8, 60f, 20f), SecondsToStringHHHMMSS(num6), 14, "#ffffff");
						}
					}
				}
			}
			else
			{
				if (weapon_locked.Length > textureIndex)
				{
					ui.Picture(new Vector2(GetB_Xpos(state, weapon_locked[textureIndex]), GetB_Ypos(state, weapon_locked[textureIndex])), weapon_locked[textureIndex]);
				}
				if (state.CurrentWeapon.skillReq < 0)
				{
					float num9 = 0f;
					int num10 = weapon_button[0].width / 2 - 40;
					if (state.CurrentWeapon.isPremium)
					{
						num9 = ui.CalcWidth(state.CurrentWeapon.GetRentPrice(0) + "-" + state.CurrentWeapon.GetRentPrice(state.CurrentWeapon.rentPrice.Length - 1), fontDNC57, 16);
						ui.TextLabel(new Rect(0f, -4f, weapon_button[0].width, 60f), state.CurrentWeapon.GetRentPrice(0) + "-" + state.CurrentWeapon.GetRentPrice(state.CurrentWeapon.rentPrice.Length - 1), 16, "#ffa200", TextAnchor.MiddleCenter);
						ui.Picture(new Vector2((num9 + (float)weapon_button[0].width) / 2f - 2f, 15f), gldIcon);
						ui.Picture(new Vector2(-1 + num10, 11f), locked);
					}
					else if (state.CurrentWeapon.isSocial && weapon_locked.Length > textureIndex)
					{
						ui.BeginGroup(new Rect(GetWeaponBackrWidth(state) / 3, -5f, 90f, weapon_locked[textureIndex].height));
						ui.Picture(new Vector2(-4f, 13f), locked);
						ui.Picture(new Vector2(69f, 22f), _carrierGui.ratingRecord[16]);
						ui.TextLabel(new Rect(8f, -3f, 30f, 60f), (Main.UserInfo.friendsAdded >= 10) ? Main.UserInfo.friendsAdded.ToString() : ("0" + Main.UserInfo.friendsAdded), 24, "#d40000", TextAnchor.MiddleRight);
						ui.TextLabel(new Rect(39f, 0f, 30f, 60f), "/" + state.CurrentWeapon.friendsRequired, 16, "#ffffff", TextAnchor.MiddleLeft);
						ui.TextLabel(new Rect(0f, 15f, 90f, 60f), Language.FriendsInvited, 12, "#999999", TextAnchor.MiddleLeft);
						ui.EndGroup();
					}
					else if (state.CurrentWeapon.isDonate)
					{
						ui.Picture(new Vector2(-3f, 39f), locked);
					}
					else
					{
						ui.Picture(new Vector2(10 + num10, 10f), locked);
						int num11 = state.CurrentWeapon.price;
						if (Main.UserInfo.skillUnlocked(Skills.car_weap))
						{
							num11 = (int)Godot.Mathf.Round((float)num11 * 0.8f);
						}
						ui.TextLabel(new Rect(29 + num10, 0f, 50f, 50f), num11, 16, (!(Info.CR < num11)) ? "#FFFFFF" : "#d40000", TextAnchor.MiddleLeft);
					}
				}
				if (Main.UserInfo.discount_id == textureIndex)
				{
					ui.Picture(new Vector2(-8f, 37f), discountbar);
					ui.TextLabel(new Rect(2f, 42f, 100f, 20f), Language.discount, 16, "#c3751a", TextAnchor.MiddleLeft);
					ui.TextLabel(new Rect(-18f, 42f, 100f, 20f), Main.UserInfo.discount + "%", 16, "#c3751a", TextAnchor.MiddleRight);
				}
			}
			if (CVars.i_showWV && flag2 && !ui.disabled && !disableSelection && weapon_unlocked.Length > textureIndex && state.CurrentWeapon.skillReq < 0)
			{
				if (!state.CurrentWeapon.isPremium && !state.CurrentWeapon.isSocial && !state.CurrentWeapon.isDonate && state.CurrentWeapon.type != Weapons.pm)
				{
					ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 4 + repair[0].height), (!buttonState.Hover) ? WeaponView[0] : WeaponView[1]);
				}
				else
				{
					ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 0f), (!buttonState.Hover) ? WeaponView[0] : WeaponView[1]);
				}
			}
			if (CVars.i_showWV && flag2 && !state.isUndestructable && !ui.disabled && !disableSelection && state.repair_info != 0f && weapon_locked.Length > textureIndex)
			{
				ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 17, 2f), (!buttonState2.Hover) ? repair[0] : repair[1]);
			}
			ui.EndGroup();
		}
		else if (weapon_wtask_inc.Length > textureIndex)
		{
			if (gui.inRect(new Rect(pos.x, pos.y, GetWeaponBackrWidth(state), GetWeaponBackrHeight(state)), ui.upper, cursorPosition))
			{
				weapHelpAlpha.Show(0.3f, 0f);
				weapHelpMousePos = CW.Port.GameInput.mousePosition;
				wtask_mode_weapstate = true;
				newWeapState = state;
			}
			state.buttonState = ui.Button(pos, weapon_button[2], weapon_button[0], weapon_button[1], string.Empty);
			ui.BeginGroup(new Rect(pos.x, pos.y, GetWeaponBackrWidth(state), GetWeaponBackrHeight(state)));
			if (weapon_wtask.Length > textureIndex)
			{
				if (state.wtaskUnlocked)
				{
					ui.Picture(new Vector2(GetB_Xpos(state, weapon_wtask[textureIndex]), GetB_Ypos(state, weapon_wtask[textureIndex])), weapon_wtask[textureIndex]);
					ui.ProgressDoubleTextured(new Vector2(3f, GetWeaponBackrHeight(state) - wtask_icon[1].height - 2), GetWeaponBackrWidth(state) - 5, 1f, wtask_icon[1], wtask_icon[2], wtask_icon[4], wtask_icon[5]);
					ui.TextLabel(new Rect(2f, GetWeaponBackrHeight(state) - wtask_icon[1].height - 2 - 20, 50f, 50f), "100%", 15, "#62aeea");
				}
				else
				{
					ui.Picture(new Vector2(GetB_Xpos(state, weapon_wtask_inc[textureIndex]), GetB_Ypos(state, weapon_wtask[textureIndex])), weapon_wtask_inc[textureIndex]);
					if (state.Unlocked && !state.CurrentWeapon.isPremium && !ui.disabled && !disableSelection)
					{
						if (state.buttonState.Hover)
						{
							ui.Picture(new Vector2(GetWeaponBackrWidth(state) - 30, 1f), wtaskBuy[0]);
						}
						if (state.buttonState.Clicked)
						{
							BuyWtask.unlockWtaskCached = textureIndex;
							EventFactory.Call("ShowPopup", new Popup(WindowsID.KitUnlock, Language.ThePurchaseOfModification + Main.UserInfo.weaponsStates[textureIndex].CurrentWeapon.WtaskName, "qq", PopupState.wtaskUnlock, isError: false, Closable: true, string.Empty, string.Empty));
						}
					}
					ui.ProgressDoubleTextured(new Vector2(3f, GetWeaponBackrHeight(state) - wtask_icon[1].height - 2), GetWeaponBackrWidth(state) - 5, state.wtaskProgress, wtask_icon[1], wtask_icon[2], wtask_icon[4], wtask_icon[5]);
					ui.TextLabel(new Rect(2f, GetWeaponBackrHeight(state) - wtask_icon[1].height - 2 - 20, 50f, 50f), state.wtaskProgress100 + "%", 15);
				}
			}
			ui.EndGroup();
		}
		if (!wtask_mode_on && Globals.I.masteringTable.Length > 0 && state.Unlocked)
		{
			DrawMasteringPictures(state, textureIndex, buttonRect);
		}
	}

	public void DrawMasteringPictures(WeaponInfo state, int textureIndex, Rect buttonRect)
	{
		if (state.GetWeapon.IsModable)
		{
			if (state.GetWeapon.IsPrimary)
			{
				DrawWeaponExp(buttonRect, (int)state.CurrentWeapon.type);
			}
			DrawMainMenuButtonPicture(buttonRect);
			if (Main.UserInfo.Mastering.WeaponsStats != null && Main.UserInfo.Mastering.WeaponsStats.ContainsKey((int)state.GetWeapon.type) && state.GetWeapon.IsPrimary)
			{
				DrawMainMenuModSlots(buttonRect, textureIndex);
			}
		}
		else
		{
			DrawUnmodableMastering(state, textureIndex, buttonRect);
		}
	}

	private void DrawMainMenuModSlots(Rect buttonRect, int weaponIndex)
	{
		Texture2D texture2D = masteringTextures[5];
		if (MasteringSuitsInfo.Instance.Suits == null || !MasteringSuitsInfo.Instance.Suits.ContainsKey(CurrentSuitIndex) || !MasteringSuitsInfo.Instance.Suits[CurrentSuitIndex].CurrentWeaponsMods.ContainsKey(weaponIndex))
		{
			return;
		}
		Dictionary<ModType, int> mods = MasteringSuitsInfo.Instance.Suits[CurrentSuitIndex].CurrentWeaponsMods[weaponIndex].Mods;
		int num = 0;
		foreach (KeyValuePair<ModType, int> item in mods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
			if (modById == null || modById.SmallIcon == null)
			{
				break;
			}
			if (!modById.IsCamo)
			{
				ui.DrawTexture(new Rect(buttonRect.xMin + (float)(num * (texture2D.width - 2)), buttonRect.yMax - (float)texture2D.height, texture2D.width, texture2D.height), texture2D);
				ui.DrawTexture(new Rect(buttonRect.xMin + (float)(num * (texture2D.width - 2)) + 6f, buttonRect.yMax - (float)modById.SmallIcon.height - 5f, modById.SmallIcon.width, modById.SmallIcon.height), modById.SmallIcon);
				num++;
			}
		}
	}

	private void DrawWeaponExp(Rect rect, int weaponId)
	{
		if (Main.UserInfo.Mastering.WeaponsStats != null && Main.UserInfo.Mastering.WeaponsStats.ContainsKey(weaponId))
		{
			Texture2D texture2D = masteringTextures[1];
			int weaponExp = Main.UserInfo.Mastering.WeaponsStats[weaponId].WeaponExp;
			ui.DrawTexture(new Rect(rect.x + 160f, rect.y + 51f, texture2D.width, texture2D.height), texture2D);
			ui.TextLabel(new Rect(rect.x + 160f, rect.y + 49f, texture2D.width - 30, 13f), Helpers.KFormat(weaponExp), 9, "#b6b6b6_Tahoma", TextAnchor.MiddleRight);
		}
	}

	private void DrawMasteringButton(WeaponInfo state, Rect buttonRect)
	{
		Texture2D texture2D = masteringTextures[3];
		Vector2 pos = new Vector2(buttonRect.xMax - (float)texture2D.width + 5f, buttonRect.yMax - (float)texture2D.height + 5f);
		_masteringButtonState = ui.Button(pos, null, texture2D, null, string.Empty);
		if (!_masteringButtonState.Clicked || MasteringBtnClicked || _masteringGui.Showing || IsWeaponViewerClicked || Main.IsGameLoaded)
		{
			return;
		}
		_timeSinceMasteringOpened = CW.Port.GameTime.time;
		MasteringBtnClicked = true;
		if (Main.UserInfo.Mastering.WeaponsStats.ContainsKey((int)state.GetWeapon.type))
		{
			int type = (int)state.CurrentWeapon.type;
			if (state.wtaskUnlocked && !Main.UserInfo.Mastering.WeaponsStats[type].MetaUnlocked(0))
			{
				Main.AddDatabaseRequestCallBack<MasteringSetWtaskInfo>(() =>
				{
					_masteringGui.ShowMasteringGUI(state);
				}, () =>
				{
				}, new object[1] { type });
			}
			else
			{
				_masteringGui.ShowMasteringGUI(state);
			}
		}
		else
		{
			Main.AddDatabaseRequestCallBack<MasteringSetWeaponInfo>(() =>
			{
				_masteringGui.ShowMasteringGUI(state);
			}, () =>
			{
			}, new object[1] { state.CurrentWeapon.type });
		}
	}

	private void DrawMainMenuButtonPicture(Rect buttonRect)
	{
		Texture2D texture2D = masteringTextures[3];
		Texture2D texture2D2 = masteringTextures[4];
		Texture2D texture2D3 = masteringTextures[6];
		if (_masteringButtonState.Hover)
		{
			Vector2 pos = new Vector2(buttonRect.xMax - (float)texture2D2.width + 12f, buttonRect.yMax - (float)texture2D2.height + 12f);
			ui.Picture(pos, texture2D2);
		}
		else
		{
			Vector2 pos2 = new Vector2(buttonRect.xMax - (float)texture2D.width + 5f, buttonRect.yMax - (float)texture2D.height + 5f);
			ui.Picture(pos2, texture2D);
		}
		ui.DrawTexture(new Rect(buttonRect.xMax - (float)texture2D.width + 13f, buttonRect.yMax - (float)texture2D.height + 15f, texture2D3.width, texture2D3.height), texture2D3);
	}

	private void DrawUnmodableMastering(WeaponInfo state, int textureIndex, Rect buttonRect)
	{
		if (Main.UserInfo.suits[(int)Main.UserInfo.suitNameIndex].primaryIndex == textureIndex || Main.UserInfo.suits[(int)Main.UserInfo.suitNameIndex].secondaryIndex == textureIndex || state.buttonState.Hover)
		{
			DrawActiveMastering(state, textureIndex, buttonRect);
		}
		else if (!Main.IsGameLoaded)
		{
			DrawUnactiveMastering(textureIndex, buttonRect);
		}
	}

	private void DrawUnactiveMastering(int textureIndex, Rect buttonRect)
	{
		Texture2D texture2D = masteringTextures[2];
		ui.color = new Color(1f, 1f, 1f, 0.3f);
		ui.DrawTexture(new Rect(buttonRect.xMax - (float)texture2D.width, buttonRect.yMax - (float)texture2D.height, texture2D.width, texture2D.height), texture2D);
		ui.TextLabel(new Rect(buttonRect.xMax - (float)texture2D.width - 8f, buttonRect.yMax - (float)texture2D.height, texture2D.width, texture2D.height), Main.UserInfo.getWeaponLevel(Main.UserInfo.userStats.weaponKills[textureIndex]).ToString(), 10, "#ff9314_Micra", TextAnchor.MiddleRight);
		ui.color = new Color(1f, 1f, 1f, 1f);
	}

	private void DrawActiveMastering(WeaponInfo state, int textureIndex, Rect buttonRect)
	{
		Texture2D texture2D = masteringTextures[2];
		Texture2D texture2D2 = masteringTextures[1];
		int num = 0;
		if (textureIndex < Main.UserInfo.userStats.weaponKills.Length)
		{
			num = Main.UserInfo.userStats.weaponKills[textureIndex];
		}
		int num2 = Globals.I.masteringTable[Main.UserInfo.getWeaponLevel(Main.UserInfo.userStats.weaponKills[textureIndex]) + 1];
		ui.DrawTexture(new Rect(buttonRect.xMax - (float)texture2D.width, buttonRect.yMax - (float)texture2D.height, texture2D.width, texture2D.height), texture2D);
		ui.TextLabel(new Rect(buttonRect.xMax - (float)texture2D.width - 8f, buttonRect.yMax - (float)texture2D.height, texture2D.width, texture2D.height), Main.UserInfo.getWeaponLevel(Main.UserInfo.userStats.weaponKills[textureIndex]).ToString(), 10, "#ff9314_Micra", TextAnchor.MiddleRight);
		float num3;
		if (num2 < 1000)
		{
			num3 = 23f;
		}
		else if (num2 < 10000)
		{
			num3 = 28f;
		}
		else
		{
			num3 = ((num2 >= 100000) ? 40f : 33f);
		}
		float num4 = 0f;
		if (state.CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
		{
			num4 = 9f;
		}
		ui.DrawTexture(new Rect(buttonRect.xMax - (float)texture2D2.width - (float)((num4 != 0f) ? 3 : (texture2D.width - 3)), buttonRect.yMax - (float)texture2D2.height + num4, texture2D2.width, texture2D2.height), texture2D2);
		ui.TextLabel(new Rect(buttonRect.xMax - (float)texture2D2.width - (float)((num4 != 0f) ? 8 : texture2D.width), buttonRect.yMax - 12f + num4, (float)texture2D2.width - num3, 13f), num.ToString(), 9, "#b6b6b6_Tahoma", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(buttonRect.xMax - (float)texture2D2.width - (float)((num4 != 0f) ? 8 : texture2D.width), buttonRect.yMax - 12f + num4, texture2D2.width, 13f), "/ " + num2, 9, "#b6b6b6_Tahoma", TextAnchor.MiddleRight);
	}

	private ContractInfo GetContract(int i)
	{
		return i switch
		{
			0 => Main.UserInfo.contractsInfo.CurrentEasy, 
			1 => Main.UserInfo.contractsInfo.CurrentNormal, 
			2 => Main.UserInfo.contractsInfo.CurrentHard, 
			_ => Main.UserInfo.contractsInfo.CurrentEasy, 
		};
	}

	private int GetContractProgres(int i)
	{
		int result = 0;
		switch (i)
		{
		case 0:
			if (Main.UserInfo.contractsInfo.CurrentEasy.task_counter > 0)
			{
				result = Main.UserInfo.contractsInfo.CurrentEasyCount * 100 / Main.UserInfo.contractsInfo.CurrentEasy.task_counter;
			}
			break;
		case 1:
			if (Main.UserInfo.contractsInfo.CurrentNormal.task_counter > 0)
			{
				result = Main.UserInfo.contractsInfo.CurrentNormalCount * 100 / Main.UserInfo.contractsInfo.CurrentNormal.task_counter;
			}
			break;
		case 2:
			if (Main.UserInfo.contractsInfo.CurrentHard.task_counter > 0)
			{
				result = Main.UserInfo.contractsInfo.CurrentHardCount * 100 / Main.UserInfo.contractsInfo.CurrentHard.task_counter;
			}
			break;
		}
		return result;
	}

	private int GetContractNumber(int i)
	{
		return i switch
		{
			0 => Main.UserInfo.contractsInfo.CurrentEasyIndex, 
			1 => Main.UserInfo.contractsInfo.CurrentNormalIndex, 
			2 => Main.UserInfo.contractsInfo.CurrentHardIndex, 
			_ => 0, 
		};
	}

	private void MainGUIContractsInfo()
	{
		ContractsHint = -1;
		ui.color = Colors.alpha(ui.color, 0.3f * visibility);
		ui.DrawTexture(new Rect(27f, 282f, 198f, 50f), black);
		ui.color = Colors.alpha(ui.color, visibility);
		ui.TextLabel(new Rect(30f, 280f, 150f, 20f), Language.ProgressDailyContracts, 9, "#a2a39d_Tahoma", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(180f, 280f, 50f, 20f), gui.SecondsToStringHHHMMSS((Main.UserInfo.contractsInfo.DeltaTime > 0) ? Main.UserInfo.contractsInfo.DeltaTime : 0), 9, "#d1d8e4_Tahoma", TextAnchor.UpperCenter);
		int num = 0;
		ContractInfo contractInfo = null;
		int num2 = 0;
		int num3 = 0;
		while (num2 < _carrierGui.ContractStarsImgs.Length)
		{
			ui.Picture(new Vector2(50 + num3, 295f), _carrierGui.ContractStarsImgs[num2]);
			ButtonState buttonState = ui.TextButton(new Rect(50 + num3, 295f, _carrierGui.ContractStarsImgs[0].width, _carrierGui.ContractStarsImgs[0].height), string.Empty);
			if (buttonState.Hover)
			{
				ContractsHint = num2;
				contractInfo = GetContract(num2);
			}
			if (buttonState.Clicked)
			{
				EventFactory.Call("InitCarrier", Main.UserInfo);
				EventFactory.Call("ShowCarrier");
				_carrierGui.SetCarrerState(CarrierState.CONTRACTS);
			}
			num = GetContractProgres(num2);
			ui.TextLabel(new Rect(num3 - 10, 315f, 150f, 20f), num + " %", 9, "#d1d8e4_Tahoma", TextAnchor.UpperCenter);
			num2++;
			num3 = (_carrierGui.ContractStarsImgs[0].width + 30) * num2;
		}
		if (ContractsHint != -1 && showedTutor && tutorialComplete)
		{
			contractDescription = GetContractNumber(ContractsHint).ToString("F0") + ". " + contractInfo.description;
			if (contractInfo.prizeCR != 0)
			{
				contractReward = contractInfo.prizeCR.ToString("F0");
				contractRewardType = crIcon;
			}
			else if (contractInfo.prizeGP != 0)
			{
				contractReward = contractInfo.prizeGP.ToString("F0");
				contractRewardType = gldIcon;
			}
			else
			{
				contractReward = contractInfo.prizeSP.ToString("F0");
				contractRewardType = sp_small;
			}
			gui.ShowHint(contractDescription, contractReward, contractRewardType, 30 + (_carrierGui.ContractStarsImgs[0].width + 30) * ContractsHint, 250);
		}
	}

	private void Advertisement()
	{
		if (SplashGUI.I.Visible)
		{
			return;
		}
		if (_adTex == null)
		{
			_adTex = AdDownloader.I.AdTexture;
		}
		if (!(_adTex == null))
		{
			_adRect.Set((CW.Port.Display.width - _adTex.width) / 2 - 5, (!Globals.I.showPremiumBox) ? 616 : 730, _adTex.width, _adTex.height);
			if (_adStyle == null)
			{
				_adStyle = new UiStyle();
				_adStyle.normal.background = AdDownloader.I.AdTexture;
			}
			if (ui.Button(_adRect, string.Empty, _adStyle))
			{
				EventFactory.Call("ShowBankGUI");
			}
		}
	}

	private Texture2D GetWeaponBHoverTexture(WeaponInfo state, int index)
	{
		if (Info.suits[(int)Info.suitNameIndex].secondaryIndex == index || Info.suits[(int)Info.suitNameIndex].primaryIndex == index)
		{
			return GetWeaponBTexture(state);
		}
		return GetWeaponBTexture(state, 1);
	}

	private Texture2D GetWeaponBTexture(WeaponInfo state, int at = 0)
	{
		if (state.CurrentWeapon.weaponUseType == WeaponUseType.Primary)
		{
			if (at == 1 && weapon_back.Length > 8)
			{
				return weapon_back[8];
			}
			if (at == 2 && weapon_back.Length > 1)
			{
				return weapon_back[1];
			}
			return weapon_back[0];
		}
		if (at == 1 && weapon_back.Length > 9)
		{
			return weapon_back[9];
		}
		if (at == 2 && weapon_back.Length > 5)
		{
			return weapon_back[5];
		}
		return weapon_back[4];
	}

	private int GetWeaponBackrHeight(WeaponInfo state)
	{
		return (state.CurrentWeapon.weaponUseType != WeaponUseType.Primary) ? weapon_back[4].height : weapon_back[0].height;
	}

	private int GetWeaponBackrWidth(WeaponInfo state)
	{
		return (state.CurrentWeapon.weaponUseType != WeaponUseType.Primary) ? weapon_back[4].width : weapon_back[0].width;
	}

	private int GetB_Xpos(WeaponInfo state, Texture2D texure)
	{
		return (Godot.Mathf.Abs(GetWeaponBackrWidth(state)) - texure.width) / 2;
	}

	private int GetB_Ypos(WeaponInfo state, Texture2D texure)
	{
		return (Godot.Mathf.Abs(GetWeaponBackrHeight(state)) - texure.height) / 2;
	}

	private void DrawWeaponBackground(WeaponInfo state)
	{
		if (state.CurrentWeapon.weaponUseType == WeaponUseType.Primary)
		{
			if (state.CurrentWeapon.isPremium)
			{
				if (!wtask_mode_on)
				{
					ui.Picture(new Vector2(0f, 0f), weapon_back[3]);
				}
				else
				{
					ui.Picture(new Vector2(0f, 0f), weapon_back[2]);
				}
			}
			else if (!isSetUnlock(state.CurrentWeapon.armoryBlock) && !state.Unlocked)
			{
				ui.Picture(new Vector2(0f, 0f), weapon_back[2]);
			}
			else if (state.Unlocked)
			{
				ui.Picture(new Vector2(0f, 0f), weapon_back[1]);
			}
		}
		else if (state.CurrentWeapon.isPremium)
		{
			if (!wtask_mode_on)
			{
				ui.Picture(new Vector2(0f, 0f), weapon_back[7]);
			}
			else
			{
				ui.Picture(new Vector2(0f, 0f), weapon_back[6]);
			}
		}
		else if (state.CurrentWeapon.isDonate)
		{
			ui.Picture(new Vector2(0f, 0f), weapon_back[10]);
		}
		else if (!isSetUnlock(state.CurrentWeapon.armoryBlock) && !state.Unlocked)
		{
			ui.Picture(new Vector2(0f, 0f), weapon_back[6]);
		}
		else if (state.Unlocked)
		{
			ui.Picture(new Vector2(0f, 0f), weapon_back[5]);
		}
	}

	private void DrawChoosingSet()
	{
		bool flag = disableSelection;
		ui.TextLabel(new Rect(220f + weaponShift, 505f, 200f, 50f), Language.SelectedSet, 15, Colors.standartBlueGary);
		ui.TextLabel(new Rect(570f + weaponShift, 505f, 200f, 50f), Language.CharacterCamouflage, 15, Colors.standartBlueGary);
		ui.BeginGroup(new Rect(215f + weaponShift, 525f, 780f, 600f));
		disableSelection = true;
		if (currentSuit.secondaryIndex < Info.weaponsStates.Length && currentSuit.secondaryIndex != 127)
		{
			WeaponInfo weaponInfo = Info.weaponsStates[currentSuit.secondaryIndex];
			WeaponGUI(new Vector2(8f, 8f), weaponInfo, currentSuit.secondaryIndex, pistol_button, wtask_pp, setEnabled: true, isChoosenWeapon: true);
			int weaponBackrWidth = GetWeaponBackrWidth(weaponInfo);
			int weaponBackrHeight = GetWeaponBackrHeight(weaponInfo);
			secondary = ui.TextButton(new Rect(8f, 8f, weaponBackrWidth, weaponBackrHeight), string.Empty);
			if (secondary.Clicked)
			{
				SelectedSet = weaponInfo.CurrentWeapon.armoryBlock;
			}
		}
		if (currentSuit.primaryIndex < Info.weaponsStates.Length && currentSuit.primaryIndex != 127 && Info.weaponsStates[currentSuit.secondaryIndex].Unlocked)
		{
			int num = 23 + GetWeaponBackrWidth(Info.weaponsStates[currentSuit.secondaryIndex]);
			WeaponInfo weaponInfo2 = Info.weaponsStates[currentSuit.primaryIndex];
			WeaponGUI(new Vector2(num, 8f), weaponInfo2, currentSuit.primaryIndex, rifle_button, wtask_rifle, setEnabled: true, isChoosenWeapon: true);
			int weaponBackrWidth2 = GetWeaponBackrWidth(weaponInfo2);
			int weaponBackrHeight2 = GetWeaponBackrHeight(weaponInfo2);
			primary = ui.TextButton(new Rect(num, 8f, weaponBackrWidth2, weaponBackrHeight2), string.Empty);
			if (primary.Clicked)
			{
				SelectedSet = weaponInfo2.CurrentWeapon.armoryBlock;
			}
		}
		if (ModsStorage.Instance().CharacterCamouflages != null && Main.UserInfo.Mastering != null)
		{
			CamouflageInfo camouflageInfo = ModsStorage.Instance().CharacterCamouflages[Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex]];
			MasteringMod modById = ModsStorage.Instance().GetModById(Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex]);
			ui.Picture(new Vector2(354f, 8f), weapon_back[5]);
			int num2 = 355 + (weapon_back[5].width - CamoBack.width) / 2;
			int num3 = 10 + (weapon_back[5].height - CamoBack.height) / 2;
			ui.Picture(new Vector2(num2, num3), CamoBack);
			if (modById != null && modById.BigIcon != null)
			{
				Rect position = new Rect(num2 + (CamoBack.width - modById.BigIcon.width) / 2, num3 - 1 + (CamoBack.height - modById.BigIcon.height) / 2, modById.BigIcon.width, modById.BigIcon.height);
				ui.DrawTexture(position, modById.BigIcon);
			}
			else if (camouflageInfo.Id > 0)
			{
				ui.ProcessingIndicator(new Vector2(num2 + CamoBack.width / 2, num3 + CamoBack.height / 2));
			}
			ui.TextLabel(new Rect(445f, 4f, 128f, 16f), camouflageInfo.ShortName, 14, "#FFFFFF_D");
			ui.TextLabel(new Rect(445f, 20f, 96f, 32f), camouflageInfo.FullName, 9, "#7C8087_T");
			bool flag2 = UiState.enabled;
			UiState.enabled = !Main.IsGameLoaded;
			ButtonState buttonState = ui.Button(new Vector2(438f, 47f), wtask_button[0], wtask_button[1], wtask_button[2], Language.Select, 15);
			UiState.enabled = flag2;
			if (buttonState.Clicked)
			{
				CamouflageGui.Open();
			}
		}
		if ((secondary.Hover || primary.Hover) && showedTutor && tutorialComplete)
		{
			onHoverWeaponInSet = true;
		}
		else
		{
			onHoverWeaponInSet = false;
		}
		disableSelection = flag;
		ui.EndGroup();
	}

	private void DrawTabWeaponSet()
	{
		int num = TabSetButton[0].width + 2;
		int num2 = 0;
		ui.BeginGroup(new Rect(211f + weaponShift, 9f, 570f, 80f));
		for (int i = 0; i < 7; i++)
		{
			num2 = ((i == GetUniqTab()) ? 2 : 0);
			if (ui.Button(new Vector2(i * num, 0f), GetTextureForTAB(i, 0 + num2), GetTextureForTAB(i, 1 + num2), GetTextureForTAB(i, 1 + num2), string.Empty).Clicked)
			{
				SelectedSet = i;
				if (!isSetUnlock(i) && SelectedSet != GetUniqTab())
				{
					drawPackages = false;
					isClicked = false;
				}
			}
			if (SelectedSet == i)
			{
				ui.Picture(new Vector2(i * num, GetTextureForTAB(i, 1 + num2).height * 2 / 3), TabSetButton[4]);
				ui.Picture(new Vector2(i * num, 0f), GetTextureForTAB(i, 1 + num2));
			}
			if (i == GetUniqTab())
			{
				ui.TextLabel(new Rect(i * num, -9f, TabSetButton[0].width, TabSetButton[0].height), Language.SetWeapons, 9, "#000000_Tahoma", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 1, 4f, TabSetButton[0].width, TabSetButton[0].height), "SPEC", 10, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 2, 3f, TabSetButton[0].width, TabSetButton[0].height), "SPEC", 10, "#f79320_Micra", TextAnchor.MiddleCenter);
			}
			else if (isSetUnlock(i) || i * 10 <= Main.UserInfo.currentLevel)
			{
				ui.TextLabel(new Rect(i * num, -9f, TabSetButton[0].width, TabSetButton[0].height), Language.SetWeapons, 9, "#000000_Tahoma", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 1, 4f, TabSetButton[0].width, TabSetButton[0].height), "0" + (i + 1), 10, "#a2a39d_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 2, 3f, TabSetButton[0].width, TabSetButton[0].height), "0" + (i + 1), 10, "#000000_Micra", TextAnchor.MiddleCenter);
			}
			else
			{
				ui.TextLabel(new Rect(i * num, -9f, TabSetButton[0].width, TabSetButton[0].height), Language.SetWeapons, 9, "#b20000_Tahoma", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 3, 2f, TabSetButton[0].width, TabSetButton[0].height), "0" + (i + 1), 10, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(i * num - 2, 3f, TabSetButton[0].width, TabSetButton[0].height), "0" + (i + 1), 10, "#b20000_Micra", TextAnchor.MiddleCenter);
			}
			if (i != GetUniqTab() && !isSetUnlock(i))
			{
				ui.Picture(new Vector2(i * num + 52, 10f), locked);
			}
		}
		ui.EndGroup();
	}

	private Texture2D GetTextureForTAB(int i, int selected = 0)
	{
		if (isSetUnlock(i))
		{
			return selected switch
			{
				0 => TabSetButton[0], 
				1 => TabSetButton[1], 
				2 => TabSetButton[2], 
				3 => TabSetButton[3], 
				_ => TabSetButton[5], 
			};
		}
		return selected switch
		{
			2 => TabSetButton[2], 
			3 => TabSetButton[3], 
			_ => TabSetButton[5], 
		};
	}

	private bool isSetUnlock(int index)
	{
		bool flag = false;
		return index switch
		{
			0 => Main.UserInfo.Set1Unlocked, 
			1 => Main.UserInfo.Set2Unlocked, 
			2 => Main.UserInfo.Set3Unlocked, 
			3 => Main.UserInfo.Set4Unlocked, 
			4 => Main.UserInfo.Set5Unlocked, 
			5 => Main.UserInfo.Set6Unlocked, 
			_ => false, 
		};
	}

	private void DrawWeaponSets()
	{
		int num = 0;
		int num2 = 0;
		bool flag = disableSelection;
		if (Main.IsGameLoaded)
		{
			disableSelection = true;
		}
		ui.BeginGroup(new Rect(216f + weaponShift, 55f, 565f, 410f));
		for (int i = 0; i < 101; i++)
		{
			if (Info.weaponsStates.Length > i && Info.weaponsStates[i].CurrentWeapon.armoryBlock == SelectedSet && Info.weaponsStates[i].CurrentWeapon.GridPosition != null)
			{
				num2 = Info.weaponsStates[i].CurrentWeapon.GridPosition[0];
				num = Info.weaponsStates[i].CurrentWeapon.GridPosition[1];
				if (Info.weaponsStates[i].CurrentWeapon.weaponUseType == WeaponUseType.Secondary)
				{
					WeaponGUI(new Vector2(num2 * (pistol_button[0].width + 5), num * (weapon_back[0].height + 7)), Info.weaponsStates[i], i, pistol_button, wtask_pp, isSetUnlock(SelectedSet) || SelectedSet == GetUniqTab());
				}
				if (Info.weaponsStates[i].CurrentWeapon.weaponUseType == WeaponUseType.Primary)
				{
					WeaponGUI(new Vector2(pistol_button[0].width + 10 + num2 * (rifle_button[0].width + 5), num * (weapon_back[0].height + 7)), Info.weaponsStates[i], i, rifle_button, wtask_rifle, isSetUnlock(SelectedSet) || SelectedSet == GetUniqTab());
				}
			}
		}
		ui.EndGroup();
		disableSelection = flag;
		if (Main.IsGameLoaded)
		{
			ui.BeginGroup(new Rect(215f + weaponShift, 45f, 565f, 430f));
			Color color = ui.color;
			ui.color = Colors.alpha(ui.color, 0.6f * visibility);
			ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(565f, 430f));
			ui.color = Colors.alpha(color, visibility);
			ui.Picture(new Vector2(70f, 100f), blockedSets);
			ui.Label(new Rect(70f, 140f, blockedSets.width, 22f), Language.MainGUIFreeChooseWeapon, CWGUI.p.standartDNC5714);
			ui.Label(new Rect(70f, 154f, blockedSets.width, 30f), Language.MainGUIBlocked, CWGUI.p.standartKorataki18);
			ui.Label(new Rect(70f, 175f, blockedSets.width, 22f), Language.MainGUIChooseSavedSets, CWGUI.p.standartDNC5714);
			ui.EndGroup();
		}
	}

	private void DrawWtask()
	{
		ui.BeginGroup(new Rect(267f + weaponShift, 80f, 525f, 425f));
		int num = SelectedSet * 10;
		if (SelectedSet == GetUniqTab())
		{
			if (ui.Button(new Vector2((SelectedSet == GetUniqTab()) ? 385 : 255, 398f), (!isClicked) ? boxbutton.idle : boxbutton.clicked, (!isClicked) ? boxbutton.over : boxbutton.clicked, boxbutton.clicked, Language.Packages + "   -", 15).Clicked)
			{
				isClicked = !isClicked;
				drawPackages = !drawPackages;
			}
			ui.Picture(new Vector2((SelectedSet == GetUniqTab()) ? 471 : 341, 404f), packages_icon[0]);
		}
		else if (isSetUnlock(SelectedSet) || num <= Main.UserInfo.currentLevel)
		{
			if (ui.Button(new Vector2((SelectedSet == GetUniqTab()) ? 385 : 255, 398f), (!isClicked) ? boxbutton.idle : boxbutton.clicked, (!isClicked) ? boxbutton.over : boxbutton.clicked, boxbutton.clicked, Language.Packages + "   -", 15).Clicked)
			{
				isClicked = !isClicked;
				drawPackages = !drawPackages;
			}
			ui.Picture(new Vector2((SelectedSet == GetUniqTab()) ? 471 : 341, 404f), packages_icon[0]);
			if (Info.suits[(int)Info.suitNameIndex].WtaskModeStates.Length > SelectedSet)
			{
				if (ui.Button(new Vector2(385f, 398f), wtask_button[Info.suits[(int)Info.suitNameIndex].WtaskModeStates[SelectedSet] ? 2 : 0], wtask_button[1], wtask_button[2], Language.Task + "   -", 15).Clicked)
				{
					Info.suits[(int)Info.suitNameIndex].WtaskModeStates[SelectedSet] = !Info.suits[(int)Info.suitNameIndex].WtaskModeStates[SelectedSet];
					wtask_mode_on = !wtask_mode_on;
				}
				ui.Picture(new Vector2(469f, 401f), mainMenuButtons[8]);
			}
		}
		else
		{
			ui.Picture(new Vector2(0f, 398f), mainMenuButtons[10]);
			ui.TextLabel(new Rect(9f, 400f, 400f, 20f), Language.LockedRequired + num + Language.Level, 15, "#000000");
			ui.TextLabel(new Rect(9f, 399f, 400f, 20f), Language.LockedRequired + num + Language.Level, 15, "#ffffff");
			if (!disableSelection)
			{
				ButtonState buttonState = ui.Button(new Vector2(385f, 398f), wtask_button[0], wtask_button[1], wtask_button[2], Language.EarlyAccessCaps + "   -", 15);
				ui.Picture(new Vector2(486f, 399f), gldIcon);
				if (buttonState.Clicked)
				{
					if (!isSetUnlock(SelectedSet - 1))
					{
						EventFactory.Call("ShowPopup", new Popup(WindowsID.SetUnlock, Language.EarlyAccess, Language.TextToOpenLastSet, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
					}
					else
					{
						BuySet.setIndexCached = SelectedSet;
						EventFactory.Call("ShowPopup", new Popup(WindowsID.SetUnlock, Language.UnlockingTheSet, "qq", PopupState.setUnlock, isError: false, Closable: true, string.Empty, string.Empty));
					}
				}
			}
		}
		ui.EndGroup();
	}

	private void DrawPackages()
	{
		ui.BeginGroup(new Rect(216f + weaponShift, 57f, 555f, 450f));
		package.Draw(ui);
		ui.EndGroup();
	}

	private int GetUniqTab()
	{
		return 6;
	}

	public override void MainInitialize()
	{
		Instance = this;
		package.gui = this;
		tutor.OnStart();
		isUpdating = true;
		isRendering = true;
		tutorialComplete = true;
		_carrierGui = GetComponent<CarrierGUI>();
		_masteringGui = GetComponent<MasteringGUI>();
		CamouflageGui = GetComponent<CamouflageGUI>();
		weaponViewer.width = 760;
		weaponViewer.height = 380;
		CharacterViewer.width = 315;
		CharacterViewer.height = 562;
		base.MainInitialize();
	}

	public override void Clear()
	{
		base.Clear();
		textMaxSize = 16;
		isDoubleClick = false;
		upper = Vector2.zero;
		wtask_mode_on = false;
		wtask_mode_weapstate = false;
		weapState = null;
		newWeapState = null;
		weapHelpAlpha = new Alpha();
		weapHelpMousePos = Vector2.zero;
		disabled = false;
		lastUpper = new List<Vector2>();
		accumColor = Color.white;
		lastColors = new List<Color>();
		dblGNAME = new GraphicValue();
		editText = false;
		prevMousePos = Vector3.zero;
	}

	[Obfuscation(Exclude = true)]
	public void MainGUIShowTutor(object obj)
	{
		showedTutor = false;
		tutorialComplete = false;
	}

	public override void Register()
	{
		EventFactory.Register("ShowMainGUI", this);
		EventFactory.Register("HideMainGUI", this);
		EventFactory.Register("MainGUIShowTutor", this);
	}

	public override void MasterGUI()
	{
		UiState.skin = skin;
		Forms.PreGUI();
		if (Visible)
		{
			Forms.InterfaceGUI();
		}
		else if (CVars.IsStandaloneRealm && !Main.StandaloneLogined)
		{
			Forms.PopupInterfaceGUI();
		}
		else if (Main.IsGameLoaded)
		{
			Forms.GameGUI();
		}
		Forms.LateGUI();
		prevMousePos = CW.Port.GameInput.mousePosition;
		lastUpper.Clear();
		lastColors.Clear();
		upper = Vector2.zero;
		accumColor = Color.white;
		UiState.color = Color.white;
		UiState.skin = null;
		newWeapState = null;
	}

	/// the tutorial overlay MasterGUI drew after Forms.InterfaceGUI (CW.UI.FormView Pass 3, after the menu forms)
	public void DrawMaster(CW.UI.UiDraw ui)
	{
		if (Visible)
		{
			if (!SplashGUI.I.Visible && !showedTutor)
			{
				ShowTutorial();
			}
			if (tutor.tutorialAborted)
			{
				ShowHelpTutorial();
			}
		}
	}

	public void DrawInterface(CW.UI.UiDraw ui)
	{
		if (League.Enabled)
		{
			League.Draw(ui);
			return;
		}
		ui.color = new Color(1f, 1f, 1f, backgroundAlpha.visibility);
		ui.DrawTexture(new Rect(-10f, -10f, CW.Port.Display.width + 20, CW.Port.Display.height + 20), black);
		ui.color = new Color(1f, 1f, 1f, (!Hiding) ? visibility : (visibility / 3f));
		Texture2D texture2D = ((!CVars.IsStandaloneRealm) ? background : StandaloneBackground);
		// widescreen: spread the left column and the weapon zone apart to use the window's extra width (40 px edge margin,
		// capped so an ultrawide window doesn't open a huge hole in the middle)
		menuSpread = Godot.Mathf.Clamp((CW.Port.Display.width - Width) / 2f - 40f, 0f, 320f);
		// centre the stack from the weapon tabs (y 9) to the banner's bottom (604 + its height) instead of just the 600 px group
		menuDy = (Globals.I.showPremiumBox && !Globals.I.AdEnabled) ? Godot.Mathf.Round(300f - (613f + premiumPackage.Height) / 2f) : 0f;
		float top = ((!Globals.I.AdEnabled) ? ((float)((CW.Port.Display.height - texture2D.height) / 2) + base.rect.y + menuDy) : (-202f));
		// the art bakes the logo and panel frames at 1024 wide; each zone's slice of it moves with that zone's controls
		float bgLeft = (float)((CW.Port.Display.width - texture2D.width) / 2) + base.rect.x;
		float tw = texture2D.width, th = texture2D.height;
		if (menuSpread > 0f)
		{
			const float cut = 318f;   // art x of the gap between the left panel column and the weapon frame
			float sh = CW.Port.Display.height;
			float gapL = bgLeft - menuSpread + cut, gapR = bgLeft + cut + menuSpread, gw = gapR - gapL;
			// gap fill: the UI-free grunge inside the art's weapon frame (art x 420..880, y 260..685; UVs are bottom-up)
			ui.DrawTextureWithTexCoords(new Rect(gapL, 0f, gw, sh), texture2D, new Rect(420f / tw, 1f - 685f / th, 460f / tw, 425f / th));
			ui.DrawTextureWithTexCoords(new Rect(bgLeft - menuSpread, top, cut, th), texture2D, new Rect(0f, 0f, cut / tw, 1f));
			ui.DrawTextureWithTexCoords(new Rect(gapR, top, tw - cut, th), texture2D, new Rect(cut / tw, 0f, (tw - cut) / tw, 1f));
			// shade the gap like the art's vignette: a little darker toward its middle, much darker toward the top and bottom
			Color shadeBase = ui.color;
			const int n = 24;
			for (int i = 0; i < n; i++)
			{
				float t = (i + 0.5f) / n;
				float x0 = Godot.Mathf.Floor(gapL + gw * i / n), x1 = Godot.Mathf.Floor(gapL + gw * (i + 1) / n);
				ui.color = Colors.alpha(shadeBase, shadeBase.a * (0.2f + 0.25f * Godot.Mathf.Sin(t * Godot.Mathf.Pi)));
				ui.DrawTexture(new Rect(x0, 0f, x1 - x0, sh), black);
			}
			float vh = Godot.Mathf.Floor(sh * 0.25f);
			for (int i = 0; i < n; i++)
			{
				float t = (i + 0.5f) / n;   // 0 at the window edge .. 1 toward the middle
				float y0 = Godot.Mathf.Floor(vh * i / n), y1 = Godot.Mathf.Floor(vh * (i + 1) / n);
				ui.color = Colors.alpha(shadeBase, shadeBase.a * 0.9f * (1f - t) * (1f - t));
				ui.DrawTexture(new Rect(gapL, y0, gw, y1 - y0), black);
				ui.DrawTexture(new Rect(gapL, sh - y1, gw, y1 - y0), black);
			}
			ui.color = shadeBase;
		}
		else
		{
			ui.DrawTexture(new Rect(bgLeft, top, tw, th), texture2D);
		}
		if (!showedTutor || !tutorialComplete)
		{
			UiState.enabled = false;
		}
		if (Globals.I.showPremiumBox)
		{
			premiumPackage.Draw(ui);
		}
		if (Globals.I.AdEnabled)
		{
			Advertisement();
		}
		Rect master = Rect;
		ui.BeginGroup(new Rect(master.x - menuSpread, master.y + menuDy, master.width + menuSpread * 2f, master.height), windowID != FocusedWindow);
		if (drawPackages)
		{
			DrawPackages();
		}
		else
		{
			DrawWeaponSets();
		}
		DrawTabWeaponSet();
		DrawChoosingSet();
		// left column group; wide enough to hold the roulette button, which is drawn in it but belongs to the weapon zone
		if (CVars.realm == "ok")
		{
			ui.BeginGroup(new Rect(0f, 0f, Width + weaponShift, Height));
		}
		else
		{
			ui.BeginGroup(new Rect(-15f, 0f, Width + weaponShift, Height));
		}
		if (!CVars.IsStandaloneRealm)
		{
			Helpers.Hint(new Rect(18f, 7f, FullScreenButton[0].width, FullScreenButton[0].height), Language.GoFullscreen, LabelWhite14MC, Helpers.HintAlignment.Left, 45f, 10f);
			if (ui.Button(new Vector2(18f, 7f), FullScreenButton[0], FullScreenButton[1], FullScreenButton[1], string.Empty).Clicked)
			{
				if (CW.Port.Display.fullScreen)
				{
					Utility.SetResolution(800, 600, fullScreen: false);
				}
				else
				{
					Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, fullScreen: true);
				}
			}
		}
		if (MainGUIMainButtons())
		{
			return;
		}
		ui.BeginGroup(new Rect(-10f, 4f, 600f, 500f));
		ui.ProgressBar(new Vector2(81f, 256f), 135f, (Info.currentXP.Value - Info.minXP(Info.currentXP.Value)) / (Info.maxXP(Info.currentXP.Value) - Info.minXP(Info.currentXP.Value)), xp_progressbar, 0f);
		ui.Picture(new Vector2(31f, 208f), rank_icon[Info.currentLevel]);
		if (Info.nick == Language.ProfileNotLoaded)
		{
			ui.TextLabel(new Rect(60f, 203f, 230f, 130f), Info.nick, 18, "#CC0000");
		}
		else
		{
			ui.TextLabel(new Rect(60f, 203f, 130f, 130f), Info.nick, 20, Info.nickColor);
		}
		ui.TextLabel(new Rect(60f, 228f, 130f, 130f), rank_text[Info.currentLevel], 14, "#b1b1b1");
		if (Info.SP > 0)
		{
			ui.color = Colors.alpha(ui.color, visibility * ui.color.a * Godot.Mathf.Abs(Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup) * 2f)));
			ui.Picture(new Vector2(157f, 186f), mainmenu_skillbut[2]);
			ui.color = Colors.alpha(ui.color, visibility);
		}
		if (ui.Button(new Vector2(178f, 205f), mainmenu_skillbut[0], mainmenu_skillbut[1], null, string.Empty, 15, "#FFFFFF").Clicked)
		{
			EventFactory.Call("InitCarrier", Main.UserInfo);
			EventFactory.Call("ShowCarrier");
			_carrierGui.SetCarrerState(CarrierState.SKILLS);
		}
		ui.TextLabel(new Rect(178f, 233f, 46f, 20f), Language.CarrSkills.ToLower(), 9, "#e3f4fd_T", TextAnchor.MiddleCenter);
		string text = Helpers.SeparateNumericString(Godot.Mathf.CeilToInt(Info.currentXP.Value).ToString());
		string text2 = Helpers.SeparateNumericString(Godot.Mathf.CeilToInt(Info.maxXP(Info.currentXP.Value)).ToString());
		ui.TextLabel(new Rect(70f, 253f, 165f, 300f), text + "/" + text2, 19, "#000000", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(70f, 253f, 165f, 300f), text + "/" + text2, 19, "#FFFFFF", TextAnchor.UpperCenter);
		MainGUIContractsInfo();
		ui.color = Colors.alpha(ui.color, 0.3f * visibility);
		ui.DrawTexture(new Rect(27f, 346f, 198f, 67f), black);
		ui.color = Colors.alpha(ui.color, visibility);
		ui.TextLabel(new Rect(135f, 348f, 50f, 22f), Info.SP.ToString(), 20, "#ffffff", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(135f, 369f, 50f, 22f), Main.UserInfo.Mastering.MasteringPoints.ToString(), 20, "#ffffff", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(58f, 348f, 100f, 22f), Helpers.SeparateNumericString(Info.CR.ToString()), 20, "#ffffff", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(58f, 369f, 100f, 22f), Helpers.SeparateNumericString(Info.GP.ToString()), 20, "#ffa200", TextAnchor.MiddleLeft);
		Texture2D texture2D2 = masteringTextures[6];
		Rect rect = new Rect(190f, 372f, texture2D2.width, texture2D2.height);
		if (ui.Button(new Vector2(190f, 372f), texture2D2, texture2D2, texture2D2, string.Empty).Clicked || ui.Button(new Vector2(189f, 347f), sp_small, sp_small, sp_small, string.Empty).Clicked || ui.Button(new Vector2(30f, 347f), crIcon, crIcon, crIcon, string.Empty).Clicked || ui.Button(new Vector2(31f, 369f), gldIcon, gldIcon, gldIcon, string.Empty).Clicked)
		{
			EventFactory.Call("ShowBankGUI");
		}
		if (rect.Contains(ui.MousePosition))
		{
			Texture2D texture2D3 = repair[2];
			int num = 112;
			ui.GuiBeginGroup(new Rect(ui.MousePosition.x + 2f, ui.MousePosition.y - 18f, num, 16f));
			Color color = ui.color;
			ui.color = new Color(1f, 1f, 1f, 0.9f);
			ui.DrawTexture(new Rect(0f, 0f, num, 16f), black);
			ui.color = color;
			ui.DrawTexture(new Rect((float)(num - texture2D3.width) * 0.5f, (float)(16 - texture2D3.height) * 0.5f, texture2D3.width, texture2D3.height), texture2D3);
			float width = (float)(texture2D3.width - 2) * Info.PercentForNextMpLevel - 2f;
			ui.DrawTexture(new Rect((float)(num - texture2D3.width) * 0.5f + 2f, (float)(16 - texture2D3.height) * 0.5f + 2f, width, 2f), orange);
			string text3 = Helpers.SeparateNumericString(Info.CurrentMpExp.ToString());
			TextAnchor alignment = CWGUI.p.MastModDescContentStyle.alignment;
			CWGUI.p.MastModDescContentStyle.alignment = TextAnchor.MiddleRight;
			ui.Label(new Rect(0f, 2f, 30f, 10f), text3, CWGUI.p.MastModDescContentStyle);
			text3 = Helpers.SeparateNumericString(Globals.I.MasteringExpToNextPoint.ToString());
			CWGUI.p.MastModDescContentStyle.alignment = alignment;
			ui.Label(new Rect((float)(num - texture2D3.width) * 0.5f + (float)texture2D3.width + 2f, 2f, 30f, 10f), text3, CWGUI.p.MastModDescContentStyle);
			ui.GuiEndGroup();
		}
		if (ui.Button(new Vector2(27f, 389f), mainMenuButtons[11], mainMenuButtons[12], null, string.Empty).Clicked)
		{
			EventFactory.Call("ShowBankGUI");
		}
		ui.TextLabel(new Rect((Language.CurrentLanguage != ELanguage.EN) ? 60 : 70, 390f, 200f, 20f), Language.FillUpBalance, 16, "#FFFFFF", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(165f, 390f, 20f, 20f), "+", 16, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.color = Colors.alpha(ui.color, visibility * ui.color.a * Godot.Mathf.Abs(Godot.Mathf.Cos((CW.Port.GameTime.realtimeSinceStartup) * 4f)));
		ui.DrawTexture(new Rect(28f, 388f, YellowGlow.width, YellowGlow.height), YellowGlow);
		ui.color = Colors.alpha(ui.color, visibility);
		ui.DrawTexture(new Rect(181f, 389f, crIcon.width, crIcon.height), crIcon);
		ui.DrawTexture(new Rect(191f, 390f, gldIcon.width, gldIcon.height), gldIcon);
		ui.EndGroup();
		ui.BeginGroup(new Rect(weaponShift, 0f, Width, Height));   // roulette: weapon-zone bottom bar
		if ((Globals.I.RouletteInfo.Enabled || Main.UserInfo.Permission >= EPermission.Admin) && isSetUnlock(SelectedSet))
		{
			if (Main.IsGameLoaded || Main.UserInfo.currentLevel < 10)
			{
				UiState.enabled = false;
			}
			if (ui.Button(new Vector2(227f, 478f), wtask_button[0], wtask_button[1], wtask_button[2], Language.Roulette.ToUpper(), 15).Clicked)
			{
				EventFactory.Call("ShowRoulette");
			}
			UiState.enabled = true;
			if (Main.UserInfo.currentLevel < 10)
			{
				Rect onHoverRect = new Rect(227f, 478f, wtask_button[0].width, wtask_button[0].height);
				if (onHoverRect.Contains(ui.MousePosition))
				{
					Helpers.Hint(onHoverRect, Language.ClansExpSliderHint, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
				}
				ui.DrawTexture(new Rect(320f, 476f, locked.width, locked.height), locked);
			}
			else
			{
				ui.DrawTexture(new Rect(320f, 480f, RouletteIcon.width, RouletteIcon.height), RouletteIcon);
			}
			if (!drawPackages && Main.UserInfo.currentLevel >= 10)
			{
				ui.DrawTexture(new Rect(300f, 458f, discountbar.width, discountbar.height), discountbar);
				ui.Label(new Rect(300f, 458f, discountbar.width, discountbar.height), Language.RouletteTries.ToUpper() + ": " + Main.UserInfo.Attempts, RouletteStyle);
			}
		}
		ui.EndGroup();
		ui.BeginGroup(new Rect(-9f, 9f, 230f, 600f));
		ui.TextLabel(new Rect(55f, 413f, 170f, 50f), Language.SetOfEquipment, 15, Colors.standartBlueGary);
		for (int i = 0; i < Info.suits.Length; i++)
		{
			if (Info.suits[i].Unlocked)
			{
				if (i == CurrentSuitIndex)
				{
					if (!Main.IsGameLoaded && ui.Button(new Vector2(30f, 435 + 25 * i), edit_button[3], edit_button[2], null, string.Empty).Clicked)
					{
						Main.AddDatabaseRequest<SaveProfile>(new object[0]);
						editText = false;
					}
					if (editText)
					{
						if (!ui.disabled)
						{
							ui.FocusControl("TextField1");
							ui.SetNextControlName("TextField1");
						}
						bool flag = gui.inRect(new Rect(28f, 435 + 25 * i, kitMenuButtons[0].width, kitMenuButtons[0].height), ui.upper, cursorPosition);
						if (ui.Button(new Vector2(188f, 435 + 25 * i), edit_button[1], edit_button[1], null, string.Empty).Clicked || CW.Port.GameInput.GetKeyDown(KeyCode.Return))
						{
							editText = false;
							if (!string.IsNullOrEmpty(Info.suits[i].SuitName) && Info.suits[i].SuitName[Info.suits[i].SuitName.Length - 1] == ' ')
							{
								Info.suits[i].SuitName = Info.suits[i].SuitName.Substring(0, Info.suits[i].SuitName.Length - 1);
							}
							if (string.IsNullOrEmpty(Info.suits[i].SuitName))
							{
								Info.suits[i].SuitName = "SET" + (i + 1);
							}
						}
						if (!flag && CW.Port.GameInput.GetMouseButtonDown(0))
						{
							editText = false;
						}
						if (!editText)
						{
							ui.Button(new Vector2(28f, 435 + 25 * i), kitMenuButtons[0], kitMenuButtons[1], kitMenuButtons[2], string.Empty, 15, "#adb0af");
						}
						else
						{
							ui.Picture(new Vector2(28f, 435 + 25 * i), kitMenuButtons[0]);
						}
						string str = ui.TextField(new Rect(28f, 435 + 25 * i, kitMenuButtons[0].width, kitMenuButtons[0].height), Info.suits[i].SuitName, 15, "#adb0af", TextAnchor.LowerCenter, editable: true, selectable: true);
						Info.suits[i].SuitName = Helpers.WeaponKitNameRegEx(str);
					}
					else
					{
						if (ui.Button(new Vector2(188f, 435 + 25 * i), edit_button[0], edit_button[1], null, string.Empty).Clicked && !Main.IsGameLoaded)
						{
							editText = true;
						}
						ui.Button(new Vector2(188f, 435 + 25 * i), edit_button[0], edit_button[0], null, string.Empty);
						ui.Button(new Vector2(28f, 435 + 25 * i), kitMenuButtons[2], kitMenuButtons[2], kitMenuButtons[2], Info.suits[i].SuitName, 15);
					}
					continue;
				}
				ButtonState buttonState = ui.Button(new Vector2(188f, 435 + 25 * i), edit_button[0], edit_button[1], null, string.Empty);
				if (buttonState.Clicked && !Main.IsGameLoaded)
				{
					Info.suitNameIndex = i;
					editText = true;
					buttonState.Selected = true;
					Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods;
					foreach (KeyValuePair<int, WeaponMods> item in currentWeaponsMods)
					{
						Main.UserInfo.weaponsStates[item.Key].CurrentWeapon.ApplyModsEffect(item.Value.Mods);
					}
				}
				else if (buttonState.Hover)
				{
					ui.Button(new Vector2(28f, 435 + 25 * i), kitMenuButtons[0], kitMenuButtons[0], kitMenuButtons[0], Info.suits[i].SuitName, 15, "#adb0af");
				}
				else if (buttonState.normal && ui.Button(new Vector2(28f, 435 + 25 * i), kitMenuButtons[0], kitMenuButtons[1], kitMenuButtons[2], Info.suits[i].SuitName, 15, "#adb0af").Clicked)
				{
					CurrentSuitIndex = i;
					CW.Port.Routine.Start(this, ApplyMods(i));
				}
			}
			else
			{
				Color color2 = ui.color;
				if (Main.IsGameLoaded)
				{
					ui.color = Colors.alpha(ui.color, 0.4f * visibility);
				}
				if (ui.Button(new Vector2(28f, 435 + 25 * i), mainMenuButtons[3], mainMenuButtons[3], mainMenuButtons[3], Language.Set + i, 15, "#ff0000").Clicked && !Main.IsGameLoaded)
				{
					BuyKit.KitIndexCached = i;
					EventFactory.Call("ShowPopup", new Popup(WindowsID.KitUnlock, Language.UnlockingTheSet, "qq", PopupState.kitUnlock, isError: false, Closable: true, string.Empty, string.Empty));
				}
				ui.Picture(new Vector2(35f, 432 + 25 * i), locked);
				ui.Picture(new Vector2(193f, 436 + 25 * i), gldIcon);
				ui.TextLabel(new Rect(91f, 437 + 25 * i, 100f, 20f), Globals.I.weaponSetPrices[i], 15, "#fbc421", TextAnchor.MiddleRight);
				ui.color = Colors.alpha(color2, visibility);
			}
		}
		if (CVars.realm != "ag" && !CVars.IsStandaloneRealm)
		{
			if (ui.Button(new Vector2(35f, 557f), mainMenuButtons[13], mainMenuButtons[14], mainMenuButtons[13], string.Empty).Clicked && CVars.realm != "standalone")
			{
			}
			ui.TextLabel(new Rect(35f, 557f, mainMenuButtons[13].width - mainMenuButtons[13].width / 4, mainMenuButtons[13].height), Language.InviteFriends, 17, "#aab8be", TextAnchor.MiddleCenter);
			ui.TextLabel(new Rect(35f, 556f, mainMenuButtons[13].width - mainMenuButtons[13].width / 4, mainMenuButtons[13].height), Language.InviteFriends, 17, "#182029", TextAnchor.MiddleCenter);
		}
		ui.EndGroup();
		if (Main.IsGameLoaded || !showedTutor || !tutorialComplete)
		{
			disableSelection = true;
		}
		else
		{
			disableSelection = false;
		}
		ui.EndGroup();
		DrawWtask();
		ui.EndGroup();
		ShowWeaponInfo();
		UiState.enabled = true;
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.TextLabel(new Rect(CW.Port.Display.width - 804, CW.Port.Display.height - 25, 800f, 25f), CVars.Version, 14, "#FFFFFF", TextAnchor.LowerRight);
	}

	private async CW.Port.Routine ApplyMods(int i)
	{
		while (Main.IsGameLoaded && Peer.ClientGame.LocalPlayer.IsAlive)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		editText = false;
		Info.suitNameIndex = i;
		Dictionary<int, WeaponMods> weapons = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods;
		foreach (KeyValuePair<int, WeaponMods> weapon in weapons)
		{
			Main.UserInfo.weaponsStates[weapon.Key].CurrentWeapon.ApplyModsEffect(weapon.Value.Mods);
		}
		if (Main.IsGameLoaded)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.DownloadAdditionalGameData, Language.CWMainLoading, Language.DownloadAdditionalGameDataDesc, PopupState.progress, isError: false, Closable: true, string.Empty, "AdditionalWeapon"));
			Loader.DownloadAdditionalGameData(currentSuit, whileGameLoading: true);
		}
	}

	public override void OnUpdate()
	{
		if (League.Enabled)
		{
			League.OnUpdate();
		}
		if (windowID == FocusedWindow)
		{
			package.OnUpdate();
		}
		if (Main.UserInfo.Permission >= EPermission.Admin && CW.Port.GameInput.GetKeyDown(KeyCode.Keypad1))
		{
		}
		if (Main.IsGameLoaded)
		{
			CW.Port.Display.lockCursor = !Forms.keyboardLock && Forms.mouseLock;
		}
		if ((CW.Port.GameInput.GetKeyDown(KeyCode.Escape) || CW.Port.GameInput.GetKeyDown(Main.Binds.menu)) && Main.IsGameLoaded && !Main.IsGameLoading && !Forms.chatLock && SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked)
		{
			if (Visible)
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.DownloadAdditionalGameData, Language.CWMainLoading, Language.DownloadAdditionalGameDataDesc, PopupState.progress, isError: false, Closable: true, string.Empty, "AdditionalWeapon"));
				Loader.DownloadAdditionalGameData(currentSuit);
			}
			else
			{
				EventFactory.Call("ShowInterface");
			}
		}
		if (CW.Port.GameInput.GetKeyDown(Main.Binds.fullscreen))
		{
			if (CW.Port.Display.fullScreen)
			{
				Utility.SetResolution(800, 600, fullScreen: false);
			}
			else
			{
				Utility.SetResolution(Main.UserInfo.settings.resolution.width, Main.UserInfo.settings.resolution.height, fullScreen: true);
			}
		}
		if (CW.Port.GameInput.GetMouseButtonDown(0))
		{
			if (dblGNAME.Get() == 1f)
			{
				isDoubleClick = true;
			}
			Vector2[] v = new Vector2[4]
			{
				new Vector2(0f, 1f),
				new Vector2(0.45f, 1f),
				new Vector2(0.5f, 0f),
				new Vector2(float.MaxValue, 0f)
			};
			dblGNAME.Init(v);
		}
		else if (dblGNAME.Get() != 1f)
		{
			isDoubleClick = false;
		}
	}
}
