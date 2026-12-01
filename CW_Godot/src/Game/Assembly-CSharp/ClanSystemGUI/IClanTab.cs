using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal interface IClanTab
{
	void SetRect(Rect rect);

	void OnStart();

	void Draw(CW.UI.UiDraw ui);

	void OnDrawButton();

	void OnUpdate();
}
