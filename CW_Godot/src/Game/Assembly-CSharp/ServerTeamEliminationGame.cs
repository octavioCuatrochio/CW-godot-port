using System.Collections.Generic;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerTeamEliminationGame")]
internal class ServerTeamEliminationGame : BaseServerGame
{
	private CircleRandom spawnRandom = new CircleRandom();

	private List<Spawn> spawns = new List<Spawn>();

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

	public override void OnPoolDespawn()
	{
		spawnRandom = new CircleRandom();
		spawns = new List<Spawn>();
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

	public int BearCount()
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

	public int UsecCount()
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

	protected override void UpdateMatch()
	{
		switch (state)
		{
		case MatchState.stoped:
			if (!StopOnQuit())
			{
				if (PlayerCount > 1)
				{
					MatchStart();
					RoundStart();
				}
				else if (PlayerCount == 1)
				{
					MatchStart();
					AloneStart();
				}
			}
			break;
		case MatchState.alone:
			if (!StopOnQuit() && PlayerCount > 1)
			{
				MatchStart();
				RoundStart();
			}
			break;
		case MatchState.match_result:
			if (OnNextTimeEvent)
			{
				state = MatchState.stoped;
			}
			break;
		case MatchState.round_going:
			if (StopOnAllExit)
			{
				break;
			}
			if (OnNextTimeEvent)
			{
				RoundEnd();
				MatchEnd();
			}
			if (ServerLeagueSystem.Enabled)
			{
				if (usecWinCount >= Main.GameModeInfo.LeagueMatchNeededTeamKills || bearWinCount >= Main.GameModeInfo.LeagueMatchNeededTeamKills)
				{
					RoundEnd();
					MatchEnd();
				}
			}
			else if (usecWinCount >= Main.GameModeInfo.matchNeededTeamKills || bearWinCount >= Main.GameModeInfo.matchNeededTeamKills)
			{
				RoundEnd();
				MatchEnd();
			}
			break;
		case MatchState.match_started:
		case MatchState.round_pre_ended:
		case MatchState.round_ended:
			break;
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
		base.RoundStart();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchRoundTime;
	}

	public override void RoundEnd()
	{
		base.RoundEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup);
	}

	public override void MatchEnd()
	{
		if (bearWinCount != 0 || usecWinCount != 0)
		{
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				if (serverNetPlayers[i].IsBear)
				{
					serverNetPlayers[i].Stats.IsWinner = ((bearWinCount >= usecWinCount) ? 1 : (-1));
				}
				else
				{
					serverNetPlayers[i].Stats.IsWinner = ((bearWinCount <= usecWinCount) ? 1 : (-1));
				}
			}
		}
		base.MatchEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchResultTime;
	}

	public override void BearWins(bool bearWins)
	{
		if (bearWins)
		{
			bearWinCount++;
		}
		else
		{
			usecWinCount++;
		}
	}

	private float getClosestPlayerDistance(Spawn S, bool hostile, bool isBear)
	{
		float num = float.MaxValue;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!serverNetPlayers[i].IsDeadOrSpectactor && (!hostile || serverNetPlayers[i].IsBear != isBear) && (hostile || serverNetPlayers[i].IsBear == isBear))
			{
				float magnitude = (serverNetPlayers[i].Position - S.pos).magnitude;
				if (magnitude <= num)
				{
					num = magnitude;
				}
			}
		}
		return num;
	}

	public override Spawn getSpawnPoint(bool IsBear = false)
	{
		List<Spawn> list = new List<Spawn>();
		for (int i = 0; i < spawns.Count; i++)
		{
			list.Add(spawns[i]);
		}
		list.Sort((Spawn S1, Spawn S2) => (int)getClosestPlayerDistance(S1, hostile: true, IsBear) - (int)getClosestPlayerDistance(S2, hostile: true, IsBear));
		for (int num = 0; num < list.Count / 2; num++)
		{
			list.RemoveAt(0);
		}
		list.Sort((Spawn S1, Spawn S2) => (int)getClosestPlayerDistance(S1, hostile: false, IsBear) - (int)getClosestPlayerDistance(S2, hostile: false, IsBear));
		if (!CVars.RandomSpawn)
		{
			return list[0];
		}
		int max = ((list.Count <= 3) ? list.Count : 3);
		return list[Random.Range(0, max)];
	}

	public override void OnLateUpdate()
	{
		base.OnLateUpdate();
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (Vip == null)
			{
				if (BIT.AND((int)serverNetPlayers[i].playerInfo.buffs, 65536))
				{
					serverNetPlayers[i].playerInfo.buffs -= 65536;
				}
			}
			else
			{
				if (serverNetPlayers[i].IsVip)
				{
					continue;
				}
				if (Peer.Info.TestVip)
				{
					if (BIT.AND((int)serverNetPlayers[i].playerInfo.buffs, 65536))
					{
						serverNetPlayers[i].playerInfo.buffs -= 65536;
					}
					if (Vip.IsTeam(serverNetPlayers[i].IsBear))
					{
						serverNetPlayers[i].playerInfo.buffs |= Buffs.defender;
					}
					continue;
				}
				Vector3 vector = Vip.Position - serverNetPlayers[i].Position;
				if (BIT.AND((int)serverNetPlayers[i].playerInfo.buffs, 65536))
				{
					serverNetPlayers[i].playerInfo.buffs -= 65536;
				}
				if (vector.magnitude < 15f && Vip.IsTeam(serverNetPlayers[i].IsBear))
				{
					serverNetPlayers[i].playerInfo.buffs |= Buffs.defender;
				}
			}
		}
		if (!CVars.TEAutoBalance)
		{
			return;
		}
		int num = BearCount();
		int num2 = UsecCount();
		ServerNetPlayer serverNetPlayer = null;
		PlayerType playerType = PlayerType.bear;
		PlayerType playerType2 = PlayerType.bear;
		int value = num - num2;
		if (Godot.Mathf.Abs(value) > 1)
		{
			playerType = ((num <= num2) ? PlayerType.usec : PlayerType.bear);
			playerType2 = ((num >= num2) ? PlayerType.usec : PlayerType.bear);
			serverNetPlayer = GetNextPlayer(playerType);
			if (!(serverNetPlayer == null))
			{
				serverNetPlayer.ChooseTeamFromClient((int)playerType2);
				serverNetPlayer.ChatFromClient(Language.PlayerAutoBallanced, 6);
				serverNetPlayer.isAutoBallanced = true;
			}
		}
	}

	private ServerNetPlayer GetNextPlayer(PlayerType fromTeam)
	{
		ServerNetPlayer serverNetPlayer = null;
		int num = int.MaxValue;
		bool flag = fromTeam == PlayerType.bear;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			ServerNetPlayer serverNetPlayer2 = serverNetPlayers[i];
			if (!serverNetPlayer2.isAutoBallanced && serverNetPlayer2.IsBear == flag)
			{
				int num2 = serverNetPlayer2.UserInfo.killCount + serverNetPlayer2.UserInfo.deathCount;
				if (num2 <= num)
				{
					serverNetPlayer = serverNetPlayer2;
					num = num2;
				}
			}
		}
		if (serverNetPlayer != null && !serverNetPlayer.IsAlive && !serverNetPlayer.IsSpectactor)
		{
			return serverNetPlayer;
		}
		return null;
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		SpawnPoint[] array = (SpawnPoint[])Object.FindObjectsOfType(typeof(SpawnPoint));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isTeamEllimination)
			{
				spawns.Add(new Spawn(array[i]));
			}
		}
		spawnRandom.InitNew(spawns.Count);
	}
}
