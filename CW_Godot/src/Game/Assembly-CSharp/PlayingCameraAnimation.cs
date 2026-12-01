using System;

[Serializable]
internal class PlayingCameraAnimation
{
	private CameraAnimation track;

	private eTimer duration;

	private float maxTime = -1f;

	private float lastTime = -1f;

	public bool Ended => duration.Elapsed > maxTime;

	public PlayingCameraAnimation(CameraAnimation track)
	{
		this.track = track;
		for (int i = 0; i < track.animations.Length; i++)
		{
			if (maxTime < track.animations[i].MaxTime)
			{
				maxTime = track.animations[i].MaxTime;
			}
		}
		maxTime *= 1.5f;
		duration = new eTimer();
		duration.Start();
	}

	public void Start()
	{
		duration.Start();
	}

	public void ResetTransform()
	{
		track.ResetTransform();
	}

	public void Evalute()
	{
		track.Evalute(lastTime, duration.Elapsed);
		lastTime = duration.Elapsed;
	}
}
