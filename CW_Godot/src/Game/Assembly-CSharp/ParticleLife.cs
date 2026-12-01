using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/ParticleLife")]
internal class ParticleLife : PoolableBehaviour
{
	public bool fourTextures;

	public bool randomRotation;

	public float minScale = 1f;

	public float maxScale = 1f;

	public AnimationCurve alpha = new AnimationCurve();

	public int lifeTime;

	private Quaternion cachedLocalrotation;

	private Vector3 cachedLocalScale;

	private GraphicValue gr = new GraphicValue();

	private Keyframe[] alphaKeys;

	public float LifeTime => (float)lifeTime + alphaKeys[alphaKeys.Length - 1].time;

	public override void OnPoolDespawn()
	{
		if ((bool)renderer)
		{
			renderer.material.color = Colors.alpha(renderer.material.color, 1f);
		}
		gr = new GraphicValue();
		enabled = false;
		base.OnPoolDespawn();
	}

	public override void OnPoolSpawn()
	{
		CW.Port.Invokes.CancelInvoke(this);
		CW.Port.Invokes.Invoke(this, "StartFade", lifeTime);
		GetComponent<PoolItem>().AutoDespawn((float)lifeTime + alphaKeys[alphaKeys.Length - 1].time);
		if (fourTextures)
		{
			renderer.material.mainTextureOffset = new Vector2((float)(int)(Random.value * 2f) * 0.5f, (float)(int)(Random.value * 2f) * 0.5f);
			renderer.material.mainTextureScale = new Vector2(0.5f, 0.5f);
		}
		if (randomRotation)
		{
			transform.localRotation = cachedLocalrotation * Quaternion.AngleAxis(Random.value * 360f, new Vector3(0f, 0f, 1f));
		}
		transform.localScale = cachedLocalScale * (minScale + (maxScale - minScale) * Random.value);
		base.OnPoolSpawn();
	}

	protected override void Awake()
	{
		cachedLocalrotation = transform.localRotation;
		cachedLocalScale = transform.localScale;
		alphaKeys = alpha.keys;
	}

	private void OnEnable()
	{
		if (alphaKeys == null)
		{
			alphaKeys = alpha.keys;
		}
	}

	[Obfuscation(Exclude = true)]
	private void StartFade()
	{
		gr.InitTimer(alphaKeys[alphaKeys.Length - 1].time);
		enabled = true;
	}

	private void Update()
	{
		if ((bool)renderer)
		{
			renderer.material.color = Colors.alpha(renderer.material.color, alpha.Evaluate(gr.Get()));
		}
	}
}
