using System.Collections;
using CW.Port;
using CW.UI;

internal class CoroutineRunner : MonoBehaviour
{
	private static CoroutineRunner _instance;

	internal static void RunCoroutine(CW.Port.Routine coroutine)
	{
		if (_instance == null)
		{
			_instance = new GameObject("CoroutineRunner").AddComponent<CoroutineRunner>();
		}
		CW.Port.Routine.Start(_instance, coroutine);
	}
}
