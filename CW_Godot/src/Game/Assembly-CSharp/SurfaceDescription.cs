using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
public class SurfaceDescription
{
	public SurfaceType type;

	public string prefabName = string.Empty;

	public List<AudioClip> sounds = new List<AudioClip>();

	public List<AudioClip> walkSounds = new List<AudioClip>();

	public List<ScrapDescription> scraps = new List<ScrapDescription>();

	public float minCount;

	public float maxCount = 1f;

	public string[] particlesNames = new string[0];

	public string effectReplacerName = string.Empty;
}
