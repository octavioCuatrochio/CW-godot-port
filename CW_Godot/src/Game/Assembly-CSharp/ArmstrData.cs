using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class ArmstrData
{
	public AudioClip ready;

	public Texture2D tex_big;

	public Texture2D tex_small;

	public Texture2D tex_verysmall;

	[HideInInspector]
	public Alpha window = new Alpha();
}
