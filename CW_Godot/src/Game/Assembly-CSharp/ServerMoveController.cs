using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerMoveController")]
internal class ServerMoveController : BaseMoveController
{
	public Transform model;

	private Vector3 lastGroundedPos = Vector3.zero;

	private eTimer fireDamage = new eTimer();

	private CollisionDetector _detector;

	private ServerNetPlayer serverPlayer => player as ServerNetPlayer;

	public override void OnPoolDespawn()
	{
		sit = false;
		model = null;
		lastGroundedPos = Vector3.zero;
		fireDamage = new eTimer();
		base.OnPoolDespawn();
	}

	public override void Init(BaseNetPlayer serverPlayer, Vector3 position)
	{
		base.Init(serverPlayer, position);
		_detector = GetComponent<CollisionDetector>() ?? gameObject.AddComponent<CollisionDetector>();
		root = transform.FindChild("proxy/head");
		root.localRotation = Quaternion.Euler(state.euler);
		root.localPosition = new Vector3(0f, CVars.pl_stand_height, 0f);
		rootCamera = root.FindChild("camera");
		model = transform.FindChild("proxy/model");
		spine = Utility.FindHierarchy(model, "NPC_Spine1");
	}

	public override void Tick(float dt)
	{
		root.rotation = Quaternion.Euler(270f, state.euler.y, 0f);
		rootCamera.rotation = Quaternion.Euler(state.euler.x + 90f, state.euler.y, state.euler.z);
		model.rotation = Quaternion.Euler(0f, state.euler.y, 0f);
		base.Tick(dt);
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

	protected override void OnGrounded(Vector3 speed, float dt)
	{
		if (state.pos.y < -100f)
		{
			Position = lastGroundedPos + new Vector3(0f, 0.1f, 0f);
			state.velocity.y = 0f;
		}
		else if (state.isGrounded)
		{
			lastGroundedPos = state.pos;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 2) && fireDamage.Elapsed > 0.5f)
		{
			InZoneDamage(10f, 0f, serverPlayer, Buffs.fire);
		}
		if ((BIT.AND((int)player.playerInfo.buffs, 131072) && fireDamage.Elapsed > 0.5f) || (BIT.AND((int)player.playerInfo.buffs, 262144) && fireDamage.Elapsed > 0.5f))
		{
			InZoneDamage(10f, 0f, serverPlayer, (!serverPlayer.IsBear) ? Buffs.bearBaseHurt : Buffs.usecBaseHurt);
		}
		if ((BIT.AND((int)player.playerInfo.buffs, 32768) && fireDamage.Elapsed > 0.5f) || _detector.IsCollides)
		{
			InZoneDamage(10f, 0f, serverPlayer, Buffs.bruno_helix);
		}
		if (state.hiPos - state.pos.y > 3.5f && state.isGrounded && serverPlayer.frog == 1f && serverPlayer.boots == 1f)
		{
			float num = (state.hiPos - state.pos.y - 3f) / 5.4f * 100f;
			if (serverPlayer.playerInfo.skillUnlocked(Skills.fall))
			{
				num /= 2f;
			}
			if (serverPlayer.PlayerHit(num, 0f, serverPlayer))
			{
				serverPlayer.Stats.Suicide(serverPlayer);
				serverPlayer.Kill(serverPlayer, 123, headShot: false, serverPlayer.ID, "legs", Vector3.zero);
				return;
			}
			if (Peer.HardcoreMode && num > 60f && !player.Immortal)
			{
				player.playerInfo.buffs |= Buffs.brokenLeg;
			}
		}
		base.OnGrounded(speed, dt);
	}

	protected override void OnJumpUp()
	{
	}

	protected override void OnStand()
	{
		root.localPosition = new Vector3(0f, CVars.pl_stand_height, 0f);
		serverPlayer.AnimationsThird.transform.localPosition = new Vector3(0f, -0.9f, 0f);
	}

	protected override void OnSeat()
	{
		root.localPosition = new Vector3(0f, CVars.pl_seat_height, 0f);
		serverPlayer.AnimationsThird.transform.localPosition = new Vector3(0f, -0.9f, 0f);
	}

	private void InZoneDamage(float damage, float armorDamage, ServerNetPlayer player, Buffs buff)
	{
		if (BIT.AND((int)player.playerInfo.buffs, (int)buff) && !(fireDamage.Elapsed <= 0.5f))
		{
			fireDamage.Stop();
			if (serverPlayer.PlayerHit(damage, armorDamage, player))
			{
				serverPlayer.Stats.Suicide(serverPlayer);
				serverPlayer.Kill(serverPlayer, 123, headShot: false, serverPlayer.ID, "legs", Vector3.zero);
			}
		}
	}

	public override void CallLateUpdate()
	{
		if (BIT.AND((int)player.playerInfo.buffs, 2))
		{
			player.playerInfo.buffs -= 2;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 16))
		{
			player.playerInfo.buffs -= 16;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 32))
		{
			player.playerInfo.buffs -= 32;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 32768))
		{
			player.playerInfo.buffs -= 32768;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 131072))
		{
			player.playerInfo.buffs -= 131072;
		}
		if (BIT.AND((int)player.playerInfo.buffs, 262144))
		{
			player.playerInfo.buffs -= 262144;
		}
		if (_detector.IsCollides)
		{
			player.playerInfo.buffs |= Buffs.bruno_helix;
			if (!fireDamage.Enabled)
			{
				fireDamage.Start();
			}
		}
		Collider[] array = Physics.OverlapSphere(state.pos, 1f, 1 << LayerMask.NameToLayer("triggers"));
		Collider[] array2 = array;
		foreach (Collider collider in array2)
		{
			switch (collider.transform.name)
			{
			case "fire":
				player.playerInfo.buffs |= Buffs.fire;
				if (!fireDamage.Enabled)
				{
					fireDamage.Start();
				}
				break;
			case "bearBaseHurt":
				if (Main.IsTacticalConquest)
				{
					player.playerInfo.buffs |= Buffs.bearBaseHurt;
					if (!fireDamage.Enabled)
					{
						fireDamage.Start();
					}
				}
				break;
			case "usecBaseHurt":
				if (Main.IsTacticalConquest)
				{
					player.playerInfo.buffs |= Buffs.usecBaseHurt;
					if (!fireDamage.Enabled)
					{
						fireDamage.Start();
					}
				}
				break;
			case "bruno_helix":
				player.playerInfo.buffs |= Buffs.bruno_helix;
				if (!fireDamage.Enabled)
				{
					fireDamage.Start();
				}
				break;
			case "diffuse":
				if (Main.IsTargetDesignation && !player.IsTeam(Main.GameModeInfo.isBearPlacement) && Peer.ServerGame.Placement.IsWaitingOrDeplacing)
				{
					player.playerInfo.buffs |= Buffs.placement;
					if (Peer.ServerGame.Placement.PlayerID == (int)player.ID)
					{
						player.playerInfo.buffs |= Buffs.beacon_user;
					}
				}
				break;
			case "placement_0":
			case "placement_1":
			case "placement_2":
				if (Main.IsTargetDesignation && player.IsTeam(Main.GameModeInfo.isBearPlacement) && Peer.ServerGame.Placement.IsReadyOrPlacing)
				{
					player.playerInfo.buffs |= Buffs.placement;
					if (Peer.ServerGame.Placement.PlayerID == (int)player.ID)
					{
						player.playerInfo.buffs |= Buffs.beacon_user;
					}
				}
				break;
			}
		}
		base.CallLateUpdate();
	}
}
