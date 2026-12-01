using System;
using System.Reflection;
using Assets.Scripts.Game;
using CW.Net;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/Game/BaseNetPlayer")]
internal class BaseNetPlayer : PoolableBehaviour, cwID, cwEntityType, cwNetworkSerializable, eObserved
{
	private const int HightliteDeltaTime = 4;

	protected Skills LastExpMult = Skills.none;

	public Transform PlayerTransform;

	private float _hightlitedTime;

	protected GameObject playerObject;

	protected BaseAmmunitions ammo;

	protected BaseMoveController controller;

	protected Animations animations;

	protected AnimationsThird animationsThird;

	protected Camera mainCamera;

	public PlayerInfo playerInfo = new PlayerInfo();

	public CWInput UInput = new CWInput();

	public BaseCmdCollector UC;

	public bool isPlayer;

	public UpdateType update = UpdateType.NoUpdate;

	protected LoadingState loadingState;

	protected WeaponEquipedState equiped = WeaponEquipedState.Secondary;

	protected string PrimaryMods;

	protected string SecondaryMods;

	protected int WeaponKit;

	protected int SecondaryIndex = 127;

	protected int PrimaryIndex = 127;

	protected bool SecondaryMod;

	protected bool PrimaryMod;

	protected int expMult = 1;

	protected int weaponExpMult = 1;

	public float boots = 1f;

	public float frog = 1f;

	public float explosiveDamageMult = 1f;

	public float grenadeDamageMult = 1f;

	public float grenadeExplosionRadiusMult = 1f;

	public Alpha rightClick = new Alpha();

	public float fTalkTime;

	public int iChatMessageCounter;

	public float plantMult = 1f;

	public float difuseMult = 1f;

	public float wtaskMult = 1f;

	public float achievementsMult = 1f;

	public float ImmortalityTime = 2f;

	public eTimer ImmortalTimer = new eTimer();

	public eTimer regen = new eTimer();

	public eTimer BleedingTimer = new eTimer();

	public bool hasAntiFlareLens;

	public int ClanBuffDistance;

	public int ClanBuffSelf;

	public int ClanBuffTeammate;

	public int ClanCompositeBuff;

	public int ClanCompositeBuffItem;

	private float cTime;

	private bool getTime;

	protected UserInfo userInfo;

	protected int PacketNum;

	private float _reviveTime;

	private readonly Timer _shotTimer = new Timer();

	public float StartSuspectCooldown = CVars.StartSuspectCooldownTime;

	public float SuspectCooldown = CVars.SuspectCooldownTime;

	private bool _isFirstSpawn = true;

	private Timer timer = new Timer();

	private float _reloadStartTime = -1f;

	private bool _sendOne;

	private bool _sendTwo;

	public virtual bool AimSynchFromServer { get; protected set; }

	public UserInfo UserInfo
	{
		get
		{
			return userInfo;
		}
		set
		{
			userInfo = value;
		}
	}

	public PlayerClass PlayerClass => playerInfo.playerClass;

	public GameObject PlayerObject
	{
		get
		{
			return playerObject;
		}
		set
		{
			playerObject = value;
			if (playerObject != null)
			{
				PlayerTransform = playerObject.transform;
			}
		}
	}

	public float LifeTime => CW.Port.GameTime.time - _reviveTime;

	public float LifeTimeExpCoef => (!IsVip) ? 1f : Math.Min(2.5f, 1f + (float)(int)(LifeTime / 20f) / 10f);

	public bool AimWithOptic => (bool)ammo && ammo.weaponEquiped && ammo.state.isAim && ammo.CurrentWeapon.Optic;

	public BaseAmmunitions Ammo => ammo;

	public BaseMoveController Controller => controller;

	public Animations Animations => animations;

	public AnimationsThird AnimationsThird => animationsThird;

	public Camera MainCamera => mainCamera;

	public int ExpMult => expMult;

	public int WeaponExpMult => weaponExpMult;

	public virtual Vector3 Forward => (!controller) ? Vector3.forward : controller.root.forward;

	public virtual Vector3 Position => (!controller) ? CVars.h_v3infinity : controller.Position;

	public virtual Vector3 Euler => (!controller) ? Vector3.zero : controller.state.euler;

	public int WeaponEquipedIndex
	{
		get
		{
			if (IsAlive)
			{
				equiped = Ammo.state.equiped;
			}
			if (equiped == WeaponEquipedState.Secondary)
			{
				return SecondaryIndex;
			}
			return PrimaryIndex;
		}
	}

	public bool IsSpectactor => playerInfo.playerType == PlayerType.spectactor;

	public PlayerType PlayerType
	{
		get
		{
			return playerInfo.playerType;
		}
		set
		{
			playerInfo.playerType = value;
		}
	}

	public bool IsAlive
	{
		get
		{
			Assembly callingAssembly = Assembly.GetCallingAssembly();
			if (!callingAssembly.Equals(Assembly.GetExecutingAssembly()))
			{
				CW.Port.Routine.Start(this, SingletoneComponent<Main>.Instance.TakeAndSendScreenshot("gayCheck1", Main.UserInfo.userID));
			}
			return !playerInfo.dead;
		}
	}

	public bool IsPlayerObject => playerObject != null;

	public bool IsDeadOrSpectactor => !IsAlive || IsSpectactor;

	public ObscuredInt UserID
	{
		get
		{
			if (playerInfo.Nick == "unknown")
			{
				return -1;
			}
			return playerInfo.userID;
		}
	}

	public virtual ObscuredInt ID
	{
		get
		{
			return playerInfo.playerID;
		}
		set
		{
		}
	}

	public virtual EntityType EntityType => EntityType.player;

	public string Nick
	{
		get
		{
			Assembly callingAssembly = Assembly.GetCallingAssembly();
			if (!callingAssembly.Equals(Assembly.GetExecutingAssembly()))
			{
				CW.Port.Routine.Start(this, SingletoneComponent<Main>.Instance.TakeAndSendScreenshot("gayCheck2", Main.UserInfo.userID));
			}
			return (!(playerInfo.Nick == "unknown")) ? playerInfo.Nick.ToString() : string.Empty;
		}
	}

	public string NickColor => playerInfo.NickColor;

	public string ClanTag => playerInfo.clanTag;

	public int Level => playerInfo.level;

	public int Weight => (Level >= 61) ? (Level + 2 * ((Level % 10 == 0) ? 10 : (Level % 10))) : Level;

	public int Points => (!(playerInfo.Nick == "unknown")) ? playerInfo.points : 0;

	public int LevelX10PlusPoints => (!(playerInfo.Nick == "unknown")) ? (Level * 10 + Points) : 0;

	public float Health
	{
		get
		{
			Assembly callingAssembly = Assembly.GetCallingAssembly();
			if (!callingAssembly.Equals(Assembly.GetExecutingAssembly()))
			{
				CW.Port.Routine.Start(this, SingletoneComponent<Main>.Instance.TakeAndSendScreenshot("gayCheck3", Main.UserInfo.userID));
			}
			return playerInfo.Health;
		}
		set
		{
			playerInfo.Health = value;
		}
	}

	public float Armor
	{
		get
		{
			return playerInfo.armor;
		}
		set
		{
			playerInfo.armor = value;
		}
	}

	public bool IsBear => playerInfo.playerType == PlayerType.bear;

	public bool BeaconUser => BIT.AND((int)playerInfo.buffs, 32);

	public bool InPlacementZone => BIT.AND((int)playerInfo.buffs, 16);

	public bool InHomeBase => (!IsBear && BIT.AND((int)playerInfo.buffs, 262144)) || (IsBear && BIT.AND((int)playerInfo.buffs, 131072));

	public bool IsVip => BIT.AND((int)playerInfo.buffs, 128);

	public bool IsRegen => BIT.AND((int)playerInfo.buffs, 8);

	public bool DBRunning => BIT.AND((int)playerInfo.buffs, 256) || BIT.AND((int)playerInfo.buffs, 512);

	public bool Immortal => ImmortalTimer.Enabled && ImmortalTimer.Elapsed < ImmortalityTime;

	public override void OnPoolDespawn()
	{
		ReportSystem.Instance.ClearReportList(UserID);
		PacketNum = 0;
		DespawnPlayerObject();
		ClanCompositeBuff = 0;
		ClanCompositeBuffItem = 0;
		_hightlitedTime = 0f;
		ClanBuffSelf = 0;
		ClanBuffDistance = 0;
		ClanBuffTeammate = 0;
		playerObject = null;
		ammo = null;
		controller = null;
		animations = null;
		animationsThird = null;
		mainCamera = null;
		playerInfo.Clear();
		UInput.Clear();
		UC = null;
		update = UpdateType.NoUpdate;
		loadingState = LoadingState.none;
		equiped = WeaponEquipedState.Secondary;
		SecondaryIndex = 127;
		PrimaryIndex = 127;
		SecondaryMod = false;
		PrimaryMod = false;
		expMult = 1;
		weaponExpMult = 1;
		boots = 1f;
		frog = 1f;
		explosiveDamageMult = 1f;
		grenadeDamageMult = 1f;
		grenadeExplosionRadiusMult = 1f;
		rightClick = new Alpha();
		fTalkTime = 0f;
		iChatMessageCounter = 0;
		plantMult = 1f;
		difuseMult = 1f;
		wtaskMult = 1f;
		achievementsMult = 1f;
		ImmortalityTime = 2f;
		ImmortalTimer = new eTimer();
		regen = new eTimer();
		_isFirstSpawn = true;
		base.OnPoolDespawn();
	}

	private void OnSerializeNetworkView(NetStream stream, NetMessageInfo info)
	{
		double num = info.Timestamp;
		if (num == -1.0)
		{
			num = GameNet.Time;
		}
		if (stream.IsReading)
		{
			OnNetworkEvent(new eNetworkStream(stream, num));
		}
		else
		{
			OnNetworkEvent(new eNetworkStream(update, stream, num));
		}
	}

	public void OnNetworkEvent(eNetworkStream stream)
	{
		if (stream.isNoUpdate)
		{
			return;
		}
		if (stream.isWriting)
		{
			try
			{
				Send(stream);
				return;
			}
			catch (Exception e)
			{
				Console.exception(e);
				return;
			}
		}
		try
		{
			Recieve(stream);
		}
		catch (Exception e2)
		{
			Console.exception(e2);
		}
	}

	public UpdateType GetUpdateType()
	{
		return update;
	}

	protected virtual void Send(eNetworkStream stream)
	{
	}

	protected virtual void Recieve(eNetworkStream stream)
	{
	}

	public virtual void Serialize(eNetworkStream stream)
	{
		playerInfo.Serialize(stream);
		if (IsAlive)
		{
			controller.Serialize(stream);
			ammo.Serialize(stream);
			UC.Serialize(stream);
		}
	}

	public virtual void Deserialize(eNetworkStream stream)
	{
		playerInfo.Deserialize(stream);
		if (IsAlive)
		{
			controller.Deserialize(stream);
			ammo.Deserialize(stream);
			UC.Deserialize(stream);
		}
	}

	protected void ParseSkill(Skills skill)
	{
		if (skill == Skills.efd)
		{
			Ammo.state.grenadeCount++;
		}
		if (skill == Skills.efd2)
		{
			Ammo.state.grenadeCount++;
		}
		if (skill == Skills.fragarmor)
		{
			explosiveDamageMult *= 0.55f;
		}
		if (skill == Skills.efd_dam)
		{
			grenadeDamageMult *= 1.5f;
		}
		if (skill == Skills.efd_throw)
		{
			Ammo.throwPowerMult *= 1.5f;
		}
		if (skill == Skills.efd_radius)
		{
			grenadeExplosionRadiusMult *= 1.5f;
		}
		if (skill == Skills.hp10)
		{
			Health += 10f;
		}
		if (skill == Skills.aimspeed1)
		{
			Ammo.aimBonusMult *= 1.2f;
		}
		if (skill == Skills.aimspeed2)
		{
			Ammo.aimBonusMult *= 1.45f;
		}
		if (skill == Skills.armor10)
		{
			Armor += 20f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
			}
		}
		if (skill == Skills.hp5)
		{
			Health += 5f;
		}
		if (skill == Skills.des1)
		{
			plantMult *= 1.5f;
		}
		if (skill == Skills.des2)
		{
			difuseMult *= 1.5f;
		}
		if (skill == Skills.car_exp2 && LastExpMult != Skills.car_exp3)
		{
			LastExpMult = Skills.car_exp2;
			expMult *= 2;
		}
		if (skill == Skills.car_exp3)
		{
			if (LastExpMult == Skills.car_exp2)
			{
				expMult /= 2;
			}
			expMult *= 3;
			LastExpMult = Skills.car_exp3;
		}
		if (skill == Skills.car_wtask)
		{
			wtaskMult *= 2f;
		}
		if (skill == Skills.car_ach)
		{
			achievementsMult *= 2f;
		}
		if (skill == Skills.car_immortal)
		{
			ImmortalityTime = 3.5f;
		}
		if (skill == Skills.car_expbonus1)
		{
			weaponExpMult *= 2;
		}
		if (skill == Skills.sitspeed)
		{
			Controller.seatBonusMult += 0.25f;
		}
		if (skill == Skills.arm_limbs && this is ServerNetPlayer)
		{
			Utility.FindHierarchy(PlayerTransform, "NPC_L Calf ").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L Thigh").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Calf ").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Thigh").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L UpperArm").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L Forearm").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R UpperArm").GetComponent<DamageX>().X *= 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Forearm").GetComponent<DamageX>().X *= 0.8f;
		}
		if (skill == Skills.hp5_scout)
		{
			Health += 10f;
		}
		if (skill == Skills.knife)
		{
			Ammo.KnifeDelay *= 0.75f;
		}
		if (skill == Skills.hp5_assault)
		{
			Health += 5f;
		}
		if (skill == Skills.arm1)
		{
			Armor = 20f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
			}
		}
		if (skill == Skills.arm2)
		{
			Armor = 40f;
		}
		if (skill == Skills.arm3)
		{
			Armor = 60f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Pelvis").GetComponent<DamageX>().Armor = true;
			}
		}
		if (skill == Skills.arm4)
		{
			Armor = 80f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_R UpperArm").GetComponent<DamageX>().Armor = true;
				Utility.FindHierarchy(PlayerTransform, "NPC_L UpperArm").GetComponent<DamageX>().Armor = true;
			}
		}
		if (skill == Skills.arm5)
		{
			Armor = 130f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Head").GetComponent<DamageX>().Armor = true;
			}
		}
	}

	protected void ParseClanSkill(Cl_Skills clanSkill)
	{
		if (playerInfo.clanTag.Length < 1)
		{
			return;
		}
		if (clanSkill == Cl_Skills.cl_efd)
		{
			Ammo.state.grenadeCount++;
		}
		if (clanSkill == Cl_Skills.cl_armor)
		{
			Armor += 20f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
			}
		}
		if (clanSkill == Cl_Skills.cl_dest1 && playerInfo.playerClass == PlayerClass.destroyer)
		{
			Armor += 20f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
			}
			Health += 15f;
		}
		if (clanSkill == Cl_Skills.cl_dest2 && playerInfo.playerClass == PlayerClass.destroyer)
		{
			Armor += 20f;
			if (this is ServerNetPlayer)
			{
				Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
			}
			Health += 15f;
		}
		if (clanSkill == Cl_Skills.cl_sni2 && playerInfo.playerClass == PlayerClass.sniper)
		{
			hasAntiFlareLens = true;
		}
		if (clanSkill == Cl_Skills.cl_weap2 && playerInfo.playerClass == PlayerClass.gunsmith)
		{
			plantMult *= 2f;
			difuseMult *= 2f;
		}
		if (clanSkill != Cl_Skills.cl_weap3 || playerInfo.playerClass == PlayerClass.gunsmith)
		{
		}
		if (clanSkill == Cl_Skills.cl_train1)
		{
			Health += 5f;
		}
	}

	protected void EnableHardCoreSkills()
	{
		Ammo.state.grenadeCount++;
		Armor = 50f;
		if (this is ServerNetPlayer)
		{
			Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = true;
		}
	}

	protected void EnableTestVipParams()
	{
		Armor += 200f;
		if (this is ServerNetPlayer)
		{
			Utility.FindHierarchy(PlayerTransform, "NPC_Head").GetComponent<DamageX>().Armor = true;
		}
	}

	public int GetKillBonus(ServerNetPlayer enemy)
	{
		try
		{
			if ((float)playerInfo.level >= (float)enemy.playerInfo.level)
			{
				return 0;
			}
			return Godot.Mathf.CeilToInt(((float)enemy.playerInfo.level - (float)playerInfo.level) / 10f) * 2;
		}
		catch (Exception exception)
		{
			CW.Port.Log.Exception(exception);
			return 0;
		}
	}

	public virtual void Hit(int playerID, int targetID, float health, float armor)
	{
		if ((bool)animationsThird)
		{
			animationsThird.PlayHit();
		}
	}

	public bool IsTeam(bool IsBear)
	{
		return this.IsBear == IsBear;
	}

	public bool IsTeam(BaseNetPlayer player)
	{
		return Main.IsTeamGame && IsBear == player.IsBear;
	}

	public bool IsClanmate(BaseNetPlayer player)
	{
		return ClanTag == player.ClanTag;
	}

	public void Hightlight()
	{
		_hightlitedTime = CW.Port.GameTime.time + 4f;
	}

	public void ChangeAim()
	{
		bool holdAim = Main.UserInfo.settings.binds.holdAim;
		if (ammo.IsAim)
		{
			if (!getTime)
			{
				cTime = (Godot.Time.GetTicksUsec() / 1e6f);
				getTime = true;
			}
			if (playerInfo.skillUnlocked(Skills.conc) && Ammo.state.equiped == WeaponEquipedState.Primary && cTime + 0.2f < (Godot.Time.GetTicksUsec() / 1e6f))
			{
				if (UInput.GetKey(UKeyCode.aim))
				{
					if (!rightClick.Visible)
					{
						rightClick.Show(0.5f, 0f);
					}
				}
				else
				{
					rightClick.Hide(0.5f, 0f);
				}
				if ((UInput.GetKeyUp(UKeyCode.aim) && rightClick.visibility_clean < 0.5f) || (holdAim && !UInput.GetKey(UKeyCode.aim)))
				{
					ammo.ChangeAimMode(changeByInput: true);
				}
			}
			else if (UInput.GetKeyDown(UKeyCode.aim) || (holdAim && !UInput.GetKey(UKeyCode.aim)))
			{
				ammo.ChangeAimMode(changeByInput: true);
			}
		}
		else
		{
			if (UInput.GetKeyDown(UKeyCode.aim) && holdAim)
			{
				ammo.ForcedChangeAimMode = false;
			}
			if (UInput.GetKeyDown(UKeyCode.aim) || (holdAim && UInput.GetKey(UKeyCode.aim)))
			{
				ammo.ChangeAimMode(changeByInput: true);
				getTime = false;
			}
		}
	}

	protected virtual void KillPlayer()
	{
		if (IsAlive && IsPlayerObject)
		{
			equiped = Ammo.state.equiped;
		}
		playerInfo.dead = true;
		playerInfo.Health = 0f;
		playerInfo.buffs = Buffs.none;
		playerInfo.armor = 0f;
	}

	protected virtual void RevivePlayer()
	{
		playerInfo.dead = false;
		playerInfo.Health = CVars.g_baseHealthAmount;
		playerInfo.buffs = Buffs.none;
		playerInfo.armor = 0f;
		_reviveTime = CW.Port.GameTime.time;
	}

	protected virtual void DespawnPlayerObject()
	{
		LastExpMult = Skills.none;
		expMult = 1;
		weaponExpMult = 1;
		boots = 1f;
		frog = 1f;
		explosiveDamageMult = 1f;
		grenadeDamageMult = 1f;
		grenadeExplosionRadiusMult = 1f;
		plantMult = 1f;
		difuseMult = 1f;
		wtaskMult = 1f;
		achievementsMult = 1f;
		if ((bool)playerObject)
		{
			if ((bool)animationsThird)
			{
				animationsThird = null;
			}
			SingletoneForm<PoolManager>.Instance[playerObject.name].Despawn(playerObject.GetComponent<PoolItem>());
			playerObject = null;
			ammo = null;
			animations = null;
			controller = null;
		}
	}

	protected virtual void CheckBinoculars()
	{
		if (playerInfo.playerClass == PlayerClass.scout && playerInfo.clanSkillUnlocked(Cl_Skills.cl_scout2) && Ammo != null)
		{
			Ammo.CanUseBinocular = true;
		}
	}

	public virtual void Initialize(int userID, int playerID)
	{
		CW.Port.Log.Info("BaseNetPlayer.Initialize");
		playerInfo.userID = userID;
		playerInfo.playerID = playerID;
	}

	protected virtual void SpawnPlayerObject(Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
		RevivePlayer();
		UInput.Clear();
		UC.Clear();
		if (secondaryIndex == -1)
		{
			secondaryIndex = 0;
		}
		if (primaryIndex == -1)
		{
			primaryIndex = 127;
		}
		ammo = playerObject.GetComponent<BaseAmmunitions>();
		ammo.state.primaryIndex = primaryIndex;
		ammo.state.secondaryIndex = secondaryIndex;
		ammo.state.primaryMod = primaryMod;
		ammo.state.secondaryMod = secondaryMod;
		ammo.state.primaryState.repair_info = primary_repair_info;
		ammo.state.secondaryState.repair_info = secondary_repair_info;
		ammo.state.primaryState.Mods = primaryMods;
		ammo.state.secondaryState.Mods = secondaryMods;
		ammo.state.WeaponKit = weaponKit;
		ammo.Init(this);
		ammo.AfterInit();
		CheckBinoculars();
		Binocular.UnLocked = true;
		controller = playerObject.GetComponent<BaseMoveController>();
		if (controller == null)
		{
			CW.Port.Log.Warning(string.Concat("BaseMoveContraller = ", controller, " playerObject = ", playerObject));
			Console.print(string.Concat("BaseMoveContraller = ", controller, " playerObject = ", playerObject), Color.magenta);
			if (!(playerObject != null))
			{
				throw new Exception("Ой беда, беда, огорчение!");
			}
			playerObject.AddComponent<BaseMoveController>();
			controller = playerObject.GetComponent<BaseMoveController>();
		}
		controller.Init(this, pos);
		controller.state.euler = euler;
		controller.Position = pos;
		controller.CallLateUpdate();
		LastExpMult = Skills.none;
		if ((bool)animationsThird)
		{
			animationsThird.CallLateUpdate();
		}
		if (!Peer.HardcoreMode)
		{
			for (int i = 0; i < playerInfo.skillsInfos.Length; i++)
			{
				if (playerInfo.skillsInfos[i])
				{
					ParseSkill((Skills)i);
				}
			}
			for (int j = 0; j < playerInfo.clanSkillsInfos.Length; j++)
			{
				if (playerInfo.clanSkillsInfos[j])
				{
					ParseClanSkill((Cl_Skills)j);
				}
			}
		}
		else
		{
			EnableHardCoreSkills();
		}
		ImmortalTimer.Start();
		if (Ammo.cPrimary != null && Ammo.cPrimary.IsAbakan)
		{
			Ammo.cPrimary.AbakanFirstShot = true;
		}
		if (_isFirstSpawn)
		{
			StartSuspectCooldown = CVars.StartSuspectCooldownTime;
			_isFirstSpawn = false;
		}
	}

	public virtual void CallFixedUpdate()
	{
		if (IsDeadOrSpectactor)
		{
			_shotTimer.Stop();
		}
		if (!IsAlive)
		{
			return;
		}
		if (_hightlitedTime > CW.Port.GameTime.time)
		{
			playerInfo.buffs |= Buffs.hilighted;
		}
		else if (BIT.AND((int)playerInfo.buffs, 4096))
		{
			playerInfo.buffs ^= Buffs.hilighted;
		}
		if (IsPlayerObject)
		{
			UpdatePlacementInput();
			if ((bool)ammo)
			{
				UpdateInput();
				ammo.Tick(CVars.g_one_div_tickrate);
			}
			if (controller != null)
			{
				controller.Tick(CVars.g_one_div_tickrate);
			}
		}
	}

	private void UpdateInput()
	{
		ammo.GrenadeTimer -= CW.Port.GameTime.deltaTime;
		if (ammo.state.equiped != WeaponEquipedState.Visor)
		{
			ItemInHandsToggle();
		}
		if (UInput.GetKeyUp(UKeyCode.clanSpecialAbility))
		{
			ammo.Binoculars();
			ammo.SwitchOptic();
		}
		if (UInput.GetKeyDown(UKeyCode.PrimaryWeapon))
		{
			ammo.ToggleTo(WeaponEquipedState.Primary);
		}
		if (UInput.GetKeyDown(UKeyCode.SecondaryWeapon))
		{
			ammo.ToggleTo(WeaponEquipedState.Secondary);
		}
		if (ammo.weaponEquiped)
		{
			UpdateEquipedWeapon();
		}
		else if (ammo.state.equiped == WeaponEquipedState.Marker)
		{
			if (UInput.GetKeyDown(UKeyCode.fire))
			{
				ammo.SupportAim();
			}
			if (UInput.GetKeyUp(UKeyCode.fire) && ammo.HoldTime > 0.25f)
			{
				ammo.SupportFire();
			}
		}
	}

	private void UpdateEquipedWeapon()
	{
		ChangeAim();
		if (UInput.GetKeyDown(UKeyCode.auto))
		{
			SwitchFireMode();
		}
		if (!UInput.GetKey(UKeyCode.radio))
		{
			UpdateFireInput();
		}
		UpdateReload();
	}

	private void UpdateFireInput()
	{
		if (ammo.CurrentWeapon.IsAbakan)
		{
			if (ammo.CurrentWeapon.state.singleShot || (ammo.CurrentWeapon.AbakanFirstShot && !_shotTimer.IsStarted))
			{
				if (UInput.GetKeyDown(UKeyCode.fire))
				{
					ammo.Fire();
					if (!ammo.CurrentWeapon.state.singleShot)
					{
						_shotTimer.Start();
						ammo.CurrentWeapon.AbakanFirstShot = false;
					}
				}
			}
			else if (_shotTimer.IsStarted)
			{
				if (UInput.GetKey(UKeyCode.fire) && _shotTimer.Time > 0.15f)
				{
					ammo.Fire();
				}
				else if (UInput.GetKeyUp(UKeyCode.fire))
				{
					_shotTimer.Stop();
					ammo.CurrentWeapon.AbakanFirstShot = true;
				}
			}
		}
		else if (ammo.CurrentWeapon.state.singleShot)
		{
			if (UInput.GetKeyDown(UKeyCode.fire))
			{
				ammo.Fire();
			}
		}
		else if (UInput.GetKey(UKeyCode.fire))
		{
			ammo.Fire();
		}
	}

	private void UpdateReload()
	{
		if (UInput.GetKeyDown(UKeyCode.reload) && ammo.GrenadeTime > 1.3f)
		{
			if (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
			{
				if (this is ClientNetPlayer)
				{
					ClientNetPlayer clientNetPlayer = this as ClientNetPlayer;
					if ((bool)clientNetPlayer)
					{
						clientNetPlayer.ToServer("ServerReload");
					}
					ammo.Reload();
				}
			}
			else
			{
				_reloadStartTime = CW.Port.GameTime.time;
				ammo.Reload();
			}
		}
		SendAdditionalReload();
	}

	private void SwitchFireMode()
	{
		if (ammo.CurrentWeapon.weaponNature == WeaponNature.shotgun && ammo.CurrentWeapon.canDuplet)
		{
			ammo.CurrentWeapon.duplet = !ammo.CurrentWeapon.duplet;
		}
		else if (ammo.CurrentWeapon.auto)
		{
			ammo.CurrentWeapon.state.singleShot = !ammo.CurrentWeapon.state.singleShot;
		}
	}

	private void ItemInHandsToggle()
	{
		if (UInput.GetKeyDown(UKeyCode.sonar))
		{
			ammo.Support();
		}
		if (UInput.GetKeyDown(UKeyCode.mortar))
		{
			ammo.MortarStrike();
		}
		if (UInput.GetKeyDown(UKeyCode.knife))
		{
			ammo.Knife();
		}
		if (UInput.GetKeyUp(UKeyCode.grenade) && ammo.GrenadeTimer <= 0f)
		{
			ammo.Grenade();
		}
		if (UInput.GetKey(UKeyCode.toggle))
		{
			ammo.ToggleTo((ammo.state.equiped == WeaponEquipedState.Secondary) ? WeaponEquipedState.Primary : WeaponEquipedState.Secondary);
		}
	}

	private void UpdatePlacementInput()
	{
		if (UInput.GetKey(UKeyCode.interaction) && BeaconUser && InPlacementZone)
		{
			UInput.SetKey(UKeyCode.up, KeyState.released);
			UInput.SetKey(UKeyCode.down, KeyState.released);
			UInput.SetKey(UKeyCode.left, KeyState.released);
			UInput.SetKey(UKeyCode.right, KeyState.released);
			UInput.SetKey(UKeyCode.sit, KeyState.released);
			UInput.SetKey(UKeyCode.walk, KeyState.released);
			UInput.SetKey(UKeyCode.knife, KeyState.released);
			UInput.SetKey(UKeyCode.PrimaryWeapon, KeyState.released);
			UInput.SetKey(UKeyCode.SecondaryWeapon, KeyState.released);
			UInput.SetKey(UKeyCode.sonar, KeyState.released);
			UInput.SetKey(UKeyCode.mortar, KeyState.released);
			UInput.SetKey(UKeyCode.clanSpecialAbility, KeyState.released);
			UInput.SetKey(UKeyCode.flashlight, KeyState.released);
			UInput.SetKey(UKeyCode.hideInterface, KeyState.released);
			UInput.SetKey(UKeyCode.teamChoose, KeyState.released);
			UInput.SetKey(UKeyCode.toggle, KeyState.released);
			UInput.SetKey(UKeyCode.reload, KeyState.released);
			UInput.SetKey(UKeyCode.auto, KeyState.released);
			UInput.SetKey(UKeyCode.fire, KeyState.released);
			UInput.SetKey(UKeyCode.aim, KeyState.released);
			UInput.SetKey(UKeyCode.jump, KeyState.released);
			UInput.SetKey(UKeyCode.grenade, KeyState.released);
		}
	}

	public virtual void CallUpdate()
	{
	}

	public virtual void CallLateUpdate()
	{
		StartSuspectCooldown -= CW.Port.GameTime.deltaTime;
		SuspectCooldown -= CW.Port.GameTime.deltaTime;
		if (IsAlive && IsPlayerObject)
		{
			if (controller != null)
			{
				controller.CallLateUpdate();
			}
			if ((bool)animationsThird)
			{
				animationsThird.CallLateUpdate();
			}
			ammo.CallLateUpdate();
		}
	}

	public virtual void OnSingleAttack(WeaponNature nature)
	{
	}

	protected virtual void OnEnable()
	{
	}

	private void SendAdditionalReload()
	{
		if (!(_reloadStartTime < 0f))
		{
			if (_reloadStartTime + 0.75f < CW.Port.GameTime.time)
			{
				ammo.Reload();
				_reloadStartTime = -1f;
				_sendOne = false;
				_sendTwo = false;
			}
			else if (_reloadStartTime + 0.5f < CW.Port.GameTime.time && !_sendTwo)
			{
				ammo.Reload();
				_sendTwo = true;
			}
			else if (_reloadStartTime + 0.25f < CW.Port.GameTime.time && !_sendOne)
			{
				ammo.Reload();
				_sendOne = true;
			}
		}
	}
}
