using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseWeapon")]
public class BaseWeapon : PoolableBehaviour
{
	public bool LOD;

	public GameObject weaponPrefab;

	public Texture markTexture;

	public string shellName = string.Empty;

	public int FireAnimations;

	public int FireAimAnimations;

	public string muzzleFlashName = string.Empty;

	public string silencedMuzzleFlashName = string.Empty;

	public AudioClip boltReloadSounds;

	public AudioClip[] reloadSounds = new AudioClip[0];

	public float[] reloadTimes;

	public bool[] reloadBools;

	public AudioClip[] fireSounds = new AudioClip[0];

	public bool secondSoundScheme;

	public float singleTime = 0.088f;

	public AudioClip loopFire;

	public AudioClip tailFire;

	public AudioClip[] modFireSounds = new AudioClip[0];

	public bool modSecondSoundScheme;

	public float modSingleTime = 0.088f;

	public AudioClip modLoopFire;

	public AudioClip modTailFire;

	public float equipTime;

	public AudioClip equip;

	public bool correct;

	public Vector3 rootPositionCorrect = Vector3.zero;

	public Vector3 rootRotationCorrect = new Vector3(90f, 0f, 0f);

	public bool correctAlways;

	internal Weapons type = Weapons.none;

	internal string InterfaceName = string.Empty;

	internal string ModInterfaceName = string.Empty;

	internal WeaponNature weaponNature = WeaponNature.none;

	internal bool auto;

	internal int armoryBlock;

	internal WeaponUseType weaponUseType = WeaponUseType.none;

	internal bool pompovik;

	internal string Name;

	internal string ShortName;

	internal string Info;

	internal int price;

	internal int IndestructiblePrice;

	internal float UnitRepairCost;

	internal int durability = 100;

	internal int wtaskPrice = 1000;

	internal float distanceReducerE1 = 1f;

	internal float distanceReducerE2 = 1f;

	internal bool isVisible = true;

	internal bool isPremium;

	internal bool isDonate;

	internal int[] rentPrice;

	internal int[] rentTime;

	internal bool isSocial;

	internal int friendsRequired = -1;

	internal int permanentPrice;

	internal int WtaskGearID;

	internal Wtask wtask;

	internal string WtaskName = string.Empty;

	internal string WtaskDescription = string.Empty;

	internal string WtaskGearName = string.Empty;

	internal string WtaskGearDesc = string.Empty;

	internal string WtaskInfo = string.Empty;

	internal string WtaskAmmo = string.Empty;

	internal WeaponSpecific weaponSpecific = WeaponSpecific.none;

	internal float focalDistance = 0.29f;

	internal string ammoString = string.Empty;

	internal int[] GridPosition = new int[2];

	internal WeaponState state = new WeaponState();

	internal Invoker G = new Invoker();

	internal BaseNetPlayer player;

	internal bool burst;

	internal bool duplet;

	internal bool canDuplet;

	internal bool isBolt;

	internal bool isBelt;

	internal bool DoubleMagazine;

	internal bool FirstReload = true;

	internal bool UseShotGunReload;

	private bool stab;

	internal eTimer stab_now = new eTimer();

	internal int caseshot = 1;

	private float _sensMult = 1f;

	internal float hearRadius = -1f;

	internal int skillReq = -1;

	internal bool unlockBySkill;

	internal int magSize;

	internal int bagSize;

	internal int hideAmmoCount;

	private float repair_coef = 1f;

	internal bool forceEnableWtask;

	internal float accuracyHitFade = 1f;

	private eTimer accuracyFade = new eTimer();

	private float accuracyFader = 1f;

	private bool first100Accuracy;

	private First100Accuracy first100Accuracy_now;

	private float recoilSeatMult = 1f;

	private float aimRecoilMult = 1f;

	private float seatAccuracyMult = 1f;

	private float walkAccuracyMult = 1f;

	private float aimFov = 30f;

	internal float worldAimFov = 5f;

	private float TDP = 0.3f;

	private float TYP = 0.4f;

	private float TDA = 0.4f;

	private float TYA = 0.4f;

	private float OutIdleMult = 1f;

	private float IdleOutMult = 1f;

	private float IdleAimMult = 1f;

	private float AimIdleMult = 1f;

	private float AIMP = 0.2f;

	private float AIMA = 0.2f;

	private bool hasOptic;

	private bool hasLTP;

	private bool hasKolimator;

	private bool hasGrip;

	private bool hasSS;

	private bool hasCompensator;

	private bool hasSlug;

	private bool hasFlashlight;

	private bool modHasOptic;

	private bool modHasLTP;

	private bool modHasKolimator;

	private bool modHasGrip;

	private bool modHasSS;

	private bool modHasCompensator;

	private bool modHasSlug;

	private bool modHasFlashlight;

	private bool isModable;

	internal bool AbakanFirstShot = true;

	private float minRecoil = 0.13f;

	private float maxRecoil = 1f;

	private float currentAccuracy;

	private float _tempDamageReduceDistanceMin;

	private float _tempDamageReduceDistanceMax;

	internal float damageReduceDistanceMin = 1000f;

	internal float damageReduceDistanceMax = 10000f;

	internal float damageReduceDistanceMinSkillBonus;

	internal float damageReduceDistanceMaxSkillBonus;

	internal float damageReduceDistanceMinModBonus;

	internal float damageReduceDistanceMaxModBonus;

	private float baseAccuracyProc;

	private float baseRecoilProc;

	private float baseDamageProc;

	private float baseFirerateProc;

	private float baseMobilityProc;

	private float baseReloadSpeedProc;

	private float basePierceProc = 75f;

	private float modAccuracyProcBonus;

	private float modRecoilProcBonus;

	private float modDamageProcBonus;

	private float modFirerateProcBonus;

	private float modMobilityProcBonus;

	private float modReloadSpeedProcBonus;

	private float modPierceProcBonus;

	private float skillAccuracyProcBonus;

	private float skillRecoilProcBonus;

	private float skillDamageProcBonus;

	private float skillFirerateProcBonus;

	private float skillMobilityProcBonus;

	private float skillReloadSpeedProcBonus;

	private float skillPierceProcBonus;

	private float scatter = 50f;

	internal float enableBeltTime;

	private float reloadTime;

	internal bool IsAbakan => type == Weapons.an94;

	private float maxAccuracy
	{
		get
		{
			if (weaponNature == WeaponNature.shotgun && !Slug)
			{
				return 2f;
			}
			return 3.5f;
		}
	}

	private float minAccuracy => 0.04f;

	internal float HearRadius => (!IsMod || !modHasSS) ? hearRadius : (hearRadius / 3f);

	internal int getPermanentPrice
	{
		get
		{
			if (type == (Weapons)Main.UserInfo.discount_id)
			{
				return Godot.Mathf.FloorToInt((float)permanentPrice - (float)permanentPrice * (float)Main.UserInfo.discount / 100f);
			}
			return permanentPrice;
		}
	}

	internal bool Empty => state.clips == 0 && state.bagSize == 0;

	internal int BagSize => state.bagSize;

	internal float OutIdle => TDS * OutIdleMult;

	internal float IdleOut => TYS * IdleOutMult;

	internal float IdleAimTime => AIMS * IdleAimMult;

	internal float AimIdleTime => AIMS * AimIdleMult;

	internal bool isUndestructable => isPremium || isSocial || isDonate || type == Weapons.pm || state.repair_info == -77f;

	internal bool Damaged
	{
		get
		{
			if (isUndestructable)
			{
				return false;
			}
			return state.repair_info >= (float)durability;
		}
	}

	internal bool AlwaysGroup => G.IsInvoking("PostFire") || G.IsInvoking("PostReload");

	private bool BreakableGroup => G.IsInvoking("PostFire") || G.IsInvoking("PostReload");

	private float TDS
	{
		get
		{
			if (weaponUseType == WeaponUseType.Secondary)
			{
				return TDP + TDP * (1f - baseMobilityProc / 100f);
			}
			return TDA + TDA * (1f - baseMobilityProc / 100f);
		}
	}

	private float TYS
	{
		get
		{
			if (weaponUseType == WeaponUseType.Secondary)
			{
				return TYP + TYP * (1f - baseMobilityProc / 100f);
			}
			return TYA + TYA * (1f - baseMobilityProc / 100f);
		}
	}

	private float AIMS
	{
		get
		{
			if (weaponUseType == WeaponUseType.Secondary)
			{
				return AIMP + AIMP * (1f - baseMobilityProc / 100f);
			}
			return AIMA + AIMA * (1f - baseMobilityProc / 100f);
		}
	}

	internal bool IsMod
	{
		get
		{
			return state.isMod;
		}
		set
		{
			state.isMod = value;
		}
	}

	internal string guiInterfaceName
	{
		get
		{
			if (IsMod && !Utility.IsModableWeapon((int)type))
			{
				return ModInterfaceName;
			}
			return InterfaceName;
		}
	}

	internal bool showMarks
	{
		get
		{
			if (!IsMod && modHasKolimator && !hasKolimator)
			{
				return false;
			}
			return true;
		}
	}

	internal float SensitivityMult
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				MasteringMod mod = GetMod(ModType.optic);
				if (mod != null)
				{
					return mod.Sensitivity;
				}
			}
			return _sensMult;
		}
	}

	internal bool Optic
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.optic)?.IsOpticSight ?? false;
			}
			return (!IsMod) ? hasOptic : modHasOptic;
		}
	}

	internal bool Hybrid
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.optic)?.IsHybridSight ?? false;
			}
			return (!IsMod) ? hasOptic : modHasOptic;
		}
	}

	internal bool OpticZoomed { get; set; }

	internal bool LTP
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.tactical)?.IsLtp ?? false;
			}
			return (!IsMod) ? hasLTP : modHasLTP;
		}
	}

	internal bool Kolimator
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.optic)?.IsCollimatorSight ?? false;
			}
			return (!IsMod) ? hasKolimator : modHasKolimator;
		}
	}

	internal bool Grip => (!IsMod) ? hasGrip : modHasGrip;

	internal bool SS
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.silencer)?.IsSilencer ?? false;
			}
			return (!IsMod) ? hasSS : modHasSS;
		}
	}

	internal bool FlashHider
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.silencer)?.IsFlashHider ?? false;
			}
			return (!IsMod) ? hasSS : modHasSS;
		}
	}

	internal bool Compensator => (!IsMod) ? hasCompensator : modHasCompensator;

	internal bool Slug
	{
		get
		{
			if (Utility.IsModableWeapon((int)type))
			{
				return GetMod(ModType.ammo)?.IsBullet ?? false;
			}
			return (!IsMod) ? hasSlug : modHasSlug;
		}
	}

	internal bool Flashlight => (!IsMod) ? hasFlashlight : modHasFlashlight;

	internal bool IsPrimary => weaponUseType == WeaponUseType.Primary;

	internal bool IsSecondary => weaponUseType == WeaponUseType.Secondary;

	internal float SpeedReducer => speedReducer;

	internal float ReloadTime => reloadSpeed;

	internal float CurrentAccuracy
	{
		get
		{
			float num = 1f;
			try
			{
				if (player.Controller.isMoving)
				{
					num *= maxAccuracy;
				}
				if (player.Ammo.IsAim)
				{
					num *= 0.5f;
				}
				if (Peer.HardcoreMode && !player.Ammo.IsAim)
				{
					num += 2f;
				}
				if (!Peer.HardcoreMode && !player.Ammo.IsAim && player.Ammo.CurrentWeapon.weaponNature == WeaponNature.sniper_rifle)
				{
					num += 3f;
				}
				if (player.Controller.isSeat)
				{
					num *= Mathf.Min(0.65f, seatAccuracyMult);
				}
				else if (player.Controller.isWalk)
				{
					num *= Mathf.Min(0.75f, walkAccuracyMult);
				}
				if (!player.Controller.IsGrounded && !player.Ammo.CurrentWeapon.isBolt)
				{
					num *= 5f;
				}
				if (weaponNature == WeaponNature.shotgun && !Slug)
				{
					num *= scatter;
				}
			}
			catch (Exception e)
			{
				Console.exception(e);
			}
			if (first100Accuracy && first100Accuracy_now != First100Accuracy.need_reload && weaponNature != WeaponNature.shotgun)
			{
				return 0f;
			}
			if (player.Ammo.CurrentWeapon.isBolt && player.Ammo.IsAim && player.Controller.isMoving)
			{
				return Mathf.Min((accuracy + currentAccuracy) * num, maxAccuracy) * accuracyHitFade;
			}
			if (player.Controller.isMoving)
			{
				return Mathf.Min(num, maxAccuracy) * accuracyHitFade;
			}
			return Mathf.Min((accuracy + currentAccuracy) * num, maxAccuracy) * accuracyHitFade;
		}
	}

	internal float fireDelay => (float)(int)(60f / firerate * 1000f) / 1000f;

	private float speedReducer => (100f - mobility) * 1.2f / 100f;

	internal float DamageReduceDistanceMin => damageReduceDistanceMin + damageReduceDistanceMinSkillBonus + damageReduceDistanceMinModBonus;

	internal float DamageReduceDistanceMax => damageReduceDistanceMax + damageReduceDistanceMaxSkillBonus + damageReduceDistanceMaxModBonus;

	internal float AccuracyProcWithoutDurab
	{
		get
		{
			if (baseAccuracyProc + ((!IsMod) ? 0f : modAccuracyProcBonus) + skillAccuracyProcBonus > 100f)
			{
				return 100f;
			}
			return baseAccuracyProc + ((!IsMod) ? 0f : modAccuracyProcBonus) + skillAccuracyProcBonus;
		}
	}

	internal float AccuracyProc
	{
		get
		{
			float num = 1f - state.repair_info / (float)durability;
			if (isUndestructable)
			{
				num = 1f;
			}
			return Mathf.Max(20f, Mathf.Min(baseAccuracyProc + modAccuracyProcBonus + skillAccuracyProcBonus + ((!Peer.HardcoreMode) ? 0f : CVars.g_hardcoreAccuracyIncrease), 100f) * num);
		}
	}

	internal float RecoilProc => Mathf.Max(1f, baseRecoilProc + modRecoilProcBonus + skillRecoilProcBonus + ((!Peer.HardcoreMode) ? 0f : CVars.g_hardcoreRecoilIncrease));

	internal float DamageProc => Mathf.Max(1f, baseDamageProc + modDamageProcBonus + skillDamageProcBonus);

	internal float ShotGroupingProc { get; private set; }

	internal float FirerateProc => Mathf.Max(1f, baseFirerateProc + modFirerateProcBonus + skillFirerateProcBonus);

	internal float MobilityProc => Mathf.Max(1f, baseMobilityProc + modMobilityProcBonus + skillMobilityProcBonus + ((!Peer.HardcoreMode) ? 0f : CVars.g_hardcoreMobilityIncrease));

	internal float ReloadSpeedProc => Mathf.Max(1f, baseReloadSpeedProc + modReloadSpeedProcBonus + skillReloadSpeedProcBonus);

	internal float PierceProc => Mathf.Min(Mathf.Max(1f, basePierceProc + modPierceProcBonus + skillPierceProcBonus), 100f);

	internal float accuracy => maxAccuracy + (minAccuracy - maxAccuracy) * AccuracyProc / 100f;

	internal float recoil
	{
		get
		{
			if (BIT.AND((int)player.playerInfo.buffs, 1048576) && IsPrimary)
			{
				return (RecoilProc + 50f) / 100f;
			}
			return RecoilProc / 100f;
		}
	}

	internal float damage
	{
		get
		{
			if (Peer.HardcoreMode)
			{
				return DamageProc * CVars.g_hardcoreDamageCoef;
			}
			return DamageProc;
		}
	}

	internal float firerate => 40f + 1160f * FirerateProc / 100f;

	internal float mobility => 60f + -60f * MobilityProc / 100f;

	internal float reloadSpeed
	{
		get
		{
			if (reloadTime > 0f)
			{
				if (DoubleMagazine)
				{
					return (!FirstReload) ? ((8f + -7f * ReloadSpeedProc / 100f) * player.Ammo.ReloadSpeedMult) : reloadTime;
				}
				return (reloadTime + (1f - reloadTime) * ReloadSpeedProc / 100f) * player.Ammo.ReloadSpeedMult;
			}
			return (8f + -7f * ReloadSpeedProc / 100f) * player.Ammo.ReloadSpeedMult;
		}
	}

	internal float PierceReducer => Mathf.Max(1f - PierceProc / 100f, 0.01f);

	internal float BaseAccuracyProc => baseAccuracyProc;

	internal float BaseRecoilProc => baseRecoilProc;

	internal float BaseDamageProc => baseDamageProc;

	internal float BaseFirerateProc => baseFirerateProc;

	internal float BaseMobilityProc => baseMobilityProc;

	internal float BaseReloadSpeedProc => baseReloadSpeedProc;

	internal float BasePierceProc => basePierceProc;

	internal float ModAccuracyProcBonus => modAccuracyProcBonus;

	internal float ModRecoilProcBonus => modRecoilProcBonus;

	internal float ModDamageProcBonus => modDamageProcBonus;

	internal float ModFirerateProcBonus => modFirerateProcBonus;

	internal float ModMobilityProcBonus => modMobilityProcBonus;

	internal float ModReloadSpeedProcBonus => modReloadSpeedProcBonus;

	internal float ModPierceProcBonus => modPierceProcBonus;

	internal float SkillAccuracyProcBonus => skillAccuracyProcBonus;

	internal float SkillRecoilProcBonus => skillRecoilProcBonus;

	internal float SkillDamageProcBonus => skillDamageProcBonus;

	internal float SkillFirerateProcBonus => skillFirerateProcBonus;

	internal float SkillMobilityProcBonus => skillMobilityProcBonus;

	internal float SkillReloadSpeedProcBonus => skillReloadSpeedProcBonus;

	internal float SkillPierceProcBonus => skillPierceProcBonus;

	internal string StringAmmo
	{
		get
		{
			if (Utility.IsModableWeapon((int)type) && WeaponModsStorage.Instance().GetModsByWeaponId((int)type).AmmoTypeAvailable)
			{
				MasteringMod mod = GetMod(ModType.ammo);
				if (mod != null)
				{
					return mod.ShortName;
				}
			}
			if (IsMod && (hasSlug || modHasSlug))
			{
				return WtaskAmmo;
			}
			return ammoString;
		}
	}

	internal bool IsModable => isModable;

	internal float AimFov
	{
		get
		{
			if (!isModable)
			{
				return aimFov;
			}
			Dictionary<ModType, int> dictionary = Utility.StringToMods(state.Mods);
			dictionary.TryGetValue(ModType.optic, out var value);
			MasteringMod modById = ModsStorage.Instance().GetModById(value);
			int num = modById.WeaponSpecificInfo[(int)type].AimFov;
			return (num == 0) ? 30 : num;
		}
	}

	internal float UiModAccuracy { get; set; }

	internal float UiModDamage { get; set; }

	internal float UiModMobility { get; set; }

	internal float UiModPenetration { get; set; }

	internal float UiModRecoil { get; set; }

	public override void OnPoolDespawn()
	{
		FirstReload = true;
		LOD = false;
		weaponPrefab = null;
		markTexture = null;
		shellName = string.Empty;
		FireAnimations = 0;
		FireAimAnimations = 0;
		muzzleFlashName = string.Empty;
		silencedMuzzleFlashName = string.Empty;
		boltReloadSounds = null;
		reloadSounds = new AudioClip[0];
		reloadTimes = null;
		reloadBools = null;
		fireSounds = new AudioClip[0];
		secondSoundScheme = false;
		singleTime = 0.088f;
		loopFire = null;
		tailFire = null;
		modFireSounds = new AudioClip[0];
		modSecondSoundScheme = false;
		modSingleTime = 0.088f;
		modLoopFire = null;
		modTailFire = null;
		equipTime = 0f;
		equip = null;
		correct = false;
		rootPositionCorrect = Vector3.zero;
		rootRotationCorrect = new Vector3(90f, 0f, 0f);
		correctAlways = false;
		type = Weapons.none;
		InterfaceName = string.Empty;
		ModInterfaceName = string.Empty;
		weaponNature = WeaponNature.none;
		auto = false;
		armoryBlock = 0;
		weaponUseType = WeaponUseType.none;
		pompovik = false;
		Name = null;
		ShortName = null;
		Info = null;
		price = 0;
		IndestructiblePrice = 0;
		durability = 1;
		wtaskPrice = 1000;
		distanceReducerE1 = 1f;
		distanceReducerE2 = 1f;
		isPremium = false;
		isDonate = false;
		rentPrice = null;
		rentTime = null;
		isSocial = false;
		friendsRequired = -1;
		permanentPrice = 0;
		WtaskGearID = 0;
		wtask = null;
		WtaskName = string.Empty;
		WtaskDescription = string.Empty;
		WtaskGearName = string.Empty;
		WtaskGearDesc = string.Empty;
		WtaskInfo = string.Empty;
		WtaskAmmo = string.Empty;
		weaponSpecific = WeaponSpecific.none;
		focalDistance = 0.29f;
		ammoString = string.Empty;
		GridPosition = new int[2];
		state = new WeaponState();
		G = new Invoker();
		player = null;
		burst = false;
		duplet = false;
		canDuplet = false;
		isBolt = false;
		stab = false;
		stab_now = new eTimer();
		caseshot = 1;
		_sensMult = 1f;
		hearRadius = -1f;
		skillReq = -1;
		unlockBySkill = false;
		magSize = 0;
		bagSize = 0;
		repair_coef = 1f;
		accuracyHitFade = 1f;
		accuracyFade = new eTimer();
		accuracyFader = 1f;
		first100Accuracy = false;
		first100Accuracy_now = First100Accuracy.none;
		recoilSeatMult = 1f;
		aimRecoilMult = 1f;
		seatAccuracyMult = 1f;
		walkAccuracyMult = 1f;
		aimFov = 30f;
		worldAimFov = 5f;
		TDP = 0.3f;
		TYP = 0.4f;
		TDA = 0.4f;
		TYA = 0.4f;
		OutIdleMult = 1f;
		IdleOutMult = 1f;
		IdleAimMult = 1f;
		AimIdleMult = 1f;
		AIMP = 0.2f;
		AIMA = 0.2f;
		hasOptic = false;
		hasLTP = false;
		hasKolimator = false;
		hasGrip = false;
		hasSS = false;
		hasCompensator = false;
		hasSlug = false;
		hasFlashlight = false;
		modHasOptic = false;
		modHasLTP = false;
		modHasKolimator = false;
		modHasGrip = false;
		modHasSS = false;
		modHasCompensator = false;
		modHasSlug = false;
		modHasFlashlight = false;
		minRecoil = 0.2f;
		maxRecoil = 1.3f;
		baseAccuracyProc = 0f;
		baseRecoilProc = 0f;
		baseDamageProc = 0f;
		baseFirerateProc = 0f;
		baseMobilityProc = 0f;
		baseReloadSpeedProc = 0f;
		basePierceProc = 75f;
		damageReduceDistanceMin = 1000f;
		damageReduceDistanceMax = 10000f;
		modAccuracyProcBonus = 0f;
		modRecoilProcBonus = 0f;
		modDamageProcBonus = 0f;
		modFirerateProcBonus = 0f;
		modMobilityProcBonus = 0f;
		modReloadSpeedProcBonus = 0f;
		modPierceProcBonus = 0f;
		skillAccuracyProcBonus = 0f;
		skillRecoilProcBonus = 0f;
		skillDamageProcBonus = 0f;
		skillFirerateProcBonus = 0f;
		skillMobilityProcBonus = 0f;
		skillReloadSpeedProcBonus = 0f;
		skillPierceProcBonus = 0f;
		damageReduceDistanceMinSkillBonus = 0f;
		damageReduceDistanceMaxSkillBonus = 0f;
		UseShotGunReload = false;
		scatter = 50f;
		base.OnPoolDespawn();
	}

	internal int GetRentPrice(int option)
	{
		if (type == (Weapons)Main.UserInfo.discount_id)
		{
			return Godot.Mathf.FloorToInt((float)rentPrice[option] - (float)rentPrice[option] * (float)Main.UserInfo.discount / 100f);
		}
		return rentPrice[option];
	}

	private float recoilAdder(bool IsAim, bool IsSeat, bool IsWalk)
	{
		float num = 1f;
		if (IsAim)
		{
			num = num / 2f * aimRecoilMult;
		}
		if (IsSeat)
		{
			num = num / 1.5f * recoilSeatMult;
		}
		else if (IsWalk)
		{
			num /= 1.5f;
		}
		return minRecoil + recoil * (maxRecoil - minRecoil) * num;
	}

	internal float getDistanceReducer(float distance)
	{
		if (distance <= DamageReduceDistanceMin)
		{
			return distanceReducerE1;
		}
		if (distance >= DamageReduceDistanceMax)
		{
			return distanceReducerE2;
		}
		if (DamageReduceDistanceMin != DamageReduceDistanceMax)
		{
			return distanceReducerE1 + (distance - DamageReduceDistanceMin) * (distanceReducerE2 - distanceReducerE1) / (DamageReduceDistanceMax - DamageReduceDistanceMin);
		}
		return 1f;
	}

	internal void LoadTable(Dictionary<string, object> dict)
	{
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite: false);
		JSON.ReadWrite(dict, "InterfaceName", ref InterfaceName, isWrite: false);
		JSON.ReadWrite(dict, "ModInterfaceName", ref ModInterfaceName, isWrite: false);
		JSON.ReadWriteEnum(dict, "weaponUseType", ref weaponUseType, isWrite: false);
		JSON.ReadWriteEnum(dict, "weaponNature", ref weaponNature, isWrite: false);
		JSON.ReadWrite(dict, "Name", ref Name, isWrite: false);
		JSON.ReadWrite(dict, "ShortName", ref ShortName, isWrite: false);
		JSON.ReadWrite(dict, "Info", ref Info, isWrite: false);
		JSON.ReadWrite(dict, "price", ref price, isWrite: false);
		JSON.ReadWrite(dict, "IndestructiblePrice", ref IndestructiblePrice, isWrite: false);
		JSON.ReadWrite(dict, "UnitRepairCost", ref UnitRepairCost, isWrite: false);
		JSON.ReadWrite(dict, "GridPosition", ref GridPosition, isWrite: false);
		JSON.ReadWrite(dict, "isVisible", ref isVisible, isWrite: false);
		JSON.ReadWrite(dict, "isBolt", ref isBolt, isWrite: false);
		JSON.ReadWrite(dict, "isBelt", ref isBelt, isWrite: false);
		JSON.ReadWrite(dict, "DoubleMagazine", ref DoubleMagazine, isWrite: false);
		JSON.ReadWrite(dict, "UseShotGunReload", ref UseShotGunReload, isWrite: false);
		JSON.ReadWrite(dict, "canDuplet", ref canDuplet, isWrite: false);
		JSON.ReadWrite(dict, "ammoString", ref ammoString, isWrite: false);
		JSON.ReadWrite(dict, "durability", ref durability, isWrite: false);
		JSON.ReadWrite(dict, "wtaskPrice", ref wtaskPrice, isWrite: false);
		JSON.ReadWrite(dict, "forceEnableWtask", ref forceEnableWtask, isWrite: false);
		JSON.ReadWrite(dict, "isPremium", ref isPremium, isWrite: false);
		JSON.ReadWrite(dict, "isDonate", ref isDonate, isWrite: false);
		JSON.ReadWrite(dict, "rentPrice", ref rentPrice, isWrite: false);
		JSON.ReadWrite(dict, "permanentPrice", ref permanentPrice, isWrite: false);
		JSON.ReadWrite(dict, "rentTime", ref rentTime, isWrite: false);
		if (CVars.realm != "kg")
		{
			JSON.ReadWrite(dict, "isSocial", ref isSocial, isWrite: false);
		}
		JSON.ReadWrite(dict, "friendsRequired", ref friendsRequired, isWrite: false);
		JSON.ReadWrite(dict, "WtaskGearID", ref WtaskGearID, isWrite: false);
		wtask = new Wtask();
		wtask.Read((Dictionary<string, object>)dict["Wtask"]);
		JSON.ReadWrite(dict, "WtaskName", ref WtaskName, isWrite: false);
		JSON.ReadWrite(dict, "WtaskDescription", ref WtaskDescription, isWrite: false);
		JSON.ReadWrite(dict, "WtaskGearName", ref WtaskGearName, isWrite: false);
		JSON.ReadWrite(dict, "WtaskGearDesc", ref WtaskGearDesc, isWrite: false);
		JSON.ReadWrite(dict, "WtaskInfo", ref WtaskInfo, isWrite: false);
		JSON.ReadWrite(dict, "WtaskAmmo", ref WtaskAmmo, isWrite: false);
		JSON.ReadWriteEnum(dict, "weaponType", ref weaponSpecific, isWrite: false);
		JSON.ReadWrite(dict, "shotgunBullets", ref caseshot, isWrite: false);
		JSON.ReadWrite(dict, "pompovik", ref pompovik, isWrite: false);
		JSON.ReadWrite(dict, "autoMode", ref auto, isWrite: false);
		JSON.ReadWrite(dict, "block", ref armoryBlock, isWrite: false);
		JSON.ReadWrite(dict, "hasOptic", ref hasOptic, isWrite: false);
		JSON.ReadWrite(dict, "hasLTP", ref hasLTP, isWrite: false);
		JSON.ReadWrite(dict, "hasKolimator", ref hasKolimator, isWrite: false);
		JSON.ReadWrite(dict, "hasGrip", ref hasGrip, isWrite: false);
		JSON.ReadWrite(dict, "hasSS", ref hasSS, isWrite: false);
		JSON.ReadWrite(dict, "hasCompensator", ref hasCompensator, isWrite: false);
		JSON.ReadWrite(dict, "hasSlug", ref hasSlug, isWrite: false);
		JSON.ReadWrite(dict, "hasFlashlight", ref hasFlashlight, isWrite: false);
		JSON.ReadWrite(dict, "modHasOptic", ref modHasOptic, isWrite: false);
		JSON.ReadWrite(dict, "modHasLTP", ref modHasLTP, isWrite: false);
		JSON.ReadWrite(dict, "modHasKolimator", ref modHasKolimator, isWrite: false);
		JSON.ReadWrite(dict, "modHasGrip", ref modHasGrip, isWrite: false);
		JSON.ReadWrite(dict, "modHasSS", ref modHasSS, isWrite: false);
		JSON.ReadWrite(dict, "modHasCompensator", ref modHasCompensator, isWrite: false);
		JSON.ReadWrite(dict, "modHasSlug", ref modHasSlug, isWrite: false);
		JSON.ReadWrite(dict, "modHasFlashlight", ref modHasFlashlight, isWrite: false);
		JSON.ReadWrite(dict, "scatter", ref scatter, isWrite: false);
		JSON.ReadWrite(dict, "accuracyProc", ref baseAccuracyProc, isWrite: false);
		JSON.ReadWrite(dict, "recoilProc", ref baseRecoilProc, isWrite: false);
		JSON.ReadWrite(dict, "damageProc", ref baseDamageProc, isWrite: false);
		JSON.ReadWrite(dict, "firerateProc", ref baseFirerateProc, isWrite: false);
		JSON.ReadWrite(dict, "magSize", ref magSize, isWrite: false);
		JSON.ReadWrite(dict, "mobilityProc", ref baseMobilityProc, isWrite: false);
		JSON.ReadWrite(dict, "reloadSpeedProc", ref baseReloadSpeedProc, isWrite: false);
		JSON.ReadWrite(dict, "bagSize", ref bagSize, isWrite: false);
		JSON.ReadWrite(dict, "accuracyFader", ref accuracyFader, isWrite: false);
		JSON.ReadWrite(dict, "pierceProc", ref basePierceProc, isWrite: false);
		JSON.ReadWrite(dict, "IdleAimMult", ref IdleAimMult, isWrite: false);
		JSON.ReadWrite(dict, "AimIdleMult", ref AimIdleMult, isWrite: false);
		JSON.ReadWrite(dict, "OutIdleMult", ref OutIdleMult, isWrite: false);
		JSON.ReadWrite(dict, "IdleOutMult", ref IdleOutMult, isWrite: false);
		JSON.ReadWrite(dict, "hearRadius", ref hearRadius, isWrite: false);
		JSON.ReadWrite(dict, "focalDistance", ref focalDistance, isWrite: false);
		JSON.ReadWrite(dict, "aimFov", ref aimFov, isWrite: false);
		JSON.ReadWrite(dict, "worldAimFov", ref worldAimFov, isWrite: false);
		JSON.ReadWrite(dict, "sensMult", ref _sensMult, isWrite: false);
		JSON.ReadWrite(dict, "damageReduceDistanceMin", ref damageReduceDistanceMin, isWrite: false);
		JSON.ReadWrite(dict, "damageReduceDistanceMax", ref damageReduceDistanceMax, isWrite: false);
		JSON.ReadWrite(dict, "distanceReducerE2", ref distanceReducerE2, isWrite: false);
		JSON.ReadWrite(dict, "hideAmmoCount", ref hideAmmoCount, isWrite: false);
		JSON.ReadWrite(dict, "enableBeltTime", ref enableBeltTime, isWrite: false);
		JSON.ReadWrite(dict, "reloadTime", ref reloadTime, isWrite: false);
		JSON.ReadWrite(dict, "isModdable", ref isModable, isWrite: false);
		if (dict.ContainsKey("skillReq"))
		{
			JSON.ReadWrite(dict, "skillReq", ref skillReq, isWrite: false);
			skillReq--;
		}
		_tempDamageReduceDistanceMin = damageReduceDistanceMin;
		_tempDamageReduceDistanceMax = damageReduceDistanceMax;
		skillAccuracyProcBonus = 0f;
		skillRecoilProcBonus = 0f;
		skillDamageProcBonus = 0f;
		skillFirerateProcBonus = 0f;
		skillMobilityProcBonus = 0f;
		skillReloadSpeedProcBonus = 0f;
		skillPierceProcBonus = 0f;
		damageReduceDistanceMinSkillBonus = 0f;
		damageReduceDistanceMaxSkillBonus = 0f;
		repair_coef = 1f;
		recoilSeatMult = 1f;
		aimRecoilMult = 1f;
		seatAccuracyMult = 1f;
		walkAccuracyMult = 1f;
		AIMA = 0.2f;
		OutIdleMult = 1f;
		ApplayWtaskModsEffect();
		if (player == null)
		{
			if (MasteringSuitsInfo.Instance.Suits != null && MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods.ContainsKey((int)type))
			{
				Dictionary<ModType, int> mods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods[(int)type].Mods;
				ApplyModsEffect(mods);
			}
			for (int i = 0; i < Main.UserInfo.skillsInfos.Length; i++)
			{
				if (Main.UserInfo.skillUnlocked((Skills)i))
				{
					ParseSkill((Skills)i);
				}
			}
			if (Main.UserInfo.clanID != 0)
			{
				for (int j = 0; j < Main.UserInfo.ClanSkillsInfos.Length; j++)
				{
					if (Main.UserInfo.clanSkillUnlocked((Cl_Skills)j))
					{
						ParseClanSkill((Cl_Skills)j, Main.UserInfo.playerClass);
					}
				}
			}
		}
		else
		{
			if (Utility.IsModableWeapon(type))
			{
				Dictionary<ModType, int> dictionary = new Dictionary<ModType, int>();
				string[] array = ((!IsPrimary) ? player.Ammo.state.secondaryState.Mods.Split(' ') : player.Ammo.state.primaryState.Mods.Split(' '));
				string[] array2 = array;
				foreach (string text in array2)
				{
					if (!string.IsNullOrEmpty(text))
					{
						MasteringMod modById = ModsStorage.Instance().GetModById(int.Parse(text));
						dictionary.Add(modById.Type, modById.Id);
					}
				}
				ApplyModsEffect(dictionary);
			}
			for (int l = 0; l < player.playerInfo.skillsInfos.Length; l++)
			{
				if (player.playerInfo.skillUnlocked((Skills)l))
				{
					ParseSkill((Skills)l);
				}
			}
			if (player.playerInfo.clanTag != string.Empty)
			{
				for (int m = 0; m < player.playerInfo.clanSkillsInfos.Length; m++)
				{
					if (player.playerInfo.clanSkillUnlocked((Cl_Skills)m))
					{
						ParseClanSkill((Cl_Skills)m, player.playerInfo.playerClass);
					}
				}
			}
		}
		SetUiModsEffects();
	}

	private void ParseSkill(Skills skill)
	{
		if (skillReq != -1 && skillReq == (int)skill)
		{
			unlockBySkill = true;
		}
		if (skill == Skills.rec2 && IsPrimary)
		{
			skillRecoilProcBonus -= 3f;
		}
		if (skill == Skills.rel_mg1)
		{
			if (IsPrimary)
			{
				repair_coef *= 0.7f;
			}
			if (IsSecondary)
			{
				repair_coef *= 0.7f;
			}
		}
		if (skill == Skills.rel_heavy && IsPrimary && baseMobilityProc + modMobilityProcBonus < 46f)
		{
			skillReloadSpeedProcBonus += 8f;
		}
		if (skill == Skills.ammo && IsPrimary)
		{
			if (weaponNature == WeaponNature.shotgun)
			{
				bagSize += 30;
			}
			else
			{
				bagSize += magSize * 2;
			}
			state.bagSize = bagSize;
		}
		if (skill == Skills.sit_rec && IsPrimary)
		{
			recoilSeatMult *= 0.6f;
		}
		if (skill == Skills.rec3 && IsPrimary)
		{
			skillRecoilProcBonus -= 8f;
		}
		if (skill == Skills.operator_mg && IsPrimary && MobilityProc < 46f)
		{
			skillMobilityProcBonus += 8f;
		}
		if (skill == Skills.stab && IsPrimary)
		{
			stab = true;
		}
		if (skill == Skills.accr1 && IsPrimary)
		{
			skillAccuracyProcBonus += 3f;
		}
		if (skill == Skills.aim_rec && IsPrimary)
		{
			aimRecoilMult = 0.8f;
		}
		if (skill == Skills.sit_accr && IsPrimary)
		{
			seatAccuracyMult = 2f / 3f;
		}
		if (skill == Skills.walk_accr && IsPrimary)
		{
			walkAccuracyMult = 2f / 3f;
		}
		if (skill == Skills.marks)
		{
		}
		if (skill == Skills.accr2 && IsPrimary)
		{
			skillAccuracyProcBonus += 5f;
		}
		if (skill == Skills.conc && IsPrimary)
		{
			skillAccuracyProcBonus += 3f;
		}
		if (skill == Skills.operator_sni && IsPrimary)
		{
			AIMA *= 0.6f;
		}
		if (skill == Skills.pro_sn && IsPrimary)
		{
			first100Accuracy = true;
		}
		if (skill == Skills.accr3 && IsPrimary)
		{
			skillAccuracyProcBonus += 9f;
		}
		if (skill == Skills.colim_zoom && Kolimator)
		{
			worldAimFov += 5f;
		}
		if (skill == Skills.mob_mods && (Optic || LTP || Kolimator || SS || Hybrid || FlashHider))
		{
			skillMobilityProcBonus++;
		}
		if (skill == Skills.colim_accr && Kolimator)
		{
			skillAccuracyProcBonus += 3f;
		}
		if (skill == Skills.rec_mods && (Optic || LTP || Kolimator || SS || Hybrid || FlashHider))
		{
			skillRecoilProcBonus -= 2f;
		}
		if (skill == Skills.optics_accr && Optic)
		{
			skillAccuracyProcBonus += 3f;
		}
		if (skill == Skills.mob_sil && SS)
		{
			skillMobilityProcBonus += 2f;
		}
		if (skill == Skills.accr_sil && SS)
		{
			skillAccuracyProcBonus += 3f;
		}
		if (skill == Skills.nodam_sil)
		{
			if (Utility.IsModableWeapon((int)type) && SS)
			{
				MasteringMod mod = GetMod(ModType.silencer);
				skillDamageProcBonus += (baseDamageProc - baseDamageProc * mod.Damage.Val) * 0.75f;
			}
			else if (modHasSS && IsMod && !hasSS)
			{
				skillDamageProcBonus += baseDamageProc * 0.15f;
			}
		}
		if (skill == Skills.apammo && IsPrimary)
		{
			skillPierceProcBonus += 20f;
		}
		if (skill == Skills.accr_p && IsSecondary)
		{
			skillAccuracyProcBonus += 5f;
		}
		if (skill == Skills.mob1 && IsPrimary)
		{
			skillMobilityProcBonus += 3f;
		}
		if (skill == Skills.rec_p && IsSecondary)
		{
			skillRecoilProcBonus -= 10f;
		}
		if (skill == Skills.rel1 && IsPrimary)
		{
			skillReloadSpeedProcBonus += 5f;
		}
		if (skill == Skills.ammo_p && IsSecondary)
		{
			bagSize += magSize * 2;
			state.bagSize = bagSize;
		}
		if (skill == Skills.rel_p && IsSecondary)
		{
			skillReloadSpeedProcBonus += 10f;
		}
		if (skill == Skills.operator_pp && (IsPrimary || IsSecondary))
		{
			OutIdleMult *= 0.6f;
			IdleOutMult *= 0.6f;
		}
		if (skill == Skills.mob2 && IsPrimary)
		{
			skillMobilityProcBonus += 6f;
		}
		if (skill == Skills.rec2_p && IsSecondary)
		{
			skillRecoilProcBonus -= 15f;
		}
		if (skill == Skills.scan)
		{
		}
		if (skill == Skills.longb1 && IsPrimary)
		{
			damageReduceDistanceMinSkillBonus += 10f;
			damageReduceDistanceMaxSkillBonus += 10f;
		}
		if (skill == Skills.firerate && IsPrimary && !pompovik && !isBolt)
		{
			skillFirerateProcBonus += 5f;
		}
		if (skill == Skills.dam_p && IsSecondary)
		{
			skillDamageProcBonus += 10f;
		}
		if (skill == Skills.mob3 && IsPrimary)
		{
			skillMobilityProcBonus += 8f;
		}
		if (skill == Skills.rel2 && IsPrimary)
		{
			skillReloadSpeedProcBonus += 5f;
		}
		if (skill == Skills.operator_storm && !IsMod)
		{
			worldAimFov += 5f;
		}
		if (skill == Skills.longb2 && IsPrimary)
		{
			damageReduceDistanceMaxSkillBonus += 15f;
			damageReduceDistanceMinSkillBonus += 15f;
		}
		if (skill == Skills.rec1 && IsPrimary)
		{
			skillRecoilProcBonus -= 3f;
		}
		if (skill == Skills.penetr)
		{
			if (IsPrimary)
			{
				skillPierceProcBonus += 8f;
			}
			if (IsSecondary)
			{
				skillPierceProcBonus += 5f;
			}
		}
		if (skill == Skills.rel3 && IsPrimary)
		{
			skillReloadSpeedProcBonus += 7f;
		}
		if (skill == Skills.dam1 && IsPrimary)
		{
			skillDamageProcBonus += 4f;
		}
		if (skill == Skills.dam2 && IsPrimary)
		{
			skillDamageProcBonus += 6f;
		}
		if (skill == Skills.dam3 && IsPrimary)
		{
			skillDamageProcBonus += 10f;
		}
	}

	private void ParseClanSkill(Cl_Skills clanSkill, PlayerClass playerClass)
	{
		if (clanSkill == Cl_Skills.cl_dam)
		{
			skillDamageProcBonus += 4f;
		}
		if (clanSkill == Cl_Skills.cl_train3)
		{
			skillMobilityProcBonus += 4f;
		}
		if (clanSkill == Cl_Skills.cl_sni1 && playerClass == PlayerClass.sniper)
		{
			skillMobilityProcBonus += 7f;
		}
		if (clanSkill == Cl_Skills.cl_storm1 && playerClass == PlayerClass.storm_trooper)
		{
			skillPierceProcBonus += 7f;
			if (IsPrimary)
			{
				if (weaponNature == WeaponNature.shotgun)
				{
					bagSize += 16;
				}
				else
				{
					bagSize += magSize;
				}
				state.bagSize = bagSize;
			}
		}
		if (clanSkill == Cl_Skills.cl_weap1 && playerClass == PlayerClass.gunsmith)
		{
			skillDamageProcBonus += 10f;
		}
		if (clanSkill == Cl_Skills.cl_scout1 && playerClass == PlayerClass.scout)
		{
			skillAccuracyProcBonus += 10f;
		}
	}

	internal void ApplyModsEffect(Dictionary<ModType, int> mods)
	{
		modAccuracyProcBonus = 0f;
		modRecoilProcBonus = 0f;
		modDamageProcBonus = 0f;
		modPierceProcBonus = 0f;
		modMobilityProcBonus = 0f;
		ShotGroupingProc = 1f;
		float num = 0f;
		float num2 = 0f;
		damageReduceDistanceMin = _tempDamageReduceDistanceMin;
		damageReduceDistanceMax = _tempDamageReduceDistanceMax;
		foreach (KeyValuePair<ModType, int> mod in mods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(mod.Value);
			if (modById.Accuracy.Multiplication)
			{
				modAccuracyProcBonus += baseAccuracyProc * modById.Accuracy.Val - baseAccuracyProc;
			}
			else
			{
				modAccuracyProcBonus += modById.Accuracy.Val;
			}
			if (modById.Recoil.Multiplication)
			{
				modRecoilProcBonus += baseRecoilProc * modById.Recoil.Val - baseRecoilProc;
			}
			else
			{
				modRecoilProcBonus += modById.Recoil.Val;
			}
			if (modById.Damage.Multiplication)
			{
				modDamageProcBonus += baseDamageProc * modById.Damage.Val - baseDamageProc;
			}
			else
			{
				modDamageProcBonus += modById.Damage.Val;
			}
			if (modById.Penetration.Multiplication)
			{
				modPierceProcBonus += basePierceProc * modById.Penetration.Val - basePierceProc;
			}
			else
			{
				modPierceProcBonus += modById.Penetration.Val;
			}
			if (modById.Mobility.Multiplication)
			{
				modMobilityProcBonus += baseMobilityProc * modById.Mobility.Val - baseMobilityProc;
			}
			else
			{
				modMobilityProcBonus += modById.Mobility.Val;
			}
			if (modById.EffectiveDistance.Multiplication)
			{
				num += modById.EffectiveDistance.PercentVal;
			}
			if (modById.HearDistance.Multiplication)
			{
				num2 -= modById.HearDistance.PercentVal;
			}
			if (modById.ShotGrouping.Val > 0f)
			{
				ShotGroupingProc += modById.ShotGrouping.Val - 1f;
			}
		}
		damageReduceDistanceMin *= 1f + num / 100f;
		damageReduceDistanceMax *= 1f + num / 100f;
		hearRadius *= 1f + num2 / 100f;
	}

	internal void ApplayWtaskModsEffect()
	{
		if (Utility.IsModableWeapon(type))
		{
			return;
		}
		modAccuracyProcBonus = 0f;
		modRecoilProcBonus = 0f;
		modDamageProcBonus = 0f;
		modPierceProcBonus = 0f;
		modMobilityProcBonus = 0f;
		if (IsMod)
		{
			if (modHasOptic)
			{
				modAccuracyProcBonus += 7f;
				modMobilityProcBonus += -6f;
				modRecoilProcBonus += -4f;
			}
			if (modHasLTP)
			{
				modAccuracyProcBonus += 4f;
				modMobilityProcBonus += -2f;
				modRecoilProcBonus += -3f;
			}
			if (modHasKolimator)
			{
				modAccuracyProcBonus += 5f;
				modMobilityProcBonus += -4f;
				modRecoilProcBonus += -3f;
			}
			if (modHasSS && !hasSS)
			{
				modDamageProcBonus += 0f - baseDamageProc * 0.15f;
				modMobilityProcBonus += -3f;
				modRecoilProcBonus += -2f;
			}
		}
	}

	internal void SetUiModsEffects()
	{
		if (!Utility.IsModableWeapon(type))
		{
			UiModAccuracy = 0f;
			UiModDamage = 0f;
			UiModMobility = 0f;
			UiModPenetration = 0f;
			UiModRecoil = 0f;
			if (modHasOptic)
			{
				UiModAccuracy += 7f;
				UiModMobility += -6f;
				UiModRecoil += -4f;
			}
			if (modHasLTP)
			{
				UiModAccuracy += 4f;
				UiModMobility += -2f;
				UiModRecoil += -3f;
			}
			if (modHasKolimator)
			{
				UiModAccuracy += 5f;
				UiModMobility += -4f;
				UiModRecoil += -3f;
			}
			if (modHasSS && !hasSS)
			{
				UiModDamage += 0f - baseDamageProc * 0.15f;
				UiModMobility += -3f;
				UiModRecoil += -2f;
			}
		}
	}

	internal void Copy(BaseWeapon copy)
	{
		LOD = copy.LOD;
		weaponPrefab = copy.weaponPrefab;
		markTexture = copy.markTexture;
		FireAnimations = copy.FireAnimations;
		FireAimAnimations = copy.FireAimAnimations;
		shellName = copy.shellName;
		muzzleFlashName = copy.muzzleFlashName;
		silencedMuzzleFlashName = copy.silencedMuzzleFlashName;
		boltReloadSounds = copy.boltReloadSounds;
		reloadSounds = copy.reloadSounds;
		reloadTimes = copy.reloadTimes;
		reloadBools = copy.reloadBools;
		fireSounds = copy.fireSounds;
		secondSoundScheme = copy.secondSoundScheme;
		singleTime = copy.singleTime;
		loopFire = copy.loopFire;
		tailFire = copy.tailFire;
		modFireSounds = copy.modFireSounds;
		modSecondSoundScheme = copy.modSecondSoundScheme;
		modSingleTime = copy.modSingleTime;
		modLoopFire = copy.modLoopFire;
		modTailFire = copy.modTailFire;
		equipTime = copy.equipTime;
		equip = copy.equip;
		correct = copy.correct;
		rootPositionCorrect = copy.rootPositionCorrect;
		rootRotationCorrect = copy.rootRotationCorrect;
		correctAlways = copy.correctAlways;
		isModable = copy.isModable;
	}

	internal virtual void Init(BaseNetPlayer player, int index)
	{
		this.player = player;
		G.Init(this);
		try
		{
			LoadTable(Globals.I.weapons[index]);
		}
		catch (Exception e)
		{
			Console.print("BaseWeapon error, index=" + index, Color.red);
			Console.exception(e);
			if (this is ClientWeapon)
			{
				LoadTable(Globals.I.weapons[0]);
			}
		}
	}

	internal virtual void AfterInit(float repair_info)
	{
		state.clips = magSize;
		state.bagSize = bagSize;
		state.singleShot = !auto;
		accuracyFade.Start();
		state.repair_info = repair_info;
	}

	internal virtual void Tick(float dt)
	{
		if (accuracyHitFade > 1f)
		{
			accuracyHitFade -= accuracyFader * dt / 2f;
		}
		else
		{
			accuracyHitFade = 1f;
		}
		if (accuracyFade.Elapsed > 0.15f)
		{
			currentAccuracy -= accuracyFader * dt;
			if (currentAccuracy < minAccuracy)
			{
				currentAccuracy = minAccuracy;
			}
			stab_now.Stop();
		}
		G.Tick(dt);
		state.G.Clone(G.state);
	}

	internal virtual void CallLateUpdate()
	{
	}

	internal virtual void Recover()
	{
		G.state.Clone(state.G);
	}

	internal FireType Fire()
	{
		if (AlwaysGroup)
		{
			return FireType.nofire;
		}
		if (Damaged)
		{
			return FireType.nofire;
		}
		G.CancelInvoke("PostFire");
		float num;
		if (isBolt && !state.needReload && player.Ammo.IsAim)
		{
			num = 0.1f;
		}
		else if (UseShotGunReload)
		{
			num = 2f;
		}
		else
		{
			num = ((!isBolt || !isModable || player.Ammo.IsAim) ? 1f : 1.6f);
		}
		G.Invoke("PostFire", fireDelay * num);
		BrokenGunFire();
		OnFire();
		if (isBolt && state.needReload)
		{
			return BoltReload();
		}
		state.clips--;
		if (duplet && state.clips > 0)
		{
			state.clips--;
		}
		if (IsAbakan && state.clips > 0 && (AbakanFirstShot || state.singleShot))
		{
			state.clips--;
		}
		if (first100Accuracy && first100Accuracy_now == First100Accuracy.none)
		{
			first100Accuracy_now = First100Accuracy.ready;
		}
		return FireType.fire;
	}

	private FireType BoltReload()
	{
		if (player.Ammo.IsAim)
		{
			return FireType.reload;
		}
		state.needReload = !state.needReload;
		return FireType.reload;
	}

	private void BrokenGunFire()
	{
		if (!isUndestructable)
		{
			state.repair_info += repair_coef / (float)CVars.g_shotsToDamageWeapon * CVars.g_DamageWeaponReducer;
			if (state.repair_info >= (float)durability)
			{
				state.repair_info = durability;
				OnBrakeFire();
			}
		}
		if (weaponNature == WeaponNature.shotgun && state.clips >= 2 && duplet && !isUndestructable)
		{
			state.repair_info += 1f / (float)CVars.g_shotsToDamageWeapon;
			if (!(state.repair_info <= (float)durability))
			{
				state.repair_info = durability;
				OnBrakeFire();
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected void PostFire()
	{
		if (IsAbakan && (AbakanFirstShot || state.singleShot) && state.clips > 1)
		{
			AdditionalMuzzleFlash();
		}
		if (isBolt && player.Ammo.IsAim)
		{
			state.needReload = !state.needReload;
		}
	}

	internal bool Reload()
	{
		if (AlwaysGroup)
		{
			return false;
		}
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		if (Damaged)
		{
			return false;
		}
		OnReload();
		G.Invoke("PostReload", ReloadTime);
		state.needReload = false;
		return true;
	}

	internal bool ServerReload()
	{
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		if (Damaged)
		{
			return false;
		}
		OnReload();
		G.Invoke("PostReload", ReloadTime);
		state.needReload = false;
		return true;
	}

	[Obfuscation(Exclude = true)]
	protected void PostReload()
	{
		if (DoubleMagazine)
		{
			FirstReload = !FirstReload;
		}
		if (magSize - state.clips >= state.bagSize)
		{
			state.clips += state.bagSize;
			state.bagSize = 0;
		}
		else
		{
			if (Peer.HardcoreMode)
			{
				state.bagSize -= magSize;
			}
			else
			{
				state.bagSize -= magSize - state.clips;
			}
			if (state.bagSize < 0)
			{
				state.bagSize = 0;
			}
			if (state.bagSize < magSize)
			{
				state.clips = state.bagSize;
			}
			state.clips = magSize;
		}
		if (first100Accuracy && first100Accuracy_now == First100Accuracy.need_reload)
		{
			first100Accuracy_now = First100Accuracy.none;
		}
	}

	internal void CancelPostReload()
	{
		G.CancelInvoke("PostReload");
	}

	internal bool PompovikReload()
	{
		if (AlwaysGroup)
		{
			return false;
		}
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		if (Damaged)
		{
			return false;
		}
		OnPompovikReloadStart();
		return true;
	}

	internal bool ReloadStart()
	{
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		state.bagSize--;
		state.clips++;
		OnReloadStart();
		return true;
	}

	internal bool CanInsertClip(float time)
	{
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		OnCanInsertClip(time);
		state.needReload = false;
		return true;
	}

	internal bool InsertClip()
	{
		if (state.clips == magSize)
		{
			return false;
		}
		if (state.bagSize == 0)
		{
			return false;
		}
		state.bagSize--;
		state.clips++;
		OnInsertClipSound();
		return true;
	}

	internal bool ReloadEnd()
	{
		OnReloadEnd();
		return true;
	}

	internal void AddAccuracy()
	{
		if (first100Accuracy && first100Accuracy_now == First100Accuracy.ready)
		{
			first100Accuracy_now = First100Accuracy.need_reload;
		}
		if (stab_now.Elapsed > 0f)
		{
			currentAccuracy -= recoilAdder(player.Ammo.IsAim, player.Controller.isSeat, player.Controller.isWalk) * player.Ammo.AccuracyMult / 6f;
			float num = (0f - minAccuracy) * (float)((!player.Ammo.IsAim) ? 7 : 2);
			if (currentAccuracy < num)
			{
				currentAccuracy = num;
			}
		}
		else
		{
			if (!IsAbakan || !AbakanFirstShot)
			{
				currentAccuracy += recoilAdder(player.Ammo.IsAim, player.Controller.isSeat, player.Controller.isWalk) * player.Ammo.AccuracyMult;
			}
			if (stab && currentAccuracy > maxAccuracy / 1.5f)
			{
				stab_now.Start();
			}
			if (currentAccuracy > maxAccuracy)
			{
				currentAccuracy = maxAccuracy;
			}
		}
		accuracyFade.Start();
	}

	internal virtual void AdvanceSound()
	{
	}

	[Obfuscation(Exclude = true)]
	internal virtual void StopFireLoopSound()
	{
	}

	[Obfuscation(Exclude = true)]
	internal virtual void ReloadSound()
	{
	}

	internal virtual void PlayAfterIdleAim()
	{
	}

	internal virtual void PlayAfterAimIdle()
	{
	}

	internal virtual void PlayIdleAim()
	{
	}

	internal virtual void PlayAimIdle()
	{
	}

	internal virtual void PlayIdleOut()
	{
	}

	internal virtual void PlayOutIdle()
	{
	}

	internal virtual void PlayIdle()
	{
	}

	internal virtual void Cancel()
	{
		G.CancelInvoke();
	}

	protected virtual void OnBrakeFire()
	{
	}

	protected virtual void OnFire()
	{
	}

	protected virtual void OnReload()
	{
	}

	protected virtual void OnPompovikReloadStart()
	{
	}

	protected virtual void OnReloadStart()
	{
	}

	protected virtual void OnCanInsertClip(float time)
	{
	}

	protected virtual void OnInsertClipSound()
	{
	}

	protected virtual void OnReloadEnd()
	{
	}

	protected virtual void AdditionalMuzzleFlash()
	{
	}

	private MasteringMod GetMod(ModType modType)
	{
		if (modType == ModType.camo)
		{
			return null;
		}
		MasteringMod result = null;
		Dictionary<ModType, int> dictionary;
		if (!LOD)
		{
			if (MasteringSuitsInfo.Instance.Suits == null)
			{
				return null;
			}
			Suit suit = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex];
			dictionary = suit.CurrentWeaponsMods[(int)type].Mods;
			if (suit.CurrentWeaponsMods[(int)type].TemporaryMods != null)
			{
				dictionary = suit.CurrentWeaponsMods[(int)type].TemporaryMods;
			}
		}
		else
		{
			dictionary = Utility.StringToMods(state.Mods);
		}
		switch (modType)
		{
		case ModType.optic:
			result = ((!dictionary.ContainsKey(ModType.optic)) ? null : ModsStorage.Instance().GetModById(dictionary[ModType.optic]));
			break;
		case ModType.silencer:
			result = ((!dictionary.ContainsKey(ModType.silencer)) ? null : ModsStorage.Instance().GetModById(dictionary[ModType.silencer]));
			break;
		case ModType.tactical:
			result = ((!dictionary.ContainsKey(ModType.tactical)) ? null : ModsStorage.Instance().GetModById(dictionary[ModType.tactical]));
			break;
		case ModType.ammo:
			result = ((!dictionary.ContainsKey(ModType.ammo)) ? null : ModsStorage.Instance().GetModById(dictionary[ModType.ammo]));
			break;
		}
		return result;
	}
}
