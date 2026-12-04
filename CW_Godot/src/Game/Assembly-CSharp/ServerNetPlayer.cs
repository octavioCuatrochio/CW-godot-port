using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using CW.Server.Statistic;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerNetPlayer")]
internal class ServerNetPlayer : BaseRpcNetPlayer
{
	private const float TIMER_VALUE = 60f;

	private const float KeepaliveTimerValue = 5f;

	public bool KickByIdle;

	public bool KickByPing;

	public bool AddMagOnce;

	public int matchExpBonus;

	public string guid = string.Empty;

	public string Hash = string.Empty;

	public List<ServerNetPlayer> hightlitedPlayers = new List<ServerNetPlayer>();

	public eTimer spectator_timer = new eTimer();

	public Queue<int> victimList = new Queue<int>();

	public bool isAutoBallanced;

	[SerializeField]
	public float autoBallanceTimer = 60f;

	private bool vip;

	private bool disconnectAfterSave;

	private bool canSpawn;

	private bool addHealthOnceByLife;

	private bool setDamageWeaponReducer;

	private int fullBag;

	private float _totalTakenDamage;

	private eTimer idle_timer = new eTimer();

	private HitBody hitBody;

	private PlayerCmd cached_cmd = new PlayerCmd();

	private ServerNetPlayer lastHitted;

	private Dictionary<ServerNetPlayer, DamageByWeapon> assistData = new Dictionary<ServerNetPlayer, DamageByWeapon>();

	private float _pingTime = -1f;

	protected Stats stats;

	private float _saveProfileTimer;

	private float _saveProfileTimout = 10f;

	public int playerState;

	private Queue<Action> actions = new Queue<Action>();

	private bool FreeToActions = true;

	private bool ProfileLoaded;

	private WeaponStatistic BestWeaponStatistic = new WeaponStatistic();

	private float _lastPacketTime;

	private bool _keepaliveDisconnected;

	private float _keepaliveTimer = 5f;
	// RakNet anti-cheat trailer (ClientNetPlayer.Serialize): violation bitmask, then CygWin32L.GetEmuState().
	// See HISTORY.md (ANTICHEAT); the shipped build's Recieve stopped at playerState, so the timer below never fired.
	private int _acEmu;
	private int _acViolation;
	private bool _disconnecting;      // a normal disconnect is already queued: the anti-cheat timer must not race it

	private int _respawnTime = -1;

	private bool _setRespawnTimeFirstTime = true;

	public int CheatButtons;

	/// a server-side bot (CW.Bots): no client, no profile; driven by BotBrain pushing PlayerCmds into UC
	public bool IsBot;

	public CW.Bots.BotBrain Bot;

	public override bool AimSynchFromServer => ammo.state.isAim;

	public float ObtainedExp => Stats.obtainedXP;

	public Stats Stats
	{
		get
		{
			return stats;
		}
		set
		{
			stats = value;
		}
	}

	public MatchResultInfo matchInfo
	{
		get
		{
			MatchResultInfo matchResultInfo = MatchResultInfo.none;
			if (Peer.ServerGame.Top1InMatch() == this)
			{
				matchResultInfo |= MatchResultInfo.FirstPlace;
			}
			if (Peer.ServerGame.TopNMinus1InMatch() == this)
			{
				matchResultInfo |= MatchResultInfo.LastPlace;
			}
			if (Main.IsTeamGame)
			{
				if (IsBear ^ !Peer.ServerGame.BearWin)
				{
					stats.wins++;
					matchResultInfo |= MatchResultInfo.TeamWin;
					UserInfo.IsWinner = true;
				}
				if (IsBear ^ Peer.ServerGame.BearWin)
				{
					stats.loses++;
					matchResultInfo |= MatchResultInfo.TeamLose;
				}
			}
			return matchResultInfo;
		}
	}

	public MatchResultData matchResultData
	{
		get
		{
			MatchResultData matchResultData = new MatchResultData(this);
			if (!IsSpectactor)
			{
				matchResultData.record = stats.StreaksIndexes;
				matchResultData.recordValues = stats.StreaksArray;
			}
			return matchResultData;
		}
	}

	public bool ShouldDisconnect => disconnectAfterSave;

	public int Loading => playerInfo.loading;

	public bool CanSpawn
	{
		get
		{
			return canSpawn && !ShouldDisconnect;
		}
		set
		{
			canSpawn = value;
		}
	}

	public override void OnPoolDespawn()
	{
		Hash = string.Empty;
		BestWeaponStatistic.Clear();
		spectator_timer = new eTimer();
		victimList = new Queue<int>();
		KickByIdle = false;
		KickByPing = false;
		_pingTime = -1f;
		stats = null;
		userInfo = null;
		idle_timer = new eTimer();
		hitBody = null;
		cached_cmd.Clear();
		vip = false;
		_totalTakenDamage = 0f;
		assistData.Clear();
		_keepaliveDisconnected = false;
		_keepaliveTimer = 5f;
		_acEmu = 0;
		_acViolation = 0;
		_disconnecting = false;
		disconnectAfterSave = false;
		canSpawn = false;
		AddMagOnce = false;
		base.OnPoolDespawn();
		UserInfo = new UserInfo();
		Stats = new Stats();
		CheatButtons = 0;
		IsBot = false;
		Bot = null;
	}

	public override void OnPoolSpawn()
	{
		_saveProfileTimer = CW.Port.GameTime.time + _saveProfileTimout;
		UserInfo = new UserInfo(forceInit: true);
		Stats = new Stats(forceInit: true);
		hightlitedPlayers.Clear();
		base.OnPoolSpawn();
	}

	public override void Serialize(eNetworkStream stream)
	{
		base.Serialize(stream);
		update = (UpdateType)((int)update << 28 >> 28);
	}

	public void PlayerDisconnected(string reason)
	{
		if (IsBot)
		{
			BotRemove(reason);
			return;
		}
		_disconnecting = true;
		try
		{
			if (reason != Language.UserQuited)
			{
				eNetwork.RPC("OpenConnectionFailed", networkPlayer, reason);
			}
			else
			{
				ToClient("QuitFromServer");
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
		CW.Port.Routine.Start(this, Disconnect(reason));
	}

	[Obfuscation(Exclude = true)]
	private async CW.Port.Routine Disconnect(string reason)
	{
		await CW.Port.Wait.Seconds(2f);
		DespawnPlayerObject();
		KillPlayer();
		Peer.ServerGame.RemovePlayer(this);
		DisableViews();
		DestroyViews();
		eNetwork.CloseConnection(networkPlayer, string.Empty, reason);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.1f));
		PoolManager.Despawn(gameObject);
	}

	protected override void Send(eNetworkStream stream)
	{
		playerInfo.points = (int)stats.obtainedXP;
		playerInfo.killCount = stats.kills;
		playerInfo.deathCount = stats.deaths;
		stream.ID = ID;
		Peer.ServerGame.Serialize(stream);
		PacketNum++;
		stream.Serialize(ref PacketNum);
	}

	protected override void Recieve(eNetworkStream stream)
	{
		short v = 0;
		stream.Serialize(ref v);
		if (BIT.AND((int)v, 4))
		{
			stream.Serialize(ref playerInfo.loading);
		}
		if (BIT.AND((int)v, 2))
		{
			UC.Deserialize(stream);
		}
		stream.Serialize(ref playerState);
		if (Ammo != null)
		{
			int num = playerState >> 5;
			if (!Ammo.state.supportReady && num != 0 && num != (int)Ammo.state.equiped)
			{
				Ammo.state.equiped = (WeaponEquipedState)num;
				Ammo.BreakReload();
			}
			if ((bool)controller)
			{
				controller.state.isSeat = (playerState & 4) != 0;
			}
			Ammo.AutoChangeAimMode((playerState & 2) != 0);
		}
		// Trailer the shipped reader left unread: violation bitmask + anti-cheat counter (see HISTORY.md (ANTICHEAT)).
		// A client without the anti-cheat sends a constant 0 and is dropped by the timer below.
		if (CW.Dev.DevFlags.AntiCheatServer != "0" && stream.RemainingInts >= 2)
		{
			int violation = 0, emu = 0;
			stream.Serialize(ref violation);
			stream.Serialize(ref emu);
			_acViolation = violation;
			_acEmu = emu;
			// only a non-zero counter re-arms the timer: a client that keeps sending 0 is what the live servers drop
			if (emu != 0) _keepaliveTimer = KeepaliveTimerValue;
			if (CW.Dev.DevFlags.AntiCheatLog && violation != 0 && violation != 1)
			{
				CW.Port.Log.Info("[ac] " + UserInfo?.nick + " violation=" + violation + " emu=" + emu);
			}
		}
	}

	private void ActionDisconnect()
	{
		FreeToActions = false;
		DisconnectPlayer(Language.UserQuited, string.Empty);
	}

	private void ActionSave()
	{
		FreeToActions = false;
		if (ProfileLoaded && _saveProfileTimer < CW.Port.GameTime.time)
		{
			_saveProfileTimer = CW.Port.GameTime.time + _saveProfileTimout;
			string text = ProfileToJson();
			if (CVars.debugMode)
			{
				Console.print(text);
			}
			string text2 = "?action=idsave&user_id=" + UserInfo.userID;
			if (CVars.IsStandaloneRealm)
			{
				text2 += "&platform=standalone";
			}
			HtmlLayer.SendCompressed(text2, text, OnProfileSaved, OnFailedRequest);
		}
		else
		{
			FreeToActions = true;
			ToClient("UpdateInfo");
			if (ShouldDisconnect || disconnectAfterSave)
			{
				PlayerDisconnected(Language.UserQuited);
			}
		}
	}

	private void ActionLoad()
	{
		FreeToActions = false;
		canSpawn = false;
		playerInfo.buffs |= Buffs.db_load;
		Int loadSentId = UserInfo.userID;
		HtmlLayer.RequestCompressed(string.Concat("?action=idload&user_id=", UserInfo.userID, (!string.IsNullOrEmpty(Hash)) ? ("&hash=" + Hash) : string.Empty), (string json, string url) =>
		{
			if (UserInfo.userID == loadSentId)
			{
				OnJsonLoaded(json, url);
			}
		}, (Exception exception, string url) =>
		{
			if (UserInfo.userID == loadSentId)
			{
				OnFailedRequest(exception, url);
			}
		}, string.Empty, string.Empty);
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		if (UC != null)
		{
			UC = new ServerCmdCollector();
		}
	}

	public void Disconnect()
	{
		if (IsBot)
		{
			BotRemove(string.Empty);
			return;
		}
		_disconnecting = true;
		CW.Port.Log.Info("ServerNetPlayer.Disconnect");
		DespawnPlayerObject();
		try
		{
			KillPlayer();
		}
		catch (Exception message)
		{
			CW.Port.Log.Info(message);
		}
		Peer.ServerGame.RemovePlayer(this);
		DisableViews();
		DestroyViews();
		if (_keepaliveDisconnected)
		{
			string serverDisconnetKeepAliveError = Language.ServerDisconnetKeepAliveError;
			eNetwork.CloseConnection(networkPlayer, string.Empty, serverDisconnetKeepAliveError);
		}
		else
		{
			eNetwork.CloseConnection(networkPlayer, string.Empty, string.Empty);
		}
		PoolManager.Despawn(gameObject);
		ProfileLoaded = false;
		FreeToActions = true;
		actions.Clear();
	}

	public void DelayDisconnect(float time)
	{
		CW.Port.Invokes.Invoke(this, "Disconnect", time);
		ToClient("QuitFromServer");
	}

	public void InformPlayer(string reason, string title = "")
	{
		if (IsBot)
		{
			return;
		}
		try
		{
			eNetwork.CloseConnection(networkPlayer, title, reason);
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public void DisconnectPlayer(string reason, string title = "")
	{
		if (IsBot)
		{
			BotRemove(reason);
			return;
		}
		_disconnecting = true;
		try
		{
			eNetwork.RPC("OpenConnectionFailed", networkPlayer, reason);
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
		DespawnPlayerObject();
		KillPlayer();
		Peer.ServerGame.RemovePlayer(this);
		DisableViews();
		DestroyViews();
		eNetwork.CloseConnection(networkPlayer, title, reason);
		PoolManager.Despawn(gameObject);
	}

	public bool UnlockSkill(Skills skill)
	{
		if (UserInfo != null)
		{
			return UserInfo.skillsInfos[(int)skill].Unlocked;
		}
		return false;
	}

	public bool UnlockClanSkill(Cl_Skills clanSkill)
	{
		if (Peer.HardcoreMode)
		{
			return false;
		}
		if (UserInfo != null && UserInfo.ClanSkillsInfos.Length > (int)clanSkill)
		{
			return UserInfo.ClanSkillsInfos[(int)clanSkill].IsUnlocked;
		}
		return false;
	}

	public void SaveAndDisconnect(string reason)
	{
		if (IsBot)
		{
			BotRemove(reason);
			return;
		}
		if (ShouldDisconnect)
		{
			return;
		}
		if (IsSpectactor)
		{
			if (Peer.HardcoreMode)
			{
				stats.timeHardcore += (int)(Peer.ServerGame.ServerTime - stats.timeStart);
			}
			stats.timeOnline += (int)(Peer.ServerGame.ServerTime - stats.timeStart);
			stats.timeStart = Peer.ServerGame.ServerTime;
		}
		ContractsEngine.ClearPointsAtEarnExpMatch(this);
		DespawnPlayerObject();
		KillPlayer();
		disconnectAfterSave = true;
		SaveProfile();
	}

	public void DBFail(Exception e, string url)
	{
		PlayerDisconnected(Language.LevelFailure);
	}

	public void SaveProfile()
	{
		if (ServerLeagueSystem.Enabled)
		{
			ToClient("UpdateInfo");
			if (ShouldDisconnect || disconnectAfterSave)
			{
				PlayerDisconnected(Language.UserQuited);
			}
		}
		else if (UserInfo.ProfileLoaded)
		{
			actions.Enqueue(ActionSave);
		}
	}

	public void LoadProfile(bool FirstTime = false)
	{
		if (FirstTime)
		{
			actions.Clear();
			ActionLoad();
		}
		else
		{
			actions.Enqueue(ActionLoad);
		}
	}

	public void DisconnectPlayer()
	{
		if (UserInfo.ProfileLoaded && !ServerLeagueSystem.Enabled)
		{
			actions.Enqueue(ActionSave);
		}
		actions.Enqueue(ActionDisconnect);
	}

	private string ProfileToJson()
	{
		float num = 0f;
		int num2 = 0;
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		UserInfo.userStats.AddDelta(Stats);
		int currentLevel = UserInfo.currentLevel;
		Stats.obtainedXP = ((!(Stats.obtainedXP < 0f)) ? Stats.obtainedXP : 0f);
		if (Peer.HardcoreMode)
		{
			UserInfo.hcCurrentXP += Stats.obtainedXP;
			UserInfo.currentXP += Stats.obtainedXP;
			UserInfo.hcKillCount += Stats.kills;
			UserInfo.hcDeathCount += Stats.deaths;
			UserInfo.hcWinCount += Stats.wins;
			UserInfo.hcLossCount += Stats.loses;
		}
		else
		{
			UserInfo.currentXP += Stats.obtainedXP;
			UserInfo.killCount += Stats.kills;
			UserInfo.deathCount += Stats.deaths;
			UserInfo.winCount += Stats.wins;
			UserInfo.lossCount += Stats.loses;
		}
		UserInfo.userStats.killDelta = Stats.kills;
		if (UserInfo.currentLevel > currentLevel)
		{
			UserInfo.SP += Stats.obtainedSP;
		}
		UserInfo.IsWinner = Stats.IsWinner == 1;
		num = Stats.obtainedXP;
		num2 = Math.Max(Godot.Mathf.CeilToInt(Stats.obtainedXP * Main.GameModeInfo.incomeCoef) + Stats.achivCR, 0);
		if (Peer.ServerGame.is_night && UserInfo.skillUnlocked(Skills.car_night))
		{
			num2 += Math.Max(Godot.Mathf.CeilToInt(Stats.obtainedXP * Main.GameModeInfo.incomeCoef * 0.3f), 0);
		}
		UserInfo.DeltaCr = num2;
		UserInfo.DeltaExp = num;
		UserInfo.CR += num2;
		string result = UserInfo.ToJSON(WPAK: true);
		UserInfo.userStats.killDelta = 0;
		return result;
	}

	private void OnProfileSaved(string result, string url)
	{
		if (CVars.n_httpDebug && UserInfo != null)
		{
			Console.print(string.Concat("NetPlayer ", UserInfo.userID, " Save Finished"));
		}
		playerInfo.buffs -= 512;
		ToClient("UpdateInfo");
		if (ShouldDisconnect)
		{
			PlayerDisconnected(Language.UserQuited);
		}
		else
		{
			CanSpawn = true;
		}
		if (disconnectAfterSave)
		{
			PlayerDisconnected(Language.UserQuited);
			return;
		}
		Stats = new Stats(forceInit: true);
		FreeToActions = true;
	}

	private void OnJsonLoaded(string json, string url)
	{
		if (ServerLoad.ErrorTest)
		{
			json = null;
		}
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(json, string.Empty);
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Parse JSON Failed \n url = " + url + "\n", innerException));
			PlayerDisconnected(Language.ServerDisconnect);
			return;
		}
		if (dictionary.ContainsKey("msg"))
		{
			CW.Port.Log.Info("ServerNetPlayer.OnJsonLoaded: msg = " + dictionary["msg"]);
		}
		if (dictionary.ContainsKey("result"))
		{
			if ((int)dictionary["result"] != 0)
			{
				CW.Port.Log.Info("ServerNetPlayer.OnJsonLoaded: result = " + dictionary["result"]);
				Console.exception(new Exception("DataServer Error Bad Result"));
				PlayerDisconnected(Language.ServerDisconnect);
			}
		}
		else
		{
			Console.exception(new Exception("DataServer Error Bad Result"));
			PlayerDisconnected(Language.ServerDisconnect);
		}
		UserInfo.weaponsStates = new WeaponInfo[Globals.I.weapons.Length];
		for (int i = 0; i < UserInfo.weaponsStates.Length; i++)
		{
			UserInfo.weaponsStates[i] = new WeaponInfo();
			UserInfo.weaponsStates[i].Init(initWithMain: true, i);
		}
		UserInfo.Read(dictionary, WPAK: true);
		HtmlLayer.Request("adm.php?q=customization/server/load/" + UserInfo.userID, OnCustomizationLoaded, (Exception exception, string s) =>
		{
			CW.Port.Log.Exception(exception);
		}, string.Empty, string.Empty);
	}

	private void OnCustomizationLoaded(string text, string s)
	{
		UserInfo.Mastering.Initialize(text);
		playerInfo.Camouflages = ArrayUtility.ToJSON(UserInfo.Mastering.Camouflages);
		playerInfo.level = UserInfo.currentLevel;
		playerInfo.Nick = UserInfo.nick;
		playerInfo.NickColor = UserInfo.nickColor;
		playerInfo.IsSuspected = UserInfo.isSuspected;
		playerInfo.clanTag = UserInfo.clanTag;
		playerInfo.skillsInfos = UserInfo.skillArray;
		playerInfo.playerClass = UserInfo.playerClass;
		if (!ServerLeagueSystem.Enabled)
		{
			playerInfo.clanSkillsInfos = UserInfo.clanSkillArray;
		}
		else
		{
			playerInfo.clanSkillsInfos = new bool[0];
		}
		playerInfo.isModerator = UserInfo.Permission == EPermission.Moder;
		if (playerInfo.Nick == "Player")
		{
			playerInfo.Nick += UserInfo.userID.ToString();
		}
		if (playerInfo.Nick == "Guest")
		{
			playerInfo.Nick += playerInfo.playerID.ToString();
		}
		Stats = new Stats(forceInit: true);
		if (UserInfo.banned != 0)
		{
			PlayerDisconnected(Language.ServerLoadOnFail0);
		}
		else
		{
			if (UserInfo.userID != IDUtil.BotID && UserInfo.Permission <= EPermission.Tester && (Main.HostInfo.Name == "UnityTestServer" || Main.HostInfo.Name.Contains("Developer")))
			{
				return;
			}
			if (UserInfo.Permission != EPermission.Moder)
			{
				if (UserInfo.userID == IDUtil.GuestID && Main.IsTargetDesignation)
				{
					PlayerDisconnected(Language.ServerLoadOnFail2);
					return;
				}
				if (!Peer.Info.MyLevelRange(playerInfo.level) && UserInfo.Permission <= EPermission.Tester)
				{
					if (!Peer.HardcoreMode)
					{
						PlayerDisconnected(Language.ServerLoadOnFail4);
						return;
					}
					if (!UserInfo.skillsInfos[52].Unlocked)
					{
						PlayerDisconnected(Language.ServerLoadOnFail4);
						return;
					}
				}
			}
			playerInfo.buffs -= 256;
			if (!playerInfo.isModerator)
			{
				Peer.ServerGame.EventMessage(playerInfo.Nick, ChatInfo.network_message, Language.PlayerConnected);
			}
			ProfileLoaded = true;
			Peer.ServerGame.AddPlayer(this);
			CW.Port.Invokes.CancelInvoke(GetComponent<PoolItem>(), "Despawn");
			eNetwork.RPC("OpenConnectionFinished", NetworkPlayer, (int)UserID, TargetID, MyID, (int)ID, Group, Peer.ServerGame.ServerTime, SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--snow"));
			CanSpawn = true;
			FreeToActions = true;
			if (ServerLeagueSystem.Enabled)
			{
				ToClientPreload("SendDataOnConnect", Encoding.UTF8.GetBytes(ServerLeagueSystem.GetMatchData()));
			}
		}
	}

	private void OnFailedRequest(Exception e, string url)
	{
		FreeToActions = true;
		CW.Port.Log.Info(url + "\n" + e);
		if (!ProfileLoaded || CVars.KickAtDBFail)
		{
			DisconnectPlayer();
		}
	}

	protected override void KillPlayer()
	{
		base.KillPlayer();
		SetRespawnTime();
		Peer.ServerGame.DespawnVIP(this);
		vip = false;
		addHealthOnceByLife = false;
	}

	protected void SetRespawnTime()
	{
		if (_setRespawnTimeFirstTime)
		{
			_setRespawnTimeFirstTime = false;
			return;
		}
		bool flag = UserInfo.skillUnlocked(Skills.car_respawn);
		float num;
		if (Main.IsTeamElimination)
		{
			num = 5f;
			if (flag)
			{
				num /= 2f;
			}
		}
		else
		{
			num = 3f;
			if (flag)
			{
				num /= 2f;
			}
		}
		_respawnTime = HtmlLayer.serverUtc + (int)num;
	}

	public void BaseServerSpawn()
	{
		CW.Port.Log.Info(string.Concat(this, " BaseRpcNetPlayer.BaseServerSpawn ", ID));
		if (Peer.ServerGame.MatchState != MatchState.round_going && Peer.ServerGame.MatchState != MatchState.alone)
		{
			return;
		}
		bool flag = Peer.ServerGame.IsRounedGame || _respawnTime - HtmlLayer.serverUtc < 0;
		if (!IsAlive && !IsSpectactor && flag)
		{
			Spawn spawnPoint = Peer.ServerGame.getSpawnPoint(IsBear);
			float num = 0f;
			float num2 = 0f;
			if (SecondaryIndex != 127)
			{
				num = UserInfo.weaponsStates[SecondaryIndex].repair_info;
			}
			if (PrimaryIndex != 127)
			{
				num2 = UserInfo.weaponsStates[PrimaryIndex].repair_info;
			}
			SpawnPlayerObject(spawnPoint.pos, spawnPoint.euler, SecondaryIndex, PrimaryIndex, SecondaryMod, PrimaryMod, num, num2, SecondaryMods, PrimaryMods, WeaponKit);
			ToClient("SpawnFromServer", (int)playerInfo.playerType, spawnPoint.pos, spawnPoint.euler, SecondaryIndex, PrimaryIndex, SecondaryMod, PrimaryMod, num, num2, SecondaryMods, PrimaryMods, WeaponKit);
		}
	}

	protected override void RevivePlayer()
	{
		base.RevivePlayer();
		if (Peer.ServerGame.CanSpawnAsVIP(this))
		{
			Health = CVars.VIP_health;
			vip = true;
			Radio(RadioEnum.youreVIP);
			Peer.ServerGame.Radio(RadioEnum.viponsite);
			Peer.ServerGame.VIPSpawned(this);
			if (Peer.Info.TestVip)
			{
				EnableTestVipParams();
			}
		}
		spectator_timer.Stop();
	}

	protected override void DespawnPlayerObject()
	{
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1" && PlayerObject != null) { var __t = PlayerObject.transform; var __m = __t.FindChild("proxy/model"); var __p = __t.FindChild("proxy"); CW.Port.Log.Info($"[xf] despawn {playerInfo.playerID} frame {CW.Port.GameTime.frameCount} parent {(__t.parent ? __t.parent.name : "-")} root rot {__t.rotation.eulerAngles} local {__t.localRotation.eulerAngles} proxy {__p.rotation.eulerAngles} plocal {__p.localRotation.eulerAngles} model {__m.rotation.eulerAngles} mlocal {__m.localRotation.eulerAngles} parentRot {(__t.parent ? __t.parent.rotation.eulerAngles : Vector3.zero)}"); }   // TEMP-CMDLOG
		FreeToActions = true;
		idle_timer.Stop();
		spectator_timer.Stop();
		assistData.Clear();
		_totalTakenDamage = 0f;
		if ((bool)hitBody)
		{
			hitBody = null;
		}
		if ((bool)animationsThird)
		{
			Utility.FindHierarchy(PlayerTransform, "NPC_Spine1").GetComponent<DamageX>().Armor = false;
			Utility.FindHierarchy(PlayerTransform, "NPC_Pelvis").GetComponent<DamageX>().Armor = false;
			Utility.FindHierarchy(PlayerTransform, "NPC_Head").GetComponent<DamageX>().Armor = false;
			Utility.FindHierarchy(PlayerTransform, "NPC_R UpperArm").GetComponent<DamageX>().Armor = false;
			Utility.FindHierarchy(PlayerTransform, "NPC_L UpperArm").GetComponent<DamageX>().Armor = false;
			Utility.FindHierarchy(PlayerTransform, "NPC_Head").GetComponent<DamageX>().X = 10f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L Calf ").GetComponent<DamageX>().X = 0.6f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L Thigh").GetComponent<DamageX>().X = 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Calf ").GetComponent<DamageX>().X = 0.6f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Thigh").GetComponent<DamageX>().X = 0.8f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L UpperArm").GetComponent<DamageX>().X = 0.7f;
			Utility.FindHierarchy(PlayerTransform, "NPC_L Forearm").GetComponent<DamageX>().X = 0.5f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R UpperArm").GetComponent<DamageX>().X = 0.7f;
			Utility.FindHierarchy(PlayerTransform, "NPC_R Forearm").GetComponent<DamageX>().X = 0.5f;
		}
		var __obj = PlayerObject;   // TEMP-CMDLOG
		base.DespawnPlayerObject();
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1" && __obj != null) { var __t = __obj.transform; var __m = __t.FindChild("proxy/model"); CW.Port.Log.Info($"[xf] after-pool-despawn {playerInfo.playerID} frame {CW.Port.GameTime.frameCount} parent {(__t.parent ? __t.parent.name : "-")} root {__t.rotation.eulerAngles} local {__t.localRotation.eulerAngles} model {__m.rotation.eulerAngles} mlocal {__m.localRotation.eulerAngles}"); }   // TEMP-CMDLOG
	}

	protected override void SpawnPlayerObject(Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
		DespawnPlayerObject();
		PlayerObject = SingletoneForm<PoolManager>.Instance["server_player"].Spawn();
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") { var __t = PlayerObject.transform; var __m = __t.FindChild("proxy/model"); var __p = __t.FindChild("proxy"); CW.Port.Log.Info($"[xf] spawn-before-parent {playerInfo.playerID} frame {CW.Port.GameTime.frameCount} parent {(__t.parent ? __t.parent.name : "-")} root rot {__t.rotation.eulerAngles} local {__t.localRotation.eulerAngles} proxy {__p.rotation.eulerAngles} plocal {__p.localRotation.eulerAngles} model {__m.rotation.eulerAngles} mlocal {__m.localRotation.eulerAngles} parentRot {(__t.parent ? __t.parent.rotation.eulerAngles : Vector3.zero)}"); }   // TEMP-CMDLOG
		PlayerTransform.parent = transform;
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") { var __t = PlayerObject.transform; var __m = __t.FindChild("proxy/model"); var __p = __t.FindChild("proxy"); CW.Port.Log.Info($"[xf] spawn-after-parent {playerInfo.playerID} frame {CW.Port.GameTime.frameCount} parent {(__t.parent ? __t.parent.name : "-")} root rot {__t.rotation.eulerAngles} local {__t.localRotation.eulerAngles} proxy {__p.rotation.eulerAngles} plocal {__p.localRotation.eulerAngles} model {__m.rotation.eulerAngles} mlocal {__m.localRotation.eulerAngles} parentRot {(__t.parent ? __t.parent.rotation.eulerAngles : Vector3.zero)}"); }   // TEMP-CMDLOG
		animationsThird = PlayerObject.GetComponentInChildren<AnimationsThird>();
		animationsThird.Init(this);
		mainCamera = animationsThird.GetComponentInChildren<Camera>();
		DamageX[] componentsInChildren = animationsThird.GetComponentsInChildren<DamageX>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].player = this;
		}
		base.SpawnPlayerObject(pos, euler, secondaryIndex, primaryIndex, secondaryMod, primaryMod, secondary_repair_info, primary_repair_info, secondaryMods, primaryMods, weaponKit);
		hitBody = PlayerObject.GetComponent<HitBody>();
		if (Ammo.cPrimary != null)
		{
			fullBag = Ammo.cPrimary.bagSize;
		}
		AddMagOnce = false;
	}

	public void RaycastAll(Ray ray, float time, List<eRaycastHit> hits)
	{
		if (hitBody != null)
		{
			hitBody.RaycastAll(ray, time, hits);
		}
	}

	public void Placement(bool difuse)
	{
		if (UInput.GetKey(UKeyCode.interaction))
		{
			Peer.ServerGame.Placement.StartBeacon(this, difuse);
			Peer.ServerGame.Placement.Advance(this, difuse);
		}
		else
		{
			Peer.ServerGame.Placement.StopBeacon(this, difuse);
		}
	}

	public bool PlayerHit(float damage, float armor_damage, ServerNetPlayer player, BaseWeapon weapon = null)
	{
		if (player == null)
		{
			return false;
		}
		if (IsDeadOrSpectactor)
		{
			return false;
		}
		if (Main.IsTeamGame && !IsTeam(player))
		{
			bool flag = weapon != null;
			if (this != player)
			{
				lastHitted = player;
			}
			if (assistData.Count > 10)
			{
				assistData.Clear();
			}
			if (!assistData.ContainsKey(player))
			{
				assistData.Add(player, new DamageByWeapon
				{
					Damage = damage,
					Type = ((!flag) ? Weapons.none : weapon.type),
					IsModable = (flag && weapon.IsModable)
				});
			}
			else
			{
				assistData[player].Damage += damage;
			}
			_totalTakenDamage += damage;
		}
		else if (this != player)
		{
			lastHitted = player;
		}
		if (!Immortal)
		{
			Armor -= armor_damage;
			Health -= damage;
		}
		float num = 1.3f + Mathf.Min(damage, 200f) * 4f / 100f;
		if (player.playerInfo.skillUnlocked(Skills.stop_ammo))
		{
			num *= 2f;
		}
		if (playerInfo.skillUnlocked(Skills.stopper))
		{
			num /= 2f;
		}
		num = Mathf.Min(num, 4.5f);
		animationsThird.PlayHit();
		foreach (ServerNetPlayer serverNetPlayer in Peer.ServerGame.ServerNetPlayers)
		{
			serverNetPlayer.ToClient("PlayHit", (int)player.ID, (int)ID, Health, Armor, num);
		}
		CW.Bots.BotManager.OnDamaged(this, player, damage);
		return Health < 1f;
	}

	public void Kill(ServerNetPlayer killer, int method, bool headShot, int killedId, string boneToBeWild, Vector3 boneForce, int weaponKills = 0)
	{
		int num = 0;
		num = killer.ID;
		killer.BestWeaponStatistic.GatherStatistic(method);
		CW.Bots.BotManager.OnKilled(this, killer, headShot);
		if (Main.IsTargetDesignation && Peer.ServerGame.MatchState == MatchState.round_going)
		{
			Peer.ServerGame.Placement.StopBeacon(this, !IsTeam(Main.GameModeInfo.isBearPlacement));
		}
		DespawnPlayerObject();
		KillPlayer();
		ToClient("KillFromServer", boneToBeWild, boneForce);
		Peer.ServerGame.KillInfo(num, method, headShot, killedId, boneToBeWild, boneForce, weaponKills);
	}

	public void RaiseWtask(int index, int count, bool farmDetected = false)
	{
		ToClient("RaiseWtaskFromServer", index, count, farmDetected);
	}

	public void RaiseAchievement(int index, int count, int money, bool farmDetected = false)
	{
		if (money >= 0)
		{
			stats.achivCR += money;
		}
		ToClient("RaiseAchievementFromServer", index, count, farmDetected);
		if (count == userInfo.achievementsInfos[index].count)
		{
			Peer.ServerGame.EventMessage(Nick, ChatInfo.gameflow_message, Language.PlayerGainedAchivment + " " + userInfo.achievementsInfos[index].name.ToLower());
		}
	}

	public void RaiseContract(ContractTaskType difficulty, int taskCount, bool farmDetected = false)
	{
		ToClient("RaiseContractFromServer", (int)difficulty, taskCount, farmDetected);
	}

	public void ArmStreak(ArmstreakEnum armStreak)
	{
		stats.armstreaksEarned++;
		if (armStreak == ArmstreakEnum.mortar)
		{
			playerInfo.hasMortar = true;
		}
		if (armStreak == ArmstreakEnum.sonar)
		{
			playerInfo.hasSonar = true;
		}
		if (armStreak == ArmstreakEnum.grenade)
		{
			ammo.state.grenadeCount++;
		}
		ToClient("ArmStreakFromServer", (int)armStreak);
	}

	public void KillInfo(int killerId, int method, bool headShot, int killedId, string boneToBeWild, Vector3 boneForce, int weaponKills)
	{
		ToClient("KillInfoFromServer", killerId, method, headShot, killedId, boneToBeWild, boneForce, weaponKills);
	}

	public void KillStreak(KillStreakEnum killStreak)
	{
		ToClient("KillStreakFromServer", (int)killStreak);
	}

	public void CaptureScreen(string reporterNick, int reporterID)
	{
		ToClient("CaptureScreenFromServer", reporterNick, reporterID);
	}

	public void AddExpClean(float exp)
	{
		float num = 0f;
		float num2 = 0f;
		num = UserInfo.currentXP.Value + stats.obtainedXP;
		num2 = UserInfo.currentXP.Value + stats.obtainedXP + exp;
		stats.obtainedXP += exp;
		if (stats.obtainedXP < 0f)
		{
			stats.obtainedXP = 0f;
		}
		if (ServerVars.canFarmTasksCached || UserInfo.currentLevel < 10)
		{
			ContractsEngine.OnEarnExp(this, Peer.Info.GameMode, (int)exp, (int)stats.obtainedXP, (Maps)Main.HostInfo.MapIndex);
		}
		ToClient("ExpFromServer", num2, exp, 0);
		if (UserInfo.getLevel(num2) == UserInfo.getLevel(num))
		{
			return;
		}
		int level = playerInfo.level;
		playerInfo.level = UserInfo.getLevel(num2);
		int num3 = playerInfo.level - level;
		for (int i = level + 1; i < playerInfo.level + 1; i++)
		{
			if (UserInfo.skillUnlocked(Skills.car_sp) && i % 5 == 0)
			{
				num3++;
			}
		}
		stats.obtainedSP += num3;
		ToClient("LevelUpFromServer", num2, UserInfo.SP.Value + stats.obtainedSP, num3);
	}

	public float Exp(float exp, float bonusExp = 0f, bool useExpMult = true)
	{
		if ((!ServerVars.canFarmExpCached && userInfo.currentLevel > 9) || UserInfo == null)
		{
			return 0f;
		}
		if (Peer.HardcoreMode)
		{
			exp *= CVars.g_hardcorexpCoef;
		}
		float num = stats.obtainedXP + UserInfo.currentXP.Value;
		if (Main.IsTeamElimination)
		{
			if (Peer.Info.TestVip)
			{
				if (Peer.ServerGame.Vip != null && Peer.ServerGame.Vip.IsTeam(this))
				{
					exp *= Mathf.Max(1f, Peer.ServerGame.Vip.LifeTimeExpCoef);
				}
			}
			else if (BIT.AND((int)playerInfo.buffs, 65536) && exp > 0f)
			{
				exp *= CVars.g_isDefenderExpMult;
			}
		}
		if (BIT.AND((int)playerInfo.buffs, 16777216) && exp > 0f)
		{
			exp *= CVars.g_ClanLeaderExpBuffMult;
		}
		if (exp > 0f)
		{
			float num2 = 1f;
			bool flag = Environment.StackTrace.IndexOf("kill", StringComparison.OrdinalIgnoreCase) >= 0;
			if (UserInfo.skillUnlocked(Skills.car_health) && Health > 0f && Health < 20f && flag)
			{
				num2 = (1f - Health / 20f) * 1.1f + 1.1f;
			}
			exp = num2 * exp * CVars.g_globalExpMult * Main.GameModeInfo.expCoef * (float)expMult;
			bonusExp = num2 * bonusExp * CVars.g_globalExpMult * Main.GameModeInfo.expCoef * (float)expMult;
		}
		else if (num + exp + bonusExp < UserInfo.minXP(num))
		{
			exp = UserInfo.minXP(num) - num;
			bonusExp = 0f;
		}
		stats.obtainedXP = stats.obtainedXP + exp + bonusExp;
		if (stats.obtainedXP < 0f)
		{
			stats.obtainedXP = 0f;
		}
		float num3 = num + exp + bonusExp;
		if (ServerVars.canFarmTasksCached || UserInfo.currentLevel < 10)
		{
			ContractsEngine.OnEarnExp(this, Peer.Info.GameMode, (int)(exp + bonusExp), (int)stats.obtainedXP, (Maps)Main.HostInfo.MapIndex);
		}
		ToClient("ExpFromServer", num3, exp, bonusExp);
		if (UserInfo.getLevel(num3) != UserInfo.getLevel(num))
		{
			int level = playerInfo.level;
			playerInfo.level = UserInfo.getLevel(num3);
			int num4 = playerInfo.level - level;
			for (int i = level + 1; i < playerInfo.level + 1; i++)
			{
				if (UserInfo.skillUnlocked(Skills.car_sp) && i % 5 == 0)
				{
					num4++;
				}
			}
			stats.obtainedSP += num4;
			ToClient("LevelUpFromServer", num3, UserInfo.SP.Value + stats.obtainedSP, num4);
		}
		return exp + bonusExp;
	}

	public void AddAttacker(int id)
	{
		ToClient("AddAttackerFromServer", id);
	}

	public void MatchStart()
	{
		hightlitedPlayers.Clear();
		playerInfo.hasSonar = false;
		playerInfo.hasMortar = false;
		stats = new Stats(forceInit: true);
		ToClient("MatchStartFromServer");
	}

	public void MatchEndLeague(string json)
	{
		ToClient("MatchEndFromServer", Encoding.UTF8.GetBytes(json));
	}

	public void MatchEnd(MatchResultData data)
	{
		BestWeaponStatistic.Clear();
		DespawnPlayerObject();
		KillPlayer();
		hightlitedPlayers.Clear();
		if (playerInfo.skillUnlocked(Skills.car_expbonus2) && playerInfo.killCount > 4)
		{
			float num = 0f;
			MatchResultPlayerData[] players = data.players;
			foreach (MatchResultPlayerData matchResultPlayerData in players)
			{
				if ((int)playerInfo.userID != matchResultPlayerData.userID)
				{
					num += (float)matchResultPlayerData.expa;
				}
			}
			num *= 0.015f;
			if (num >= 1f)
			{
				Exp(Godot.Mathf.RoundToInt(num), 0f);
				data.tax = Godot.Mathf.RoundToInt(num);
			}
		}
		if (!IsSpectactor)
		{
			if (Peer.HardcoreMode)
			{
				stats.timeHardcore += (int)(Peer.ServerGame.ServerTime - stats.timeStart);
			}
			stats.timeOnline += (int)(Peer.ServerGame.ServerTime - stats.timeStart);
			stats.timeStart = Peer.ServerGame.ServerTime;
			try
			{
				ContractsEngine.ClearPointsAtEarnExpMatch(this);
				ContractsEngine.OnEarnExpShowAtMatchEnd(this);
				ContractsEngine.MatchResult(this, Peer.Info.GameMode, matchInfo, (Maps)Main.HostInfo.MapIndex);
				AchievementsEngine.OnlineTime(this, userInfo.userStats.timeOnline + stats.timeOnline);
				AchievementsEngine.MatchResult(this, Peer.Info.GameMode, matchInfo, playerInfo.deathCount == 0);
				AchievementsEngine.ArmoryUnlock(this);
				AchievementsEngine.WtaskComplete(this);
			}
			catch (Exception e)
			{
				Console.exception(e);
			}
			if (Main.UserInfo.Permission >= EPermission.Admin)
			{
				SaveProfile();
			}
		}
		MatchResultData obj = new MatchResultData(data, this);
		ToClient("MatchEndFromServer", Encoding.UTF8.GetBytes(obj.ToJSON()));
	}

	public void RoundStart()
	{
		victimList.Clear();
		DespawnPlayerObject();
		KillPlayer();
		ToClient("RoundStartFromServer");
	}

	public void RoundEnd()
	{
		DespawnPlayerObject();
		KillPlayer();
		ToClient("RoundEndFromServer");
	}

	public void BearWins(bool bearWins)
	{
		if (IsBear)
		{
			stats.IsWinner = (bearWins ? 1 : (-1));
		}
		else
		{
			stats.IsWinner = ((!bearWins) ? 1 : (-1));
		}
		ToClient("BearWinsFromServer", bearWins);
	}

	public void EnablePlacement(PlacementType pointType)
	{
		ToClient("EnablePlacementFromServer", (int)pointType);
	}

	public void DisablePlacement()
	{
		ToClient("DisablePlacementFromServer");
	}

	public void Radio(RadioEnum radio)
	{
		ToClient("RadioFromServer", (int)radio);
	}

	public void EventMessage(string nick, ChatInfo info, string msg)
	{
		ToClient("GameEventMessageFromServer", nick, (int)info, msg);
	}

	public void TacticalExplosion(Vector3 pos, int placementType)
	{
		ToClient("TacticalExplosionFromServer", pos, placementType);
	}

	public void Explosion(Vector3 pos)
	{
		try
		{
			ToClient("ExplosionFromServer", pos);
		}
		catch (Exception)
		{
			CW.Port.Log.Warning("PlayerExited while he killing by mortar");
		}
	}

	public void MortarExplosion(Vector3[] poses)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		Dictionary<string, object>[] array = new Dictionary<string, object>[poses.Length];
		for (int i = 0; i < poses.Length; i++)
		{
			array[i] = new Dictionary<string, object>();
			eVector3 eVector4 = new eVector3(poses[i]);
			eVector4.Convert(array[i], isWrite: true);
		}
		dictionary.Add("data", array);
		ToClient("MortarExplosionFromServer", ArrayUtility.ToJSON(dictionary));
	}

	public void RadioChat()
	{
	}

	public bool IsAssist(ServerNetPlayer player)
	{
		return assistData.Count > 1 && (bool)player && assistData.ContainsKey(player);
	}

	public float AssistInvestment(ServerNetPlayer player, float damage)
	{
		if (player.playerInfo.clanSkillUnlocked(Cl_Skills.cl_train4))
		{
			return 1f;
		}
		return damage / ((!(_totalTakenDamage > 0f)) ? damage : _totalTakenDamage);
	}

	public void TransferAssistKill(ServerNetPlayer player)
	{
		bool flag = false;
		try
		{
			foreach (KeyValuePair<ServerNetPlayer, DamageByWeapon> assistDatum in assistData)
			{
				if (player == null || assistDatum.Key == null || assistDatum.Key.Stats == null)
				{
					flag = true;
					break;
				}
				if (!(player == assistDatum.Key) && assistDatum.Value.Type != Weapons.none)
				{
					if ((int)assistDatum.Key.ID != -1)
					{
						assistDatum.Key.Stats.assists++;
						float exp = ((!IsVip) ? 5f : CVars.g_vipassistexp) * AssistInvestment(assistDatum.Key, assistDatum.Value.Damage);
						exp = assistDatum.Key.Exp(exp, assistDatum.Key.GetKillBonus(this));
						AddExpToWeaponForAssist(assistDatum.Key, exp, assistDatum.Value);
						assistDatum.Key.KillStreak(KillStreakEnum.assist);
					}
					else
					{
						flag = true;
					}
				}
			}
		}
		catch (Exception message)
		{
			CW.Port.Log.Info(message);
			assistData.Clear();
		}
		if (flag)
		{
			assistData.Clear();
		}
	}

	/// Makes this freshly spawned server player a bot: a profile-less player the server owns (the virtual network
	/// player: no connection, ToClient is a no-op while remoteClientLoaded is false). Replaces LoadProfile/OnJsonLoaded/
	/// OnCustomizationLoaded for a human; never saves (UserInfo.ProfileLoaded stays false).
	public void InitBot(string nick, int level, int weaponKit)
	{
		IsBot = true;
		UserInfo.userID = IDUtil.BotID;
		UserInfo.nick = nick;
		try
		{
			UserInfo.Mastering.Initialize("{}");
			playerInfo.Camouflages = ArrayUtility.ToJSON(UserInfo.Mastering.Camouflages);
		}
		catch (Exception e)
		{
			CW.Port.Log.Warning("[bots] mastering init: " + e.Message);
			playerInfo.Camouflages = "{}";
		}
		playerInfo.userID = IDUtil.BotID;
		playerInfo.level = level;
		playerInfo.Nick = nick;
		playerInfo.NickColor = UserInfo.nickColor;
		playerInfo.IsSuspected = false;
		playerInfo.clanTag = string.Empty;
		playerInfo.skillsInfos = UserInfo.skillArray;
		playerInfo.playerClass = UserInfo.playerClass;
		playerInfo.clanSkillsInfos = new bool[0];
		playerInfo.isModerator = false;
		playerInfo.loading = 100;
		playerInfo.buffs &= ~Buffs.db_load;
		WeaponKit = weaponKit;
		Stats = new Stats(forceInit: true);
		// the lifetime stats a profile load fills (the kill path reads userStats.weaponKills[weapon])
		UserInfo.userStats = new Stats(forceInit: true);
		_keepaliveTimer = float.MaxValue;
		Peer.ServerGame.AddPlayer(this);
		CW.Port.Invokes.CancelInvoke(GetComponent<PoolItem>(), "Despawn");
		Peer.ServerGame.EventMessage(playerInfo.Nick, ChatInfo.network_message, Language.PlayerConnected);
		CanSpawn = true;
		FreeToActions = true;
	}

	/// the bot's loadout (what ChooseAmmunitionFromClient sets for a human, without the unlock checks: bots own no items)
	public void SetBotLoadout(int primaryIndex, int secondaryIndex, int weaponKit)
	{
		PrimaryIndex = primaryIndex;
		SecondaryIndex = secondaryIndex;
		PrimaryMod = false;
		SecondaryMod = false;
		PrimaryMods = string.Empty;
		SecondaryMods = string.Empty;
		WeaponKit = weaponKit;
	}

	/// every kick / disconnect path of a bot ends here. The human paths would close the "virtual" connection, which is
	/// the listen host's own connection: eNetwork.CloseConnection(virtual) shuts the whole server down.
	public void BotRemove(string reason)
	{
		if (!IsBot || _disconnecting)
		{
			return;
		}
		_disconnecting = true;
		CW.Bots.BotManager.OnBotRemoved(this);
		try
		{
			DespawnPlayerObject();
			KillPlayer();
		}
		catch (Exception e)
		{
			CW.Port.Log.Info(e);
		}
		Peer.ServerGame.RemovePlayer(this);
		DisableViews();
		DestroyViews();
		if (!string.IsNullOrEmpty(playerInfo?.Nick))
		{
			Peer.ServerGame.EventMessage(playerInfo.Nick, ChatInfo.network_message, Language.PlayerDisconnected);
		}
		PoolManager.Despawn(gameObject);
		FreeToActions = true;
		actions.Clear();
	}

	public override void CallFixedUpdate()
	{
		if (!Main.IsRoundedGame && Peer.ServerGame.MatchState == MatchState.round_going && spectator_timer.Elapsed > 300f)
		{
			KickByIdle = true;
		}
		playerInfo.ping = eNetwork.Ping(networkPlayer);
		if (IsSpectactor)
		{
			return;
		}
		ClassArray<PlayerCmd> classArray = UC.Pop();
		PlayerCmd playerCmd = null;
		int length = classArray.Length;
		if (length > 0)
		{
			for (int i = 0; i < length; i++)
			{
				playerCmd = classArray[i];
				if (controller != null)
				{
					controller.state.euler = playerCmd.euler;
				}
				playerInfo.packetLatency = playerCmd.packetLatency;
				playerInfo.number = playerCmd.number;
				if (Peer.ServerGame.MatchState == MatchState.round_going)
				{
					if (!idle_timer.Enabled && Main.IsGameLoaded)
					{
						idle_timer.Start();
						cached_cmd.Clone(playerCmd);
					}
					else if (idle_timer.Elapsed > 10f && (cached_cmd.buttons != playerCmd.buttons || cached_cmd.euler != playerCmd.euler))
					{
						idle_timer.Start();
						cached_cmd.Clone(playerCmd);
					}
					if (idle_timer.Elapsed > 90f)
					{
						KickByIdle = true;
					}
				}
				UInput.Load(playerCmd.buttons);
				if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") CW.Port.Log.Info($"[load] {CW.Port.GameTime.fixedTime:R} {name} in {UInput.GetHashCode()} cmd {playerCmd.number} buttons {playerCmd.buttons} alive {IsAlive} obj {IsPlayerObject}");   // TEMP-CMDLOG
				CheatButtons = 0;
				CheatButtons |= playerCmd.CheatButtons;
				base.CallFixedUpdate();
				if (IsDeadOrSpectactor)
				{
					break;
				}
				if (Main.IsTargetDesignation && (bool)Peer.ServerGame.Placement && InPlacementZone)
				{
					Placement(IsBear ^ Main.GameModeInfo.isBearPlacement);
				}
			}
		}
		if (Peer.ServerGame.MatchState == MatchState.round_going)
		{
			if (length == 0 && !idle_timer.Enabled)
			{
				idle_timer.Start();
			}
			if (!Main.IsTargetDesignation && !IsAlive && idle_timer.Elapsed > 90f)
			{
				KickByIdle = true;
			}
		}
		if (playerInfo.ping >= Globals.I.BadPing && _pingTime < 0f)
		{
			_pingTime = (CW.Port.GameTime.realtimeSinceStartup);
		}
		else if (playerInfo.ping < Globals.I.BadPing)
		{
			_pingTime = -1f;
		}
		else if (_pingTime + 5f < (CW.Port.GameTime.realtimeSinceStartup))
		{
			KickByPing = true;
		}
	}

	public override void CallLateUpdate()
	{
		if (FreeToActions && actions.Count > 0)
		{
			FreeToActions = false;
			actions.Dequeue()();
		}
		base.CallLateUpdate();
		if (IsAlive && IsPlayerObject)
		{
			hitBody.Add(Peer.ServerGame.ServerTime);
			if (BIT.AND((int)playerInfo.buffs, 4))
			{
				playerInfo.buffs -= 4;
			}
			if (Immortal)
			{
				playerInfo.buffs |= Buffs.immortal;
			}
			if (BIT.AND((int)playerInfo.buffs, 64))
			{
				playerInfo.buffs -= 64;
			}
			if ((UserInfo.skillUnlocked(Skills.car_night) || UserInfo.skillUnlocked(Skills.car_night2)) && Peer.ServerGame.is_night)
			{
				playerInfo.buffs |= Buffs.is_night;
			}
			if (BIT.AND((int)playerInfo.buffs, 8))
			{
				playerInfo.buffs -= 8;
			}
			float num = 0f;
			if (UserInfo.skillUnlocked(Skills.regen1))
			{
				num = 40f;
			}
			if (UserInfo.skillUnlocked(Skills.regen2))
			{
				num = 60f;
			}
			if (num > 0f && Health < num)
			{
				if (regen.Enabled)
				{
					if (regen.Elapsed > 0.33f)
					{
						Health++;
						if (Health > num)
						{
							Health = num;
						}
						regen.Stop();
					}
				}
				else
				{
					regen.Start();
				}
				playerInfo.buffs |= Buffs.health_boost;
			}
			if (!addHealthOnceByLife && BIT.AND((int)playerInfo.buffs, 33554432))
			{
				addHealthOnceByLife = true;
				Health += 20f;
			}
			if (BIT.AND((int)playerInfo.buffs, 67108864) && Health < 75f)
			{
				if (regen.Enabled)
				{
					if (regen.Elapsed > ((UserInfo.ClanRole <= Role.officer) ? 1f : 2f))
					{
						Health += 5f;
						if (Health >= 75f)
						{
							Health = 75f;
						}
						regen.Stop();
					}
				}
				else
				{
					regen.Start();
				}
			}
			if (!BIT.AND((int)playerInfo.buffs, 134217728) || AddMagOnce || !Ammo.CurrentWeapon.IsPrimary || Ammo.CurrentWeapon.state.bagSize < fullBag)
			{
			}
			if (!setDamageWeaponReducer)
			{
				if (BIT.AND((int)playerInfo.buffs, 268435456))
				{
					setDamageWeaponReducer = true;
					CVars.g_DamageWeaponReducer *= 0.5f;
				}
				else
				{
					CVars.g_DamageWeaponReducer = 1f;
				}
			}
			if (Peer.HardcoreMode && Health < 10f && IsAlive)
			{
				playerInfo.buffs |= Buffs.bleed;
				if (Health < 1f)
				{
					if (BIT.AND((int)playerInfo.buffs, 2097152))
					{
						playerInfo.buffs -= 2097152;
					}
					if (lastHitted != null)
					{
						lastHitted.Stats.SafeKill(lastHitted, HeadShot: false, LongShot: false, this, WeaponNature.knife);
						Kill(lastHitted, lastHitted.WeaponEquipedIndex, headShot: false, ID, "legs", Vector3.zero, (lastHitted.WeaponEquipedIndex < lastHitted.Stats.weaponKills.Length) ? lastHitted.Stats.weaponKills[lastHitted.WeaponEquipedIndex] : 0);
					}
					else
					{
						Stats.Suicide(this);
						Kill(this, 123, headShot: false, ID, "legs", Vector3.zero);
					}
				}
				else if (BleedingTimer.Enabled && IsAlive)
				{
					if (BleedingTimer.Elapsed > 2f)
					{
						Health--;
						BleedingTimer.Stop();
					}
				}
				else
				{
					BleedingTimer.Start();
				}
			}
			if (BIT.AND((int)playerInfo.buffs, 128))
			{
				playerInfo.buffs -= 128;
			}
			if (vip)
			{
				playerInfo.buffs |= Buffs.VIP;
			}
		}
		if (playerInfo != null)
		{
			playerInfo.temporaryBuff = (Buffs)0;
		}
		if (isAutoBallanced)
		{
			autoBallanceTimer -= CW.Port.GameTime.deltaTime;
			if (autoBallanceTimer < 0f)
			{
				isAutoBallanced = false;
				autoBallanceTimer = 60f;
			}
		}
		_keepaliveTimer -= CW.Port.GameTime.deltaTime;
		if (_keepaliveTimer < 0f && _acEmu == 0 && !_disconnecting && !IsBot && CW.Dev.DevFlags.AntiCheatServer != "0")
		{
			// the 5 s player timer, with the value the live servers check: 0 = flagged client or no anti-cheat at all
			// (the port without the counter was dropped 5.1 s after OpenConnectionFinished, reproduced 2026-11-30).
			// PlayerDisconnected is the game's own leave path (defers the teardown out of BaseServerGame's player loop).
			CW.Port.Log.Warning("[ac] dropping " + UserInfo?.nick + ": anti-cheat counter is 0");
			_keepaliveDisconnected = true;
			PlayerDisconnected(Language.ServerDisconnetKeepAliveError);
		}
	}

	private void AddExpToWeaponForAssist(ServerNetPlayer player, float exp, DamageByWeapon weapon)
	{
		stats.AddExpToWeapon(player, weapon.Type, weapon.IsModable, exp);
	}
}
