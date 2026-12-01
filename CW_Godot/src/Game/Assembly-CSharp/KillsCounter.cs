using CW.Port;
using CW.UI;

internal class KillsCounter
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private PlayerInfo info;

	public KillsCounter(PlayerInfo info)
	{
		this.info = info;
	}

	public void DrawKills(float x, float y)
	{
		ui.TextLabel(new Rect(x, y, 50f, 22f), info.killCount, 20, "#FFFFFF_T", TextAnchor.MiddleCenter);
	}
}
