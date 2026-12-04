using System.Collections;
using CW.Port;
using CW.UI;

internal static class MonoExtensionMethods
{
	public static void printList(this MonoBehaviour obj, params object[] list)
	{
		string text = string.Empty;
		for (int i = 0; i < list.Length; i++)
		{
			text = string.Concat(text, list[i], (i != list.Length - 1) ? " | " : string.Empty);
		}
		MonoBehaviour.print(text);
	}

	public static async CW.Port.Routine WaitForRealTimeSeconds(this MonoBehaviour obj, float duration)
	{
		float last = (CW.Port.GameTime.realtimeSinceStartup);
		float delta = 0f;
		while (delta < duration)
		{
			delta += CW.Port.GameTime.timeScale * ((CW.Port.GameTime.realtimeSinceStartup) - last);
			last = (CW.Port.GameTime.realtimeSinceStartup);
			await CW.Port.Wait.Frame;
		}
	}
}
