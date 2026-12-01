using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/AnimationsThird")]
public class AnimationsThird : PoolableBehaviour
{
	private const int SmoothLength = 8;

	private readonly Hierarchy _hierarchy = new Hierarchy();

	private Rigidbody[] _rigid;

	private AutoCustomLod _lod;

	private BaseNetPlayer _player;

	private float _ytemp = float.NaN;

	private string _angle = "_45";

	private string _direction = "_Wait";

	private Vector3 _lastPos;

	private LODGroup _lodGroup;

	private Animation _anim;

	private Renderer _renderer;

	private readonly SumArray _sumX = new SumArray(8);

	private readonly SumArray _sumY = new SumArray(8);

	private float _currentAngle;

	private float _lastAngle;

	private float _currentTime;

	private float _lastTime;

	private float _timeDelta;

	private bool IsWait => !_player.UInput.GetKey(UKeyCode.up) && !_player.UInput.GetKey(UKeyCode.down) && !_player.UInput.GetKey(UKeyCode.left) && !_player.UInput.GetKey(UKeyCode.right);

	private AnimWeapon Weapon
	{
		get
		{
			if (_player.Ammo.CurrentWeapon == null)
			{
				return AnimWeapon.AsRifle;
			}
			return (_player.Ammo.CurrentWeapon.weaponUseType != WeaponUseType.Secondary) ? AnimWeapon.AsRifle : AnimWeapon.Pistol;
		}
	}

	private string WeaponString
	{
		get
		{
			if (_player == null || _player.Ammo == null || _player.Ammo.CurrentWeapon == null)
			{
				return "AsRifle";
			}
			return (_player.Ammo.CurrentWeapon.weaponUseType != WeaponUseType.Secondary) ? "AsRifle" : "Pistol";
		}
	}

	private string PoseString => (!_player.Controller.state.isSeat) ? "_Stand" : "_Seat";

	private string WalkString => (!_player.Controller.state.isWalk && !_player.Controller.state.isSeat) ? "_Run" : "_Walk";

	private bool FrontRight => _player.UInput.GetKey(UKeyCode.up) && _player.UInput.GetKey(UKeyCode.right);

	private bool FrontLeft => _player.UInput.GetKey(UKeyCode.up) && _player.UInput.GetKey(UKeyCode.left);

	private bool BackRight => _player.UInput.GetKey(UKeyCode.down) && _player.UInput.GetKey(UKeyCode.right);

	private bool BacktLeft => _player.UInput.GetKey(UKeyCode.down) && _player.UInput.GetKey(UKeyCode.left);

	public override void OnPoolSpawn()
	{
		Animation component = gameObject.GetComponent<Animation>();
		if ((bool)component && !Peer.Dedicated)
		{
			component.enabled = true;
		}
		base.OnPoolSpawn();
	}

	public override void OnPoolDespawn()
	{
		if (!Peer.Dedicated)
		{
			gameObject.GetComponent<Animation>().enabled = false;
		}
		_player = null;
		_ytemp = float.NaN;
		_angle = "_45";
		_direction = "_Wait";
		Transform transform = Utility.FindHierarchy(base.transform, "Player Main Camera");
		if ((bool)transform)
		{
			transform.transform.parent = null;
			transform.transform.position = Vector3.zero;
			transform.transform.eulerAngles = new Vector3(0f, -180f, 0f);
			SingletoneForm<PoolManager>.Instance[transform.name].Despawn(transform.GetComponent<PoolItem>());
		}
		_hierarchy.Reset();
		if ((bool)_lod)
		{
			_lod.locked = true;
			_lod.Hide();
		}
		if (_rigid != null)
		{
			Rigidbody[] rigid = _rigid;
			foreach (Rigidbody rigidbody in rigid)
			{
				rigidbody.isKinematic = true;
				rigidbody.Sleep();
			}
		}
		base.OnPoolDespawn();
		_lodGroup = gameObject.GetComponent<LODGroup>();
		if (_lodGroup != null)
		{
			_lodGroup.enabled = false;
		}
	}

	private string DirectionString(Vector2 dir)
	{
		dir.y *= 0.98f;
		if (dir.y > dir.x)
		{
			return (!(dir.y > 0f - dir.x)) ? "_Left" : "_Front";
		}
		return (!(dir.y > 0f - dir.x)) ? "_Back" : "_Right";
	}

	private void SetLoop(AnimationState s, int layer = 0)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Loop;
	}

	private void SetOnce(Animation animation, AnimationState s, int layer = 1)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Once;
		Transform mix = animation.transform.FindChild("NPC_ROOT/NPC_Orientation/NPC_Pelvis/NPC_Spine");
		s.AddMixingTransform(mix);
		s.blendMode = AnimationBlendMode.Blend;
	}

	private void SetOnceHigh(Animation animation, AnimationState s, int layer = 2)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Once;
		Transform mix = animation.transform.FindChild("NPC_ROOT/NPC_Orientation/NPC_Pelvis/NPC_Spine");
		s.AddMixingTransform(mix);
		s.blendMode = AnimationBlendMode.Blend;
	}

	private void SetOnceAll(AnimationState s, int layer = 1)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Once;
		s.blendMode = AnimationBlendMode.Blend;
	}

	private void SetLoopAll(AnimationState s, int layer = 1)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Loop;
		s.blendMode = AnimationBlendMode.Blend;
	}

	private void SetOnceAdditive(AnimationState s, int layer = 1)
	{
		s.layer = layer;
		s.wrapMode = WrapMode.Once;
		s.blendMode = AnimationBlendMode.Additive;
	}

	private void OnBecameVisible()
	{
		if (!Peer.Dedicated && _anim != null && !_anim.enabled)
		{
			_anim.enabled = true;
		}
	}

	private void OnBecameInvisible()
	{
		if (!Peer.Dedicated && _anim != null && _anim.enabled)
		{
			_anim.enabled = false;
		}
	}

	protected override void Awake()
	{
		base.Awake();
		_anim = gameObject.GetComponent<Animation>();
		_hierarchy.Init(transform);
		_lod = GetComponent<AutoCustomLod>();
		_rigid = GetComponentsInChildren<Rigidbody>(includeInactive: true);
		SetLoop(animation["Pistol_Stand_Run_Front"]);
		SetLoop(animation["Pistol_Stand_Run_Back"]);
		SetLoop(animation["Pistol_Stand_Run_Left"]);
		SetLoop(animation["Pistol_Stand_Run_Right"]);
		SetLoop(animation["Pistol_Stand_Walk_Front"]);
		SetLoop(animation["Pistol_Stand_Walk_Back"]);
		SetLoop(animation["Pistol_Stand_Walk_Left"]);
		SetLoop(animation["Pistol_Stand_Walk_Right"]);
		SetLoop(animation["Pistol_Stand_Wait"]);
		SetLoop(animation["Pistol_Seat_Walk_Front"]);
		SetLoop(animation["Pistol_Seat_Walk_Back"]);
		SetLoop(animation["Pistol_Seat_Walk_Left"]);
		SetLoop(animation["Pistol_Seat_Walk_Right"]);
		SetLoop(animation["Pistol_Seat_Wait"]);
		SetLoop(animation["Pistol_Stand_Rotate_45Right"]);
		SetLoop(animation["Pistol_Stand_Rotate_45Left"]);
		SetLoop(animation["Pistol_Stand_Rotate_90Right"]);
		SetLoop(animation["Pistol_Stand_Rotate_90Left"]);
		SetLoop(animation["Pistol_Seat_Rotate_45Right"]);
		SetLoop(animation["Pistol_Seat_Rotate_45Left"]);
		SetLoop(animation["Pistol_Seat_Rotate_90Right"]);
		SetLoop(animation["Pistol_Seat_Rotate_90Left"]);
		SetOnceAdditive(animation["Pistol_Stand_Attack_Shot"]);
		SetOnce(animation, animation["Pistol_Stand_Grenade"]);
		SetOnce(animation, animation["Pistol_Stand_Reload"]);
		SetOnceAdditive(animation["Pistol_Stand_Hit_Body"]);
		SetOnceAdditive(animation["Pistol_Seat_Attack_Shot"]);
		SetOnce(animation, animation["Pistol_Seat_Grenade"]);
		SetOnce(animation, animation["Pistol_Seat_Reload"]);
		SetOnceAdditive(animation["Pistol_Seat_Hit_Body"]);
		SetOnceHigh(animation, animation["Pistol_Stand_Knife"]);
		SetOnceHigh(animation, animation["Pistol_Stand_Smena"]);
		SetOnceAll(animation["Pistol_Stand_Jump_Up"], 0);
		SetLoopAll(animation["Pistol_Stand_Jump_Fly"], 0);
		SetOnceAll(animation["Pistol_Stand_Jump_Land"], 0);
		SetLoop(animation["AsRifle_Stand_Run_Front"]);
		SetLoop(animation["AsRifle_Stand_Run_Back"]);
		SetLoop(animation["AsRifle_Stand_Run_Left"]);
		SetLoop(animation["AsRifle_Stand_Run_Right"]);
		SetLoop(animation["AsRifle_Stand_Walk_Front"]);
		SetLoop(animation["AsRifle_Stand_Walk_Back"]);
		SetLoop(animation["AsRifle_Stand_Walk_Left"]);
		SetLoop(animation["AsRifle_Stand_Walk_Right"]);
		SetLoop(animation["AsRifle_Stand_Wait"]);
		SetLoop(animation["AsRifle_Seat_Walk_Front"]);
		SetLoop(animation["AsRifle_Seat_Walk_Back"]);
		SetLoop(animation["AsRifle_Seat_Walk_Left"]);
		SetLoop(animation["AsRifle_Seat_Walk_Right"]);
		SetLoop(animation["AsRifle_Seat_Wait"]);
		SetLoop(animation["AsRifle_Stand_Rotate_45Right"]);
		SetLoop(animation["AsRifle_Stand_Rotate_45Left"]);
		SetLoop(animation["AsRifle_Stand_Rotate_90Right"]);
		SetLoop(animation["AsRifle_Stand_Rotate_90Left"]);
		SetLoop(animation["AsRifle_Seat_Rotate_45Right"]);
		SetLoop(animation["AsRifle_Seat_Rotate_45Left"]);
		SetLoop(animation["AsRifle_Seat_Rotate_90Right"]);
		SetLoop(animation["AsRifle_Seat_Rotate_90Left"]);
		SetOnceAdditive(animation["AsRifle_Stand_Attack_Shot"]);
		SetOnce(animation, animation["AsRifle_Stand_Grenade"]);
		SetOnce(animation, animation["AsRifle_Stand_Reload"]);
		SetOnceAdditive(animation["AsRifle_Stand_Hit_Body"]);
		SetOnceAdditive(animation["AsRifle_Seat_Attack_Shot"]);
		SetOnce(animation, animation["AsRifle_Seat_Grenade"]);
		SetOnce(animation, animation["AsRifle_Seat_Reload"]);
		SetOnceAdditive(animation["AsRifle_Seat_Hit_Body"]);
		SetOnceHigh(animation, animation["AsRifle_Stand_Knife"]);
		SetOnceHigh(animation, animation["AsRifle_Stand_Smena"]);
		SetOnceAll(animation["AsRifle_Stand_Jump_Up"], 0);
		SetLoopAll(animation["AsRifle_Stand_Jump_Fly"], 0);
		SetOnceAll(animation["AsRifle_Stand_Jump_Land"], 0);
	}

	internal void Init(BaseNetPlayer player)
	{
		_player = player;
		int layer = ((!player.isPlayer) ? LayerMask.NameToLayer("client_ragdoll") : 0);
		Rigidbody[] rigid = _rigid;
		foreach (Rigidbody rigidbody in rigid)
		{
			rigidbody.gameObject.layer = layer;
		}
	}

	public void RagDoll(Vector3 power)
	{
		int layer = LayerMask.NameToLayer("client_ragdoll");
		bool flag = power.x != 0f || power.y != 0f || power.x != 0f;
		for (int i = 0; i < _rigid.Length; i++)
		{
			Rigidbody rigidbody = _rigid[i];
			rigidbody.gameObject.layer = layer;
			rigidbody.isKinematic = false;
			rigidbody.velocity = Vector3.zero;
			rigidbody.angularVelocity = Vector3.zero;
			if (flag)
			{
				rigidbody.AddForce(power, ForceMode.Impulse);
			}
		}
	}

	public void PlayJump()
	{
		animation.CrossFade(WeaponString + PoseString + "_Jump_Fly", 0.25f);
	}

	public void PlayIdleOut(float time)
	{
		string text = WeaponString + PoseString + "_Smena";
		if (!(animation[text] == null))
		{
			if (Weapon == AnimWeapon.Pistol)
			{
				animation[text].speed = animation[text].length / time;
			}
			else if (Weapon == AnimWeapon.AsRifle)
			{
				animation[text].speed = animation[text].length / time;
			}
			animation.CrossFade(text, 0.05f);
		}
	}

	public void PlayIdleOut(AnimWeapon animtype, float time)
	{
		string text = animtype.ToString();
		if (!(text == string.Empty))
		{
			string text2 = text + PoseString + "_Smena";
			if (!(animation[text2] == null))
			{
				animation[text2].speed = animation[text2].length / time;
				animation.CrossFade(text2, 0.05f);
			}
		}
	}

	public void PlayGrenade(float time)
	{
		string text = WeaponString + PoseString + "_Grenade";
		animation[text].speed = animation[text].length / time * 0.45f;
		animation.CrossFade(text, 0.05f);
	}

	public void PlayKnife(float time)
	{
		string text = WeaponString + PoseString + "_Knife";
		animation[text].speed = animation[text].length / time;
		animation.CrossFade(text, 0.05f, PlayMode.StopAll);
	}

	public void PlayReload(float time)
	{
		string text = WeaponString + PoseString + "_Reload";
		animation[text].speed = animation[text].length / time;
		animation.CrossFade(text, 0.05f);
	}

	public void PlayFire()
	{
		string text = WeaponString + PoseString + "_Attack_Shot";
		animation.Stop(text);
		animation.Play(text);
	}

	public void PlayHit()
	{
		string text = WeaponString + PoseString + "_Hit_Body";
		animation[text].speed = 0.8f;
		animation.Stop(text);
		animation.CrossFade(text, 0.1f);
	}

	public void PlayRotate(string angle, string direction)
	{
		string text = WeaponString + PoseString + "_Rotate" + angle + direction;
		animation.CrossFade(text, CVars.e_movelerk, PlayMode.StopSameLayer);
	}

	public void PlayMoving()
	{
		Vector3 vector = _player.PlayerTransform.position - _lastPos;
		_lastPos = _player.PlayerTransform.position;
		vector = _player.PlayerTransform.worldToLocalMatrix * vector;
		_sumX.AddValue(0f - vector.x);   // REWRITE 4.1b-2: Godot local x is Unity's -x (strafe animation side)
		_sumY.AddValue(vector.z);
		Vector2 dir = new Vector2(_sumX.Sum / 8f, _sumY.Sum / 8f);
		float num = dir.magnitude / CW.Port.GameTime.deltaTime;
		bool flag = num < 0.01f;
		bool flag2 = !_player.Controller.IsGrounded;
		RaycastHit hitInfo = default;
		if (flag2 && _player.GetType() == typeof(EntityNetPlayer))
		{
			if (_renderer == null)
			{
				_renderer = _player.gameObject.GetComponentInChildren<Renderer>();
			}
			Vector3 lastPos = _lastPos;
			lastPos.y -= _renderer.bounds.extents.y - 0.05f;
			if (Physics.Raycast(lastPos, -Vector3.up, out hitInfo, 10.1f, PhysicsUtility.level_layers))
			{
				flag2 = hitInfo.distance > 0.2f;
			}
		}
		string text = ((!flag) ? (WalkString + DirectionString(dir)) : "_Wait");
		string text2 = WeaponString + PoseString + text;
		if (flag2)
		{
			animation[text2].speed = Mathf.Max(1f - hitInfo.distance * 0.1f, 0f) * CVars.e_move * _player.Controller.SpeedMult / 2.7f;
		}
		else if (flag)
		{
			animation[text2].speed = CVars.e_move * 0.4f;
		}
		else if (BIT.AND((int)_player.playerInfo.buffs, 524288))
		{
			animation[text2].speed = CVars.e_move * _player.Controller.SpeedMult / 2.7f;
		}
		else
		{
			animation[text2].speed = CVars.e_move * _player.Controller.SpeedMult;
		}
		animation.CrossFade(text2, 0.3f, PlayMode.StopSameLayer);
	}

	public void CallLateUpdate()
	{
		if (_player == null)
		{
			return;
		}
		PlayMoving();
		Vector3 euler = _player.Euler;
		_ = IsWait;
		if (!_player.isPlayer)
		{
			Transform spine = _player.Controller.spine;
			if (_currentAngle != euler.x)
			{
				_lastAngle = _currentAngle;
				_currentAngle = euler.x;
				_lastTime = _currentTime;
				_currentTime = CW.Port.GameTime.time;
				_timeDelta = _currentTime - _lastTime;
				_timeDelta = Mathf.Min(_timeDelta, 0.5f);
			}
			float t = (CW.Port.GameTime.time - _currentTime) / _timeDelta;
			float value = Mathf.Lerp(_lastAngle, _currentAngle, t);
			Vector3 eulerAngles = spine.eulerAngles;
			eulerAngles.z -= 90f + Godot.Mathf.Clamp(value, 210f, 330f);
			spine.eulerAngles = eulerAngles;
		}
	}
}
