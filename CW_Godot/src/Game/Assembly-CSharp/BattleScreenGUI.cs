using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/BattleScreen")]
internal class BattleScreenGUI : Form
{
	internal class DirtContainer
	{
		public float angle;

		private GraphicValue value;

		private Rect rect;

		public Vector2 Center;

		public Rect Rect => rect;

		public float Visibility
		{
			get
			{
				if (value != null)
				{
					return value.Get();
				}
				return -1f;
			}
		}

		public DirtContainer(GraphicValue value, Rect rect)
		{
			angle = Random.Range(0, 180);
			this.value = value;
			this.rect = rect;
			Center = new Vector2(rect.x + rect.width / 2f, rect.y + rect.height / 2f);
		}

		public void Init(Vector2[] p)
		{
			if (value != null)
			{
				value.Init(p);
			}
		}
	}

	internal class BloodShard
	{
		private readonly CurveEval _curveEval;

		private Vector3[] _bloodShift;

		private Texture2D _blood;

		private float _angle;

		private float _scale = 1f;

		private float _posx;

		private float _posy;

		private float _halfBloodWidth;

		private float _halfBloodHeight;

		private int _side;

		// read by the native view (CW.UI.BattleScreenView)
		internal float Alpha => _curveEval.Value;

		internal float Angle => _angle;

		internal float Scale => _scale;

		internal float X => _posx;

		internal float Y => _posy;

		internal float HalfWidth => _halfBloodWidth;

		internal float HalfHeight => _halfBloodHeight;

		public BloodShard(AnimationCurve c, Texture2D blood)
		{
			_curveEval = new CurveEval(c);
			_blood = blood;
			_halfBloodWidth = blood.width / 2;
			_halfBloodHeight = blood.height / 2;
		}

		public void Start()
		{
			_angle = Random.Range(0f, 360f);
			_scale = Random.Range(0.7f, 1.2f);
			_side = Random.Range(0, 4);
			if (_side == 0)
			{
				_posx = Random.Range((0f - _halfBloodWidth) * _scale, (float)CW.Port.Display.width + _halfBloodWidth * _scale);
				_posy = Random.Range((float)(-_blood.height * 2 / 3) * _scale, (0f - _halfBloodHeight) * _scale);
			}
			if (_side == 1)
			{
				_posy = Random.Range((0f - _halfBloodHeight) * _scale, (float)CW.Port.Display.height + _halfBloodHeight * _scale);
				_posx = Random.Range((float)(-_blood.width * 2 / 3) * _scale, (0f - _halfBloodWidth) * _scale);
			}
			if (_side == 2)
			{
				_posy = Random.Range((0f - _halfBloodHeight) * _scale, (float)CW.Port.Display.height + _halfBloodHeight * _scale);
				_posx = Random.Range((float)CW.Port.Display.width - _halfBloodWidth * _scale, (float)CW.Port.Display.width - (float)(_blood.width / 3) * _scale);
			}
			if (_side == 3)
			{
				_posx = Random.Range((0f - _halfBloodWidth) * _scale, (float)CW.Port.Display.width + _halfBloodWidth * _scale);
				_posy = Random.Range((float)CW.Port.Display.height - _halfBloodHeight * _scale, (float)CW.Port.Display.height - (float)(_blood.height / 3) * _scale);
			}
			_curveEval.Start();
		}
	}

	private CurveEval _boolHit;

	private CurveEval _hpHit;

	private List<BloodShard> _bloodShards = new List<BloodShard>();

	private int _bloodShardIndex;

	public Texture2D change;

	public Texture2D pick;

	public Texture2D Blood;

	[SerializeField]
	public AnimationCurve BloodCurve = new AnimationCurve();

	[SerializeField]
	public AnimationCurve HpCurve = new AnimationCurve();

	public Texture2D screenDust;

	public static bool showAmmo;

	private GraphicValue fireGNAME = new GraphicValue();

	private GraphicValue grenadeGNAME = new GraphicValue();

	private GraphicValue changeGNAME = new GraphicValue();

	private GraphicValue pickGNAME = new GraphicValue();

	private GraphicValue bloodGNAME = new GraphicValue();

	private float oldHealth = -1f;

	private List<DirtContainer> dirtArray = new List<DirtContainer>();

	private float deltaLen = 0.5f;

	[HideInInspector]
	public float accuracy;

	[HideInInspector]
	public Vector2 delta = Vector2.zero;

	public Alpha stab_alpha = new Alpha();

	private float h1 = 0.1f;

	private float h2 = 1f;

	private float h3 = 4f;

	private float h4 = 4.5f;

	private bool isHit;

	private Vector3[] bloodShift = new Vector3[5];

	private eTimer showAmmoTime = new eTimer();

	// drawn by the native view (ui/BattleScreenGUI.tscn, CW.UI.BattleScreenView)
	internal List<BloodShard> BloodShards => _bloodShards;

	internal List<DirtContainer> DirtArray => dirtArray;

	internal CurveEval HpHit => _hpHit;

	internal bool IsHit => isHit;

	internal GraphicValue FireTimer => fireGNAME;

	internal float DeltaLen => deltaLen;

	public static BattleScreenGUI I;

	public static void DirtToFace()
	{
		if (I != null)
		{
			I.AddDirtToFace();
		}
	}

	private void AddDirtToFace()
	{
		if (dirtArray.Count < 5)
		{
			DirtContainer dirtContainer = new DirtContainer(new GraphicValue(), new Rect(Random.Range(-screenDust.width / 2, CW.Port.Display.width - screenDust.width / 2), Random.Range(-screenDust.height / 2, CW.Port.Display.height - screenDust.height / 2), (float)screenDust.width * Random.Range(1f, 1.5f), (float)screenDust.height * Random.Range(1f, 1.5f)));
			Vector2[] p = new Vector2[3]
			{
				new Vector2(0f, 0f),
				new Vector2(0.1f, 6f),
				new Vector2(6f, -1f)
			};
			dirtContainer.Init(p);
			dirtArray.Add(dirtContainer);
		}
	}

	[Obfuscation(Exclude = true)]
	public void Fire(object obj = null)
	{
		Vector2[] v = new Vector2[5]
		{
			(!fireGNAME.Exist()) ? new Vector2(0f, 0f) : new Vector2(0f, fireGNAME.Get()),
			new Vector2(0.3f, 1f),
			new Vector2(4f, 1f),
			new Vector2(4.45f, 0.001f),
			new Vector2(4.5f, 0f)
		};
		fireGNAME.Init(v);
	}

	[Obfuscation(Exclude = true)]
	private void Grenade(object obj = null)
	{
		Vector2[] v = new Vector2[4]
		{
			new Vector2(0f, 1f),
			new Vector2(2.5f, 0.001f),
			new Vector2(2.51f, 0f),
			new Vector2(3f, 0f)
		};
		grenadeGNAME.Init(v);
	}

	[Obfuscation(Exclude = true)]
	private void Hit(object obj = null)
	{
		isHit = true;
		_hpHit.Start();
		GenerateBlood();
	}

	private void GenerateBlood()
	{
		for (int i = 0; i < 2; i++)
		{
			_bloodShardIndex++;
			if (_bloodShardIndex >= _bloodShards.Count)
			{
				_bloodShardIndex = 0;
			}
			_bloodShards[_bloodShardIndex].Start();
		}
	}

	[Obfuscation(Exclude = true)]
	internal void Hp(object obj = null)
	{
		isHit = false;
		_hpHit.Start();
	}

	[Obfuscation(Exclude = true)]
	private void Change(object obj = null)
	{
		Vector2[] v = new Vector2[5]
		{
			(!changeGNAME.Exist()) ? new Vector2(0f, 0f) : new Vector2(0f, changeGNAME.Get()),
			new Vector2(0.05f, 1f),
			new Vector2(0.2f, 1f),
			new Vector2(0.3f, 0.001f),
			new Vector2(0.301f, 0f)
		};
		changeGNAME.Init(v);
	}

	[Obfuscation(Exclude = true)]
	private void Pick(object obj = null)
	{
		Vector2[] v = new Vector2[5]
		{
			(!pickGNAME.Exist()) ? new Vector2(0f, 0f) : new Vector2(0f, pickGNAME.Get()),
			new Vector2(0.05f, 1f),
			new Vector2(0.2f, 1f),
			new Vector2(0.3f, 0.001f),
			new Vector2(0.301f, 0f)
		};
		pickGNAME.Init(v);
	}

	[Obfuscation(Exclude = true)]
	private void Die(object obj = null)
	{
		GenerateBlood();
	}

	[Obfuscation(Exclude = true)]
	private void ClearBlood(object obj = null)
	{
	}

	internal void ShowAmmoOnReload()
	{
		if (showAmmo && showAmmoTime.Elapsed == 0f)
		{
			showAmmoTime.Start();
		}
		if (showAmmoTime.Elapsed > 2f)
		{
			showAmmo = false;
			showAmmoTime.Stop();
		}
	}

	public override void MainInitialize()
	{
		I = this;
		isRendering = true;
		isUpdating = true;
		base.MainInitialize();
		_boolHit = new CurveEval(BloodCurve);
		_hpHit = new CurveEval(HpCurve);
		for (int i = 0; i < 10; i++)
		{
			_bloodShards.Add(new BloodShard(BloodCurve, Blood));
		}
	}

	public override void OnConnected()
	{
		base.OnConnected();
		Clear();
	}

	public override void OnDisconnect()
	{
		base.OnDisconnect();
		Clear();
	}

	public override void Clear()
	{
		fireGNAME = new GraphicValue();
		grenadeGNAME = new GraphicValue();
		changeGNAME = new GraphicValue();
		pickGNAME = new GraphicValue();
		dirtArray = new List<DirtContainer>();
		deltaLen = 0.5f;
		accuracy = 0f;
		delta = Vector2.zero;
		isHit = false;
	}

	public override void Register()
	{
		EventFactory.Register("Fire", this);
		EventFactory.Register("Grenade", this);
		EventFactory.Register("Hit", this);
		EventFactory.Register("Hp", this);
		EventFactory.Register("Change", this);
		EventFactory.Register("Pick", this);
		EventFactory.Register("Die", this);
		EventFactory.Register("ClearBlood", this);
	}

	public override void OnSpawn()
	{
		fireGNAME = new GraphicValue();
		grenadeGNAME = new GraphicValue();
		changeGNAME = new GraphicValue();
		pickGNAME = new GraphicValue();
		Fire();
		Grenade();
	}

	public override void OnDie()
	{
		Clear();
		Die();
	}

	public override void OnUpdate()
	{
		if (Main.IsGameLoaded && !(Peer.ClientGame != null) && !(Peer.ClientGame.LocalPlayer != null))
		{
			if (oldHealth < 15f && oldHealth != Peer.ClientGame.LocalPlayer.Health)
			{
				Hit();
			}
			oldHealth = Peer.ClientGame.LocalPlayer.Health;
			base.OnUpdate();
		}
	}
}
