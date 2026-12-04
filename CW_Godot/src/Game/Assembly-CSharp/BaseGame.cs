using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/BaseGame")]
internal class BaseGame : Form
{
	protected Placement placement;

	protected int placementIndex = -1;

	protected int tacticalPointIndex = -1;

	protected MatchState state;

	protected float nextEventTime = -1f;

	protected float serverStartTime = -1f;

	protected int usecWinCount;

	protected int bearWinCount;

	protected int usecClanBuff;

	protected int bearClanBuff;

	protected int clanBuff;

	public int UsecWinCount => usecWinCount;

	public int BearWinCount => bearWinCount;

	public Placement Placement => placement;

	public bool PlacementPreparing => placement.state == PlacementState.preparing;

	public bool PlacementReady => placement.state == PlacementState.ready;

	public bool PlacementPlacing => placement.state == PlacementState.placing;

	public bool PlacementWaitingBomber => placement.state == PlacementState.waiting_bomber;

	public bool PlacementDeplacing => placement.state == PlacementState.deplacing;

	public bool PlacementBombed => placement.state == PlacementState.bombed;

	public MatchState MatchState => state;

	public float ElapsedNextEventTime => Mathf.Max(nextEventTime - (CW.Port.GameTime.realtimeSinceStartup), 0f);

	protected bool OnNextTimeEvent => (CW.Port.GameTime.realtimeSinceStartup) > nextEventTime;

	public float ServerTime => (CW.Port.GameTime.realtimeSinceStartup) - serverStartTime;

	public bool isInFirstTenSeconds
	{
		get
		{
			if (nextEventTime - (CW.Port.GameTime.realtimeSinceStartup) > Main.GameModeInfo.matchRoundTime - 10f)
			{
				return true;
			}
			return false;
		}
	}

	public float MatchPassedTime => Main.GameModeInfo.matchRoundTime - ElapsedNextEventTime;

	public virtual bool IsTeamGame => false;

	public virtual bool IsRounedGame => false;

	public void SpawnPlacement(int placementIndex)
	{
		this.placementIndex = placementIndex;
		placement = SingletoneForm<PoolManager>.Instance["placement_" + placementIndex].Spawn().GetComponent<Placement>();
		placement.transform.parent = transform;
		placement.Enable();
	}

	public void DespawnPlacement()
	{
		if ((bool)placement)
		{
			SingletoneForm<PoolManager>.Instance[placement.name].Despawn(placement.GetComponent<PoolItem>());
			placement = null;
		}
		placementIndex = -1;
	}

	public override void OnPoolDespawn()
	{
		DespawnPlacement();
		state = MatchState.stoped;
		nextEventTime = -1f;
		serverStartTime = -1f;
		usecWinCount = 0;
		bearWinCount = 0;
		usecClanBuff = 0;
		bearClanBuff = 0;
		clanBuff = 0;
		base.OnPoolDespawn();
	}

	public virtual void Serialize(eNetworkStream stream)
	{
	}

	public virtual void Deserialize(eNetworkStream stream)
	{
	}

	public void AddClanBuff(Buffs buff, int team = 0)
	{
		switch (team)
		{
		case 1:
			bearClanBuff |= (int)buff;
			break;
		case 2:
			usecClanBuff |= (int)buff;
			break;
		default:
			clanBuff |= (int)buff;
			break;
		}
	}

	public override void OnConnected()
	{
		int num = LayerMask.NameToLayer("triggers");
		Collider[] array = (Collider[])Object.FindSceneObjectsOfType(typeof(Collider));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].gameObject.layer == num)
			{
				array[i].isTrigger = true;
			}
		}
		base.OnConnected();
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		base.MainInitialize();
	}
}
