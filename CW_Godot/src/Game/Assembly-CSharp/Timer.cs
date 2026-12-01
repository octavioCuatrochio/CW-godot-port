using CW.Port;
using CW.UI;

internal class Timer
{
	private float _time = -1f;

	public float Time
	{
		get
		{
			if (_time < 0f)
			{
				return 0f;
			}
			return CW.Port.GameTime.time - _time;
		}
	}

	public bool IsStarted => _time >= 0f;

	public void Start()
	{
		_time = CW.Port.GameTime.time;
	}

	public void Stop()
	{
		_time = -1f;
	}
}
