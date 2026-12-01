using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanDetailInfo : AbstractClanPage
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private CurrentClanInfo info = new CurrentClanInfo();

	public override void OnStart()
	{
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(403f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		info.Draw(ui);
		ClanSystemWindow.I.Lists.InfoList.Draw(ui);
	}

	public override void OnUpdate()
	{
	}
}
