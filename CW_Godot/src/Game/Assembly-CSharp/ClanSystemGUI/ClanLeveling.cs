using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanLeveling : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public override void OnStart()
	{
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(543f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
	}

	public override void OnUpdate()
	{
	}
}
