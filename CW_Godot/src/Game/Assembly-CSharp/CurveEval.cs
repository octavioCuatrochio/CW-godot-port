using CW.Port;
using CW.UI;

internal class CurveEval
{
	private readonly AnimationCurve _moveCurve;

	private bool _invert;

	private float _time;

	public float Speed = 1f;

	public float Value => (!_invert) ? _moveCurve.Evaluate((CW.Port.GameTime.time - _time) * Speed) : (1f - _moveCurve.Evaluate((CW.Port.GameTime.time - _time) * Speed));

	public CurveEval(AnimationCurve c)
	{
		_moveCurve = c;
	}

	public void Start(bool invert = false)
	{
		_time = CW.Port.GameTime.time;
		_invert = invert;
	}
}
