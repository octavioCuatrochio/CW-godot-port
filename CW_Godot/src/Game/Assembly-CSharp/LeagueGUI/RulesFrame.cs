using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class RulesFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect RulesFrameRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 120f, 394f, 300f);

	public override void OnStart()
	{
		GenerateList();
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiBeginGroup(RulesFrameRect);
		ui.DrawTexture(new Rect(0f, 0f, RulesFrameRect.width, 20f), LeagueWindow.I.Textures.Black);
		ui.DrawTexture(new Rect(0f, 20f, RulesFrameRect.width, RulesFrameRect.height - 20f), LeagueWindow.I.Textures.Gray);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleLeft;
		ui.Label(new Rect(5f, 4f, 50f, 14f), Language.LeagueRules, LeagueWindow.I.Styles.BrownLabel);
		LeagueWindow.I.Styles.BrownLabel.alignment = TextAnchor.MiddleCenter;
		LeagueWindow.I.Lists.RulesList.Draw(ui);
		ui.GuiEndGroup();
	}

	private void GenerateList()
	{
		LeagueWindow.I.Lists.RulesList.Clear();
		LeagueWindow.I.Lists.RulesList.Add(new RulesBar());
	}
}
