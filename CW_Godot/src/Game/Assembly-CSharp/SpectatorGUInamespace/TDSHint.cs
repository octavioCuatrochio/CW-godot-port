using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class TDSHint : SpecHint
{
	public void Draw(CW.UI.UiDraw ui)
	{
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
		if (!ClientLeagueSystem.IsLeagueGame)
		{
			if ((Peer.ClientGame.ElapsedNextEventTime > Main.GameModeInfo.matchRoundTime / 4f && SpectactorGUI.I.changeTeamCount > 0) || Peer.ClientGame.MatchState == MatchState.alone)
			{
				if (!Peer.ClientGame.IsFull)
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
			else
			{
				num = ui.CalcWidth(Language.SpecCantChangeTeam, MainGUI.Instance.fontDNC57, 16);
				rect2.Set((rect.width - num) * 0.5f, 450f, rect.width, 50f);
				ui.CompositeText(ref rect2, Language.SpecCantChangeTeam, 16, Colors.RadarRedWeb, TextAnchor.UpperCenter, 1f);
			}
		}
		ui.EndGroup();
	}
}
