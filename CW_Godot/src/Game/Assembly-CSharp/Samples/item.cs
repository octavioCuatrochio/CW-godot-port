namespace Samples;

internal interface item
{
	void Set(SpawnEngine e);

	int GetID();

	void OnClick();

	void Draw(CW.UI.UiDraw ui);

	void Reset();
}
