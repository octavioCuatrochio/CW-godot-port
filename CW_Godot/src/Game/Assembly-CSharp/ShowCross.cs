using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/ShowCross")]
internal class ShowCross : MonoBehaviour, CW.UI.INativeDraw
{
	private MainGUI gui;

	public void Draw(CW.UI.UiDraw ui)
	{
		if (gui == null)
		{
			gui = GameObject.Find("main").GetComponentInChildren<MainGUI>();
		}
		ui.GuiColor = new Color(1f, 1f, 1f, 0.5f);
		Utility.DrawLine(new Vector2(CW.Port.Display.width / 2, 0f), new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height), gui.black, 2);
		Utility.DrawLine(new Vector2(0f, CW.Port.Display.height / 2), new Vector2(CW.Port.Display.width, CW.Port.Display.height / 2), gui.black, 2);
	}
}
