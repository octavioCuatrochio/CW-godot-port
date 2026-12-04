using System;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Game;
using CW.Port;
using CW.UI;
using cygwin_x32;

[AddComponentMenu("Scripts/Game/ClientNetPlayer")]
internal class ClientNetPlayer : BaseRpcNetPlayer
{
	private Thermal _thermalVision;

	private AudioLowPassFilter _lowpassFilter;

	private GameObject _playerMainCamera;

	private CircleRandom _hitSoundsRandom;

	private CircleRandom _armorHitSoundsRandom;

	private EntityNetPlayer _entity;

	private int _packetLoss;

	private bool _needSync = true;

	private bool _hideInterface;

	private bool _fullUpdateRequest;

	private bool _systemHit;

	private float _packetLossTimer;

	private float _contusionTimer;

	private float _contusionFadeTime = 7f;

	private readonly Timer _violTimer = new Timer();

	protected int CmdNumber;

	public GameObject ExplosionCamera;

	public PlayerInput PlayerInput = new PlayerInput();

	public Prediction Prediction = new Prediction();

	public int PlayerState;

	[HideInInspector]
	public int InPoint = -1;

	private CapsuleCollider[] _capsules;

	public bool IsTeamChoosed { get; set; }

	public CameraAnimations CameraAnimations { get; private set; }

	public bool IsContused => _lowpassFilter != null && _lowpassFilter.enabled;

	public EntityNetPlayer Entity
	{
		get
		{
			return _entity;
		}
		set
		{
			_entity = value;
		}
	}

	public new Vector3 Position => (!PlayerTransform) ? Vector3.zero : PlayerTransform.position;

	public ClientNetPlayer()
	{
		CameraAnimations = null;
		IsTeamChoosed = false;
	}

	public override void OnPoolDespawn()
	{
		if ((bool)ExplosionCamera)
		{
			SingletoneForm<PoolManager>.Instance[ExplosionCamera.name].Despawn(ExplosionCamera.GetComponent<PoolItem>());
			ExplosionCamera = null;
		}
		_packetLoss = 0;
		InPoint = -1;
		PlayerInput.Clear();
		Prediction.Clear();
		_fullUpdateRequest = false;
		_hitSoundsRandom = null;
		_armorHitSoundsRandom = null;
		_entity = null;
		_needSync = true;
		_systemHit = false;
		CmdNumber = 0;
		CameraAnimations = null;
		IsTeamChoosed = false;
		base.OnPoolDespawn();
	}

	protected override void Send(eNetworkStream stream)
	{
		short v = 1;
		if (loadingState == LoadingState.clientLoading)
		{
			v |= 4;
		}
		if (UC.CmdsCount > 0)
		{
			v |= 2;
		}
		stream.Serialize(ref v);
		if (loadingState == LoadingState.clientLoading)
		{
			int v2 = (int)(Loader.Progress("GameData") * 100f);
			stream.Serialize(ref v2);
		}
		if (UC.CmdsCount > 0)
		{
			UC.Serialize(stream);
		}
		PlayerState = 0;
		if (Ammo != null)
		{
			PlayerState = (int)Ammo.state.equiped;
			PlayerState <<= 5;
			if ((bool)controller)
			{
				PlayerState |= (controller.state.isSeat ? 1 : 0) << 2;
			}
			PlayerState |= (Ammo.IsAim ? 1 : 0) << 1;
		}
		stream.Serialize(ref PlayerState);
		int v3 = 0;
		if (UserInfo != null)
		{
			v3 = UserInfo.Violation.Value;
		}
		stream.Serialize(ref v3);
		if (_violTimer.Time > 30f || !_violTimer.IsStarted)
		{
			_violTimer.Start();
			int[] array = new int[1] { v3 };
			ToServer("SendAdditionalData", array);
		}
		int v4 = CygWin32L.Instance.GetEmuState();
		stream.Serialize(ref v4);
	}

	protected override void Recieve(eNetworkStream stream)
	{
		bool isGameLoading = Main.IsGameLoading;
		bool flag = !PrefabFactory.AddLoaded;
		bool flag2 = !SingletoneForm<Loader>.Instance.IsGameLoaded;
		if (isGameLoading || flag || flag2)
		{
			return;
		}
		Peer.ClientGame.Deserialize(stream);
		playerInfo.clientHalfPing = stream.halfPing;
		if (stream.isFullUpdate)
		{
			if (_needSync)
			{
				Sync();
			}
			FullUpdateRequestFinished();
		}
		if (IsAlive && (bool)_entity && !_entity.lastPacket.playerInfo.dead)
		{
			playerInfo.Clone(_entity.lastPacket.playerInfo);
			playerInfo.clientHalfPing = stream.halfPing;
			Prediction.AddServer(_entity.lastPacket);
			if (Prediction.NeedMoveDrop)
			{
				CW.Net.GameNet.Stat.MoveDrops++;
				EventFactory.Call("ShowConnectionProblem");
			}
			if (Prediction.NeedFullUpdate)
			{
				SyncRequest();
			}
		}
		PacketNum++;
		int v = 0;
		stream.Serialize(ref v);
		CW.Net.GameNet.Stat.Update(v, stream.halfPing);
		if (PacketNum != v && _packetLossTimer < CW.Port.GameTime.time)
		{
			_packetLossTimer = CW.Port.GameTime.time + 1f;
			_packetLoss = v - PacketNum;
			PacketNum = v;
			if (_packetLoss >= 2)
			{
				EventFactory.Call("ShowConnectionProblem");
			}
		}
		if ((bool)controller)
		{
			controller.state.isWalk = _entity.lastPacket.moveState.isWalk;
		}
		if ((bool)ammo)
		{
			AimSynchFromServer = _entity.lastPacket.ammoState.isAim;
		}
	}

	public void SetCmdNumber(int cmdnumber)
	{
		CmdNumber = cmdnumber;
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (UC != null)
		{
			UC = new ClientCmdCollector();
		}
	}

	public override void Initialize(int userID, int playerID)
	{
		CW.Port.Log.Info("ClientNetPlayer.Initialize");
		playerInfo.Nick = Main.UserInfo.nick;
		playerInfo.NickColor = Main.UserInfo.nickColor;
		playerInfo.clanTag = Main.UserInfo.clanTag;
		playerInfo.skillsInfos = Main.UserInfo.skillArray;
		if (!ClientLeagueSystem.IsLeagueGame)
		{
			playerInfo.clanSkillsInfos = Main.UserInfo.clanSkillArray;
		}
		base.Initialize(userID, playerID);
	}

	public override void Hit(int playerID, int targetID, float health, float armor)
	{
		base.Hit(playerID, targetID, health, armor);
		if ((Health == health && Main.IsTeamGame && !Peer.HardcoreMode) || !IsAlive)
		{
			return;
		}
		_systemHit = true;
		if (Armor != armor)
		{
			if (_armorHitSoundsRandom == null)
			{
				_armorHitSoundsRandom = new CircleRandom();
				_armorHitSoundsRandom.InitNew(SingletoneForm<SoundFactory>.Instance.armorHitSounds.Length);
			}
			Audio.Play(mainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.armorHitSounds[_armorHitSoundsRandom.Get()], forcePlay: false, 10f, 150f);
		}
		else
		{
			if (_hitSoundsRandom == null)
			{
				_hitSoundsRandom = new CircleRandom();
				_hitSoundsRandom.InitNew(SingletoneForm<SoundFactory>.Instance.hitSounds.Length);
			}
			Audio.Play(mainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.hitSounds[_hitSoundsRandom.Get()], forcePlay: false, 10f, 150f);
		}
		EventFactory.Call("Hit");
		(controller as ClientMoveController).shaker.InitShake((Health - health) / 100f);
	}

	public void OnGrenadeExplodedNear(float distance)
	{
		Contusion(distance);
	}

	public void Contusion(float time)
	{
		if (_lowpassFilter != null)
		{
			_contusionFadeTime = 100f / Mathf.Max(Godot.Mathf.Pow(time, 2f), 25f);
			_contusionTimer = (CW.Port.GameTime.realtimeSinceStartup) + _contusionFadeTime;
			_lowpassFilter.enabled = true;
			_lowpassFilter.cutoffFrequency = 1000f;
			if (Peer.HardcoreMode)
			{
				ClientMoveController.MouseSensitivityMult = 1f / _contusionFadeTime;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void SpawnPlayerObject(Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
		DespawnPlayerObject();
		if ((bool)_entity)
		{
			CW.Port.Invokes.CancelInvoke(_entity);
		}
		if (_playerMainCamera != null)
		{
			PlayerMainCameraManager.OffCamera();
			_playerMainCamera = null;
		}
		CW.Port.Routine.Stop(this, "TacticalExplosionCamera");
		if ((bool)ExplosionCamera)
		{
			SingletoneForm<PoolManager>.Instance[ExplosionCamera.name].Despawn(ExplosionCamera.GetComponent<PoolItem>());
			ExplosionCamera = null;
		}
		if (IsBear)
		{
			PlayerObject = SingletoneForm<PoolManager>.Instance["client_bearHands"].Spawn();
		}
		else
		{
			PlayerObject = SingletoneForm<PoolManager>.Instance["client_usecHands"].Spawn();
		}
		PlayerTransform.parent = base.transform;
		Transform transform = PlayerObject.transform.FindChild("proxy/hands/Arms");
		if ((bool)transform)
		{
			Material[] materials = transform.GetComponent<SkinnedMeshRenderer>().materials;
			foreach (Material material in materials)
			{
				if (material.shader.name.ToLower().Contains("bumped specular mask"))
				{
					material.SetTexture("_DetailTex", ModsStorage.Instance().GetModById(Main.UserInfo.Mastering.Camouflages[Main.UserInfo.suitNameIndex])?.Texture);
				}
			}
		}
		_playerMainCamera = PlayerMainCameraManager.GetCamera();
		Utility.ChangeParent(_playerMainCamera.transform, PlayerTransform.FindChild("proxy/hands/root/Camera_root/Camera_root_Animated/Head_Camera"));
		_playerMainCamera.transform.localPosition = Vector3.zero;
		_playerMainCamera.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
		if (GetType() == typeof(ClientNetPlayer))
		{
			PlayerClass playerClass = Main.UserInfo.playerClass;
			if (playerClass == PlayerClass.storm_trooper && playerInfo.clanSkillUnlocked(Cl_Skills.cl_storm2))
			{
				Thermal.AddTo(_playerMainCamera);
				Thermal.ForceSwitchOff();
			}
			if (playerClass == PlayerClass.scout && playerInfo.clanSkillUnlocked(Cl_Skills.cl_scout2))
			{
				Binocular.AddTo(_playerMainCamera);
				Binocular.HighLight = playerInfo.clanSkillUnlocked(Cl_Skills.cl_scout3);
				if (Ammo != null)
				{
					Ammo.CanUseBinocular = true;
				}
			}
			RainController rainController = CW.Port.Object.FindObjectOfType(typeof(RainController)) as RainController;
			if (rainController != null)
			{
				rainController.Init(_playerMainCamera.transform);
			}
		}
		mainCamera = _playerMainCamera.camera;
		if (BIT.AND(mainCamera.cullingMask, 1 << LayerMask.NameToLayer("AWH")))
		{
			mainCamera.cullingMask ^= 1 << LayerMask.NameToLayer("AWH");
		}
		if (_lowpassFilter == null)
		{
			_lowpassFilter = _playerMainCamera.gameObject.AddComponent<AudioLowPassFilter>();
			_lowpassFilter.enabled = false;
		}
		else
		{
			_lowpassFilter.enabled = false;
		}
		CameraListener.ChangeTo(mainCamera.gameObject);
		userInfo = Main.UserInfo;
		playerInfo.playerClass = userInfo.playerClass;
		animations = PlayerObject.GetComponent<Animations>();
		animations.Init();
		if (secondaryIndex != 127)
		{
			PrefabFactory.GenerateHandsAnimationWithoutCreating(secondaryIndex, animations.handsAnimation);
		}
		if (primaryIndex != 127)
		{
			PrefabFactory.GenerateHandsAnimationWithoutCreating(primaryIndex, animations.handsAnimation);
		}
		CameraAnimations = SingletoneComponent<CameraAnimations>.Instance;
		CameraAnimations.Initialize(PlayerTransform);
		Prediction.Clear();
		base.SpawnPlayerObject(pos, euler, secondaryIndex, primaryIndex, secondaryMod, primaryMod, secondary_repair_info, primary_repair_info, secondaryMods, primaryMods, weaponKit);
		Forms.OnSpawn();
		SyncRequest();
		if (GetType() == typeof(ClientNetPlayer))
		{
			if (SingletoneForm<LevelSettings>.Instance.PlayerCameraFarClipPlane != 0f)
			{
				mainCamera.farClipPlane = SingletoneForm<LevelSettings>.Instance.PlayerCameraFarClipPlane;
			}
			if (SingletoneForm<LevelSettings>.Instance.PlayerCameraNearClipPlane != 0f)
			{
				mainCamera.nearClipPlane = SingletoneForm<LevelSettings>.Instance.PlayerCameraNearClipPlane;
			}
			ReplaceWeaponShaders();
			CW.Port.Invokes.Invoke(this, "ReplaceWeaponShaders", 1f);
			Console.AddCommand("fawhdebug", delegate
			{
				_playerMainCamera.SetActive(!_playerMainCamera.activeSelf);
			});
		}
	}

	[Obfuscation(Exclude = true)]
	private void ReplaceWeaponShaders()
	{
		StartData.WeaponShaders.Replace replace = new StartData.WeaponShaders.Replace();
		replace.Init();
	}

	public void ChooseTeam(PlayerType type)
	{
		if (!ClientLeagueSystem.IsLeagueGame)
		{
			IsTeamChoosed = true;
			ToServer("ChooseTeamFromClient", (int)type);
		}
	}

	public void PlayTDRadio(string name, PoolItem poolItem)
	{
		if (poolItem != null)
		{
			for (int i = 0; i < SingletoneForm<SoundFactory>.Instance.targetDestignation.Length; i++)
			{
				if (SingletoneForm<SoundFactory>.Instance.targetDestignation[i].name.Contains(name))
				{
					Audio.PlayTyped(poolItem, SoundType.radio, SingletoneForm<SoundFactory>.Instance.targetDestignation[i], forcePlay: true, 0f, 1000000f);
					return;
				}
			}
		}
		CW.Port.Log.Warning("Missing sound: " + name);
	}

	public void PlayChatRadio(string name, PoolItem poolItem)
	{
		if (poolItem != null)
		{
			for (int i = 0; i < SingletoneForm<SoundFactory>.Instance.chatRadio.Length; i++)
			{
				if (SingletoneForm<SoundFactory>.Instance.chatRadio[i].name.Contains(name))
				{
					Audio.PlayTyped(poolItem, SoundType.radio, SingletoneForm<SoundFactory>.Instance.chatRadio[i], forcePlay: true, 0f, 1000000f);
					return;
				}
			}
		}
		CW.Port.Log.Warning("Missing sound: " + name);
	}

	public void PlayTERadio(string name, PoolItem poolItem)
	{
		if (poolItem != null)
		{
			for (int i = 0; i < SingletoneForm<SoundFactory>.Instance.TeamElliminationSounds.Length; i++)
			{
				if (SingletoneForm<SoundFactory>.Instance.TeamElliminationSounds[i].name.Contains(name))
				{
					Audio.PlayTyped(poolItem, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TeamElliminationSounds[i], forcePlay: true, 0f, 1000000f);
					return;
				}
			}
		}
		CW.Port.Log.Warning("Missing sound: " + name);
	}

	public void PlayTCRadio(string name, PoolItem poolItem)
	{
		if (poolItem != null)
		{
			for (int i = 0; i < SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds.Length; i++)
			{
				if (SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[i].name.Contains(name))
				{
					Audio.PlayTyped(poolItem, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[i], forcePlay: true, 0f, 1000000f);
					return;
				}
			}
		}
		CW.Port.Log.Warning("Missing sound: " + name);
	}

	public void PlayRadio(AudioClip clip, PoolItem poolItem)
	{
		Audio.PlayTyped(poolItem, SoundType.radio, clip, forcePlay: true, 0f, 10000f);
	}

	public virtual void ChooseAmmunition()
	{
		int currentSuitIndex = MainGUI.Instance.CurrentSuitIndex;
		int primaryIndex = Main.UserInfo.suits[currentSuitIndex].primaryIndex;
		int secondaryIndex = Main.UserInfo.suits[currentSuitIndex].secondaryIndex;
		Suit suit = MasteringSuitsInfo.Instance.Suits[currentSuitIndex];
		string text = string.Empty;
		if (suit.CurrentWeaponsMods.ContainsKey(primaryIndex))
		{
			Dictionary<ModType, int> mods = suit.CurrentWeaponsMods[primaryIndex].Mods;
			text = Utility.ModsToString(mods);
		}
		string text2 = string.Empty;
		if (suit.CurrentWeaponsMods.ContainsKey(secondaryIndex))
		{
			Dictionary<ModType, int> mods2 = suit.CurrentWeaponsMods[secondaryIndex].Mods;
			text2 = Utility.ModsToString(mods2);
		}
		ToServer("ChooseAmmunitionFromClient", currentSuitIndex, secondaryIndex, primaryIndex, Main.UserInfo.suits[currentSuitIndex].secondaryMod, Main.UserInfo.suits[currentSuitIndex].primaryMod, text2, text, Main.UserInfo.CurrentMpExp, currentSuitIndex);
	}

	public void AdminCommand(string cmd)
	{
		string[] array = cmd.Split(' ');
		try
		{
			if (cmd.Contains("boots"))
			{
				boots = Convert.ToSingle(array[1]);
			}
			else if (cmd.Contains("frog"))
			{
				frog = Convert.ToSingle(array[1]);
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
		ToServer("AdminCommandFromClient", cmd, (int)UserID);
	}

	public void Quit()
	{
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Quit, Language.Connection, Language.ExittingFromServer, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		ToServer("QuitFromClient", Language.UserQuited);
	}

	public void Spawn()
	{
		ToServer("SpawnFromClient");
	}

	public void Spawn(int ID)
	{
		CW.Port.Log.Info("ClientNetPlayer.Spawn");
		ToServer("SpawnFromClientAt", ID);
	}

	public void Chat(string msg, ChatInfo info)
	{
		ToServer("ChatFromClient", msg, (int)info);
	}

	public void Radio(RadioEnum radio)
	{
		ToServer("RadioFromClient", (int)radio);
	}

	protected override void CheckBinoculars()
	{
		if (Main.UserInfo.playerClass == PlayerClass.scout && Main.UserInfo.clanSkillUnlocked(Cl_Skills.cl_scout2) && Ammo != null)
		{
			Ammo.CanUseBinocular = true;
		}
	}

	public void Sync()
	{
		_needSync = false;
		if (IsAlive && (bool)_entity && Prediction.NeedFullUpdate)
		{
			ammo.Recover(Entity.lastPacket.ammoState);
			if ((bool)Ammo.cPrimary)
			{
				Main.UserInfo.weaponsStates[Ammo.state.primaryIndex].repair_info = Ammo.state.primaryState.repair_info;
			}
			if ((bool)Ammo.cSecondary)
			{
				Main.UserInfo.weaponsStates[Ammo.state.secondaryIndex].repair_info = Ammo.state.secondaryState.repair_info;
			}
			if (playerInfo.hasMortar)
			{
				EventFactory.Call("Armstreak", ArmstreakEnum.mortar);
			}
			else
			{
				EventFactory.Call("ArmstreakUsed", ArmstreakEnum.mortar);
			}
			if (playerInfo.hasSonar)
			{
				EventFactory.Call("Armstreak", ArmstreakEnum.sonar);
			}
			else
			{
				EventFactory.Call("ArmstreakUsed", ArmstreakEnum.sonar);
			}
			controller.Recover(_entity.lastPacket.moveState);
			UC.Clear();
			Prediction.Clear();
		}
		SyncFinished();
	}

	public void SyncRequest()
	{
		_needSync = true;
		ToServer("SyncFromClient");
	}

	public void FullUpdateRequest()
	{
		if (!_fullUpdateRequest)
		{
			_fullUpdateRequest = true;
			ToServer("FullUpdateRequestFromClient");
		}
	}

	public void MessageVoitingFor(string votefor)
	{
		ToServer("VoteFromClient", votefor);
	}

	public void Suspect(int uid, ReportType type)
	{
		if (ReportSystem.Instance.ClientAddSuspect(uid, UserID, type))
		{
			SuspectCooldown = CVars.SuspectCooldownTime;
			ToServer("SuspectFromClient", uid, (int)type);
		}
	}

	protected void FullUpdateRequestFinished()
	{
		_fullUpdateRequest = false;
		ToServer("FullUpdateRequestFinishedFromClient");
	}

	protected void SyncFinished()
	{
		ToServer("SyncFinishedFromClient");
	}

	public void StartLoading()
	{
		loadingState = LoadingState.clientLoading;
		ToServer("StartLoadingFromClient");
	}

	public void FinishedLoading()
	{
		loadingState = LoadingState.clientFinishedLoading;
		ToServer("FinishedLoadingFromClient");
	}

	public bool SkillUnlocked(Skills skill)
	{
		return playerInfo.skillUnlocked(skill);
	}

	public override void CallFixedUpdate()
	{
		if (!IsAlive)
		{
			return;
		}
		if (playerInfo.ping >= Globals.I.BadPing)
		{
			EventFactory.Call("ShowPingProblem");
		}
		int count = UC.Count;
		for (int i = 0; i < count; i++)
		{
			UC.AdvanceTick();
			if (Forms.keyboardLock)
			{
				PlayerInput.Current.Clear();
			}
			if (!Forms.mouseLock)
			{
				PlayerInput.Current.SetKey(UKeyCode.fire, KeyState.released);
			}
			if (_systemHit)
			{
				PlayerInput.Current.SetKey(UKeyCode.system_hit, KeyState.just_down);
				_systemHit = false;
			}
			eCache.PlayerCmd.Clear();
			eCache.PlayerCmd.halfPing = playerInfo.clientHalfPing;
			eCache.PlayerCmd.euler = Euler;
			eCache.PlayerCmd.number = ++CmdNumber;
			eCache.PlayerCmd.buttons = PlayerInput.Current.Save();
			int num = 0;
			foreach (int value in Enum.GetValues(typeof(AimbotButtons)))
			{
				if (CW.Port.GameInput.GetKey((KeyCode)value))
				{
					eCache.PlayerCmd.CheatButtons |= 1 << num;
				}
				num++;
			}
			UC.Push(eCache.PlayerCmd);
			playerInfo.number = eCache.PlayerCmd.number;
			UInput.Load(eCache.PlayerCmd.buttons);
			base.CallFixedUpdate();
			if (ammo.IsAim)
			{
				(controller as ClientMoveController).MouseSensitivity = ((!controller.state.isWalk) ? 0.6f : 0.3f);
			}
			else
			{
				(controller as ClientMoveController).MouseSensitivity = 1f;
			}
			if (ammo.state.equiped == WeaponEquipedState.Visor && Binocular.Exist)
			{
				(controller as ClientMoveController).MouseSensitivity = Binocular.GetSensitivity();
			}
			if (ammo.weaponEquiped)
			{
				if (UInput.GetKeyDown(UKeyCode.fire) && (ammo.CurrentWeapon.Empty || ammo.CurrentWeapon.Damaged))
				{
					Audio.Play(mainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.noAmmo, forcePlay: false, 10f, 150f);
				}
				if (UInput.GetKeyDown(UKeyCode.auto))
				{
					Audio.Play(mainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.noAmmo, forcePlay: false, 10f, 150f);
					EventFactory.Call("Fire");
				}
			}
			eCache.PredictionState.Clear();
			eCache.PredictionState.SetUInput(UInput);
			eCache.PredictionState.SetClient(playerInfo, Ammo.state, Controller.state);
			Prediction.AddClient(eCache.PredictionState);
			PlayerInput.Tick();
		}
	}

	public override void CallUpdate()
	{
		if (_contusionTimer < (CW.Port.GameTime.realtimeSinceStartup) && IsContused)
		{
			if (_lowpassFilter.cutoffFrequency > 22000f)
			{
				_lowpassFilter.enabled = false;
			}
			else
			{
				_lowpassFilter.cutoffFrequency = 1000f + 2200f * _contusionFadeTime * ((CW.Port.GameTime.realtimeSinceStartup) - _contusionTimer);
			}
			if (Peer.HardcoreMode && ClientMoveController.MouseSensitivityMult < 1f)
			{
				ClientMoveController.MouseSensitivityMult = 1f / _contusionFadeTime + 1f / _contusionFadeTime * (1f + (CW.Port.GameTime.realtimeSinceStartup) - _contusionTimer);
			}
			if (ClientMoveController.MouseSensitivityMult > 1f)
			{
				ClientMoveController.MouseSensitivityMult = 1f;
			}
		}
		if (!IsContused && ClientMoveController.MouseSensitivityMult != 1f)
		{
			ClientMoveController.MouseSensitivityMult = 1f;
		}
		if (UInput.GetKeyUp(UKeyCode.hideInterface) && !_hideInterface)
		{
			_hideInterface = true;
			Main.UserInfo.settings.graphics.HideInterface = true;
		}
		else if (UInput.GetKeyUp(UKeyCode.hideInterface) && _hideInterface)
		{
			_hideInterface = false;
			Main.UserInfo.settings.graphics.HideInterface = false;
		}
		PlayerInput.Update();
	}

	public override void CallLateUpdate()
	{
		if ((bool)CameraAnimations)
		{
			CameraAnimations.ResetTransform();
		}
		base.CallLateUpdate();
		if ((bool)CameraAnimations)
		{
			CameraAnimations.CallLateUpdate();
		}
	}

	public override void OnSingleAttack(WeaponNature nature)
	{
		if (CVars.g_hitsShowTime == 0f)
		{
			return;
		}
		if (_capsules == null)
		{
			_capsules = (CapsuleCollider[])CW.Port.Object.FindObjectsOfType(typeof(CapsuleCollider));
		}
		for (int i = 0; i < _capsules.Length; i++)
		{
			if (!(_capsules[i].GetComponent<DamageX>() == null) && !(_capsules[i].GetComponent<DamageX>().player == null) && !(_capsules[i].GetComponent<DamageX>().player is EntityNetPlayer))
			{
				Utility.DrawCapsule(_capsules[i], _capsules[i].transform.position, _capsules[i].transform.rotation, Color.green, CVars.g_hitsShowTime);
			}
		}
	}
}
