using System;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Camouflage;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[AddComponentMenu("Scripts/Game/EntityNetPlayer")]
internal class EntityNetPlayer : BaseNetPlayer
{
	private static readonly Float ZeroInit = new Float(0f);

	private EntityCmdCollector enCollector = new EntityCmdCollector();

	internal ClassArray<EntityPacket> packets = new ClassArray<EntityPacket>(CVars.g_tickrate);

	public EntityPacket lastPacket = new EntityPacket();

	public EntityPacket tempPacket = new EntityPacket();

	public float k;

	private eTimer revive = new eTimer();

	private CircleRandom hitSoundsRandom;

	private CircleRandom armorHitSoundsRandom;

	public Alpha showHealth = new Alpha();

	public Alpha showArmor = new Alpha();

	private Alpha talk = new Alpha();

	private AutoCustomLod lod;

	private new EntityMoveController controller;

	private bool Locked;

	public bool FirstUpdate;

	public bool MaySpawn;

	public Float lastFireTime = new Float(ZeroInit.Value);

	public Float lastSonarTime = new Float(ZeroInit.Value);

	public float lastHotSpotTime;

	public string SpaceInfo = string.Empty;

	public float WidthTag;

	public float WidthNick;

	public Action OnDeserialize = () =>
	{
	};

	private ObscuredInt _fakePlayerIndex = 0;

	private ObscuredVector3 _offsetFromPrototype = Vector3.zero;

	private ObscuredFloat _changePosInterval;

	private Timer _changePosTimer = new Timer();

	private EntityNetPlayer _prototype;

	private ObscuredInt _fakeUserId = 0;

	private int _bugAnalFuckYouIvanCounter;

	public override ObscuredInt ID { get; set; }

	public Vector3 NeckPosition
	{
		get
		{
			if (controller == null)
			{
				return Vector3.zero;
			}
			if (controller.Neck == null)
			{
				return Vector3.zero;
			}
			return controller.Neck.position;
		}
	}

	public bool IsTalking => talk.Visible;

	public float TalkingValue => talk.visibility_clean;

	public override void OnPoolDespawn()
	{
		WidthTag = 0f;
		WidthNick = 0f;
		SpaceInfo = string.Empty;
		lastFireTime = new Float(ZeroInit.Value);
		lastSonarTime = new Float(ZeroInit.Value);
		base.OnPoolDespawn();
		MaySpawn = false;
		FirstUpdate = false;
		Locked = false;
		isPlayer = false;
		revive = new eTimer();
		hitSoundsRandom = null;
		armorHitSoundsRandom = null;
		showHealth = new Alpha();
		showArmor = new Alpha();
		controller = null;
		lod = null;
	}

	public void Init(EntityNetPlayer prototype, int index)
	{
		UserInfo = new UserInfo();
		_fakePlayerIndex = index;
		_prototype = prototype;
		_fakeUserId = CW.Port.Random.Range(100000000, 500000000);
		_changePosInterval = CW.Port.Random.Range(0.8f, 1.2f);
		EntityNetPlayer prototype2 = _prototype;
		prototype2.OnDeserialize = (Action)Delegate.Combine(prototype2.OnDeserialize, new Action(CopyPrototype));
	}

	public static bool IsClientPlayer(int playerId)
	{
		Assembly callingAssembly = Assembly.GetCallingAssembly();
		if (!callingAssembly.Equals(Assembly.GetExecutingAssembly()))
		{
			CW.Port.Routine.Start(Peer.ClientGame, SingletoneComponent<Main>.Instance.TakeAndSendScreenshot("rcl", Main.UserInfo.userID));
		}
		return playerId <= (int)CVars.ClientPlayerId;
	}

	public override void Deserialize(eNetworkStream stream)
	{
		lastPacket.playerInfo.Deserialize(stream);
		playerInfo = lastPacket.playerInfo;
		if (!lastPacket.playerInfo.dead && lastPacket.playerInfo.playerType != PlayerType.spectactor)
		{
			lastPacket.moveState.Deserialize(stream);
			lastPacket.ammoState.Deserialize(stream);
			if (Ammo != null)
			{
				Ammo.state.grenadeCount = lastPacket.ammoState.grenadeCount;
				if (Ammo.CurrentWeapon != null)
				{
					if (Ammo.CurrentWeapon.IsPrimary)
					{
						Ammo.CurrentWeapon.state.clips = lastPacket.ammoState.primaryState.clips;
						Ammo.CurrentWeapon.state.bagSize = lastPacket.ammoState.primaryState.bagSize;
					}
					if (Ammo.CurrentWeapon.IsSecondary)
					{
						Ammo.CurrentWeapon.state.clips = lastPacket.ammoState.secondaryState.clips;
						Ammo.CurrentWeapon.state.bagSize = lastPacket.ammoState.secondaryState.bagSize;
					}
				}
			}
			enCollector.Deserialize(stream);
		}
		if (lastPacket.playerInfo.skillsInfos == null)
		{
			Peer.ClientGame.LocalPlayer.FullUpdateRequest();
			return;
		}
		if ((int)Peer.ClientGame.LocalPlayer.ID == (int)lastPacket.playerInfo.playerID)
		{
			isPlayer = true;
			Peer.ClientGame.LocalPlayer.Entity = this;
		}
		lastPacket.Time = CW.Port.GameTime.time;
		tempPacket.Clone(lastPacket);
		if (!MaySpawn)
		{
			packets.Add(tempPacket);
			if (packets.Length > 2)
			{
				MaySpawn = true;
			}
		}
		FirstUpdate = true;
		OnDeserialize();
	}

	private void CopyPrototype()
	{
		if (!_changePosTimer.IsStarted || !(_changePosTimer.Time < (float)_changePosInterval))
		{
			_changePosTimer.Start();
			playerInfo.Clone(_prototype.playerInfo);
			UserInfo = (UserInfo)UserInfo.Clone();
			lastPacket.Clone(_prototype.lastPacket);
			FirstUpdate = _prototype.FirstUpdate;
			MaySpawn = _prototype.MaySpawn;
			loadingState = LoadingState.clientFinishedLoading;
			if ((int)_fakePlayerIndex >= (int)CVars.ClientPlayersCount - 2)
			{
				_offsetFromPrototype = new Vector3(CW.Port.Random.Range(-5f, 5f), CW.Port.Random.Range(-0.5f, 1f), CW.Port.Random.Range(3f, 10f));
			}
			if ((int)_fakePlayerIndex == (int)CVars.ClientPlayersCount - 3)
			{
				_offsetFromPrototype = new Vector3(CW.Port.Random.Range(-0.5f, 0.5f), CW.Port.Random.Range(-0.5f, 0.5f), 30f + CW.Port.Random.Range(-0.5f, 0.5f));
			}
			_offsetFromPrototype = new Vector3(CW.Port.Random.Range(-1f, 1f), CW.Port.Random.Range(-0.5f, 1f), CW.Port.Random.Range(3f, 10f));
			lastPacket.moveState.euler += CW.Port.Random.Range(-60f, 60f) * Vector3.up;
			if (UserInfo != null)
			{
				UserInfo.userID = null;
			}
			playerInfo.userID = _fakeUserId;
			SpaceInfo = string.Concat("Player_", playerInfo.userID, "[", playerInfo.level, "]");
			playerInfo.Nick = SpaceInfo;
			UserInfo.nick = null;
			UserInfo.nickColor = null;
			loadingState = LoadingState.none;
			playerInfo.loading = 0;
			lastPacket.playerInfo.loading = 0;
			playerInfo.clanTag = string.Empty;
			lastPacket.playerInfo.clanTag = string.Empty;
			playerInfo.buffs = Buffs.none;
			lastPacket.playerInfo.buffs = Buffs.none;
			ID = (int)CVars.ClientPlayerId - (int)_fakePlayerIndex * (int)_fakePlayerIndex;
			playerInfo.playerID = ID;
			lastPacket.playerInfo.playerID = ID;
			lastPacket.ammoState.grenadeCount = 0;
			lastPacket.ammoState.primaryIndex = 127;
			lastPacket.ammoState.secondaryIndex = 0;
			lastPacket.ammoState.primaryMod = false;
			lastPacket.ammoState.secondaryMod = false;
			lastPacket.ammoState.primaryState.Mods = string.Empty;
			lastPacket.ammoState.secondaryState.Mods = string.Empty;
			lastPacket.ammoState.secondaryState.Mods = string.Empty;
			lastPacket.ammoState.equiped = WeaponEquipedState.Secondary;
			if (_prototype.PlayerType == PlayerType.bear)
			{
				PlayerType = PlayerType.usec;
				playerInfo.playerType = PlayerType.usec;
				lastPacket.playerInfo.playerType = PlayerType.usec;
			}
			else if (_prototype.PlayerType == PlayerType.usec)
			{
				PlayerType = PlayerType.bear;
				playerInfo.playerType = PlayerType.bear;
				lastPacket.playerInfo.playerType = PlayerType.bear;
			}
			tempPacket.Clone(lastPacket);
		}
	}

	public override void CallFixedUpdate()
	{
		if (FirstUpdate && MaySpawn && !(revive.Elapsed < 0.1f) && IsAlive)
		{
			UInput.Load(enCollector.lastCmd.buttons);
			if (!isPlayer)
			{
				base.CallFixedUpdate();
			}
		}
	}

	public override void CallLateUpdate()
	{
		if (!FirstUpdate || !MaySpawn)
		{
			return;
		}
		if (IsClientPlayer(ID))
		{
			Quaternion quaternion = Quaternion.Euler(Peer.ClientGame.LocalPlayer.Euler.x + 90f, Peer.ClientGame.LocalPlayer.Euler.y, Peer.ClientGame.LocalPlayer.Euler.z);
			Vector3 vector = quaternion * new Vector3(-1f, 0f, 0f);   // REWRITE 4.1b-2: Unity right (+x) is -x in Godot space
			Vector3 vector2 = quaternion * Vector3.up;
			Vector3 vector3 = quaternion * Vector3.forward;
			Vector4 v = Peer.ClientGame.LocalPlayer.Position;
			v.w = 1f;
			Matrix4x4 matrix4x = default;
			matrix4x.SetColumn(0, vector);
			matrix4x.SetColumn(1, vector2);
			matrix4x.SetColumn(2, vector3);
			matrix4x.SetColumn(3, v);
			Vector3 pos = matrix4x.MultiplyPoint(_offsetFromPrototype);
			lastPacket.moveState.pos = pos;
			tempPacket.moveState.pos = pos;
		}
		if ((lastPacket.playerInfo.dead || lastPacket.playerInfo.playerType == PlayerType.spectactor) && IsPlayerObject)
		{
			if ((int)playerInfo.playerID == (int)Peer.ClientGame.LocalPlayer.ID)
			{
				Forms.OnDie();
				EventFactory.Call("Die");
				GameObject gameObject = PlayerMainCameraManager.GetCamera();
				mainCamera = gameObject.camera;
				mainCamera.transform.parent = Utility.FindHierarchy(PlayerTransform, "EYE_OF_GOD");
				mainCamera.transform.localPosition = Vector3.zero;
				mainCamera.transform.localEulerAngles = Vector3.zero;
				mainCamera = null;
			}
			Kill("legs", Vector3.zero);
			DespawnPlayerObject();
			KillPlayer();
		}
		if (IsAlive && !IsPlayerObject)
		{
			SpawnPlayerObject(lastPacket.moveState.pos, lastPacket.moveState.euler, lastPacket.ammoState.secondaryIndex, lastPacket.ammoState.primaryIndex, lastPacket.ammoState.secondaryMod, lastPacket.ammoState.primaryMod, lastPacket.ammoState.secondaryState.repair_info, lastPacket.ammoState.primaryState.repair_info, lastPacket.ammoState.secondaryState.Mods, lastPacket.ammoState.primaryState.Mods, lastPacket.ammoState.WeaponKit);
			_bugAnalFuckYouIvanCounter = 0;
		}
		if (revive.Elapsed < 0.1f || !IsAlive)
		{
			return;
		}
		if (!isPlayer && !IsClientPlayer(ID))
		{
			if (Ammo != null && Locked && Ammo.state.equiped != lastPacket.ammoState.equiped)
			{
				Ammo.state.equiped = lastPacket.ammoState.equiped;
				if (Ammo.CurrentWeapon != null && Ammo.state.equiped != WeaponEquipedState.none)
				{
					((ClientWeapon)Ammo.CurrentWeapon).Hide();
					if (Ammo.state.equiped == WeaponEquipedState.Primary)
					{
						AnimationsThird.PlayIdleOut(AnimWeapon.Pistol, Ammo.CurrentWeapon.OutIdle);
						((ClientWeapon)Ammo.cPrimary).Show();
						((ClientWeapon)Ammo.cSecondary).Hide();
					}
					if (Ammo.state.equiped == WeaponEquipedState.Secondary)
					{
						AnimationsThird.PlayIdleOut(AnimWeapon.AsRifle, Ammo.CurrentWeapon.OutIdle);
						((ClientWeapon)Ammo.cSecondary).Show();
						((ClientWeapon)Ammo.cPrimary).Hide();
					}
				}
			}
			if (IsPlayerObject)
			{
				if ((bool)animationsThird)
				{
					animationsThird.CallLateUpdate();
				}
				if (controller != null)
				{
					controller.CallLateUpdate();
				}
			}
		}
		else if (IsPlayerObject)
		{
			if ((bool)animationsThird)
			{
				animationsThird.CallLateUpdate();
			}
			if (controller != null)
			{
				controller.CallLateUpdate();
			}
		}
		if (isPlayer || _bugAnalFuckYouIvanCounter >= 20 || !(Ammo != null) || !(Ammo.CurrentWeapon != null))
		{
			return;
		}
		if (_bugAnalFuckYouIvanCounter == 19)
		{
			List<Renderer> renderersCurrent = ((ClientWeapon)Ammo.CurrentWeapon).RenderersCurrent;
			foreach (Renderer item in renderersCurrent)
			{
				item.enabled = true;
			}
			_bugAnalFuckYouIvanCounter = 0;
		}
		_bugAnalFuckYouIvanCounter++;
	}

	public override void OnSingleAttack(WeaponNature nature)
	{
		if (nature != WeaponNature.mortar && nature != WeaponNature.knife && nature != WeaponNature.grenade)
		{
			lastFireTime = CW.Port.GameTime.time + 1f;
		}
	}

	protected override void DespawnPlayerObject()
	{
		if (Ammo != null && Ammo.CurrentWeapon != null)
		{
			((ClientWeapon)Ammo.CurrentWeapon).Hide();
		}
		CW.Port.Invokes.CancelInvoke(this, "DelayedKill");
		packets.Clear();
		k = 0f;
		revive.Start();
		lod = null;
		FirstUpdate = false;
		base.DespawnPlayerObject();
		controller = null;
	}

	protected override void SpawnPlayerObject(Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
		DespawnPlayerObject();
		SpaceInfo = Nick + "[" + Level + "]";
		PlayerObject = SingletoneForm<PoolManager>.Instance["client_player"].Spawn();
		PoolItem component = PlayerObject.GetComponent<PoolItem>();
		if (component.Childs.Count > 0)
		{
			component.OnPoolDespawn();
		}
		PlayerTransform.parent = base.transform;
		PlayerObject.GetComponent<EntityAmmunitions>().LOD = true;
		string text = string.Empty;
		if (lastPacket.playerInfo.playerType == PlayerType.bear)
		{
			text = "client_bear";
		}
		else if (lastPacket.playerInfo.playerType == PlayerType.usec)
		{
			text = "client_usec";
		}
		if (IsClientPlayer(ID))
		{
			text += "_fake";
		}
		GameObject gameObject = SingletoneForm<PoolManager>.Instance[text].Spawn();
		gameObject.name = gameObject.name.Replace("_fake", string.Empty);
		gameObject.GetComponent<Animation>().enabled = true;
		PlayerObject.GetComponent<PoolItem>().Childs.Add(gameObject.GetComponent<PoolItem>());
		Utility.ChangeParent(gameObject.transform, PlayerTransform);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(playerInfo.Camouflages, string.Empty);
		int num = 0;
		if (dictionary.ContainsKey(weaponKit.ToString()))
		{
			num = (int)dictionary[weaponKit.ToString()];
		}
		Transform transform = gameObject.transform.FindChild("LOD0");
		Material[] materials = transform.GetComponent<SkinnedMeshRenderer>().materials;
		foreach (Material material in materials)
		{
			if (material.shader.name.ToLower().Contains("bumped specular mask"))
			{
				CamouflageInfo camouflageInfo = ModsStorage.Instance().CharacterCamouflages[num];
				material.SetTexture("_DetailTex", ModsStorage.Instance().GetModById(num)?.Texture);
				material.SetTextureScale("_DetailTex", new Vector2(camouflageInfo.Scale, camouflageInfo.Scale));
			}
		}
		Transform transform2 = gameObject.transform.FindChild("LOD1");
		transform2.GetComponent<SkinnedMeshRenderer>().castShadows = !IsClientPlayer(ID);
		Material[] materials2 = transform2.GetComponent<SkinnedMeshRenderer>().materials;
		foreach (Material material2 in materials2)
		{
			if (material2.shader.name.ToLower().Contains("bumped specular mask"))
			{
				CamouflageInfo camouflageInfo2 = ModsStorage.Instance().CharacterCamouflages[num];
				material2.SetTexture("_DetailTex", ModsStorage.Instance().GetModById(num)?.Texture);
				material2.SetTextureScale("_DetailTex", new Vector2(camouflageInfo2.Scale, camouflageInfo2.Scale));
			}
		}
		animationsThird = PlayerObject.GetComponentInChildren<AnimationsThird>();
		animationsThird.Init(this);
		animationsThird.animation.enabled = true;
		DamageX[] componentsInChildren = animationsThird.GetComponentsInChildren<DamageX>();
		for (int k = 0; k < componentsInChildren.Length; k++)
		{
			componentsInChildren[k].player = this;
		}
		mainCamera = Utility.FindHierarchy(PlayerTransform, "camera").camera;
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
		ammo = PlayerObject.GetComponent<BaseAmmunitions>();
		ammo.state.primaryIndex = primaryIndex;
		ammo.state.secondaryIndex = secondaryIndex;
		ammo.state.primaryMod = primaryMod;
		ammo.state.secondaryMod = secondaryMod;
		ammo.state.primaryState.repair_info = primary_repair_info;
		ammo.state.secondaryState.repair_info = secondary_repair_info;
		ammo.state.primaryState.Mods = primaryMods;
		ammo.state.secondaryState.Mods = secondaryMods;
		ammo.state.WeaponKit = weaponKit;
		if (!isPlayer && !IsClientPlayer(ID))
		{
			ammo.Init(this);
			ammo.AfterInit();
		}
		controller = PlayerObject.GetComponent<EntityMoveController>();
		base.controller = controller;
		controller.Init(this, pos);
		controller.state.euler = euler;
		controller.CallLateUpdate();
		RevivePlayer();
		LastExpMult = Skills.none;
		if ((bool)animationsThird)
		{
			animationsThird.CallLateUpdate();
		}
		if (!Peer.HardcoreMode)
		{
			for (int l = 0; l < playerInfo.skillsInfos.Length; l++)
			{
				if (playerInfo.skillsInfos[l])
				{
					ParseSkill((Skills)l);
				}
			}
			for (int m = 0; m < playerInfo.clanSkillsInfos.Length; m++)
			{
				if (playerInfo.clanSkillsInfos[m])
				{
					ParseClanSkill((Cl_Skills)m);
				}
			}
		}
		else
		{
			EnableHardCoreSkills();
		}
		CheckBinoculars();
		if (!IsClientPlayer(ID))
		{
			Thermal.HighLightEntity(this);
		}
		if (isPlayer || IsClientPlayer(ID))
		{
			Locked = IsClientPlayer(ID);
			gameObject.GetComponent<LODGroup>().enabled = IsClientPlayer(ID);
			(Ammo as EntityAmmunitions).locked = false;
			(Ammo as EntityAmmunitions).Hide();
			if (Ammo.CurrentWeapon != null)
			{
				((ClientWeapon)Ammo.CurrentWeapon).Hide();
			}
		}
		else
		{
			LODGroup component2 = gameObject.GetComponent<LODGroup>();
			component2.enabled = true;
			if (Main.UserInfo.settings.graphics.CharacterLQ)
			{
				component2.ForceLOD(1);
			}
			else
			{
				component2.ForceLOD(-1);
			}
			Locked = true;
			if (Ammo.CurrentWeapon != null)
			{
				(Ammo as EntityAmmunitions).Show();
			}
			Thermal.RefrashMaterials(gameObject);
			_prototype = Peer.ClientGame.LocalPlayer.Entity;
		}
		if (IsClientPlayer(ID))
		{
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren2)
			{
				collider.enabled = false;
			}
			DamageX[] componentsInChildren3 = GetComponentsInChildren<DamageX>();
			foreach (DamageX damageX in componentsInChildren3)
			{
				damageX.enabled = false;
			}
			_changePosTimer.Start();
		}
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (UC != null)
		{
			UC = new EntityCmdCollector();
		}
	}

	public override void Hit(int playerID, int targetID, float health, float armor)
	{
		if (isPlayer || IsClientPlayer(ID))
		{
			return;
		}
		if (playerID == (int)Peer.ClientGame.LocalPlayer.ID && Peer.ClientGame.LocalPlayer.IsAlive && Main.UserInfo.skillUnlocked(Skills.analyze2))
		{
			if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon != null && Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.Optic && Peer.ClientGame.LocalPlayer.Ammo.IsAim)
			{
				return;
			}
			showHealth.OnceLong(0.3f, 1.5f);
		}
		if (playerID == (int)Peer.ClientGame.LocalPlayer.ID && Peer.ClientGame.LocalPlayer.IsAlive && Main.UserInfo.skillUnlocked(Skills.att4))
		{
			if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon != null && Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.Optic && Peer.ClientGame.LocalPlayer.Ammo.IsAim)
			{
				return;
			}
			if (Armor != armor)
			{
				showArmor.OnceLong(0.5f, 1f);
			}
		}
		if (playerID == (int)Peer.ClientGame.LocalPlayer.ID && Peer.ClientGame.LocalPlayer.IsAlive && Peer.ClientGame.LocalPlayer.SkillUnlocked(Skills.hear2))
		{
			if (Armor != armor)
			{
				if (armorHitSoundsRandom == null)
				{
					showArmor.OnceLong(0.3f, 1.5f);
					armorHitSoundsRandom = new CircleRandom();
					armorHitSoundsRandom.InitNew(SingletoneForm<SoundFactory>.Instance.armorHitSounds.Length);
				}
				if (BIT.AND((int)playerInfo.buffs, 1048576) || BIT.AND((int)playerInfo.buffs, 524288))
				{
					Audio.Play(SingletoneForm<SoundFactory>.Instance.brokenLimb);
				}
				else
				{
					Audio.Play(Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.armorHitSounds[armorHitSoundsRandom.Get()], forcePlay: false, 10f, 150f);
				}
			}
			else
			{
				if (hitSoundsRandom == null)
				{
					hitSoundsRandom = new CircleRandom();
					hitSoundsRandom.InitNew(SingletoneForm<SoundFactory>.Instance.hitSounds.Length);
				}
				if (BIT.AND((int)playerInfo.buffs, 1048576) || BIT.AND((int)playerInfo.buffs, 524288))
				{
					Audio.Play(SingletoneForm<SoundFactory>.Instance.brokenLimb);
				}
				else
				{
					Audio.Play(Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.hitSounds[hitSoundsRandom.Get()], forcePlay: false, 10f, 150f);
				}
			}
		}
		base.Hit(playerID, targetID, health, armor);
	}

	[Obfuscation(Exclude = true)]
	private void DelayedKill()
	{
		Kill("legs", Vector3.zero);
	}

	public virtual void Kill(string name, Vector3 power)
	{
		if (IsClientPlayer(ID))
		{
			_changePosTimer.Stop();
		}
		if (!IsPlayerObject)
		{
			Disappear();
			return;
		}
		Locked = false;
		animationsThird.animation.Stop();
		animationsThird.animation.enabled = false;
		if (IsClientPlayer(ID))
		{
			animationsThird.gameObject.name += "_fake";
		}
		switch (name)
		{
		case "tactical":
			animationsThird.RagDoll(power * 30f);
			break;
		case "mortar":
		case "grenade":
			animationsThird.RagDoll(power * 15f);
			break;
		case "legs":
		case "chooseTeam":
			animationsThird.RagDoll(Vector3.zero);
			break;
		default:
			animationsThird.RagDoll(power * 10f);
			break;
		}
		DieSound();
		if ((int)playerInfo.playerID == (int)Peer.ClientGame.LocalPlayer.ID || IsClientPlayer(ID))
		{
			PlayerObject.GetComponent<PoolItem>().AutoDespawn(Main.UserInfo.settings.graphics.SelfRagDollTime);
		}
		else
		{
			PlayerObject.GetComponent<PoolItem>().AutoDespawn(Main.UserInfo.settings.graphics.RagDollTime);
		}
		PlayerTransform.parent = Main.Trash;
		playerObject = null;
		DespawnPlayerObject();
	}

	private void DieSound()
	{
		int num = SingletoneForm<SoundFactory>.Instance.dieSounds.Length;
		if (num < 0)
		{
			num = 0;
		}
		Audio.Play(PlayerTransform.position, SingletoneForm<SoundFactory>.Instance.dieSounds[CW.Port.Random.Range(0, num - 1)], -1f, -1f);
	}

	public void Disappear()
	{
		DespawnPlayerObject();
	}

	public void Talk()
	{
		talk.Once(0.5f, 2f, 0.5f);
	}
}
