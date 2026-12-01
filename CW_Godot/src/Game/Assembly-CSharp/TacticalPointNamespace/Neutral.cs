namespace TacticalPointNamespace;

internal class Neutral : PointState
{
	private ITacticalPointState nextState;

	public Neutral(TacticalPoint point)
	{
		state = TacticalPointState.neutral;
		base.point = point;
		nextState = this;
	}

	public override void OnSet()
	{
		if (point.pointState == TacticalPointState.bear_captured)
		{
			point.AddExpForNeutralize(bear: false);
		}
		if (point.pointState == TacticalPointState.usec_captured)
		{
			point.AddExpForNeutralize(bear: true);
		}
		point.pointState = state;
	}

	private void CaptureCheck(int more, int less, ITacticalPointState moreP, ITacticalPointState lessP, int boost = 1)
	{
		if (more <= less)
		{
			return;
		}
		if (nextState == this)
		{
			nextState = moreP;
		}
		if (nextState == moreP && point.captureProgress < 1f)
		{
			point.captureProgress += point.captureStep * (float)boost;
			if (point.captureProgress >= 1f)
			{
				point.captureProgress = 1f;
				point.SetState(moreP);
				nextState = this;
			}
			point.nextPointState = moreP.State;
		}
		if (nextState == lessP && point.captureProgress <= 1f)
		{
			point.captureProgress -= point.captureStep * (float)boost;
			if (point.captureProgress <= 0f)
			{
				point.captureProgress = 0f;
				nextState = this;
				point.nextPointState = State;
			}
		}
	}

	public override void Update()
	{
		if (point.bearIn < point.playersNeeded && point.usecIn < point.playersNeeded && !point.UsecSingleCapture && !point.BearSingleCapture)
		{
			if (point.captureProgress > 0f)
			{
				point.captureProgress -= point.captureStep;
			}
			if (point.captureProgress < 0f)
			{
				point.captureProgress = 0f;
			}
		}
		else
		{
			if (point.bearIn > point.usecIn)
			{
				CaptureCheck(point.bearIn, point.usecIn, point.BearCaptured, point.UsecCaptured, point.BearBoost);
			}
			if (point.usecIn > point.bearIn)
			{
				CaptureCheck(point.usecIn, point.bearIn, point.UsecCaptured, point.BearCaptured, point.UsecBoost);
			}
		}
	}
}
