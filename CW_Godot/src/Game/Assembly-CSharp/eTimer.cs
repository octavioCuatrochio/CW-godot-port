using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class eTimer
{
	private bool enabled;

	private float startTime;

	public float Elapsed => (!enabled) ? 0f : ((CW.Port.GameTime.realtimeSinceStartup) - startTime);

	public bool Enabled => enabled;

	public bool Disabled => !Enabled;

	public void Start()
	{
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		enabled = true;
	}

	public void Stop()
	{
		enabled = false;
	}
}
