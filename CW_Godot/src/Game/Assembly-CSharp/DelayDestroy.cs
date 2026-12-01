using CW.Port;
using CW.UI;

internal class DelayDestroy : MonoBehaviour
{
	[SerializeField]
	public float Time = 1f;

	private void Start()
	{
		Object.Destroy(gameObject, Time);
	}
}
