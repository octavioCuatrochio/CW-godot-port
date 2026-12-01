using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/PingManager")]
internal class PingManager : SingletoneForm<PingManager>
{
	private List<PingInstance> pings = new List<PingInstance>();

	public new static void Clear()
	{
		SingletoneForm<PingManager>.Instance.pings.Clear();
	}

	public static int Ping(HostInfo hostInfo)
	{
		if (hostInfo == null)
		{
			return 99999;
		}
		for (int i = 0; i < SingletoneForm<PingManager>.Instance.pings.Count && SingletoneForm<PingManager>.Instance.pings[i].hostInfo.ForceNAT == hostInfo.ForceNAT; i++)
		{
			PingInstance pingInstance = SingletoneForm<PingManager>.Instance.pings[i];
			for (int j = 0; j < hostInfo.Ip.Length; j++)
			{
				if (SingletoneForm<PingManager>.Instance.pings[i].hostInfo.Ip.Length != hostInfo.Ip.Length)
				{
					pingInstance = null;
				}
				else if (SingletoneForm<PingManager>.Instance.pings[i].hostInfo.Ip[j] != hostInfo.Ip[j])
				{
					pingInstance = null;
				}
			}
			if (pingInstance != null)
			{
				return pingInstance.Ping;
			}
		}
		PingInstance pingInstance2 = new PingInstance(hostInfo);
		SingletoneForm<PingManager>.Instance.pings.Add(pingInstance2);
		return pingInstance2.Ping;
	}
}
