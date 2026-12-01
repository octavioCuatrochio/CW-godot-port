using CW.Port;
using CW.UI;

namespace UnityGUI.Forms;

public abstract class Control
{
	public Rect Rect = default;

	public virtual void Draw(CW.UI.UiDraw ui)
	{
	}
}
