using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class eTimer
{
	private bool enabled;

	private float startTime;

	public float Elapsed => (!enabled) ? 0f : ((Godot.Time.GetTicksUsec() / 1e6f) - startTime);

	public bool Enabled => enabled;

	public bool Disabled => !Enabled;

	public void Start()
	{
		startTime = (Godot.Time.GetTicksUsec() / 1e6f);
		enabled = true;
	}

	public void Stop()
	{
		enabled = false;
	}
}
