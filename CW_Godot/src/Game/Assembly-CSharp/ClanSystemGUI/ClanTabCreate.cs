using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabCreate : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private IClanPage page = new ClanCreate();

	private UiContent _name = new UiContent(Language.ClansCreate);

	public override void OnDrawButton()
	{
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabCreate, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansCreate, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			if (ClanSystemWindow.I.controller.SelectedTab != this)
			{
				page.Clear();
			}
			ClanSystemWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		page.Draw(ui);
	}
}
