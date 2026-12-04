using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerEntity")]
internal class ServerEntity : BaseEntity
{
	private ServerNetPlayer player;

	private List<int> IDs = new List<int>();

	public override void OnPoolDespawn()
	{
		player = null;
		IDs.Clear();
		transform.position = Vector3.zero;
		transform.eulerAngles = Vector3.zero;
		if ((bool)rigidbody)
		{
			rigidbody.velocity = Vector3.zero;
			rigidbody.constraints = RigidbodyConstraints.None;
		}
		base.OnPoolDespawn();
	}

	public void Init()
	{
		state.pos = transform.position;
		state.euler = transform.eulerAngles;
		state.ID = Peer.ServerGame.NextEntityID;
	}

	public void StartAsPlacement()
	{
		Init();
		CW.Port.Routine.Start(this, PlacementStartEnum());
	}

	public void Init(ServerNetPlayer player, Vector3 pos, Vector3 dir, float power = 1f)
	{
		this.player = player;
		state.playerID = player.ID;
		transform.position = pos;
		rigidbody.velocity = dir * 20f * power;
		Init();
		if (state.type == EntityType.grenade)
		{
			CW.Port.Routine.Start(this, GrenadeExplosion());
		}
		if (state.type == EntityType.mortar)
		{
			CW.Port.Routine.Start(this, MortarStart());
		}
		if (state.type == EntityType.sonar)
		{
			CW.Port.Routine.Start(this, SonarStart());
		}
	}

	private async CW.Port.Routine PlacementStartEnum()
	{
		state.placementState = PlacementState.preparing;
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(2f));
		Peer.ServerGame.Radio(RadioEnum.beacon_request_start, Main.GameModeInfo.isBearPlacement);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(18f));
		Peer.ServerGame.Radio(RadioEnum.beacon_request_bomber, Main.GameModeInfo.isBearPlacement);
		state.marker = true;
		Peer.ServerGame.Placement.state = PlacementState.ready;
		state.placementState = PlacementState.ready;
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(7f));
		Peer.ServerGame.Radio(RadioEnum.beacon_recieved, Main.GameModeInfo.isBearPlacement);
	}

	private async CW.Port.Routine GrenadeExplosion()
	{
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(3f));
		Peer.ServerGame.Explosion(transform.position);
		Peer.ServerGame.GrenadeExplosion(player, transform.position + Vector3.up * 0.1f);
		Peer.ServerGame.RemoveEntity(this);
	}

	private async CW.Port.Routine MortarStart()
	{
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(3f));
		state.marker = true;
		player.Stats.armstreaksUsed++;
		Peer.ServerGame.MortarExplosion(player, transform.position);
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(2f));
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(3f));
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(1f));
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.1f));
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.1f));
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.1f));
		Peer.ServerGame.RemoveEntity(this);
	}

	private async CW.Port.Routine SonarStart()
	{
		player.Stats.armstreaksUsed++;
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(3f));
		float endTime = (CW.Port.GameTime.realtimeSinceStartup) + 20f;
		if (player.playerInfo.skillUnlocked(Skills.sonar2))
		{
			endTime += 20f;
		}
		if (player.playerInfo.clanSkillUnlocked(Cl_Skills.cl_scout1) && player.PlayerClass == PlayerClass.scout)
		{
			endTime += 10f;
		}
		state.marker = true;
		state.sonarTime = (int)(endTime - (CW.Port.GameTime.realtimeSinceStartup));
		while (endTime > (CW.Port.GameTime.realtimeSinceStartup))
		{
			await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.5f));
			state.sonarTime = (int)(endTime - (CW.Port.GameTime.realtimeSinceStartup));
			await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.5f));
			state.sonarTime = (int)(endTime - (CW.Port.GameTime.realtimeSinceStartup));
			await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(0.5f));
			state.sonarTime = (int)(endTime - (CW.Port.GameTime.realtimeSinceStartup));
			Peer.ServerGame.SonarTick(player, this, IDs);
		}
		Peer.ServerGame.RemoveEntity(this);
	}

	public override void CallLateUpdate()
	{
		base.CallLateUpdate();
		state.pos = transform.position;
		state.euler = transform.eulerAngles;
		if (state.type == EntityType.placement)
		{
			state.placementState = Peer.ServerGame.Placement.state;
			state.playerID = Peer.ServerGame.Placement.PlayerID;
			state.sonarTime = Peer.ServerGame.Placement.ElapsedTime;
			state.plaecementProgress = Peer.ServerGame.Placement.plaecementProgress;
		}
	}
}
