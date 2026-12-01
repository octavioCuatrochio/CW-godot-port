using System;

[Serializable]
public class RundomRange
{
	public float Min;

	public float Range;

	private bool _random;

	public float Value => (!_random) ? Min : (Min + FastRndom.Float() * Range);

	public void Init()
	{
		_random = Range > float.Epsilon;
	}
}
