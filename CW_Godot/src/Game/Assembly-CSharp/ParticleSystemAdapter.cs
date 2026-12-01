using CW.Port;
using CW.UI;

public class ParticleSystemAdapter : MonoBehaviour
{
	public ParticleSystem ParticleSystemObject;

	public RundomRange Lifetime;

	public RundomRange Speed;

	public RundomRange Size;

	public bool RotationRandom;

	public float Rotation;

	public Color32 Color;

	private void Awake()
	{
		if (ParticleSystemObject == null)
		{
			ParticleSystemObject = particleSystem;
		}
		Lifetime.Init();
		Speed.Init();
		Size.Init();
	}

	public void Emit(Vector3 pos, Vector3 vel)
	{
		float value = Lifetime.Value;
		float value2 = Speed.Value;
		float value3 = Size.Value;
		float rotation = ((!RotationRandom) ? Rotation : FastRndom.FloatRotation());
		ParticleSystemObject.Emit(new ParticleSystem.Particle
		{
			position = pos,
			lifetime = value,
			startLifetime = value,
			velocity = vel * value2,
			randomSeed = FastRndom.Uint(),
			color = Color,
			size = value3,
			rotation = rotation
		});
	}

	public void Emit(Vector3 pos, Vector3 vel, float sizeMult)
	{
		float value = Lifetime.Value;
		float value2 = Speed.Value;
		float value3 = Size.Value;
		float rotation = ((!RotationRandom) ? Rotation : FastRndom.FloatRotation());
		value3 *= sizeMult;
		ParticleSystemObject.Emit(new ParticleSystem.Particle
		{
			position = pos,
			lifetime = value,
			startLifetime = value,
			velocity = vel * value2,
			randomSeed = FastRndom.Uint(),
			color = Color,
			size = value3,
			rotation = rotation
		});
	}
}
