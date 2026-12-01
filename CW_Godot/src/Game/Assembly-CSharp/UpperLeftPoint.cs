using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/UpperLeftPoint")]
internal class UpperLeftPoint : MonoBehaviour
{
	private void Awake()
	{
		renderer.enabled = false;
	}
}
