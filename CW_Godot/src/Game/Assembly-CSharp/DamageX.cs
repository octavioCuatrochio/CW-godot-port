using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/DamageX")]
internal class DamageX : MonoBehaviour
{
	public float X = 1f;

	[HideInInspector]
	public BaseNetPlayer player;

	[HideInInspector]
	public bool Armor;

	public void Restore()
	{
	}

	public void ShowDebug()
	{
		CW.Port.Log.Info("Hitted" + player.playerInfo.Nick + " to  " + gameObject.name);
	}
}
