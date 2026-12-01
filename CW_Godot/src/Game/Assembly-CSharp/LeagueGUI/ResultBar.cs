using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ResultBar
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private int index;

	private Rect r;

	private Player player;

	public float Height => 27f;

	public ResultBar()
	{
	}

	public ResultBar(Player p)
	{
		player = p;
	}

	public void DrawAt(float x, float y, int index)
	{
		ui.DrawTexture(new Rect(x + 2f, y, 348f, 25f), LeagueWindow.I.Textures.DarkGray);
		ui.DrawTexture(new Rect(x + 352f, y, 420f, 25f), LeagueWindow.I.Textures.DarkGray);
		player.DrawFullPlayerInfo(x, y);
	}
}
