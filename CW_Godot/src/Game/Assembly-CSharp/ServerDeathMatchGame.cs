using System.Collections.Generic;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerDeathMatchGame")]
internal class ServerDeathMatchGame : BaseServerGame
{
	private CircleRandom spawnRandom = new CircleRandom();

	private List<Spawn> spawns = new List<Spawn>();

	public override bool IsTeamGame => false;

	public override void OnPoolDespawn()
	{
		spawnRandom = new CircleRandom();
		spawns = new List<Spawn>();
		base.OnPoolDespawn();
	}

	public override void Serialize(eNetworkStream stream)
	{
		base.Serialize(stream);
		int v = (int)state;
		stream.Serialize(ref v);
		float v2 = Mathf.Max(nextEventTime - (CW.Port.GameTime.realtimeSinceStartup), 0f);
		stream.Serialize(ref v2);
	}

	protected override void UpdateMatch()
	{
		base.UpdateMatch();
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
		{
			if (StopOnAllExit)
			{
				break;
			}
			if (OnNextTimeEvent)
			{
				RoundEnd();
				MatchEnd();
				break;
			}
			for (int i = 0; i < serverNetPlayers.Count; i++)
			{
				if (ServerLeagueSystem.Enabled)
				{
					if (serverNetPlayers[i].Points >= Main.GameModeInfo.LeagueMatchNeededPoints)
					{
						RoundEnd();
						MatchEnd();
					}
				}
				else if (serverNetPlayers[i].Points >= Main.GameModeInfo.matchNeededPoints)
				{
					RoundEnd();
					MatchEnd();
				}
			}
			break;
		}
		case MatchState.match_started:
		case MatchState.round_pre_ended:
		case MatchState.round_ended:
			break;
		}
	}

	public override void ClanBuffLogic(ServerNetPlayer reciever, ServerNetPlayer giver)
	{
		if (BIT.AND(reciever.ClanBuffTeammate, 1024))
		{
			reciever.playerInfo.buffs |= Buffs.unblicable;
		}
	}

	public override void MatchStart()
	{
		base.MatchStart();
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
		base.MatchEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchResultTime;
	}

	public override Spawn getSpawnPoint(bool IsBear = false)
	{
		List<Spawn> list = new List<Spawn>();
		for (int i = 0; i < spawns.Count; i++)
		{
			list.Add(spawns[i]);
		}
		list.Sort((Spawn spawn1, Spawn spawn2) => GetClosestSpawn(spawn1) - GetClosestSpawn(spawn2));
		if (!CVars.RandomSpawn)
		{
			return list[list.Count - 1];
		}
		int num = list.Count - 5;
		int max = list.Count - 1;
		if (num < 0)
		{
			num = 0;
		}
		return list[Random.Range(num, max)];
	}

	private int GetClosestSpawn(Spawn spawn)
	{
		float num = float.MaxValue;
		for (int i = 0; i < serverNetPlayers.Count; i++)
		{
			if (!serverNetPlayers[i].IsDeadOrSpectactor)
			{
				float magnitude = (serverNetPlayers[i].Position - spawn.pos).magnitude;
				if (magnitude <= num)
				{
					num = magnitude;
				}
			}
		}
		return (int)num;
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		SpawnPoint[] array = (SpawnPoint[])Object.FindObjectsOfType(typeof(SpawnPoint));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].isDeathMatch)
			{
				spawns.Add(new Spawn(array[i]));
			}
		}
		spawnRandom.InitNew(spawns.Count);
	}
}
