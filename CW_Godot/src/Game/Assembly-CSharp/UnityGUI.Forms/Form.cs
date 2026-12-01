using System.Collections.Generic;

namespace UnityGUI.Forms;

internal class Form : Control
{
	protected List<Control> Controls = new List<Control>();

	public void Add(Control c)
	{
		Controls.Add(c);
	}

	public void Remove(Control c)
	{
		Controls.Remove(c);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		foreach (Control control in Controls)
		{
			control.Draw(ui);
		}
	}
}
