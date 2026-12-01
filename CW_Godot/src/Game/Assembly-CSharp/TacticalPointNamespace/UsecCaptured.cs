namespace TacticalPointNamespace;

internal class UsecCaptured : PointState
{
	public UsecCaptured(TacticalPoint point)
	{
		base.point = point;
		state = TacticalPointState.usec_captured;
	}

	public override void OnSet()
	{
		point.pointState = state;
		Peer.ServerGame.EventMessage(string.Empty, ChatInfo.notify_message, Language.Point + " " + point.Name + " " + Language.PointUsecCaptured);
		point.AddExpForCapture();
	}

	public override void Update()
	{
		if ((point.bearIn < point.usecIn || point.bearIn == 0) && !point.BearSingleCapture)
		{
			if (point.captureProgress < 1f)
			{
				point.captureProgress += point.captureStep * (float)point.UsecBoost;
			}
			if (point.captureProgress > 1f)
			{
				point.captureProgress = 1f;
			}
		}
		if (point.bearIn > point.usecIn && (point.bearIn >= point.playersNeeded || point.BearSingleCapture) && !(point.captureProgress <= 0f))
		{
			point.captureProgress -= 2f * point.captureStep * (float)point.BearBoost;
			if (!(point.captureProgress > 0f))
			{
				point.captureProgress = 0f;
				point.SetState(point.Neutral);
			}
		}
	}
}
