using System;
using CW.Net;
using CW.Port;
using CW.UI;

[Serializable]
internal class PingInstance
{
	public HostInfo hostInfo;

	private Ping ping;

	private int tempPing = 99999;

	private int serverPing = 99999;

	public int Ping
	{
		get
		{
			if (GameNet.PeerType == NetPeerType.Server)
			{
				if (hostInfo.ForceNAT)
				{
					if (ping == null)
					{
						ping = new Ping(Globals.I.databaseIP);
					}
					if (ping.isDone)
					{
						tempPing = ping.time;
					}
				}
				else
				{
					tempPing = 0;
				}
			}
			else if (GameNet.PeerType == NetPeerType.Client || GameNet.PeerType == NetPeerType.Disconnected)
			{
				if (hostInfo.ForceNAT)
				{
					if (ping == null)
					{
						ping = new Ping(Globals.I.databaseIP);
					}
					if (ping.isDone)
					{
						tempPing = Math.Min(99999, ping.time + serverPing);
					}
				}
				else
				{
					if (ping == null)
					{
						ping = new Ping(hostInfo.Ip);
					}
					if (ping.isDone)
					{
						tempPing = ping.time;
					}
				}
			}
			return tempPing;
		}
	}

	public PingInstance(HostInfo hostInfo)
	{
		this.hostInfo = hostInfo;
	}
}
