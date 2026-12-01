using System;

[Serializable]
internal class TrainingKey
{
	public UKeyCode[] keys;

	public bool[] values;

	public string description;

	private bool bTaskEnd;

	public bool isTimered;

	private eTimer Timer = new eTimer();

	public void TimerOn()
	{
		if (isTimered)
		{
			Timer.Start();
		}
	}

	public void TimerOff()
	{
		if (isTimered)
		{
			Timer.Stop();
		}
	}

	public float TimerElapsed()
	{
		if (isTimered)
		{
			return Timer.Elapsed;
		}
		return 0f;
	}

	public bool isTimerEnabled()
	{
		return Timer.Enabled;
	}

	public void SetTaskEnd()
	{
		bTaskEnd = true;
	}

	public bool TaskEnd()
	{
		return bTaskEnd;
	}

	public void Click(int Index)
	{
		if (Index >= values.Length || values[Index])
		{
			return;
		}
		values[Index] = true;
		bTaskEnd = true;
		for (int i = 0; i < values.Length; i++)
		{
			if (!values[i])
			{
				bTaskEnd = false;
			}
		}
	}
}
