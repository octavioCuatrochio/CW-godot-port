using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabInfo : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static bool showInfo;

	private IClanPage page = new ClanDetailInfo();

	private UiContent _name = new UiContent(Language.ClansInfo);

	public override void OnDrawButton()
	{
		UiState.enabled = showInfo;
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabInfo, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansInfo, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			ClanSystemWindow.I.controller.SetState(this);
		}
		UiState.enabled = true;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		page.Draw(ui);
	}
}
