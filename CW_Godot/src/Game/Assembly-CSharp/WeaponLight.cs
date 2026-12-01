using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/WeaponLight")]
internal class WeaponLight : MonoBehaviour
{
	public void Init()
	{
		light.range = 2f + Random.value * 2f;
		light.intensity = 1f + Random.value * 1.5f;
	}
}
