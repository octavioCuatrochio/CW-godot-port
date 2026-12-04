using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/ShellManager")]
internal class ShellManager : PoolableBehaviour
{
	public ShellSoundType soundIndex;

	private static float lastSoundTime;

	public override void OnPoolSpawn()
	{
		base.OnPoolSpawn();
		CW.Port.Invokes.Invoke(this, "Change", 0.5f);
		CW.Port.Invokes.Invoke(this, "Collide", 1f);
	}

	public override void OnPoolDespawn()
	{
		rigidbody.velocity = Vector3.zero;
		gameObject.layer = LayerMask.NameToLayer("hands_render");
		base.OnPoolDespawn();
	}

	[Obfuscation(Exclude = true)]
	public void Change()
	{
		gameObject.layer = 0;
	}

	[Obfuscation(Exclude = true)]
	private void Collide()
	{
		if (lastSoundTime < (CW.Port.GameTime.realtimeSinceStartup))
		{
			if ((CameraListener.Camera.transform.position - transform.position).magnitude < 20f)
			{
				int num = Godot.Mathf.RoundToInt(Random.Range(-0.49f, (float)SingletoneForm<SoundFactory>.Instance.groundShellHit[(int)soundIndex].clips.Length - 0.51f));
				Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.groundShellHit[(int)soundIndex].clips[num], -1f, -1f);
			}
			lastSoundTime = (CW.Port.GameTime.realtimeSinceStartup) + 0.2f;
		}
		SingletoneForm<PoolManager>.Instance[name].Despawn(GetComponent<PoolItem>());
	}

	private void OnDisable()
	{
	}

	private void OnEnable()
	{
	}
}
