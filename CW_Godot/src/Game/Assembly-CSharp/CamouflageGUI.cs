using System;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Camouflage;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/CamouflageGUI")]
[Obfuscation(Exclude = true)]
internal class CamouflageGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private UiSkin _tempSkin;

	[SerializeField]
	private UiSkin _customSkin;

	[SerializeField]
	private Texture2D _cell;

	[SerializeField]
	private Texture2D _equippedFrame;

	[SerializeField]
	private Texture2D _selectedFrame;

	[SerializeField]
	private Texture2D _grayBack;

	[SerializeField]
	private Texture2D _redBack;

	[SerializeField]
	private Texture2D _fill;

	[SerializeField]
	private Texture2D _locked;

	[SerializeField]
	private Texture2D _unlocked;

	[SerializeField]
	private Texture2D _equipped;

	[SerializeField]
	private Texture2D _gp;

	[SerializeField]
	private Texture2D _cr;

	[SerializeField]
	private Texture2D _mp;

	[SerializeField]
	private UiStyle _saveBtnStyle;

	[SerializeField]
	private UiStyle _bearBtn;

	[SerializeField]
	private UiStyle _usecBtn;

	[SerializeField]
	private UiStyle _emptyBtn;

	[SerializeField]
	private Texture2D _glow;

	[SerializeField]
	private AudioClip _equipedAudioClip;

	private Texture2D[] _currencyIcons;

	private List<CamouflageInfo> _camouflages;

	private int _equippedId;

	private int _fittingId;

	private bool _modelSwaped;

	private CamouflageInfo _camouflageInfo;

	private MasteringMod _masteringMod;

	private Rect _scrollRect = new Rect(0f, 0f, 478f, 525f);

	private Rect _viewRect = new Rect(0f, 0f, 456f, 525f);

	private Vector2 _scrollPosition = Vector2.zero;

	private bool _mouseInList;

	private Rect _charRect;

	private bool _mouseInRect;

	private bool _clickedInRect;

	private float _min;

	private float _max;

	private float _camCurrentRad;

	private float _camTargetRad;

	private Vector3 _camEuler;

	private Vector3 _center;

	private string _stateName;

	private GameObject _cameraObject;

	private GameObject _characterObject;

	private bool _characterInitialized;

	private Transform _charactersTransform;

	public static bool AddDownloaded;

	private bool _isBear;

	public new Rect Rect => new Rect((float)(CW.Port.Display.width - gui.Width) * 0.5f, (float)(CW.Port.Display.height - gui.Height) * 0.5f, gui.Width, gui.Height);

	private void Start()
	{
		_currencyIcons = new Texture2D[3] { _cr, _gp, _mp };
	}

	private void Update()
	{
	}

	public override void MainInitialize()
	{
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
	}

	public void Open()
	{
		ShowCharacter();
		Show(0.5f, 0f);
		FillList();
		SortByPrice();
		_equippedId = Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex];
		_fittingId = _equippedId;
		_camouflageInfo = ModsStorage.Instance().CharacterCamouflages[_equippedId];
		_masteringMod = ModsStorage.Instance().GetModById(_equippedId);
		_scrollPosition = Vector2.zero;
	}

	private void Close()
	{
		HideCharacter(0.35f);
		Hide();
		_characterInitialized = false;
		AddDownloaded = false;
		CW.Port.Object.Destroy(GameObject.Find("add"));
		EventFactory.Call("ShowInterface");
		_masteringMod = null;
		_camouflageInfo = null;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		_tempSkin = UiState.skin;
		UiState.skin = _customSkin;
		DrawBackground();
		ui.GuiBeginGroup(Rect);
		DrawCloseButton();
		UiState.enabled = !PopupGUI.IsAnyPopupShow && ModIconsDownloader.Instance.DataLoadingCompleted && _characterInitialized;
		if (!ModIconsDownloader.Instance.DataLoadingCompleted || !_characterInitialized)
		{
			ui.ProcessingIndicator(new Vector2(Rect.width / 2f + 140f, 16f));
		}
		DrawCharacter();
		DrawHeader();
		DrawSwapButtons();
		DrawBalance(new Vector2(2f, Rect.height - 36f));
		DrawList();
		DrawSortingButtons();
		DrawSaveButton();
		ui.GuiEndGroup();
		UiState.skin = _tempSkin;
		UiState.enabled = true;
	}

	private void DrawBackground()
	{
		ui.color = Colors.alpha(Color.white, visibility);
		ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		ui.color = Colors.alpha(ui.color, visibility);
	}

	private void DrawCloseButton()
	{
		Texture2D background = CWGUI.p.closeButton.normal.background;
		Rect position = new Rect(Rect.width - (float)background.width - 10f, 5f, background.width, background.height);
		if (ui.Button(position, string.Empty, CWGUI.p.closeButton) && !PopupGUI.IsAnyPopupShow)
		{
			Close();
		}
	}

	private void DrawSaveButton()
	{
		Texture2D background = _saveBtnStyle.normal.background;
		Rect position = new Rect(Rect.width - (float)background.width - 10f, Rect.height - (float)background.height - 6f, background.width, background.height);
		UiState.enabled = _equippedId != Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex];
		if (ui.Button(position, Language.Save.ToUpper(), _saveBtnStyle))
		{
			if (_equippedId != 0)
			{
				Main.AddDatabaseRequestCallBack<SetCamouflage>(() =>
				{
					Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex] = _equippedId;
					Close();
				}, () =>
				{
					throw new Exception("Camouflage not saved");
				}, new object[2]
				{
					_equippedId,
					Main.UserInfo.suitNameIndex
				});
			}
			else
			{
				Main.AddDatabaseRequestCallBack<UnsetCamouflage>(() =>
				{
					Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex] = _equippedId;
					Close();
				}, () =>
				{
					throw new Exception("Camouflage not saved");
				}, new object[1] { Main.UserInfo.suitNameIndex });
			}
		}
		UiState.enabled = true;
	}

	private void DrawSortingButtons()
	{
		Rect position = new Rect(Rect.width - 404f, Rect.height - 28f, 96f, 16f);
		Color color = ui.color;
		if (position.Contains(ui.MousePosition) && UiState.enabled)
		{
			ui.color = Colors.alpha(color, 0.75f);
		}
		if (ui.Button(position, Language.SortByName, _emptyBtn))
		{
			SortByName();
		}
		ui.color = color;
		position.Set(Rect.width - 220f, Rect.height - 28f, 96f, 16f);
		if (position.Contains(ui.MousePosition) && UiState.enabled)
		{
			ui.color = Colors.alpha(color, 0.75f);
		}
		if (ui.Button(position, Language.SortByPrice, _emptyBtn))
		{
			SortByPrice();
		}
		ui.color = color;
	}

	private void SortByName()
	{
		List<CamouflageInfo> list = new List<CamouflageInfo>();
		List<CamouflageInfo> list2 = new List<CamouflageInfo>();
		foreach (CamouflageInfo camouflage in _camouflages)
		{
			if (camouflage.Locked)
			{
				list2.Add(camouflage);
			}
			else
			{
				list.Add(camouflage);
			}
		}
		list.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => string.Compare(ci1.ShortName, ci2.ShortName, StringComparison.Ordinal));
		list2.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => string.Compare(ci1.ShortName, ci2.ShortName, StringComparison.Ordinal));
		_camouflages.Clear();
		foreach (CamouflageInfo item in list)
		{
			_camouflages.Add(item);
		}
		foreach (CamouflageInfo item2 in list2)
		{
			_camouflages.Add(item2);
		}
	}

	private void SortByPrice()
	{
		List<CamouflageInfo> list = new List<CamouflageInfo>();
		List<CamouflageInfo> list2 = new List<CamouflageInfo>();
		List<CamouflageInfo> list3 = new List<CamouflageInfo>();
		List<CamouflageInfo> list4 = new List<CamouflageInfo>();
		foreach (CamouflageInfo camouflage in _camouflages)
		{
			if (!camouflage.Locked)
			{
				list.Add(camouflage);
				continue;
			}
			switch (camouflage.CurrencyType)
			{
			case Currency.Cr:
				list2.Add(camouflage);
				break;
			case Currency.Gp:
				list4.Add(camouflage);
				break;
			default:
				list3.Add(camouflage);
				break;
			}
		}
		list.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => ci1.Price.CompareTo(ci2.Price));
		list2.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => ci1.Price.CompareTo(ci2.Price));
		list4.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => ci1.Price.CompareTo(ci2.Price));
		list3.Sort((CamouflageInfo ci1, CamouflageInfo ci2) => ci1.Price.CompareTo(ci2.Price));
		_camouflages.Clear();
		foreach (CamouflageInfo item in list)
		{
			_camouflages.Add(item);
		}
		foreach (CamouflageInfo item2 in list2)
		{
			_camouflages.Add(item2);
		}
		foreach (CamouflageInfo item3 in list3)
		{
			_camouflages.Add(item3);
		}
		foreach (CamouflageInfo item4 in list4)
		{
			_camouflages.Add(item4);
		}
	}

	private void DrawHeader()
	{
		ui.Label(new Rect(10f, 10f, 100f, 10f), Language.CamouflageSelection, CWGUI.p.MastWindowHeaderStyle);
	}

	private void DrawBalance(Vector2 pos)
	{
		Rect position = new Rect(pos.x, pos.y, 310f, 34f);
		ui.DrawTexture(position, _fill);
		ui.GuiBeginGroup(position);
		string content = Helpers.SeparateNumericString(Main.UserInfo.GP.ToString());
		Rect rect = new Rect(40f, 0f, 128f, position.height);
		ui.TextLabel(rect, content, 16, "#ff9e00", TextAnchor.MiddleLeft);
		ui.DrawTexture(new Rect(rect.x - (float)_gp.width, (position.height - (float)_gp.height) / 2f, _gp.width, _gp.height), _gp);
		content = Helpers.SeparateNumericString(Main.UserInfo.CR.ToString());
		ui.TextLabel(new Rect(0f, 0f, position.width, position.height), content, 16, "#FFFFFF", TextAnchor.MiddleCenter);
		float num = ui.CalcWidth(content, gui.fontDNC57, 16);
		ui.DrawTexture(new Rect((position.width - num) / 2f - (float)_cr.width, (position.height - (float)_cr.height) / 2f, _cr.width, _cr.height), _cr);
		content = Helpers.SeparateNumericString(Main.UserInfo.Mastering.MasteringPoints.ToString());
		rect = new Rect(position.width - 168f, 0f, 128f, position.height);
		ui.TextLabel(rect, content, 16, "#FFFFFF", TextAnchor.MiddleRight);
		num = ui.CalcWidth(content, gui.fontDNC57, 16);
		ui.DrawTexture(new Rect(position.width - 40f - num - (float)_mp.width, (position.height - (float)_mp.height) / 2f, _mp.width, _mp.height), _mp);
		ui.GuiEndGroup();
	}

	private void DrawList()
	{
		Rect position = new Rect(Rect.width - 485f, 36f, 478f, 525f);
		_mouseInList = position.Contains(ui.MousePosition);
		ui.GuiBeginGroup(position);
		_viewRect.Set(_viewRect.x, _viewRect.y, _viewRect.width, 60 * _camouflages.Count + 3);
		ui.DrawTexture(_scrollRect, _fill);
		_scrollPosition = ui.GuiBeginScrollView(_scrollRect, _scrollPosition, _viewRect);
		if (_camouflages != null)
		{
			for (int i = 0; i < _camouflages.Count; i++)
			{
				Vector2 pos = new Vector2(_scrollRect.xMin + 3f, _scrollRect.yMin + 3f + (float)(i * 60));
				DrawCamouflageBar(pos, _camouflages[i]);
			}
		}
		ui.GuiEndScrollView();
		ui.GuiEndGroup();
	}

	private void FillList()
	{
		if (_camouflages == null)
		{
			_camouflages = new List<CamouflageInfo>();
		}
		_camouflages.Clear();
		foreach (KeyValuePair<int, CamouflageInfo> characterCamouflage in ModsStorage.Instance().CharacterCamouflages)
		{
			if (Main.UserInfo.Mastering.WearStates.ContainsKey(characterCamouflage.Key))
			{
				_camouflages.Add(characterCamouflage.Value);
			}
		}
		foreach (KeyValuePair<int, CamouflageInfo> characterCamouflage2 in ModsStorage.Instance().CharacterCamouflages)
		{
			if (!Main.UserInfo.Mastering.WearStates.ContainsKey(characterCamouflage2.Key))
			{
				_camouflages.Add(characterCamouflage2.Value);
			}
		}
	}

	private void EquipCamouflage(CamouflageInfo camouflageInfo, MasteringMod m, bool fitting = false)
	{
		string text = ((!_isBear) ? "USEC_LOD0" : "Bear_LOD0");
		Material[] materials = _charactersTransform.FindChild(text).GetComponent<MeshRenderer>().materials;
		foreach (Material material in materials)
		{
			if (material.shader.name.ToLower().Contains("bumped specular mask"))
			{
				material.SetTexture("_DetailTex", m?.Texture);
				material.SetTextureScale("_DetailTex", new Vector2(camouflageInfo.Scale, camouflageInfo.Scale));
			}
		}
		if (!fitting)
		{
			_equippedId = camouflageInfo.Id;
			_fittingId = camouflageInfo.Id;
		}
		else
		{
			_fittingId = camouflageInfo.Id;
		}
		_modelSwaped = false;
		Audio.Play(_equipedAudioClip);
	}

	private void DrawCamouflageBar(Vector2 pos, CamouflageInfo cInfo)
	{
		Texture2D image = ((!cInfo.Locked) ? _unlocked : _locked);
		if (_equippedId == cInfo.Id)
		{
			image = _equipped;
		}
		Texture2D texture2D = ((!cInfo.Locked) ? _grayBack : _redBack);
		Rect position = new Rect(pos.x + 2f, pos.y + 2f, texture2D.width, texture2D.height);
		ui.DrawTexture(new Rect(pos.x, pos.y, 456f, 56f), image);
		ui.DrawTexture(position, texture2D);
		ui.DrawTexture(new Rect(pos.x + 4f, pos.y + 5f, _cell.width, _cell.height), _cell);
		if (cInfo.Locked)
		{
			Rect position2 = new Rect(pos.x + (float)texture2D.width - (float)gui.locked.width, pos.y + (float)texture2D.height - (float)gui.locked.height, gui.locked.width, gui.locked.height);
			ui.DrawTexture(position2, gui.locked);
		}
		string textColor = "#FFFFFF";
		if (RarityColors.Colors != null)
		{
			textColor = RarityColors.Colors[cInfo.Rarity.ToString().ToLower()].ToString();
		}
		ui.TextLabel(new Rect(pos.x + 54f, pos.y + 14f, 256f, 14f), cInfo.ShortName, 14, textColor, TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(pos.x + 54f, pos.y + 32f, 256f, 14f), cInfo.FullName, 14, "#797979_D", TextAnchor.MiddleLeft);
		MasteringMod modById = ModsStorage.Instance().GetModById(cInfo.Id);
		if (modById != null && (bool)modById.BigIcon)
		{
			ui.DrawTexture(new Rect(pos.x + 10f, pos.y + 10f, modById.BigIcon.width, modById.BigIcon.height), modById.BigIcon);
		}
		if (_equippedId == cInfo.Id)
		{
			ui.DrawTexture(new Rect(pos.x + 3f, pos.y + 4f, _equippedFrame.width, _equippedFrame.height), _equippedFrame);
		}
		if (_fittingId == cInfo.Id && _fittingId != _equippedId)
		{
			ui.DrawTexture(new Rect(pos.x - 31f, pos.y - 32f, _selectedFrame.width, _selectedFrame.height), _selectedFrame);
		}
		Texture2D background = _saveBtnStyle.normal.background;
		if (cInfo.Locked)
		{
			string text = Helpers.SeparateNumericString(cInfo.Price.ToString());
			if (cInfo.Free)
			{
				if (cInfo.FreeType == FreeType.Level)
				{
					text = cInfo.FreeCount + " LVL " + Language.Or.ToLower() + " " + ((cInfo.CurrencyType != Currency.Gp) ? Helpers.KFormat(cInfo.Price) : Helpers.SeparateNumericString(cInfo.Price.ToString()));
				}
				if (cInfo.FreeType == FreeType.Achievement)
				{
					text = Language.Achievement + " " + Language.Or.ToLower() + " " + ((cInfo.CurrencyType != Currency.Gp) ? Helpers.KFormat(cInfo.Price) : Helpers.SeparateNumericString(cInfo.Price.ToString()));
				}
			}
			float num = ui.CalcWidth(text, gui.fontDNC57, 16);
			Texture2D texture2D2 = _currencyIcons[(int)cInfo.CurrencyType];
			Rect rect = new Rect(pos.x + 320f - (196f - (float)background.width + (float)texture2D2.width) / 2f, pos.y + 4f, 196f, 16f);
			Rect position3 = new Rect(new Rect(rect.xMax - (rect.width - num) / 2f, pos.y + (float)((cInfo.CurrencyType != Currency.Mp) ? 1 : 5), texture2D2.width, texture2D2.height));
			ui.DrawTexture(position3, texture2D2);
			ui.TextLabel(rect, text, 16, "#FFFFFF", TextAnchor.MiddleCenter);
			if (ui.Button(new Rect(pos.x + 320f, pos.y + 22f, background.width, background.height), ((!cInfo.Available) ? Language.Purchase : Language.GetFree).ToUpper(), _saveBtnStyle))
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.PurchaseCamouflage, Language.PopupCamouflageBuyHeader, Language.PopupCamouflageBuyBody, () =>
				{
					EventFactory.Call("HidePopup", new Popup(WindowsID.Load, Language.PopupCamouflageBuyHeader, Language.PopupCamouflageBuyComplete, PopupState.information, isError: false, Closable: false, string.Empty, string.Empty));
				}, PopupState.purchaseCamouflage, false, true, cInfo));
			}
			if (UiState.enabled && cInfo.Free && cInfo.FreeType == FreeType.Achievement && rect.Contains(ui.MousePosition))
			{
				AchievementInfo achievementInfo = Main.UserInfo.achievementsInfos[cInfo.FreeCount];
				float a = ui.CalcWidth(achievementInfo.description, MainGUI.Instance.fontTahoma, 9);
				float b = ui.CalcWidth(achievementInfo.name + ":", MainGUI.Instance.fontTahoma, 9);
				float num2 = Mathf.Max(a, b) + 5f;
				Rect position4 = new Rect(ui.MousePosition.x - num2, ui.MousePosition.y - 32f, num2, 32f);
				ui.color = new Color(1f, 1f, 1f, visibility * 0.9f);
				ui.DrawTexture(position4, MainGUI.Instance.black);
				ui.color = new Color(1f, 1f, 1f, visibility);
				CWGUI.p.standartTahoma9.normal.textColor = Helpers.HexToColor("4AA5FF");
				ui.Label(new Rect(position4.x + 5f, position4.y - 9f, position4.width, position4.height), achievementInfo.name + ":", CWGUI.p.standartTahoma9);
				CWGUI.p.standartTahoma9.normal.textColor = Colors.RadarWhite;
				ui.Label(new Rect(position4.x + 5f, position4.y + 5f, position4.width, position4.height), achievementInfo.description, CWGUI.p.standartTahoma9);
			}
		}
		else if (_equippedId != cInfo.Id)
		{
			if (ui.Button(new Rect(pos.x + 320f, pos.y + 12f, background.width, background.height), Language.Select.ToUpper(), _saveBtnStyle))
			{
				_camouflageInfo = cInfo;
				_masteringMod = modById;
				EquipCamouflage(cInfo, modById);
			}
		}
		else
		{
			ui.TextLabel(new Rect(pos.x + 320f, pos.y + 12f, background.width, background.height), Language.Equipped, 16, "#797979", TextAnchor.MiddleCenter);
		}
		if (_mouseInList && position.Contains(ui.MousePosition) && CW.Port.GameInput.GetMouseButtonDown(0) && !PopupGUI.IsAnyPopupShow && UiState.enabled)
		{
			_camouflageInfo = cInfo;
			_masteringMod = modById;
			EquipCamouflage(cInfo, modById, fitting: true);
		}
		if (_modelSwaped)
		{
			EquipCamouflage(_camouflageInfo, _masteringMod, fitting: true);
		}
	}

	private void ShowCharacter()
	{
		CW.Port.Invokes.CancelInvoke(this);
		Clear();
		if (_cameraObject == null)
		{
			_cameraObject = SingletoneForm<PoolManager>.Instance["characterViewer"].Spawn();
			_cameraObject.transform.parent = transform;
			_cameraObject.GetComponent<Camera>().targetTexture = MainGUI.Instance.CharacterViewer;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		Light[] array = componentsInChildren;
		foreach (Light light in array)
		{
			light.enabled = true;
		}
		CameraListener.Enable(_cameraObject);
		isUpdating = true;
		_cameraObject.transform.FindChild("WV_glow").gameObject.SetActive(value: false);
		_stateName = Loader.DownloadCharacterView();
	}

	private void InitializeCharacter()
	{
		_characterInitialized = true;
		CW.Port.Log.Info(GameObject.Find("add"));
		GameObject gameObject = GameObject.Find("add");
		if ((bool)gameObject)
		{
			_charactersTransform = gameObject.transform.FindChild("characters/Characters_still");
			if ((bool)_charactersTransform)
			{
				_charactersTransform.gameObject.SetActive(value: true);
				SwapCharacter();
			}
		}
	}

	private void SwapCharacter(bool isBear = true)
	{
		if (!_charactersTransform)
		{
			throw new Exception("Characters transform is null");
		}
		_charactersTransform.FindChild("Bear_LOD0").gameObject.SetActive(isBear);
		_charactersTransform.FindChild("USEC_LOD0").gameObject.SetActive(!isBear);
		_isBear = isBear;
		_modelSwaped = true;
	}

	private void HideCharacter(float obj)
	{
		CW.Port.Invokes.Invoke(this, "DelayedHide", obj);
		isUpdating = false;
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
		if ((bool)_characterObject)
		{
			Utility.SetLayerRecursively(_characterObject, 0);
			PoolManager.Despawn(_characterObject);
			_characterObject = null;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
	}

	public override void OnConnected()
	{
		Clear();
		base.OnConnected();
	}

	public override void OnUpdate()
	{
		if (Visible && !PopupGUI.IsAnyPopupShow && (bool)_charactersTransform)
		{
			if (_mouseInRect && (CW.Port.GameInput.GetMouseButtonDown(0) || CW.Port.GameInput.GetMouseButtonDown(1)))
			{
				_clickedInRect = true;
			}
			if (CW.Port.GameInput.GetMouseButtonUp(0) || CW.Port.GameInput.GetMouseButtonUp(1))
			{
				_clickedInRect = false;
			}
			if (_clickedInRect && CW.Port.GameInput.GetMouseButton(0))
			{
				_charactersTransform.RotateAroundLocal(Vector3.up, (0f - CW.Port.GameTime.deltaTime) * CW.Port.GameInput.GetAxis("Mouse X") * 10f);
			}
			else if (_clickedInRect && CW.Port.GameInput.GetMouseButton(1) && (!((double)_charactersTransform.position.y < -1.5) || !(CW.Port.GameInput.GetAxis("Mouse Y") < 0f)) && (!((double)_charactersTransform.position.y > -0.6) || !(CW.Port.GameInput.GetAxis("Mouse Y") > 0f)))
			{
				_charactersTransform.Translate(Vector3.up * CW.Port.GameTime.deltaTime * CW.Port.GameInput.GetAxis("Mouse Y") * 2f);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void DelayedHide()
	{
		Clear();
	}

	public void DrawCharacter()
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		if ((double)visibility > 0.75)
		{
			_charRect.Set(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);
			ui.BeginGroup(_charRect, windowID != gui.FocusedWindow);
			Vector2 zero = Vector2.zero;
			Vector2 size = new Vector2(gui.CharacterViewer.width, gui.CharacterViewer.height);
			ui.PictureSizedNoBlend(zero, gui.CharacterViewer, size);
			_mouseInRect = new Rect(zero.x, zero.y, size.x, size.y).Contains(ui.MousePosition);
			if (Loader.Progress(_stateName) < 1f)
			{
				CW.Port.Log.Info("load in progress");
			}
			if (!_characterInitialized && AddDownloaded)
			{
				InitializeCharacter();
			}
			ui.EndGroup();
		}
	}

	public void DrawSwapButtons()
	{
		if (_characterInitialized)
		{
			Texture2D background = _usecBtn.normal.background;
			Rect position = new Rect(20f, 40f, background.width, background.height);
			background = _bearBtn.normal.background;
			Rect position2 = new Rect(240f, 35f, background.width, background.height);
			Rect rect = new Rect(20f + (position.width - (float)_glow.width) / 2f, 35f + (position.height - (float)_glow.height) / 2f, _glow.width, _glow.height);
			Rect rect2 = new Rect(240f + (position2.width - (float)_glow.width) / 2f, 35f + (position2.height - (float)_glow.height) / 2f, _glow.width, _glow.height);
			ui.DrawTexture((!_isBear) ? rect : rect2, _glow);
			Color color = ui.color;
			if (_isBear)
			{
				ui.color = Colors.alpha(color, (!position.Contains(ui.MousePosition)) ? 0.5f : 0.75f);
			}
			if (ui.Button(position, string.Empty, _usecBtn))
			{
				SwapCharacter(isBear: false);
			}
			ui.color = color;
			if (!_isBear)
			{
				ui.color = Colors.alpha(color, (!position2.Contains(ui.MousePosition)) ? 0.5f : 0.75f);
			}
			if (ui.Button(position2, string.Empty, _bearBtn))
			{
				SwapCharacter();
			}
			ui.color = color;
		}
	}
}
