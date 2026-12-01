using CW.Port;
using CW.UI;

internal class CollisionDetector : MonoBehaviour
{
	private const string TriggersLayerName = "triggers";

	public bool IsCollides;

	private int _triggersLayer;

	private void Start()
	{
		_triggersLayer = LayerMask.NameToLayer("triggers");
	}

	private void OnTriggerEnter(Collider collider)
	{
		GameObject gameObject = collider.gameObject;
		if (!(base.gameObject == gameObject) && gameObject.layer != _triggersLayer)
		{
			IsCollides = true;
		}
	}

	private void OnTriggerExit(Collider collider)
	{
		GameObject gameObject = collider.gameObject;
		if (!(base.gameObject == gameObject) && gameObject.layer != _triggersLayer)
		{
			IsCollides = false;
		}
	}
}
