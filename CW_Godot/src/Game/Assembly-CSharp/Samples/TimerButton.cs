using CW.Port;
using CW.UI;

namespace Samples;

internal class TimerButton
{
	public Execute ex;

	private UiContent button;

	private UiContent tmpButton = new UiContent();

	public float alpha = 0.5f;

	private float x;

	private float y;

	private float time;

	private Color lastcolor;

	public TimerButton(float x, float y, UiContent button)
	{
		this.button = button;
		tmpButton.image = button.image;
		tmpButton.text = button.text;
		tmpButton.tooltip = button.tooltip;
		this.x = x;
		this.y = y;
	}

	public void Set(float t)
	{
		time = CW.Port.GameTime.time + t;
	}

	public void SetPos(float x, float y)
	{
		this.x = x;
		this.y = y;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (CW.Port.GameTime.time < time)
		{
			lastcolor = ui.GuiColor;
			ui.GuiColor = Colors.alpha(ui.GuiColor, alpha);
			tmpButton.text = button.text + " (" + (time - CW.Port.GameTime.time).ToString("F0") + ")";
		}
		if ((ui.Button(new Rect(x, y, CWGUI.p.menuButton.normal.background.width, CWGUI.p.menuButton.normal.background.height), (!(CW.Port.GameTime.time < time)) ? button : tmpButton, CWGUI.p.menuButton) || (!Peer.ClientGame.LocalPlayer.IsSpectactor && Main.UserInfo.settings.graphics.Autorespawn)) && CW.Port.GameTime.time > time && ex != null)
		{
			ex.execute();
		}
		if (CW.Port.GameTime.time < time)
		{
			ui.GuiColor = lastcolor;
		}
	}
}
