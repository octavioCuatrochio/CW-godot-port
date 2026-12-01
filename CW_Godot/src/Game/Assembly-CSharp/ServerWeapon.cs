using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerWeapon")]
internal class ServerWeapon : BaseWeapon
{
	protected override void OnFire()
	{
		(player as ServerNetPlayer).UserInfo.weaponsStates[(int)type].repair_info = state.repair_info;
		base.OnFire();
	}
}
