using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/eMono")]
public class PoolableBehaviour : MonoBehaviour
{
	public virtual void OnPoolSpawn()
	{
	}

	public virtual void OnPoolDespawn()
	{
		CW.Port.Invokes.CancelInvoke(this);
		CW.Port.Routine.StopAll(this);
	}

	protected virtual void Awake()
	{
	}
}
