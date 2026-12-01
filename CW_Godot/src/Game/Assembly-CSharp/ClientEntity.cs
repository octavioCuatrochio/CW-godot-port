using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ClientEntity")]
internal class ClientEntity : BaseEntity
{
	private ClassArray<EntityState> packets = new ClassArray<EntityState>(CVars.g_tickrate);

	private SkinnedMeshRenderer sr;

	public override void OnPoolDespawn()
	{
		gameObject.layer = LayerMask.NameToLayer("Default");
		packets.Clear();
		if (name == "client_grenade" && Main.IsGameLoaded && Peer.ClientGame != null && Peer.ClientGame.LocalPlayer != null)
		{
			float num = Vector3.Distance(state.pos, Peer.ClientGame.LocalPlayer.Position);
			if (num < 10f)
			{
				Peer.ClientGame.LocalPlayer.OnGrenadeExplodedNear((!(num > 2f)) ? 1f : num);
				BattleScreenGUI.DirtToFace();
				BattleScreenGUI.DirtToFace();
				BattleScreenGUI.DirtToFace();
				BattleScreenGUI.DirtToFace();
			}
		}
		if (name == "client_marker")
		{
			transform.FindChild("marker_red").renderer.enabled = false;
			transform.FindChild("marker_green").renderer.enabled = false;
			transform.FindChild("marker_red").gameObject.layer = LayerMask.NameToLayer("Default");
			transform.FindChild("marker_green").gameObject.layer = LayerMask.NameToLayer("Default");
			if ((bool)sr)
			{
				sr.enabled = true;
			}
			transform.position = new Vector3(0f, 0f, 0f);
			transform.eulerAngles = new Vector3(90f, 0f, 0f);
			animation.Stop();
		}
		base.OnPoolDespawn();
	}

	public override void Deserialize(eNetworkStream stream)
	{
		base.Deserialize(stream);
		state.Time = Peer.ClientGame.ServerTime;
		packets.Add(state);
	}

	protected override void Awake()
	{
		sr = GetComponentInChildren<SkinnedMeshRenderer>();
		base.Awake();
	}

	public override void CallLateUpdate()
	{
		EntityState father = null;
		EntityState child = null;
		float k = 0f;
		ArrayUtility.Interpolate(packets, out child, out father, Peer.ClientGame.ServerTime - CVars.p_interpolateTime, out k);
		if (renderer != null)
		{
			renderer.enabled = packets.Length >= 3;
		}
		transform.position = Vector3.Lerp(child.pos, father.pos, k);
		transform.eulerAngles = Vector3.Lerp(child.euler, father.euler, k);
		if (state.type == EntityType.placement && (bool)Peer.ClientGame.Placement)
		{
			Peer.ClientGame.Placement.PlayerID = state.playerID;
			Peer.ClientGame.Placement.state = state.placementState;
			Peer.ClientGame.Placement.ElapsedTime = state.sonarTime;
			Peer.ClientGame.Placement.PointType = state.PointType;
			Peer.ClientGame.Placement.plaecementProgress = Mathf.Lerp(child.plaecementProgress, father.plaecementProgress, k);
			if (Peer.ClientGame.LocalPlayer.IsAlive && BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 16))
			{
				EventFactory.Call("ShowPlacementProgress");
			}
			else
			{
				EventFactory.Call("HidePlacementProgress");
			}
			if (Peer.ClientGame.LocalPlayer.IsAlive && BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 32))
			{
				EventFactory.Call("ShowBeaconUser");
			}
			else
			{
				EventFactory.Call("HideBeaconUser");
			}
		}
	}
}
