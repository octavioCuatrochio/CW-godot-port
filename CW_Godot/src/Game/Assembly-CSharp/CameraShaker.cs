using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/CameraShaker")]
internal class CameraShaker : PoolableBehaviour
{
	public AnimationCurve shakeX;

	public AnimationCurve shakeY;

	public AnimationCurve shakePower;

	private BaseMoveController controller;

	[HideInInspector]
	public Vector3 pos = Vector3.zero;

	private GraphicValue timeGNAME = new GraphicValue();

	public float realTime = 1f;

	private float power;

	private Keyframe[] shakeXKeys;

	private Keyframe[] shakeYKeys;

	private Keyframe[] shakePowerKeys;

	public float JumpEuler => 0f;

	public override void OnPoolDespawn()
	{
		pos = Vector3.zero;
		timeGNAME = new GraphicValue();
		realTime = 1f;
		power = 0f;
		controller = null;
		base.OnPoolDespawn();
	}

	protected override void Awake()
	{
		shakeXKeys = shakeX.keys;
		shakeYKeys = shakeY.keys;
		shakePowerKeys = shakePower.keys;
	}

	private void OnEnable()
	{
		if (shakeXKeys == null)
		{
			shakeXKeys = shakeX.keys;
		}
		if (shakeYKeys == null)
		{
			shakeYKeys = shakeY.keys;
		}
		if (shakePowerKeys == null)
		{
			shakePowerKeys = shakePower.keys;
		}
	}

	public void InitShake(Vector3 pos)
	{
		if (controller == null)
		{
			controller = GetComponent<BaseMoveController>();
		}
		power = shakePower.Evaluate((controller.Position - pos).magnitude);
		timeGNAME.InitFastTimer(realTime, shakeXKeys[shakeXKeys.Length - 1].time);
	}

	public void InitShake(float Power)
	{
		power = shakePower.Evaluate(40f - 40f * Power * 0.8f);
		if (power > 1.7f)
		{
			power = 1.7f;
		}
		if (power < 0.2f)
		{
			power = 0.2f;
		}
		timeGNAME.InitFastTimer(realTime, shakeXKeys[shakeXKeys.Length - 1].time);
	}

	public void CustomUpdate()
	{
		if (timeGNAME.ExistTime())
		{
			pos.x = 0f - shakeX.Evaluate(timeGNAME.Get()) * power;   // REWRITE 4.1b-2: a local x offset (Unity +x is -x in Godot space)
			pos.z = shakeY.Evaluate(timeGNAME.Get()) * power;
		}
	}
}
