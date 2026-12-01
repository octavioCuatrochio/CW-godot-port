using System.Collections;
using System.Collections.Generic;
using TacticalPointNamespace;
using CW.Port;
using CW.UI;

internal class TacticalPoint : MonoBehaviour, cwNetworkSerializable
{
	public delegate void OnEvent(TacticalPoint point);

	private const float UpdateDeltaTime = 1f;

	public ITacticalPointState currentState;

	public Neutral Neutral;

	public BearCaptured BearCaptured;

	public UsecCaptured UsecCaptured;

	public BearHomeBase BearHomebase;

	public UsecHomeBase UsecHomeBase;

	private Vector3 position = default;

	private float capturedTime;

	private float addPointTime;

	public int playersNeeded;

	public float secondsForNextPointAdd;

	public int NumberOfPoint;

	public TacticalPointName pointName;

	public bool SpawnAtBase;

	private bool playOnce;

	[HideInInspector]
	public float blinkTimer;

	[HideInInspector]
	public TacticalPointState lastState = TacticalPointState.neutral;

	public TacticalPointState pointState = TacticalPointState.neutral;

	public List<SpawnPoint> spawnPoints = new List<SpawnPoint>();

	[HideInInspector]
	public TacticalPointState nextPointState = TacticalPointState.neutral;

	protected eTimer soundTimer = new eTimer();

	private Dictionary<Collider, ServerNetPlayer> usecs = new Dictionary<Collider, ServerNetPlayer>();

	private Dictionary<Collider, ServerNetPlayer> bears = new Dictionary<Collider, ServerNetPlayer>();

	private List<ServerNetPlayer> earnExpNeutralizeData = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> earnExpCaptureData = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> _bearCaptureBoostList = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> _usecCaptureBoostList = new List<ServerNetPlayer>();

	private int _usecBoost = 1;

	private int _bearBoost = 1;

	private List<ServerNetPlayer> _bearSingleCaptureList = new List<ServerNetPlayer>();

	private List<ServerNetPlayer> _usecSingleCaptureList = new List<ServerNetPlayer>();

	public bool UsecSingleCapture;

	public bool BearSingleCapture;

	private bool _serverUpdate;

	private bool _clientUpdate;

	private float _updateTime;

	private float _clientUpdateTime;

	private TacticalPointState clientLastState = TacticalPointState.neutral;

	public static bool canUpdate = true;

	[SerializeField]
	public int bearIn;

	public int usecIn;

	public float captureProgress;

	private float progressTime;

	private float progressDelataTime = 0.1f;

	public float captureStep = 0.01f;

	public static OnEvent OnCaptured = (TacticalPoint point) =>
	{
	};

	public static OnEvent OnProgress = (TacticalPoint point) =>
	{
	};

	public static OnEvent OnNeutral = (TacticalPoint point) =>
	{
	};

	public static OnEvent OnChangeState = (TacticalPoint point) =>
	{
	};

	[HideInInspector]
	public List<Spawn> spawns = new List<Spawn>();

	public bool InAction => captureProgress > 0f && captureProgress < 1f;

	public int UsecBoost => _usecBoost;

	public int BearBoost => _bearBoost;

	public int BearIN => bearIn;

	public int UsecIN => usecIn;

	public bool IsBasePoint => pointState == TacticalPointState.bear_homeBase || pointState == TacticalPointState.usec_homeBase;

	public string Name => Language.PointName[(int)pointName];

	public Vector3 Pos => position;

	public bool IsHomebase(BaseNetPlayer player)
	{
		if (player.IsBear)
		{
			return pointState == TacticalPointState.bear_homeBase;
		}
		return pointState == TacticalPointState.usec_homeBase;
	}

	public int isEnemy(BaseNetPlayer player)
	{
		bool flag = false;
		if (player != null)
		{
			flag = player.IsBear;
		}
		if (pointState == TacticalPointState.neutral)
		{
			return 0;
		}
		if ((pointState == TacticalPointState.bear_homeBase || pointState == TacticalPointState.bear_captured) && flag)
		{
			return 1;
		}
		if ((pointState == TacticalPointState.usec_homeBase || pointState == TacticalPointState.usec_captured) && !flag)
		{
			return 1;
		}
		return -1;
	}

	public bool InEnemyPoint(BaseNetPlayer player)
	{
		bool flag = false;
		if (player != null)
		{
			flag = player.IsBear;
		}
		if ((pointState == TacticalPointState.bear_homeBase || pointState == TacticalPointState.bear_captured) && !flag)
		{
			return true;
		}
		if ((pointState == TacticalPointState.usec_homeBase || pointState == TacticalPointState.usec_captured) && flag)
		{
			return true;
		}
		return false;
	}

	private void Awake()
	{
		Neutral = new Neutral(this);
		BearCaptured = new BearCaptured(this);
		UsecCaptured = new UsecCaptured(this);
		BearHomebase = new BearHomeBase(this);
		UsecHomeBase = new UsecHomeBase(this);
		currentState = Neutral;
		position = gameObject.transform.position;
		_serverUpdate = false;
		_clientUpdate = false;
		earnExpNeutralizeData.Clear();
		earnExpCaptureData.Clear();
	}

	public void SetAsServerEntity()
	{
		_serverUpdate = true;
	}

	public void SetAsClientEntity()
	{
		_clientUpdate = true;
	}

	public void SetState(ITacticalPointState state)
	{
		currentState = state;
		currentState.OnSet();
	}

	public void OnInit()
	{
		foreach (SpawnPoint spawnPoint in spawnPoints)
		{
			spawns.Add(new Spawn(spawnPoint));
		}
	}

	public void Clear()
	{
		usecs.Clear();
		bears.Clear();
		earnExpNeutralizeData.Clear();
		earnExpCaptureData.Clear();
		_updateTime = 0f;
		progressTime = 0f;
		captureProgress = 0f;
		if (pointState == TacticalPointState.neutral)
		{
			currentState = Neutral;
		}
		if (pointState == TacticalPointState.bear_homeBase)
		{
			currentState = BearHomebase;
		}
		if (pointState == TacticalPointState.usec_homeBase)
		{
			currentState = UsecHomeBase;
		}
		if (pointState == TacticalPointState.bear_captured || pointState == TacticalPointState.usec_captured)
		{
			currentState = Neutral;
		}
		currentState.OnSet();
		clientLastState = TacticalPointState.neutral;
	}

	public void AddExpForCapture()
	{
		if (pointState == TacticalPointState.usec_captured)
		{
			foreach (KeyValuePair<Collider, ServerNetPlayer> usec in usecs)
			{
				if (!earnExpCaptureData.Contains(usec.Value))
				{
					if (usec.Value.UnlockClanSkill(Cl_Skills.cl_tc))
					{
						usec.Value.Exp(CVars.g_capturexp * 1.1f, 0f);
					}
					else
					{
						usec.Value.Exp(CVars.g_capturexp, 0f);
					}
					earnExpCaptureData.Add(usec.Value);
				}
			}
		}
		if (pointState != TacticalPointState.bear_captured)
		{
			return;
		}
		foreach (KeyValuePair<Collider, ServerNetPlayer> bear in bears)
		{
			if (!earnExpCaptureData.Contains(bear.Value))
			{
				if (bear.Value.UnlockClanSkill(Cl_Skills.cl_tc))
				{
					bear.Value.Exp(CVars.g_capturexp * 1.1f, 0f);
				}
				else
				{
					bear.Value.Exp(CVars.g_capturexp, 0f);
				}
				earnExpCaptureData.Add(bear.Value);
			}
		}
	}

	public void AddExpForNeutralize(bool bear)
	{
		if (!bear)
		{
			foreach (KeyValuePair<Collider, ServerNetPlayer> usec in usecs)
			{
				if (!earnExpCaptureData.Contains(usec.Value))
				{
					if (usec.Value.UnlockClanSkill(Cl_Skills.cl_tc))
					{
						usec.Value.Exp(CVars.g_neutralizexp * 1.1f, 0f);
					}
					else
					{
						usec.Value.Exp(CVars.g_neutralizexp, 0f);
					}
					earnExpNeutralizeData.Add(usec.Value);
				}
			}
		}
		if (!bear)
		{
			return;
		}
		foreach (KeyValuePair<Collider, ServerNetPlayer> bear2 in bears)
		{
			if (!earnExpNeutralizeData.Contains(bear2.Value))
			{
				if (bear2.Value.UnlockClanSkill(Cl_Skills.cl_tc))
				{
					bear2.Value.Exp(CVars.g_neutralizexp * 1.1f, 0f);
				}
				else
				{
					bear2.Value.Exp(CVars.g_neutralizexp, 0f);
				}
				earnExpNeutralizeData.Add(bear2.Value);
			}
		}
	}

	private void SoundPointCapture(bool isBear)
	{
		if (!playOnce)
		{
			PoolItem component = GetComponent<PoolItem>();
			if (Peer.ClientGame.LocalPlayer.IsAlive)
			{
				component = Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>();
			}
			if (Peer.ClientGame.LocalPlayer.IsAlive && Peer.ClientGame.LocalPlayer.IsBear == isBear)
			{
				Audio.PlayTyped(component, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[0], forcePlay: false, 0f, 1000000f);
			}
		}
		playOnce = true;
	}

	private void SoundPointCaptured()
	{
		PoolItem component = GetComponent<PoolItem>();
		if (Peer.ClientGame.LocalPlayer.IsAlive)
		{
			component = Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>();
		}
		if (Peer.ClientGame.LocalPlayer.IsAlive)
		{
			Audio.PlayTyped(component, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[4], forcePlay: false, 0f, 1000000f);
		}
	}

	private void SoundPointLose(bool isBear)
	{
		if (!playOnce)
		{
			PoolItem component = GetComponent<PoolItem>();
			if (Peer.ClientGame.LocalPlayer.IsAlive)
			{
				component = Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>();
			}
			if (Peer.ClientGame.LocalPlayer.IsAlive && Peer.ClientGame.LocalPlayer.IsBear != isBear)
			{
				Audio.PlayTyped(component, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[2], forcePlay: false, 0f, 1000000f);
			}
		}
		playOnce = true;
	}

	private void SoundLoopPointCapturing(bool isBear)
	{
		PoolItem component = GetComponent<PoolItem>();
		if (Peer.ClientGame.LocalPlayer.IsAlive)
		{
			component = Peer.ClientGame.LocalPlayer.MainCamera.GetComponent<PoolItem>();
		}
		if (Peer.ClientGame.LocalPlayer.IsAlive && Peer.ClientGame.LocalPlayer.IsBear == isBear)
		{
			Audio.PlayTyped(component, SoundType.radio, SingletoneForm<SoundFactory>.Instance.TacticalConquestSounds[1], forcePlay: false, 0f, 1000000f);
		}
	}

	public void Serialize(eNetworkStream stream)
	{
		short v = (short)bearIn;
		short v2 = (short)usecIn;
		stream.Serialize(ref v);
		stream.Serialize(ref v2);
		stream.Serialize(ref captureProgress);
		int v3 = (int)pointState;
		stream.Serialize(ref v3);
	}

	public void Deserialize(eNetworkStream stream)
	{
		short v = 0;
		short v2 = 0;
		stream.Serialize(ref v);
		bearIn = v;
		stream.Serialize(ref v2);
		usecIn = v2;
		stream.Serialize(ref captureProgress);
		int v3 = 0;
		stream.Serialize(ref v3);
		lastState = pointState;
		pointState = (TacticalPointState)v3;
	}

	private void Start()
	{
		Clear();
	}

	private void Update()
	{
		if (_serverUpdate)
		{
			if (progressTime < CW.Port.GameTime.time)
			{
				progressTime = CW.Port.GameTime.time + progressDelataTime;
				if (Peer.ServerGame.MatchState == MatchState.round_going && canUpdate)
				{
					currentState.Update();
				}
			}
			if (_updateTime < CW.Port.GameTime.time)
			{
				_updateTime = CW.Port.GameTime.time + 1f;
				IDictionaryEnumerator dictionaryEnumerator = usecs.GetEnumerator();
				while (dictionaryEnumerator.MoveNext())
				{
					Collider collider = (Collider)dictionaryEnumerator.Key;
					if (!collider.enabled)
					{
						if (_usecCaptureBoostList.Contains((ServerNetPlayer)dictionaryEnumerator.Value))
						{
							_usecCaptureBoostList.Remove((ServerNetPlayer)dictionaryEnumerator.Value);
						}
						if (_usecSingleCaptureList.Contains((ServerNetPlayer)dictionaryEnumerator.Value))
						{
							_usecSingleCaptureList.Remove((ServerNetPlayer)dictionaryEnumerator.Value);
						}
						usecs.Remove(collider);
						dictionaryEnumerator = usecs.GetEnumerator();
					}
				}
				IDictionaryEnumerator dictionaryEnumerator2 = bears.GetEnumerator();
				while (dictionaryEnumerator2.MoveNext())
				{
					Collider collider2 = (Collider)dictionaryEnumerator2.Key;
					if (!collider2.enabled)
					{
						if (_bearCaptureBoostList.Contains((ServerNetPlayer)dictionaryEnumerator2.Value))
						{
							_bearCaptureBoostList.Remove((ServerNetPlayer)dictionaryEnumerator2.Value);
						}
						if (_bearSingleCaptureList.Contains((ServerNetPlayer)dictionaryEnumerator2.Value))
						{
							_usecSingleCaptureList.Remove((ServerNetPlayer)dictionaryEnumerator2.Value);
						}
						bears.Remove(collider2);
						dictionaryEnumerator2 = bears.GetEnumerator();
					}
				}
				usecIn = usecs.Count;
				bearIn = bears.Count;
				_usecBoost = ((_usecCaptureBoostList.Count <= 0) ? 1 : 2);
				_bearBoost = ((_bearCaptureBoostList.Count <= 0) ? 1 : 2);
				UsecSingleCapture = _usecSingleCaptureList.Count > 0;
				BearSingleCapture = _bearSingleCaptureList.Count > 0;
			}
		}
		if (_clientUpdate && !(_clientUpdateTime >= CW.Port.GameTime.time))
		{
			_clientUpdateTime = CW.Port.GameTime.time + 1f;
			if (captureProgress == 0f || captureProgress >= 1f)
			{
				playOnce = false;
			}
			if (clientLastState != pointState && captureProgress > 0f && captureProgress < 1f)
			{
				OnChangeState(this);
			}
			if (clientLastState == pointState && (usecIn > bearIn || bearIn > usecIn))
			{
				OnProgress(this);
			}
			if (pointState == TacticalPointState.neutral && captureProgress > 0f)
			{
				SoundPointCapture(bearIn > usecIn);
				SoundLoopPointCapturing(bearIn > usecIn);
			}
			if (pointState != TacticalPointState.neutral && captureProgress > 0f && captureProgress < 1f)
			{
				SoundPointLose(bearIn > usecIn);
			}
			if (clientLastState != pointState && pointState != TacticalPointState.neutral && captureProgress >= 1f)
			{
				OnCaptured(this);
				SoundPointCaptured();
				SoundPointCapture(bearIn > usecIn);
			}
			if (clientLastState != pointState && pointState == TacticalPointState.neutral)
			{
				OnNeutral(this);
			}
			clientLastState = pointState;
		}
	}

	private void OnTriggerEnter(Collider other)
	{
		if (other.isTrigger)
		{
			return;
		}
		if (_serverUpdate)
		{
			ServerNetPlayer component = other.transform.parent.GetComponent<ServerNetPlayer>();
			if (component != null)
			{
				if (component.IsBear && !bears.ContainsKey(other))
				{
					bears.Add(other, component);
					if (component.PlayerClass == PlayerClass.gunsmith)
					{
						if (!_bearCaptureBoostList.Contains(component) && component.UnlockClanSkill(Cl_Skills.cl_weap2))
						{
							_bearCaptureBoostList.Add(component);
						}
						if (!_bearSingleCaptureList.Contains(component) && component.UnlockClanSkill(Cl_Skills.cl_weap3))
						{
							_bearSingleCaptureList.Add(component);
						}
					}
				}
				else if (!component.IsBear && !usecs.ContainsKey(other))
				{
					usecs.Add(other, component);
					if (component.PlayerClass == PlayerClass.gunsmith)
					{
						if (!_usecCaptureBoostList.Contains(component) && component.UnlockClanSkill(Cl_Skills.cl_weap2))
						{
							_usecCaptureBoostList.Add(component);
						}
						if (!_usecSingleCaptureList.Contains(component) && component.UnlockClanSkill(Cl_Skills.cl_weap3))
						{
							_usecSingleCaptureList.Add(component);
						}
					}
				}
			}
		}
		if (_clientUpdate && !IsBasePoint)
		{
			ClientNetPlayer component2 = other.transform.parent.GetComponent<ClientNetPlayer>();
			if (component2 != null)
			{
				Peer.ClientGame.LocalPlayer.InPoint = NumberOfPoint;
			}
		}
	}

	private void OnTriggerExit(Collider other)
	{
		if (_serverUpdate)
		{
			ServerNetPlayer component = other.transform.parent.GetComponent<ServerNetPlayer>();
			if (component != null)
			{
				if (bears.ContainsKey(other))
				{
					if (_bearCaptureBoostList.Contains(component))
					{
						_bearCaptureBoostList.Remove(component);
					}
					if (_bearSingleCaptureList.Contains(component))
					{
						_bearSingleCaptureList.Remove(component);
					}
					bears.Remove(other);
				}
				else if (usecs.ContainsKey(other))
				{
					if (_usecCaptureBoostList.Contains(component))
					{
						_usecCaptureBoostList.Remove(component);
					}
					if (_usecSingleCaptureList.Contains(component))
					{
						_usecSingleCaptureList.Remove(component);
					}
					usecs.Remove(other);
				}
			}
		}
		if (_clientUpdate)
		{
			ClientNetPlayer component2 = other.transform.parent.GetComponent<ClientNetPlayer>();
			if (component2 != null)
			{
				Peer.ClientGame.LocalPlayer.InPoint = -1;
			}
		}
	}
}
