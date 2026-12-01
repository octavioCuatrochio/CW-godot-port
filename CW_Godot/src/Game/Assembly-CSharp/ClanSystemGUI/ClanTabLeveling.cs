using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabLeveling : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect skillsRect = new Rect(25f, 55f, 73f, 25f);

	private Rect armoryRect = new Rect(95f, 55f, 73f, 25f);

	private Rect camouflageRect = new Rect(165f, 55f, 73f, 25f);

	private Rect historyRect = new Rect(235f, 55f, 73f, 25f);

	private IClanPage pageSkills = new ClanSkills();

	private IClanPage pageArmory = new ClanArmory();

	private IClanPage pageCamouflage = new ClanCamouflage();

	private IClanPage pageHistory = new ClanHistory();

	private IClanPage current;

	private bool reqestSended;

	private UiContent _name = new UiContent(Language.ClansLeveling);

	public override void OnDrawButton()
	{
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabLeveling, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansLeveling, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			if (current == null)
			{
				current = pageSkills;
			}
			ClanSystemWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(543f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		if (current == pageSkills)
		{
			ui.DrawTexture(new Rect(28f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (current == pageArmory)
		{
			ui.DrawTexture(new Rect(98f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (current == pageCamouflage)
		{
			ui.DrawTexture(new Rect(168f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (current == pageHistory)
		{
			ui.DrawTexture(new Rect(238f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (ui.GuiToggle(skillsRect, current == pageSkills, Language.CarrSkills, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageSkills;
		}
		UiState.enabled = false;
		if (ui.GuiToggle(armoryRect, current == pageArmory, Language.ClansArmoryBtn, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageArmory;
		}
		if (ui.GuiToggle(camouflageRect, current == pageCamouflage, Language.ClansCamouflageBtn, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageCamouflage;
		}
		UiState.enabled = true;
		if (ui.GuiToggle(historyRect, current == pageHistory, Language.ClansHistory, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageHistory;
		}
		current.Draw(ui);
	}
}
