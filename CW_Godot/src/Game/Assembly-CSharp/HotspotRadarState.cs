using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class HotspotRadarState : Alpha
{
	private readonly Vector3 _position = Vector3.zero;

	private readonly eTimer _timer = new eTimer();

	public float Distance { get; private set; }

	public EntityNetPlayer Enemy { get; private set; }

	public Vector3 Position => _position;

	public float Elapsed => _timer.Elapsed;

	public HotspotRadarState(int id, float distance)
	{
		_timer.Start();
		Once(0.1f, 1f + CW.Port.Random.value, 0.1f);
		foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
		{
			if ((int)allPlayer.ID == id)
			{
				Enemy = allPlayer;
			}
		}
		if (!Enemy)
		{
			return;
		}
		_position = Enemy.Position;
		if (Enemy.IsAlive && Enemy.Ammo.weaponEquiped)
		{
			ClientWeapon clientWeapon = Enemy.Ammo.CurrentWeapon as ClientWeapon;
			if ((bool)clientWeapon && (bool)clientWeapon.BulletHolder)
			{
				_position = clientWeapon.BulletHolder.position;
			}
		}
		Distance = distance;
	}
}
