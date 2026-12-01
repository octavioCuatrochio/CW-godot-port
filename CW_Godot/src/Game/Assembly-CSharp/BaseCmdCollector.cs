using System;

[Serializable]
internal class BaseCmdCollector : cwNetworkSerializable, ReusableClass<BaseCmdCollector>
{
	protected Balancer balancer = new Balancer();

	protected ClassArray<PlayerCmd> buffer = new ClassArray<PlayerCmd>(CVars.g_tickrate);

	protected ClassArray<PlayerCmd> cmds = new ClassArray<PlayerCmd>(CVars.g_tickrate);

	public int Count => balancer.Count;

	public int CmdsCount => cmds.Length;

	public virtual void Serialize(eNetworkStream stream)
	{
		int v = cmds.Length;
		stream.Serialize(ref v);
		for (int i = 0; i < cmds.Length; i++)
		{
			cmds[i].Serialize(stream);
		}
		cmds.Clear();
	}

	public virtual void Deserialize(eNetworkStream stream)
	{
		int v = 0;
		stream.Serialize(ref v);
		for (int i = 0; i < v; i++)
		{
			eCache.PlayerCmd.Clear();
			eCache.PlayerCmd.Deserialize(stream);
			eCache.PlayerCmd.packetLatency = eCache.PlayerCmd.packetLatency + (float)(v + CVars.s_cmdTune) / (float)CVars.g_tickrate;
			Push(eCache.PlayerCmd);
		}
	}

	public virtual void Push(PlayerCmd cmd)
	{
		cmds.Add(cmd);
		if (cmds.Length > CVars.g_tickrate)
		{
			cmds.Clear();
		}
	}

	internal ClassArray<PlayerCmd> Pop()
	{
		buffer.Clear();
		int count = balancer.Count;
		if (count == 0)
		{
			return buffer;
		}
		int num;
		for (num = 0; num < cmds.Length; num++)
		{
			buffer.Add(cmds[num]);
			cmds.RemoveAt(num);
			AdvanceTick();
			if (buffer.Length == count)
			{
				break;
			}
			num = -1;
		}
		return buffer;
	}

	public void AdvanceTick()
	{
		balancer.AdvanceTick();
	}

	public virtual void Clear()
	{
		balancer.Clear();
		buffer.Clear();
		cmds.Clear();
	}

	public virtual void Clone(BaseCmdCollector i)
	{
		balancer.Clone(i.balancer);
		buffer.Clone(i.buffer);
		cmds.Clone(i.cmds);
	}
}
