using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/AutoSound")]
internal class AutoSound : PoolableBehaviour
{
	public SoundType type;

	private Transform follow;

	public float Volume
	{
		set
		{
			if ((bool)audio)
			{
				audio.volume = value;
			}
		}
	}

	public override void OnPoolDespawn()
	{
		type = SoundType.none;
		base.OnPoolDespawn();
	}

	public void Follow(Transform follow)
	{
		this.follow = follow;
	}

	public void LateUpdate()
	{
		if (follow != null)
		{
			transform.position = follow.position;
		}
	}
}
