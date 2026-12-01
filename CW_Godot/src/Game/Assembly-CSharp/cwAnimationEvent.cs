using System;

[Serializable]
public class cwAnimationEvent
{
	public string clipName = string.Empty;

	public string methodName = string.Empty;

	public float time;

	public override string ToString()
	{
		return clipName + " - " + methodName;
	}
}
