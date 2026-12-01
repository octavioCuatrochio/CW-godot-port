using CW.Port;
using CW.UI;

public static class Audio2DPlayer
{
	private static AudioSource _source;

	static Audio2DPlayer()
	{
		_source = new GameObject("Audio2DPlayer").AddComponent<AudioSource>();
	}

	public static void Play(AudioClip clip)
	{
		_source.PlayOneShot(clip);
	}
}
