using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class EnemyRadarPosition : Alpha
{
	private EntityNetPlayer enemy;

	private Vector3 position = Vector3.zero;

	private int weapon = 127;

	private bool mod;

	public EntityNetPlayer Enemy => enemy;

	public Vector3 Position => position;

	public int Weapon => weapon;

	public bool Mod => mod;

	public EnemyRadarPosition(int ID)
	{
		Once(0.2f, 0.2f, 0.5f);
		for (int i = 0; i < Peer.ClientGame.AllPlayers.Count; i++)
		{
			if ((int)Peer.ClientGame.AllPlayers[i].ID == ID)
			{
				enemy = Peer.ClientGame.AllPlayers[i];
			}
		}
		if ((bool)enemy)
		{
			position = enemy.Position;
			if (enemy.IsAlive && enemy.Ammo != null && enemy.Ammo.CurrentWeapon != null && enemy.Ammo.weaponEquiped && Main.UserInfo.skillUnlocked(Skills.att2))
			{
				weapon = (int)enemy.Ammo.CurrentWeapon.type;
				mod = enemy.Ammo.CurrentWeapon.state.isMod;
			}
		}
	}

	public void UpdatePosition()
	{
		if ((bool)enemy)
		{
			position = enemy.Position;
		}
	}
}
