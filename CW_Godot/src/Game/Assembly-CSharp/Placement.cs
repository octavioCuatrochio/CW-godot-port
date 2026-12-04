using System.Collections;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/Placement")]
public class Placement : PoolableBehaviour
{
	public PlacementType PointType;

	[HideInInspector]
	public float plaecementProgress;

	[HideInInspector]
	public PlacementState state = PlacementState.preparing;

	private BaseRpcNetPlayer _player;

	private ServerEntity _beacon;

	private eTimer _placmentSpamTimer = new eTimer();

	private float _endTime = -1f;

	public int ElapsedTime
	{
		get
		{
			return (int)Mathf.Max(_endTime - (CW.Port.GameTime.realtimeSinceStartup), 0f);
		}
		set
		{
			_endTime = (CW.Port.GameTime.realtimeSinceStartup) + (float)value;
		}
	}

	public int PlayerID
	{
		get
		{
			if (_player == null)
			{
				return IDUtil.NoID;
			}
			if (state == PlacementState.bombed)
			{
				return IDUtil.NoID2;
			}
			return _player.ID;
		}
		set
		{
			if (value == (int)Peer.ClientGame.LocalPlayer.ID)
			{
				_player = Peer.ClientGame.LocalPlayer;
			}
			else
			{
				_player = null;
			}
		}
	}

	public bool IsPlacing => state == PlacementState.placing;

	public bool IsDeplacing => state == PlacementState.deplacing;

	public bool IsReadyOrPlacing => state == PlacementState.ready || state == PlacementState.placing;

	public bool IsWaitingOrDeplacing => state == PlacementState.waiting_bomber || state == PlacementState.deplacing;

	internal ServerEntity Beacon => _beacon;

	public override void OnPoolDespawn()
	{
		_player = null;
		_endTime = -1f;
		plaecementProgress = 0f;
		state = PlacementState.preparing;
		if ((bool)_beacon)
		{
			SingletoneForm<PoolManager>.Instance[_beacon.name].Despawn(_beacon.GetComponent<PoolItem>());
			_beacon = null;
		}
		_placmentSpamTimer = new eTimer();
		collider.enabled = false;
		base.OnPoolDespawn();
	}

	internal void StartBeacon(ServerNetPlayer user, bool difuse)
	{
		if (difuse)
		{
			if (state != PlacementState.waiting_bomber)
			{
				return;
			}
			state = PlacementState.deplacing;
		}
		else
		{
			if (state != PlacementState.ready)
			{
				return;
			}
			state = PlacementState.placing;
			plaecementProgress = 0f;
		}
		_player = user;
	}

	internal void StopBeacon(ServerNetPlayer user, bool difuse)
	{
		if (_player != user)
		{
			return;
		}
		if (difuse)
		{
			if (state == PlacementState.deplacing)
			{
				state = PlacementState.waiting_bomber;
				plaecementProgress = 1f;
			}
		}
		else if (state == PlacementState.placing)
		{
			state = PlacementState.ready;
			plaecementProgress = 0f;
		}
	}

	internal void Advance(ServerNetPlayer user, bool difuse)
	{
		if (difuse)
		{
			if (!(_player != user) && state == PlacementState.deplacing)
			{
				plaecementProgress -= CVars.g_one_div_tickrate / Main.GameModeInfo.beaconDePlacing * _player.difuseMult;
				plaecementProgress = Mathf.Clamp01(plaecementProgress);
				if (plaecementProgress == 0f && (bool)_beacon)
				{
					DiffuseBeacon();
				}
			}
		}
		else if (state == PlacementState.placing && !(_player != user))
		{
			if (_placmentSpamTimer.Elapsed > 5f)
			{
				_placmentSpamTimer.Stop();
			}
			if (plaecementProgress == 0f && _placmentSpamTimer.Elapsed == 0f)
			{
				Peer.ServerGame.Radio(RadioEnum.beacon_placing, Main.GameModeInfo.isBearPlacement);
				_placmentSpamTimer.Start();
			}
			plaecementProgress += CVars.g_one_div_tickrate / Main.GameModeInfo.beaconPlacing * _player.plantMult;
			plaecementProgress = Mathf.Clamp01(plaecementProgress);
			if (plaecementProgress == 1f && !_beacon)
			{
				PlaceBeacon();
			}
		}
	}

	private void PlaceBeacon()
	{
		Peer.ServerGame.EventMessage(_player.Nick, ChatInfo.gameflow_message, Language.PlayerPlacedMarker);
		Peer.ServerGame.Radio(RadioEnum.beacon_deployed);
		state = PlacementState.waiting_bomber;
		_endTime = (CW.Port.GameTime.realtimeSinceStartup);
		collider.enabled = false;
		_beacon = SingletoneForm<PoolManager>.Instance["server_beacon"].Spawn().GetComponent<ServerEntity>();
		_beacon.transform.parent = Peer.ServerGame.transform;
		_beacon.state.type = EntityType.beacon;
		_beacon.transform.FindChild("diffuse").GetComponent<Collider>().isTrigger = true;
		_beacon.transform.position = _player.Position + Vector3.up * 0.3f + _player.Controller.rootCamera.forward * 0.5f;
		_beacon.rigidbody.velocity = Vector3.zero;
		_beacon.rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
		_beacon.state.ID = Peer.ServerGame.NextEntityID;
		_beacon.Init();
		Peer.ServerGame.AddEntity(_beacon);
		ServerNetPlayer serverNetPlayer = _player as ServerNetPlayer;
		if (serverNetPlayer != null)
		{
			serverNetPlayer.Exp(Globals.I.BeaconExp, 0f);
		}
		CW.Port.Routine.Start(this, Launch());
	}

	private void DiffuseBeacon()
	{
		Peer.ServerGame.EventMessage(_player.Nick, ChatInfo.gameflow_message, Language.PlayerDifuseMarker);
		ServerNetPlayer serverNetPlayer = _player as ServerNetPlayer;
		if (serverNetPlayer != null)
		{
			if (ElapsedTime <= 5)
			{
				serverNetPlayer.Exp(Globals.I.BeaconExp * 1.5f * 2f, 0f);
			}
			else
			{
				serverNetPlayer.Exp(Globals.I.BeaconExp * 1.5f, 0f);
			}
			ContractsEngine.DisarmExplode(serverNetPlayer, (Maps)Main.HostInfo.MapIndex, BeaconAction.disarm);
		}
		CW.Port.Routine.StopAll(this);
		Disable();
		Peer.ServerGame.Radio(RadioEnum.beacon_difuse);
		Peer.ServerGame.Radio(RadioEnum.beacon_failed_bomber, Main.GameModeInfo.isBearPlacement);
		Peer.ServerGame.RoundPreEnd();
		Peer.ServerGame.BearWins(!Main.GameModeInfo.isBearPlacement);
		_player = null;
	}

	private async CW.Port.Routine Launch()
	{
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(30f));
		_endTime = (CW.Port.GameTime.realtimeSinceStartup) + Main.GameModeInfo.beaconTimer;
		Peer.ServerGame.Radio(RadioEnum.beacon_placing2_bomber, Main.GameModeInfo.isBearPlacement);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(7f));
		Peer.ServerGame.Radio(RadioEnum.beacon_placing3, Main.GameModeInfo.isBearPlacement);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(5f));
		Peer.ServerGame.Radio(RadioEnum.beacon_succeed_bomber, Main.GameModeInfo.isBearPlacement);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(6f));
		Peer.ServerGame.Radio(RadioEnum.beacon_danger, Main.GameModeInfo.isBearPlacement);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(12f));
		ServerNetPlayer p = _player as ServerNetPlayer;
		if (p != null)
		{
			p.Exp(20f, 0f);
			ContractsEngine.DisarmExplode(p, (Maps)Main.HostInfo.MapIndex, BeaconAction.explode);
		}
		Disable();
		Peer.ServerGame.TacticalExplosion(transform.position);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(3f));
		Peer.ServerGame.Radio(RadioEnum.beacon_succeed2, Main.GameModeInfo.isBearPlacement);
		Peer.ServerGame.RoundPreEnd();
		Peer.ServerGame.BearWins(Main.GameModeInfo.isBearPlacement);
		Clear();
	}

	public void Disable()
	{
		plaecementProgress = 0f;
		if ((bool)_beacon)
		{
			Peer.ServerGame.RemoveEntity(_beacon.GetComponent<ServerEntity>());
			_beacon = null;
		}
		collider.enabled = false;
		_player = null;
	}

	public void Clear()
	{
		state = PlacementState.none;
		CW.Port.Routine.StopAll(this);
		Disable();
	}

	public void Enable()
	{
		Clear();
		collider.enabled = true;
		state = PlacementState.preparing;
	}

}
