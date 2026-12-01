using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/EntityMoveController")]
internal class EntityMoveController : BaseMoveController
{
	public Transform Neck;

	private Bober bober = new Bober(1.2f);

	private float _stepCounter;

	private float _stepDistance = 1.2f;

	private bool playOnce;

	private Transform spine1;

	private float _lastBlinkTime = -5f;

	[SerializeField]
	public float forTime = 0.1f;

	private float _lastTime;

	private float _timeBetweenPackets = 0.2f;

	private Vector3 _lastPosition = default;

	private Quaternion _lastRotation = default;

	private Quaternion _newRotation = default;

	private EntityNetPlayer playerEntity => player as EntityNetPlayer;

	public override Vector3 Position
	{
		get
		{
			return base.Position;
		}
		set
		{
			playerEntity.PlayerTransform.position = value;
		}
	}

	public override bool isMoving => (prevPosition - Position).magnitude > 0.2f;

	public override bool IsGrounded => state.isGrounded;

	public override void OnPoolDespawn()
	{
		Neck = null;
		bober = new Bober(1.2f);
		base.OnPoolDespawn();
	}

	public override void Init(BaseNetPlayer player, Vector3 position)
	{
		_lastTime = 0f;
		_timeBetweenPackets = 0.2f;
		base.player = player;
		Position = position;
		_lastPosition = position;
		spine = Utility.FindHierarchy(transform, "NPC_Spine1");
		spine1 = spine.transform;
		root = transform.FindChild("proxy/head");
		root.localRotation = Quaternion.Euler(state.euler);
		rootCamera = root.FindChild("camera");
		Neck = Utility.FindHierarchy(spine, "NPC_Neck").transform;
	}

	public override void Tick(float dt)
	{
		root.rotation = Quaternion.Euler(270f, state.euler.y, 0f);
		rootCamera.rotation = Quaternion.Euler(state.euler.x + 90f, state.euler.y, state.euler.z);
	}

	protected override void OnStand()
	{
		root.localPosition = new Vector3(0f, CVars.pl_stand_height, 0f);
	}

	protected override void OnSeat()
	{
		CW.Port.Log.Info("and now?");
		root.localPosition = new Vector3(0f, CVars.pl_seat_height, 0f);
	}

	protected override void SitCheck(CWInput UInput, float dt)
	{
		if (state.isSeat)
		{
			if (!sit)
			{
				sit = true;
				OnSeat();
			}
		}
		else if (sit)
		{
			sit = false;
			OnStand();
		}
	}

	protected override void StepSound(RaycastHit hit)
	{
		if (EntityNetPlayer.IsClientPlayer(playerEntity.ID))
		{
			return;
		}
		string text = hit.collider.material.name;
		List<SurfaceDescription> surfaces = SingletoneForm<DecalFactory>.Instance.surfaces;
		int count = surfaces.Count;
		for (int i = 0; i < count; i++)
		{
			if (text.Contains(surfaces[i].type.ToString()))
			{
				List<AudioClip> walkSounds = surfaces[i].walkSounds;
				Audio.Play(GetComponent<PoolItem>(), walkSounds[FastRndom.Int(walkSounds.Count - 1)], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
			}
		}
	}

	public override void CallLateUpdate()
	{
		EntityNetPlayer entityNetPlayer = player as EntityNetPlayer;
		if (!entityNetPlayer || entityNetPlayer.lastPacket.moveState.pos == Vector3.zero)
		{
			return;
		}
		float num = CW.Port.GameTime.time - _timeBetweenPackets;
		float num2 = 1f - (entityNetPlayer.lastPacket.Time - num) / _timeBetweenPackets + 0.1f;
		prevPosition = entityNetPlayer.PlayerTransform.position;
		if (Math.Abs(_lastTime - entityNetPlayer.lastPacket.Time) > float.Epsilon)
		{
			float num3 = entityNetPlayer.lastPacket.Time - _lastTime;
			if (EntityNetPlayer.IsClientPlayer(entityNetPlayer.ID) || (num3 > 0.01f && num3 < 1f))
			{
				_timeBetweenPackets = Mathf.Lerp(_timeBetweenPackets, num3, 0.1f);
			}
			_lastTime = entityNetPlayer.lastPacket.Time;
			_lastPosition = entityNetPlayer.PlayerTransform.position;
			Vector3 euler = entityNetPlayer.lastPacket.moveState.euler;
			euler.x = 0f;
			_lastRotation = entityNetPlayer.PlayerTransform.rotation;
			_newRotation = Quaternion.Euler(euler);
		}
		if (float.IsNaN(num2))
		{
			num2 = 1f;
		}
		if (num2 > 1f)
		{
			num2 = 1f;
		}
		if (num2 < 0f)
		{
			num2 = 0f;
		}
		Vector3 position = _lastPosition + (entityNetPlayer.lastPacket.moveState.pos - _lastPosition) * num2;
		entityNetPlayer.PlayerTransform.position = position;
		entityNetPlayer.PlayerTransform.rotation = Quaternion.Lerp(_lastRotation, _newRotation, num2);
		state = entityNetPlayer.lastPacket.moveState;
		if (player != null && !BIT.AND((int)player.playerInfo.buffs, 1024) && _lastBlinkTime < CW.Port.GameTime.time)
		{
			_lastBlinkTime = CW.Port.GameTime.time + 0.5f;
			BaseAmmunitions ammo = player.Ammo;
			if (!entityNetPlayer.isPlayer && !player.hasAntiFlareLens && ammo != null && ammo.CurrentWeapon != null && player.AimWithOptic && Main.IsAlive && Main.UserInfo.skillUnlocked(Skills.att3))
			{
				ClientNetPlayer localPlayer = Peer.ClientGame.LocalPlayer;
				Transform transform = player.MainCamera.transform;
				Vector3 position2 = transform.position;
				float num4 = Utility.DistancePointLine(localPlayer.Position, position2, position2 + transform.forward * 10000f);
				float magnitude = (localPlayer.Position - position2).magnitude;
				float num5 = num4 / magnitude;
				if (num5 < 0.175f && !Physics.Linecast(position2, localPlayer.Position, PhysicsUtility.level_layers) && !localPlayer.AimWithOptic)
				{
					EventFactory.Call("AddHotspot", new object[2] { player.ID, num4 });
				}
			}
		}
		if (playerEntity.isPlayer || !playerEntity.IsAlive || EntityNetPlayer.IsClientPlayer(entityNetPlayer.ID))
		{
			return;
		}
		if (entityNetPlayer.Controller.state.isGrounded)
		{
			_stepCounter += (Position - prevPosition).sqrMagnitude;
			if (_stepCounter > _stepDistance * 2f)
			{
				PlayStep();
				_stepCounter = 0f;
			}
		}
		if (entityNetPlayer.Controller.state.isSeat && !playOnce)
		{
			playOnce = true;
			Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.CrouchSound[0], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
		}
		if (!entityNetPlayer.Controller.state.isSeat && playOnce)
		{
			playOnce = false;
			Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.CrouchSound[1], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
		}
	}
}
