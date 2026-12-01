using CW.Port;
using CW.UI;

namespace UnityGUI.Forms;

internal class Image : Control
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture texture;

	protected ScaleMode scaleMode = ScaleMode.ScaleToFit;

	protected bool alpha = true;

	public override void Draw(CW.UI.UiDraw ui)
	{
		if (texture != null)
		{
			ui.DrawTexture(Rect, texture, ScaleMode.ScaleToFit, alpha);
		}
	}
}
