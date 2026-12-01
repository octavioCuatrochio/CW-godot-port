using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/LowerRightPoint")]
internal class LowerRightPoint : MonoBehaviour
{
	private void Awake()
	{
		renderer.enabled = false;
	}
}
