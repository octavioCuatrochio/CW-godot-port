internal class EntityCmdCollector : BaseCmdCollector
{
	public PlayerCmd lastCmd = new PlayerCmd();

	private int compressButtons;

	public override void Deserialize(eNetworkStream stream)
	{
		compressButtons = 0;
		int v = 0;
		stream.Serialize(ref v);
		for (int i = 0; i < v; i++)
		{
			eCache.PlayerCmd.Clear();
			eCache.PlayerCmd.Deserialize(stream);
			eCache.PlayerCmd.packetLatency = eCache.PlayerCmd.packetLatency + (float)(v + CVars.s_cmdTune) / (float)CVars.g_tickrate;
			compressButtons |= eCache.PlayerCmd.buttons;
			lastCmd.Clone(eCache.PlayerCmd);
		}
		lastCmd.buttons = compressButtons;
	}
}
