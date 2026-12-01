using System;

[Serializable]
internal class EntityPacket : cwTime, ReusableClass<EntityPacket>
{
	public PlayerInfo playerInfo = new PlayerInfo();

	public MoveState moveState = new MoveState();

	public AmmoState ammoState = new AmmoState();

	public float Time { get; set; }

	public void Clear()
	{
		playerInfo.Clear();
		moveState.Clear();
		ammoState.Clear();
		Time = 0f;
	}

	public void Clone(EntityPacket i)
	{
		playerInfo.Clone(i.playerInfo);
		moveState.Clone(i.moveState);
		ammoState.Clone(i.ammoState);
		Time = i.Time;
	}
}
