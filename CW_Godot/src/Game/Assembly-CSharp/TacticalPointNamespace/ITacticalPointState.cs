namespace TacticalPointNamespace;

internal interface ITacticalPointState
{
	TacticalPointState State { get; }

	void Update();

	void OnSet();
}
