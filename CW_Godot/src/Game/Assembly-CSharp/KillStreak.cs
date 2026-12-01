using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class KillStreak
{
	public string tempName = string.Empty;

	public KillStreakEnum type;

	public Texture2D texture;

	public AudioClip clip;
}
