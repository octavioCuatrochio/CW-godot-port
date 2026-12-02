using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LeagueSystem;
using PeerNamespace;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Peer")]
internal class Peer : SingletoneForm<Peer>
{
	private SearchGamesGUI _searchGamesGui;

	private PopupGUI _searchPopupGui;

	private HostInfo _hostInfo;

	private BaseServerGame _serverGame;

	private BaseClientGame _clientGame;

	private float _registerTimer;

	private bool _dedicated;

	private bool _isHost;

	private bool _isHidden;

	private bool _isClosing;

	private bool _allGamesLoaded;

	private NetPeerType _peerType;

	private List<int> _filterDoubleConnection = new List<int>(32);

	private static readonly Dictionary<int, float> TemporaryBanned = new Dictionary<int, float>();

	public static List<HostInfo> games = new List<HostInfo>();

	public static bool GamesListLoaded;

	[HideInInspector]
	public List<OnPeerEvent> events = new List<OnPeerEvent>();

	public static float RepeatRegisterEverySeconds => (ServerLeagueSystem.Enabled && ServerGame.MatchState == MatchState.stoped) ? 10f : 30f;

	public static NetPeerType PeerType
	{
		get
		{
			return SingletoneForm<Peer>.Instance._peerType;
		}
		set
		{
			SingletoneForm<Peer>.Instance._peerType = value;
		}
	}

	public static HostInfo Info
	{
		get
		{
			return SingletoneForm<Peer>.Instance._hostInfo;
		}
		set
		{
			SingletoneForm<Peer>.Instance._hostInfo = value;
		}
	}

	public static BaseServerGame ServerGame => SingletoneForm<Peer>.Instance._serverGame;

	public static BaseClientGame ClientGame => SingletoneForm<Peer>.Instance._clientGame;

	public static bool Dedicated
	{
		get
		{
			return SingletoneForm<Peer>.Instance._dedicated;
		}
		set
		{
			SingletoneForm<Peer>.Instance._dedicated = value;
		}
	}

	public static bool IsHost
	{
		get
		{
			return SingletoneForm<Peer>.Instance._isHost;
		}
		set
		{
			SingletoneForm<Peer>.Instance._isHost = value;
		}
	}

	public static bool IsConnected => GameNet.Connections.Length > 0;

	public static bool HardcoreMode => SingletoneForm<Peer>.Instance._hostInfo != null && SingletoneForm<Peer>.Instance._hostInfo.Hardcore;

	public static bool AllGamesLoaded => SingletoneForm<Peer>.Instance._allGamesLoaded;

	public static bool IsHidden
	{
		get
		{
			return SingletoneForm<Peer>.Instance._isHidden;
		}
		set
		{
			SingletoneForm<Peer>.Instance._isHidden = value;
		}
	}

	public static bool IsClosing
	{
		get
		{
			return SingletoneForm<Peer>.Instance._isClosing;
		}
		set
		{
			if (value)
			{
				HttpMasterServer.UnregisterHost(CVars.realm, Info.Ip, Info.Port.ToString());
			}
			SingletoneForm<Peer>.Instance._isClosing = value;
		}
	}

	public static void Disconnect(bool unloadAll)
	{
		Forms.OnDisconnect();
		PrefabFactory.DestroyLevel(unloadAll);
	}

	public static void CreateServer()
	{
		if (Main.UserInfo.Permission <= EPermission.Tester)
		{
			Info.Ranked = false;
		}
		if (Dedicated)
		{
			Loader.DownloadGameData(Main.UserInfo.settings.loaderSettings, Info.MapName, null);
			return;
		}
		EventFactory.Call("HideInterface");
		EventFactory.Call("ShowLoading");
		MainGUI mainGUI = Forms.Get(typeof(MainGUI)) as MainGUI;
		Loader.DownloadGameData(Main.UserInfo.settings.loaderSettings, Info.MapName, mainGUI.currentSuit);
	}

	public static void InitServer()
	{
		Console.print("Starting server at " + Info.Port + ((!Info.ForceNAT) ? string.Empty : " (NAT)"), Color.green);
		GameNet.SendRate = CVars.n_updaterate;
		NetError networkConnectionError = GameNet.InitializeServer(CVars.n_serverMaxConnections, Info.Port);
		if (networkConnectionError == NetError.CreateSocketOrThreadFailure)
		{
			CW.Port.Log.Warning("Port (" + Info.Port + ") or socket is already in use or failed on creating.");
			networkConnectionError = GameNet.InitializeServer(CVars.n_serverMaxConnections, Info.Port + 100);
		}
		if (networkConnectionError != NetError.NoError)
		{
			if (Dedicated)
			{
				CW.Port.App.Quit();
				return;
			}
			Disconnect(unloadAll: false);
			EventFactory.Call("ShowInterface");
			Utility.ShowDisconnectReason(Language.ServerCreation, Language.ServerCreationFailed + " :" + networkConnectionError);
		}
	}

	private void OnServerInitialized()
	{
		Console.print("InitServerFinished", Color.green);
		PeerType = NetPeerType.Server;
		if (Info.GameMode == GameMode.TargetDesignation)
		{
			_serverGame = SingletoneForm<PoolManager>.Instance["server_td_game"].Spawn().GetComponent<ServerTargetDesignationGame>();
		}
		else if (Info.GameMode == GameMode.Deathmatch)
		{
			_serverGame = SingletoneForm<PoolManager>.Instance["server_dm_game"].Spawn().GetComponent<ServerDeathMatchGame>();
		}
		else if (Info.GameMode == GameMode.TeamElimination)
		{
			_serverGame = SingletoneForm<PoolManager>.Instance["server_te_game"].Spawn().GetComponent<ServerTeamEliminationGame>();
		}
		else if (Info.GameMode == GameMode.TacticalConquest)
		{
			_serverGame = SingletoneForm<PoolManager>.Instance["server_tc_game"].Spawn().GetComponent<ServerTacticalConquestGame>();
		}
		_serverGame.MainInitialize();
		_serverGame.transform.parent = null;
		if (Dedicated)
		{
			_allGamesLoaded = true;
			return;
		}
		Console.print("Join", Color.grey);
		eNetwork.RPC("OpenConnectionSecure", new eNetworkPlayer(), 2, Globals.I.version, eNetwork.password, (int)Main.UserInfo.userID, Main.UserInfo.HashID, GameNet.AllocateViewId(), default(NetMessageInfo));
	}

	private void OnPlayerConnected(int player)
	{
		int num = 0;
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (GameNet.Connections[i] == player)
			{
				num++;
			}
		}
		if (num > 1)
		{
			GameNet.CloseConnection(player, sendDisconnectionNotification: false);
			return;
		}
		eNetwork.DisableAllGroups(player);
		ServerGame.PlayerConnectedOverheaded();
	}

	private void OnPlayerDisconnected(int player)
	{
		if (_filterDoubleConnection.Contains(player))
		{
			_filterDoubleConnection.Remove(player);
		}
		else
		{
			CW.Port.Log.Exception(new Exception("Warning at OnPlayerDisconnected"));
		}
		ServerLeagueSystem.OnDisconnect(player);
		ServerGame.PlayerDisconnected(player);
	}

	public static bool JoinGame(HostInfo hostGame, bool league = false)
	{
		ClientLeagueSystem.IsLeagueGame = league;
		if (Main.UserInfo.Violation != 1)
		{
			return true;
		}
		if (GameNet.Connections.Length > 0)
		{
			return false;
		}
		if (hostGame == null)
		{
			return false;
		}
		if (hostGame.PasswordProtected && eNetwork.password == string.Empty)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, "Auth", string.Empty, PopupState.auth, isError: false, Closable: true, string.Empty, string.Empty));
			return false;
		}
		string password = eNetwork.password;
		Disconnect(unloadAll: false);
		EventFactory.Call("ShowPopup", new Popup(WindowsID.Connection, Language.Connection, Language.TryingConnection, PopupState.progress, isError: false, Closable: true, "StopConnection", string.Empty));
		eNetwork.password = password;
		Info = hostGame;
		PeerType = NetPeerType.Connecting;
		GameNet.SendRate = CVars.n_cmdrate;
		CW.Port.Invokes.Invoke(SingletoneForm<Peer>.Instance, "OnDelayedDisconnect", 10f);
		if (eNetwork.Connect(hostGame.Ip, hostGame.Port, hostGame.IsLegacy) == NetError.NoError)
		{
			return true;
		}
		Disconnect(unloadAll: false);
		EventFactory.Call("ShowInterface");
		Utility.ShowDisconnectReason(Language.Error, Language.ConnectionFailed);
		return false;
	}

	public static void JoinGame(string Ip, int port, bool league = false)
	{
		ClientLeagueSystem.IsLeagueGame = league;
		CW.Port.Log.Info("JoinGame");
		if (!(Main.UserInfo.Violation != 1))
		{
			string password = eNetwork.password;
			Disconnect(unloadAll: false);
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Connection, Language.Connection, Language.TryingConnection, PopupState.progress, isError: false, Closable: true, "StopConnection", string.Empty));
			eNetwork.password = password;
			PeerType = NetPeerType.Connecting;
			GameNet.SendRate = CVars.n_cmdrate;
			CW.Port.Invokes.Invoke(SingletoneForm<Peer>.Instance, "OnDelayedDisconnect", 10f);
			if (eNetwork.Connect(Ip, port) != NetError.NoError)
			{
				Disconnect(unloadAll: false);
				EventFactory.Call("ShowInterface");
				Utility.ShowDisconnectReason(Language.Error, Language.ConnectionFailed);
			}
		}
	}

	private void OnConnectedToServer()
	{
		eNetwork.DisableAllGroups(GameNet.Connections[0]);
		CW.Port.Invokes.CancelInvoke(this, "OnDelayedDisconnect");
		PeerType = NetPeerType.Client;
		// port: always ask the server for its own host data (map, mode, ...) instead of trusting the server list: a list
		// entry can be stale (a server restarted on the same address with another map), and loading the listed map then
		// broke every spawn. GetHostDataFromServer keeps the list entry's address.
		Console.print("GetHostData", Color.grey);
		eNetworkPlayer eNetworkPlayer2 = new eNetworkPlayer();
		eNetworkPlayer2.owner = GameNet.Connections[0];
		eNetwork.RPC("GetHostDataFromClient", eNetworkPlayer2);
	}

	private void OnFailedToConnect(NetError error)
	{
		if (PeerType == NetPeerType.Connecting || PeerType == NetPeerType.Client)
		{
			Disconnect(unloadAll: true);
			EventFactory.Call("ShowInterface");
			Utility.ShowDisconnectReason(Language.Error, Language.ConnectionFailed);
		}
	}

	private void OnDisconnectedFromServer(NetDisconnection info)
	{
		if (PeerType == NetPeerType.Connecting || PeerType == NetPeerType.Client)
		{
			Disconnect(unloadAll: true);
			EventFactory.Call("ShowInterface");
			Utility.ShowDisconnectReason(Language.Error, Language.ServerDisconnectYou);
		}
		if (ClientLeagueSystem.IsLeagueGame)
		{
			ClientLeagueSystem.CancelGame();
		}
	}

	[Obfuscation(Exclude = true)]
	private void OnDelayedDisconnect()
	{
		Disconnect(unloadAll: true);
		Utility.ShowDisconnectReason(Language.Error, Language.ConnectionFailed);
		EventFactory.Call("HidePopup", new Popup(WindowsID.Quit, Language.Connection, Language.ExittingFromServer, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
	}

	public void HttpMasterServerListLoaded()
	{
		GamesListLoaded = true;
	}

	private void OnFailedToConnectToMasterServer(NetError error)
	{
		Console.print("Master Server " + error, Color.yellow);
	}

	public static void ForceUpdateServers()
	{
		games.Clear();
		SingletoneForm<Peer>.Instance.UpdateServers();
	}

	private void UpdateServers()
	{
		if ((PeerType == NetPeerType.Disconnected || PeerType == NetPeerType.Connecting) && Globals.I.GameName != string.Empty)
		{
			HttpMasterServer.RequestHostList(CVars.realm);
			for (int i = 0; i < events.Count; i++)
			{
				events[i].OnUpdateServersList();
			}
		}
	}

	private async CW.Port.Routine CloseConnection(eNetworkPlayer player, float delay)
	{
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(delay));
		eNetwork.CloseConnection(player, string.Empty, string.Empty);
	}

	public void Quit()
	{
		CW.Port.Invokes.Invoke(SingletoneForm<Peer>.Instance, "OnDelayedDisconnect", 10f);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public void GetHostDataFromClient(NetMessageInfo nmi)
	{
		eNetwork.RPC("GetHostDataFromServer", new eNetworkPlayer(nmi.Sender), Info.ToJSON());
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void GetHostDataFromServer(string info)
	{
		HostInfo listed = Info;
		Info = new HostInfo();
		Info.FromJSON(info);
		if (listed != null)
		{
			// port: the address we reached it on (the server's own ip can be another interface); a stale list entry is reported
			Info.ip = listed.ip;
			Info.port = listed.port;
			if (listed.MapIndex != Info.MapIndex || listed.GameMode != Info.GameMode)
			{
				CW.Port.Log.Warning("[join] the server list said " + listed.MapName + " / " + listed.GameMode + ", the server runs " + Info.MapName + " / " + Info.GameMode + ": loading the server's");
			}
		}
		Console.print("Join", Color.grey);
		eNetworkPlayer eNetworkPlayer2 = new eNetworkPlayer();
		eNetworkPlayer2.owner = GameNet.Connections[0];
		if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--bot"))
		{
			eNetwork.RPC("OpenConnection", eNetworkPlayer2, 2, Globals.I.version, eNetwork.password, IDUtil.BotID, GameNet.AllocateViewId());
		}
		else
		{
			eNetwork.RPC("OpenConnectionSecure", eNetworkPlayer2, (int)Main.UserInfo.Permission, Globals.I.version, eNetwork.password, (int)Main.UserInfo.userID, Main.UserInfo.HashID, GameNet.AllocateViewId());
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void AddBot(string version, string password, int userID, NetViewId targetID, NetMessageInfo msg)
	{
		if (userID != IDUtil.BotID)
		{
			return;
		}
		string text = "no reason";
		if (Info.PasswordProtected && password != eNetwork.password)
		{
			text = Language.WrongPassword;
		}
		else if (ServerGame.IsUserInGame(userID) && userID != IDUtil.AdminID && userID != IDUtil.GuestID && userID != IDUtil.BotID)
		{
			text = Language.YouAreAlreadyAtServer;
		}
		else if (IsClosing)
		{
			text = Language.ServerRestarted;
		}
		else if (version != Globals.I.version)
		{
			text = Language.ClientNotMatchTheServerVersion;
		}
		else if (!ServerGame.HaveSlot && userID != IDUtil.AdminID)
		{
			text = ServerGame.HaveSlotText;
		}
		if (text != "no reason")
		{
			try
			{
				if (msg.Sender != GameNet.ServerId)
				{
					eNetwork.RPC("OpenConnectionFailed", new eNetworkPlayer(msg.Sender), text);
					CW.Port.Routine.Start(this, CloseConnection(new eNetworkPlayer(msg), 0.5f));
				}
				else
				{
					OpenConnectionFailed(text);
				}
				return;
			}
			catch (Exception e)
			{
				Console.exception(e);
				return;
			}
		}
		ServerGame.AddPlayer(userID, targetID, msg.Sender.ToString(), string.Empty);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void OpenConnection(int privilege, string version, string password, int userID, NetViewId targetID, NetMessageInfo msg)
	{
		CW.Port.Routine.Start(this, CheckConnectionAndSendReason(privilege, version, password, userID, targetID, msg, string.Empty));
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void OpenConnectionSecure(int privilege, string version, string password, int userID, string hash, NetViewId targetID, NetMessageInfo msg)
	{
		CW.Port.Routine.Start(this, CheckConnectionAndSendReason(privilege, version, password, userID, targetID, msg, hash));
	}

	private async CW.Port.Routine CheckConnectionAndSendReason(int privilege, string version, string password, int userID, NetViewId targetID, NetMessageInfo msg, string hash = "")
	{
		if (_filterDoubleConnection.Contains(msg.Sender))
		{
			return;
		}
		_filterDoubleConnection.Add(msg.Sender);
		string reason = "no reason";
		if (ServerLeagueSystem.Enabled)
		{
			int leagueConnectAttempts = 0;
			while (true)
			{
				if (ServerLeagueSystem.CanConnect(userID))
				{
					ServerLeagueSystem.Connect(userID);
					break;
				}
				leagueConnectAttempts++;
				await CW.Port.Wait.Seconds(ServerLeagueSystem.TimeTilNewDataRefresh);
				while (!ServerLeagueSystem.IsDataRefreshedFor(userID))
				{
					await CW.Port.Wait.Seconds(1f);
				}
				if (leagueConnectAttempts < 5)
				{
					continue;
				}
				reason = Language.WrongPassword;
				break;
			}
		}
		else if (IsTemporaryBanned(userID))
		{
			reason = Language.TeamKillKick;
		}
		if (Info.PasswordProtected && password != eNetwork.password && privilege < 1)
		{
			reason = Language.WrongPassword;
		}
		else if (ServerGame.IsUserInGame(userID) && userID != IDUtil.AdminID && userID != IDUtil.GuestID && userID != IDUtil.BotID)
		{
			reason = Language.YouAreAlreadyAtServer;
		}
		else if (IsClosing)
		{
			reason = Language.ServerRestarted;
		}
		else if (version != Globals.I.version)
		{
			reason = Language.ClientNotMatchTheServerVersion;
		}
		else if (!ServerGame.HaveSlot && userID != IDUtil.AdminID && privilege < 1 && !(userID != IDUtil.BotID && CW.Bots.BotManager.MakeRoomForHuman() && ServerGame.HaveSlot))
		{
			reason = ServerGame.HaveSlotText;
		}
		if (reason == "no reason")
		{
			if (CanAddPlayer(msg.Sender.ToString()))
			{
				ServerGame.AddPlayer(userID, targetID, msg.Sender.ToString(), hash);
			}
		}
		else
		{
			SendReason(msg, reason);
		}
	}

	private void SendReason(NetMessageInfo msg, string reason)
	{
		try
		{
			if (msg.Sender != GameNet.ServerId)
			{
				eNetwork.RPC("OpenConnectionFailed", new eNetworkPlayer(msg.Sender), reason);
				CW.Port.Routine.Start(this, CloseConnection(new eNetworkPlayer(msg), 0.5f));
			}
			else
			{
				OpenConnectionFailed(reason);
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	private bool CanAddPlayer(string guid)
	{
		return ServerGame.LoadingNetPlayers.All((ServerNetPlayer loadPlayer) => loadPlayer.guid != guid) && ServerGame.ServerNetPlayers.All((ServerNetPlayer netPlayer) => netPlayer.guid != guid);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void OpenConnectionFailed(string reason)
	{
		Disconnect(unloadAll: true);
		foreach (OnPeerEvent @event in events)
		{
			@event.OnConnectionFailed();
		}
		Utility.ShowDisconnectReason(Language.Connection, reason);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public void OpenConnectionFinished(int userID, NetViewId myID, NetViewId targetID, int playerID, int group, float serverTime, bool isSnow)
	{
		CVars.Snow = isSnow;
		EventFactory.Call("HidePopup", new Popup(WindowsID.Connection, Language.Connection, Language.ConnectionCompleted, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		Console.print("Join Finished", Color.green);
		for (int i = 0; i < events.Count; i++)
		{
			events[i].OnConnectionSuccessful();
		}
		if (_clientGame == null)
		{
			_clientGame = CreateGame();
		}
		if (userID == IDUtil.BotID)
		{
			_clientGame.BotMainInitialize(myID, targetID, playerID, group, serverTime);
			return;
		}
		_clientGame.MainInitialize(myID, targetID, playerID, group, serverTime);
		_allGamesLoaded = true;
		if (!Dedicated && !IsHost)
		{
			if (ClientLeagueSystem.IsLeagueGame)
			{
				ClientLeagueSystem.MapLoading();
			}
			else
			{
				EventFactory.Call("HideInterface");
				EventFactory.Call("ShowLoading");
			}
			MainGUI mainGUI = Forms.Get(typeof(MainGUI)) as MainGUI;
			Loader.DownloadGameData(Main.UserInfo.settings.loaderSettings, Info.MapName, mainGUI.currentSuit);
		}
	}

	private BaseClientGame CreateGame()
	{
		BaseClientGame baseClientGame = null;
		switch (Info.GameMode)
		{
		case GameMode.TargetDesignation:
			baseClientGame = SingletoneForm<PoolManager>.Instance["client_td_game"].Spawn().GetComponent<ClientTargetDesignationGame>();
			break;
		case GameMode.Deathmatch:
			baseClientGame = SingletoneForm<PoolManager>.Instance["client_dm_game"].Spawn().GetComponent<ClientDeathMatchGame>();
			break;
		case GameMode.TeamElimination:
			baseClientGame = SingletoneForm<PoolManager>.Instance["client_te_game"].Spawn().GetComponent<ClientTeamEliminationGame>();
			break;
		case GameMode.TacticalConquest:
			baseClientGame = SingletoneForm<PoolManager>.Instance["client_tc_game"].Spawn().GetComponent<ClientTacticalConquestGame>();
			break;
		}
		if (baseClientGame != null)
		{
			baseClientGame.transform.parent = null;
			return baseClientGame;
		}
		throw new Exception("Cant create client game");
	}

	public override void MainInitialize()
	{
		GetComponent<NetView>().Group = 0;
		isUpdating = true;
		base.MainInitialize();
		if ((bool)gui)
		{
			_searchGamesGui = gui.GetComponent<SearchGamesGUI>();
		}
		if ((bool)gui)
		{
			_searchPopupGui = gui.GetComponent<PopupGUI>();
		}
	}

	public override void OnDisconnect()
	{
		CW.Port.Routine.StopAll(this);
		CW.Port.Invokes.CancelInvoke(this, "OnDelayedDisconnect");
		if ((bool)_serverGame)
		{
			PoolManager.Despawn(_serverGame.gameObject);
			_serverGame = null;
		}
		if ((bool)_clientGame)
		{
			CVars.Snow = false;
			PoolManager.Despawn(_clientGame.gameObject);
			_clientGame = null;
		}
		_dedicated = false;
		_isHost = false;
		PeerType = NetPeerType.Disconnected;
		if (PeerType == NetPeerType.Server)
		{
			HttpMasterServer.UnregisterHost();
		}
		_hostInfo = null;
		GamesListLoaded = false;
		_allGamesLoaded = false;
		_isHidden = false;
		_isClosing = false;
		eNetwork.Disconnect();
	}

	public override void OnUpdate()
	{
		if (_registerTimer < CW.Port.GameTime.time && PeerType == NetPeerType.Server)
		{
			_registerTimer = CW.Port.GameTime.time + RepeatRegisterEverySeconds;
			RegisterServer();
		}
		if (!GamesListLoaded || ((!_searchGamesGui || !_searchGamesGui.Visible) && (!_searchPopupGui || !_searchPopupGui.IsShowingQuickGame) && (!_searchPopupGui || !_searchPopupGui.IsFirstTimeInGame)))
		{
			return;
		}
		GamesListLoaded = false;
		if (PeerType != NetPeerType.Disconnected && PeerType != NetPeerType.Connecting)
		{
			return;
		}
		PingManager.Clear();
		games.Clear();
		HostInfo[] array = HttpMasterServer.PollHostList();
		if (array != null)
		{
			// each host says which protocol it speaks (HostInfo "proto"): legacy ones only with Options > Legacy servers,
			// new ones only with a protocol version this build speaks
			for (int i = 0; i < array.Length; i++)
			{
				HostInfo h = array[i];
				LegacyServers.Remember(h.Ip, h.Port, h.IsLegacy);
				if (h.IsLegacy ? !LegacyServers.Enabled : !LegacyServers.IsCompatible(h.Proto))
				{
					continue;
				}
				games.Add(h);
			}
			HttpMasterServer.ClearHostList();
		}
	}

	private void RegisterServer()
	{
		if (PeerType != NetPeerType.Server)
		{
			return;
		}
		if (Main.UserInfo.Permission <= EPermission.Tester)
		{
			Info.Ranked = false;
		}
		if (!_isHidden && !_isClosing)
		{
			Info.ip = ((!string.IsNullOrEmpty(Main.HostInfo.ExternalIp)) ? Main.HostInfo.ExternalIp : GameNet.Address(GameNet.Player));
			if (ServerLeagueSystem.Enabled)
			{
				Dictionary<string, object> dict = new Dictionary<string, object>();
				_hostInfo.Convert(dict, isWrite: true);
				ServerLeagueSystem.Register(dict);
			}
			else
			{
				string data = Info.ToJSON();
				HttpMasterServer.RegisterHost(CVars.realm, Info.ip, Info.Port.ToString(), data);
			}
		}
	}

	public void AddPeerObserver(OnPeerEvent peerEvent)
	{
		if (!events.Contains(peerEvent))
		{
			events.Add(peerEvent);
		}
	}

	public void RemovePeerObserver(OnPeerEvent peerEvent)
	{
		if (events.Contains(peerEvent))
		{
			events.Remove(peerEvent);
		}
	}

	public static void TemporaryBan(int id, float time)
	{
		if (!TemporaryBanned.ContainsKey(id))
		{
			TemporaryBanned.Add(id, CW.Port.GameTime.time + time);
		}
		else
		{
			TemporaryBanned[id] = CW.Port.GameTime.time + time;
		}
	}

	private static bool IsTemporaryBanned(int id)
	{
		return TemporaryBanned.ContainsKey(id) && TemporaryBanned[id] > CW.Port.GameTime.time;
	}
}
