using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Assets.Scripts.Game;
using LeagueSystem;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseServerGame")]
internal class BaseServerGame : BaseGame
{
	protected List<ServerNetPlayer> serverNetPlayers = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> loadNetPlayers = new List<ServerNetPlayer>();

	protected List<ServerEntity> serverEntities = new List<ServerEntity>();

	public List<ServerEntity> ServerEntities => serverEntities;

	public int iBearCount;

	public int iUsecCount;

	private int bearWeight;

	private int usecWeight;

	private List<ServerNetPlayer> bearList = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> usecList = new List<ServerNetPlayer>();

	private List<int> bearClanIdList = new List<int>();

	private List<int> usecClanIdList = new List<int>();

	private int newEntityID;

	private float matchStartTime;

	private int matches = CVars.n_maxMatches;

	private eTimer matchesTimer = new eTimer();

	public bool is_night;

	private BaseNetPlayer VIP;

	private PlayerType bearVIP = PlayerType.spectactor;

	private int indexBuffGiver = -1;

	protected int ClanBuffComposite;

	private Slot slot = new Slot();

	private DoOnce _delayedMatchStart = new DoOnce();

	private float _refreshAllLoadedTimer;

	private Timer _leagueMatchStartTimer = new Timer();

	public bool isRated
	{
		get
		{
			if (HumanPlayerCount >= Main.GameModeInfo.playersRequiredForExp)
			{
				return true;
			}
			return false;
		}
	}

	public bool tasksEnabled => HumanPlayerCount >= Main.GameModeInfo.playersRequiredForTasks;

	/// players in a team, bots not counted: experience and tasks need enough humans (bots must not be farmable)
	public int HumanPlayerCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				if (!(serverNetPlayers[i] == null) && !serverNetPlayers[i].IsSpectactor && !serverNetPlayers[i].IsBot)
				{
					num++;
				}
			}
			return num;
		}
	}

	/// a server player for a bot (CW.Bots.BotManager): AddPlayer without the profile load; the caller runs InitBot
	public ServerNetPlayer SpawnBotPlayer()
	{
		if (!slot.HaveSlot)
		{
			return null;
		}
		ServerNetPlayer component = SingletoneForm<PoolManager>.Instance["server_user"].Spawn().GetComponent<ServerNetPlayer>();
		component.transform.parent = transform;
		component.GetComponent<PoolItem>().AutoDespawn(60f);
		component.InitializeNetwork(new ServerCmdCollector(), GameNet.AllocateViewId(), GameNet.AllocateViewId(), slot.Spawn());
		component.guid = "bot";
		component.IsBot = true;
		component.CreateViews();
		component.DisableViews();
		component.UserInfo.userID = IDUtil.BotID;
		component.playerInfo.playerID = Peer.ServerGame.NextEntityID;
		component.playerInfo.userID = IDUtil.BotID;
		loadNetPlayers.Add(component);
		return component;
	}

	public bool IsFull => PlayerCount >= Main.HostInfo.MaxPlayers;

	protected int PlayerCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				if (!(serverNetPlayers[i] == null) && !serverNetPlayers[i].IsSpectactor)
				{
					num++;
				}
			}
			return num;
		}
	}

	protected int SpectactorCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				if (serverNetPlayers[i] != null && serverNetPlayers[i].IsSpectactor)
				{
					num++;
				}
			}
			return num;
		}
	}

	public int AllPlayersCount => serverNetPlayers.Count + loadNetPlayers.Count;

	public bool HaveSlot
	{
		get
		{
			if (PlayerCount >= Main.HostInfo.MaxPlayers)
			{
				return false;
			}
			if (SpectactorCount >= Mathf.Max(Main.HostInfo.MaxPlayers - PlayerCount, 0) + Main.HostInfo.MaxPlayers / 3)
			{
				return false;
			}
			if (AllPlayersCount >= 30)
			{
				return false;
			}
			return slot.HaveSlot;
		}
	}

	public string HaveSlotText
	{
		get
		{
			if (PlayerCount >= Main.HostInfo.MaxPlayers)
			{
				return Language.ServerFullPlayers;
			}
			if (SpectactorCount >= Mathf.Max(Main.HostInfo.MaxPlayers - PlayerCount, 0) + Main.HostInfo.MaxPlayers / 3)
			{
				return Language.ServerFullSpec;
			}
			if (AllPlayersCount >= 30)
			{
				return Language.ServerFullSlot;
			}
			return (!slot.HaveSlot) ? Language.ServerFullSlot : Language.ServerSlotAvaliable;
		}
	}

	public int NextEntityID => newEntityID++;

	public List<ServerNetPlayer> ServerNetPlayers => serverNetPlayers;

	public List<ServerNetPlayer> LoadingNetPlayers => loadNetPlayers;

	protected bool OnMatchesEnded
	{
		get
		{
			if (matchesTimer.Elapsed > CVars.g_matchMaxTime)
			{
				matches = 0;
			}
			if (matches <= 0)
			{
				return true;
			}
			return false;
		}
	}

	public virtual bool BearWin => false;

	public virtual bool DeadHeat => false;

	public virtual bool NeedAdditionalRound => false;

	public bool StopOnAllExit
	{
		get
		{
			bool flag = true;
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
				if (!serverNetPlayer.IsSpectactor || !serverNetPlayer.IsLoadingFinished)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				RoundPreEnd();
				RoundEnd();
				MatchEnd();
			}
			return flag;
		}
	}

	public BaseNetPlayer Vip => VIP;

	private bool CanStartLeagueMatch => ServerLeagueSystem.AllPlayersReady() && IsAllPlayersLoaded() && ServerLeagueSystem.PlayersCount <= serverNetPlayers.Count && Main.HostInfo.MaxPlayers == serverNetPlayers.Count;

	private void Start()
	{
		ServerLeagueSystem.PlayerListChangedCallback = (Action<int>)Delegate.Combine(ServerLeagueSystem.PlayerListChangedCallback, new Action<int>(ResendDataToClients));
	}

	public override void OnPoolDespawn()
	{
		indexBuffGiver = -1;
		for (int i = 0; i < loadNetPlayers.Count; i++)
		{
			PoolManager.Despawn(loadNetPlayers[i].gameObject);
		}
		loadNetPlayers.Clear();
		for (int j = 0; j < serverNetPlayers.Count; j++)
		{
			PoolManager.Despawn(serverNetPlayers[j].gameObject);
		}
		serverNetPlayers.Clear();
		for (int k = 0; k < serverEntities.Count; k++)
		{
			PoolItem component = serverEntities[k].GetComponent<PoolItem>();
			GetComponent<PoolItem>().Childs.Remove(component);
			SingletoneForm<PoolManager>.Instance[component.name].Despawn(component);
		}
		serverEntities.Clear();
		for (int l = 0; l < transform.GetChildCount(); l++)
		{
			PoolManager.Despawn(transform.GetChild(l).gameObject);
		}
		newEntityID = 0;
		matchStartTime = 0f;
		matches = CVars.n_maxMatches;
		matchesTimer = new eTimer();
		is_night = false;
		VIP = null;
		bearVIP = PlayerType.spectactor;
		slot = new Slot();
		base.OnPoolDespawn();
	}

	[Obfuscation(Exclude = true)]
	private void ClearState()
	{
		if (ServerLeagueSystem.Enabled)
		{
			ServerLeagueSystem.Clear();
		}
		state = MatchState.stoped;
		CW.Port.Routine.StopAll(this);
	}

	private async CW.Port.Routine DisconnectAll(float time)
	{
		await CW.Port.Wait.Seconds(time);
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].DelayDisconnect(5f);
		}
		for (int j = 0; j < LoadingNetPlayers.Count; j++)
		{
			LoadingNetPlayers[j].DelayDisconnect(5f);
		}
		CW.Port.Invokes.Invoke(this, "ClearState", 20f);
		await CW.Port.Wait.Frame;
	}

	public bool StopOnQuit()
	{
		if (matches == IDUtil.NoID2)
		{
			return true;
		}
		if (OnMatchesEnded)
		{
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				serverNetPlayers[i].QuitFromClient(Language.ServerRestarted);
			}
			matches = IDUtil.NoID2;
			Main.Quit();
			return true;
		}
		return false;
	}

	public void PlayerConnected()
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].EnableViews();
		}
		for (int j = 0; j < loadNetPlayers.Count; j++)
		{
			loadNetPlayers[j].DisableViews();
		}
	}

	public void PlayerConnectedOverheaded()
	{
		NetView[] array = NetView.All;
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			for (int j = 0; j < array.Length; j++)
			{
				array[j].SetScope(GameNet.Connections[i], relevancy: false);
			}
		}
		PlayerConnected();
	}

	public override void Serialize(eNetworkStream stream)
	{
		try
		{
			List<ServerNetPlayer> list = new List<ServerNetPlayer>(serverNetPlayers);
			ArrayUtility.SerializeList(stream, list);
			ArrayUtility.SerializeList(stream, serverEntities);
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public virtual Spawn getSpawnPoint(bool isBear)
	{
		return new Spawn();
	}

	public virtual Spawn getSpawnPoint(bool isBear, int ID)
	{
		return new Spawn();
	}

	protected virtual void UpdateMatch()
	{
	}

	public virtual void AloneStart()
	{
		state = MatchState.alone;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].RoundStart();
		}
	}

	public virtual void MatchStart()
	{
		iBearCount = 0;
		iUsecCount = 0;
		bearList.Clear();
		usecList.Clear();
		bearWeight = 0;
		usecWeight = 0;
		matchStartTime = (CW.Port.GameTime.realtimeSinceStartup);
		state = MatchState.match_started;
		if (!ServerLeagueSystem.Enabled && Main.IsTeamGame && Globals.I.BalanceTeamAtStart && usecList.Count + bearList.Count >= 5)
		{
			foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
			{
				if (!serverNetPlayer.IsSpectactor)
				{
					if (serverNetPlayer.PlayerType == PlayerType.bear)
					{
						bearList.Add(serverNetPlayer);
						bearWeight += serverNetPlayer.Weight;
					}
					else
					{
						usecList.Add(serverNetPlayer);
						usecWeight += serverNetPlayer.Weight;
					}
				}
			}
			if (Math.Abs(bearWeight - usecWeight) > 2 * (bearWeight + usecWeight) / (bearList.Count + usecList.Count))
			{
				BalanceTeam();
			}
		}
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].MatchStart();
		}
		Console.print("MATCH START");
	}

	public virtual void OnMatchEndAppyToPlayer(ServerNetPlayer player)
	{
		if (is_night && player.UnlockSkill(Skills.car_night2))
		{
			player.AddExpClean(player.ObtainedExp * 0.3f);
		}
	}

	public virtual void MatchEnd()
	{
		if (iBearCount == 0)
		{
			bearWinCount = 0;
			usecWinCount++;
		}
		if (iUsecCount == 0)
		{
			bearWinCount++;
			usecWinCount = 0;
		}
		matches--;
		if (SingletoneForm<ServerManagerCommunicator>.Instance != null)
		{
			SingletoneForm<ServerManagerCommunicator>.Instance.SendMatchesLeftCount(matches);
		}
		bearWeight = 0;
		usecWeight = 0;
		if (bearList != null)
		{
			bearList.Clear();
		}
		if (usecList != null)
		{
			usecList.Clear();
		}
		if (bearClanIdList != null)
		{
			bearClanIdList.Clear();
		}
		if (usecClanIdList != null)
		{
			usecClanIdList.Clear();
		}
		if (OnMatchesEnded)
		{
			if (!ServerLeagueSystem.Enabled)
			{
				Peer.ServerGame.EventMessage(string.Empty, ChatInfo.notify_message, Language.ServerRestarting);
			}
			Peer.IsHidden = true;
			Peer.IsClosing = true;
		}
		_delayedMatchStart.Clear();
		_leagueMatchStartTimer.Stop();
		state = MatchState.match_result;
		ClearEntities();
		if (serverNetPlayers.Count == 0 && !ServerLeagueSystem.Enabled)
		{
			return;
		}
		MatchResultData matchResultData = new MatchResultData();
		MatchResultPlayerData[] array = new MatchResultPlayerData[serverNetPlayers.Count];
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			OnMatchEndAppyToPlayer(serverNetPlayers[i]);
			array[i] = new MatchResultPlayerData(serverNetPlayers[i]);
			matchResultData.gameTotalKills += array[i].killCount;
			matchResultData.gameTotalDeaths += array[i].deathCount;
			if (ServerLeagueSystem.Enabled)
			{
				ServerLeagueSystem.AddPlayerStats(serverNetPlayers[i].UserID.ToString(), serverNetPlayers[i].Stats);
				serverNetPlayers[i].UserInfo.userStats.AddDelta(serverNetPlayers[i].Stats);
			}
		}
		matchResultData.gameTotalTime = (int)((CW.Port.GameTime.realtimeSinceStartup) - matchStartTime);
		if (serverNetPlayers.Count != 0)
		{
			matchResultData.bestPlayer = Top1InMatch().matchResultData;
			matchResultData.worstPlayer = TopNMinus1InMatch().matchResultData;
			matchResultData.players = array;
		}
		SaveMasteringStats(serverNetPlayers);
		ReportSystem.Instance.SaveSuspects();
		if (ServerLeagueSystem.Enabled)
		{
			ServerLeagueSystem.AddWinPoints(UsecWinCount, BearWinCount);
			ServerLeagueSystem.SaveAtMatchEnd();
			CW.Port.Routine.Start(this, DisconnectAll(10f));
		}
		else
		{
			for (int j = 0; j < serverNetPlayers.Count; j++)
			{
				ServerNetPlayer serverNetPlayer = serverNetPlayers[j];
				serverNetPlayer.MatchEnd(matchResultData);
				if (!IsTeamGame || serverNetPlayer.IsSpectactor)
				{
					continue;
				}
				if (serverNetPlayer.PlayerType == PlayerType.bear)
				{
					serverNetPlayer.ToClient("ChooseTeamFromServer", 1);
					serverNetPlayer.PlayerType = PlayerType.usec;
					usecWeight += serverNetPlayer.Weight;
					if (usecList != null)
					{
						usecList.Add(serverNetPlayer);
					}
					if (usecClanIdList != null && serverNetPlayer.UserInfo.clanID != 0 && !usecClanIdList.Contains(serverNetPlayer.UserInfo.clanID))
					{
						usecClanIdList.Add(serverNetPlayer.UserInfo.clanID);
					}
				}
				else if (serverNetPlayer.PlayerType == PlayerType.usec)
				{
					serverNetPlayer.ToClient("ChooseTeamFromServer", 0);
					serverNetPlayer.PlayerType = PlayerType.bear;
					bearWeight += serverNetPlayer.Weight;
					if (bearList != null)
					{
						bearList.Add(serverNetPlayer);
					}
					if (bearClanIdList != null && serverNetPlayer.UserInfo.clanID != 0 && !bearClanIdList.Contains(serverNetPlayer.UserInfo.clanID))
					{
						bearClanIdList.Add(serverNetPlayer.UserInfo.clanID);
					}
				}
			}
		}
		Console.print("MATCH END (" + matches + ")");
	}

	private void OnApplicationQuit()
	{
		ServerLeagueSystem.SaveAtMatchEnd();
	}

	public void MatchEndLeague(string json)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].MatchEndLeague(json);
		}
	}

	private void BalanceTeam()
	{
		usecClanIdList.Clear();
		bearClanIdList.Clear();
		bearList.Clear();
		usecList.Clear();
		bearWeight = 0;
		usecWeight = 0;
		serverNetPlayers.Sort((ServerNetPlayer p1, ServerNetPlayer p2) => p2.Weight.CompareTo(p1.Weight));
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			bool flag = JoinToBear(serverNetPlayer);
			serverNetPlayer.ToClient("ChooseTeamFromServer", (!flag) ? 1 : 0);
			serverNetPlayer.playerInfo.playerType = ((!flag) ? PlayerType.usec : PlayerType.bear);
			if (flag)
			{
				bearWeight += serverNetPlayer.Weight;
				bearList.Add(serverNetPlayer);
				if (serverNetPlayer.UserInfo.clanID != 0 && !bearClanIdList.Contains(serverNetPlayer.UserInfo.clanID))
				{
					bearClanIdList.Add(serverNetPlayer.UserInfo.clanID);
				}
			}
			else
			{
				usecWeight += serverNetPlayer.Weight;
				usecList.Add(serverNetPlayer);
				if (serverNetPlayer.UserInfo.clanID != 0 && !usecClanIdList.Contains(serverNetPlayer.UserInfo.clanID))
				{
					usecClanIdList.Add(serverNetPlayer.UserInfo.clanID);
				}
			}
		}
	}

	private bool JoinToBear(ServerNetPlayer p)
	{
		bool flag = false;
		bool flag2 = false;
		if (p.UserInfo.clanID != 0 && (bearList.Count > 0 || usecList.Count > 0))
		{
			if (bearClanIdList.Contains(p.UserInfo.clanID) && bearList.Count - usecList.Count <= Globals.I.TeamPlayersOdds)
			{
				flag = true;
			}
			else if (usecClanIdList.Contains(p.UserInfo.clanID) && usecList.Count - bearList.Count <= Globals.I.TeamPlayersOdds)
			{
				flag2 = true;
			}
		}
		if (flag)
		{
			return true;
		}
		if (flag2)
		{
			return false;
		}
		if (bearWeight < usecWeight && usecWeight - bearWeight > Globals.I.TeamWeightOdds)
		{
			return true;
		}
		if (usecWeight < bearWeight && bearWeight - usecWeight > Globals.I.TeamWeightOdds)
		{
			return false;
		}
		return false;
	}

	public virtual void RoundStart()
	{
		state = MatchState.round_going;
		ClearEntities();
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			serverNetPlayer.RoundStart();
		}
		Radio(RadioEnum.round_start);
	}

	public virtual void RoundPreEnd()
	{
		state = MatchState.round_pre_ended;
	}

	public virtual void RoundEnd()
	{
		state = MatchState.round_ended;
		ClearEntities();
		CW.Port.Routine.Stop(this, "MortarExplosionEnum");
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			serverNetPlayer.RoundEnd();
		}
	}

	public virtual void BearWins(bool bearWins)
	{
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			serverNetPlayer.BearWins(bearWins);
		}
	}

	public void AddPlayer(int userID, NetViewId targetID, string guid = "", string hash = "")
	{
		ServerNetPlayer component = SingletoneForm<PoolManager>.Instance["server_user"].Spawn().GetComponent<ServerNetPlayer>();
		component.transform.parent = transform;
		component.GetComponent<PoolItem>().AutoDespawn(60f);
		component.InitializeNetwork(new ServerCmdCollector(), GameNet.AllocateViewId(), targetID, slot.Spawn());
		if (targetID.Owner != GameNet.ServerId)
		{
			component.NetworkPlayer.owner = targetID.Owner;
		}
		component.guid = guid;
		component.CreateViews();
		component.DisableViews();
		component.UserInfo.userID = userID;
		component.playerInfo.playerID = Peer.ServerGame.NextEntityID;
		component.playerInfo.userID = userID;
		loadNetPlayers.Add(component);
		component.Hash = hash;
		component.LoadProfile(FirstTime: true);
	}

	public void AddPlayer(ServerNetPlayer player)
	{
		loadNetPlayers.Remove(player);
		serverNetPlayers.Add(player);
		if (SingletoneForm<ServerManagerCommunicator>.Instance != null)
		{
			SingletoneForm<ServerManagerCommunicator>.Instance.SendCurrentPlayersCount(AllPlayersCount);
		}
	}

	public void RemovePlayer(ServerNetPlayer player)
	{
		slot.Despawn(player.Group);
		if (loadNetPlayers.Contains(player))
		{
			loadNetPlayers.Remove(player);
		}
		if (serverNetPlayers.Contains(player))
		{
			serverNetPlayers.Remove(player);
		}
		if (SingletoneForm<ServerManagerCommunicator>.Instance != null)
		{
			SingletoneForm<ServerManagerCommunicator>.Instance.SendCurrentPlayersCount(AllPlayersCount);
		}
	}

	public void PlayerDisconnected(int player)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!serverNetPlayers[i].NetworkPlayer.IsVirtual && serverNetPlayers[i].NetworkPlayer.owner == player)
			{
				if (ServerLeagueSystem.Enabled)
				{
					ServerLeagueSystem.OnLeave(serverNetPlayers[i].UserID);
				}
				serverNetPlayers[i].DisconnectPlayer();
			}
		}
		for (int j = 0; j < loadNetPlayers.Count && j < serverNetPlayers.Count; j++)
		{
			if (!loadNetPlayers[j].NetworkPlayer.IsVirtual && loadNetPlayers[j].NetworkPlayer.owner == player)
			{
				if (ServerLeagueSystem.Enabled)
				{
					ServerLeagueSystem.OnLeave(serverNetPlayers[j].UserID);
				}
				loadNetPlayers[j].Disconnect();
			}
		}
	}

	public void PlayerDisconnected(ServerNetPlayer player, string reason = "")
	{
		if (reason == string.Empty)
		{
			reason = Language.UserQuited;
		}
		if (CVars.earlyExitSave)
		{
			SaveMasteringStats(new List<ServerNetPlayer> { player });
			player.SaveAndDisconnect(reason);
		}
		else
		{
			player.PlayerDisconnected(reason);
		}
	}

	public void AddEntity(ServerEntity entity)
	{
		serverEntities.Add(entity);
	}

	public void RemoveEntity(ServerEntity entity)
	{
		serverEntities.Remove(entity);
		SingletoneForm<PoolManager>.Instance[entity.name].Despawn(entity.GetComponent<PoolItem>());
	}

	public void ClearEntities()
	{
		for (int i = 0; i < serverEntities.Count; i++)
		{
			SingletoneForm<PoolManager>.Instance[serverEntities[i].name].Despawn(serverEntities[i].GetComponent<PoolItem>());
		}
		serverEntities.Clear();
	}

	public bool CanSpawnAsVIP(BaseNetPlayer player)
	{
		if (VIP == null && this is ServerTeamEliminationGame && (CVars.VIP_test || ((bearVIP == PlayerType.spectactor || player.playerInfo.playerType != bearVIP) && (this as ServerTeamEliminationGame).BearCount() >= CVars.g_VIPRequiredPlayers && (this as ServerTeamEliminationGame).UsecCount() >= CVars.g_VIPRequiredPlayers)))
		{
			VIP = player;
			bearVIP = player.playerInfo.playerType;
			return true;
		}
		return false;
	}

	public void DespawnVIP(BaseNetPlayer player)
	{
		if (!(VIP == player))
		{
			return;
		}
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!(serverNetPlayers[i] == VIP) && !serverNetPlayers[i].IsTeam(VIP) && !serverNetPlayers[i].IsSpectactor)
			{
				serverNetPlayers[i].Exp(20f, 0f);
			}
		}
		VIP = null;
	}

	public void VIPSpawned(BaseNetPlayer player)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!(serverNetPlayers[i] == player))
			{
				if (serverNetPlayers[i].IsTeam(player))
				{
					serverNetPlayers[i].EventMessage(string.Empty, ChatInfo.notify_message, Language.VIPInYourTeam);
				}
				else
				{
					serverNetPlayers[i].EventMessage(string.Empty, ChatInfo.notify_message, Language.VIPInEnemyTeam);
				}
			}
		}
	}

	public void VIPMakeKill(float exp)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!(serverNetPlayers[i] == VIP) && serverNetPlayers[i].IsTeam(VIP) && !serverNetPlayers[i].IsSpectactor)
			{
				serverNetPlayers[i].Exp(exp / 5f, 0f);
			}
		}
	}

	public bool IsPlayerInGame(int playerID)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if ((int)serverNetPlayers[i].ID == playerID)
			{
				return true;
			}
		}
		return false;
	}

	public bool IsUserInGame(int userID)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if ((int)serverNetPlayers[i].UserID == userID)
			{
				return true;
			}
		}
		return false;
	}

	public void EventMessage(string nick, ChatInfo info, string msg)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].EventMessage(nick, info, msg);
		}
	}

	public void KickByUid(int uid, string reason = "")
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if ((int)serverNetPlayers[i].UserID == uid)
			{
				serverNetPlayers[i].PlayerDisconnected(Language.ServerDisconnect + " " + ((!(reason == string.Empty)) ? reason : "(kick)"));
				break;
			}
		}
	}

	public void Kick(int playerID, string reason = "")
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if ((int)serverNetPlayers[i].ID == playerID)
			{
				serverNetPlayers[i].PlayerDisconnected(Language.ServerDisconnect + " " + ((!(reason == string.Empty)) ? reason : "(kick)"));
				break;
			}
		}
	}

	public void RaycastAll(Ray ray, float packetLatency, List<eRaycastHit> hits)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (serverNetPlayer.IsAlive)
			{
				serverNetPlayer.RaycastAll(ray, Peer.ServerGame.ServerTime - packetLatency - CVars.p_interpolateTime, hits);
			}
		}
	}

	public ServerNetPlayer GetPlayer(int playerID)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if ((int)serverNetPlayers[i].ID == playerID)
			{
				return serverNetPlayers[i];
			}
		}
		return null;
	}

	public void AddAttacker(ServerNetPlayer attacker, bool hasSS = false)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (serverNetPlayer == attacker || serverNetPlayer.IsDeadOrSpectactor || attacker.IsDeadOrSpectactor || !((attacker.Position - serverNetPlayer.Position).magnitude < ((!attacker.Ammo.weaponEquiped) ? 30f : attacker.Ammo.CurrentWeapon.hearRadius)) || 1 == 0)
			{
				continue;
			}
			if (IsTeamGame)
			{
				if (attacker.IsBear ^ !serverNetPlayer.IsBear)
				{
					continue;
				}
				if (hasSS)
				{
					if (serverNetPlayer.UserInfo.skillUnlocked(Skills.hear3))
					{
						serverNetPlayer.AddAttacker(attacker.ID);
					}
				}
				else
				{
					serverNetPlayer.AddAttacker(attacker.ID);
				}
				for (int j = 0; j < serverNetPlayers.Count; j++)
				{
					ServerNetPlayer serverNetPlayer2 = serverNetPlayers[j];
					if (serverNetPlayer == serverNetPlayer2 || (attacker.IsBear ^ serverNetPlayer.IsBear))
					{
						continue;
					}
					if (hasSS)
					{
						if (serverNetPlayer2.UserInfo.skillUnlocked(Skills.hear3))
						{
							serverNetPlayer2.AddAttacker(attacker.ID);
						}
					}
					else
					{
						serverNetPlayer2.AddAttacker(attacker.ID);
					}
				}
			}
			else if (hasSS)
			{
				if (serverNetPlayer.UserInfo.skillUnlocked(Skills.hear3))
				{
					serverNetPlayer.AddAttacker(attacker.ID);
				}
			}
			else
			{
				serverNetPlayer.AddAttacker(attacker.ID);
			}
		}
	}

	public void KillInfo(int killerId, int method, bool headShot, int killedId, string boneToBeWild, Vector3 boneForce, int weaponKills)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].KillInfo(killerId, method, headShot, killedId, boneToBeWild, boneForce, weaponKills);
		}
	}

	public void Radio(RadioEnum radio)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].Radio(radio);
		}
	}

	public void Radio(RadioEnum radio, bool IsBear)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (IsTeamGame)
			{
				if (serverNetPlayers[i].IsTeam(IsBear))
				{
					serverNetPlayers[i].Radio(radio);
				}
			}
			else
			{
				serverNetPlayers[i].Radio(radio);
			}
		}
	}

	public void Explosion(Vector3 pos)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].Explosion(pos);
		}
	}

	public void MortarExplosion(ServerNetPlayer player, Vector3 pos)
	{
		if (player == null)
		{
			return;
		}
		int num = 4;
		int num2 = 10;
		if (player.playerInfo.skillUnlocked(Skills.mortar1))
		{
			num = 8;
			if (player.playerInfo.skillUnlocked(Skills.mortar2))
			{
				num = 14;
				if (player.playerInfo.skillUnlocked(Skills.mortar3))
				{
					num = 25;
					num2 = 25;
				}
			}
		}
		Vector3[] array = new Vector3[num];
		for (int i = 0; i < num; i++)
		{
			Ray ray = new Ray(pos + new Vector3(CW.Port.Random.insideUnitCircle.x * (float)num2, 30f, CW.Port.Random.insideUnitCircle.x * 10f), -Vector3.up);
			Physics.Raycast(ray, out var hitInfo, 200f, PhysicsUtility.level_layers);
			ref Vector3 reference = ref array[i];
			reference = hitInfo.point;
		}
		CW.Port.Routine.Start(this, MortarExplosionEnum(new object[2] { player, array }), "MortarExplosionEnum");
		for (int j = 0; j < serverNetPlayers.Count; j++)
		{
			serverNetPlayers[j].MortarExplosion(array);
		}
	}

	[Obfuscation(Exclude = true)]
	protected async CW.Port.Routine MortarExplosionEnum(object obj)
	{
		ServerNetPlayer player = (ServerNetPlayer)((object[])obj)[0];
		Vector3[] poses = (Vector3[])((object[])obj)[1];
		await CW.Port.Wait.Seconds(2f);
		await CW.Port.Wait.Seconds(3f);
		await CW.Port.Wait.Seconds(1f);
		await CW.Port.Wait.Seconds(0.1f);
		for (int i = 0; i < poses.Length; i++)
		{
			await CW.Port.Wait.Seconds(0.1f);
			await CW.Port.Wait.FixedUpdate;
			if (player == null || player.UserInfo == null)
			{
				break;
			}
			for (int p = 0; p < serverNetPlayers.Count; p++)
			{
				if (serverNetPlayers[p].IsDeadOrSpectactor)
				{
					continue;
				}
				float damage = (1f - (Mathf.Min(Mathf.Max((poses[i] - serverNetPlayers[p].Position).magnitude, 3f), 10f) - 3f) / 7f) * 150f * serverNetPlayers[p].explosiveDamageMult;
				if (damage == 0f || serverNetPlayers[p].InHomeBase || (ServerLeagueSystem.Enabled && Peer.HardcoreMode && serverNetPlayers[p].IsTeam(player.IsBear)) || (serverNetPlayers[p].IsTeam(player.IsBear) && IsTeamGame && !Peer.HardcoreMode))
				{
					continue;
				}
				ServerNetPlayer target = serverNetPlayers[p];
				if (!target.PlayerHit(damage, 0f, player))
				{
					continue;
				}
				if (player != target)
				{
					if (IsTeamGame)
					{
						if (target.IsTeam(player.IsBear))
						{
							player.Exp((!Peer.HardcoreMode) ? (-10) : (-50), 0f);
						}
						else
						{
							player.Stats.ExternKill(player, HeadShot: false, LongShot: false, target);
							if (ServerVars.canFarmTasksCached || player.UserInfo.currentLevel < 10)
							{
								AchievementsEngine.Kill(player, target, AchievementTarget.any, AchievementKillType.kill, KillStreakEnum.none, WeaponNature.mortar, player.Health < 10f, lastClip: false);
							}
						}
					}
					else
					{
						player.Stats.ExternKill(player, HeadShot: false, LongShot: false, target);
						if (ServerVars.canFarmTasksCached || player.UserInfo.currentLevel < 10)
						{
							AchievementsEngine.Kill(player, target, AchievementTarget.any, AchievementKillType.kill, KillStreakEnum.none, WeaponNature.mortar, player.Health < 10f, lastClip: false);
						}
					}
					target.Kill(player, 122, headShot: false, target.ID, "mortar", (target.Position - poses[i]).normalized);
				}
				else
				{
					target.Stats.Suicide(target);
					target.Kill(target, 123, headShot: false, target.ID, "mortar", (target.Position - poses[i]).normalized);
				}
			}
			await CW.Port.Wait.Seconds(0.1f);
		}
	}

	public void TacticalExplosion(Vector3 pos)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (serverNetPlayer.IsAlive && (serverNetPlayer.Position - pos).magnitude < 20f)
			{
				serverNetPlayer.Stats.Suicide(serverNetPlayer);
				serverNetPlayer.Kill(serverNetPlayer, 123, headShot: false, serverNetPlayer.ID, "tactical", (serverNetPlayer.Position - pos).normalized);
			}
			serverNetPlayer.TacticalExplosion(pos, placementIndex);
		}
	}

	public ServerNetPlayer Top1InMatch()
	{
		ServerNetPlayer serverNetPlayer = serverNetPlayers[0];
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (serverNetPlayers[i].Points > serverNetPlayer.Points)
			{
				serverNetPlayer = serverNetPlayers[i];
			}
		}
		return serverNetPlayer;
	}

	public ServerNetPlayer TopNMinus1InMatch()
	{
		ServerNetPlayer serverNetPlayer = serverNetPlayers[0];
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!serverNetPlayers[i].IsSpectactor && serverNetPlayers[i].Points < serverNetPlayer.Points)
			{
				serverNetPlayer = serverNetPlayers[i];
			}
		}
		return serverNetPlayer;
	}

	public void Chat(BaseNetPlayer player, string msg, ChatInfo info)
	{
		if (info != ChatInfo.radio_message_at_hit)
		{
			if (player.fTalkTime > (CW.Port.GameTime.realtimeSinceStartup))
			{
				player.iChatMessageCounter++;
			}
			else
			{
				player.fTalkTime = (CW.Port.GameTime.realtimeSinceStartup) + CVars.g_floodTimer;
				player.iChatMessageCounter = 0;
			}
		}
		string text = player.Nick;
		if (!player.IsSpectactor)
		{
			text = ((info != ChatInfo.enemy_message) ? (text + ((!player.IsAlive) ? ("(" + Language.Dead + ")") : string.Empty)) : (text + "(" + Language.ChToAll + ((!player.IsAlive) ? ("," + Language.Dead + ")") : ")")));
		}
		if (player.IsSpectactor && info != ChatInfo.radio_message)
		{
			info = ChatInfo.spectactor_message;
		}
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			bool flag = false;
			if (IsTeamGame)
			{
				if ((player.IsDeadOrSpectactor && serverNetPlayer.IsAlive) || (!player.IsTeam(serverNetPlayer) && (info == ChatInfo.teammate_message || info == ChatInfo.radio_message_at_hit)) || (!player.IsTeam(serverNetPlayer) && info == ChatInfo.radio_message) || (serverNetPlayer.IsSpectactor && info == ChatInfo.teammate_message))
				{
					continue;
				}
				if (player.IsTeam(serverNetPlayer) && info == ChatInfo.enemy_message)
				{
					flag = true;
				}
			}
			serverNetPlayer.ToClient("ChatFromServer", (int)player.ID, text, (int)((!flag) ? info : ChatInfo.teammate_message), msg);
		}
	}

	public void GrenadeExplosion(ServerNetPlayer player, Vector3 pos)
	{
		if (player == null)
		{
			return;
		}
		float num = 3f;
		float num2 = 7f * player.grenadeExplosionRadiusMult;
		pos.y += 0.05f;
		player.Stats.StartStreak();
		bool flag = false;
		List<int> list = BIT.INDEXES(32768);
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			if (serverNetPlayer.IsDeadOrSpectactor || (ServerLeagueSystem.Enabled && Peer.HardcoreMode && player.IsTeam(serverNetPlayer) && serverNetPlayer != player) || (!Peer.HardcoreMode && player.IsTeam(serverNetPlayer) && serverNetPlayer != player) || serverNetPlayer.InHomeBase)
			{
				continue;
			}
			float magnitude = (serverNetPlayer.Position - pos).magnitude;
			if (magnitude >= num2 || (magnitude > num && Physics.Linecast(pos, serverNetPlayer.Position, PhysicsUtility.level_layers)))
			{
				continue;
			}
			float num3 = 1f - Mathf.Max(magnitude - num, 0f) / (num2 - num);
			float num4 = num3 * 105f * player.grenadeDamageMult * serverNetPlayer.explosiveDamageMult;
			if (num4 == 0f || !serverNetPlayer.PlayerHit(num4, 0f, player))
			{
				continue;
			}
			if (player != serverNetPlayer)
			{
				player.Stats.GrenadeKill(player, serverNetPlayer);
				if (tasksEnabled && !player.IsTeam(serverNetPlayer))
				{
					bool flag2 = true;
					List<int> list2 = BIT.INDEXES((int)player.Stats.NowEndStreak());
					foreach (int item in list)
					{
						flag2 &= list2.Contains(item);
					}
					if (flag2 && flag)
					{
						continue;
					}
					CalcGranadeAchievements(player, serverNetPlayer);
					if (flag2)
					{
						flag = true;
					}
					ContractsEngine.Kill(player, serverNetPlayer, AchievementTarget.any, AchievementKillType.kill, player.Stats.NowEndStreak(), WeaponNature.grenade, (Maps)Main.HostInfo.MapIndex, Main.GameMode);
				}
				serverNetPlayer.Kill(player, 126, headShot: false, serverNetPlayer.ID, "grenade", (serverNetPlayer.Position - pos).normalized * num4 / 100f);
			}
			else
			{
				player.Stats.Suicide(player);
				serverNetPlayer.Kill(serverNetPlayer, 123, headShot: false, serverNetPlayer.ID, "grenade", (serverNetPlayer.Position - pos).normalized * num4 / 100f);
			}
		}
		player.Stats.EndStreak(player);
	}

	private void CalcGranadeAchievements(ServerNetPlayer player, ServerNetPlayer target)
	{
		AchievementTarget achievementTarget = AchievementTarget.any;
		if (target.playerInfo.Health < 10f)
		{
			achievementTarget |= AchievementTarget.almostDead;
		}
		if (target == Peer.ServerGame.Top1InMatch())
		{
			achievementTarget |= AchievementTarget.firstInMatch;
		}
		AchievementKillType killType = AchievementKillType.kill;
		AchievementsEngine.Kill(player, target, achievementTarget, killType, player.Stats.NowEndStreak(), WeaponNature.grenade, player.playerInfo.Health < 10f, lastClip: false);
	}

	public void SonarTick(ServerNetPlayer player, ServerEntity entity, List<int> IDs)
	{
		if (player == null || entity == null || IDs == null)
		{
			return;
		}
		float num = 25f;
		try
		{
			if (player.playerInfo.skillUnlocked(Skills.sonar1))
			{
				num *= 5f;
			}
			if (player.playerInfo.skillUnlocked(Skills.sonar3))
			{
				num += 30f;
			}
		}
		catch
		{
			return;
		}
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if ((int)serverNetPlayer.ID == (int)player.ID || (int)serverNetPlayer.ID == -1 || serverNetPlayer.IsDeadOrSpectactor || (IsTeamGame && (serverNetPlayer.IsBear ^ !player.IsBear)) || !((entity.transform.position - serverNetPlayer.Position).magnitude < num))
			{
				continue;
			}
			if (IDs.IndexOf(serverNetPlayer.ID) == -1 && player.UserInfo != null)
			{
				IDs.Add(serverNetPlayer.ID);
				player.Exp(5f, 0f);
				player.Radio(RadioEnum.beep);
				if (ServerVars.canFarmTasksCached || player.UserInfo.currentLevel < 10)
				{
					AchievementsEngine.SonarDetect(player);
				}
			}
			AddAttacker(serverNetPlayer);
		}
	}

	[Obfuscation(Exclude = true)]
	protected void UpdateNight()
	{
		int num = Convert.ToInt32(DateTime.Now.ToString("%H")) + 2;
		if (num >= 2 && num <= 8)
		{
			is_night = true;
		}
		else
		{
			is_night = false;
		}
	}

	public void SpawnAll()
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (serverNetPlayers[i].PlayerType != PlayerType.spectactor)
			{
				serverNetPlayers[i].BaseServerSpawn();
			}
		}
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		ClanBuffComposite |= 16;
		ClanBuffComposite |= 32;
		ClanBuffComposite |= 4;
		ClanBuffComposite |= 8;
		ClanBuffComposite |= 2;
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--matches"))
		{
			matches = Convert.ToInt32(SingletoneComponent<Main>.Instance.commandLineArgs.TryGetValue("--matches"));
		}
		else
		{
			matches = CVars.n_maxMatches;
		}
		matchesTimer.Start();
		CW.Port.Invokes.InvokeRepeating(this, "UpdateNight", 1f, 60f);
	}

	private async CW.Port.Routine MatchStart(float time)
	{
		await CW.Port.Wait.Seconds(time);
		if (state != MatchState.stoped)
		{
			return;
		}
		if (ServerLeagueSystem.Enabled)
		{
			if (!string.IsNullOrEmpty(ServerLeagueSystem.MatchID))
			{
				if (!CanStartLeagueMatch)
				{
					_delayedMatchStart.Clear();
					return;
				}
				MatchStart();
				RoundStart();
			}
		}
		else
		{
			MatchStart();
			RoundStart();
		}
	}

	private bool IsAllPlayersLoaded()
	{
		bool result = serverNetPlayers.Count > 0;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (serverNetPlayers[i].Loading != 100)
			{
				result = false;
			}
		}
		return result;
	}

	public void DelayedMatchStart(float time)
	{
		CW.Port.Log.Info("Match Started at " + time + " seconds");
		CW.Port.Routine.Start(this, MatchStart(time));
	}

	public override void OnFixedUpdate()
	{
		if (ServerLeagueSystem.Enabled)
		{
			if (state == MatchState.stoped)
			{
				if (StopOnQuit())
				{
					return;
				}
				if (_refreshAllLoadedTimer < CW.Port.GameTime.time)
				{
					_refreshAllLoadedTimer = CW.Port.GameTime.time + 2f;
					if (CanStartLeagueMatch && _delayedMatchStart.Do())
					{
						DelayedMatchStart(CVars.LeagueAllReadyStartTimeout);
					}
				}
			}
			else if (state != MatchState.stoped)
			{
				UpdateMatch();
			}
		}
		else
		{
			UpdateMatch();
		}
		CW.Bots.BotManager.Tick(this);
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			serverNetPlayer.CallFixedUpdate();
		}
	}

	public virtual void ClanBuffLogic(ServerNetPlayer reciever, ServerNetPlayer giver)
	{
		if (reciever.UserInfo.clanID != giver.UserInfo.clanID || reciever.playerInfo.playerType != giver.playerInfo.playerType)
		{
			return;
		}
		if (BIT.AND((int)reciever.playerInfo.buffs, 67108864))
		{
			reciever.playerInfo.buffs ^= Buffs.leader_regen;
		}
		reciever.playerInfo.buffs |= (Buffs)giver.ClanBuffTeammate;
		giver.playerInfo.buffs |= (Buffs)giver.ClanBuffSelf;
		if (giver == reciever && BIT.AND(giver.ClanBuffDistance, 134217728) && !reciever.AddMagOnce && reciever.Ammo.state.equiped == WeaponEquipedState.Primary && reciever.Ammo.CurrentWeapon.state.bagSize <= reciever.Ammo.CurrentWeapon.magSize)
		{
			reciever.AddMagOnce = true;
			reciever.Ammo.CurrentWeapon.state.bagSize += reciever.Ammo.CurrentWeapon.magSize;
		}
		if (giver != reciever && giver.playerInfo.playerType == reciever.playerInfo.playerType)
		{
			float num = Vector3.Distance(giver.Position, reciever.Position);
			if (num < 1f && BIT.AND(giver.ClanBuffDistance, 134217728) && !reciever.AddMagOnce && reciever.Ammo.state.equiped == WeaponEquipedState.Primary && reciever.Ammo.CurrentWeapon.state.bagSize <= reciever.Ammo.CurrentWeapon.bagSize - reciever.Ammo.CurrentWeapon.magSize)
			{
				reciever.AddMagOnce = true;
				reciever.Ammo.CurrentWeapon.state.bagSize += reciever.Ammo.CurrentWeapon.magSize;
			}
			reciever.ClanCompositeBuff |= giver.ClanCompositeBuffItem;
			reciever.ClanCompositeBuff |= reciever.ClanCompositeBuffItem;
			if (reciever.ClanCompositeBuff == ClanBuffComposite)
			{
				reciever.playerInfo.buffs |= Buffs.clanAllProfs;
			}
			if (num < 2f && BIT.AND(giver.ClanBuffDistance, 67108864))
			{
				reciever.playerInfo.buffs |= Buffs.leader_regen;
			}
		}
	}

	public override void OnLateUpdate()
	{
		for (int i = 0; i < serverEntities.Count; i++)
		{
			if ((bool)serverEntities[i])
			{
				serverEntities[i].CallLateUpdate();
			}
		}
		iBearCount = 0;
		iUsecCount = 0;
		bearClanBuff = 0;
		usecClanBuff = 0;
		int num = 0;
		int num2 = 0;
		for (int j = 0; j < serverNetPlayers.Count; j++)
		{
			if (serverNetPlayers[j] == null)
			{
				continue;
			}
			serverNetPlayers[j].CallLateUpdate();
			if (j >= serverNetPlayers.Count)
			{
				break;
			}
			if (!serverNetPlayers[j].IsSpectactor)
			{
				if (serverNetPlayers[j].IsBear)
				{
					iBearCount++;
				}
				if (!serverNetPlayers[j].IsBear)
				{
					iUsecCount++;
				}
			}
			if (tasksEnabled)
			{
				Buffs buffs = serverNetPlayers[j].playerInfo.buffs;
				if (BIT.AND((int)buffs, 8388608))
				{
					serverNetPlayers[j].playerInfo.buffs -= 8388608;
				}
				ServerVars.canFarmTasksCached = true;
			}
			else
			{
				serverNetPlayers[j].playerInfo.buffs |= Buffs.tasks_disabled;
				ServerVars.canFarmTasksCached = false;
			}
			if (isRated)
			{
				if (BIT.AND((int)serverNetPlayers[j].playerInfo.buffs, 4194304))
				{
					serverNetPlayers[j].playerInfo.buffs -= 4194304;
				}
				ServerVars.canFarmExpCached = true;
			}
			else
			{
				serverNetPlayers[j].playerInfo.buffs |= Buffs.exp_disabled;
				ServerVars.canFarmExpCached = false;
			}
			if (!serverNetPlayers[j].IsSpectactor && serverNetPlayers[j].IsAlive)
			{
				if (indexBuffGiver >= serverNetPlayers.Count)
				{
					indexBuffGiver = -1;
				}
				if (indexBuffGiver == -1)
				{
					indexBuffGiver = j;
				}
				if (serverNetPlayers[j] != null && serverNetPlayers[indexBuffGiver] != null && !Peer.Info.Hardcore && !ServerLeagueSystem.Enabled)
				{
					ClanBuffLogic(serverNetPlayers[j], serverNetPlayers[indexBuffGiver]);
				}
			}
			if (serverNetPlayers[j].IsSpectactor)
			{
				num2++;
			}
			else
			{
				num++;
			}
		}
		indexBuffGiver++;
		if (indexBuffGiver > serverNetPlayers.Count - 1)
		{
			indexBuffGiver = 0;
		}
		Main.HostInfo.PlayerCount = num;
		Main.HostInfo.SpectactorCount = num2;
		Main.HostInfo.LoadPlayerCount = loadNetPlayers.Count;
		for (int k = 0; k < serverNetPlayers.Count; k++)
		{
			if (serverNetPlayers[k] == null || serverNetPlayers[k].ShouldDisconnect)
			{
				continue;
			}
			if (serverNetPlayers[k].IsBot)
			{
				if (serverNetPlayers[k].IsBear)
				{
					serverNetPlayers[k].playerInfo.buffs |= (Buffs)bearClanBuff;
				}
				else
				{
					serverNetPlayers[k].playerInfo.buffs |= (Buffs)usecClanBuff;
				}
				continue;
			}
			if (serverNetPlayers[k].IsBear)
			{
				serverNetPlayers[k].playerInfo.buffs |= (Buffs)bearClanBuff;
			}
			else
			{
				serverNetPlayers[k].playerInfo.buffs |= (Buffs)usecClanBuff;
			}
			if (serverNetPlayers[k].KickByIdle && serverNetPlayers[k].UserInfo.Permission < EPermission.Moder)
			{
				if (ServerLeagueSystem.Enabled)
				{
					ServerLeagueSystem.OnLeave(serverNetPlayers[k].UserID);
				}
				serverNetPlayers[k].DisconnectPlayer(Language.IdleKick, string.Empty);
				break;
			}
			if (serverNetPlayers[k].KickByPing && serverNetPlayers[k].UserInfo.Permission < EPermission.Moder)
			{
				string reason = Language.PingKickBody1 + Globals.I.BadPing + Language.PingKickBody2;
				serverNetPlayers[k].DisconnectPlayer(reason, string.Empty);
				break;
			}
			if (serverNetPlayers[k].Stats.teamKills >= 5 && Peer.HardcoreMode)
			{
				Peer.TemporaryBan(serverNetPlayers[k].UserID, 7200f);
				serverNetPlayers[k].DisconnectPlayer(Language.TeamKillKick, string.Empty);
				break;
			}
			if (!eNetwork.PlayerConnected(serverNetPlayers[k].NetworkPlayer))
			{
				Peer.ServerGame.PlayerDisconnected(serverNetPlayers[k], Language.ErrorNetworkProtocol);
				break;
			}
			if (serverNetPlayers[k].iChatMessageCounter > CVars.g_floodCounter)
			{
				Peer.ServerGame.PlayerDisconnected(serverNetPlayers[k], Language.FloodKick);
				break;
			}
		}
	}

	private void ResendDataToClients(int disconnectedPlayerIndex)
	{
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (disconnectedPlayerIndex != i)
			{
				serverNetPlayers[i].ToClientPreload("SendDataOnConnect", Encoding.UTF8.GetBytes(ServerLeagueSystem.GetMatchData()));
			}
		}
	}

	public void BroadcastRPC(string name, BroadCastTo to, params object[] args)
	{
		bool flag = true;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (BIT.AND((short)to, (short)0) && !serverNetPlayers[i].IsAlive)
			{
				flag = false;
			}
			if (BIT.AND((short)to, (short)0) && serverNetPlayers[i].IsAlive)
			{
				flag = false;
			}
			if (BIT.AND((short)to, (short)0) && !serverNetPlayers[i].IsSpectactor)
			{
				flag = false;
			}
			if (BIT.AND((short)to, (short)0) && !serverNetPlayers[i].IsBear)
			{
				flag = false;
			}
			if (BIT.AND((short)to, (short)0) && serverNetPlayers[i].IsBear)
			{
				flag = false;
			}
			if (BIT.AND((short)to, (short)1))
			{
				flag = true;
			}
			if (flag)
			{
				serverNetPlayers[i].ToClient(name, args);
			}
		}
	}

	private void SaveMasteringStats(List<ServerNetPlayer> players)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		foreach (ServerNetPlayer player in players)
		{
			if (player.IsBot)
			{
				continue;
			}
			string key = player.UserInfo.userID.ToString();
			if (!dictionary.ContainsKey(key))
			{
				dictionary.Add(key, player.Stats.MasteringWeaponStats);
			}
		}
		string data = ArrayUtility.ToJSON(dictionary);
		HtmlLayer.SendCompressed("adm.php?q=customization/player/save", data, delegate
		{
		}, delegate
		{
		});
	}
}
