using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class ResultBodyFrame : AbstractFrame
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Rect BodyRect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f + 4f, (float)(CW.Port.Display.height - 600) * 0.5f + 180f, 792f, 415f);

	public override void OnStart()
	{
		int num = 10;
		int num2 = 10;
		LeagueWindow.I.Lists.ResultList.Clear();
		LeagueWindow.I.Lists.ResultList.Add(new ResultTable(ClientLeagueSystem.MatchEndData));
		LeagueWindow.I.Lists.ResultList.FillDensity = (num + num2) * 27 + 120 + 30;
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiBeginGroup(BodyRect);
		ui.DrawTexture(new Rect(0f, 0f, BodyRect.width, BodyRect.height), LeagueWindow.I.Textures.Gray);
		LeagueWindow.I.Lists.ResultList.Draw(ui);
		ui.GuiEndGroup();
	}

	public override void OnUpdate()
	{
	}
}
