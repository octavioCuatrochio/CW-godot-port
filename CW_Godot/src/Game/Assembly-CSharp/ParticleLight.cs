using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/ParticleLight")]
internal class ParticleLight : PoolableBehaviour
{
	public AnimationCurve range;

	public AnimationCurve alpha;

	private float time;

	private float lightRange = 1f;

	private float lightIntensity = 1f;

	public override void OnPoolDespawn()
	{
		time = 0f;
		light.range = lightRange;
		light.intensity = lightIntensity;
		base.OnPoolDespawn();
	}

	public override void OnPoolSpawn()
	{
		time = (CW.Port.GameTime.realtimeSinceStartup);
		base.OnPoolSpawn();
	}

	protected override void Awake()
	{
		lightRange = light.range;
		lightIntensity = light.intensity;
	}

	private void Update()
	{
		light.range = range.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time) * lightRange;
		light.intensity = alpha.Evaluate((CW.Port.GameTime.realtimeSinceStartup) - time) * lightIntensity;
	}
}
