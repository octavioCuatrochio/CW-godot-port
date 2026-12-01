using System;
using System.Collections;
using System.Reflection;
using CW.Net;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/eNetwork")]
internal class eNetwork : SingletoneForm<eNetwork>
{
	public static string password = string.Empty;

	public static void RPC(string name, eNetworkPlayer player, params object[] args)
	{
		if (player.IsVirtual)
		{
			CW.Port.Routine.Start(SingletoneForm<eNetwork>.Instance, SingletoneForm<eNetwork>.Instance.RPC_localcall(name, SingletoneForm<Peer>.Instance.GetComponent<NetView>().ViewId, args));
			return;
		}
		try
		{
			for (int i = 0; i < GameNet.Connections.Length; i++)
			{
				if (GameNet.Connections[i] == player.owner)
				{
					SingletoneForm<Peer>.Instance.GetComponent<NetView>().RPC(name, player.owner, args);
				}
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	private async CW.Port.Routine RPC_localcall(string name, NetViewId reciever, params object[] args)
	{
		PoolableBehaviour external_reciever = SingletoneForm<Peer>.Instance;
		MethodInfo method = external_reciever.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		try
		{
			method.Invoke(external_reciever, args);
		}
		catch (Exception ex)
		{
			Exception e = ex;
			Console.exception(e);
		}
		await CW.Port.Wait.Frame;
	}

	public static void DisableAllGroups(int player)
	{
		SetReceivingEnabled(player, 0, enabled: true);
		SetSendingEnabled(player, 0, enabled: true);
	}

	public static void SetSendingEnabled(int player, int group, bool enabled)
	{
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (player == GameNet.Connections[i])
			{
				GameNet.SetSendingEnabled(player, group, enabled);
			}
		}
	}

	public static void SetReceivingEnabled(int player, int group, bool enabled)
	{
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (player == GameNet.Connections[i])
			{
				GameNet.SetReceivingEnabled(player, group, enabled);
			}
		}
	}

	public static int Ping(eNetworkPlayer player)
	{
		if (player.IsVirtual)
		{
			return (int)CVars.n_ping;
		}
		return GameNet.GetAveragePing(player.owner);
	}

	public static bool PlayerConnected(eNetworkPlayer player)
	{
		if (player.IsVirtual)
		{
			return true;
		}
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (GameNet.Connections[i] == player.owner)
			{
				return true;
			}
		}
		return false;
	}

	public static NetError Connect(HostInfo hostInfo)
	{
		NetError networkConnectionError = NetError.NoError;
		if (hostInfo.ForceNAT)
		{
			return GameNet.ConnectGuid(hostInfo.GUID);
		}
		return GameNet.Connect(hostInfo.Ip, hostInfo.Port);
	}

	public static NetError Connect(string Ip, int port)
	{
		return GameNet.Connect(Ip, port);
	}

	/// legacy: the host's own protocol (HostInfo.IsLegacy): RakNet + PhysX, or ENet + Jolt
	public static NetError Connect(string Ip, int port, bool legacy)
	{
		return GameNet.Connect(Ip, port, legacy);
	}

	public static void CloseConnection(eNetworkPlayer player, string title = "", string reason = "")
	{
		if (Peer.PeerType != NetPeerType.Server)
		{
			return;
		}
		if (player.IsVirtual)
		{
			Peer.Disconnect(unloadAll: true);
			EventFactory.Call("ShowInterface");
			if (string.IsNullOrEmpty(title))
			{
				title = Language.Connection;
			}
			if (string.IsNullOrEmpty(reason))
			{
				reason = Language.ServerDisconnetProfileLoadError;
			}
			Utility.ShowDisconnectReason(title, reason);
			return;
		}
		try
		{
			for (int i = 0; i < GameNet.Connections.Length; i++)
			{
				if (GameNet.Connections[i] == player.owner)
				{
					GameNet.CloseConnection(player.owner, sendDisconnectionNotification: true);
					break;
				}
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public static void CloseAllConnections()
	{
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			GameNet.CloseConnection(GameNet.Connections[i], sendDisconnectionNotification: true);
		}
	}

	public static void Disconnect()
	{
		password = string.Empty;
		GameNet.Disconnect();
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		base.MainInitialize();
	}

	public override void OnDisconnect()
	{
		CW.Port.Routine.StopAll(this);
		base.OnDisconnect();
	}
}
