using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ClientMoveController")]
internal class ClientMoveController : BaseMoveController
{
	private const float horizontalAimingSpeed = 270f;

	private const float verticalAimingSpeed = 270f;

	private const float speedDelta = 0.5f;

	public CameraShaker shaker;

	public static float MouseSensitivityMult = 1f;

	private Transform armsRoot;

	private Transform camRoot;

	private Transform rotator;

	private Transform hands;

	private Bober bober = new Bober(1.6f);

	private float currentMouseSensitivity = 1f;

	private Vector2 prevDelta = Vector2.zero;

	private MoveState nowState = new MoveState();

	private float prevLateUpdateTime = -1f;

	private float mx;

	private float my;

	public float MouseSensitivity
	{
		get
		{
			return currentMouseSensitivity * MouseSensitivityMult;
		}
		set
		{
			currentMouseSensitivity = Main.Binds.sens * value;
			if (player.Ammo.weaponEquiped && player.Ammo.IsAim && player.Ammo.CurrentWeapon.Optic)
			{
				currentMouseSensitivity *= player.Ammo.CurrentWeapon.SensitivityMult;
			}
		}
	}

	public override Vector3 Position
	{
		get
		{
			return state.pos;
		}
		set
		{
			controllerTransform.position = value;
			state.pos = value;
		}
	}

	public override void OnPoolDespawn()
	{
		hands.localPosition = new Vector3(0f, CVars.pl_stand_height, 0f);
		shaker = null;
		armsRoot = null;
		camRoot = null;
		rotator = null;
		hands = null;
		bober = new Bober(1.6f);
		currentMouseSensitivity = 1f;
		prevDelta = Vector2.zero;
		state.Clear();
		nowState.Clear();
		prevLateUpdateTime = -1f;
		base.OnPoolDespawn();
	}

	public void TestJump(string parameters)
	{
		Audio.Play(Position, SingletoneForm<SoundFactory>.Instance.dieSounds[0], -1f, -1f);
	}

	public override void Init(BaseNetPlayer player, Vector3 position)
	{
		base.Init(player, position);
		hands = transform.FindChild("proxy/hands");
		armsRoot = transform.FindChild("proxy/hands/root/Arms_root");
		camRoot = transform.FindChild("proxy/hands/root/Camera_root");
		rotator = transform.FindChild("proxy/hands/root/Camera_root/Camera_root_Animated/rotator");
		root = transform.FindChild("proxy/hands/root").transform;
		root.localRotation = Quaternion.Euler(state.euler);
		shaker = GetComponent<CameraShaker>();
	}

	public override void Tick(float dt)
	{
		Vector3 pos = state.pos;
		base.Tick(dt);
		Vector3 v = (pos - state.pos) / dt;
		if (v.normalized != -Vector3.up)
		{
			bober.AdvanceStep(v, dt, state.isGrounded, player.Ammo.AimSpeed);
		}
	}

	public override void Recover(MoveState state)
	{
		base.Recover(state);
	}

	protected override void OnGrounded(Vector3 speed, float dt)
	{
		if (state.isGrounded)
		{
			if (state.hiPos - state.pos.y > 0.5f)
			{
				PlayStep();
				CW.Port.Invokes.Invoke(this, "PlayStep", 0.1f);
			}
			if (state.hiPos - state.pos.y > 3f)
			{
				Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.fallPain[0], forcePlay: false, 10f, 150f);
				shaker.InitShake(state.pos + new Vector3(0f, 1f - state.hiPos / 8f, 0f) * 8f);
				if (player.Ammo.IsAim)
				{
					(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.fall_isAim);
				}
				else
				{
					(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.fall);
				}
			}
		}
		base.OnGrounded(speed, dt);
	}

	protected override void OnStand()
	{
		base.OnStand();
		if (player.Ammo.IsAim)
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.stand_isAim);
		}
		else
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.stand);
		}
		hands.localPosition = new Vector3(0f, CVars.pl_stand_height, 0f);
		Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.CrouchSound[1], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
	}

	protected override void OnJumpUp()
	{
		if (player.Ammo.IsAim)
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.jump_isAim);
		}
		else
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.jump);
		}
		base.OnJumpUp();
	}

	protected override void OnSeat()
	{
		base.OnSeat();
		if (player.Ammo.IsAim)
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.sit_isAim);
		}
		else
		{
			(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.sit);
		}
		hands.localPosition = new Vector3(0f, CVars.pl_seat_height, 0f);
		Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.CrouchSound[0], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
	}

	protected override void PostVelocity(ref Vector3 speed)
	{
		base.PostVelocity(ref speed);
		ClientNetPlayer clientNetPlayer = player as ClientNetPlayer;
		if (clientNetPlayer.Prediction.Instantly)
		{
			controllerTransform.position = clientNetPlayer.Prediction.Target;
		}
		speed += clientNetPlayer.Prediction.SmoothDir(state);
	}

	protected override void StepSound(RaycastHit hit)
	{
		string text = hit.collider.material.name;
		List<SurfaceDescription> surfaces = SingletoneForm<DecalFactory>.Instance.surfaces;
		int count = surfaces.Count;
		for (int i = 0; i < count; i++)
		{
			if (text.Contains(surfaces[i].type.ToString()))
			{
				List<AudioClip> walkSounds = surfaces[i].walkSounds;
				Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), walkSounds[FastRndom.Int(walkSounds.Count - 1)], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
			}
		}
	}

	private void Update()
	{
		mx += CW.Port.GameInput.GetAxis("Mouse X");
		my += CW.Port.GameInput.GetAxis("Mouse Y");
	}

	public override void CallLateUpdate()
	{
		if (Forms.keyboardLock || !Forms.mouseLock)
		{
			mx = 0f;
			my = 0f;
			prevDelta = Vector2.zero;
		}
		if (Main.Binds.invertMouse)
		{
			my = 0f - my;
		}
		Vector2 vector = new Vector2(mx, my);
		mx = 0f;
		my = 0f;
		proxy.position = state.pos;
		state.euler.y += MouseSensitivity * vector.x * 270f * 0.02f;
		state.euler.x -= MouseSensitivity * vector.y * 270f * 0.02f;
		if (state.euler.x < 180f)
		{
			state.euler.x = 180f;
		}
		if (state.euler.x > 360f)
		{
			state.euler.x = 360f;
		}
		if (root.eulerAngles.y != state.euler.y)
		{
			root.rotation = Quaternion.Euler(270f, state.euler.y, 0f);
		}
		if (camRoot.eulerAngles != state.euler)
		{
			camRoot.rotation = Quaternion.Euler(state.euler);
		}
		prevDelta += (vector - prevDelta) * 0.5f * CW.Port.GameTime.deltaTime * 10f;
		prevDelta.x = Godot.Mathf.Clamp(prevDelta.x, -1f, 1f);
		prevDelta.y = Godot.Mathf.Clamp(prevDelta.y, -1f, 1f);
		float num = 2f;
		num = ((!(MouseSensitivity >= 0.4f)) ? (MouseSensitivity / 0.2f) : 2f);
		bober.Update(player.Ammo.AimSpeed * num);
		camRoot.localPosition = bober.Position1(player.Ammo.AimSpeed);
		armsRoot.localPosition = bober.Position2(player.Ammo.AimSpeed);
		armsRoot.RotateAround(rotator.position, rotator.up, prevDelta.x * 2.5f * player.Ammo.AimSpeed * num);
		armsRoot.RotateAround(rotator.position, rotator.right, (0f - prevDelta.y) * 1.8f * player.Ammo.AimSpeed * num);
		if (player.Ammo.IsAim)
		{
			if (BIT.AND((int)player.playerInfo.buffs, 1048576) && (bool)Peer.ClientGame.LocalPlayer.Ammo.cPrimary)
			{
				armsRoot.localRotation = Quaternion.Euler(state.euler.x + shaker.JumpEuler + Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup)) / 3f, Godot.Mathf.Cos((CW.Port.GameTime.realtimeSinceStartup)), 0f) * bober.rotation;
			}
			else
			{
				armsRoot.localRotation = Quaternion.Euler(state.euler.x + shaker.JumpEuler, 0f, 0f) * bober.rotation;
			}
			armsRoot.RotateAround(rotator.position, rotator.up, prevDelta.x * 3.5f * player.Ammo.AimSpeed * num);
			armsRoot.RotateAround(rotator.position, rotator.right, (0f - prevDelta.y) * 2.2f * player.Ammo.AimSpeed * num);
		}
		else if (!player.Ammo.IsAim)
		{
			if (BIT.AND((int)player.playerInfo.buffs, 1048576) && (bool)Peer.ClientGame.LocalPlayer.Ammo.cPrimary)
			{
				armsRoot.localRotation = Quaternion.Euler(state.euler.x + shaker.JumpEuler + Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup) * 3f), Godot.Mathf.Cos((CW.Port.GameTime.realtimeSinceStartup) * 2f), 0f) * bober.rotation;
			}
			else
			{
				armsRoot.localRotation = Quaternion.Euler(state.euler.x + shaker.JumpEuler + Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup) * 3f) / 4f, Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup) * 2f) / 2f, 0f) * bober.rotation;
			}
		}
		shaker.CustomUpdate();
		camRoot.localPosition += shaker.pos;
		armsRoot.localPosition += shaker.pos * 0.9f;
		if (bober.NextStep())
		{
			PlayStep();
		}
	}
}
