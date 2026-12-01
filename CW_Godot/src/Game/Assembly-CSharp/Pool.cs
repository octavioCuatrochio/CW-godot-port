using CW.Port;
using CW.UI;

[AddComponentMenu("Pool System/Pool")]
public class Pool : MonoBehaviour
{
	public bool autodespawn;

	public bool switchActive = true;

	public PoolItem[] objects;

	private CachedTransform cachedTransform;

	private int Balance
	{
		get
		{
			int num = 0;
			for (int i = 0; i < objects.Length; i++)
			{
				if (objects[i].itemActive)
				{
					num++;
				}
			}
			return objects.Length - num;
		}
	}

	private GameObject Next
	{
		get
		{
			if (Balance > 1)
			{
				for (int i = 0; i < objects.Length; i++)
				{
					if (!objects[i].itemActive)
					{
						if (switchActive)
						{
							objects[i].gameObject.SetActiveRecursively(state: true);
							objects[i].gameObject.active = true;
						}
						objects[i].OnPoolSpawn();
						objects[i].itemActive = true;
						return objects[i].gameObject;
					}
				}
			}
			return null;
		}
	}

	public void Expand()
	{
		if (autodespawn)
		{
			Despawn(objects[0]);
			return;
		}
		if (Balance >= 1)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Warning("Pool " + name + " growing. (Expensive cost, next size is " + (objects.Length + 2) + ")");
			}
		}
		else
		{
			CW.Port.Log.Error("Pool " + name + " can't grow. (Balance is 0)");
		}
		PoolItem[] array = new PoolItem[objects.Length + 2];
		PoolItem poolItem = null;
		for (int i = 0; i < array.Length; i++)
		{
			if (i < objects.Length)
			{
				array[i] = objects[i];
				if (!objects[i].itemActive)
				{
					poolItem = objects[i];
				}
				continue;
			}
			if (poolItem == null)
			{
				CW.Port.Log.Error("PoolItem free is null");
			}
			array[i] = ((GameObject)Object.Instantiate(poolItem.gameObject)).GetComponent<PoolItem>();
			array[i].name = name;
			Despawn(array[i]);
		}
		objects = array;
	}

	public GameObject Spawn()
	{
		if (cachedTransform == null)
		{
			cachedTransform = new CachedTransform(objects[0].transform);
		}
		GameObject next = Next;
		if ((bool)next)
		{
			return next;
		}
		Expand();
		return Next;
	}

	public void Despawn(PoolItem obj)
	{
		Utility.ChangeParent(obj.transform, transform);
		if (cachedTransform == null)
		{
			cachedTransform = new CachedTransform(objects[0].transform);
		}
		cachedTransform.Reset(obj.transform);
		obj.OnPoolDespawn();
		obj.itemActive = false;
		if (switchActive)
		{
			obj.gameObject.SetActiveRecursively(state: false);
			obj.gameObject.active = false;
		}
	}
}
