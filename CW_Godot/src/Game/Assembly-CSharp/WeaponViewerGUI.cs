using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/WeaponViewerGUI")]
internal class WeaponViewerGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D krutilka_small;

	public Texture2D background;

	public Texture icon_3d;

	private float min;

	private float max;

	private float camCurrentRad;

	private float camTargetRad;

	private bool isInMouseRect = true;

	private GameObject weaponObject;

	private GameObject cameraObject;

	private string weaponName = string.Empty;

	private Weapons weaponType = Weapons.none;

	private bool weaponMod;

	private Vector3 center = Vector3.zero;

	private Vector3 camEuler = new Vector3(280f, -280f, 0f);

	private eTimer inactivity = new eTimer();

	private Dictionary<ModType, int> mods;

	private ClientWeapon cWeapon;

	private string _stateName;

	public override Rect Rect => new Rect((CW.Port.Display.width - gui.Width) / 2, (CW.Port.Display.height - gui.Height) / 2, gui.Width, gui.Height);

	[Obfuscation(Exclude = true)]
	private void ShowWeaponViewerGUI(object[] obj)
	{
		weaponType = (Weapons)(int)Crypt.ResolveVariable(obj, Weapons.none, 0);
		weaponMod = (bool)Crypt.ResolveVariable(obj, false, 1);
		weaponName = weaponType.ToString();
		Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods;
		if (currentWeaponsMods.ContainsKey((int)weaponType))
		{
			mods = currentWeaponsMods[(int)weaponType].Mods;
		}
		CW.Port.Invokes.CancelInvoke(this);
		Clear();
		Show(0.5f, 0f);
		if (cameraObject == null)
		{
			cameraObject = SingletoneForm<PoolManager>.Instance["weapon_wv"].Spawn();
			cameraObject.transform.parent = transform;
			cameraObject.GetComponent<Camera>().targetTexture = MainGUI.Instance.weaponViewer;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = true;
		}
		CameraListener.Enable(cameraObject);
		isUpdating = true;
		_stateName = Loader.DownloadLodWV((int)weaponType, PrefabDownloaded);
	}

	[Obfuscation(Exclude = true)]
	private void HideWeaponViewerGUI(object obj)
	{
		CW.Port.Invokes.Invoke(this, "DelayedHide", (float)obj);
		Hide((float)obj);
		isUpdating = false;
		gui.IsWeaponViewerClicked = false;
	}

	[Obfuscation(Exclude = true)]
	private void DelayedHide()
	{
		Clear();
	}

	[Obfuscation(Exclude = true)]
	private void PrefabDownloaded()
	{
		CW.Port.Log.Info("WVGUI.PrefabDownloaded " + weaponType);
		// phase 5.9: the original called the IEnumerator without StartCoroutine (a no-op in Unity), so no call here
		inactivity.Start();
		if ((bool)weaponObject)
		{
			Utility.SetLayerRecursively(weaponObject, 0);
			PoolManager.Despawn(weaponObject);
			weaponObject = null;
		}
		weaponObject = PoolManager.Spawn("wv_weapon");
		cWeapon = weaponObject.GetComponent<ClientWeapon>();
		cWeapon.GetComponent<BaseWeapon>().LOD = true;
		cWeapon.state.isMod = weaponMod;
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(WWWUtil.lodsUrl(weaponName));
		GameObject gameObject = PrefabFactory.GetHolderByName(fileNameWithoutExtension).Generate();
		cWeapon.Copy(gameObject.GetComponent<BaseWeapon>());
		if (mods != null)
		{
			foreach (KeyValuePair<ModType, int> mod in mods)
			{
				MasteringMod modById = ModsStorage.Instance().GetModById(mod.Value);
				if (modById != null && !modById.IsBasic && !modById.IsCamo && !modById.IsAmmo)
				{
					modById.Prefab = PrefabFactory.GenerateLodModWithoutCreating(modById);
				}
			}
		}
		cWeapon.Init(null, (int)weaponType);
		cWeapon.AfterInit(Main.UserInfo.weaponsStates[(int)cWeapon.type].repair_info);
		cWeapon.transform.eulerAngles = new Vector3(0f, 0f, 0f);
		Utility.SetLayerRecursively(weaponObject, LayerMask.NameToLayer("weaponViewer"));
		weaponObject.transform.parent = transform;
		Bounds bounds = default;
		for (int i = 0; i < cWeapon.RenderersCurrent.Count; i++)
		{
			bounds.Encapsulate(cWeapon.RenderersCurrent[i].bounds);
		}
		center = bounds.center;
		if (Main.UserInfo.weaponsStates[(int)weaponType].CurrentWeapon.IsPrimary)
		{
			min = bounds.size.magnitude * 1.25f;
			max = bounds.size.magnitude * 1.75f;
			camCurrentRad = bounds.size.magnitude * 1.5f;
			camTargetRad = bounds.size.magnitude * 1.5f;
		}
		else
		{
			camCurrentRad = bounds.size.magnitude * 3f;
			camTargetRad = bounds.size.magnitude * 3f;
			min = bounds.size.magnitude * 2.5f;
			max = bounds.size.magnitude * 4f;
		}
		camEuler.x = 270f;
		camEuler.y = 90f;
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		isRendering = true;
		base.MainInitialize();
	}

	public override void Clear()
	{
		base.Clear();
		if ((bool)cameraObject)
		{
			CameraListener.Disable(cameraObject);
			PoolManager.Despawn(cameraObject);
			cameraObject = null;
		}
		if ((bool)weaponObject)
		{
			Utility.SetLayerRecursively(weaponObject, 0);
			PoolManager.Despawn(weaponObject);
			weaponObject = null;
		}
		Light[] componentsInChildren = gui.gameObject.GetComponentsInChildren<Light>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
	}

	public override void Register()
	{
		EventFactory.Register("ShowWeaponViewerGUI", this);
		EventFactory.Register("HideWeaponViewerGUI", this);
	}

	public override void OnUpdate()
	{
		if (!Visible)
		{
			return;
		}
		if (CW.Port.GameInput.GetMouseButton(0) && isInMouseRect)
		{
			inactivity.Start();
			float axis = CW.Port.GameInput.GetAxis("Mouse X");
			float num = CW.Port.GameInput.GetAxis("Mouse Y");
			if (Main.UserInfo.settings.binds.invertMouse)
			{
				num *= -1f;
			}
			camEuler.y += 4f * axis * 270f * CW.Port.GameTime.deltaTime;
			camEuler.x -= 4f * num * 270f * CW.Port.GameTime.deltaTime;
			if (camEuler.x > 359.5f)
			{
				camEuler.x = 359.5f;
			}
			if (camEuler.x < 180.5f)
			{
				camEuler.x = 180.5f;
			}
		}
		if (isInMouseRect)
		{
			if (camTargetRad < min)
			{
				camTargetRad = min;
			}
			if (camTargetRad > max)
			{
				camTargetRad = max;
			}
			if (camCurrentRad > camTargetRad)
			{
				camCurrentRad = camTargetRad;
			}
			if (camCurrentRad < camTargetRad)
			{
				camCurrentRad += CW.Port.GameTime.deltaTime * 10f;
			}
			camTargetRad -= CW.Port.GameInput.GetAxis("Mouse ScrollWheel") * 100f * CW.Port.GameTime.deltaTime;
		}
		if (inactivity.Elapsed > 5f)
		{
			camEuler.y += 30f * CW.Port.GameTime.deltaTime;
		}
	}

	public override void OnLateUpdate()
	{
		if (Visible && (bool)cameraObject)
		{
			cameraObject.transform.position = center + Quaternion.Euler(camEuler) * Vector3.up * camCurrentRad;
			cameraObject.transform.LookAt(center);
		}
	}

	public override void OnConnected()
	{
		Clear();
		base.OnConnected();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = new Color(1f, 1f, 1f, visibility);
		ui.PictureSized(new Vector2(0f, 0f), MainGUI.Instance.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		if ((double)visibility > 0.75)
		{
			ui.BeginGroup(Rect, windowID != gui.FocusedWindow);
			ui.PictureSizedNoBlend(new Vector2((Rect.width - (float)gui.weaponViewer.width) / 2f, Rect.height / 8f), gui.weaponViewer, new Vector2(gui.weaponViewer.width, gui.weaponViewer.height));
			if (CW.Port.GameInput.GetMouseButtonDown(0) && ui.TextButton(new Rect(0f, 0f, gui.weaponViewer.width, gui.weaponViewer.height), string.Empty).Hover)
			{
				isInMouseRect = true;
			}
			else if (CW.Port.GameInput.GetMouseButtonDown(0) && !ui.TextButton(new Rect(0f, 0f, gui.weaponViewer.width, gui.weaponViewer.height), string.Empty).Hover)
			{
				isInMouseRect = false;
			}
			if (Loader.Progress(_stateName) < 1f)
			{
				int num = (int)(Loader.Progress(_stateName) * 100f);
				ui.TextField(new Rect(0f, 0f, gui.weaponViewer.width, gui.weaponViewer.height), num + "%", 11, "#b1b0b1_Micra", TextAnchor.MiddleCenter);
				Vector2 vector = new Vector2(gui.weaponViewer.width / 2, gui.weaponViewer.height / 2);
				float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
				ui.RotateGUI(angle, new Vector2(vector.x + (float)(krutilka_small.width / 2) - 10f, vector.y + (float)(krutilka_small.height / 2) + 10f));
				ui.Picture(new Vector2(vector.x - 10f, vector.y + 10f), krutilka_small);
				ui.RotateGUI(0f, Vector2.zero);
			}
			string text = Main.UserInfo.weaponsStates[(int)weaponType].CurrentWeapon.InterfaceName;
			string info = Main.UserInfo.weaponsStates[(int)weaponType].CurrentWeapon.Info;
			if (weaponMod)
			{
				text = Main.UserInfo.weaponsStates[(int)weaponType].CurrentWeapon.ModInterfaceName;
			}
			ui.Picture(new Vector2(gui.weaponViewer.width - icon_3d.width, gui.weaponViewer.height - icon_3d.height), icon_3d);
			int width = CWGUI.p.closeButton.normal.background.width;
			int height = CWGUI.p.closeButton.normal.background.height;
			if (ui.Button(new Rect(Rect.width - (float)width - 10f, 5f, width, height), string.Empty, CWGUI.p.closeButton) && !PopupGUI.IsAnyPopupShow)
			{
				Loader.Cancel(_stateName);
				HideWeaponViewerGUI(0.35f);
				EventFactory.Call("ShowInterface");
			}
			ui.TextLabel(new Rect((Rect.width - (float)gui.weaponViewer.width) / 2f, 0f, gui.weaponViewer.width, 40f), Language.WeaponView + ": " + text, 18);
			ui.TextLabel(new Rect((Rect.width - (float)gui.weaponViewer.width) / 2f, Rect.height / 8f + (float)gui.weaponViewer.height + 5f, gui.weaponViewer.width, 400f), info, 18, "#C1C1C1");
			ui.EndGroup();
		}
	}
}
