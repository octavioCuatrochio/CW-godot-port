using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

internal class ClanTabWars : AbstractClanTab
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect Race = new Rect(25f, 55f, 73f, 25f);

	private Rect Rating = new Rect(95f, 55f, 73f, 25f);

	private IClanPage pageRace = new ClanRace();

	private IClanPage pageRating = new ClanOverview();

	private IClanPage current;

	private UiContent _name = new UiContent(Language.ClansWars);

	private int _currentTopType;

	private readonly string[] _toptypes = new string[4] { "0 - 50", "51 - 150", "151 - 300", "301+" };

	public override void OnDrawButton()
	{
		if (ui.GuiToggle(ClanSystemWindow.I.Tabs.clansTabWars, ClanSystemWindow.I.controller.SelectedTab == this, Language.ClansWars, ClanSystemWindow.I.Styles.styleClansRedTab))
		{
			if (current == null)
			{
				current = pageRace;
			}
			ClanSystemWindow.I.controller.SetState(this);
		}
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(615f, 70f, 66f, 46f), ClanSystemWindow.I.Textures.redGlow);
		if (current == pageRace)
		{
			ui.DrawTexture(new Rect(28f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (current == pageRating)
		{
			ui.DrawTexture(new Rect(98f, 67f, 66f, 46f), ClanSystemWindow.I.Textures.whiteGlow);
		}
		if (ui.GuiToggle(Race, current == pageRace, Language.ClansRaceBtn, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageRace;
		}
		UiState.enabled = false;
		UiState.enabled = true;
		if (ui.GuiToggle(Rating, current == pageRating, Language.CarrRating, ClanSystemWindow.I.Styles.styleClansWhiteTab))
		{
			current = pageRating;
		}
		if (current is ClanRace clanRace)
		{
			float num = 220f;
			float num2 = 60f;
			for (int i = 0; i < 4; i++)
			{
				float num3 = (float)i * (num2 * 1.2f);
				if (ui.GuiToggle(new Rect(num + num3, 87f, num2, 23f), _currentTopType == i, _toptypes[i], ClanSystemWindow.I.Styles.styleClansWhiteTab))
				{
					_currentTopType = i;
				}
			}
			clanRace.DrawAt(_currentTopType);
		}
		else
		{
			current.Draw(ui);
		}
	}
}
