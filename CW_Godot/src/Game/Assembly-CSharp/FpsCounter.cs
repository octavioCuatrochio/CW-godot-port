using System;
using CW.Port;
using CW.UI;

[Serializable]
public class FpsCounter
{
	private int count;

	private float startTime;

	private int counter;

	private float deltaTime;

	private float fps;

	private float frameCount;

	private float nextUpdate;

	private float updateRate = 4f;

	public int Count => counter;

	public void Advance()
	{
		if (startTime == 0f)
		{
			startTime = (Godot.Time.GetTicksUsec() / 1e6f);
			count = 0;
		}
		if ((Godot.Time.GetTicksUsec() / 1e6f) - startTime > 1f)
		{
			counter = count;
			startTime = (Godot.Time.GetTicksUsec() / 1e6f);
			count = 0;
		}
		count++;
	}
}
