using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/ShadowZone")]
public class ShadowZone : MonoBehaviour
{
	private void Awake()
	{
		gameObject.layer = LayerMask.NameToLayer("shadow_zones");
	}

}
