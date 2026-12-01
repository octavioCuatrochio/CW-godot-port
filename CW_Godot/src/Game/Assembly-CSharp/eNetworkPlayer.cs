using System;
using CW.Net;
using CW.Port;
using CW.UI;

[Serializable]
internal class eNetworkPlayer
{
	private int? unity;

	public bool IsVirtual
	{
		get
		{
			int? networkPlayer = unity;
			return !networkPlayer.HasValue;
		}
	}

	public int owner
	{
		get
		{
			return unity.Value;
		}
		set
		{
			unity = value;
		}
	}

	public eNetworkPlayer()
	{
	}

	public eNetworkPlayer(NetMessageInfo msg)
	{
		if (msg.Sender != GameNet.ServerId)
		{
			owner = msg.Sender;
		}
	}

	public eNetworkPlayer(int player)
	{
		owner = player;
	}
}
