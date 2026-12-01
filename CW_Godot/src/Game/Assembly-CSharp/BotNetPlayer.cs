using System.Collections;
using System.Linq;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BotNetPlayer")]
internal class BotNetPlayer : ClientNetPlayer
{
	private PlayerCmd cmd = new PlayerCmd();

	public bool Walking;

	public bool Fireing;

	public bool UsePlayerCmd = true;

	private int _layerMask;

	private float _changeWayTimer;

	private float _changeWayDelay = 2.5f;

	private int _wayButton;

	[SerializeField]
	public bool autoBallanceTest;

	private bool _isTeamChoosen;

	protected override void Recieve(eNetworkStream stream)
	{
		if (stream.isFullUpdate)
		{
			FullUpdateRequestFinished();
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void ChooseTeamFromServer(int type)
	{
		playerInfo.playerType = (PlayerType)type;
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void SpawnFromServer(int playerType, Vector3 pos, Vector3 euler, int secondaryIndex, int primaryIndex, bool secondaryMod, bool primaryMod, float secondary_repair_info, float primary_repair_info, string secondaryMods, string primaryMods, int weaponKit)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void ChatFromServer(int playerID, string nick, int infoInt, string msg)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void QuitFromServer()
	{
		GetComponent<PoolItem>().AutoDespawn(0.1f);
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void PlayHit(int playerID, int targetID, float health, float armor, float power)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void KillFromServer(string boneToBeWild, Vector3 bonePower)
	{
		KillPlayer();
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void RaiseWtaskFromServer(int index, int count, bool farmDetected)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void RaiseAchievementFromServer(int index, int count, bool farmDetected)
	{
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void ArmStreakFromServer(int armStreakFrom)
	{
		if (Main.IsGameLoaded)
		{
			if (armStreakFrom == 0)
			{
				playerInfo.hasMortar = true;
			}
			if (armStreakFrom == 1)
			{
				playerInfo.hasSonar = true;
			}
			if (armStreakFrom == 2)
			{
				ammo.state.grenadeCount++;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void KillInfoFromServer(int killerId, int method, bool headShot, int killedId, string boneToBeWild, Vector3 boneForce, int weaponKills = 0)
	{
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void KillStreakFromServer(int killStreakFrom)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void ExpFromServer(float currentXP, float exp, float bonusExp)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void LevelUpFromServer(float currentXP, int SP, int deltaSP)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void AddAttackerFromServer(int id)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void GameEventMessageFromServer(string nick, int infoInt, string msg)
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void UpdateInfo()
	{
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void MatchStartFromServer()
	{
		playerInfo.hasMortar = false;
		playerInfo.hasSonar = false;
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void MatchEndFromServer(byte[] bytes)
	{
		KillPlayer();
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void RoundStartFromServer()
	{
		KillPlayer();
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void RoundEndFromServer()
	{
		KillPlayer();
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void BearWinsFromServer(bool bearWins)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void EnablePlacementFromServer(int placementIndex)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void DisablePlacementFromServer()
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void RadioFromServer(int radio)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void TacticalExplosionFromServer(Vector3 pos, int placementIndex)
	{
		if (Main.IsGameLoaded || (bool)Peer.ClientGame.Placement)
		{
			KillPlayer();
		}
	}

	[Obfuscation(Exclude = true)]
	[RPC]
	public override void ExplosionFromServer(Vector3 pos)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	[RPC]
	[Obfuscation(Exclude = true)]
	public override void MortarExplosionFromServer(string json)
	{
		if (Main.IsGameLoaded)
		{
		}
	}

	public void Update()
	{
		PlayerInput.Update();
	}

	public void LateUpdate()
	{
		foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
		{
			if ((int)allPlayer.ID != (int)ID)
			{
				continue;
			}
			playerInfo = allPlayer.playerInfo;
			break;
		}
		if (IsDeadOrSpectactor)
		{
			FinishedLoading();
			if (!autoBallanceTest && !_isTeamChoosen)
			{
				CW.Port.Routine.Start(this, ChooseTeam());
			}
			ChooseAmmunition();
			if (!Main.IsTacticalConquest)
			{
				Spawn();
			}
			else
			{
				TacticalPoint[] tacticalPoints = ((ClientTacticalConquestGame)Peer.ClientGame).TacticalPoints;
				if (tacticalPoints != null)
				{
					foreach (TacticalPoint item in tacticalPoints.Where((TacticalPoint point) => point.isEnemy(this) == 1))
					{
						Spawn(item.NumberOfPoint);
					}
				}
				else
				{
					Spawn(0);
				}
			}
			_changeWayTimer = 0f;
		}
		if (CVars.g_botmove && (bool)Peer.ClientGame)
		{
			cmd.buttons = 0;
			cmd.euler.x = 270f;
		}
		if ((bool)Peer.ClientGame)
		{
			if (UsePlayerCmd)
			{
				cmd.buttons = PlayerInput.Current.Save();
			}
			cmd.buttons = PlayerInput.Current.Save();
		}
		int count = UC.Count;
		for (int num = 0; num < count; num++)
		{
			cmd.number = ++CmdNumber;
			UC.AdvanceTick();
			UC.Push(cmd);
		}
	}

	private async CW.Port.Routine ChooseTeam()
	{
		ChooseTeam((PlayerType)CVars.g_botType);
		_isTeamChoosen = true;
		await CW.Port.Wait.Frame;
	}
}
