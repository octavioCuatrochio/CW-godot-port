using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/PoolManager")]
internal class PoolManager : SingletoneForm<PoolManager>
{
	private Pool[] pools;

	private string[] names;

	public Pool this[string name]
	{
		get
		{
			for (int i = 0; i < pools.Length; i++)
			{
				if (pools[i] != null && names[i] == name)
				{
					return pools[i];
				}
			}
			CW.Port.Log.Warning("No such pool presented (" + name + ")");
			return null;
		}
	}

	public static GameObject Spawn(string name)
	{
		return SingletoneForm<PoolManager>.Instance[name].Spawn();
	}

	public static GameObject Spawn(string name, GameObject prefab, int count = 2)
	{
		for (int i = 0; i < SingletoneForm<PoolManager>.Instance.pools.Length; i++)
		{
			if (SingletoneForm<PoolManager>.Instance.names[i] == name)
			{
				return SingletoneForm<PoolManager>.Instance.pools[i].Spawn();
			}
		}
		Pool pool = new GameObject(name).AddComponent<Pool>();
		pool.transform.parent = Main.Trash;
		for (int j = 0; j < count; j++)
		{
			PoolItem poolItem = (Object.Instantiate(prefab) as GameObject).AddComponent<PoolItem>();
			poolItem.transform.parent = pool.transform;
			poolItem.gameObject.SetActive(value: false);
			poolItem.pool = pool;
			poolItem.observed = poolItem.GetComponentsInChildren<PoolableBehaviour>(includeInactive: true);
		}
		pool.objects = pool.GetComponentsInChildren<PoolItem>(includeInactive: true);
		Refresh();
		return SingletoneForm<PoolManager>.Instance[name].Spawn();
	}

	public static void Despawn(GameObject obj)
	{
		if (!(SingletoneForm<PoolManager>.Instance[obj.name] == null))
		{
			SingletoneForm<PoolManager>.Instance[obj.name].Despawn(obj.GetComponent<PoolItem>());
		}
	}

	public static void Despawn(string name, GameObject obj)
	{
		if (!(SingletoneForm<PoolManager>.Instance[name] == null))
		{
			SingletoneForm<PoolManager>.Instance[name].Despawn(obj.GetComponent<PoolItem>());
		}
	}

	public static void Refresh()
	{
		SingletoneForm<PoolManager>.Instance.pools = (Pool[])Object.FindObjectsOfType(typeof(Pool));
		SingletoneForm<PoolManager>.Instance.names = new string[SingletoneForm<PoolManager>.Instance.pools.Length];
		for (int i = 0; i < SingletoneForm<PoolManager>.Instance.names.Length; i++)
		{
			SingletoneForm<PoolManager>.Instance.names[i] = SingletoneForm<PoolManager>.Instance.pools[i].name;
		}
	}

	public override void MainInitialize()
	{
		Refresh();
		base.MainInitialize();
	}

	public override void OnLevelLoaded()
	{
		Refresh();
		base.OnLevelLoaded();
	}

	public override void OnLevelUnloaded()
	{
		Refresh();
	}
}
