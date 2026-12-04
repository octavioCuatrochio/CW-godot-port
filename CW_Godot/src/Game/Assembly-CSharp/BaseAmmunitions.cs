using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseAmmunitions")]
internal class BaseAmmunitions : PoolableBehaviour, cwNetworkSerializable
{
	public BaseWeapon cPrimary;

	public BaseWeapon cSecondary;

	public BaseWeapon tmpWeapon;

	public AmmoState state = new AmmoState();

	public Invoker G = new Invoker();

	protected BaseNetPlayer player;

	protected GraphicValue aimGNAME = new GraphicValue();

	protected GraphicValue aimWeapGNAME = new GraphicValue();

	protected Transform gunHolderBone;

	protected float supportTime = -1f;

	protected float grenadeTime;

	protected float attackerDelay;

	public float throwPowerMult = 1f;

	public float ReloadSpeedMult = 1f;

	public float AccuracyMult = 1f;

	public float ApAmmo;

	public float aimBonusMult = 1f;

	public float KnifeDelay = 0.9f;

	public bool LOD;

	protected bool useBinocular;

	public bool CanUseBinocular;

	public float GrenadeTimer = CVars.g_grenadeTimeout;

	public ArmstreakEnum lastSupport = ArmstreakEnum.none;

	private bool _reloadStarted;

	private Transform playerCamera;

	private Quaternion cameraRotation;

	protected Vector3 MoveDelta;

	private Transform weapon;

	private Camera opticCamera;

	private Transform weaponAimPoint;

	private Transform modAimPoint;

	private float step;

	private float speed = 5f;

	private int deltaCounter;

	private Vector3 prevDelta;

	private bool _areTransformsSet;

	private bool _isMoveDeltaSet;

	protected bool _isStartAim;

	public bool ForcedChangeAimMode;

	private WeaponEquipedState _cachedEquipedState;

	public float ThrowPower => Mathf.Min((CW.Port.GameTime.realtimeSinceStartup) - supportTime, 2f) / 2f + 0.3f;

	public float HoldTime => (CW.Port.GameTime.realtimeSinceStartup) - supportTime;

	public float GrenadeTime => (CW.Port.GameTime.realtimeSinceStartup) - grenadeTime;

	public bool NotLOD => !LOD;

	public BaseWeapon CurrentWeapon
	{
		get
		{
			if (state.equiped == WeaponEquipedState.Primary)
			{
				return cPrimary;
			}
			if (state.equiped == WeaponEquipedState.Secondary)
			{
				return cSecondary;
			}
			return cSecondary;
		}
	}

	public float SpeedReducer
	{
		get
		{
			float num = 1f;
			if (state.isAim || (player is ClientNetPlayer && player.AimSynchFromServer))
			{
				num = 0.5f;
			}
			if (state.isAim && state.equiped == WeaponEquipedState.Primary)
			{
				num *= aimBonusMult;
			}
			if (CurrentWeapon == null || CurrentWeapon.weaponNature == WeaponNature.shotgun)
			{
				return 1f;
			}
			return CurrentWeapon.SpeedReducer * num;
		}
	}

	public bool weaponEquiped => state.equiped == WeaponEquipedState.Primary || state.equiped == WeaponEquipedState.Secondary;

	public bool IsAim => state.isAim || _isStartAim;

	public float AimSpeed
	{
		get
		{
			float aimPos = AimPos;
			return aimPos * 0.1f + (1f - aimPos) * 1f;
		}
	}

	public float AimPos
	{
		get
		{
			if (G.IsInvoking("AfterAimIdle"))
			{
				return 1f - aimGNAME.Get();
			}
			if (G.IsInvoking("AfterIdleAim"))
			{
				return aimGNAME.Get();
			}
			return state.isAim ? 1 : 0;
		}
	}

	protected bool AlwaysGroup => G.IsInvoking("AfterAimIdle") || G.IsInvoking("AfterIdleAim") || G.IsInvoking("OutIdle") || G.IsInvoking("IdleOut") || G.IsInvoking("AfterIdleOut") || G.IsInvoking("AfterOutIdle") || G.IsInvoking("Toggle") || G.IsInvoking("AfterToggleIdleOut") || G.IsInvoking("Reload") || G.IsInvoking("AfterReload") || G.IsInvoking("AfterReloadStart") || G.IsInvoking("AfterReloadEnd") || G.IsInvoking("AfterGrenade") || G.IsInvoking("AfterKnife") || G.IsInvoking("Support") || G.IsInvoking("MortarStrike") || G.IsInvoking("SupportOutIdle") || G.IsInvoking("AfterSupport") || (weaponEquiped && CurrentWeapon != null && CurrentWeapon.AlwaysGroup);

	protected bool BreakableGroup => G.IsInvoking("AfterAimIdle") || G.IsInvoking("AfterIdleAim") || G.IsInvoking("OutIdle") || G.IsInvoking("IdleOut") || G.IsInvoking("AfterIdleOut") || G.IsInvoking("AfterOutIdle") || G.IsInvoking("Toggle") || G.IsInvoking("AfterToggleIdleOut") || G.IsInvoking("AfterGrenade") || G.IsInvoking("AfterKnife") || G.IsInvoking("Support") || G.IsInvoking("MortarStrike") || G.IsInvoking("SupportOutIdle") || G.IsInvoking("AfterSupport");

	public override void OnPoolDespawn()
	{
		if ((bool)cPrimary)
		{
			PoolManager.Despawn(cPrimary.gameObject);
			cPrimary = null;
		}
		if ((bool)cSecondary)
		{
			PoolManager.Despawn(cSecondary.gameObject);
			cSecondary = null;
		}
		CanUseBinocular = false;
		useBinocular = false;
		state.Clear();
		G.Clear();
		player = null;
		aimGNAME = new GraphicValue();
		aimWeapGNAME = new GraphicValue();
		gunHolderBone = null;
		supportTime = -1f;
		attackerDelay = 0f;
		throwPowerMult = 1f;
		ReloadSpeedMult = 1f;
		AccuracyMult = 1f;
		ApAmmo = 0f;
		aimBonusMult = 1f;
		KnifeDelay = 0.9f;
		LOD = false;
		base.OnPoolDespawn();
		if (GetType() != typeof(ClientAmmunitions))
		{
			return;
		}
		try
		{
			Binocular.ForceSwitchOff();
			Thermal.ForceSwitchOff();
		}
		catch (Exception ex)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info("Oleg ATATA!" + ex);
			}
		}
	}

	protected virtual void TakeWeapon()
	{
		if ((bool)cSecondary)
		{
			state.equiped = WeaponEquipedState.Secondary;
			cSecondary.transform.localPosition = Vector3.zero;
			cSecondary.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		}
		if ((bool)cPrimary)
		{
			state.equiped = WeaponEquipedState.Primary;
			cPrimary.transform.localPosition = Vector3.zero;
			cPrimary.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		}
	}

	public virtual void Init(BaseNetPlayer player)
	{
		this.player = player;
		G.Init(this);
		PrepareWeapon();
		TakeWeapon();
		_areTransformsSet = false;
		_isMoveDeltaSet = false;
		_isStartAim = false;
	}

	public void AfterInit()
	{
		OutIdle();
	}

	public void HideWeapon()
	{
		IdleOut();
	}

	public void BreakReload()
	{
		G.CancelInvoke("AfterReload");
	}

	public void Tick(float dt)
	{
		if ((bool)cPrimary)
		{
			cPrimary.Tick(dt);
			state.primaryState.Clone(cPrimary.state);
		}
		if ((bool)cSecondary)
		{
			cSecondary.Tick(dt);
			state.secondaryState.Clone(cSecondary.state);
		}
		G.Tick(dt);
		state.G.Clone(G.state);
	}

	public virtual void CallLateUpdate()
	{
		if (cPrimary != null)
		{
			cPrimary.CallLateUpdate();
		}
		if (cSecondary != null)
		{
			cSecondary.CallLateUpdate();
		}
		if ((bool)tmpWeapon && !(tmpWeapon == CurrentWeapon))
		{
			tmpWeapon.CancelPostReload();
			tmpWeapon = null;
		}
	}

	public virtual void Recover(AmmoState i)
	{
		state.Clone(i);
		G.state.Clone(i.G);
		if ((bool)cPrimary)
		{
			cPrimary.state.Clone(i.primaryState);
			cPrimary.Recover();
		}
		if ((bool)cSecondary)
		{
			cSecondary.state.Clone(i.secondaryState);
			cSecondary.Recover();
		}
		CW.Port.Log.Info("Recover");
	}

	[Obfuscation(Exclude = true)]
	public void Fire()
	{
		if (useBinocular || !weaponEquiped || (player != null && !player.IsAlive))
		{
			return;
		}
		CurrentWeapon.AdvanceSound();
		if (AlwaysGroup || (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous && state.BlockFireByServer) || (player is ClientNetPlayer && (player.AimSynchFromServer ^ IsAim) && Globals.I.ReloadScheme == ReloadScheme.Synchronous))
		{
			return;
		}
		if (player is EntityNetPlayer)
		{
			ClientWeapon clientWeapon = (ClientWeapon)CurrentWeapon;
			if (!clientWeapon.IsWeaponInited)
			{
				return;
			}
		}
		if (G.IsInvoking("InsertClip"))
		{
			G.CancelInvoke("InsertClip");
			OnFirePlayReloadEnd();
			CurrentWeapon.ReloadEnd();
			G.Invoke("AfterReloadEnd", (!CurrentWeapon.UseShotGunReload) ? 1f : 2f);
			return;
		}
		if (CurrentWeapon.state.clips <= 0)
		{
			if (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
			{
				if (this is ClientAmmunitions && !_reloadStarted)
				{
					ClientNetPlayer clientNetPlayer = player as ClientNetPlayer;
					if ((bool)clientNetPlayer)
					{
						clientNetPlayer.ToServer("ServerReload");
						Reload();
					}
				}
			}
			else
			{
				Reload();
			}
			if (CurrentWeapon.UseShotGunReload)
			{
				CurrentWeapon.state.needReload = false;
			}
			return;
		}
		_reloadStarted = false;
		bool flag = CurrentWeapon.state.clips >= 2;
		switch (CurrentWeapon.Fire())
		{
		case FireType.nofire:
			return;
		case FireType.reload:
			OnFireReload();
			if (CurrentWeapon.UseShotGunReload && CurrentWeapon.state.clips <= 0)
			{
				CurrentWeapon.state.needReload = false;
			}
			return;
		}
		OnFire();
		if (CurrentWeapon.IsAbakan && (CurrentWeapon.AbakanFirstShot || (CurrentWeapon.state.singleShot && CurrentWeapon.state.clips > 1)))
		{
			for (int i = 0; i < 2; i++)
			{
				SingleAttack(CurrentWeapon.weaponNature, CurrentWeapon);
			}
		}
		else if (!CurrentWeapon.Slug)
		{
			for (int j = 0; j < CurrentWeapon.caseshot; j++)
			{
				SingleAttack(CurrentWeapon.weaponNature, CurrentWeapon);
			}
		}
		if (CurrentWeapon.weaponNature == WeaponNature.shotgun && CurrentWeapon.duplet && flag)
		{
			for (int k = 0; k < CurrentWeapon.caseshot; k++)
			{
				SingleAttack(CurrentWeapon.weaponNature, CurrentWeapon);
			}
		}
		if (CurrentWeapon.weaponNature == WeaponNature.shotgun && CurrentWeapon.Slug)
		{
			SingleAttack(CurrentWeapon.weaponNature, CurrentWeapon);
		}
		CurrentWeapon.AddAccuracy();
	}

	protected virtual void SingleAttack(WeaponNature nature, BaseWeapon weapon = null)
	{
		player.Ammo.state.randomSeed += 100;
	}

	[Obfuscation(Exclude = true)]
	protected void AfterAimIdle()
	{
		if ((bool)cPrimary)
		{
			cPrimary.PlayAfterAimIdle();
		}
		if ((bool)cSecondary)
		{
			cSecondary.PlayAfterAimIdle();
		}
	}

	[Obfuscation(Exclude = true)]
	protected void AfterIdleAim()
	{
		state.isAim = true;
		if ((bool)cPrimary)
		{
			cPrimary.PlayAfterIdleAim();
		}
		if ((bool)cSecondary)
		{
			cSecondary.PlayAfterIdleAim();
		}
	}

	public void AutoChangeAimMode(bool isAim)
	{
		if (AlwaysGroup || G.IsInvoking("InsertClip"))
		{
			return;
		}
		Vector2[] v = new Vector2[5]
		{
			new Vector2(0f, 0f),
			new Vector2(CurrentWeapon.IdleAimTime * 0.5f, 1f),
			new Vector2(CurrentWeapon.IdleAimTime * 0.9f, 1f),
			new Vector2(CurrentWeapon.IdleAimTime, 1f),
			new Vector2(CurrentWeapon.IdleAimTime * 100f, 1f)
		};
		aimGNAME.Init(v);
		Vector2[] v2 = new Vector2[4]
		{
			new Vector2(0f, 0f),
			new Vector2(CurrentWeapon.IdleAimTime * 0.3f, 0f),
			new Vector2(CurrentWeapon.IdleAimTime, 1f),
			new Vector2(CurrentWeapon.IdleAimTime * 100f, 1f)
		};
		aimWeapGNAME.Init(v2);
		if (CurrentWeapon.IsModable)
		{
			if (isAim)
			{
				if (!state.isAim)
				{
					step = 0f;
					if (!_areTransformsSet && player is ClientNetPlayer)
					{
						SetTransforms();
					}
					if (!CVars.IsAimTest && !_isMoveDeltaSet)
					{
						SetMoveDelta();
					}
					if (opticCamera != null)
					{
						opticCamera.enabled = true;
					}
					G.Invoke("AfterIdleAim", CurrentWeapon.IdleAimTime);
				}
			}
			else if (state.isAim)
			{
				step = 0f;
				if (opticCamera != null)
				{
					opticCamera.enabled = false;
				}
				G.Invoke("AfterAimIdle", CurrentWeapon.AimIdleTime);
				state.isAim = false;
			}
		}
		else if (isAim)
		{
			if (!state.isAim)
			{
				CurrentWeapon.PlayIdleAim();
				G.Invoke("AfterIdleAim", CurrentWeapon.IdleAimTime);
				OnPlayIdleAim();
			}
		}
		else if (state.isAim)
		{
			CurrentWeapon.PlayAimIdle();
			G.Invoke("AfterAimIdle", CurrentWeapon.AimIdleTime);
			OnPlayAimIdle();
			state.isAim = false;
		}
	}

	public void SetTransforms()
	{
		modAimPoint = null;
		weaponAimPoint = null;
		playerCamera = player.MainCamera.transform;
		cameraRotation = playerCamera.localRotation;
		weapon = Utility.FindHierarchy(base.transform, CurrentWeapon.weaponPrefab.name + "(Clone)");
		Transform transform = Utility.FindHierarchy(weapon, "Weapons_Root");
		int type = (int)CurrentWeapon.type;
		Dictionary<ModType, int> dictionary = Utility.StringToMods((!CurrentWeapon.IsPrimary) ? state.secondaryState.Mods : state.primaryState.Mods);
		weaponAimPoint = Utility.FindHierarchy(weapon, "aim_camera");
		if (dictionary != null && dictionary.TryGetValue(ModType.optic, out var value))
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(value);
			if (!modById.IsBasic)
			{
				Transform current = transform.FindChild("optic");
				if (!string.IsNullOrEmpty(modById.WeaponSpecificInfo[type].Device))
				{
					current = Utility.FindHierarchy(transform, modById.WeaponSpecificInfo[type].Device);
				}
				modAimPoint = Utility.FindHierarchy(current, "optic_camera");
				if (modAimPoint == null)
				{
					modAimPoint = Utility.FindHierarchy(current, "aim_camera");
				}
				else
				{
					opticCamera = modAimPoint.gameObject.GetComponent<Camera>();
					opticCamera.fieldOfView = modById.OpticFov.Val;
				}
			}
		}
		_areTransformsSet = true;
	}

	private void Update()
	{
		if (_areTransformsSet && CurrentWeapon.IsModable)
		{
			step += speed * CW.Port.GameTime.deltaTime;
			playerCamera.localPosition = ((!_isStartAim) ? Vector3.Lerp(MoveDelta, Vector3.zero, step) : Vector3.Lerp(Vector3.zero, MoveDelta, step));
		}
	}

	private void SetMoveDelta()
	{
		int type = (int)CurrentWeapon.type;
		Dictionary<ModType, int> dictionary = Utility.StringToMods((!CurrentWeapon.IsPrimary) ? state.secondaryState.Mods : state.primaryState.Mods);
		if (dictionary != null && dictionary.TryGetValue(ModType.optic, out var value))
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(value);
			MoveDelta = modById.WeaponSpecificInfo[type].AimDelta;
			CW.Port.Log.Info(FormatMoveDelta("moveDelta set to"));
		}
		_isMoveDeltaSet = true;
	}

	private string FormatMoveDelta(string prefix)
	{
		return prefix + "\t\tx: " + MoveDelta.x.ToString("n4") + "\t\ty: " + MoveDelta.y.ToString("n4") + "\t\tz: " + MoveDelta.z.ToString("n4");
	}

	public void ChangeAimMode(bool changeByInput = false)
	{
		if (ForcedChangeAimMode && changeByInput && Main.UserInfo.settings.binds.holdAim)
		{
			return;
		}
		if (!changeByInput && Main.UserInfo.settings.binds.holdAim)
		{
			ForcedChangeAimMode = true;
		}
		if (AlwaysGroup || G.IsInvoking("InsertClip"))
		{
			return;
		}
		Vector2[] v = new Vector2[5]
		{
			new Vector2(0f, 0f),
			new Vector2(CurrentWeapon.AimIdleTime * 0.5f, 1f),
			new Vector2(CurrentWeapon.AimIdleTime * 0.9f, 1f),
			new Vector2(CurrentWeapon.AimIdleTime, 1f),
			new Vector2(CurrentWeapon.AimIdleTime * 100f, 1f)
		};
		aimGNAME.Init(v);
		Vector2[] v2 = new Vector2[4]
		{
			new Vector2(0f, 0f),
			new Vector2(CurrentWeapon.AimIdleTime * 0.3f, 0f),
			new Vector2(CurrentWeapon.AimIdleTime, 1f),
			new Vector2(CurrentWeapon.AimIdleTime * 100f, 1f)
		};
		aimWeapGNAME.Init(v2);
		if (CurrentWeapon.IsModable)
		{
			step = 0f;
			if (state.isAim)
			{
				if (opticCamera != null)
				{
					opticCamera.enabled = false;
				}
				G.Invoke("AfterAimIdle", CurrentWeapon.AimIdleTime);
				deltaCounter = 0;
				state.isAim = false;
				_isStartAim = false;
				OnPlayAimIdle();
				return;
			}
			if (!_areTransformsSet && player is ClientNetPlayer)
			{
				SetTransforms();
			}
			if (!CVars.IsAimTest && !_isMoveDeltaSet)
			{
				SetMoveDelta();
			}
			if (opticCamera != null)
			{
				opticCamera.enabled = true;
			}
			G.Invoke("AfterIdleAim", CurrentWeapon.IdleAimTime);
			OnPlayIdleAim();
			_isStartAim = true;
		}
		else if (state.isAim)
		{
			CurrentWeapon.PlayAimIdle();
			G.Invoke("AfterAimIdle", CurrentWeapon.AimIdleTime);
			OnPlayAimIdle();
			state.isAim = false;
		}
		else
		{
			aimWeapGNAME.Init(v2);
			CurrentWeapon.PlayIdleAim();
			G.Invoke("AfterIdleAim", CurrentWeapon.IdleAimTime);
			OnPlayIdleAim();
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void IdleOut()
	{
		if (weaponEquiped)
		{
			G.Invoke("AfterIdleOut", (!(CurrentWeapon != null)) ? 1f : CurrentWeapon.IdleOut);
		}
		else
		{
			G.Invoke("AfterIdleOut", CVars.pl_marker_idle_to_out);
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterIdleOut()
	{
		UpdateFireInterface();
	}

	[Obfuscation(Exclude = true)]
	protected virtual void OutIdle()
	{
		G.Invoke("AfterOutIdle", (!weaponEquiped) ? CVars.pl_marker_out_to_idle : CurrentWeapon.OutIdle);
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterOutIdle()
	{
		UpdateFireInterface();
	}

	[Obfuscation(Exclude = true)]
	public virtual void Toggle()
	{
		if (BreakableGroup || state.supportReady || useBinocular || G.IsInvoking("Toggle"))
		{
			return;
		}
		CW.Port.Log.Info(string.Concat("BaseAmmo.Toggle on ", player, " ", player.ID));
		if (!weaponEquiped)
		{
			state.equiped = state.preSupportEquiped;
			if (state.equiped == WeaponEquipedState.none)
			{
				state.equiped = WeaponEquipedState.Secondary;
			}
			lastSupport = ArmstreakEnum.none;
			Cancel();
			OutIdle();
		}
		else if ((state.equiped != WeaponEquipedState.Secondary || (bool)cPrimary) && (state.equiped != WeaponEquipedState.Primary || (bool)cSecondary))
		{
			Cancel();
			if (state.isAim)
			{
				player.rightClick.Hide(0.5f, 0f);
				ChangeAimMode();
				G.Invoke("Toggle", CurrentWeapon.AimIdleTime * 1.05f);
			}
			else
			{
				IdleOut();
				G.Invoke("AfterToggleIdleOut", CurrentWeapon.IdleOut);
				_isMoveDeltaSet = false;
				_areTransformsSet = false;
			}
		}
	}

	public void ToggleTo(WeaponEquipedState newState)
	{
		if (CurrentWeapon.isBolt && IsAim && CurrentWeapon.state.needReload)
		{
			player.rightClick.Hide(0.5f, 0f);
			ChangeAimMode();
		}
		else if (!BreakableGroup && !state.supportReady && !useBinocular && !G.IsInvoking("Toggle") && state.equiped != newState && (newState != WeaponEquipedState.Secondary || (bool)cSecondary) && (newState != WeaponEquipedState.Primary || (bool)cPrimary))
		{
			Cancel();
			if (state.isAim)
			{
				player.rightClick.Hide(0.5f, 0f);
				ChangeAimMode();
				G.Invoke("Toggle", CurrentWeapon.AimIdleTime * 1.05f);
				return;
			}
			IdleOut();
			G.Invoke("AfterToggleIdleOut", CurrentWeapon.IdleOut);
			_cachedEquipedState = newState;
			state.equiped = WeaponEquipedState.none;
			_isMoveDeltaSet = false;
			_areTransformsSet = false;
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterToggleIdleOut()
	{
		state.equiped = _cachedEquipedState;
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	public virtual void Binoculars()
	{
	}

	public virtual void SwitchOptic()
	{
	}

	[Obfuscation(Exclude = true)]
	public virtual void AdditionalMagazineSound()
	{
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterBinocularsIdleOut()
	{
		state.preSupportEquiped = state.equiped;
		state.equiped = WeaponEquipedState.Visor;
		useBinocular = true;
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	public void ServerReload()
	{
		if (!weaponEquiped || CurrentWeapon.Empty || CurrentWeapon.state.clips == CurrentWeapon.magSize)
		{
			return;
		}
		if (state.isAim)
		{
			player.rightClick.Hide(0.5f, 0f);
			ChangeAimMode();
			return;
		}
		if (CurrentWeapon.pompovik)
		{
			if (CurrentWeapon.PompovikReload())
			{
				OnPlayPompovikReload();
				G.Invoke("AfterReloadStart", 1f);
			}
		}
		else if (CurrentWeapon.UseShotGunReload)
		{
			if (CurrentWeapon.PompovikReload())
			{
				OnPlayPompovikReload();
				G.Invoke("AfterReloadStart", 2.3f);
			}
		}
		else if (CurrentWeapon.ServerReload())
		{
			OnPlayReload();
			G.Invoke("AfterReload", CurrentWeapon.ReloadTime);
			tmpWeapon = CurrentWeapon;
		}
		if (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
		{
			state.ServerReloadStart = true;
		}
	}

	[Obfuscation(Exclude = true)]
	public void Reload()
	{
		if (this is ServerAmmunitions && Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
		{
			UpdateAllInterface();
		}
		if (this is EntityAmmunitions)
		{
			if (CurrentWeapon.G.IsInvoking("PostReload"))
			{
				return;
			}
		}
		else if (AlwaysGroup)
		{
			return;
		}
		if (!weaponEquiped || CurrentWeapon.Empty || CurrentWeapon.state.clips == CurrentWeapon.magSize)
		{
			return;
		}
		if (state.isAim)
		{
			player.rightClick.Hide(0.5f, 0f);
			ChangeAimMode();
			G.Invoke("Reload", CurrentWeapon.AimIdleTime * 1.05f);
		}
		else
		{
			if (this is ClientAmmunitions && Globals.I.ReloadScheme == ReloadScheme.Asynchronous && !state.ServerReloadStart)
			{
				return;
			}
			Cancel();
			if (CurrentWeapon.pompovik)
			{
				if (CurrentWeapon.PompovikReload())
				{
					OnPlayPompovikReload();
					G.Invoke("AfterReloadStart", 1f);
				}
			}
			else if (CurrentWeapon.UseShotGunReload)
			{
				if (CurrentWeapon.PompovikReload())
				{
					OnPlayPompovikReload();
					G.Invoke("AfterReloadStart", 2.3f);
				}
			}
			else if (CurrentWeapon.Reload())
			{
				OnPlayReload();
				G.Invoke("AfterReload", CurrentWeapon.ReloadTime);
				tmpWeapon = CurrentWeapon;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected void AfterReload()
	{
		if (this is ServerAmmunitions && Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
		{
			state.ServerReloadStart = false;
		}
		OnPlayAfterReload();
	}

	[Obfuscation(Exclude = true)]
	protected void AfterReloadStart()
	{
		if (this is ServerAmmunitions && Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
		{
			state.ServerReloadStart = false;
		}
		CurrentWeapon.ReloadStart();
		if (CurrentWeapon.CanInsertClip(CurrentWeapon.ReloadTime / 4f))
		{
			OnPlayInsertClip();
			G.Invoke("InsertClip", CurrentWeapon.ReloadTime / 4f);
		}
		else
		{
			OnPlayReloadEnd();
			CurrentWeapon.ReloadEnd();
			G.Invoke("AfterReloadEnd", (!CurrentWeapon.UseShotGunReload) ? 1f : 2f);
		}
	}

	[Obfuscation(Exclude = true)]
	protected void InsertClip()
	{
		CurrentWeapon.InsertClip();
		if (CurrentWeapon.CanInsertClip(CurrentWeapon.ReloadTime / 4f))
		{
			OnPlayPompovikInsertClip();
			G.Invoke("InsertClip", CurrentWeapon.ReloadTime / 4f);
			return;
		}
		CW.Port.Log.Info(string.Concat(this, " ReloadEnd"));
		OnPlayPompovikReloadEnd();
		CurrentWeapon.ReloadEnd();
		G.Invoke("AfterReloadEnd", 1f);
	}

	[Obfuscation(Exclude = true)]
	protected void AfterReloadEnd()
	{
		if (this is ServerAmmunitions && Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
		{
			state.ServerReloadStart = false;
		}
		OnPlayAfterReload();
	}

	[Obfuscation(Exclude = true)]
	public virtual void Grenade()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular && !G.IsInvoking("AfterAimIdle") && state.grenadeCount != 0)
		{
			GrenadeTimer = CVars.g_grenadeTimeout;
			state.grenadeCount--;
			state.isAim = false;
			_isStartAim = false;
			Cancel();
			G.Invoke("AfterGrenade", 0.6f);
			OnGrenade();
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterGrenade()
	{
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	protected virtual void GrenadeLaunch()
	{
	}

	[Obfuscation(Exclude = true)]
	public void KnifeAttack()
	{
		SingleAttack(WeaponNature.knife);
	}

	public virtual void Knife()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular)
		{
			Cancel();
			state.isAim = false;
			_isStartAim = false;
			G.Invoke("KnifeAttack", KnifeDelay / 3f);
			G.Invoke("AfterKnife", KnifeDelay);
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterKnife()
	{
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	public void MortarStrike()
	{
		if (!BreakableGroup && !state.supportReady && state.equiped != WeaponEquipedState.Marker && player.playerInfo.hasMortar)
		{
			state.supportReady = false;
			Cancel();
			if (state.isAim)
			{
				player.rightClick.Hide(0.5f, 0f);
				ChangeAimMode();
				G.Invoke("MortarStrike", CurrentWeapon.AimIdleTime * 1.05f);
			}
			else
			{
				lastSupport = ArmstreakEnum.mortar;
				IdleOut();
				G.Invoke("SupportOutIdle", CVars.pl_marker_out_to_idle);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	public void Support()
	{
		if (!BreakableGroup && !state.supportReady && state.equiped != WeaponEquipedState.Marker && player.playerInfo.hasSonar)
		{
			state.supportReady = false;
			Cancel();
			if (state.isAim)
			{
				player.rightClick.Hide(0.5f, 0f);
				ChangeAimMode();
				G.Invoke("Support", CurrentWeapon.AimIdleTime * 1.05f);
			}
			else
			{
				lastSupport = ArmstreakEnum.sonar;
				IdleOut();
				G.Invoke("SupportOutIdle", CVars.pl_marker_out_to_idle);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void SupportOutIdle()
	{
		state.preSupportEquiped = state.equiped;
		if (state.preSupportEquiped == WeaponEquipedState.Marker || state.preSupportEquiped == WeaponEquipedState.none)
		{
			state.preSupportEquiped = WeaponEquipedState.Secondary;
		}
		state.equiped = WeaponEquipedState.Marker;
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	protected virtual void SupportLight()
	{
	}

	public virtual void SupportAim()
	{
		if (!state.supportReady)
		{
			state.supportReady = true;
			G.Invoke("SupportLight", CVars.pl_marker_idle_to_charge * 0.4f);
			supportTime = (CW.Port.GameTime.realtimeSinceStartup);
		}
	}

	public void SupportFire()
	{
		if (state.supportReady)
		{
			state.supportReady = false;
			state.equiped = state.preSupportEquiped;
			if (state.equiped == WeaponEquipedState.none || state.equiped == WeaponEquipedState.Marker)
			{
				state.equiped = WeaponEquipedState.Secondary;
			}
			Cancel();
			G.Invoke("OutIdle", CVars.pl_marker_charge_to_out);
			G.Invoke("AfterSupport", CVars.pl_marker_charge_to_out);
			if (player.playerInfo.hasMortar && lastSupport == ArmstreakEnum.mortar)
			{
				OnMortarStrike();
			}
			if (player.playerInfo.hasSonar && lastSupport == ArmstreakEnum.sonar)
			{
				OnSupportFire();
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual void AfterSupport()
	{
	}

	public virtual void Cancel()
	{
		useBinocular = false;
		G.CancelInvoke();
		if ((bool)cSecondary)
		{
			cSecondary.Cancel();
		}
		if ((bool)cPrimary)
		{
			cPrimary.Cancel();
		}
	}

	public void Serialize(eNetworkStream stream)
	{
		state.Serialize(stream);
	}

	public void Deserialize(eNetworkStream stream)
	{
		state.Deserialize(stream);
	}

	protected virtual void PrepareWeapon()
	{
	}

	protected virtual void OnFire()
	{
	}

	protected virtual void OnFireReload()
	{
	}

	protected virtual void OnFirePlayReloadEnd()
	{
	}

	protected virtual void OnPlayReload()
	{
	}

	protected virtual void OnPlayPompovikReload()
	{
	}

	protected virtual void UpdateAllInterface()
	{
	}

	protected virtual void OnPlayReloadEnd()
	{
	}

	protected virtual void OnPlayInsertClip()
	{
	}

	protected virtual void OnPlayAfterReload()
	{
	}

	protected virtual void OnPlayPompovikReloadEnd()
	{
	}

	protected virtual void OnPlayPompovikInsertClip()
	{
	}

	protected virtual void OnGrenade()
	{
		Cancel();
		G.Invoke("AfterGrenade", 0.7f);
	}

	protected virtual void OnSupportFire()
	{
		if (player.playerInfo.hasSonar)
		{
			player.playerInfo.hasSonar = false;
		}
	}

	protected virtual void OnMortarStrike()
	{
		if (player.playerInfo.hasMortar)
		{
			player.playerInfo.hasMortar = false;
		}
	}

	protected virtual void OnPlayIdleAim()
	{
	}

	protected virtual void OnPlayAimIdle()
	{
	}

	public virtual void UpdateFireInterface()
	{
	}
}
