using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseMoveController")]
internal class BaseMoveController : PoolableBehaviour, cwNetworkSerializable
{
	private const float JumpCoolDown = 1f;

	public MoveState state = new MoveState();

	public float seatBonusMult = 1f;

	protected bool sit;

	protected BaseNetPlayer player;

	public Transform spine;

	public Transform proxy;

	public Transform root;

	public Transform rootCamera;

	protected CharacterController controller;

	protected Transform controllerTransform;

	private RaycastHit hitInfo = default;

	protected Vector3 prevPosition = CVars.h_v3infinity;

	private float _timeSinceLastJump;

	public virtual Vector3 Position
	{
		get
		{
			return state.pos;
		}
		set
		{
			controllerTransform.position = value;
			// Unity moves the CharacterController with its transform; the port's PhysicsBridge.SyncAll skips controllers, so
			// without this the body (collider.bounds, other players' rays) stayed at its old spot until the next Move
			if (controller != null) CW.Port.PhysicsBridge.SyncTransform(controller);
			state.pos = value;
			proxy.position = state.pos;
		}
	}

	public bool isSeat => state.isSeat;

	public bool isWalk => state.isWalk;

	public virtual bool isMoving
	{
		get
		{
			Vector3 vector = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
			return vector.magnitude > 0.2f;
		}
	}

	public virtual bool IsGrounded => controller.isGrounded || (controller.collisionFlags & CollisionFlags.Below) != 0;

	public virtual float Velocity => (prevPosition - Position).magnitude / CW.Port.GameTime.deltaTime;

	public virtual float SpeedMult
	{
		get
		{
			Vector3 vector = state.moveDir * CVars.g_runSpeed * state.speedReducer * player.boots * state.jumpReducer;
			if (state.isSeat)
			{
				vector *= CVars.g_seatMult * 1.9f * seatBonusMult;
			}
			else if (state.isWalk)
			{
				vector *= CVars.g_walkMult * 2.5f;
			}
			else
			{
				vector *= 1.4f;
			}
			return vector.magnitude / CVars.g_runSpeed;
		}
	}

	public Vector3 DownCap => controllerTransform.position - Vector3.up * (CVars.px_capsuleheight / 2f - CVars.px_capsuleradius);

	public Vector3 UpCap => controllerTransform.position + Vector3.up * (CVars.px_capsuleheight / 2f - CVars.px_capsuleradius);

	public override void OnPoolDespawn()
	{
		state.Clear();
		seatBonusMult = 1f;
		player = null;
		spine = null;
		proxy = null;
		root = null;
		rootCamera = null;
		if ((bool)controller)
		{
			controller.enabled = false;
		}
		prevPosition = CVars.h_v3infinity;
		base.OnPoolDespawn();
	}

	public void Serialize(eNetworkStream stream)
	{
		state.Serialize(stream);
	}

	public void Deserialize(eNetworkStream stream)
	{
		state.Deserialize(stream);
	}

	protected virtual void SitCheck(CWInput UInput, float dt)
	{
		if (Main.UserInfo.settings.binds.holdSit)
		{
			HoldSitCHeck(UInput, dt);
		}
		else
		{
			PressSitCheck(UInput, dt);
		}
	}

	private void PressSitCheck(CWInput UInput, float dt)
	{
		if (UInput.GetKeyDown(UKeyCode.sit) && hitInfo.distance < 1.2f && state.sitTime <= 0f)
		{
			if (!state.isSeat)
			{
				state.isSeat = true;
				OnSeat();
			}
			else
			{
				state.isSeat = false;
				OnStand();
			}
			state.sitTime = 0.2f;
		}
		else
		{
			state.sitTime -= dt;
		}
	}

	private void HoldSitCHeck(CWInput UInput, float dt)
	{
		if (hitInfo.distance < 1.2f && state.sitTime <= 0f)
		{
			if (!state.isSeat && UInput.GetKey(UKeyCode.sit))
			{
				state.isSeat = true;
				OnSeat();
			}
			else if (state.isSeat && !UInput.GetKey(UKeyCode.sit))
			{
				state.isSeat = false;
				OnStand();
			}
			state.sitTime = 0.2f;
		}
		else
		{
			state.sitTime -= dt;
		}
	}

	protected void Move(CWInput UInput, float dt)
	{
		float num = 0f;
		float num2 = 0f;
		bool flag = RayCastGroundCheck();
		if (IsGrounded || CVars.FlyControl || flag)
		{
			if (UInput.GetKey(UKeyCode.up))
			{
				num++;
			}
			if (UInput.GetKey(UKeyCode.down))
			{
				num--;
			}
			if (UInput.GetKey(UKeyCode.right))
			{
				num2++;
			}
			if (UInput.GetKey(UKeyCode.left))
			{
				num2--;
			}
		}
		Vector2 vector = new Vector2(num2, num);
		vector.Normalize();
		Quaternion quaternion = Quaternion.Euler(270f, state.euler.y, 0f);
		Vector3 vector2 = quaternion * new Vector3(0f - vector.x, 0f - vector.y, 0f);   // REWRITE 4.1b-2: strafe is Unity local +x = Godot -x
		SitCheck(UInput, dt);
		if (Main.UserInfo.settings.binds.holdWalk)
		{
			state.isWalk = UInput.GetKey(UKeyCode.walk);
		}
		else if (UInput.GetKeyDown(UKeyCode.walk))
		{
			state.isWalk = !state.isWalk;
		}
		if (IsGrounded)
		{
			state.velocity.y = 0f;
		}
		bool flag2 = (state.isGrounded || IsGrounded || flag) && !state.isSeat;
		if (UInput.GetKeyDown(UKeyCode.jump) && flag2)
		{
			state.moveDir = vector2;
			if (IsGrounded)
			{
				OnJumpUp();
				state.jumpState = JumpState._Jump_Up;
			}
			state.velocity.y = Utility.CalculateJumpVerticalSpeed();
			state.velocity.y *= player.frog;
			_timeSinceLastJump = CW.Port.GameTime.fixedTime;
		}
		if (state.isGrounded)
		{
			state.moveDir = vector2;
		}
		else
		{
			state.moveDir += vector2 * 0.01f;
		}
		PrepareVelocity();
		Vector3 speed = state.moveDir * CVars.g_runSpeed * state.speedReducer * player.boots * state.jumpReducer;
		if (state.isSeat)
		{
			speed *= CVars.g_seatMult * seatBonusMult;
		}
		else if (state.isWalk)
		{
			speed *= CVars.g_walkMult;
		}
		else if (num < 0f || (num == 0f && (num2 > 0f || num2 < 0f)))
		{
			speed *= 0.85f;
		}
		if ((BIT.AND((int)player.playerInfo.buffs, 524288) || BIT.AND((int)player.playerInfo.buffs, 2097152)) && Peer.Info.Hardcore)
		{
			speed *= CVars.g_walkMult / 2f;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 32768))
		{
			speed *= CVars.g_walkMult * 0.7f;
		}
		PostVelocity(ref speed);
		if (state.velocity.y < -10f)
		{
			state.velocity.y = -10f;
		}
		state.velocity.y -= 9.81f * dt;
		speed.y = state.velocity.y;
		bool flag3 = false;
		Collider[] array = Physics.OverlapSphere(DownCap, CVars.px_capsuleradius, 1 << LayerMask.NameToLayer("triggers"));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].transform.name == "wind")
			{
				flag3 = true;
				state.wind += array[i].transform.forward * dt * CVars.px_windpower;
			}
		}
		state.wind *= 0.95f;
		if (flag3)
		{
			state.wind.y = 0f;
			speed += state.wind;
		}
		else if (state.wind.magnitude < dt)
		{
			state.wind = Vector3.zero;
		}
		CW.Port.PhysicsBridge.s_SweepLog = CW.Dev.Oracle.Clock && player?.playerInfo != null && System.Environment.GetEnvironmentVariable("CW_ORACLE_SWEEPPID") == player.playerInfo.playerID.ToString();   // TEMP-CMDLOG
		if (CW.Port.PhysicsBridge.s_SweepLog) CW.Port.Log.Info($"[sweep] move {CW.Port.GameTime.fixedTime:R} from {controllerTransform.position.x:R} {controllerTransform.position.y:R} {controllerTransform.position.z:R}");   // TEMP-CMDLOG
		controller.Move(speed * dt);
		CW.Port.PhysicsBridge.s_SweepLog = false;   // TEMP-CMDLOG
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") CW.Port.Log.Info($"[move] {CW.Port.GameTime.fixedTime:R} in {UInput.GetHashCode()}/{player.UInput.GetHashCode()} up {UInput.GetKey(UKeyCode.up)} left {UInput.GetKey(UKeyCode.left)} {player.GetType().Name} {player.name} keys {num:R} {num2:R} grounded {IsGrounded} moveDir {state.moveDir.x:R} {state.moveDir.y:R} {state.moveDir.z:R} motion {(speed * dt).x:R} {(speed * dt).y:R} {(speed * dt).z:R} pos {controllerTransform.position.x:R} {controllerTransform.position.y:R} {controllerTransform.position.z:R}");   // TEMP-CMDLOG
		state.pos = controllerTransform.position;
		state.isGrounded = IsGrounded;
		state.isFly = !IsGrounded;
		prevPosition = state.pos;
		proxy.position = state.pos;
		OnGrounded(speed, dt);
	}

	public virtual void Init(BaseNetPlayer player, Vector3 position)
	{
		this.player = player;
		proxy = transform.FindChild("proxy");
		controller = transform.GetComponent<CharacterController>();
		if (controller == null)
		{
			controller = transform.gameObject.AddComponent<CharacterController>();
			controller.slopeLimit = 50f;
			controller.stepOffset = 0.35f;
			controller.radius = 0.4f;
			controller.height = 1.74f;
		}
		controller.gameObject.layer = gameObject.layer;
		controller.enabled = true;
		controllerTransform = controller.transform;
		Position = position;
	}

	private bool RayCastGroundCheck()
	{
		Bounds bounds = collider.bounds;
		Vector3 origin = bounds.center - new Vector3(0f, bounds.extents.y, 0f);
		bool hitAny = Physics.Raycast(origin, new Vector3(0f, -1f, 0f), out var raycastHit, float.PositiveInfinity);
		if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") CW.Port.Log.Info($"[ground] {CW.Port.GameTime.fixedTime:R} origin {origin.x:R} {origin.y:R} {origin.z:R} hit {hitAny} dist {(hitAny ? raycastHit.distance : -1f):R} point {(hitAny ? raycastHit.point.y : 0f):R} col {(hitAny && raycastHit.collider != null ? raycastHit.collider.name : "-")}");   // TEMP-CMDLOG
		if (hitAny)
		{
			bool flag = CW.Port.GameTime.fixedTime - _timeSinceLastJump >= 1f;
			return (double)raycastHit.distance <= 0.5 && flag;
		}
		return false;
	}

	public virtual void Tick(float dt)
	{
		Move(player.UInput, dt);
	}

	public virtual void Recover(MoveState state)
	{
		state.Clone(state);
	}

	protected virtual void OnGrounded(Vector3 speed, float dt)
	{
		if (state.isGrounded)
		{
			state.velocity.y = 0f;
			if (state.jumpState != JumpState.None)
			{
				state.jumpReducer *= 0.25f;
			}
			state.jumpState = JumpState.None;
		}
		if (state.jumpState == JumpState.None)
		{
			state.jumpReducer = Mathf.Min(state.jumpReducer + dt / 1f, 1f);
		}
		if (state.hiPos == float.NaN)
		{
			state.hiPos = state.pos.y;
		}
		if (!state.isGrounded)
		{
			if (state.hiPos < state.pos.y)
			{
				state.hiPos = state.pos.y;
			}
		}
		else
		{
			state.hiPos = state.pos.y;
		}
	}

	protected virtual void OnStand()
	{
	}

	protected virtual void OnSeat()
	{
	}

	protected virtual void OnJumpUp()
	{
	}

	protected virtual void PrepareVelocity()
	{
		state.speedReducer = player.Ammo.SpeedReducer;
		if (CW.CWBoot.DebugMode && state.speedReducer != _dbgSpd)   // port debug: what makes up the speed reducer
		{
			_dbgSpd = state.speedReducer;
			var w = player.Ammo.CurrentWeapon;
			CW.Port.Log.Info($"[speed] {name} {GetType().Name} speedReducer={state.speedReducer:R} weapon={(w == null ? "none" : w.name)} nature={(w == null ? "" : w.weaponNature.ToString())} baseProc={(w == null ? 0 : w.BaseMobilityProc):R} modProc={(w == null ? 0 : w.ModMobilityProcBonus):R} skillProc={(w == null ? 0 : w.SkillMobilityProcBonus):R} hardcore={Peer.HardcoreMode} aimSynch={player.AimSynchFromServer} equiped={player.Ammo.state.equiped}");
		}
	}
	private float _dbgSpd = -1f;

	protected virtual void PostVelocity(ref Vector3 speed)
	{
	}

	protected virtual void StepSound(RaycastHit hit)
	{
	}

	[Obfuscation(Exclude = true)]
	protected void PlayStep()
	{
		if (player.playerInfo.skillUnlocked(Skills.silwalk) || BIT.AND((int)player.playerInfo.buffs, 536870912) || state.jumpState == JumpState._Jump_Up || state.jumpState == JumpState._Jump_Fly || CW.Port.Invokes.IsInvoking(this, "PlayStep"))
		{
			return;
		}
		CW.Port.Invokes.CancelInvoke(this);
		// HOTSPOTS S08: the server's StepSound is empty (ServerMoveController does not override it): no ground cast for it
		if (!state.isSeat && !state.isWalk && !(this is ServerMoveController))
		{
			Ray ray = new Ray(state.pos, -Vector3.up);
			RaycastHit[] array = Physics.RaycastAll(ray, 10f, PhysicsUtility.level_layers);
			if (array.Length != 0)
			{
				Array.Sort(array, new RaycastSorter());
				StepSound(array[0]);
			}
		}
	}

	public virtual void CallLateUpdate()
	{
	}
}
