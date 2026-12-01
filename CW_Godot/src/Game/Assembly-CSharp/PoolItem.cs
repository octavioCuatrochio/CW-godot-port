using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Pool System/PoolItem")]
public class PoolItem : MonoBehaviour
{
	public bool autoDespawn;

	public float autoDespawnTime;

	public PoolableBehaviour[] observed;

	public Pool pool;

	public bool itemActive;

	private List<PoolItem> childs = new List<PoolItem>();

	public List<PoolItem> Childs => childs;

	public void OnPoolSpawn()
	{
		for (int i = 0; i < observed.Length; i++)
		{
			observed[i].OnPoolSpawn();
		}
		if (autoDespawn)
		{
			AutoDespawn(autoDespawnTime);
		}
	}

	public void OnPoolDespawn()
	{
		for (int i = 0; i < observed.Length; i++)
		{
			observed[i].OnPoolDespawn();
		}
		for (int j = 0; j < childs.Count; j++)
		{
			childs[j].Despawn();
		}
		childs.Clear();
		CW.Port.Invokes.CancelInvoke(this);
		CW.Port.Routine.StopAll(this);
	}

	public void AutoDespawn(float time)
	{
		CW.Port.Invokes.CancelInvoke(this, "Despawn");
		CW.Port.Invokes.Invoke(this, "Despawn", time);
	}

	[Obfuscation(Exclude = true)]
	public void Despawn()
	{
		pool.Despawn(this);
	}
}
