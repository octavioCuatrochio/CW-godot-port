using System;
using System.Collections.Generic;

[Serializable]
internal class ServerCmdCollector : BaseCmdCollector
{
	protected ClassArray<PlayerCmd> allcmds = new ClassArray<PlayerCmd>(CVars.g_tickrate);

	private SortedList<int, int> numberID = new SortedList<int, int>();

	public int debugCount;

	public override void Serialize(eNetworkStream stream)
	{
		buffer.Clear();
		int v = 0;
		if (stream.ID != IDUtil.NoID)
		{
			if (numberID.IndexOfKey(stream.ID) == -1)
			{
				numberID.Add(stream.ID, -1);
			}
			int num = numberID[stream.ID];
			int length = allcmds.Length;
			for (int i = 0; i < length; i++)
			{
				PlayerCmd playerCmd = allcmds[i];
				if (playerCmd.number > num)
				{
					buffer.Add(playerCmd);
				}
			}
			v = buffer.Length;
			if (v != 0)
			{
				numberID[stream.ID] = buffer[buffer.Length - 1].number;
			}
		}
		debugCount = v;
		stream.Serialize(ref v);
		for (int j = 0; j < v; j++)
		{
			buffer[j].Serialize(stream);
		}
	}

	public override void Push(PlayerCmd cmd)
	{
		base.Push(cmd);
		allcmds.Add(cmd);
		if (cmds.Length == 0)
		{
			allcmds.Clear();
		}
	}

	public override void Clear()
	{
		base.Clear();
		allcmds.Clear();
	}

	public override void Clone(BaseCmdCollector i)
	{
		base.Clone(i);
		allcmds.Clone((i as ServerCmdCollector).allcmds);
	}
}
