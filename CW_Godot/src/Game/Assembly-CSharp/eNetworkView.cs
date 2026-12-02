using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CW.Net;
using CW.Port;
using CW.UI;

[Serializable]
internal class eNetworkView : PoolableBehaviour
{
	private eNetworkPlayer player;

	private NetView cached_view;

	private eNetworkView cached_destiny;

	private NetViewId cached_viewID;

	private NetSync cached_stateSynchronization;

	private int cached_group;

	private Component cached_observed;

	private bool cached_isMine;

	private float cached_sendRate;

	[NonSerialized]
	private List<ListStream> packets = new List<ListStream>();

	public eObserved Observed => observed as eObserved;

	public eNetworkPlayer owner
	{
		get
		{
			return player;
		}
		set
		{
			player = value;
			if (!player.IsVirtual)
			{
				cached_view = gameObject.AddComponent<NetView>();
			}
		}
	}

	public bool IsVirtual => player.IsVirtual;

	public NetView view => cached_view;

	public NetViewId viewID
	{
		get
		{
			if (IsVirtual)
			{
				return cached_viewID;
			}
			return view.ViewId;
		}
		set
		{
			if (IsVirtual)
			{
				cached_viewID = value;
			}
			else
			{
				view.ViewId = value;
			}
		}
	}

	public int group
	{
		get
		{
			if (player.IsVirtual)
			{
				return cached_group;
			}
			return cached_view.Group;
		}
		set
		{
			if (player.IsVirtual)
			{
				cached_group = value;
			}
			else
			{
				cached_view.Group = value;
			}
		}
	}

	public NetSync stateSynchronization
	{
		get
		{
			if (IsVirtual)
			{
				return cached_stateSynchronization;
			}
			return cached_view.StateSync;
		}
		set
		{
			if (IsVirtual)
			{
				cached_stateSynchronization = value;
			}
			else
			{
				cached_view.StateSync = value;
			}
		}
	}

	public Component observed
	{
		get
		{
			if (IsVirtual)
			{
				return cached_observed;
			}
			return cached_view.Observed;
		}
		set
		{
			if (IsVirtual)
			{
				cached_observed = value;
			}
			else
			{
				cached_view.Observed = value;
			}
		}
	}

	public bool isMine
	{
		get
		{
			if (IsVirtual)
			{
				return cached_isMine;
			}
			return view.IsMine;
		}
		set
		{
			if (IsVirtual)
			{
				cached_isMine = value;
				OnEnable();
			}
		}
	}

	public float sendRate
	{
		set
		{
			if (IsVirtual)
			{
				cached_sendRate = value;
			}
		}
	}

	public eNetworkView Destiny
	{
		get
		{
			if (cached_destiny == null)
			{
				eNetworkView[] array = (eNetworkView[])CW.Port.Object.FindObjectsOfType(typeof(eNetworkView));
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i].viewID == viewID && array[i].isMine)
					{
						cached_destiny = array[i];
						break;
					}
				}
			}
			return cached_destiny;
		}
	}

	public void RPC(string name, NetViewId reciever, params object[] args)
	{
		if (IsVirtual)
		{
			CW.Port.Routine.Start(this, RPC_loopback(name, reciever, args));
			return;
		}
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (GameNet.Connections[i] == reciever.Owner)
			{
				cached_view.RPC(name, reciever.Owner, args);
			}
		}
	}

	private async CW.Port.Routine RPC_loopback(string name, NetViewId reciever, params object[] args)
	{
		await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(CVars.n_ping / 2f));
		try
		{
			MethodInfo method = Destiny.observed.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			method.Invoke(Destiny.observed, args);
			return;
		}
		catch (Exception ex)
		{
			Exception e = ex;
			Console.exception(new Exception("failed method: " + name, e));
		}
		CW.Port.Log.Warning("No virtual recievers (" + name + ")");
	}

	public void Disable()
	{
		if (!IsVirtual)
		{
			for (int i = 0; i < GameNet.Connections.Length; i++)
			{
				view.SetScope(GameNet.Connections[i], relevancy: false);
			}
		}
	}

	public void Enable(int reciever)
	{
		if (IsVirtual)
		{
			return;
		}
		for (int i = 0; i < GameNet.Connections.Length; i++)
		{
			if (GameNet.Connections[i] == owner.owner)
			{
				cached_view.SetScope(owner.owner, relevancy: true);
			}
			if (GameNet.Connections[i] == reciever)
			{
				cached_view.SetScope(reciever, relevancy: true);
			}
		}
	}

	private ListStream Send(ListStream packet)
	{
		packet.timestamp = GameNet.Time;
		packets.Add(packet);
		return packet;
	}

	private async CW.Port.Routine SendLoop()
	{
		while (true)
		{
			await CW.Port.Routine.Start(this, this.WaitForRealTimeSeconds(1f / cached_sendRate));
			Observed.OnNetworkEvent(new eNetworkStream(Observed.GetUpdateType(), Send(new ListStream(isReading: false))));
		}
	}

	private ListStream Recieve()
	{
		for (int i = 0; i < Destiny.packets.Count; i++)
		{
			if (GameNet.Time - Destiny.packets[i].timestamp >= (double)CVars.n_ping / 2.0)
			{
				ListStream listStream = Destiny.packets[i];
				listStream.isReading = true;
				Destiny.packets.RemoveAt(i);
				i = -1;
				if (CVars.n_lossage == 0f || !(CW.Port.Random.value > 1f - CVars.n_lossage))
				{
					return listStream;
				}
			}
		}
		return null;
	}

	private async CW.Port.Routine RecieveLoop()
	{
		while (true)
		{
			await CW.Port.Wait.Frame;
			while (Destiny == null)
			{
				await CW.Port.Wait.Seconds(1f);
			}
			for (ListStream packet = Recieve(); packet != null; packet = Recieve())
			{
				Observed.OnNetworkEvent(new eNetworkStream(packet));
			}
		}
	}

	private void OnEnable()
	{
		// a server-side bot has no client: nothing reads its loopback packets (they would pile up forever)
		if (cached_observed is ServerNetPlayer { IsBot: true })
		{
			CW.Port.Routine.StopAll(this);
			return;
		}
		if (player != null && IsVirtual)
		{
			CW.Port.Routine.StopAll(this);
			if (cached_isMine)
			{
				CW.Port.Routine.Start(this, SendLoop());
			}
			else
			{
				CW.Port.Routine.Start(this, RecieveLoop());
			}
		}
	}
}
