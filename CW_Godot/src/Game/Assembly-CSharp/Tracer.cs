using CW.Port;
using CW.UI;

public static class Tracer
{
	private const float BulletSpeed = 150f;

	private static ParticleSystem _psFireSide;

	private static ParticleSystem _psFireFront;

	private static TracerSystem _psSmoke;

	private static ParticleSystemRenderer _psRendererFireSide;

	private static float _dt;

	public static void Initialize()
	{
		_psSmoke = DecalsAndTracersData.particles.Smoke;
		_psFireSide = DecalsAndTracersData.particles.FireSide;
		_psFireFront = DecalsAndTracersData.particles.FireFront;
		StartData.UpdateForStatic += Update;
		_psRendererFireSide = _psFireSide.GetComponent<ParticleSystemRenderer>();
	}

	private static void Update()
	{
		if (!(_psRendererFireSide == null))
		{
			_dt = CW.Port.GameTime.deltaTime;
			_psRendererFireSide.lengthScale = 5500f * _dt;
		}
	}

	public static void Create(Vector3 start, Vector3 end, byte alpha, bool doubleSpeed)
	{
		Vector3 vector = end - start;
		float magnitude = vector.magnitude;
		if (!(magnitude < 5f))
		{
			Vector3 vector2 = vector / magnitude;
			Vector3 velocity = vector2 * ((!doubleSpeed) ? 150f : 300f);
			float lifetime = magnitude * ((!doubleSpeed) ? (1f / 150f) : 0.0033333334f);
			start += vector2 * 3f;
			Color32 color = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha);
			_psFireSide.Emit(start, velocity, 0.027999999f, lifetime, color);
			_psFireFront.Emit(start, velocity, 0.04f, lifetime, color);
			_psSmoke.Add(start, end, color);
		}
	}
}
