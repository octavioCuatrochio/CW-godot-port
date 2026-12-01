using CW.Port;
using CW.UI;

public class SingletoneComponent<T> : PoolableBehaviour, Initializable, Singletone<T> where T : Component
{
	protected static T instance;

	/// the instance without the "not found" log of Instance (native UI polls it every frame)
	internal static T InstanceOrNull => instance;

	public static T Instance
	{
		get
		{
			if (instance != null)
			{
				return instance;
			}
			instance = (T)Object.FindObjectOfType(typeof(T));
			if (instance == null)
			{
				CW.Port.Log.Info(typeof(T).Name + " instance not found.");
			}
			return instance;
		}
	}

	public void Initialize()
	{
		instance = this as T;
	}
}
