using System.Collections.Generic;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseClientGame")]
internal class BaseClientGame : BaseGame
{
	private List<EntityNetPlayer> _clientEntityNetPlayers = new List<EntityNetPlayer>();

	private List<ClientEntity> clientEntities = new List<ClientEntity>();

	private List<BotNetPlayer> bots = new List<BotNetPlayer>();

	public static int UsecCount;

	public static int BearCount;

	private bool _isFakeAdded;

	public ClientNetPlayer LocalPlayer { get; private set; }

	public bool IsFull => PlayerCount >= Main.HostInfo.MaxPlayers;

	protected int PlayerCount
	{
		get
		{
			int num = 0;
			foreach (EntityNetPlayer clientEntityNetPlayer in _clientEntityNetPlayers)
			{
				if (!clientEntityNetPlayer.IsSpectactor && !EntityNetPlayer.IsClientPlayer(clientEntityNetPlayer.ID))
				{
					num++;
				}
			}
			return num;
		}
	}

	public List<EntityNetPlayer> AlivePlayers
	{
		get
		{
			List<EntityNetPlayer> list = new List<EntityNetPlayer>();
			foreach (EntityNetPlayer clientEntityNetPlayer in _clientEntityNetPlayers)
			{
				if (clientEntityNetPlayer.IsDeadOrSpectactor || clientEntityNetPlayer.Position == CVars.h_v3infinity || clientEntityNetPlayer == LocalPlayer.Entity)
				{
					continue;
				}
				if (IsTeamGame)
				{
					if (LocalPlayer.IsAlive || LocalPlayer.IsTeam(clientEntityNetPlayer) || LocalPlayer.IsSpectactor)
					{
						list.Add(clientEntityNetPlayer);
					}
				}
				else
				{
					list.Add(clientEntityNetPlayer);
				}
			}
			return list;
		}
	}

	public List<EntityNetPlayer> AllPlayers => _clientEntityNetPlayers;

	public List<ClientEntity> AllEntities => clientEntities;

	public override void OnPoolDespawn()
	{
		if ((bool)LocalPlayer)
		{
			SingletoneForm<PoolManager>.Instance[LocalPlayer.name].Despawn(LocalPlayer.GetComponent<PoolItem>());
			LocalPlayer = null;
		}
		foreach (EntityNetPlayer clientEntityNetPlayer in _clientEntityNetPlayers)
		{
			SingletoneForm<PoolManager>.Instance[clientEntityNetPlayer.name].Despawn(clientEntityNetPlayer.GetComponent<PoolItem>());
		}
		_clientEntityNetPlayers.Clear();
		foreach (ClientEntity clientEntity in clientEntities)
		{
			SingletoneForm<PoolManager>.Instance[clientEntity.name].Despawn(clientEntity.GetComponent<PoolItem>());
		}
		clientEntities.Clear();
		foreach (BotNetPlayer bot in bots)
		{
			SingletoneForm<PoolManager>.Instance[bot.name].Despawn(bot.GetComponent<PoolItem>());
		}
		bots.Clear();
		_isFakeAdded = false;
		base.OnPoolDespawn();
	}

	public ClientEntity CreateClientEntity(int id, EntityType type)
	{
		LocalPlayer.FullUpdateRequest();
		ClientEntity clientEntity = null;
		if (type == EntityType.grenade)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_grenade"].Spawn().GetComponent<ClientEntity>();
		}
		if (type == EntityType.mortar)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_marker"].Spawn().GetComponent<ClientEntity>();
			StartData.weaponShaders.ReplaceEntityInvert(clientEntity.gameObject);
		}
		if (type == EntityType.sonar)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_marker"].Spawn().GetComponent<ClientEntity>();
			StartData.weaponShaders.ReplaceEntityInvert(clientEntity.gameObject);
		}
		if (type == EntityType.beacon)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_beacon"].Spawn().GetComponent<ClientEntity>();
		}
		if (type != EntityType.placement)
		{
			if (type == EntityType.mortar)
			{
				clientEntity.transform.FindChild("marker_red").renderer.enabled = true;
			}
			if (type == EntityType.sonar)
			{
				clientEntity.transform.FindChild("marker_green").renderer.enabled = true;
			}
		}
		else if (type == EntityType.placement)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_placement"].Spawn().GetComponent<ClientEntity>();
		}
		if (type == EntityType.tactical_point)
		{
			clientEntity = SingletoneForm<PoolManager>.Instance["client_tactical_point"].Spawn().GetComponent<ClientEntity>();
		}
		if (clientEntity == null)
		{
			return null;
		}
		Utility.SetLayerRecursively(clientEntity.gameObject, LayerMask.NameToLayer("Default"));
		clientEntity.transform.position = CVars.h_v3infinity;
		clientEntity.transform.parent = Peer.ClientGame.transform;
		return clientEntity;
	}

	public EntityNetPlayer CreateClientPlayerEntity(int id, EntityType type)
	{
		LocalPlayer.FullUpdateRequest();
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["entity_user"].Spawn();
		gameObject.transform.parent = Main.Trash;
		EntityNetPlayer component = gameObject.GetComponent<EntityNetPlayer>();
		component.ID = id;
		component.UC = new ClientCmdCollector();
		return component;
	}

	public override void Deserialize(eNetworkStream stream)
	{
		ArrayUtility.DeserializeList(stream, _clientEntityNetPlayers, CreateClientPlayerEntity);
		ArrayUtility.DeserializeList(stream, clientEntities, CreateClientEntity);
		if (!_isFakeAdded && Peer.ClientGame.LocalPlayer.Entity != null)
		{
			_isFakeAdded = true;
			Peer.ClientGame.AddPlayers();
		}
	}

	public void AddPlayers()
	{
		CVars.ClientPlayerId = (int)Peer.ClientGame.AllPlayers[0].ID - 3;
		for (int i = 0; i < (int)CVars.ClientPlayersCount; i++)
		{
			EntityNetPlayer entityNetPlayer = CreateClientPlayerEntity(i, EntityType.player);
			entityNetPlayer.Init(Peer.ClientGame.LocalPlayer.Entity, i);
			_clientEntityNetPlayers.Add(entityNetPlayer);
		}
	}

	public void ClearEntities()
	{
		foreach (ClientEntity clientEntity in clientEntities)
		{
			SingletoneForm<PoolManager>.Instance[clientEntity.name].Despawn(clientEntity.GetComponent<PoolItem>());
		}
		clientEntities.Clear();
	}

	public void BotMainInitialize(NetViewId myId, NetViewId targetId, int playerId, int group, float serverTime)
	{
		BotNetPlayer component = SingletoneForm<PoolManager>.Instance["client_botuser"].Spawn().GetComponent<BotNetPlayer>();
		component.transform.parent = transform;
		component.InitializeNetwork(new ClientCmdCollector(), myId, targetId, group);
		if (myId.Owner != GameNet.ServerId)
		{
			component.NetworkPlayer.owner = myId.Owner;
		}
		component.CreateViews();
		component.EnableViews();
		component.playerInfo.playerID = playerId;
		component.ChooseAmmunition();
		component.update = UpdateType.FullUpdate;
		component.StartLoading();
		bots.Add(component);
	}

	public void MainInitialize(NetViewId myId, NetViewId targetId, int playerId, int group, float serverTime)
	{
		base.MainInitialize();
		serverStartTime = serverTime;
		ClientNetPlayer component = SingletoneForm<PoolManager>.Instance["client_user"].Spawn().GetComponent<ClientNetPlayer>();
		component.transform.parent = transform;
		component.InitializeNetwork(new ClientCmdCollector(), myId, targetId, group);
		if (myId.Owner != GameNet.ServerId)
		{
			component.NetworkPlayer.owner = myId.Owner;
		}
		component.CreateViews();
		component.EnableViews();
		component.playerInfo.playerID = playerId;
		component.playerInfo.Nick = Main.UserInfo.nick;
		component.playerInfo.NickColor = Main.UserInfo.nickColor;
		component.playerInfo.clanTag = Main.UserInfo.clanTag;
		component.playerInfo.skillsInfos = Main.UserInfo.skillArray;
		component.playerInfo.clanSkillsInfos = ((!ClientLeagueSystem.IsLeagueGame) ? Main.UserInfo.clanSkillArray : new bool[0]);
		component.ChooseAmmunition();
		component.update = UpdateType.FullUpdate;
		component.StartLoading();
		LocalPlayer = component;
	}

	public override void OnFixedUpdate()
	{
		LocalPlayer.CallFixedUpdate();
		UsecCount = 0;
		BearCount = 0;
		foreach (EntityNetPlayer clientEntityNetPlayer in _clientEntityNetPlayers)
		{
			clientEntityNetPlayer.CallFixedUpdate();
			if (!clientEntityNetPlayer.IsSpectactor)
			{
				if (clientEntityNetPlayer.IsBear)
				{
					BearCount++;
				}
				else
				{
					UsecCount++;
				}
			}
		}
	}

	public override void OnUpdate()
	{
		if (LocalPlayer != null)
		{
			LocalPlayer.CallUpdate();
		}
	}

	public override void OnLateUpdate()
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		if ((bool)LocalPlayer)
		{
			LocalPlayer.CallLateUpdate();
		}
		foreach (EntityNetPlayer clientEntityNetPlayer in _clientEntityNetPlayers)
		{
			clientEntityNetPlayer.CallLateUpdate();
		}
		foreach (ClientEntity clientEntity in clientEntities)
		{
			clientEntity.CallLateUpdate();
		}
	}
}
