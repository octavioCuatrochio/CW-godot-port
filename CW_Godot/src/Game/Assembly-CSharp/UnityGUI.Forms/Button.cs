using System;
using CW.Port;
using CW.UI;

namespace UnityGUI.Forms;

internal class Button : Control
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public UiContent content = new UiContent();

	public UiStyle style = new UiStyle();

	public event EventHandler click;

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (ui.Button(Rect, content, style) && click != null)
		{
			click(this, new EventArgs());
		}
	}
}
