using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerTacticalConquestGame")]
internal class ServerTacticalConquestGame : BaseServerGame
{
	protected bool needAutoTeamBalance;

	protected bool winCountFix;

	private float _deltaTimeCapturePoints = 3f;

	private float _timeCapturePoints;

	protected float deltaCapture = 0.1f;

	protected eTimer bearTimer = new eTimer();

	protected eTimer usecTimer = new eTimer();

	protected eTimer soundTimer = new eTimer();

	protected bool bearMatchEndExp;

	protected bool usecMatchEndExp;

	private float tempbearWincount;

	private float tempusecWincount;

	private TacticalPoint[] tacticalPoints;

	public TacticalPoint[] TacticalPoints => tacticalPoints;

	private System.Random randomSpawn = new System.Random();

	protected bool hasBears => BearCount() != 0;

	protected bool hasUsecs => UsecCount() != 0;

	public override bool BearWin => bearWinCount > usecWinCount;

	public override bool DeadHeat => bearWinCount == usecWinCount;

	public override bool IsTeamGame => true;

	public override void OnPoolDespawn()
	{
		needAutoTeamBalance = false;
		winCountFix = false;
		base.OnPoolDespawn();
	}

	protected bool AllBearDead()
	{
		bool result = true;
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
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
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			if (!serverNetPlayer.IsSpectactor && !serverNetPlayer.IsBear && serverNetPlayer.IsAlive)
			{
				result = false;
			}
		}
		return result;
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
		stream.Serialize(ref bearWinCount);
		stream.Serialize(ref usecWinCount);
		short v3 = (short)tacticalPoints.Length;
		stream.Serialize(ref v3);
		try
		{
			TacticalPoint[] array = tacticalPoints;
			foreach (TacticalPoint tacticalPoint in array)
			{
				tacticalPoint.Serialize(stream);
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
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
				if (usecWinCount >= Main.GameModeInfo.LeagueMatchNeededPoints || bearWinCount >= Main.GameModeInfo.LeagueMatchNeededPoints)
				{
					RoundEnd();
					MatchEnd();
				}
			}
			else if (usecWinCount >= Main.GameModeInfo.matchNeededPoints || bearWinCount >= Main.GameModeInfo.matchNeededPoints)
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

	public override void AloneStart()
	{
		base.AloneStart();
	}

	public override void MatchStart()
	{
		base.MatchStart();
		bearWinCount = 0;
		usecWinCount = 0;
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup);
		ClearData();
	}

	public void ClearData()
	{
		TacticalPoint[] array = tacticalPoints;
		foreach (TacticalPoint tacticalPoint in array)
		{
			tacticalPoint.Clear();
		}
		tempbearWincount = 0f;
		tempusecWincount = 0f;
	}

	public override void RoundStart()
	{
		base.RoundStart();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchRoundTime;
	}

	private void InitTacticalPoint()
	{
		tacticalPoints = (TacticalPoint[])CW.Port.Object.FindSceneObjectsOfType(typeof(TacticalPoint));
		SortTP(tacticalPoints);
		TacticalPoint[] array = tacticalPoints;
		foreach (TacticalPoint tacticalPoint in array)
		{
			tacticalPoint.SetAsServerEntity();
		}
	}

	private void SortTP(TacticalPoint[] ob)
	{
		TacticalPoint tacticalPoint = null;
		for (int i = 0; i < ob.Length; i++)
		{
			for (int j = 0; j < ob.Length; j++)
			{
				if (ob[i].NumberOfPoint < ob[j].NumberOfPoint)
				{
					tacticalPoint = ob[i];
					ob[i] = ob[j];
					ob[j] = tacticalPoint;
				}
			}
		}
	}

	public override void RoundEnd()
	{
		base.RoundEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup);
	}

	public override Spawn getSpawnPoint(bool isBear, int ID)
	{
		Spawn result = null;
		foreach (TacticalPoint item in tacticalPoints.Where((TacticalPoint tacticalPoint2) => tacticalPoint2.NumberOfPoint == ID))
		{
			TacticalPoint tacticalPoint = item;
			if (item.SpawnAtBase)
			{
				using IEnumerator<TacticalPoint> enumerator2 = tacticalPoints.Where((TacticalPoint basePoint) => basePoint.IsBasePoint).GetEnumerator();
				if (enumerator2.MoveNext())
				{
					TacticalPoint current2 = enumerator2.Current;
					CW.Port.Log.Info("SpawnAtBase!!!");
					tacticalPoint = current2;
				}
			}
			bool flag = (tacticalPoint.pointState == TacticalPointState.bear_captured || tacticalPoint.pointState == TacticalPointState.bear_homeBase) && isBear;
			bool flag2 = (tacticalPoint.pointState == TacticalPointState.usec_captured || tacticalPoint.pointState == TacticalPointState.usec_homeBase) && !isBear;
			if ((!flag && !flag2) || tacticalPoint.spawnPoints.Count <= 0)
			{
				continue;
			}
			result = new Spawn(tacticalPoint.spawnPoints[CW.Port.Random.Range(0, tacticalPoint.spawnPoints.Count - 1)]);
			break;
		}
		return result;
	}

	public override void MatchEnd()
	{
		AddExpForMatchEnd();
		base.MatchEnd();
		nextEventTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.matchResultTime;
		TacticalPoint[] array = tacticalPoints;
		foreach (TacticalPoint tacticalPoint in array)
		{
			tacticalPoint.Clear();
		}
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

	public override void OnLevelLoaded()
	{
		base.OnLevelLoaded();
		InitTacticalPoint();
	}

	public override Spawn getSpawnPoint(bool isBear)
	{
		return null;
	}

	public override void MainInitialize()
	{
		base.MainInitialize();
		InitTacticalPoint();
	}

	public override void OnLateUpdate()
	{
		float time = CW.Port.GameTime.time;
		base.OnLateUpdate();
		if (MatchState == MatchState.alone || MatchState == MatchState.match_result || iBearCount < 3 || iUsecCount < 3)
		{
			TacticalPoint.canUpdate = false;
		}
		else
		{
			TacticalPoint.canUpdate = true;
		}
		if (_timeCapturePoints < time)
		{
			_timeCapturePoints = time + _deltaTimeCapturePoints;
			TacticalPoint[] array = tacticalPoints;
			foreach (TacticalPoint tacticalPoint in array)
			{
				if (!tacticalPoint.IsBasePoint)
				{
					if (tacticalPoint.pointState == TacticalPointState.usec_captured)
					{
						usecWinCount++;
					}
					if (tacticalPoint.pointState == TacticalPointState.bear_captured)
					{
						bearWinCount++;
					}
				}
			}
		}
		if (!CVars.TCAutoBalance)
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
		foreach (ServerNetPlayer serverNetPlayer2 in serverNetPlayers)
		{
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

	private void AddExpForMatchEnd()
	{
		int num = 0;
		int num2 = 0;
		if (UsecWinCount < BearWinCount)
		{
			num = UsecWinCount / 6;
			num2 = BearWinCount / 2;
		}
		else if (UsecWinCount > BearWinCount)
		{
			num = UsecWinCount / 2;
			num2 = BearWinCount / 6;
		}
		else
		{
			num = UsecWinCount / 4;
			num2 = BearWinCount / 4;
		}
		foreach (ServerNetPlayer serverNetPlayer in serverNetPlayers)
		{
			if (serverNetPlayer.IsSpectactor)
			{
				continue;
			}
			if (serverNetPlayer.IsBear)
			{
				if (bearWinCount != 0 || usecWinCount != 0)
				{
					serverNetPlayer.Stats.IsWinner = ((bearWinCount >= usecWinCount) ? 1 : (-1));
				}
				serverNetPlayer.Exp(num2, 0f);
				serverNetPlayer.matchExpBonus = num2;
			}
			else
			{
				if (bearWinCount != 0 || usecWinCount != 0)
				{
					serverNetPlayer.Stats.IsWinner = ((bearWinCount <= usecWinCount) ? 1 : (-1));
				}
				serverNetPlayer.matchExpBonus = num;
				serverNetPlayer.Exp(num, 0f);
			}
		}
	}
}
