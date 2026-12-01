using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Server/ServerLoad")]
internal class ServerLoad : ServerEvent
{
	public static bool ErrorTest;

	public override void Initialize(PoolableBehaviour mono, params object[] args)
	{
		player = mono as ServerNetPlayer;
		player.CanSpawn = false;
		player.playerInfo.buffs |= Buffs.db_load;
		Console.print(string.Concat("NetPlayer ", player.UserInfo.userID, " Load (myID ", player.MyID, " targetID ", player.TargetID, ")"));
		HtmlLayer.RequestCompressed("?action=idload&user_id=" + player.UserInfo.userID.ToString(), OnLoad, OnLoadFail, string.Empty, string.Empty);
	}

	protected void ReadProfile(Dictionary<string, object> data)
	{
		player.UserInfo.weaponsStates = new WeaponInfo[Main.UserInfo.weaponsStates.Length];
		for (int i = 0; i < player.UserInfo.weaponsStates.Length; i++)
		{
			player.UserInfo.weaponsStates[i] = new WeaponInfo();
			player.UserInfo.weaponsStates[i].Init(initWithMain: true, i);
		}
		player.UserInfo.Read(data, WPAK: true);
		player.playerInfo.level = player.UserInfo.currentLevel;
		player.playerInfo.Nick = player.UserInfo.nick;
		player.playerInfo.NickColor = player.UserInfo.nickColor;
		player.playerInfo.IsSuspected = player.UserInfo.isSuspected;
		player.playerInfo.clanTag = player.UserInfo.clanTag;
		player.playerInfo.skillsInfos = player.UserInfo.skillArray;
		player.playerInfo.playerClass = player.UserInfo.playerClass;
		player.playerInfo.clanSkillsInfos = player.UserInfo.clanSkillArray;
		player.playerInfo.isModerator = player.UserInfo.Permission == EPermission.Moder;
		if (player.playerInfo.Nick == "Player")
		{
			player.playerInfo.Nick += player.UserInfo.userID.ToString();
		}
		if (player.playerInfo.Nick == "Guest")
		{
			player.playerInfo.Nick += player.playerInfo.playerID.ToString();
		}
		player.Stats = new Stats(forceInit: true);
	}

	protected void OnLoad(string text, string url)
	{
		OnLoad(text);
	}

	[Obfuscation(Exclude = true)]
	protected void OnLoad(string text)
	{
		Dictionary<string, object> dictionary = null;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
			if ((int)dictionary["result"] != 0)
			{
				OnLoadFail(new Exception("DataServer Error Bad Result"), "?action=idload");
				return;
			}
			ReadProfile(dictionary);
			if (player.UserInfo.banned != 0)
			{
				OnFail(new Exception(Language.ServerLoadOnFail0));
				return;
			}
			if (player.UserInfo.Permission <= EPermission.Tester && (Main.HostInfo.Name == "UnityTestServer" || Main.HostInfo.Name.Contains("Developer")))
			{
				return;
			}
			if (player.UserInfo.Permission != EPermission.Moder)
			{
				if (player.UserInfo.userID == IDUtil.GuestID && Main.IsTargetDesignation)
				{
					OnFail(new Exception(Language.ServerLoadOnFail2));
					return;
				}
				if (!Peer.Info.MyLevelRange(player.playerInfo.level) && player.UserInfo.Permission <= EPermission.Tester)
				{
					if (!Peer.HardcoreMode)
					{
						OnFail(new Exception(Language.ServerLoadOnFail4));
						return;
					}
					if (!player.UserInfo.skillsInfos[52].Unlocked)
					{
						OnFail(new Exception(Language.ServerLoadOnFail4));
						return;
					}
				}
			}
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
			}
			OnLoadFail(new Exception("DataServer Error " + ex), "?action=idload");
			return;
		}
		LoadEvents(text);
	}

	protected void OnLoadFail(Exception e)
	{
		if ((bool)player)
		{
			player.Disconnect();
		}
		Main.AddDatabaseRequestCallBack<InitUser>(() =>
		{
		}, () =>
		{
		}, new object[0]);
	}

	protected void OnLoadFail(Exception e, string url)
	{
		OnLoadFail(e);
	}

	protected virtual void LoadEvents(string text)
	{
		if (CVars.n_httpDebug)
		{
			Console.print(string.Concat("NetPlayer ", player.UserInfo.userID, " Load Finished"));
		}
		player.playerInfo.buffs -= 256;
		if (!player.playerInfo.isModerator)
		{
			Peer.ServerGame.EventMessage(player.playerInfo.Nick, ChatInfo.network_message, Language.PlayerConnected);
		}
		Peer.ServerGame.AddPlayer(player);
		CW.Port.Invokes.CancelInvoke(player.GetComponent<PoolItem>(), "Despawn");
		eNetwork.RPC("OpenConnectionFinished", player.NetworkPlayer, (int)player.UserID, player.TargetID, player.MyID, (int)player.ID, player.Group, Peer.ServerGame.ServerTime, SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--snow"));
		player.CanSpawn = true;
		OnResponse(text);
	}
}
