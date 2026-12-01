using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class TEHint : SpecHint
{
	public void Draw(CW.UI.UiDraw ui)
	{
		ui.GuiColor = Colors.alpha(ui.GuiColor, 1f);
		Rect rect = new Rect((float)(CW.Port.Display.width - MainGUI.Instance.Width) * 0.5f, (float)(CW.Port.Display.height - MainGUI.Instance.Height) * 0.5f, MainGUI.Instance.Width, MainGUI.Instance.Height);
		ui.BeginGroup(rect, isDisable: false);
		float num = ui.CalcWidth(Language.Push + " " + Language.Space + " " + Language.SpecForCycleCamChanged, MainGUI.Instance.fontDNC57, 16);
		Rect rect2 = new Rect((rect.width - num) * 0.5f, 410f, rect.width, 50f);
		ui.CompositeText(ref rect2, Language.Push, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
		ui.CompositeText(ref rect2, Language.Space, 16, Colors.RadarBlueWeb, TextAnchor.UpperCenter, 1f);
		ui.CompositeText(ref rect2, Language.SpecForCycleCamChanged, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
		num = ui.CalcWidth(Language.Push + " " + Language.MMB + " " + Language.ForCamChanged, MainGUI.Instance.fontDNC57, 16);
		rect2.Set((rect.width - num) * 0.5f, 430f, rect.width, 50f);
		ui.CompositeText(ref rect2, Language.Push, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
		ui.CompositeText(ref rect2, Language.MMB, 16, Colors.RadarBlueWeb, TextAnchor.UpperCenter, 1f);
		ui.CompositeText(ref rect2, Language.ForCamChanged, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
		if (SpectactorGUI.I.changeTeamCount > 0)
		{
			if (!Peer.ClientGame.IsFull && !Peer.ClientGame.LocalPlayer.IsTeamChoosed)
			{
				num = ui.CalcWidth(Language.Push + " M " + Language.SpecForChooseTeam, MainGUI.Instance.fontDNC57, 16);
				rect2.Set((rect.width - num) * 0.5f, 450f, rect.width, 50f);
				ui.CompositeText(ref rect2, Language.Push, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
				ui.CompositeText(ref rect2, "M", 16, Colors.RadarBlueWeb, TextAnchor.UpperCenter, 1f);
				ui.CompositeText(ref rect2, Language.SpecForChooseTeam, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
			}
			else if (!Peer.ClientGame.LocalPlayer.IsTeamChoosed)
			{
				num = ui.CalcWidth(Language.SpecServerIsFull, MainGUI.Instance.fontDNC57, 16);
				rect2.Set((rect.width - num) * 0.5f, 450f, rect.width, 50f);
				ui.CompositeText(ref rect2, Language.SpecServerIsFull, 16, Colors.RadarRedWeb, TextAnchor.UpperCenter, 1f);
			}
		}
		if (Peer.ClientGame.LocalPlayer.IsTeamChoosed || ClientLeagueSystem.IsLeagueGame)
		{
			num = ui.CalcWidth(Language.Push + " " + Language.LMB + " " + Language.SpecForBeginGame, MainGUI.Instance.fontDNC57, 24);
			rect2.Set((rect.width - num) * 0.5f, 455f, rect.width, 50f);
			ui.CompositeText(ref rect2, Language.Push, 24, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
			ui.CompositeText(ref rect2, Language.LMB, 24, Colors.RadarBlueWeb, TextAnchor.UpperCenter, 1f);
			ui.CompositeText(ref rect2, Language.SpecForBeginGame, 24, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
		}
		ui.EndGroup();
	}
}
