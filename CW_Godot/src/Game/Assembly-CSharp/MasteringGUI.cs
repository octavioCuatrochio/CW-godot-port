using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/MasteringGUI")]
internal class MasteringGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public UiSkin MasteringSkin;

	public AnimationCurve ZoomInCurve;

	public AnimationCurve ZoomOutCurve;

	public Timer ZoomTimer = new Timer();

	public Texture2D[] masteringTextures;

	public Texture2D[] weaponViewerTextures;

	public Texture2D[] ModTypeIcons;

	public Texture2D[] ModTypeSubstrates;

	public Texture2D[] ModTypeBorders;

	public Texture2D[] ModEffectIcons;

	public Texture2D BaseCamouflageIcon;

	public Texture2D CamouflageSelected;

	public Texture2D RarityBorder;

	public Texture2D Unknown;

	public Texture2D KillsIcon;

	public AudioClip ModBuyAudioClip;

	public AudioClip ModInstallAudioClip;

	public AudioClip ModSaveAudioClip;

	public AudioClip ModSelectAudioClip;

	public AudioClip Paint;

	private int _wid;

	private WeaponInfo _weaponInfo;

	private BaseWeapon _currentWeapon;

	private UiSkin _tempSkin;

	private MasteringInfo.MasteringWeaponStats _weaponStats;

	private Dictionary<ModType, int> _suitWeaponMods;

	private Dictionary<ModType, int> _tempWeaponMods;

	private bool _zoomed;

	private float _masteringVisibility;

	private float _weaponOffset;

	private bool _showWtaskHint;

	private int _tmpWeaponExp;

	private string[] _effectsLabels = new string[8]
	{
		Language.Accuracy,
		Language.Impact,
		Language.Damage,
		Language.Penetration,
		Language.Mobility,
		Language.EffectiveDistance,
		Language.HearDistance,
		Language.ShotGrouping
	};

	private float[] _baseCharacteristics;

	private float[] _skillCharacteristics;

	private float[] _additionModCharacteristics;

	private float[] _multiplicationModCharacteristics;

	private Texture2D _charactBarBack;

	private Texture2D _charactBarBlue;

	private Texture2D _charactBarFilled;

	private Texture2D _charactBarRed;

	private Texture2D _charactBarGreen;

	private Texture2D _expBar;

	private Texture2D _expBarBack;

	private Texture2D _modEmpty;

	private Texture2D _modUnavailable;

	private Texture2D _modBackGray;

	private Texture2D _modBackRed;

	private Texture2D _opticBack;

	private Texture2D _wTask;

	private Texture2D _expIcon;

	private Texture2D _mpPriceBack;

	private Texture2D _grayBack;

	private Texture2D _grayScrollFill;

	private Texture2D _mastBigIcon;

	private Texture2D _mpBirdSmall;

	private Texture2D _mpBackGlow;

	private Texture2D _modInstalledBorder;

	private Texture2D _modSelectedBorder;

	private Texture2D _modLockedIcon;

	private Texture2D _smallProgressBarBorder;

	private Texture2D _smallProgressBarFiller;

	private Texture2D _fade;

	private Texture2D _krutilka;

	private Texture2D _wvIcon;

	private Rect _scrollRect1 = new Rect(5f, 29f, 292f, 430f);

	private Rect _scrollRect2 = new Rect(5f, 26f, 270f, 500f);

	private Vector2 _scrollPosition = Vector2.zero;

	private MasteringMod _selectedMod;

	private bool _updateCharacteristics;

	private int _loadingModId = -1;

	private string[] _modEffects = new string[7];

	private string[] _modTypeNames = new string[3]
	{
		Language.Sight,
		Language.MuzzleDevice,
		Language.TacticalDevice
	};

	private string[] _TmodEffects = new string[6];

	private string[] _TmodEffectsToDraw = new string[3];

	private string[] _TmodEffectsNameToDraw = new string[3];

	private Texture2D[] _TeffectIcon = new Texture2D[3];

	private UiStyle _camoBtnStyle = new UiStyle();

	private Rect _camoScrollOuterRect = new Rect(0f, 0f, 493f, 73f);

	private Rect _camoScrollInnerRect = new Rect(0f, 0f, 0f, 33f);

	private Vector2 _camoScrollPosition = Vector2.zero;

	private string _modDeviceName;

	private float _min;

	private float _max;

	private float _camCurrentRad;

	private float _camTargetRad;

	private bool _mouseInRect;

	private bool _clickedInRect;

	private bool _permanentInactivity = true;

	private GameObject _weaponObject;

	private GameObject _cameraObject;

	private string _weaponName = string.Empty;

	private bool _weaponMod;

	private Weapons _weaponType = Weapons.none;

	private Vector3 _center = Vector3.zero;

	private Vector3 _camEuler = new Vector3(280f, -280f, 0f);

	private Rect _wvRect = new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);

	private readonly eTimer _inactivity = new eTimer();

	private ClientWeapon cWeapon;

	private string _stateName;

	private bool _mouseInCamoRect;

	public new Rect Rect => new Rect((float)(CW.Port.Display.width - gui.Width) * 0.5f, (float)(CW.Port.Display.height - gui.Height) * 0.5f, gui.Width, gui.Height);

	public Suit CurrentSuit => MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex];

	private void Start()
	{
		_charactBarBack = masteringTextures[0];
		_charactBarBlue = masteringTextures[1];
		_charactBarFilled = masteringTextures[2];
		_charactBarRed = masteringTextures[3];
		_charactBarGreen = masteringTextures[4];
		_expBar = masteringTextures[12];
		_expBarBack = masteringTextures[13];
		_modEmpty = masteringTextures[15];
		_modUnavailable = masteringTextures[19];
		_modBackGray = masteringTextures[20];
		_modBackRed = masteringTextures[21];
		_opticBack = masteringTextures[23];
		_wTask = masteringTextures[25];
		_expIcon = masteringTextures[26];
		_mpPriceBack = masteringTextures[27];
		_grayBack = masteringTextures[28];
		_mastBigIcon = masteringTextures[29];
		_mpBirdSmall = masteringTextures[30];
		_mpBackGlow = masteringTextures[31];
		_modInstalledBorder = masteringTextures[32];
		_modSelectedBorder = masteringTextures[33];
		_modLockedIcon = masteringTextures[34];
		_grayScrollFill = masteringTextures[36];
		_smallProgressBarBorder = masteringTextures[40];
		_smallProgressBarFiller = masteringTextures[41];
		_fade = masteringTextures[42];
		_krutilka = weaponViewerTextures[0];
	}

	public override void MainInitialize()
	{
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
	}

	public void ShowMasteringGUI(WeaponInfo weapon)
	{
		_scrollPosition = Vector2.zero;
		_selectedMod = null;
		_currentWeapon = null;
		_weaponInfo = null;
		_weaponInfo = weapon;
		_currentWeapon = weapon.CurrentWeapon;
		_wid = (int)weapon.CurrentWeapon.type;
		_suitWeaponMods = CurrentSuit.CurrentWeaponsMods[_wid].Mods;
		_tempWeaponMods = new Dictionary<ModType, int>(_suitWeaponMods);
		CurrentSuit.CurrentWeaponsMods[_wid].TemporaryMods = _tempWeaponMods;
		_tmpWeaponExp = Main.UserInfo.Mastering.WeaponsStats[_wid].WeaponExp;
		float num = ((float)_currentWeapon.durability - weapon.repair_info) / (float)_currentWeapon.durability;
		if (weapon.isUndestructable)
		{
			num = 1f;
		}
		_baseCharacteristics = new float[5]
		{
			_currentWeapon.BaseAccuracyProc * num,
			_currentWeapon.BaseRecoilProc,
			_currentWeapon.BaseDamageProc,
			_currentWeapon.BasePierceProc,
			_currentWeapon.BaseMobilityProc
		};
		_skillCharacteristics = new float[5] { _currentWeapon.SkillAccuracyProcBonus, _currentWeapon.SkillRecoilProcBonus, _currentWeapon.SkillDamageProcBonus, _currentWeapon.SkillPierceProcBonus, _currentWeapon.SkillMobilityProcBonus };
		_additionModCharacteristics = new float[7];
		_multiplicationModCharacteristics = new float[7];
		_weaponStats = Main.UserInfo.Mastering.WeaponsStats[_wid];
		_currentWeapon.LoadTable(Globals.I.weapons[_wid]);
		UpdateCharacteristics();
		ShowWeaponViewer(weapon.CurrentWeapon.type);
		Main.UserInfo.weaponsStates[_wid].CurrentWeapon.ApplyModsEffect(_suitWeaponMods);
		Show(0.5f, 0f);
		MainGUI.Instance.MasteringBtnClicked = false;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		_tempSkin = UiState.skin;
		UiState.skin = MasteringSkin;
		UiState.enabled = !PopupGUI.IsAnyPopupShow && _weaponObject != null;
		DrawBackground();
		DrawWeaponViewer();
		ui.GuiBeginGroup(Rect);
		DrawCloseButton();
		DrawWindowHeader();
		_masteringVisibility = ((!_zoomed) ? (1f - ZoomTimer.Time * 4f) : (4f * ZoomTimer.Time)) * visibility;
		ui.color = Colors.alpha(ui.color, _masteringVisibility);
		UiState.enabled = !_zoomed && !PopupGUI.IsAnyPopupShow && _weaponObject != null;
		DrawScrollList();
		DrawCurrentWeaponMods();
		DrawModDescription(_selectedMod);
		DrawCurrentWeaponInfo();
		_effectsLabels = new string[8]
		{
			Language.Accuracy,
			Language.Impact,
			Language.Damage,
			Language.Penetration,
			Language.Mobility,
			Language.EffectiveDistance,
			Language.HearDistance,
			Language.ShotGrouping
		};
		DrawCharacteristics(new Vector2(300f, 485f), ModEffectIcons, _effectsLabels, _baseCharacteristics, _skillCharacteristics, _additionModCharacteristics, _multiplicationModCharacteristics);
		UiState.enabled = true;
		ui.GuiEndGroup();
		UiState.skin = _tempSkin;
	}

	private void DrawWindowHeader()
	{
		ui.Label(new Rect(10f, 10f, 100f, 10f), Language.WeaponCustomization.ToUpper() + " " + _currentWeapon.ShortName, CWGUI.p.MastWindowHeaderStyle);
	}

	private void DrawBackground()
	{
		ui.color = Colors.alpha(Color.white, visibility);
		ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		ui.color = Colors.alpha(ui.color, visibility);
	}

	private void DrawCharacteristics(Vector2 upperLeft, Texture2D[] icons, string[] labels, float[] weaponCharacteristics, float[] skillCharacteristic, float[] addModCharacteristics, float[] multModCharacteristics)
	{
		ui.DrawTexture(new Rect(upperLeft.x + 3f, upperLeft.y, 493f, 106f), _grayBack);
		int num = addModCharacteristics.Length;
		for (int i = 0; i < num - 3; i++)
		{
			ui.DrawTexture(new Rect(upperLeft.x + 30f, upperLeft.y + 11f + (float)(i * 16), icons[i].width, icons[i].height), icons[i]);
			ui.Label(new Rect(upperLeft.x + 44f, upperLeft.y + 11f + (float)(i * 16), 50f, 9f), labels[i], CWGUI.p.MastCharacteristicStyle);
			float num2 = weaponCharacteristics[i];
			float num3 = skillCharacteristic[i];
			float num4 = addModCharacteristics[i];
			float num5 = multModCharacteristics[i];
			DrawProgressBar(new Vector2(upperLeft.x + 117f, upperLeft.y + 11f + (float)(i * 16)), num2, num3, num4, num5, labels[i] == Language.Impact);
			string text = "<color=grey>" + weaponCharacteristics[i].ToString("F0") + "</color>";
			string text2 = num3.ToString("F0");
			string text3 = num4.ToString("F0");
			if (num5 != 0f)
			{
				num4 = Godot.Mathf.Round(num2 / 100f * num5);
			}
			string text4 = (num2 + num4 + num3).ToString("F0");
			if (num2 + num4 + num3 <= 0f)
			{
				text4 = "1";
			}
			if (num3 != 0f)
			{
				text2 = ((!(num2 + num3 > num2) && !(labels[i] == Language.Impact)) ? ("<color=" + Colors.RadarRedWeb + ">" + num3.ToString("F0") + "</color>") : ("<color=" + Colors.RadarBlueWeb + ">" + ((!(num3 > 0f)) ? string.Empty : "+") + num3.ToString("F0") + "</color>"));
			}
			if (num4 != 0f)
			{
				text3 = ((!(num2 + num4 > num2) && !(labels[i] == Language.Impact)) ? ("<color=" + Colors.RadarRedWeb + ">" + num4.ToString("F0") + "</color>") : ("<color=" + Colors.RadarGreenWeb + ">" + ((!(num4 > 0f)) ? string.Empty : "+") + num4.ToString("F0") + "</color>"));
			}
			TextAnchor alignment = CWGUI.p.MastCharacteristicStyle.alignment;
			CWGUI.p.MastCharacteristicStyle.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(upperLeft.x + 415f, upperLeft.y + 11f + (float)(i * 16), 20f, 9f), text, CWGUI.p.MastCharacteristicStyle);
			ui.Label(new Rect(upperLeft.x + 435f, upperLeft.y + 11f + (float)(i * 16), 20f, 9f), text2, CWGUI.p.MastCharacteristicStyle);
			ui.Label(new Rect(upperLeft.x + 455f, upperLeft.y + 11f + (float)(i * 16), 20f, 9f), text3, CWGUI.p.MastCharacteristicStyle);
			ui.Label(new Rect(upperLeft.x + 475f, upperLeft.y + 11f + (float)(i * 16), 20f, 9f), text4, CWGUI.p.MastCharacteristicStyle);
			CWGUI.p.MastCharacteristicStyle.alignment = alignment;
		}
		ui.DrawTexture(new Rect(upperLeft.x + 30f, upperLeft.y + 11f + 80f, icons[5].width, icons[5].height), icons[5]);
		ui.Label(new Rect(upperLeft.x + 44f, upperLeft.y + 11f + 80f, 50f, 9f), labels[5], CWGUI.p.MastCharacteristicStyle);
		float num6 = multModCharacteristics[5];
		string text5 = "+" + num6 + "%";
		if (num6 != 0f)
		{
			text5 = ((!(num6 > 0f)) ? ("<color=" + Colors.RadarRedWeb + ">" + num6 + "%</color>") : ("<color=" + Colors.RadarGreenWeb + ">+" + num6 + "%</color>"));
		}
		ui.Label(new Rect(upperLeft.x + 130f, upperLeft.y + 11f + 80f, 20f, 9f), text5, CWGUI.p.MastCharacteristicStyle);
		ui.DrawTexture(new Rect(upperLeft.x + 185f, upperLeft.y + 11f + 80f, icons[6].width, icons[6].height), icons[6]);
		ui.Label(new Rect(upperLeft.x + 199f, upperLeft.y + 11f + 80f, 50f, 9f), labels[6], CWGUI.p.MastCharacteristicStyle);
		float num7 = ((!(addModCharacteristics[6] > 0f)) ? 0f : addModCharacteristics[6]);
		string text6 = "+" + num7 + "%";
		if (num7 > 0f)
		{
			text6 = ((!(num7 > 1f)) ? ("<color=" + Colors.RadarGreenWeb + ">-" + (100f - num7 * 100f).ToString("F0") + "%</color>") : ("<color=" + Colors.RadarRedWeb + ">+" + (num7 * 100f - 100f).ToString("F0") + "%</color>"));
		}
		ui.Label(new Rect(upperLeft.x + 290f, upperLeft.y + 11f + 80f, 20f, 9f), text6, CWGUI.p.MastCharacteristicStyle);
		if (_weaponInfo.CurrentWeapon.weaponNature == WeaponNature.shotgun)
		{
			ui.DrawTexture(new Rect(upperLeft.x + 345f, upperLeft.y + 11f + 80f, icons[7].width, icons[7].height), icons[7]);
			ui.Label(new Rect(upperLeft.x + 359f, upperLeft.y + 11f + 80f, 50f, 9f), labels[7], CWGUI.p.MastCharacteristicStyle);
			float num8 = multModCharacteristics[7];
			string text7 = ((!(num8 > 1f)) ? ("<color=" + Colors.RadarGreenWeb + ">-" + (100f - num8 * 100f).ToString("F0") + "%</color>") : ("<color=" + Colors.RadarRedWeb + ">+" + (num8 * 100f - 100f).ToString("F0") + "%</color>"));
			ui.Label(new Rect(upperLeft.x + 453f, upperLeft.y + 11f + 80f, 20f, 9f), text7, CWGUI.p.MastCharacteristicStyle);
		}
	}

	private void DrawProgressBar(Vector2 upperLeft, float baseValue, float skillVal, float addModVal, float multModVal, bool inverse = false)
	{
		baseValue = Mathf.Min(Godot.Mathf.Round(baseValue), 100f);
		_charactBarBack.wrapMode = TextureWrapMode.Repeat;
		Rect position = new Rect(upperLeft.x, upperLeft.y, 300f, _charactBarBack.height);
		ui.DrawTextureWithTexCoords(position, _charactBarBack, new Rect(0f, 0f, position.width / (float)_charactBarBack.width, position.height / (float)_charactBarBack.height));
		_charactBarFilled.wrapMode = TextureWrapMode.Repeat;
		Rect position2 = new Rect(upperLeft.x, upperLeft.y, baseValue * 3f, _charactBarFilled.height);
		ui.DrawTextureWithTexCoords(position2, _charactBarFilled, new Rect(0f, 0f, position2.width / (float)_charactBarFilled.width, position2.height / (float)_charactBarFilled.height));
		ui.GuiBeginGroup(new Rect(upperLeft.x, upperLeft.y, 300f, _charactBarBack.height));
		if (multModVal != 0f)
		{
			Texture2D charactBarBlue = _charactBarBlue;
			charactBarBlue.wrapMode = TextureWrapMode.Repeat;
			float num = Godot.Mathf.Round(skillVal);
			Rect position3 = new Rect(baseValue * 3f, 0f, num * 3f, charactBarBlue.height);
			ui.DrawTextureWithTexCoords(position3, charactBarBlue, new Rect(0f, 0f, position3.width / (float)charactBarBlue.width, position3.height / (float)charactBarBlue.height));
			charactBarBlue = ((!(multModVal < 0f) || inverse) ? _charactBarGreen : _charactBarRed);
			charactBarBlue.wrapMode = TextureWrapMode.Repeat;
			num = Godot.Mathf.Round(baseValue / 100f * multModVal);
			position3 = new Rect((skillVal + baseValue) * 3f, 0f, num * 3f, charactBarBlue.height);
			ui.DrawTextureWithTexCoords(position3, charactBarBlue, new Rect(0f, 0f, position3.width / (float)charactBarBlue.width, position3.height / (float)charactBarBlue.height));
		}
		else
		{
			Texture2D charactBarBlue2 = _charactBarBlue;
			charactBarBlue2.wrapMode = TextureWrapMode.Repeat;
			Rect position4 = new Rect(baseValue * 3f, 0f, Godot.Mathf.Round(skillVal) * 3f, _charactBarBlue.height);
			ui.DrawTextureWithTexCoords(position4, charactBarBlue2, new Rect(0f, 0f, position4.width / (float)charactBarBlue2.width, position4.height / (float)charactBarBlue2.height));
			charactBarBlue2 = ((!(addModVal < 0f) || inverse) ? _charactBarGreen : _charactBarRed);
			charactBarBlue2.wrapMode = TextureWrapMode.Repeat;
			position4 = new Rect((skillVal + baseValue) * 3f, 0f, Godot.Mathf.Round(addModVal) * 3f, _charactBarBlue.height);
			ui.DrawTextureWithTexCoords(position4, charactBarBlue2, new Rect(0f, 0f, position4.width / (float)charactBarBlue2.width, position4.height / (float)charactBarBlue2.height));
		}
		ui.GuiEndGroup();
	}

	private void DrawCloseButton()
	{
		int width = CWGUI.p.closeButton.normal.background.width;
		int height = CWGUI.p.closeButton.normal.background.height;
		if (ui.Button(new Rect(Rect.width - (float)width - 10f, 5f, width, height), string.Empty, CWGUI.p.closeButton) && !PopupGUI.IsAnyPopupShow)
		{
			_currentWeapon.LoadTable(Globals.I.weapons[_wid]);
			UpdateCharacteristics();
			Main.UserInfo.weaponsStates[_wid].CurrentWeapon.ApplyModsEffect(_suitWeaponMods);
			CloseMastering();
		}
	}

	private void CloseMastering()
	{
		HideWeaponViewer(0.35f);
		Hide();
		CurrentSuit.CurrentWeaponsMods[_wid].TemporaryMods = null;
		EventFactory.Call("ShowInterface");
	}

	private void DrawScrollList()
	{
		int count = WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).MetaLevels.Count;
		bool wtaskUnlocked = _weaponStats.MetaUnlocked(0);
		_scrollRect2.Set(_scrollRect2.x, _scrollRect2.y, _scrollRect2.width, 72 * count);
		ui.DrawTexture(new Rect(_scrollRect1.xMin, _scrollRect1.yMin - 3f, _scrollRect1.width + 3f, _scrollRect1.height + 6f), _grayBack);
		_scrollPosition = ui.GuiBeginScrollView(_scrollRect1, _scrollPosition, _scrollRect2);
		_tmpWeaponExp = Main.UserInfo.Mastering.WeaponsStats[_wid].WeaponExp;
		float num = 0f;
		for (int i = 0; i < count; i++)
		{
			bool hidden = WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).MetaLevels[i].Hidden;
			if (hidden)
			{
				num = 72f;
			}
			bool metaLocked = !_weaponStats.MetaUnlocked(i - 1);
			bool metaInProgress = _weaponStats.MetaInProgress(i - 1, _currentWeapon.isPremium);
			Vector2 pos = new Vector2(_scrollRect1.xMin + 5f, _scrollRect1.yMin + (float)(i * 72) - num);
			DrawMetaLevelBar(i, pos, _weaponStats.MetaExp, metaLocked, metaInProgress, wtaskUnlocked, hidden);
		}
		if (CW.Port.GameInput.GetMouseButtonDown(1))
		{
			_selectedMod = null;
		}
		ui.GuiEndScrollView();
		if (_showWtaskHint && !ZoomTimer.IsStarted && !_zoomed)
		{
			float a = ui.CalcWidth(_currentWeapon.WtaskDescription, MainGUI.Instance.fontTahoma, 9);
			float b = ui.CalcWidth(Language.MasteringWtaskHint + ":", MainGUI.Instance.fontTahoma, 9);
			float width = Mathf.Max(a, b) + 5f;
			Rect position = new Rect(ui.MousePosition.x, ui.MousePosition.y - 32f, width, 32f);
			ui.color = new Color(1f, 1f, 1f, visibility * 0.9f);
			ui.DrawTexture(position, MainGUI.Instance.black);
			ui.color = new Color(1f, 1f, 1f, visibility);
			CWGUI.p.standartTahoma9.normal.textColor = Helpers.HexToColor("4AA5FF");
			ui.Label(new Rect(position.x + 5f, position.y - 9f, position.width, position.height), Language.MasteringWtaskHint + ":", CWGUI.p.standartTahoma9);
			CWGUI.p.standartTahoma9.normal.textColor = Colors.RadarWhite;
			ui.Label(new Rect(position.x + 5f, position.y + 5f, position.width, position.height), _currentWeapon.WtaskDescription, CWGUI.p.standartTahoma9);
		}
	}

	private void DrawCurrentWeaponInfo()
	{
		ui.DrawTexture(new Rect(0f, 535f, _mpBackGlow.width, _mpBackGlow.height), _mpBackGlow);
		UiStyle gUIStyle = new UiStyle();
		gUIStyle.normal.background = _mastBigIcon;
		UiStyle style = gUIStyle;
		if (ui.Button(new Rect(65f, 523f, _mastBigIcon.width, _mastBigIcon.height), string.Empty, style))
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.BankMPTitle, string.Empty, PopupState.buyMp, isError: false, Closable: true, string.Empty, string.Empty));
		}
		ui.Label(new Rect(30f, 537f, 40f, 40f), Main.UserInfo.Mastering.MasteringPoints.ToString(), CWGUI.p.MastMPCountStyle);
		ui.DrawTexture(new Rect(85f, 580f, _smallProgressBarBorder.width, _smallProgressBarBorder.height), _smallProgressBarBorder);
		float width = (float)(_smallProgressBarBorder.width - 2) * ((float)Main.UserInfo.Mastering.CurrentExp / (float)Main.UserInfo.Mastering.ExpToNextPoint) - 2f;
		ui.DrawTexture(new Rect(87f, 582f, width, 2f), _smallProgressBarFiller);
		string text = Helpers.SeparateNumericString(Main.UserInfo.Mastering.CurrentExp.ToString());
		TextAnchor alignment = CWGUI.p.MastModDescContentStyle.alignment;
		CWGUI.p.MastModDescContentStyle.alignment = TextAnchor.MiddleRight;
		ui.Label(new Rect(52f, 577f, 30f, 10f), text, CWGUI.p.MastModDescContentStyle);
		text = Helpers.SeparateNumericString(Main.UserInfo.Mastering.ExpToNextPoint.ToString());
		CWGUI.p.MastModDescContentStyle.alignment = alignment;
		ui.Label(new Rect(85 + _smallProgressBarBorder.width + 4, 577f, 30f, 10f), text, CWGUI.p.MastModDescContentStyle);
		string text2 = ((_weaponStats.WeaponExp >= 100000) ? Helpers.KFormat(_weaponStats.WeaponExp) : Helpers.SeparateNumericString(_weaponStats.WeaponExp.ToString("F0")));
		ui.DrawTexture(new Rect(165f, 553f, _expIcon.width, _expIcon.height), _expIcon);
		ui.Label(new Rect(195f, 551f, 70f, 15f), text2, CWGUI.p.MastExpCountStyle);
		alignment = CWGUI.p.MastModDescContentStyle.alignment;
		CWGUI.p.MastModDescContentStyle.alignment = TextAnchor.MiddleCenter;
		ui.Label(new Rect(145f, 568f, 150f, 9f), Language.MasteringWeaponExp, CWGUI.p.MastModDescContentStyle);
		CWGUI.p.MastModDescContentStyle.alignment = alignment;
		float num = ui.CalcWidth(text2, CWGUI.p.MastExpCountStyle.font, CWGUI.p.MastExpCountStyle.fontSize);
		int value = Main.UserInfo.userStats.weaponKills[(int)_currentWeapon.type];
		ui.DrawTexture(new Rect(200f + num, 550f, KillsIcon.width, KillsIcon.height), KillsIcon);
		ui.Label(new Rect(203f + num + (float)KillsIcon.width, 551f, 70f, 15f), Helpers.KFormat(value), CWGUI.p.MastExpCountStyle);
	}

	private void DrawModDescription(MasteringMod mod)
	{
		ui.DrawTexture(new Rect(5f, 465f, 295f, 60f), _opticBack);
		ui.DrawTexture(new Rect(300f, 465f, 497f, 17f), _opticBack);
		if (mod == null)
		{
			return;
		}
		WeaponSpecificModInfo weaponSpecificModInfo = mod.WeaponSpecificInfo[_wid];
		bool flag = Main.UserInfo.Mastering.WeaponsStats[_wid].ModUnlocked(weaponSpecificModInfo.Level, weaponSpecificModInfo.Index);
		bool flag2 = Main.UserInfo.Mastering.WeaponsStats[_wid].ModUnlocked(weaponSpecificModInfo.ParentLevel, weaponSpecificModInfo.ParentIndex);
		bool flag3 = Main.UserInfo.Mastering.WeaponsStats[_wid].MetaUnlocked(weaponSpecificModInfo.Level);
		ui.Label(new Rect(10f, 465f, 250f, 20f), (!mod.IsCamo) ? mod.FullName : mod.ShortName, CWGUI.p.MastModDescHeaderStyle);
		ui.Label(new Rect(10f, 475f, 245f, 45f), (!mod.IsCamo) ? mod.Description : mod.FullName, CWGUI.p.MastModDescContentStyle);
		if (!flag)
		{
			DrawModPrice(new Vector2(252f, 468f), weaponSpecificModInfo.Mp);
			int width = CWGUI.p.MastUnlockBtnStyle.normal.background.width;
			int height = CWGUI.p.MastUnlockBtnStyle.normal.background.height;
			if (flag3 && ((weaponSpecificModInfo.HasParent && flag2) || !weaponSpecificModInfo.HasParent) && ui.Button(new Rect(264f, 490f, width, height), string.Empty, CWGUI.p.MastUnlockBtnStyle))
			{
				object[] args = new object[4] { _currentWeapon.type, mod, weaponSpecificModInfo.Level, weaponSpecificModInfo.Index };
				EventFactory.Call("ShowPopup", new Popup(WindowsID.BuyMod, Language.MasteringPopupModBuyHeader, Language.MasteringPopupModBuyBody, () =>
				{
					EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.MasteringPopupModBuyHeader, Language.MasteringPopupModBuyComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
					Audio.Play(ModBuyAudioClip);
				}, PopupState.buyMasteringMod, isError: false, Closable: true, args));
			}
		}
		if (mod.ShotGrouping.Val > 0f)
		{
			string text = ((!(mod.ShotGrouping.Val > 1f)) ? ("<color=" + Colors.RadarGreenWeb + ">-" + (100f - mod.ShotGrouping.Val * 100f).ToString("F0") + "%</color>") : ("<color=" + Colors.RadarRedWeb + ">+" + (mod.ShotGrouping.Val * 100f - 100f).ToString("F0") + "%</color>"));
			_modEffects = new string[8]
			{
				mod.Accuracy.StrVal,
				mod.Recoil.StrVal,
				mod.Damage.StrVal,
				mod.Penetration.StrVal,
				mod.Mobility.StrVal,
				mod.EffectiveDistance.StrVal,
				mod.HearDistance.StrVal,
				text
			};
		}
		else
		{
			_modEffects = new string[7]
			{
				mod.Accuracy.StrVal,
				mod.Recoil.StrVal,
				mod.Damage.StrVal,
				mod.Penetration.StrVal,
				mod.Mobility.StrVal,
				mod.EffectiveDistance.StrVal,
				mod.HearDistance.StrVal
			};
		}
		for (int num = 0; num < _modEffects.Length; num++)
		{
			float top = 465f + (float)(17 - ModEffectIcons[num].height) * 0.5f;
			ui.DrawTexture(new Rect(350 + 55 * num, top, ModEffectIcons[num].width, ModEffectIcons[num].height), ModEffectIcons[num]);
			bool flag4 = _effectsLabels[num] == Language.Impact || _effectsLabels[num] == Language.HearDistance;
			string text2 = ((!string.IsNullOrEmpty(_modEffects[num])) ? _modEffects[num] : "<color=grey>---</color>");
			if (!string.IsNullOrEmpty(_modEffects[num]))
			{
				text2 = ((!_modEffects[num].Contains("-")) ? ("<color=" + ((!flag4) ? Colors.RadarGreenWeb : Colors.RadarRedWeb) + ">+" + _modEffects[num]) : ("<color=" + ((!flag4) ? Colors.RadarRedWeb : Colors.RadarGreenWeb) + ">" + _modEffects[num])) + "</color>";
			}
			ui.Label(new Rect(355 + ModEffectIcons[num].width + 55 * num, 469f, 50f, 9f), text2, CWGUI.p.MastCharacteristicStyle);
		}
	}

	private void DrawModPrice(Vector2 leftTop, int price)
	{
		ui.DrawTexture(new Rect(leftTop.x, leftTop.y, _mpPriceBack.width, _mpPriceBack.height), _mpPriceBack);
		ui.DrawTexture(new Rect(leftTop.x + 25f, leftTop.y + 1f, _mpBirdSmall.width, _mpBirdSmall.height), _mpBirdSmall);
		ui.Label(new Rect(leftTop.x, leftTop.y + 3f, 25f, 10f), price.ToString(), CWGUI.p.MastMPPriceStyle);
	}

	private void DrawCurrentWeaponMods()
	{
		ModBar(new Vector2(305f, 332f), ModType.silencer, WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).SilencerAvailable);
		ModBar(new Vector2(472f, 332f), ModType.optic, WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).OpticAvailable);
		ModBar(new Vector2(305f, 406f), ModType.tactical, WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).TacticalAvailable);
		ModBar(new Vector2(472f, 406f), ModType.ammo, WeaponModsStorage.Instance().GetModsByWeaponId((int)_currentWeapon.type).AmmoTypeAvailable);
		int width = CWGUI.p.MastSaveBtnStyle.normal.background.width;
		int height = CWGUI.p.MastSaveBtnStyle.normal.background.height;
		if (!ui.Button(new Rect(710f, 430f, width, height), Language.Save.ToUpper(), CWGUI.p.MastSaveBtnStyle))
		{
			return;
		}
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		int weaponId = (int)_currentWeapon.type;
		foreach (KeyValuePair<ModType, int> tempWeaponMod in _tempWeaponMods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(tempWeaponMod.Value);
			if (!modById.IsCamo)
			{
				string key = modById.WeaponSpecificInfo[_wid].Level + "_" + modById.WeaponSpecificInfo[_wid].Index;
				dictionary.Add(key, modById.Id);
			}
		}
		dictionary.Add("camo", _tempWeaponMods[ModType.camo]);
		string text = ArrayUtility.ToJSON(dictionary);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, Language.MasteringPopupSaveModHeader, Language.MasteringPopupSaveModProcess, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		Main.AddDatabaseRequestCallBack<MasteringSaveSuits>(() =>
		{
			Audio.Play(ModSaveAudioClip);
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.MasteringPopupSaveModHeader, Language.MasteringPopupSaveModComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
			Main.UserInfo.weaponsStates[weaponId].CurrentWeapon.ApplyModsEffect(_tempWeaponMods);
			CurrentSuit.CurrentWeaponsMods[_wid].Mods = new Dictionary<ModType, int>(_tempWeaponMods);
			if (_weaponInfo.repair_info != (float)_currentWeapon.durability)
			{
				if (_currentWeapon.weaponUseType == WeaponUseType.Primary)
				{
					Main.UserInfo.suits[(int)Main.UserInfo.suitNameIndex].primaryIndex = (int)_currentWeapon.type;
				}
				else
				{
					Main.UserInfo.suits[(int)Main.UserInfo.suitNameIndex].secondaryIndex = (int)_currentWeapon.type;
				}
				Main.AddDatabaseRequest<SaveProfile>(new object[0]);
			}
			CloseMastering();
		}, () =>
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.MasteringPopupSaveModHeader, Language.MasteringPopupSaveModComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.Error, Language.MasteringPopupSaveModError, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		}, new object[3]
		{
			Main.UserInfo.suitNameIndex,
			text,
			weaponId
		});
	}

	private void DrawMetaLevelBar(int metaLevelIndex, Vector2 pos, int metaExp, bool metaLocked, bool metaInProgress, bool wtaskUnlocked = false, bool hiddenMetaLevel = false)
	{
		if (hiddenMetaLevel)
		{
			return;
		}
		int type = (int)_currentWeapon.type;
		MasteringMetaLevel masteringMetaLevel = WeaponModsStorage.Instance().GetModsByWeaponId(type).MetaLevels[metaLevelIndex];
		List<MasteringMod> mods = masteringMetaLevel.Mods;
		bool flag = metaLevelIndex == 1;
		if (metaLocked)
		{
			ui.DrawTexture(new Rect(pos.x, pos.y, _modBackRed.width, _modBackRed.height), _modBackRed);
			string text = Helpers.SeparateNumericString(masteringMetaLevel.ExpToUnlock.ToString("F0"));
			if (metaInProgress || (_currentWeapon.isPremium && !wtaskUnlocked && flag))
			{
				float num = 0f;
				string text2 = Helpers.SeparateNumericString(metaExp.ToString("F0")) + " / " + text;
				if (flag)
				{
					text = Helpers.SeparateNumericString(Main.UserInfo.weaponsStates[type].CurrentWeapon.wtask.count.ToString("F0"));
					num = Main.UserInfo.weaponsStates[type].wtaskProgress;
					text2 = Helpers.SeparateNumericString(Main.UserInfo.weaponsStates[type].wtaskCurrent.ToString("F0")) + " / " + text;
					if (_currentWeapon.isPremium)
					{
						text2 = string.Empty;
					}
					ui.DrawTexture(new Rect(pos.x + 2f, pos.y + 54f, _expBarBack.width + 26, _expBarBack.height), _expBarBack);
					ui.DrawTexture(new Rect(pos.x + 2f, pos.y + 54f, (float)(_expBarBack.width + 26) * num, _expBarBack.height), _expBar);
					if (!_currentWeapon.isPremium)
					{
						_showWtaskHint = new Rect(pos.x, pos.y, _modBackRed.width, _modBackRed.height).Contains(ui.MousePosition);
					}
				}
				else
				{
					num = (float)metaExp / (float)masteringMetaLevel.ExpToUnlock;
					ui.DrawTexture(new Rect(pos.x + 28f, pos.y + 54f, _expBarBack.width, _expBarBack.height), _expBarBack);
					ui.DrawTexture(new Rect(pos.x + 28f, pos.y + 54f, (float)_expBarBack.width * num, _expBarBack.height), _expBar);
					int width = CWGUI.p.MastUnlockBtnStyle.normal.background.width;
					int height = CWGUI.p.MastUnlockBtnStyle.normal.background.height;
					if (ui.Button(new Rect(pos.x + 15f, pos.y + 30f, width, height), string.Empty, CWGUI.p.MastUnlockBtnStyle))
					{
						object[] args = new object[2]
						{
							(int)_currentWeapon.type,
							masteringMetaLevel
						};
						EventFactory.Call("ShowPopup", new Popup(WindowsID.BuyMod, Language.MasteringPopupMetaBuyHeader, Language.MasteringPopupMetaBuyBody, () =>
						{
							EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.MasteringPopupMetaBuyHeader, Language.MasteringPopupMetaBuyComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
							Audio.Play(MainGUI.Instance.buy_sound);
						}, PopupState.buyMasteringMetaLevel, isError: false, Closable: true, args));
					}
				}
				ui.Label(new Rect(pos.x + (float)_expIcon.width, pos.y + 54f, _expBarBack.width, 9f), text2, CWGUI.p.MastProgressBarLabelStyle);
			}
			else
			{
				if (!flag)
				{
					ui.DrawTexture(new Rect(pos.x + 15f, pos.y + 24f, _modLockedIcon.width, _modLockedIcon.height), _modLockedIcon);
					_tmpWeaponExp -= masteringMetaLevel.ExpToUnlock;
					int num2 = masteringMetaLevel.ExpToUnlock;
					if (_tmpWeaponExp < 0)
					{
						num2 = masteringMetaLevel.ExpToUnlock + _tmpWeaponExp;
					}
					if (!_currentWeapon.isPremium && !wtaskUnlocked && num2 > 0)
					{
						text = Helpers.SeparateNumericString(num2.ToString()) + " / " + Helpers.SeparateNumericString(masteringMetaLevel.ExpToUnlock.ToString());
					}
				}
				ui.Label(new Rect(pos.x + (float)_expIcon.width, pos.y + 54f, _expBarBack.width, 9f), text, CWGUI.p.MastProgressBarLabelStyle);
			}
			if (!flag)
			{
				ui.DrawTexture(new Rect(pos.x + 2f, pos.y + 54f, _expIcon.width, _expIcon.height), _expIcon);
			}
		}
		else
		{
			ui.DrawTexture(new Rect(pos.x, pos.y, _modBackGray.width, _modBackGray.height), _modBackGray);
		}
		if (mods != null)
		{
			for (int num3 = 0; num3 < mods.Count; num3++)
			{
				if (mods[num3] == null)
				{
					continue;
				}
				Texture2D texture2D = null;
				Texture2D texture2D2 = null;
				WeaponSpecificModInfo weaponSpecificModInfo = mods[num3].WeaponSpecificInfo[type];
				bool flag2 = !Main.UserInfo.Mastering.WeaponsStats[type].ModUnlocked(metaLevelIndex - 1, num3 + 1);
				bool flag3 = !Main.UserInfo.Mastering.WeaponsStats[type].MetaUnlocked(weaponSpecificModInfo.ParentLevel);
				if (!mods[num3].IsCamo)
				{
					int indexFromType = GetIndexFromType(mods[num3].Type);
					texture2D = ModTypeBorders[indexFromType];
					texture2D2 = ModTypeIcons[indexFromType];
				}
				if (weaponSpecificModInfo.ParentLevel > -1 && weaponSpecificModInfo.ParentIndex > 0)
				{
					int num4 = num3;
					int num5 = mods[num3].WeaponSpecificInfo[type].ParentIndex - 1;
					int parentLevel = mods[num3].WeaponSpecificInfo[type].ParentLevel;
					int level = mods[num3].WeaponSpecificInfo[type].Level;
					float num6 = pos.x + 50f + (float)_modEmpty.width * 0.5f + (float)(num3 * (_modEmpty.width + 7));
					if (level != parentLevel)
					{
						float num7 = 28f;
						float num8 = pos.y + 4f - num7;
						if (metaLocked)
						{
							if (Godot.Mathf.Abs(level - parentLevel) > 1)
							{
								num7 = 28 + 72 * (Godot.Mathf.Abs(level - parentLevel) - 1);
								num8 = pos.y + 4f - num7;
								if (!flag3)
								{
									ui.DrawTexture(new Rect(num6, num8, 2f, 76f), _grayScrollFill);
								}
								else
								{
									ui.DrawTexture(new Rect(num6, num8, 2f, 4f), _grayScrollFill);
								}
								for (int num9 = 0; num9 < Godot.Mathf.Abs(level - parentLevel) - 1; num9++)
								{
									bool flag4 = Main.UserInfo.Mastering.WeaponsStats[(int)_currentWeapon.type].MetaUnlocked(parentLevel + num9 + 1);
									ui.DrawTexture(new Rect(num6, num8 + 18f + (float)(72 * num9), 2f, (!flag4) ? 58 : 72), _grayScrollFill);
								}
								ui.DrawTexture(new Rect(num6, pos.y + 4f - 10f, 2f, 10f), _grayScrollFill);
							}
							else
							{
								ui.DrawTexture(new Rect(num6, num8, 2f, (!flag3) ? 28 : 4), _grayScrollFill);
								if (flag3)
								{
									ui.DrawTexture(new Rect(num6, num8 + 18f, 2f, 10f), _grayScrollFill);
								}
							}
						}
						else
						{
							if (Godot.Mathf.Abs(level - parentLevel) > 1)
							{
								num7 = 28 + 72 * (Godot.Mathf.Abs(level - parentLevel) - 1);
								num8 = pos.y + 4f - num7;
							}
							ui.DrawTexture(new Rect(num6, num8, 2f, num7), _grayScrollFill);
						}
						if (num4 != num5)
						{
							float top = num8 - 22f;
							num7 = 33 * (num5 - num4);
							bool flag5 = num4 < num5;
							ui.DrawTexture(new Rect(num6, top, 2f, 22f), _grayScrollFill);
							if (flag5)
							{
								ui.DrawTexture(new Rect(num6, top, num7 * (float)(num5 - num4), 2f), _grayScrollFill);
							}
							else
							{
								num7 = (float)(33 * (num4 - num5)) + 22f;
								ui.DrawTexture(new Rect(num6 - num7, top, num7, 2f), _grayScrollFill);
							}
						}
					}
					else
					{
						float left = num6 + 22f;
						int num10 = 11;
						if (num4 < num5)
						{
							if (Godot.Mathf.Abs(num4 - num5) > 1)
							{
								num10 = 44 * (Godot.Mathf.Abs(num4 - num5) - 1) + 11 * Godot.Mathf.Abs(num4 - num5);
							}
							ui.DrawTexture(new Rect(left, pos.y + 4f + 22f, num10, 2f), _grayScrollFill);
						}
						else
						{
							left = num6 - 22f;
							if (Godot.Mathf.Abs(num4 - num5) > 1)
							{
								num10 = 44 * (Godot.Mathf.Abs(num4 - num5) - 1) + 11 * Godot.Mathf.Abs(num4 - num5);
							}
							left -= (float)num10;
							ui.DrawTexture(new Rect(left, pos.y + 4f + 22f, num10, 2f), _grayScrollFill);
						}
					}
				}
				float num11 = pos.x + 50f + (float)(num3 * (_modEmpty.width + 7));
				ui.DrawTexture(new Rect(num11, pos.y + 3f, _modEmpty.width, _modEmpty.height), _modEmpty);
				if (mods[num3].BigIcon != null)
				{
					Texture2D bigIcon = mods[num3].BigIcon;
					float left2 = num11 + (float)(_modEmpty.width - bigIcon.width) * 0.5f;
					float top2 = pos.y + (float)(_modEmpty.height - bigIcon.height) * 0.5f + 1f;
					ui.DrawTexture(new Rect(left2, top2, bigIcon.width, bigIcon.height), bigIcon);
				}
				if (!mods[num3].IsCamo)
				{
					ui.DrawTexture(new Rect(num11 + 3f, pos.y + 5f, texture2D2.width, texture2D2.height), texture2D2);
				}
				if (flag2)
				{
					ui.DrawTexture(new Rect(num11 - 1f, pos.y + 2f, _fade.width, _fade.height), _fade);
					ui.DrawTexture(new Rect(num11 + 28f, pos.y + 26f, _modLockedIcon.width, _modLockedIcon.height), _modLockedIcon);
					if (new Rect(num11, pos.y, _modEmpty.width, _modEmpty.height).Contains(ui.MousePosition) && mods[num3].WeaponSpecificInfo[type].Mp > 0)
					{
						DrawModPrice(new Vector2(num11 + 2f, pos.y - 11f), mods[num3].WeaponSpecificInfo[type].Mp);
					}
				}
				if (_selectedMod == mods[num3])
				{
					ui.DrawTexture(new Rect(num11 - 35f, pos.y - 34f, _modSelectedBorder.width, _modSelectedBorder.height), _modSelectedBorder);
				}
				else if (!mods[num3].IsCamo)
				{
					ui.DrawTexture(new Rect(num11 + 1f, pos.y + 3f, texture2D.width, texture2D.height), texture2D);
				}
				if (_tempWeaponMods.ContainsKey(mods[num3].Type) && _tempWeaponMods[mods[num3].Type] == mods[num3].Id)
				{
					ui.DrawTexture(new Rect(num11 - 1f, pos.y + 2f, _modInstalledBorder.width, _modInstalledBorder.height), _modInstalledBorder);
				}
				if (ui.Button(new Rect(num11, pos.y + 3f, _modEmpty.width, _modEmpty.height), string.Empty, CWGUI.p.MastModBtnStyle) && _loadingModId == -1 && true)
				{
					Audio.Play(ModSelectAudioClip);
					_selectedMod = mods[num3];
					if (Main.UserInfo.Mastering.WeaponsStats[(int)_currentWeapon.type].ModUnlocked(_selectedMod.WeaponSpecificInfo[type].Level, _selectedMod.WeaponSpecificInfo[type].Index))
					{
						if (_selectedMod.Prefab == null && !_selectedMod.IsBasic && !_selectedMod.IsCamo && !_selectedMod.IsAmmo)
						{
							_loadingModId = mods[num3].Id;
							Loader.DownloadModLod(mods[num3], () =>
							{
								if (OnModSelect(_selectedMod) && _selectedMod != null)
								{
									Audio.Play(ModInstallAudioClip);
									_currentWeapon.LoadTable(Globals.I.weapons[_wid]);
									UpdateCharacteristics();
								}
							});
						}
						else
						{
							SetMod(mods[num3]);
							Audio.Play(ModInstallAudioClip);
							_currentWeapon.LoadTable(Globals.I.weapons[_wid]);
							UpdateCharacteristics();
						}
					}
				}
				if (mods[num3].Id == _loadingModId || mods[num3].BigIcon == null)
				{
					Rect position = new Rect(num11 + 12f, pos.y + 14f, _krutilka.width, _krutilka.height);
					ui.GuiRotateAroundPivot(180f * CW.Port.GameTime.time, position.center);
					ui.DrawTexture(position, _krutilka);
					ui.GuiRotateAroundPivot(-180f * CW.Port.GameTime.time, position.center);
				}
			}
		}
		if (!flag)
		{
			if (metaLevelIndex > 1)
			{
				metaLevelIndex--;
			}
			string text3 = ((metaLevelIndex >= 10) ? metaLevelIndex.ToString() : ("0" + metaLevelIndex));
			ui.Label(new Rect(pos.x + 10f, pos.y + 15f, 30f, 14f), text3, (!metaLocked || metaInProgress) ? CWGUI.p.MastUnlockedMetaLevelIndexStyle : CWGUI.p.MastLockedMetaLevelIndexStyle);
			return;
		}
		if (Main.UserInfo.Mastering.WeaponsStats[type].WtaskMetaUnlocked || _currentWeapon.isPremium)
		{
			ui.DrawTexture(new Rect(pos.x + 6f, pos.y + 4f, _wTask.width, _wTask.height), _wTask);
		}
		else if (ui.Button(new Rect(pos.x + 6f, pos.y + 4f, _wTask.width, _wTask.height), string.Empty, CWGUI.p.MastWtaskBtnStyle))
		{
			BuyWtask.unlockWtaskCached = type;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.KitUnlock, Language.ThePurchaseOfModification + Main.UserInfo.weaponsStates[type].CurrentWeapon.WtaskName, "qq", PopupState.wtaskUnlock, isError: false, Closable: true, string.Empty, string.Empty));
		}
		int wtaskProgress = Main.UserInfo.weaponsStates[(int)_currentWeapon.type].wtaskProgress100;
		ui.Label(new Rect(pos.x + 6f, pos.y + 37f, _wTask.width, 10f), wtaskProgress + "%", CWGUI.p.MastWTaskProgressStyle);
	}

	private void ModBar(Vector2 pos, ModType type, bool availableToInstall)
	{
		_modTypeNames = new string[4]
		{
			Language.Sight,
			Language.MuzzleDevice,
			Language.TacticalDevice,
			Language.AmmoType
		};
		int indexFromType = GetIndexFromType(type);
		Texture2D image = ModTypeSubstrates[indexFromType];
		Texture2D texture2D = ModTypeIcons[indexFromType];
		string text = _modTypeNames[indexFromType];
		UiStyle mastCurrentModsHeaderStyle = CWGUI.p.MastCurrentModsHeaderStyle;
		UiStyle mastCurrentModsNameStyle = CWGUI.p.MastCurrentModsNameStyle;
		ui.DrawTexture(new Rect(pos.x, pos.y - 15f, texture2D.width, texture2D.height), texture2D);
		ui.Label(new Rect(pos.x + 15f, pos.y - 17f, 128f, mastCurrentModsHeaderStyle.fontSize), text, mastCurrentModsHeaderStyle);
		ui.DrawTexture(new Rect(pos.x, pos.y, 162f, 56f), image);
		ui.DrawTexture(new Rect(pos.x + 4f, pos.y + 4f, _modEmpty.width, _modEmpty.height), _modEmpty);
		if (!availableToInstall)
		{
			ui.DrawTexture(new Rect(pos.x + 6f, pos.y + 5f, _modUnavailable.width, _modUnavailable.height), _modUnavailable);
			ui.Label(new Rect(pos.x + (float)_modEmpty.width + 6f, pos.y + 6f, 128f, mastCurrentModsNameStyle.fontSize), "<color=red>" + Language.ModSlotUnavailable + "</color>", mastCurrentModsNameStyle);
			return;
		}
		int id = (_tempWeaponMods.ContainsKey(type) ? _tempWeaponMods[type] : 0);
		MasteringMod modById = ModsStorage.Instance().GetModById(id);
		if (modById == null)
		{
			return;
		}
		if (modById.BigIcon != null)
		{
			float left = pos.x + 4f + (float)(_modEmpty.width - modById.BigIcon.width) * 0.5f;
			float top = pos.y + 4f + (float)(_modEmpty.height - modById.BigIcon.height) * 0.5f;
			ui.DrawTexture(new Rect(left, top, modById.BigIcon.width, modById.BigIcon.height), modById.BigIcon);
		}
		else
		{
			Rect position = new Rect(pos.x + 16f, pos.y + 15f, _krutilka.width, _krutilka.height);
			ui.GuiRotateAroundPivot(180f * CW.Port.GameTime.time, position.center);
			ui.DrawTexture(position, _krutilka);
			ui.GuiRotateAroundPivot(-180f * CW.Port.GameTime.time, position.center);
		}
		ui.Label(new Rect(pos.x + (float)_modEmpty.width + 6f, pos.y + 6f, 128f, mastCurrentModsNameStyle.fontSize), modById.ShortName, mastCurrentModsNameStyle);
		if (modById.ShotGrouping.Val > 0f)
		{
			string text2 = ((!(modById.ShotGrouping.Val > 1f)) ? ("<color=" + Colors.RadarGreenWeb + ">-" + (100f - modById.ShotGrouping.Val * 100f).ToString("F0") + "%</color>") : ("<color=" + Colors.RadarRedWeb + ">+" + (modById.ShotGrouping.Val * 100f - 100f).ToString("F0") + "%</color>"));
			_TmodEffects = new string[8]
			{
				modById.Accuracy.StrVal,
				modById.Recoil.StrVal,
				modById.Damage.StrVal,
				modById.Penetration.StrVal,
				modById.Mobility.StrVal,
				modById.EffectiveDistance.StrVal,
				modById.HearDistance.StrVal,
				text2
			};
		}
		else
		{
			_TmodEffects = new string[7]
			{
				modById.Accuracy.StrVal,
				modById.Recoil.StrVal,
				modById.Damage.StrVal,
				modById.Penetration.StrVal,
				modById.Mobility.StrVal,
				modById.EffectiveDistance.StrVal,
				modById.HearDistance.StrVal
			};
		}
		_TmodEffectsToDraw = new string[_TmodEffects.Length];
		_TmodEffectsNameToDraw = new string[_TmodEffects.Length];
		_TeffectIcon = new Texture2D[_TmodEffects.Length];
		int num = 0;
		for (int i = 0; i < _TmodEffects.Length; i++)
		{
			if (!string.IsNullOrEmpty(_TmodEffects[i]))
			{
				if (num > 4)
				{
					break;
				}
				_TmodEffectsToDraw[num] = _TmodEffects[i];
				_TmodEffectsNameToDraw[num] = _effectsLabels[i];
				_TeffectIcon[num] = ModEffectIcons[i];
				num++;
			}
		}
		float num2 = 5f;
		for (int j = 0; j < _TmodEffectsToDraw.Length; j++)
		{
			if (!string.IsNullOrEmpty(_TmodEffectsToDraw[j]))
			{
				if (j == 2)
				{
					num2 = 5f;
				}
				Texture2D texture2D2 = _TeffectIcon[j];
				string text3 = _TmodEffectsToDraw[j];
				float num3 = pos.y + (float)((j <= 1) ? 25 : 40);
				ui.DrawTexture(new Rect(pos.x + (float)_modEmpty.width + num2, num3 + (float)(9 - texture2D2.height) * 0.5f, texture2D2.width, texture2D2.height), texture2D2);
				num2 += (float)(texture2D2.width + 3);
				bool flag = texture2D2 == ModEffectIcons[1] || texture2D2 == ModEffectIcons[6];
				string text4 = ((!text3.Contains("-")) ? ("<color=" + ((!flag) ? Colors.RadarGreenWeb : Colors.RadarRedWeb) + ">+" + text3) : ("<color=" + ((!flag) ? Colors.RadarRedWeb : Colors.RadarGreenWeb) + ">" + text3)) + "</color>";
				ui.Label(new Rect(pos.x + (float)_modEmpty.width + num2, num3, 50f, 9f), text4, CWGUI.p.MastCharacteristicStyle);
				num2 += ui.CalcWidth((!text3.Contains("-")) ? ("+" + text3) : text3, CWGUI.p.MastCharacteristicStyle.font, CWGUI.p.MastCharacteristicStyle.fontSize);
			}
		}
	}

	private int GetIndexFromType(ModType type)
	{
		return (int)((type <= ModType.camo) ? type : (type - 1));
	}

	private void CamouflageBar(Vector2 pos, float zoomWidth)
	{
		int count = Main.UserInfo.Mastering.WeaponsStats[_wid].Camouflages.Count;
		if (count < 2)
		{
			return;
		}
		int num = 40;
		bool flag = false;
		_camoScrollOuterRect.Set(pos.x, pos.y - (float)num, zoomWidth, _camoScrollOuterRect.height);
		_camoScrollInnerRect.Set(pos.x, pos.y, (float)count * 30.1f, _camoScrollInnerRect.height);
		Rect position = new Rect(_camoScrollOuterRect.x, _camoScrollOuterRect.y + (float)num, _camoScrollOuterRect.width, _camoScrollOuterRect.height - (float)num);
		ui.DrawTexture(position, _grayBack);
		_mouseInCamoRect = position.Contains(ui.MousePosition);
		if (_mouseInCamoRect)
		{
			Vector2 mousePosition = ui.MousePosition;
			float num2 = Godot.Mathf.Abs(pos.x + _camoScrollOuterRect.width * 0.5f - mousePosition.x);
			if (mousePosition.x < pos.x + _camoScrollOuterRect.width * 0.5f)
			{
				_camoScrollPosition.x -= CW.Port.GameTime.deltaTime * num2;
			}
			else
			{
				_camoScrollPosition.x += CW.Port.GameTime.deltaTime * num2;
				flag = true;
			}
		}
		_camoScrollPosition = ui.GuiBeginScrollView(_camoScrollOuterRect, _camoScrollPosition, _camoScrollInnerRect, UiStyle.none, UiStyle.none);
		for (int i = 0; i < Main.UserInfo.Mastering.WeaponsStats[_wid].Camouflages.Count; i++)
		{
			int num3 = Main.UserInfo.Mastering.WeaponsStats[_wid].Camouflages[i];
			MasteringMod modById = ModsStorage.Instance().GetModById(num3);
			Texture2D texture2D = ((!modById.IsBasic) ? modById.SmallIcon : BaseCamouflageIcon);
			Texture2D camouflageSelected = CamouflageSelected;
			Texture2D rarityBorder = RarityBorder;
			_camoBtnStyle.normal.background = texture2D;
			if (texture2D != null)
			{
				Rect position2 = new Rect(pos.x + 5f + (float)(i * (texture2D.width + 5)), pos.y + (float)num + 4f, texture2D.width, texture2D.height);
				if (ui.Button(position2, string.Empty, _camoBtnStyle))
				{
					SetMod(modById);
					_selectedMod = null;
					Audio.Play(Paint);
				}
				if (num3 == _tempWeaponMods[ModType.camo])
				{
					ui.DrawTexture(new Rect(pos.x + 3f + (float)(i * (texture2D.width + 5)), pos.y + (float)num + 2f, camouflageSelected.width, camouflageSelected.height), camouflageSelected);
				}
				else
				{
					string key = modById.Rarity.ToString().ToLower();
					Color color = ui.color;
					ui.color = Helpers.HexToColor(RarityColors.Colors[key].ToString().Substring(1));
					ui.DrawTexture(new Rect(pos.x + 2f + (float)(i * (texture2D.width + 5)), pos.y + (float)num + 1f, rarityBorder.width, rarityBorder.height), rarityBorder);
					ui.color = color;
				}
				if (position2.Contains(ui.MousePosition))
				{
					float num4 = ((!flag) ? position2.x : (position2.x - 144f + (float)texture2D.width));
					Rect position3 = new Rect(num4, position2.y - 36f, 144f, 32f);
					UiStyle gUIStyle = new UiStyle(CWGUI.p.standartTahoma9);
					string text = modById.Rarity.ToString().ToLower();
					ui.DrawTexture(position3, MainGUI.Instance.black);
					position3.Set(num4 + 4f, position2.y - 34f, 136f, 28f);
					gUIStyle.alignment = TextAnchor.UpperLeft;
					gUIStyle.normal.textColor = Color.white;
					ui.Label(position3, modById.ShortName, gUIStyle);
					gUIStyle.alignment = TextAnchor.UpperRight;
					gUIStyle.normal.textColor = Helpers.HexToColor(RarityColors.Colors[text].ToString().Substring(1));
					ui.Label(position3, text, gUIStyle);
					gUIStyle.alignment = TextAnchor.LowerLeft;
					gUIStyle.normal.textColor = Color.gray;
					ui.Label(position3, modById.FullName, gUIStyle);
				}
			}
		}
		ui.GuiEndScrollView();
	}

	private void SetMod(MasteringMod mod)
	{
		if (mod != null)
		{
			if (mod.IsCamo)
			{
				SetCamo(mod);
				return;
			}
			if (mod.IsAmmo)
			{
				_tempWeaponMods[ModType.ammo] = mod.Id;
				return;
			}
			Transform child = GameObject.Find("GUI/wv_weapon").transform.GetChild(0);
			Transform weaponRoot = GameObject.Find("GUI/wv_weapon").transform.GetChild(0).Find("Weapons_Root");
			RemoveOldMod(mod, child);
			InstallNewMod(mod, weaponRoot);
			DisableEmptyMounts(weaponRoot);
			DisableDisabledObjects(child);
		}
	}

	private void DisableDisabledObjects(Transform root)
	{
		foreach (KeyValuePair<ModType, int> tempWeaponMod in _tempWeaponMods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(tempWeaponMod.Value);
			if (!modById.IsCamo)
			{
				string[] disabledGameObjects = modById.WeaponSpecificInfo[_wid].DisabledGameObjects;
				foreach (string text in disabledGameObjects)
				{
					Transform transform = Utility.FindHierarchy(root, text);
					transform.gameObject.SetActive(value: false);
				}
			}
		}
	}

	private static void DisableEmptyMounts(Transform weaponRoot)
	{
		foreach (Transform item in weaponRoot)
		{
			if (!item.name.Contains("mount"))
			{
				continue;
			}
			bool flag = false;
			foreach (Transform item2 in item)
			{
				if (item2.childCount != 0)
				{
					flag = true;
				}
			}
			item.gameObject.SetActive(flag);
		}
	}

	private void InstallNewMod(MasteringMod mod, Transform weaponRoot)
	{
		Transform parent;
		if (!string.IsNullOrEmpty(mod.WeaponSpecificInfo[_wid].Device) && !mod.IsBasic)
		{
			Transform transform = weaponRoot.Find(mod.WeaponSpecificInfo[_wid].Device);
			transform.gameObject.SetActive(value: true);
			parent = transform.Find(mod.Type.ToString()).transform;
		}
		else
		{
			parent = weaponRoot.Find(mod.Type.ToString());
		}
		GameObject gameObject = null;
		if (!mod.IsBasic)
		{
			string text = mod.EngShortName + "_prefab_lod";
			gameObject = PoolManager.Spawn(text, mod.Prefab, 4);
			gameObject.transform.parent = parent;
			gameObject.transform.localPosition = mod.WeaponSpecificInfo[_wid].Shift;
			gameObject.transform.localRotation = Quaternion.identity;
			gameObject.transform.localScale = ((!(mod.WeaponSpecificInfo[_wid].Scale != Vector3.zero)) ? Vector3.one : mod.WeaponSpecificInfo[_wid].Scale);
		}
		_tempWeaponMods[mod.Type] = mod.Id;
		switch (mod.Type)
		{
		case ModType.optic:
			cWeapon.OpticMod = gameObject;
			break;
		case ModType.silencer:
			cWeapon.SilencerMod = gameObject;
			break;
		case ModType.tactical:
			cWeapon.TacticalMod = gameObject;
			break;
		}
	}

	private void RemoveOldMod(MasteringMod mod, Transform root)
	{
		MasteringMod masteringMod = null;
		if (_tempWeaponMods.ContainsKey(mod.Type))
		{
			masteringMod = ModsStorage.Instance().GetModById(_tempWeaponMods[mod.Type]);
		}
		if (masteringMod != null && !masteringMod.IsBasic)
		{
			string oldModHolder = masteringMod.EngShortName + "_prefab_lod";
			DespawnOldMod(mod, oldModHolder);
			EnableDisabledObjects(root, masteringMod);
		}
	}

	private void EnableDisabledObjects(Transform root, MasteringMod oldMod)
	{
		string[] disabledGameObjects = oldMod.WeaponSpecificInfo[_wid].DisabledGameObjects;
		foreach (string text in disabledGameObjects)
		{
			Transform transform = Utility.FindHierarchy(root, text);
			transform.gameObject.SetActive(value: true);
		}
	}

	private void DespawnOldMod(MasteringMod mod, string oldModHolder)
	{
		switch (mod.Type)
		{
		case ModType.optic:
			PoolManager.Despawn(oldModHolder, cWeapon.OpticMod);
			break;
		case ModType.silencer:
			PoolManager.Despawn(oldModHolder, cWeapon.SilencerMod);
			break;
		case ModType.tactical:
			PoolManager.Despawn(oldModHolder, cWeapon.TacticalMod);
			break;
		}
	}

	private void SetCamo(MasteringMod mod)
	{
		_tempWeaponMods[ModType.camo] = mod.Id;
		Texture texture = mod.Texture;
		GameObject.Find("GUI/wv_weapon").transform.GetChild(0).Find("weapon").GetComponent<MeshRenderer>()
			.materials[0].SetTexture("_DetailTex", texture);
		if (!Main.UserInfo.Mastering.WeaponsStats[_wid].Camouflages.Contains(mod.Id))
		{
			Main.UserInfo.Mastering.WeaponsStats[_wid].Camouflages.Add(mod.Id);
			Main.AddDatabaseRequest<MasteringSetCamouflageInfo>(new object[3]
			{
				_wid,
				mod.WeaponSpecificInfo[_wid].Level,
				mod.WeaponSpecificInfo[_wid].Index
			});
		}
	}

	private void UpdateCharacteristics()
	{
		_additionModCharacteristics = new float[8];
		_multiplicationModCharacteristics = new float[8];
		_multiplicationModCharacteristics[7] = 1f;
		foreach (KeyValuePair<ModType, int> tempWeaponMod in _tempWeaponMods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(tempWeaponMod.Value);
			if (modById != null)
			{
				if (modById.Accuracy.Multiplication)
				{
					_multiplicationModCharacteristics[0] += modById.Accuracy.PercentVal;
				}
				else
				{
					_additionModCharacteristics[0] += modById.Accuracy.Val;
				}
				if (modById.Recoil.Multiplication)
				{
					_multiplicationModCharacteristics[1] += modById.Recoil.PercentVal;
				}
				else
				{
					_additionModCharacteristics[1] += modById.Recoil.Val;
				}
				if (modById.Damage.Multiplication)
				{
					_multiplicationModCharacteristics[2] += modById.Damage.PercentVal;
				}
				else
				{
					_additionModCharacteristics[2] += modById.Damage.Val;
				}
				if (modById.Penetration.Multiplication)
				{
					_multiplicationModCharacteristics[3] += modById.Penetration.PercentVal;
				}
				else
				{
					_additionModCharacteristics[3] += modById.Penetration.Val;
				}
				if (modById.Mobility.Multiplication)
				{
					_multiplicationModCharacteristics[4] += modById.Mobility.PercentVal;
				}
				_additionModCharacteristics[4] += modById.Mobility.Val;
				if (modById.EffectiveDistance.Multiplication)
				{
					_multiplicationModCharacteristics[5] += modById.EffectiveDistance.PercentVal;
				}
				_additionModCharacteristics[5] += modById.EffectiveDistance.Val;
				if (modById.HearDistance.Multiplication)
				{
					_multiplicationModCharacteristics[6] += modById.HearDistance.PercentVal;
				}
				_additionModCharacteristics[6] += modById.HearDistance.Val;
				if (modById.ShotGrouping.Val > 0f)
				{
					_multiplicationModCharacteristics[7] += modById.ShotGrouping.Val - 1f;
				}
			}
		}
		_skillCharacteristics = new float[5] { _currentWeapon.SkillAccuracyProcBonus, _currentWeapon.SkillRecoilProcBonus, _currentWeapon.SkillDamageProcBonus, _currentWeapon.SkillPierceProcBonus, _currentWeapon.SkillMobilityProcBonus };
	}

	private void ShowWeaponViewer(Weapons type)
	{
		_weaponType = type;
		_weaponMod = false;
		_weaponName = _weaponType.ToString();
		CW.Port.Invokes.CancelInvoke(this);
		Clear();
		if (_cameraObject == null)
		{
			_cameraObject = SingletoneForm<PoolManager>.Instance["weapon_wv"].Spawn();
			_cameraObject.transform.parent = transform;
			_cameraObject.GetComponent<Camera>().targetTexture = MainGUI.Instance.masteringWeaponViewer;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		Light[] array = componentsInChildren;
		foreach (Light light in array)
		{
			light.enabled = true;
		}
		CameraListener.Enable(_cameraObject);
		isUpdating = true;
		_stateName = Loader.DownloadLodWV((int)_weaponType, PrefabDownloaded);
		_zoomed = false;
		_weaponOffset = 256f;
	}

	private void HideWeaponViewer(float obj)
	{
		CW.Port.Invokes.Invoke(this, "DelayedHide", obj);
		isUpdating = false;
	}

	[Obfuscation(Exclude = true)]
	private void DelayedHide()
	{
		Clear();
	}

	private void PrintMods(Dictionary<ModType, int> dict)
	{
		foreach (KeyValuePair<ModType, int> item in dict)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
			CW.Port.Log.Info(string.Concat(item.Key, " ", modById.EngShortName));
		}
	}

	[Obfuscation(Exclude = true)]
	private void PrefabDownloaded()
	{
		CW.Port.Log.Info("MGUI.PrefabDownloaded");
		// phase 5.9: the original called the IEnumerator without StartCoroutine (a no-op in Unity), so no call here
		_inactivity.Start();
		if ((bool)_weaponObject)
		{
			Utility.SetLayerRecursively(_weaponObject, 0);
			PoolManager.Despawn(_weaponObject);
			_weaponObject = null;
		}
		_weaponObject = PoolManager.Spawn("wv_weapon");
		cWeapon = _weaponObject.GetComponent<ClientWeapon>();
		cWeapon.GetComponent<BaseWeapon>().LOD = true;
		cWeapon.state.isMod = _weaponMod;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(WWWUtil.lodsUrl(_weaponName));
		GameObject gameObject = PrefabFactory.GetHolderByName(fileNameWithoutExtension).Generate();
		cWeapon.Copy(gameObject.GetComponent<BaseWeapon>());
		if (_tempWeaponMods != null)
		{
			foreach (KeyValuePair<ModType, int> tempWeaponMod in _tempWeaponMods)
			{
				MasteringMod modById = ModsStorage.Instance().GetModById(tempWeaponMod.Value);
				if (modById != null && !modById.IsBasic && !modById.IsCamo && !modById.IsAmmo)
				{
					modById.Prefab = PrefabFactory.GenerateLodModWithoutCreating(modById);
				}
			}
		}
		cWeapon.Init(null, (int)_weaponType);
		cWeapon.AfterInit(Main.UserInfo.weaponsStates[(int)cWeapon.type].repair_info);
		cWeapon.transform.eulerAngles = new Vector3(0f, 0f, 0f);
		Utility.SetLayerRecursively(_weaponObject, LayerMask.NameToLayer("weaponViewer"));
		_weaponObject.transform.parent = transform;
		Bounds bounds = default;
		foreach (Renderer item in cWeapon.RenderersCurrent)
		{
			bounds.Encapsulate(item.bounds);
		}
		_center = bounds.center;
		if (Main.UserInfo.weaponsStates[(int)_weaponType].CurrentWeapon.IsPrimary)
		{
			_min = bounds.size.magnitude * 1.25f;
			_max = bounds.size.magnitude * 1.75f;
			_camCurrentRad = bounds.size.magnitude * 1.5f;
			_camTargetRad = bounds.size.magnitude * 1.5f;
		}
		else
		{
			_camCurrentRad = bounds.size.magnitude * 1.5f;
			_camTargetRad = bounds.size.magnitude * 1.5f;
			_min = bounds.size.magnitude * 1.5f;
			_max = bounds.size.magnitude * 3f;
		}
		_camEuler.x = 280f;
		_camEuler.y = 150f;
	}

	private bool OnModSelect(MasteringMod mod)
	{
		if (mod != null && !mod.IsBasic)
		{
			mod.Prefab = PrefabFactory.GenerateLodModWithoutCreating(mod);
		}
		if (mod != null && mod.Prefab == null)
		{
			_loadingModId = -1;
			return false;
		}
		SetMod(mod);
		_loadingModId = -1;
		return true;
	}

	public override void Clear()
	{
		base.Clear();
		if ((bool)_cameraObject)
		{
			CameraListener.Disable(_cameraObject);
			PoolManager.Despawn(_cameraObject);
			_cameraObject = null;
		}
		if ((bool)_weaponObject)
		{
			Utility.SetLayerRecursively(_weaponObject, 0);
			PoolManager.Despawn(_weaponObject);
			_weaponObject = null;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
	}

	public override void OnUpdate()
	{
		if (!Visible || PopupGUI.IsAnyPopupShow)
		{
			return;
		}
		if (_mouseInRect && CW.Port.GameInput.GetMouseButtonDown(0))
		{
			_clickedInRect = true;
		}
		if (CW.Port.GameInput.GetMouseButtonUp(0))
		{
			_clickedInRect = false;
		}
		if (_mouseInRect)
		{
			if (_camTargetRad < _min)
			{
				_camTargetRad = _min;
			}
			if (_camTargetRad > _max)
			{
				_camTargetRad = _max;
			}
			if (_camCurrentRad > _camTargetRad)
			{
				_camCurrentRad = _camTargetRad;
			}
			if (_camCurrentRad < _camTargetRad)
			{
				_camCurrentRad += CW.Port.GameTime.deltaTime * 10f;
			}
			_camTargetRad -= CW.Port.GameInput.GetAxis("Mouse ScrollWheel") * 100f * CW.Port.GameTime.deltaTime;
		}
		if (_clickedInRect && CW.Port.GameInput.GetMouseButton(0) && !_mouseInCamoRect)
		{
			if (!_permanentInactivity)
			{
				_inactivity.Start();
			}
			float axis = CW.Port.GameInput.GetAxis("Mouse X");
			float num = CW.Port.GameInput.GetAxis("Mouse Y");
			if (Main.UserInfo.settings.binds.invertMouse)
			{
				num *= -1f;
			}
			_camEuler.y += ((!CW.Port.GameInput.GetKey(KeyCode.LeftShift)) ? 4f : 0.5f) * axis * 270f * CW.Port.GameTime.deltaTime;
			_camEuler.x -= ((!CW.Port.GameInput.GetKey(KeyCode.LeftShift)) ? 4f : 0.5f) * num * 270f * CW.Port.GameTime.deltaTime;
			if (_camEuler.x > 359.5f)
			{
				_camEuler.x = 359.5f;
			}
			if (_camEuler.x < 180.5f)
			{
				_camEuler.x = 180.5f;
			}
		}
		if (_inactivity.Elapsed > 5f && !_permanentInactivity)
		{
			_camEuler.y += 30f * CW.Port.GameTime.deltaTime;
		}
	}

	public override void OnLateUpdate()
	{
		if (Visible && (bool)_cameraObject)
		{
			_cameraObject.transform.position = _center + Quaternion.Euler(_camEuler) * Vector3.up * _camCurrentRad;
			_cameraObject.transform.LookAt(_center);
		}
	}

	public override void OnConnected()
	{
		Clear();
		base.OnConnected();
	}

	public void DrawWeaponViewer()
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		if ((double)visibility > 0.75)
		{
			_wvRect.Set(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);
			ui.BeginGroup(_wvRect, windowID != gui.FocusedWindow);
			float num = ((!_zoomed) ? ZoomInCurve.Evaluate(ZoomTimer.Time) : ZoomOutCurve.Evaluate(ZoomTimer.Time));
			_weaponOffset = ((!_zoomed) ? (256f - 1024f * ZoomTimer.Time) : (1024f * ZoomTimer.Time));
			Vector2 pos = new Vector2((_weaponOffset + _wvRect.width - (float)gui.masteringWeaponViewer.width * num) * 0.5f, (_wvRect.height - (float)gui.masteringWeaponViewer.height) * 0.5f);
			Vector2 size = new Vector2((float)gui.masteringWeaponViewer.width * num, (float)gui.masteringWeaponViewer.height * num);
			ui.PictureSizedNoBlend(pos, gui.masteringWeaponViewer, size);
			_mouseInRect = new Rect(pos.x + 30f, pos.y, size.x, size.y).Contains(ui.MousePosition);
			if (Loader.Progress(_stateName) < 1f)
			{
				int num2 = (int)Loader.Progress(_stateName) * 100;
				Vector2 vector = new Vector2((_weaponOffset + _wvRect.width) * 0.5f, (_wvRect.height - (float)gui.masteringWeaponViewer.height * 0.5f) * 0.5f);
				float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
				ui.TextField(new Rect(_weaponOffset * 0.5f, -130f, _wvRect.width, _wvRect.height), num2 + "%", 11, "#b1b0b1_Micra", TextAnchor.MiddleCenter);
				ui.RotateGUI(angle, new Vector2(vector.x + (float)_krutilka.width * 0.5f - 10f, vector.y + (float)_krutilka.height * 0.5f + 10f));
				ui.Picture(new Vector2(vector.x - 10f, vector.y + 10f), _krutilka);
				ui.RotateGUI(0f, Vector2.zero);
			}
			float num3 = pos.x + size.x / 2f + 352f * num;
			float num4 = pos.y + size.y - 64f * num;
			float width = (float)CWGUI.p.MastViewerBtnStyle.normal.background.width * 0.8f;
			float height = (float)CWGUI.p.MastViewerBtnStyle.normal.background.height * 0.8f;
			Color color = ui.color;
			if (_permanentInactivity)
			{
				ui.color = Color.red;
			}
			if (ui.Button(new Rect(num3, num4 - 20f, width, height), string.Empty, CWGUI.p.MastViewerBtnStyle))
			{
				_permanentInactivity = !_permanentInactivity;
			}
			ui.color = color;
			width = CWGUI.p.MastViewerZoomInBtnStyle.normal.background.width;
			height = CWGUI.p.MastViewerZoomInBtnStyle.normal.background.height;
			if (ui.Button(new Rect(num3 - 45f, num4 - 30f, width, height), string.Empty, (!_zoomed) ? CWGUI.p.MastViewerZoomInBtnStyle : CWGUI.p.MastViewerZoomOutBtnStyle) || (CW.Port.GameInput.GetKeyDown(KeyCode.Space) && !PopupGUI.IsAnyPopupShow && _weaponObject != null && !ZoomTimer.IsStarted))
			{
				ZoomTimer.Start();
			}
			if (ZoomTimer.Time > 0.25f)
			{
				_zoomed = !_zoomed;
				ZoomTimer.Stop();
			}
			float num5 = 610f - 610f * num;
			float zoomWidth = Rect.width * num + (186f - 186f * num);
			CamouflageBar(new Vector2(Rect.xMin + num5, num4 + 12f), zoomWidth);
			ui.EndGroup();
		}
	}
}
