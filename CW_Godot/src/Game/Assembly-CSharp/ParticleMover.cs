using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/ParticleMover")]
internal class ParticleMover : PoolableBehaviour
{
	public bool randomPositionInSphere;

	public float randomPositionInSphereRadius = 1f;

	public Vector3 moveDirection = Vector3.up;

	public float speed = 1f;

	private Vector3 cachedlocalPosition;

	public override void OnPoolDespawn()
	{
		transform.localPosition = cachedlocalPosition;
		base.OnPoolDespawn();
	}

	public override void OnPoolSpawn()
	{
		if (randomPositionInSphere)
		{
			transform.localPosition = cachedlocalPosition + Random.insideUnitSphere * randomPositionInSphereRadius;
		}
		base.OnPoolSpawn();
	}

	protected override void Awake()
	{
		cachedlocalPosition = transform.localPosition;
	}

	private void Update()
	{
		transform.localPosition += moveDirection * CW.Port.GameTime.deltaTime * speed;
	}
}
