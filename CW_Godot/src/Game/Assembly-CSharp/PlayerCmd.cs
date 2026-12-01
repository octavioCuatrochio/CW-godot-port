using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class PlayerCmd : cwNetworkSerializable, ReusableClass<PlayerCmd>
{
	public int number = IDUtil.NoID;

	public int buttons;

	public int CheatButtons;

	public float halfPing;

	public float packetLatency;

	public Vector3 euler = Vector3.zero;

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref number);
		stream.Serialize(ref euler);
		stream.Serialize(ref buttons);
		stream.Serialize(ref CheatButtons);
		stream.Serialize(ref halfPing);
		packetLatency = halfPing + stream.halfPing;
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref number);
		stream.Serialize(ref euler);
		stream.Serialize(ref buttons);
		stream.Serialize(ref CheatButtons);
		stream.Serialize(ref halfPing);
	}

	public void Clear()
	{
		number = 0;
		buttons = 0;
		CheatButtons = 0;
		halfPing = 0f;
		packetLatency = 0f;
		euler = Vector3.zero;
	}

	public void Clone(PlayerCmd i)
	{
		number = i.number;
		buttons = i.buttons;
		CheatButtons = i.CheatButtons;
		halfPing = i.halfPing;
		packetLatency = i.packetLatency;
		euler = i.euler;
	}
}
