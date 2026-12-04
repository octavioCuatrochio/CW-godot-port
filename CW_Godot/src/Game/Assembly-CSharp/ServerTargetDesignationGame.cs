using System.Collections.Generic;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerTargetDesignationGame")]
internal class ServerTargetDesignationGame : BaseServerGame
{
	protected bool needAutoTeamBalance;

	protected bool winCountFix;

	protected CircleRandom spawnRandomBear = new CircleRandom();

	protected CircleRandom spawnRanomdUsec = new CircleRandom();

	protected List<Spawn> spawnsUsec = new List<Spawn>();

	protected List<Spawn> spawnsBear = new List<Spawn>();

	protected bool hasUsecs => UsecCount() != 0;

	protected bool hasBears => BearCount() != 0;

	private bool noBombPlaced => !AwaitingBomb();

	public override bool BearWin
	{
		get
		{
			if (bearWinCount > usecWinCount)
			{
				return true;
			}
			return false;
		}
	}

	public override bool NeedAdditionalRound
	{
		get
		{
			if (bearWinCount == usecWinCount)
			{
				return true;
			}
			return false;
		}
	}

	public override bool IsTeamGame => true;

	public override bool IsRounedGame => true;

	public override void OnPoolDespawn()
	{
		needAutoTeamBalance = false;
		winCountFix = false;
		spawnRandomBear = new CircleRandom();
		spawnRanomdUsec = new CircleRandom();
		spawnsUsec.Clear();
		spawnsBear.Clear();
		base.OnPoolDespawn();
	}

	protected bool AllBearDead()
	{
		bool result = true;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (!serverNetPlayer.IsSpectactor && serverNetPlayer.IsBear && serverNetPlayer.IsAlive)
			{
				result = false;
			}
		}
		return result;
	}

	protected bool AllUsecDead()
	{
		bool result = true;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (!serverNetPlayer.IsSpectactor && !serverNetPlayer.IsBear && serverNetPlayer.IsAlive)
			{
				result = false;
			}
		}
		return result;
	}

	private bool AwaitingBomb()
	{
		if ((bool)placement && (placement.state == PlacementState.waiting_bomber || placement.state == PlacementState.deplacing))
		{
			return true;
		}
		return false;
	}

	private int BearCount()
	{
		int num = 0;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (!serverNetPlayer.IsSpectactor && serverNetPlayer.IsBear)
			{
				num++;
			}
		}
		return num;
	}

	private int UsecCount()
	{
		int num = 0;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (!serverNetPlayer.IsSpectactor && !serverNetPlayer.IsBear)
			{
				num++;
			}
		}
		return num;
	}

	public override void Serialize(eNetworkStream stream)
	{
		base.Serialize(stream);
		int v = (int)state;
		stream.Serialize(ref v);
		float v2 = Mathf.Max(nextEventTime - (CW.Port.GameTime.realtimeSinceStartup), 0f);
		stream.Serialize(ref v2);
		stream.Serialize(ref usecWinCount);
		stream.Serialize(ref bearWinCount);
	}

	private float LevelX10PlusPoints(List<ServerNetPlayer> list)
	{
		float num = 0f;
		for (int i = 0; i < list.Count; i++)
		{
			num += (float)list[i].LevelX10PlusPoints;
		}
		return num;
	}

	private void AutoTeamBalance()
	{
		if (ServerLeagueSystem.Enabled || !needAutoTeamBalance)
		{
			return;
		}
		needAutoTeamBalance = false;
		List<List<ServerNetPlayer>> list = new List<List<ServerNetPlayer>>();
		List<ServerNetPlayer> list2 = new List<ServerNetPlayer>();
		List<ServerNetPlayer> list3 = new List<ServerNetPlayer>();
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer = serverNetPlayers[i];
			if (!serverNetPlayer.IsSpectactor)
			{
				if (serverNetPlayer.IsBear)
				{
					list2.Add(serverNetPlayer);
				}
				else
				{
					list3.Add(serverNetPlayer);
				}
			}
		}
		list2.Sort((ServerNetPlayer P1, ServerNetPlayer P2) => P1.LevelX10PlusPoints - P2.LevelX10PlusPoints);
		list3.Sort((ServerNetPlayer P1, ServerNetPlayer P2) => P1.LevelX10PlusPoints - P2.LevelX10PlusPoints);
		list.Add(list3);
		list.Add(list2);
		int num = Godot.Mathf.Abs(list2.Count - list3.Count);
		for (int num2 = 0; num2 < num; num2++)
		{
			int count = list[0].Count;
			int count2 = list[1].Count;
			if (count - count2 >= 1)
			{
				list[1].Add(list[0][0]);
				list[0].RemoveAt(0);
			}
			else if (count2 - count >= 1)
			{
				list[0].Add(list[1][0]);
				list[1].RemoveAt(0);
			}
		}
		for (int num3 = 0; num3 < serverNetPlayers.Count; num3++)
		{
			ServerNetPlayer serverNetPlayer2 = serverNetPlayers[num3];
			if (serverNetPlayer2.IsSpectactor)
			{
				continue;
			}
			for (int num4 = 0; num4 < list[0].Count; num4++)
			{
				if ((int)list[0][num4].ID == (int)serverNetPlayer2.ID && serverNetPlayer2.IsBear)
				{
					serverNetPlayer2.ChooseTeamFromClientBase(1);
				}
			}
			for (int num5 = 0; num5 < list[1].Count; num5++)
			{
				if ((int)list[1][num5].ID == (int)serverNetPlayer2.ID && !serverNetPlayer2.IsBear)
				{
					serverNetPlayer2.ChooseTeamFromClientBase(0);
				}
			}
		}
	}

	protected override void UpdateMatch()
	{
		base.UpdateMatch();
		switch (state)
		{
		case MatchState.stoped:
		case MatchState.alone:
			if (!StopOnQuit())
			{
				if (PlayerCount > 1)
				{
					MatchStart();
					RoundStart();
				}
				else if (AllBearDead() && AllUsecDead() && PlayerCount == 1)
				{
					MatchStart();
					AloneStart();
				}
			}
			break;
		case MatchState.round_going:
		{
			if (StopOnAllExit)
			{
				break;
			}
			bool flag = AllUsecDead() && hasUsecs;
			bool flag2 = AllBearDead() && hasBears && noBombPlaced;
			bool flag3 = AllUsecDead() && flag2;
			if (flag2 || flag3)
			{
				RoundPreEnd();
				BearWins(bearWins: false);
			}
			else if (flag)
			{
				RoundPreEnd();
				BearWins(bearWins: true);
			}
			else if (OnNextTimeEvent && noBombPlaced)
			{
				if (placement.IsWaitingOrDeplacing)
				{
					Radio(RadioEnum.beacon_failed_bomber, Main.GameModeInfo.isBearPlacement);
				}
				RoundPreEnd();
				BearWins(bearWins: false);
			}
			break;
		}
		case MatchState.round_pre_ended:
			if ((CW.Port.GameTime.realtimeSinceStartup) + 4f > nextEventTime)
			{
				RoundEnd();
			}
			break;
		case MatchState.round_ended:
			if (OnNextTimeEvent && !StopOnAllExit)
			{
				if (usecWinCount >= Main.GameModeInfo.matchNeededKills || bearWinCount >= Main.GameModeInfo.matchNeededKills)
				{
					MatchEnd();
				}
				else
				{
					RoundStart();
				}
			}
			break;
		case MatchState.match_result:
			if (OnNextTimeEvent)
			{
				state = MatchState.stoped;
			}
			break;
		case MatchState.match_started:
			break;
		}
	}

	public override void AloneStart()
	{
		base.AloneStart();
		DespawnPlacement();
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].DisablePlacement();
		}
		for (int j = 0; j < serverNetPlayers.Count; j++)
		{
			serverNetPlayers[j].BaseServerSpawn();
		}
	}

	public override void MatchStart()
	{
		base.MatchStart();
		usecWinCount = 0;
		bearWinCount = 0;
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup);
	}

	public override void RoundStart()
	{
		winCountFix = true;
		AutoTeamBalance();
		base.RoundStart();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchRoundTime;
		DespawnPlacement();
		FindPlacement();
		SpawnPlacement(placementIndex);
		ServerEntity component = SingletoneForm<PoolManager>.Instance["server_placement"].Spawn().GetComponent<ServerEntity>();
		component.transform.parent = transform;
		GetComponent<PoolItem>().Childs.Add(component.GetComponent<PoolItem>());
		component.state.type = EntityType.placement;
		component.state.PointType = placement.PointType;
		component.state.isBear = Main.GameModeInfo.isBearPlacement;
		component.transform.position = placement.transform.position;
		component.StartAsPlacement();
		AddEntity(component);
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].EnablePlacement(placement.PointType);
		}
		for (int j = 0; j < serverNetPlayers.Count; j++)
		{
			serverNetPlayers[j].BaseServerSpawn();
		}
	}

	public override void RoundPreEnd()
	{
		if (Godot.Mathf.Abs(UsecCount() - BearCount()) >= 2 && !needAutoTeamBalance && !ClientLeagueSystem.IsLeagueGame)
		{
			needAutoTeamBalance = true;
			Peer.ServerGame.EventMessage(string.Empty, ChatInfo.network_message, Language.AutoTeamBalance);
		}
		if ((bool)placement)
		{
			placement.Clear();
		}
		base.RoundPreEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.roundPreparingTime + 4f;
	}

	public override void RoundEnd()
	{
		DespawnPlacement();
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			serverNetPlayers[i].DisablePlacement();
		}
		base.RoundEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup);
	}

	public override void MatchEnd()
	{
		base.MatchEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchResultTime;
	}

	public override void BearWins(bool bearWins)
	{
		if (winCountFix)
		{
			if (bearWins)
			{
				bearWinCount++;
			}
			else
			{
				usecWinCount++;
			}
			winCountFix = false;
		}
		base.BearWins(bearWins);
	}

	protected void FindPlacement()
	{
		List<int> list = new List<int>();
		List<float> list2 = new List<float>();
		for (int i = 0; i < 3; i++)
		{
			if ((bool)GameObject.Find("placement_" + i))
			{
				list.Add(i);
				list2.Add(Random.value);
			}
		}
		placementIndex = list[0];
		float num = list2[0];
		for (int j = 1; j < list2.Count; j++)
		{
			if (list2[j] > num)
			{
				placementIndex = list[j];
				num = list2[j];
			}
		}
	}

	public override Spawn getSpawnPoint(bool isBear)
	{
		if (isBear)
		{
			Spawn result = spawnsBear[0];
			float num = 0f;
			for (int i = 0; i < spawnsBear.Count; i++)
			{
				float num2 = float.MaxValue;
				for (int j = 0; j < serverNetPlayers.Count; j++)
				{
					if (!serverNetPlayers[j].IsDeadOrSpectactor)
					{
						float magnitude = (serverNetPlayers[j].Position - spawnsBear[i].pos).magnitude;
						if (magnitude <= num2)
						{
							num2 = magnitude;
						}
					}
				}
				if (num2 > num)
				{
					result = spawnsBear[i];
					num = num2;
				}
			}
			return result;
		}
		Spawn result2 = spawnsUsec[0];
		float num3 = 0f;
		for (int k = 0; k < spawnsUsec.Count; k++)
		{
			float num4 = float.MaxValue;
			for (int l = 0; l < serverNetPlayers.Count; l++)
			{
				if (!serverNetPlayers[l].IsDeadOrSpectactor)
				{
					float magnitude2 = (serverNetPlayers[l].Position - spawnsUsec[k].pos).magnitude;
					if (magnitude2 <= num4)
					{
						num4 = magnitude2;
					}
				}
			}
			if (num4 > num3)
			{
				result2 = spawnsUsec[k];
				num3 = num4;
			}
		}
		return result2;
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		SpawnPoint[] array = (SpawnPoint[])Object.FindObjectsOfType(typeof(SpawnPoint));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isTeam && array[i].isBear)
			{
				spawnsBear.Add(new Spawn(array[i]));
			}
			if (array[i].isTeam && !array[i].isBear)
			{
				spawnsUsec.Add(new Spawn(array[i]));
			}
		}
		spawnRandomBear.InitNew(spawnsBear.Count);
		spawnRanomdUsec.InitNew(spawnsUsec.Count);
	}
}
