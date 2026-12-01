using CW.Port;
using CW.UI;

public class SceneCameraFollow : MonoBehaviour
{
	private void Update()
	{
	}

	private static void Follow(Camera follower, Camera target)
	{
		Transform transform = target.transform;
		Transform transform2 = follower.transform;
		transform2.position = transform.position;
		transform2.rotation = transform.rotation;
	}
}
