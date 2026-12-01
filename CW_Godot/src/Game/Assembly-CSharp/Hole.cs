using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/Hole")]
internal class Hole : PoolableBehaviour
{
	public override void OnPoolDespawn()
	{
		PoolItem[] componentsInChildren = gameObject.GetComponentsInChildren<PoolItem>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			SingletoneForm<PoolManager>.Instance[componentsInChildren[i].name].Despawn(componentsInChildren[i]);
		}
		base.OnPoolDespawn();
	}
}
