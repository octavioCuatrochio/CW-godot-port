namespace BannerGUINamespace.BannerQueueNamespace;

internal interface BannerQueue
{
	void Draw(CW.UI.UiDraw ui);

	void Clear();

	void Init(float speed);

	bool Inited();

	bool Complete();
}
