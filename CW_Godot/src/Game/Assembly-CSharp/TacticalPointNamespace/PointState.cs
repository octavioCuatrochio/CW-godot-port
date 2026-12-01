namespace TacticalPointNamespace;

internal abstract class PointState : ITacticalPointState
{
	public TacticalPointState state;

	protected TacticalPoint point;

	public TacticalPointState State => state;

	public virtual void Update()
	{
	}

	public virtual void OnSet()
	{
	}
}
