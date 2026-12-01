namespace TacticalPointNamespace;

internal class BearCaptured : PointState
{
	public BearCaptured(TacticalPoint point)
	{
		base.point = point;
		state = TacticalPointState.bear_captured;
	}

	public override void OnSet()
	{
		point.pointState = state;
		Peer.ServerGame.EventMessage(string.Empty, ChatInfo.notify_message, Language.Point + " " + point.Name + " " + Language.PointBearCaptured);
		point.AddExpForCapture();
	}

	public override void Update()
	{
		if ((point.bearIn > point.usecIn || point.usecIn == 0) && !point.BearSingleCapture)
		{
			if (point.captureProgress < 1f)
			{
				point.captureProgress += point.captureStep * (float)point.BearBoost;
			}
			if (point.captureProgress > 1f)
			{
				point.captureProgress = 1f;
			}
		}
		if (point.bearIn < point.usecIn && (point.usecIn >= point.playersNeeded || point.UsecSingleCapture) && !(point.captureProgress <= 0f))
		{
			point.captureProgress -= 2f * point.captureStep * (float)point.UsecBoost;
			if (!(point.captureProgress > 0f))
			{
				point.captureProgress = 0f;
				point.SetState(point.Neutral);
			}
		}
	}
}
