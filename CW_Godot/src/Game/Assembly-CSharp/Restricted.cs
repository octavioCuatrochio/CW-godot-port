using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/Restricted")]
internal class Restricted : MonoBehaviour
{
	private void Awake()
	{
		if (renderer != null)
		{
			renderer.enabled = false;
		}
	}

}
