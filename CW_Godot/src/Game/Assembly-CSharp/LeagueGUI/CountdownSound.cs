namespace LeagueGUI;

internal class CountdownSound
{
	private int _previousTime;

	public void Play(int time)
	{
		if (time <= 10 && time >= 0 && _previousTime != time)
		{
			Audio.Play(LeagueWindow.I.TimerClip);
			_previousTime = time;
		}
	}
}
