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

[AddComponentMenu("Scripts/Game/BaseRpcNetPlayer")]
internal class BaseRpcNetPlayer : BaseNetPlayer
{
	protected eNetworkPlayer networkPlayer;

	protected NetViewId myID;

	protected NetViewId targetID;

	protected eNetworkView myView;

	protected eNetworkView targetView;

	protected int group = IDUtil.NoID;

	[HideInInspector]
	public bool remoteClientLoaded;

	private ServerNetPlayer serverPlayer => this as ServerNetPlayer;

	private ClientNetPlayer clientPlayer => this as ClientNetPlayer;

	public eNetworkPlayer NetworkPlayer => networkPlayer;

	public NetViewId TargetID => targetID;

	public NetViewId MyID => myID;

	public int Group => group;

	public bool IsLoadingFinished { get; private set; }

	public override void OnPoolDespawn()
	{
		DestroyViews();
		remoteClientLoaded = false;
		if (networkPlayer != null)
		{
			if (networkPlayer.IsVirtual)
			{
				myID = default;
				targetID = default;
			}
			networkPlayer = null;
		}
		myView = null;
		targetView = null;
		group = IDUtil.NoID;
		base.OnPoolDespawn();
	}

	protected override void OnEnable()
	{
		if ((bool)myView)
		{
			myID = myView.viewID;
		}
		if ((bool)targetView)
		{
			targetID = targetView.viewID;
		}
		if ((bool)myView && (bool)targetView)
		{
			DisableViews();
			EnableViews();
		}
		base.OnEnable();
	}

	public override void CallLateUpdate()
	{
		base.CallLateUpdate();
	}

	public void ToClient(string name, params object[] args)
	{
		if (remoteClientLoaded)
		{
			targetView.RPC(name, targetID, args);
		}
	}

	public void ToClientPreload(string name, params object[] args)
	{
		targetView.RPC(name, targetID, args);
	}

	public void ToServer(string name, params object[] args)
	{
		targetView.RPC(name, targetID, args);
	}

	public void InitializeNetwork(BaseCmdCollector UC, NetViewId myID, NetViewId targetID, int group)
	{
		networkPlayer = new eNetworkPlayer();
		base.UC = UC;
		this.myID = myID;
		this.targetID = targetID;
		this.group = group;
	}

	public void CreateViews()
	{
		myView = gameObject.AddComponent<eNetworkView>();
		myView.owner = networkPlayer;
		if (this is ServerNetPlayer)
		{
			myView.sendRate = CVars.n_updaterate;
		}
		else
		{
			myView.sendRate = CVars.n_cmdrate;
		}
		myView.viewID = myID;
		myView.group = group;
		myView.stateSynchronization = NetSync.Unreliable;
		myView.observed = this;
		myView.isMine = true;
		targetView = gameObject.AddComponent<eNetworkView>();
		targetView.owner = networkPlayer;
		targetView.viewID = targetID;
		targetView.group = group;
		targetView.stateSynchronization = NetSync.Unreliable;
		targetView.observed = this;
		targetView.isMine = false;
	}

	public void DestroyViews()
	{
		if ((bool)myView)
		{
			if (myID != default(NetViewId))
			{
				myID = default;
			}
			CW.Port.Object.DestroyObject(myView.view);
			CW.Port.Object.DestroyObject(myView);
			myView = null;
		}
		if ((bool)targetView)
		{
			if (targetID != default(NetViewId))
			{
				targetID = default;
			}
			CW.Port.Object.DestroyObject(targetView.view);
			CW.Port.Object.DestroyObject(targetView);
			targetView = null;
		}
	}

	public void DisableViews()
	{
		if ((bool)myView)
		{
			myView.Disable();
		}
		if ((bool)targetView)
		{
			targetView.Disable();
		}
		if (networkPlayer != null && !networkPlayer.IsVirtual)
		{
			if ((bool)targetView)
			{
				targetView.Enable(targetID.owner);
			}
			eNetwork.DisableAllGroups(targetID.owner);
			eNetwork.SetReceivingEnabled(targetID.owner, group, enabled: true);
		}
	}

	public void EnableViews()
	{
		myView.Disable();
		targetView.Disable();
		if (!networkPlayer.IsVirtual)
		{
			myView.Enable(targetID.owner);
			targetView.Enable(targetID.owner);
			eNetwork.DisableAllGroups(targetID.owner);
			eNetwork.SetReceivingEnabled(targetID.owner, group, enabled: true);
			eNetwork.SetSendingEnabled(targetID.owner, group, enabled: true);
		}
	}

	public void AddClanBuffs(ServerNetPlayer player)
	{
		if (player.UserInfo.clanID != 0 && player.UserInfo.playerClass == PlayerClass.destroyer && player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_dest3))
		{
			ClanBuffDistance |= 134217728;
		}
		if (player.UserInfo.clanID != 0 && player.UserInfo.playerClass == PlayerClass.sniper && player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_sni2))
		{
			ClanBuffTeammate |= 1024;
		}
		if (player.UserInfo.clanID != 0 && player.UserInfo.playerClass == PlayerClass.gunsmith && player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_repair))
		{
			ClanBuffTeammate |= 268435456;
		}
		if (player.UserInfo.clanID != 0 && player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_squad))
		{
			ClanCompositeBuffItem |= 1 << (int)player.UserInfo.playerClass;
		}
		if (player.UserInfo.ClanRole >= Role.lt)
		{
			if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_lead1))
			{
				ClanBuffTeammate |= 16777216;
				ClanBuffSelf |= 16777216;
			}
			if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_lead2))
			{
				ClanBuffTeammate |= 33554432;
				ClanBuffSelf |= 33554432;
			}
			if (player.UserInfo.clanSkillUnlocked(Cl_Skills.cl_lead3))
			{
				ClanBuffDistance |= 67108864;
				ClanBuffSelf |= 67108864;
			}
		}
	}

	public void ClearClanBuffs()
	{
		ClanBuffDistance = 0;
		ClanBuffSelf = 0;
		ClanBuffTeammate = 0;
	}

	public virtual void ChooseTeamFromClientBase(int type, bool penalty = false)
	{
		CW.Port.Log.Info("ChooseTeamFromClientBase");
		if (Peer.ServerGame.IsFull && IsSpectactor)
		{
			return;
		}
		if (IsDeadOrSpectactor)
		{
			playerInfo.playerType = (PlayerType)type;
			ToClient("ChooseTeamFromServer", type);
			if (Main.IsRoundedGame && Peer.ServerGame.isInFirstTenSeconds && Peer.ServerGame.MatchState == MatchState.round_going && !IsSpectactor)
			{
				serverPlayer.EnablePlacement(Peer.ServerGame.Placement.PointType);
				serverPlayer.BaseServerSpawn();
			}
		}
		else if ((Main.IsRoundedGame || Main.IsTeamElimination || Main.IsTacticalConquest) && playerInfo.playerType != (PlayerType)type)
		{
			playerInfo.playerType = (PlayerType)type;
			ToClient("ChooseTeamFromServer", type);
			if (penalty)
			{
				serverPlayer.Stats.Suicide(serverPlayer);
			}
			serverPlayer.Kill(serverPlayer, 123, headShot: false, serverPlayer.ID, "legs", Vector3.zero);
			serverPlayer.Stats.Kill(serverPlayer);
		}
		else
		{
			ToClient("ChooseTeamFromServer", (int)playerInfo.playerType);
		}
		if (IsSpectactor)
		{
			serverPlayer.spectator_timer.Start();
		}
		if (!Peer.Info.Hardcore && !ServerLeagueSystem.Enabled)
		{
			if (type != 2)
			{
				AddClanBuffs(serverPlayer);
			}
			else
			{
				ClearClanBuffs();
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void Aim()
	{
		CW.Port.Log.Info("Aim");
		ammo.ChangeAimMode();
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public void Sit()
	{
		CW.Port.Log.Info("Sit");
		UInput.SetKey(UKeyCode.sit);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void ChangePlayerWeapon(int weapon)
	{
		CW.Port.Log.Info("BaseRpcNetPlayer.ChangePlayerWeapon");
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public void SendAdditionalData(int[] data)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void ChooseTeamFromClient(int type)
	{
		CW.Port.Log.Info("ChooseTeamFromClient");
		if ((!Peer.ServerGame.IsFull || !IsSpectactor) && !ServerLeagueSystem.Enabled)
		{
			ChooseTeamFromClientBase(type);
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void ChooseTeamFromServer(int type)
	{
		CW.Port.Log.Info("ChooseTeamFromServer");
		playerInfo.playerType = (PlayerType)type;
		EventFactory.Call("HideTeamChoose", 0.5f);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void ChooseAmmunitionFromClient(int suitIndex, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, string secondaryMods, string primaryMods, int mpExp, int weaponKit)
	{
		WeaponInfo[] weaponsStates = serverPlayer.UserInfo.weaponsStates;
		int num = ((primaryIndex >= weaponsStates.Length) ? (-1) : weaponsStates[primaryIndex].CurrentWeapon.skillReq);
		bool flag = num != -1;
		bool flag2 = primaryIndex != 127 && flag && serverPlayer.UserInfo.skillsInfos[num].Unlocked;
		int skillReq = weaponsStates[secondaryIndex].CurrentWeapon.skillReq;
		bool flag3 = secondaryIndex != 127 && skillReq != -1 && serverPlayer.UserInfo.skillsInfos[skillReq].Unlocked;
		if (secondaryIndex != 127 && weaponsStates[secondaryIndex].CurrentWeapon.IsPrimary)
		{
			secondaryIndex = 0;
		}
		if (primaryIndex != 127 && weaponsStates[primaryIndex].CurrentWeapon.IsSecondary)
		{
			primaryIndex = 127;
		}
		if (secondaryIndex != 127 && !weaponsStates[secondaryIndex].Unlocked && !flag3)
		{
			secondaryIndex = 0;
		}
		if (secondaryIndex != 127 && weaponsStates[secondaryIndex].repair_info >= (float)weaponsStates[secondaryIndex].CurrentWeapon.durability && !weaponsStates[secondaryIndex].CurrentWeapon.isPremium)
		{
			secondaryIndex = 0;
		}
		if (secondaryIndex != 127 && !weaponsStates[secondaryIndex].wtaskUnlocked && secondaryMod)
		{
			secondaryMod = false;
		}
		if (primaryIndex != 127 && (!weaponsStates[primaryIndex].Unlocked || flag) && !flag2)
		{
			primaryIndex = 127;
		}
		if (primaryIndex != 127 && weaponsStates[primaryIndex].repair_info >= (float)weaponsStates[primaryIndex].CurrentWeapon.durability && !weaponsStates[primaryIndex].CurrentWeapon.isPremium)
		{
			primaryIndex = 127;
		}
		if (primaryIndex != 127 && !weaponsStates[primaryIndex].wtaskUnlocked && primaryMod)
		{
			primaryMod = false;
		}
		SecondaryIndex = secondaryIndex;
		PrimaryIndex = primaryIndex;
		SecondaryMod = secondaryMod;
		PrimaryMod = primaryMod;
		WeaponKit = weaponKit;
		SecondaryMods = secondaryMods;
		PrimaryMods = primaryMods;
		serverPlayer.UserInfo.CurrentMpExp = mpExp;
	}

	public void BaseServerSpawn(int ID)
	{
		CW.Port.Log.Info(string.Concat(this, " BaseRpcNetPlayer.BaseServerSpawn ", this.ID));
		if ((Peer.ServerGame.MatchState != MatchState.round_going && Peer.ServerGame.MatchState != MatchState.alone) || IsAlive || IsSpectactor)
		{
			return;
		}
		Spawn spawnPoint = Peer.ServerGame.getSpawnPoint(IsBear, ID);
		if (spawnPoint != null)
		{
			float num = 0f;
			float num2 = 0f;
			if (SecondaryIndex != 127)
			{
				num = serverPlayer.UserInfo.weaponsStates[SecondaryIndex].repair_info;
			}
			if (PrimaryIndex != 127)
			{
				num2 = serverPlayer.UserInfo.weaponsStates[PrimaryIndex].repair_info;
			}
			SpawnPlayerObject(spawnPoint.pos, spawnPoint.euler, SecondaryIndex, PrimaryIndex, SecondaryMod, PrimaryMod, num, num2, SecondaryMods, PrimaryMods, WeaponKit);
			ToClient("SpawnFromServer", (int)playerInfo.playerType, spawnPoint.pos, spawnPoint.euler, SecondaryIndex, PrimaryIndex, SecondaryMod, PrimaryMod, num, num2, SecondaryMods, PrimaryMods, WeaponKit);
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void SpawnFromClient()
	{
		if (!Main.IsRoundedGame && serverPlayer.CanSpawn)
		{
			serverPlayer.BaseServerSpawn();
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void SpawnFromClientAt(int ID)
	{
		if (!Main.IsRoundedGame && serverPlayer.CanSpawn)
		{
			BaseServerSpawn(ID);
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void SpawnFromServer(int playerType, Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
		CW.Port.Log.Info("BaseRpcNetPlayer.SpawnFromServer");
		if (Main.IsGameLoaded)
		{
			playerInfo.playerType = (PlayerType)playerType;
			SpawnPlayerObject(pos, euler, secondaryIndex, primaryIndex, secondaryMod, primaryMod, secondary_repair_info, primary_repair_info, secondaryMods, primaryMods, weaponKit);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void ChatFromClient(string msg, int infoInt)
	{
		Peer.ServerGame.Chat(this, msg, (ChatInfo)infoInt);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void ChatFromServer(int playerID, string nick, int infoInt, string msg)
	{
		EventFactory.Call("ChatMessage", new object[3]
		{
			(ChatInfo)infoInt,
			nick,
			msg
		});
		Console.print(nick + ":" + msg, Colors.Chat);
		if (infoInt != 1 && infoInt != 7)
		{
			return;
		}
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			if ((int)Peer.ClientGame.AllPlayers[i].ID == playerID)
			{
				Peer.ClientGame.AllPlayers[i].Talk();
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void InfoFromServer(byte[] bytes)
	{
		Console.print("server: " + Encoding.UTF8.GetString(bytes), Colors.Chat);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void AdminCommandFromClient(string cmd, int userId = -1)
	{
		string[] array = cmd.Split(' ');
		if (serverPlayer.UserInfo.Permission < EPermission.Moder && cmd.Contains("kick") && serverPlayer.UserInfo.repa >= 500f)
		{
			Peer.ServerGame.Kick(Convert.ToInt32(array[1]), string.Empty);
		}
		if (serverPlayer.UserInfo.Permission >= EPermission.Moder)
		{
			if (cmd.Contains("ss"))
			{
				int num = Convert.ToInt32(array[1]);
				string reporterNick = string.Empty;
				ServerNetPlayer serverNetPlayer = null;
				foreach (ServerNetPlayer serverNetPlayer2 in Peer.ServerGame.ServerNetPlayers)
				{
					if ((int)serverNetPlayer2.ID == num)
					{
						serverNetPlayer = serverNetPlayer2;
					}
					if ((int)serverNetPlayer2.UserID == userId)
					{
						reporterNick = serverNetPlayer2.Nick;
					}
				}
				if ((bool)serverNetPlayer)
				{
					serverNetPlayer.CaptureScreen(reporterNick, userId);
				}
			}
			else if (cmd.Contains("ban"))
			{
				Peer.ServerGame.KickByUid(Convert.ToInt32(array[1]), string.Empty);
			}
		}
		if (serverPlayer.UserInfo.Permission < EPermission.Admin)
		{
			return;
		}
		if (cmd.StartsWith("bot_", StringComparison.OrdinalIgnoreCase))
		{
			ToClient("InfoFromServer", Encoding.UTF8.GetBytes(CW.Bots.BotManager.AdminCommand(cmd)));
			return;
		}
		try
		{
			if (cmd.ToLower().Contains("kick"))
			{
				Peer.ServerGame.Kick(Convert.ToInt32(array[1]), string.Empty);
			}
			else if (cmd.ToLower() == "nw_h")
			{
				ToClient("InfoFromServer", Encoding.UTF8.GetBytes(Utility.PrintHierarchy(SingletoneComponent<Main>.Instance.transform, 1)));
			}
			else if (cmd.ToLower() == "admin_pain")
			{
				CVars.a_grenade = true;
			}
			else if (cmd.ToLower() == "nw_info")
			{
				string text = "server network view info:";
				text += "\n\nNetwork.connections:";
				for (int i = 0; i < GameNet.Connections.Length; i++)
				{
					string text2 = text;
					text = string.Concat(text2, "\n", GameNet.Connections[i], " ", GameNet.Address(GameNet.Connections[i]));
				}
				text += "\n\nServerNetPlayers:";
				for (int j = 0; j < Peer.ServerGame.ServerNetPlayers.Count; j++)
				{
					string text2 = text;
					text = string.Concat(text2, "\nUID ", Peer.ServerGame.ServerNetPlayers[j].UserID, " ID ", Peer.ServerGame.ServerNetPlayers[j].ID, " myID ", Peer.ServerGame.ServerNetPlayers[j].myID, " targetID ", Peer.ServerGame.ServerNetPlayers[j].targetID);
					if (Peer.ServerGame.ServerNetPlayers[j].networkPlayer.IsVirtual)
					{
						text += "   Virtual";
						continue;
					}
					text2 = text;
					text = string.Concat(text2, "   Dedicated ", Peer.ServerGame.ServerNetPlayers[j].networkPlayer.owner, " ", GameNet.Address(Peer.ServerGame.ServerNetPlayers[j].networkPlayer.owner));
				}
				text += "\n\nloadingNetPlayer:";
				for (int k = 0; k < Peer.ServerGame.LoadingNetPlayers.Count; k++)
				{
					string text2 = text;
					text = string.Concat(text2, "\nUID ", Peer.ServerGame.LoadingNetPlayers[k].UserID, " ID ", Peer.ServerGame.LoadingNetPlayers[k].ID, " myID ", Peer.ServerGame.LoadingNetPlayers[k].myID, " targetID ", Peer.ServerGame.LoadingNetPlayers[k].targetID);
					if (Peer.ServerGame.LoadingNetPlayers[k].networkPlayer.IsVirtual)
					{
						text += "   Virtual";
						continue;
					}
					text2 = text;
					text = string.Concat(text2, "   Dedicated ", Peer.ServerGame.LoadingNetPlayers[k].networkPlayer.owner, " ", GameNet.Address(Peer.ServerGame.LoadingNetPlayers[k].networkPlayer.owner));
				}
				text += "\n\nNetworkViews:";
				NetView[] componentsInChildren = SingletoneComponent<Main>.Instance.GetComponentsInChildren<NetView>(includeInactive: true);
				for (int l = 0; l < componentsInChildren.Length; l++)
				{
					string text2 = text;
					text = string.Concat(text2, "\n", componentsInChildren[l], " ", componentsInChildren[l].ViewId);
				}
				ToClient("InfoFromServer", Encoding.UTF8.GetBytes(text));
			}
			else if (cmd.ToLower() == "start")
			{
				Peer.ServerGame.MatchStart();
				Peer.ServerGame.RoundStart();
			}
			else if (cmd.ToLower() == "stop")
			{
				Peer.ServerGame.RoundPreEnd();
				Peer.ServerGame.RoundEnd();
				Peer.ServerGame.MatchEnd();
			}
			else if (cmd.ToLower() == "restart")
			{
				Peer.ServerGame.RoundPreEnd();
				Peer.ServerGame.RoundEnd();
				Peer.ServerGame.MatchEnd();
			}
			else if (cmd.ToLower() == "bearwin")
			{
				Peer.ServerGame.RoundPreEnd();
				if (Main.IsTargetDesignation)
				{
					(Peer.ServerGame as ServerTargetDesignationGame).BearWins(bearWins: true);
				}
			}
			else if (cmd.ToLower() == "usecwin")
			{
				Peer.ServerGame.RoundPreEnd();
				if (Main.IsTargetDesignation)
				{
					(Peer.ServerGame as ServerTargetDesignationGame).BearWins(bearWins: false);
				}
			}
			else if (cmd.ToLower().Contains("match start"))
			{
				Peer.ServerGame.MatchStart();
			}
			else if (cmd.ToLower().Contains("round start"))
			{
				Peer.ServerGame.RoundStart();
			}
			else if (cmd.ToLower().Contains("round end"))
			{
				Peer.ServerGame.RoundEnd();
			}
			else if (cmd.ToLower().Contains("kill"))
			{
				Vector3 position = Peer.ServerGame.GetPlayer(Convert.ToInt32(array[1])).Position;
				Peer.ServerGame.Explosion(position);
				Peer.ServerGame.GrenadeExplosion(this as ServerNetPlayer, position);
			}
			else if (cmd.ToLower().Contains("server_targetframerate"))
			{
				CW.Port.App.targetFrameRate = Convert.ToInt32(array[1]);
			}
			else if (cmd.ToLower().Contains("round pre end"))
			{
				(Peer.ServerGame as ServerTargetDesignationGame).BearWins(bearWins: true);
				(Peer.ServerGame as ServerTargetDesignationGame).RoundPreEnd();
			}
			else if (cmd.ToLower().Contains("match end"))
			{
				Peer.ServerGame.RoundEnd();
				Peer.ServerGame.MatchEnd();
			}
			else if (cmd.ToLower().Contains("match time"))
			{
				float matchRoundTime = Main.GameModeInfo.matchRoundTime;
				string[] array2 = cmd.Split(' ');
				try
				{
					matchRoundTime = Convert.ToInt32(array2[2]);
				}
				catch (Exception e)
				{
					Console.exception(e);
				}
				Main.GameModeInfo.matchRoundTime = matchRoundTime;
			}
			else if (cmd.Contains("mortar"))
			{
				serverPlayer.ArmStreak(ArmstreakEnum.mortar);
			}
			else if (cmd.Contains("sonar"))
			{
				serverPlayer.ArmStreak(ArmstreakEnum.sonar);
			}
			else if (cmd.Contains("health"))
			{
				serverPlayer.Health = Convert.ToInt32(array[1]);
			}
			else if (cmd.Contains("armor"))
			{
				serverPlayer.Armor = Convert.ToInt32(array[1]);
			}
			else
			{
				if (cmd.Contains("grenade"))
				{
					if (array.Length == 2)
					{
						serverPlayer.ammo.state.grenadeCount += (short)(Convert.ToInt16(array[1]) - 1);
						serverPlayer.ArmStreak(ArmstreakEnum.grenade);
					}
					if (array.Length != 3)
					{
						return;
					}
					int num2 = Convert.ToInt32(array[2]);
					CW.Port.Log.Info("PLayerID " + num2);
					{
						foreach (ServerNetPlayer serverNetPlayer3 in Peer.ServerGame.ServerNetPlayers)
						{
							if ((int)serverNetPlayer3.ID == num2)
							{
								serverNetPlayer3.ammo.state.grenadeCount += (short)(Convert.ToInt16(array[1]) - 1);
								serverNetPlayer3.ArmStreak(ArmstreakEnum.grenade);
							}
						}
						return;
					}
				}
				if (cmd.Contains("boots"))
				{
					boots = Convert.ToSingle(array[1]);
				}
				else if (cmd.Contains("frog"))
				{
					frog = Convert.ToSingle(array[1]);
				}
				else if (cmd.Contains("close") && serverPlayer.UserInfo.Permission >= EPermission.Admin)
				{
					Peer.Disconnect(unloadAll: true);
					EventFactory.Call("ShowInterface");
					GameNet.Disconnect();
					CW.Port.App.Quit();
				}
			}
		}
		catch (Exception message)
		{
			CW.Port.Log.Info(message);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void VoteFromClient(string votefor)
	{
		Peer.ServerGame.EventMessage(serverPlayer.Nick, ChatInfo.network_message, Language.VotedFor + " " + votefor);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void SuspectFromClient(int uid, int type)
	{
		if (StartSuspectCooldown < 0f && SuspectCooldown < 0f && ReportSystem.Instance.ServerAddSuspect(uid, UserID, (ReportType)type))
		{
			SuspectCooldown = CVars.SuspectCooldownTime;
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void QuitFromClient(string reason)
	{
		Peer.ServerGame.PlayerDisconnected(serverPlayer, reason);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void QuitFromServer()
	{
		EventFactory.Call("HidePopup", new Popup(WindowsID.Quit, Language.Connection, Language.ExittingFromServer, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
		Peer.Disconnect(unloadAll: true);
		EventFactory.Call("ShowInterface");
		UpdateInfo();
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void SyncFromClient()
	{
		UC.Clear();
		update = UpdateType.FullUpdate;
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void SyncFinishedFromClient()
	{
		UC.Clear();
		update = UpdateType.Update;
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void FullUpdateRequestFromClient()
	{
		update = UpdateType.FullUpdate;
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void FullUpdateRequestFinishedFromClient()
	{
		update = UpdateType.Update;
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void StartLoadingFromClient()
	{
		loadingState = LoadingState.clientLoading;
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void FinishedLoadingFromClient()
	{
		EnableViews();
		loadingState = LoadingState.clientFinishedLoading;
		update = UpdateType.FullUpdate;
		remoteClientLoaded = true;
		if (ServerLeagueSystem.Enabled)
		{
			IsLoadingFinished = true;
			if (ServerLeagueSystem.Team(UserID) == 1)
			{
				playerInfo.playerType = PlayerType.bear;
			}
			if (ServerLeagueSystem.Team(UserID) == 2)
			{
				playerInfo.playerType = PlayerType.usec;
			}
			if (ServerLeagueSystem.Team(UserID) <= 0)
			{
				playerInfo.playerType = PlayerType.spectactor;
			}
			ChooseTeamFromClientBase((int)playerInfo.playerType);
			CW.Port.Log.Info("MatchStart");
		}
		else
		{
			serverPlayer.spectator_timer.Start();
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void PlayHit(int playerID, int targetID, float health, float armor, float power)
	{
		if (!Main.IsGameLoaded || (Health == health && Main.IsTeamGame && !Peer.HardcoreMode))
		{
			return;
		}
		if ((int)ID == targetID)
		{
			Hit(playerID, targetID, health, armor);
			if (UserInfo.skillUnlocked(Skills.att1))
			{
				EventFactory.Call("AddHit", playerID);
			}
			return;
		}
		EntityNetPlayer entityNetPlayer = null;
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			entityNetPlayer = Peer.ClientGame.AllPlayers[i];
			if (!entityNetPlayer.IsDeadOrSpectactor && !(entityNetPlayer.Position == CVars.h_v3infinity) && !(entityNetPlayer == Peer.ClientGame.LocalPlayer.Entity) && (int)entityNetPlayer.ID == targetID)
			{
				if (Peer.ClientGame.LocalPlayer.IsAlive)
				{
					entityNetPlayer.Hit(playerID, targetID, health, armor);
				}
				break;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void KillFromServer(string boneToBeWild, Vector3 bonePower)
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		if (IsPlayerObject)
		{
			Forms.OnDie();
			EventFactory.Call("Die");
			EntityNetPlayer entity = (this as ClientNetPlayer).Entity;
			if (entity != null)
			{
				if (entity.PlayerObject != null)
				{
					mainCamera.transform.parent = Utility.FindHierarchy(entity.PlayerTransform, "EYE_OF_GOD");
					mainCamera.transform.localPosition = Vector3.zero;
					mainCamera.transform.localEulerAngles = Vector3.zero;
					mainCamera = null;
					entity.Kill(boneToBeWild, bonePower);
				}
				else
				{
					entity.Disappear();
				}
			}
		}
		DespawnPlayerObject();
		KillPlayer();
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void RaiseWtaskFromServer(int index, int count, bool farmDetected)
	{
		if (Main.IsGameLoaded)
		{
			Main.UserInfo.weaponsStates[index].wtaskCurrent = count;
			if (farmDetected)
			{
				EventFactory.Call("WtaskFailed", new object[3]
				{
					Main.UserInfo.weaponsStates[index].CurrentWeapon.WtaskName,
					count,
					Main.UserInfo.weaponsStates[index].CurrentWeapon.wtask.count
				});
			}
			else if (count == Main.UserInfo.weaponsStates[index].CurrentWeapon.wtask.count)
			{
				EventFactory.Call("WtaskGained", Main.UserInfo.weaponsStates[index].CurrentWeapon.WtaskName);
				Main.AddDatabaseRequest<UnlockMasteringWtask>(new object[2]
				{
					Main.UserInfo.userID,
					Main.UserInfo.weaponsStates[index].CurrentWeapon.type
				});
			}
			else
			{
				EventFactory.Call("Wtask", new object[3]
				{
					Main.UserInfo.weaponsStates[index].CurrentWeapon.WtaskName,
					count,
					Main.UserInfo.weaponsStates[index].CurrentWeapon.wtask.count
				});
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void RaiseAchievementFromServer(int index, int count, bool farmDetected)
	{
		if (Main.IsGameLoaded)
		{
			if (farmDetected)
			{
				EventFactory.Call("AchievementFailed", index);
				return;
			}
			Main.UserInfo.achievementsInfos[index].current = count;
			string text = ((count != Main.UserInfo.achievementsInfos[index].count) ? "Achievement" : "AchievementGained");
			EventFactory.Call(text, index);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void RaiseContractFromServer(int difficulty, int count, bool farmDetected)
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		if (farmDetected)
		{
			EventFactory.Call("ContractFailed", new object[2]
			{
				(ContractTaskType)difficulty,
				count
			});
			return;
		}
		switch ((ContractTaskType)difficulty)
		{
		case ContractTaskType.EasyTask:
			Main.UserInfo.contractsInfo.easyCounter = count;
			break;
		case ContractTaskType.NormalTask:
			Main.UserInfo.contractsInfo.normalCounter = count;
			break;
		case ContractTaskType.HardTask:
			Main.UserInfo.contractsInfo.hardCounter = count;
			break;
		}
		EventFactory.Call("ContractGained", new object[2]
		{
			(ContractTaskType)difficulty,
			count
		});
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void ArmStreakFromServer(int armStreakFrom)
	{
		if (Main.IsGameLoaded)
		{
			if (armStreakFrom == 0)
			{
				playerInfo.hasMortar = true;
				EventFactory.Call("Armstreak", (ArmstreakEnum)armStreakFrom);
			}
			if (armStreakFrom == 1)
			{
				playerInfo.hasSonar = true;
				EventFactory.Call("Armstreak", (ArmstreakEnum)armStreakFrom);
			}
			if (armStreakFrom == 2)
			{
				ammo.state.grenadeCount++;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void CaptureScreenFromServer(string reporterNick, int reporterID)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void KillInfoFromServer(int killerId, int method, bool headShot, int killedId, string boneToBeWild, Vector3 boneForce, int weaponKills = 0)
	{
		int num = 0;
		if (!Main.IsGameLoaded)
		{
			return;
		}
		if (killedId == (int)playerInfo.playerID)
		{
			BannerGUI.KillerWeaponKillsCount = weaponKills;
		}
		string text = string.Empty;
		string text2 = "#ffffff";
		string text3 = string.Empty;
		string text4 = "#ffffff";
		EntityNetPlayer entityNetPlayer = null;
		EntityNetPlayer entityNetPlayer2 = null;
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			EntityNetPlayer entityNetPlayer3 = Peer.ClientGame.AllPlayers[i];
			if ((int)entityNetPlayer3.ID == killerId)
			{
				text = entityNetPlayer3.Nick;
				text2 = entityNetPlayer3.NickColor;
				entityNetPlayer = entityNetPlayer3;
				if (killedId == (int)playerInfo.playerID)
				{
					BannerGUI.KillerEntity = entityNetPlayer;
				}
			}
			if ((int)entityNetPlayer3.ID == killedId)
			{
				text3 = entityNetPlayer3.Nick;
				text4 = entityNetPlayer3.NickColor;
				entityNetPlayer2 = entityNetPlayer3;
				if (!entityNetPlayer3.isPlayer)
				{
					entityNetPlayer3.Kill(boneToBeWild, boneForce);
				}
			}
		}
		if (!entityNetPlayer || !entityNetPlayer2)
		{
			return;
		}
		Console.print(text + " killed " + text3 + " with " + (Weapons)method, Colors.Chat);
		if (method == 123)
		{
			killerId = -1;
			text = string.Empty;
		}
		bool isBear = entityNetPlayer.IsBear;
		bool isBear2 = entityNetPlayer2.IsBear;
		EventFactory.Call("AddBeef", new object[8] { text, text2, method, headShot, text3, text4, isBear, isBear2 });
		if ((int)ID == killerId)
		{
			EventFactory.Call("KillBanner", new object[4] { entityNetPlayer2.Nick, entityNetPlayer2.NickColor, entityNetPlayer2.Level, entityNetPlayer2.ClanTag });
			if (method != 122 && method != 126 && method != 124)
			{
				Main.UserInfo.userStats.weaponKills[method]++;
			}
		}
		else
		{
			if ((int)ID != killedId || killerId == -1)
			{
				return;
			}
			KillData killData = new KillData();
			killData.headShot = headShot;
			if (method == 123)
			{
				killData.self = true;
			}
			else
			{
				killData.method = (Weapons)method;
			}
			try
			{
				bool flag = false;
				if (entityNetPlayer.Ammo.state.equiped == WeaponEquipedState.Primary)
				{
					flag = entityNetPlayer.Ammo.state.primaryMod;
				}
				if (entityNetPlayer.Ammo.state.equiped == WeaponEquipedState.Secondary)
				{
					flag = entityNetPlayer.Ammo.state.secondaryMod;
				}
				EventFactory.Call("DeadBanner", new object[6] { killData.method, entityNetPlayer.Nick, entityNetPlayer.NickColor, entityNetPlayer.Level, entityNetPlayer.ClanTag, flag });
			}
			catch
			{
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void KillStreakFromServer(int killStreakFrom)
	{
		if (Main.IsGameLoaded)
		{
			EventFactory.Call("KillStreak", (KillStreakEnum)killStreakFrom);
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void ExpFromServer(float currentXP, float exp, float bonusExp)
	{
		if (Main.IsGameLoaded)
		{
			Main.UserInfo.currentXP = currentXP;
			EventFactory.Call("Exp", new object[2]
			{
				(int)exp,
				(int)bonusExp
			});
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void LevelUpFromServer(float currentXP, int SP, int deltaSP)
	{
		if (Main.IsGameLoaded)
		{
			Main.UserInfo.currentXP = currentXP;
			EventFactory.Call("LevelUp", new object[2]
			{
				Main.UserInfo.getLevel(currentXP),
				deltaSP
			});
			Main.UserInfo.SP = SP;
			Main.UserInfo.RefreshPlayerLevel();
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void MasteringExpFromServer(int exp)
	{
		if (Main.IsGameLoaded)
		{
			Main.UserInfo.CurrentMpExp += exp;
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void ServerReload()
	{
		ammo.ServerReload();
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void MpFromServer(int currentMpExp)
	{
		if (Main.IsGameLoaded)
		{
			Main.UserInfo.CurrentMpExp = currentMpExp;
			EventFactory.Call("GainMp");
			Main.UserInfo.Mastering.MasteringPoints++;
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void AddAttackerFromServer(int id)
	{
		if (Main.IsGameLoaded)
		{
			EventFactory.Call("AddEnemy", id);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void MarkPlayerFromServer(int id)
	{
		if (Main.IsGameLoaded)
		{
			EventFactory.Call("AddEnemy", id);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void MarkPlayer(int id)
	{
		if (!Main.IsGameLoaded || !Peer.ServerGame.IsTeamGame)
		{
			return;
		}
		List<ServerNetPlayer> serverNetPlayers = Peer.ServerGame.ServerNetPlayers;
		ServerNetPlayer serverNetPlayer = null;
		foreach (ServerNetPlayer item in serverNetPlayers)
		{
			if ((int)item.ID == id)
			{
				serverNetPlayer = item;
			}
		}
		if (serverNetPlayer == null || serverNetPlayer.IsDeadOrSpectactor)
		{
			return;
		}
		bool isBear = serverNetPlayer.IsBear;
		foreach (ServerNetPlayer item2 in serverNetPlayers)
		{
			if (item2.IsBear != isBear && !(item2 == serverNetPlayer) && !item2.IsDeadOrSpectactor)
			{
				item2.AddAttacker(id);
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void PlayerHilight(int id)
	{
		if (!Main.IsGameLoaded || !Peer.ServerGame.IsTeamGame)
		{
			return;
		}
		List<ServerNetPlayer> serverNetPlayers = Peer.ServerGame.ServerNetPlayers;
		ServerNetPlayer serverNetPlayer = this as ServerNetPlayer;
		if (!(serverNetPlayer != null))
		{
			return;
		}
		foreach (ServerNetPlayer item in serverNetPlayers)
		{
			if ((int)item.ID == id)
			{
				item.Hightlight();
				if (!serverNetPlayer.hightlitedPlayers.Contains(item))
				{
					serverNetPlayer.Exp(5f, 0f);
					serverNetPlayer.hightlitedPlayers.Add(item);
				}
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void GameEventMessageFromServer(string nick, int infoInt, string msg)
	{
		EventFactory.Call("ChatMessage", new object[3]
		{
			(ChatInfo)infoInt,
			nick,
			msg
		});
		Console.print(nick + ":" + msg, Colors.Chat);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void UpdateInfo()
	{
		Main.AddDatabaseRequest<LoadProfile>(new object[0]);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void MatchStartFromServer()
	{
		playerInfo.hasMortar = false;
		playerInfo.hasSonar = false;
		if (Main.IsGameLoaded)
		{
			Forms.OnMatchStart();
			if (ClientLeagueSystem.IsLeagueGame)
			{
				(this as ClientNetPlayer).IsTeamChoosed = true;
				ClientLeagueSystem.MatchStarting();
			}
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void SendDataOnConnect(byte[] bytes)
	{
		if (ClientLeagueSystem.IsLeagueGame)
		{
			ClientLeagueSystem.SetMatchData(Encoding.UTF8.GetString(bytes));
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void MatchEndFromServer(byte[] bytes)
	{
		Peer.ClientGame.ClearEntities();
		DespawnPlayerObject();
		KillPlayer();
		if (Main.IsGameLoaded)
		{
			if (ClientLeagueSystem.IsLeagueGame)
			{
				ClientLeagueSystem.MatchEnd(Encoding.UTF8.GetString(bytes));
			}
			else
			{
				EventFactory.Call("ShowMatchEndResult", new object[1] { Encoding.UTF8.GetString(bytes) });
			}
			Forms.OnMatchEnd();
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void RoundStartFromServer()
	{
		Peer.ClientGame.ClearEntities();
		DespawnPlayerObject();
		KillPlayer();
		if (Main.IsGameLoaded)
		{
			Forms.OnRoundStart();
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void RoundEndFromServer()
	{
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			Peer.ClientGame.AllPlayers[i].Disappear();
		}
		Peer.ClientGame.ClearEntities();
		DespawnPlayerObject();
		KillPlayer();
		CW.Port.Routine.Stop(this, "MortarExplosionEnum");
		if (Main.IsGameLoaded)
		{
			Forms.OnRoundEnd();
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void BearWinsFromServer(bool bearWins)
	{
		if (Main.IsGameLoaded)
		{
			EventFactory.Call("ShowRoundEnd", bearWins);
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void EnablePlacementFromServer(int placementIndex)
	{
		if (Main.IsGameLoaded)
		{
			DisablePlacementFromServer();
			Peer.ClientGame.SpawnPlacement(placementIndex);
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void DisablePlacementFromServer()
	{
		if (Main.IsGameLoaded)
		{
			Peer.ClientGame.DespawnPlacement();
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void RadioFromClient(int radio)
	{
		Peer.ServerGame.Radio((RadioEnum)radio, IsBear);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void RadioFromServer(int radio)
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		PoolItem component = GetComponent<PoolItem>();
		if (IsAlive)
		{
			component = mainCamera.GetComponent<PoolItem>();
		}
		if (clientPlayer != null)
		{
			if (radio == 14)
			{
				clientPlayer.PlayTDRadio("round_start", component);
			}
			if (radio == 13)
			{
				EventFactory.Call("Beep");
			}
			if (radio == 18)
			{
				clientPlayer.PlayChatRadio("bear_hurt1", component);
			}
			if (radio == 19)
			{
				clientPlayer.PlayChatRadio("bear_hurt2", component);
			}
			if (radio == 20)
			{
				clientPlayer.PlayChatRadio("bear_needhelp", component);
			}
			if (radio == 21)
			{
				clientPlayer.PlayChatRadio("bear_needhelp2", component);
			}
			if (radio == 22)
			{
				clientPlayer.PlayChatRadio("bear_empty1", component);
			}
			if (radio == 23)
			{
				clientPlayer.PlayChatRadio("bear_empty2", component);
			}
			if (radio == 24)
			{
				clientPlayer.PlayChatRadio("bear_grenade", component);
			}
			if (radio == 25)
			{
				clientPlayer.PlayChatRadio("bear_grenade2", component);
			}
			if (radio == 26)
			{
				clientPlayer.PlayChatRadio("bear_killconfirmed1", component);
			}
			if (radio == 27)
			{
				clientPlayer.PlayChatRadio("bear_killconfirmed2", component);
			}
			if (radio == 28)
			{
				clientPlayer.PlayChatRadio("bear_killconfirmed3", component);
			}
			if (radio == 29)
			{
				clientPlayer.PlayChatRadio("bear_teammatedown", component);
			}
			if (radio == 30)
			{
				clientPlayer.PlayChatRadio("bear_clear1", component);
			}
			if (radio == 31)
			{
				clientPlayer.PlayChatRadio("bear_clear2", component);
			}
			if (radio == 32)
			{
				clientPlayer.PlayChatRadio("bear_coverme1", component);
			}
			if (radio == 33)
			{
				clientPlayer.PlayChatRadio("bear_coverme2", component);
			}
			if (radio == 34)
			{
				clientPlayer.PlayChatRadio("bear_eyesopen1", component);
			}
			if (radio == 35)
			{
				clientPlayer.PlayChatRadio("bear_eyesopen2", component);
			}
			if (radio == 36)
			{
				clientPlayer.PlayChatRadio("bear_followme1", component);
			}
			if (radio == 37)
			{
				clientPlayer.PlayChatRadio("bear_followme2", component);
			}
			if (radio == 38)
			{
				clientPlayer.PlayChatRadio("bear_gogogo1", component);
			}
			if (radio == 39)
			{
				clientPlayer.PlayChatRadio("bear_gogogo2", component);
			}
			if (radio == 40)
			{
				clientPlayer.PlayChatRadio("bear_goodwork1", component);
			}
			if (radio == 41)
			{
				clientPlayer.PlayChatRadio("bear_goodwork2", component);
			}
			if (radio == 42)
			{
				clientPlayer.PlayChatRadio("bear_negative1", component);
			}
			if (radio == 43)
			{
				clientPlayer.PlayChatRadio("bear_negative2", component);
			}
			if (radio == 44)
			{
				clientPlayer.PlayChatRadio("bear_rogerthat1", component);
			}
			if (radio == 45)
			{
				clientPlayer.PlayChatRadio("bear_rogerthat2", component);
			}
			if (radio == 46)
			{
				clientPlayer.PlayChatRadio("bear_stop1", component);
			}
			if (radio == 47)
			{
				clientPlayer.PlayChatRadio("bear_stop2", component);
			}
		}
		if (Main.IsTargetDesignation)
		{
			if (radio == 0)
			{
				clientPlayer.PlayTDRadio("01_bear_beacon_request", component);
			}
			if (radio == 1 && (bool)Peer.ClientGame.Placement)
			{
				clientPlayer.PlayRadio(SingletoneForm<SoundFactory>.Instance.placementSounds[(int)Peer.ClientGame.Placement.PointType].request, component);
			}
			if (radio == 2 && (bool)Peer.ClientGame.Placement)
			{
				clientPlayer.PlayRadio(SingletoneForm<SoundFactory>.Instance.placementSounds[(int)Peer.ClientGame.Placement.PointType].recieved, component);
			}
			if (radio == 3)
			{
				clientPlayer.PlayTDRadio("04_bear_beacon_placing", component);
			}
			if (radio == 4)
			{
				clientPlayer.PlayTDRadio("05_bear_beacon_placing2_bomber", component);
			}
			if (radio == 5)
			{
				clientPlayer.PlayTDRadio("06_bear_beacon_placing3", component);
			}
			if (radio == 7)
			{
				clientPlayer.PlayTDRadio("07_bear_beacon_success_bomber", component);
			}
			if (radio == 8)
			{
				clientPlayer.PlayTDRadio("08_bear_beacon_success2", component);
			}
			if (radio == 6)
			{
				clientPlayer.PlayTDRadio("07_bear_beacon_failed_bomber", component);
			}
			if (radio == 10)
			{
				clientPlayer.PlayTDRadio("beacon_danger", component);
			}
			if (radio == 11)
			{
				clientPlayer.PlayTDRadio("beacon_deployed_3rd", component);
			}
			if (radio == 12)
			{
				clientPlayer.PlayTDRadio("beacon_difused_3rd", component);
			}
		}
		else if (Main.IsTeamElimination)
		{
			if (radio == 16)
			{
				clientPlayer.PlayTERadio(((RadioEnum)radio).ToString(), component);
			}
			if (radio == 17)
			{
				clientPlayer.PlayTERadio(((RadioEnum)radio).ToString(), component);
			}
		}
		else if (Main.IsTacticalConquest)
		{
			if (radio == 48)
			{
				clientPlayer.PlayTCRadio("point_start2_capture", component);
			}
			if (radio == 49)
			{
				clientPlayer.PlayTCRadio("point_friendly_recapturing_loop", component);
			}
			if (radio == 50)
			{
				clientPlayer.PlayTCRadio("point_enemy_recapturing", component);
			}
			if (radio == 51)
			{
				clientPlayer.PlayTCRadio("point_finish_capture", component);
			}
			if (radio == 52)
			{
				clientPlayer.PlayTCRadio("point_captured", component);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void TacticalExplosionFromServer(Vector3 pos, int placementIndex)
	{
		if (Main.IsGameLoaded)
		{
			DespawnPlayerObject();
			KillPlayer();
			CW.Port.Routine.Start(this, TacticalExplosionCamera(pos, placementIndex));
		}
	}

	[Obfuscation(Exclude = true)]
	protected virtual async CW.Port.Routine TacticalExplosionCamera(Vector3 pos, int placementIndex)
	{
		clientPlayer.ExplosionCamera = SingletoneForm<PoolManager>.Instance["placement_camera_" + placementIndex].Spawn();
		CameraListener.ChangeTo(clientPlayer.ExplosionCamera);
		Utility.ChangeParent(clientPlayer.ExplosionCamera.transform, Main.Trash);
		clientPlayer.ExplosionCamera.rigidbody.Sleep();
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.4f));
		Audio.Play(Peer.ClientGame.Placement.transform.position, SingletoneForm<SoundFactory>.Instance.placementSounds[(int)Peer.ClientGame.Placement.PointType].explosion, -1f, -1f);
		EventFactory.Call("BannerShowed");
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(1.7f));
		EventFactory.Call("Blink", pos);
		clientPlayer.ExplosionCamera.rigidbody.WakeUp();
		clientPlayer.ExplosionCamera.rigidbody.AddExplosionForce(400f, pos, 200f, 1.3f, ForceMode.Impulse);
		clientPlayer.ExplosionCamera.GetComponent<PoolItem>().AutoDespawn(21f);
		EventFactory.Call("ShowSpectactorCamera", 20f);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public virtual void ExplosionFromServer(Vector3 pos)
	{
		if (!Main.IsGameLoaded)
		{
			return;
		}
		if ((bool)controller)
		{
			(controller as ClientMoveController).shaker.InitShake(pos);
		}
		Collider[] array = Physics.OverlapSphere(pos, 20f, 1 << LayerMask.NameToLayer("client_ragdoll"));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].rigidbody != null)
			{
				array[i].rigidbody.AddExplosionForce(50f, pos, 20f, 1.3f, ForceMode.Impulse);
			}
		}
		DecalsAndTracersData.CreateGrenade(pos);
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public virtual void MortarExplosionFromServer(string json)
	{
		if (Main.IsGameLoaded)
		{
			Dictionary<string, object>[] array = ArrayUtility.ArrayFromJSON(json, "data");
			eVector3[] array2 = new eVector3[array.Length];
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i] = new eVector3();
				array2[i].Convert(array[i], isWrite: false);
			}
			CW.Port.Routine.Start(this, MortarExplosionEnum(array2), "MortarExplosionEnum");
		}
	}

	protected virtual async CW.Port.Routine MortarExplosionEnum(object obj)
	{
		eVector3[] poses = (eVector3[])obj;
		await CW.Port.Wait.Seconds(2f);
		Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.mortarClips[0], -1f, -1f);
		await CW.Port.Wait.Seconds(3f);
		Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.mortarClips[1], -1f, -1f);
		await CW.Port.Wait.Seconds(1f);
		Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.mortarClips[2], -1f, -1f);
		await CW.Port.Wait.Seconds(1f);
		for (int i = 0; i < poses.Length; i++)
		{
			DecalsAndTracersData.CreateTracerFromTheSky(poses[i].Value);
			await CW.Port.Wait.Seconds(0.1f);
			await CW.Port.Wait.FixedUpdate;
			DecalsAndTracersData.CreateGrenade(poses[i].Value);
			if ((bool)controller)
			{
				(controller as ClientMoveController).shaker.InitShake(poses[i].Value);
			}
			Collider[] colliders = Physics.OverlapSphere(Position, 10f, 1 << LayerMask.NameToLayer("client_ragdoll"));
			for (int x = 0; x < colliders.Length; x++)
			{
				if (colliders[x].rigidbody != null)
				{
					colliders[x].rigidbody.AddExplosionForce(50f, Position, 10f, 1.3f, ForceMode.Impulse);
				}
			}
			await CW.Port.Wait.Seconds(0.1f);
		}
	}
}
