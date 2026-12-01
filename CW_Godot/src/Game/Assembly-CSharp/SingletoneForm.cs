using CW.Port;
using CW.UI;

public class SingletoneForm<T> : Form, Initializable, Singletone<T> where T : Component
{
	protected static T instance;

	public static T Instance
	{
		get
		{
			if (instance == null)
			{
				instance = (T)Object.FindObjectOfType(typeof(T));
				if (instance == null)
				{
					CW.Port.Log.Info(typeof(T).Name + " instance not found.");
				}
			}
			return instance;
		}
	}

	public void Initialize()
	{
		instance = this as T;
	}
}
