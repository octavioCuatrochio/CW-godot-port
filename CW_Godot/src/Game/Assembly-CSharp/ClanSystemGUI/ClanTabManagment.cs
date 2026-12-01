using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabManagment : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private IClanPage page = new ClanManagment();

	private UiContent _name = new UiContent(Language.ClansManagment);

	public override void OnDrawButton()
	{
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabManagment, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansManagment, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			ClanSystemWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		page.Draw(ui);
	}
}
