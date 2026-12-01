using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class CustomStaticBatching : MonoBehaviour
{
	private void Start()
	{
		Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
		LinkedList<GameObject> linkedList = new LinkedList<GameObject>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer.enabled && renderer.sharedMaterial != null)
			{
				GameObject value = renderer.gameObject;
				linkedList.AddLast(value);
			}
		}
		GameObject[] array = new GameObject[linkedList.Count];
		linkedList.CopyTo(array, 0);
		StaticBatchingUtility.Combine(array, gameObject);
	}
}
