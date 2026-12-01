using CW.Port;
using CW.UI;

namespace UnityGUI.Forms;

internal class Text : Control
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public UiContent Content = new UiContent();

	public UiStyle Style = new UiStyle();

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.Label(Rect, Content, Style);
	}
}
